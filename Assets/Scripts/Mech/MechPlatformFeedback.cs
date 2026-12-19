using UnityEngine;

namespace MechVR
{

    public class MechPlatformFeedback : MonoBehaviour
    {
        [Header("Futurift Comfort Limits (Strong Physical Feel)")]
        [Tooltip("Max forward tilt in degrees during gameplay (Unity +X -> Futurift -Pitch, hardware max 15).")]
        [SerializeField] private float maxForwardPitch = 14.0f;
        [Tooltip("Max backward tilt in degrees during gameplay (Unity -X -> Futurift +Pitch, hardware max 21).")]
        [SerializeField] private float maxBackwardPitch = 17.5f;
        [Tooltip("Max lateral roll in degrees during gameplay (hardware max 18).")]
        [SerializeField] private float maxRoll = 13.5f;

        [Header("Comfort Dynamics & Slew Limiting")]
        [SerializeField] private float springReturnSpeed = 2.1f;
        [Tooltip("SmoothDamp time in seconds — lets physical Futurift actuators build real body tilt on impact.")]
        [SerializeField] private float smoothTime = 0.08f;
        [Tooltip("Maximum angular velocity in degrees/sec sent to Futurift.")]
        [SerializeField] private float maxAngularSpeed = 85f;
        [Tooltip("Global multiplier applied to combat/enemy impact impulses.")]
        [SerializeField] private float impulseScale = 1.35f;
        [Tooltip("Hard cap on any single impulse step in degrees.")]
        [SerializeField] private float maxSingleImpulse = 13.5f;
        [Tooltip("Global comfort multiplier applied to continuous acceleration torques.")]
        [SerializeField] private float continuousTorqueScale = 0.50f;
        [Tooltip("Keep 0 in VR so the cockpit stays rock-steady when standing still.")]
        [SerializeField] private float idleBreathAmplitude = 0f;
        [SerializeField] private float idleBreathSpeed = 0.8f;
        [Tooltip("Disabled by default: vertical VR camera bob without physical heave causes motion sickness.")]
        [SerializeField] private bool enableVerticalBob = false;

        private float _targetPitch;
        private float _targetRoll;
        private float _currentPitch;
        private float _currentRoll;
        private float _pitchVelocity;
        private float _rollVelocity;
        private float _bobOffset;
        private float _bobVelocity;
        private Vector3 _baseLocalPos;

        private float _manualPitch;
        private float _manualRoll;

        private bool _useBiasOverride;
        private float _biasPitch;
        private float _biasRoll;
        private bool _suppressIdleBreath;

        public float MaxForwardPitch => maxForwardPitch;
        public float MaxBackwardPitch => maxBackwardPitch;
        public float MaxRoll => maxRoll;

        private float MinUnityPitch => -Mathf.Abs(maxBackwardPitch);
        private float MaxUnityPitch => Mathf.Abs(maxForwardPitch);

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
        }

        public void AddImpulse(float pitchImpulse, float rollImpulse, float verticalBob = 0f)
        {
            float scaledPitch = Mathf.Clamp(pitchImpulse * impulseScale, -maxSingleImpulse, maxSingleImpulse);
            float scaledRoll = Mathf.Clamp(rollImpulse * impulseScale, -maxSingleImpulse * 0.85f, maxSingleImpulse * 0.85f);

            _targetPitch = Mathf.Clamp(_targetPitch + scaledPitch, MinUnityPitch, MaxUnityPitch);
            _targetRoll = Mathf.Clamp(_targetRoll + scaledRoll, -maxRoll, maxRoll);

            _pitchVelocity += scaledPitch * 3.8f;
            _rollVelocity += scaledRoll * 3.4f;

            if (enableVerticalBob)
            {
                _bobVelocity -= verticalBob * 0.25f;
            }
        }

        public void AddContinuousTorque(float pitchRate, float rollRate)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float dp = Mathf.Clamp(pitchRate * continuousTorqueScale * dt, -1.2f, 1.2f);
            float dr = Mathf.Clamp(rollRate * continuousTorqueScale * dt, -0.8f, 0.8f);
            _targetPitch = Mathf.Clamp(_targetPitch + dp, MinUnityPitch, MaxUnityPitch);
            _targetRoll = Mathf.Clamp(_targetRoll + dr, -maxRoll, maxRoll);
        }

        public void SetManualTilt(float pitchDegrees, float rollDegrees)
        {
            _manualPitch = Mathf.Clamp(pitchDegrees, MinUnityPitch, MaxUnityPitch);
            _manualRoll = Mathf.Clamp(rollDegrees, -maxRoll, maxRoll);
        }

        public void SetSustainedTilt(float pitchBias, float rollBias, bool suppressIdle = true)
        {
            _useBiasOverride = true;
            _biasPitch = Mathf.Clamp(pitchBias, -11f, 10.5f);
            _biasRoll = Mathf.Clamp(rollBias, -7.5f, 7.5f);
            _suppressIdleBreath = suppressIdle;
        }

        public void ResetToNeutral(bool suppressIdle = true)
        {
            _useBiasOverride = true;
            _biasPitch = 0f;
            _biasRoll = 0f;
            _manualPitch = 0f;
            _manualRoll = 0f;
            _targetPitch = 0f;
            _targetRoll = 0f;
            _suppressIdleBreath = suppressIdle;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float basePitch = _useBiasOverride ? _biasPitch : _manualPitch;
            float baseRoll = _useBiasOverride ? _biasRoll : _manualRoll;

            _targetPitch = Mathf.Lerp(_targetPitch, basePitch, dt * springReturnSpeed);
            _targetRoll = Mathf.Lerp(_targetRoll, baseRoll, dt * springReturnSpeed);

            float idlePitch = (_suppressIdleBreath || idleBreathAmplitude <= 0.001f) ? 0f : Mathf.Sin(Time.time * idleBreathSpeed) * idleBreathAmplitude;
            float idleRoll = (_suppressIdleBreath || idleBreathAmplitude <= 0.001f) ? 0f : Mathf.Cos(Time.time * idleBreathSpeed * 0.7f) * (idleBreathAmplitude * 0.5f);

            float minPitch = _useBiasOverride ? -11f : MinUnityPitch;
            float maxPitch = _useBiasOverride ? 10.5f : MaxUnityPitch;
            float rollLimit = _useBiasOverride ? 7.5f : maxRoll;

            float desiredPitch = Mathf.Clamp(_targetPitch + idlePitch, minPitch, maxPitch);
            float desiredRoll = Mathf.Clamp(_targetRoll + idleRoll, -rollLimit, rollLimit);

            float speedCap = _useBiasOverride ? Mathf.Max(maxAngularSpeed, 20f) : maxAngularSpeed;
            _currentPitch = Mathf.SmoothDamp(_currentPitch, desiredPitch, ref _pitchVelocity, smoothTime, speedCap, dt);
            _currentRoll = Mathf.SmoothDamp(_currentRoll, desiredRoll, ref _rollVelocity, smoothTime, speedCap, dt);

            transform.localRotation = Quaternion.Euler(_currentPitch, 0f, _currentRoll);

            if (enableVerticalBob)
            {
                _bobVelocity += (-_bobOffset * 30f - _bobVelocity * 11f) * dt;
                _bobOffset = Mathf.Clamp(_bobOffset + _bobVelocity * dt, -0.04f, 0.03f);
                transform.localPosition = _baseLocalPos + new Vector3(0f, _bobOffset, 0f);
            }
            else if (_bobOffset != 0f)
            {
                _bobOffset = 0f;
                _bobVelocity = 0f;
                transform.localPosition = _baseLocalPos;
            }
        }
    }
}

