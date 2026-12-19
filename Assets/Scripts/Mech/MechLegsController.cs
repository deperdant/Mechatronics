using UnityEngine;

namespace MechVR
{

    public class MechLegsController : MonoBehaviour
    {
        [System.Serializable]
        public class MechLeg
        {
            public Transform hipJoint;
            public Transform kneeJoint;
            public Transform footJoint;
            public Transform kneePoleHint;
            [HideInInspector] public float upperLength;
            [HideInInspector] public float lowerLength;
            [HideInInspector] public Vector3 restFootLocal;
        }

        [Header("References")]
        [SerializeField] private MechLocomotion locomotion;
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private MechBhapticsFeedback bhapticsFeedback;
        [SerializeField] private MechLeg leftLeg = new MechLeg();
        [SerializeField] private MechLeg rightLeg = new MechLeg();

        [Header("Gait Settings")]
        [SerializeField] private float strideFrequency = 2.4f;
        [SerializeField] private float stepLength = 2.2f;
        [SerializeField] private float stepHeight = 1.1f;

        [Header("Footstep Recoil (VR Comfort)")]
        [SerializeField] private float stompPitchImpulse = -1.0f;
        [SerializeField] private float stompRollImpulse = 0.6f;
        [SerializeField] private float stompVerticalBob = 0f;

        private float _gaitPhase;
        private float _prevLeftSin;
        private float _prevRightSin;

        private void Start()
        {
            if (bhapticsFeedback == null) bhapticsFeedback = GetComponentInParent<MechBhapticsFeedback>();
            InitLeg(leftLeg);
            InitLeg(rightLeg);
        }

        private void InitLeg(MechLeg leg)
        {
            if (leg.hipJoint == null || leg.kneeJoint == null || leg.footJoint == null) return;
            leg.upperLength = Vector3.Distance(leg.hipJoint.position, leg.kneeJoint.position);
            leg.lowerLength = Vector3.Distance(leg.kneeJoint.position, leg.footJoint.position);
            leg.restFootLocal = transform.InverseTransformPoint(leg.footJoint.position);
        }

        private void LateUpdate()
        {
            Vector3 worldVel = locomotion != null ? locomotion.WorldVelocity : Vector3.zero;
            float yawRate = locomotion != null ? Mathf.Abs(locomotion.YawRate) : 0f;
            bool isGrounded = locomotion == null || locomotion.IsGrounded;
            float speed = worldVel.magnitude;
            float effectiveSpeed = isGrounded ? (speed + yawRate * 0.03f) : 0f;

            Vector3 localVelDir = speed > 0.1f
                ? transform.InverseTransformDirection(worldVel.normalized)
                : Vector3.forward;

            float strideBlend = Mathf.Clamp01(effectiveSpeed / 2.5f);

            if (effectiveSpeed > 0.15f)
            {
                _gaitPhase += (effectiveSpeed * 0.45f + 0.8f) * strideFrequency * Time.deltaTime;
            }
            else
            {

                float targetPhase = Mathf.Round(_gaitPhase / Mathf.PI) * Mathf.PI;
                _gaitPhase = Mathf.Lerp(_gaitPhase, targetPhase, Time.deltaTime * 6f);
            }

            float leftSin = Mathf.Sin(_gaitPhase);
            float rightSin = Mathf.Sin(_gaitPhase + Mathf.PI);

            if (strideBlend > 0.2f)
            {
                if (_prevLeftSin > 0f && leftSin <= 0f)
                {
                    TriggerStomp(isLeft: true, intensity: strideBlend);
                }
                if (_prevRightSin > 0f && rightSin <= 0f)
                {
                    TriggerStomp(isLeft: false, intensity: strideBlend);
                }
            }

            _prevLeftSin = leftSin;
            _prevRightSin = rightSin;

            UpdateLeg(leftLeg, _gaitPhase, localVelDir, strideBlend);
            UpdateLeg(rightLeg, _gaitPhase + Mathf.PI, localVelDir, strideBlend);
        }

        private void TriggerStomp(bool isLeft, float intensity)
        {
            MechSoundManager.Play2D(MechSfx.FootstepStomp, 0.55f * Mathf.Clamp(intensity, 0.35f, 1.15f), 0.12f);

            if (bhapticsFeedback != null)
            {
                bhapticsFeedback.PlayFootstepStomp(isLeft, intensity);
            }

            if (platformFeedback == null) return;
            float sideSign = isLeft ? 1f : -1f;
            platformFeedback.AddImpulse(
                pitchImpulse: stompPitchImpulse * intensity,
                rollImpulse: sideSign * stompRollImpulse * intensity,
                verticalBob: stompVerticalBob * intensity
            );
        }

        private void UpdateLeg(MechLeg leg, float phase, Vector3 localMoveDir, float strideBlend)
        {
            if (leg.hipJoint == null || leg.kneeJoint == null || leg.footJoint == null) return;

            float lift = Mathf.Max(0f, Mathf.Sin(phase)) * stepHeight * strideBlend;
            float swing = -Mathf.Cos(phase) * (stepLength * 0.5f) * strideBlend;

            Vector3 targetLocal = leg.restFootLocal + localMoveDir * swing + Vector3.up * lift;
            Vector3 targetWorld = transform.TransformPoint(targetLocal);

            SolveTwoBoneIK(leg, targetWorld);
        }

        private void SolveTwoBoneIK(MechLeg leg, Vector3 targetPos)
        {
            Vector3 rootPos = leg.hipJoint.position;
            Vector3 toTarget = targetPos - rootPos;
            float maxReach = (leg.upperLength + leg.lowerLength) * 0.995f;
            float minReach = Mathf.Abs(leg.upperLength - leg.lowerLength) + 0.05f;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);

            if (toTarget.sqrMagnitude < 0.0001f) toTarget = -transform.up;
            Vector3 dir = toTarget.normalized;

            float cosAngle = Mathf.Clamp(
                (leg.upperLength * leg.upperLength + dist * dist - leg.lowerLength * leg.lowerLength) / (2f * leg.upperLength * dist),
                -1f, 1f
            );
            float hipAngleRad = Mathf.Acos(cosAngle);

            Vector3 poleDir = leg.kneePoleHint != null ? (leg.kneePoleHint.position - rootPos).normalized : transform.forward;
            Vector3 projPole = poleDir - Vector3.Dot(poleDir, dir) * dir;
            if (projPole.sqrMagnitude < 0.0001f) projPole = transform.forward;
            projPole.Normalize();

            Vector3 upperDir = (dir * Mathf.Cos(hipAngleRad) + projPole * Mathf.Sin(hipAngleRad)).normalized;
            Vector3 kneePos = rootPos + upperDir * leg.upperLength;

            leg.hipJoint.rotation = Quaternion.LookRotation(upperDir, transform.forward);
            Vector3 lowerDir = (rootPos + dir * dist - kneePos).normalized;
            leg.kneeJoint.position = kneePos;
            leg.kneeJoint.rotation = Quaternion.LookRotation(lowerDir, transform.forward);

            leg.footJoint.position = rootPos + dir * dist;
            leg.footJoint.rotation = transform.rotation;
        }
    }
}

