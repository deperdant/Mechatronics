using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace MechVR
{

    public class MechArmController : MonoBehaviour
    {
        [Header("Input & Feedback")]
        [SerializeField] private MechControlGrip controlGrip;
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private bool isLeftArm = true;

        [Header("Arm Skeleton")]
        [SerializeField] private Transform shoulderJoint;
        [SerializeField] private Transform elbowJoint;
        [SerializeField] private Transform handJoint;
        [SerializeField] private Transform poleHint;

        [Header("Scale & Weight")]
        [SerializeField] private Vector3 restHandLocalOffset = new Vector3(-2.55f, 0.35f, 4.85f);
        [SerializeField] private Vector3 reachScale = new Vector3(7.2f, 6.2f, 7.6f);
        [SerializeField] private float positionSmoothTime = 0.042f;
        [SerializeField] private float rotationSmoothSpeed = 26f;
        [SerializeField] private float punchImpulse = 1.9f;

        [Header("Weapon Grabbing, Enemy Throw & Bare Fist")]
        [SerializeField] private float weaponGrabRadius = 4.4f;
        [SerializeField] private float enemyGrabRadius = 7.2f;
        [SerializeField] private float enemyThrowSpeedBoost = 2.6f;
        [SerializeField] private float minEnemyThrowSpeed = 30f;
        [SerializeField] private float bareFistDamage = 18f;

        private Vector3 _currentHandLocalPos;
        private Vector3 _handVelocity;
        private Vector3 _prevHandWorldPos;
        private Vector3 _handWorldVelSmoothed;
        private float _upperLength;
        private float _lowerLength;
        private Vector3 _punchOffset;
        private MechWeapon _heldWeapon;
        private EnemyDummy _grabbedEnemy;
        private bool _dropButtonWasPressed;
        private bool _isSevered;
        private float _basePositionSmoothTime;
        private float _baseBareFistDamage;
        private MechBhapticsFeedback _bhapticsFeedback;
        private readonly List<UnityEngine.XR.InputDevice> _devices = new List<UnityEngine.XR.InputDevice>();
        private float _lastFistHitTime;

        public string HeldWeaponName => _isSevered
            ? "ОТОРВАНА!"
            : (_grabbedEnemy != null
                ? $"ЗАХВАТ: {_grabbedEnemy.DisplayName}"
                : (_heldWeapon != null ? _heldWeapon.GetHudDisplayName() : "КУЛАК"));
        public bool IsHoldingWeapon => !_isSevered && _heldWeapon != null;
        public bool IsHoldingEnemy => !_isSevered && _grabbedEnemy != null;
        public MechWeapon HeldWeapon => _isSevered ? null : _heldWeapon;
        public bool IsLeftArm => isLeftArm;
        public bool IsSevered => _isSevered;
        public bool IsTriggerHeld => controlGrip != null && controlGrip.IsTriggerHeld;
        public Transform HandTransform => handJoint;
        public IXRSelectInteractor ActiveGripInteractor => controlGrip != null ? controlGrip.ActiveInteractor : null;

        public void ForceReleaseWeapon()
        {
            _heldWeapon = null;
        }

        public void DisableDueToDamage()
        {
            _isSevered = true;
            if (_grabbedEnemy != null)
            {
                _grabbedEnemy.ReleaseAndThrow(Vector3.down * 4f);
                _grabbedEnemy = null;
            }
            if (_heldWeapon != null)
            {
                _heldWeapon.DetachFromHand(Vector3.up * 3f);
                _heldWeapon = null;
            }
            SendArmHaptic(1.0f, 0.35f);
        }

        public void EnableAndApplyModule(ArmModuleType moduleType, float punchDamageMultiplier, float smoothTimeScale)
        {
            _isSevered = false;
            if (_baseBareFistDamage <= 0.01f) _baseBareFistDamage = bareFistDamage;
            if (_basePositionSmoothTime <= 0.001f) _basePositionSmoothTime = positionSmoothTime;

            bareFistDamage = _baseBareFistDamage * punchDamageMultiplier;
            positionSmoothTime = Mathf.Clamp(_basePositionSmoothTime * smoothTimeScale, 0.06f, 0.25f);
            _currentHandLocalPos = restHandLocalOffset;
            _handVelocity = Vector3.zero;
            SendArmHaptic(0.75f, 0.18f);
        }

        private void Start()
        {
            _bhapticsFeedback = GetComponentInParent<MechBhapticsFeedback>();
            _baseBareFistDamage = bareFistDamage;
            _basePositionSmoothTime = positionSmoothTime;
            if (shoulderJoint != null && elbowJoint != null && handJoint != null)
            {
                _upperLength = Vector3.Distance(shoulderJoint.position, elbowJoint.position);
                _lowerLength = Vector3.Distance(elbowJoint.position, handJoint.position);
                _prevHandWorldPos = handJoint.position;
            }

            if (Mathf.Abs(restHandLocalOffset.x) < 1.2f && restHandLocalOffset.y < 0f)
            {
                restHandLocalOffset = new Vector3(isLeftArm ? -2.55f : 2.55f, 0.35f, 4.85f);
            }
            _currentHandLocalPos = restHandLocalOffset;

            if (controlGrip != null)
            {
                controlGrip.OnActivated += HandlePunchOrTrigger;
                controlGrip.OnDeactivated += HandleTriggerReleased;
            }
        }

        private void OnDestroy()
        {
            if (controlGrip != null)
            {
                controlGrip.OnActivated -= HandlePunchOrTrigger;
                controlGrip.OnDeactivated -= HandleTriggerReleased;
            }
        }

        private void HandleTriggerReleased()
        {
            if (_isSevered) return;

            if (_grabbedEnemy != null)
            {
                ThrowGrabbedEnemy();
            }
        }

        private void HandlePunchOrTrigger()
        {
            if (_isSevered) return;

            if (_grabbedEnemy != null)
            {
                ThrowGrabbedEnemy();
                return;
            }

            if (handJoint != null && TrySwapNearbyArmModule())
            {
                return;
            }

            if (_heldWeapon == null && handJoint != null && TryGrabNearbyWeapon())
            {
                return;
            }

            if (_heldWeapon == null && handJoint != null && TryGrabNearbyEnemy())
            {
                return;
            }

            if (_heldWeapon != null && _heldWeapon.Kind == WeaponKind.Firearm)
            {
                if (_heldWeapon.TryFire(isLeftArm))
                {
                    _punchOffset += Vector3.back * (_heldWeapon.IsFullAuto ? 0.22f : 0.45f);
                    SendArmHaptic(_heldWeapon.IsFullAuto ? 0.35f : 0.72f, _heldWeapon.IsFullAuto ? 0.06f : 0.12f);
                }
                return;
            }

            _punchOffset += Vector3.forward * punchImpulse;
            if (platformFeedback != null)
            {

                float sideSign = isLeftArm ? 1f : -1f;
                platformFeedback.AddImpulse(pitchImpulse: -5.5f, rollImpulse: sideSign * 3.5f, verticalBob: 0.6f);
            }
            SendArmHaptic(0.45f, 0.1f);
        }

        public bool TryGrabNearbyEnemy()
        {
            if (_isSevered || _heldWeapon != null || _grabbedEnemy != null || handJoint == null) return false;

            EnemyDummy best = null;
            float bestDist = float.MaxValue;
            var hits = Physics.OverlapSphere(handJoint.position, enemyGrabRadius);
            foreach (var col in hits)
            {
                var enemy = col.GetComponentInParent<EnemyDummy>();
                if (enemy == null || !enemy.CanBeGrabbed) continue;
                float d = Vector3.Distance(handJoint.position, col.ClosestPoint(handJoint.position));
                if (d < bestDist)
                {
                    bestDist = d;
                    best = enemy;
                }
            }

            if (best == null)
            {
                for (int i = 0; i < EnemyDummy.ActiveEnemies.Count; i++)
                {
                    var e = EnemyDummy.ActiveEnemies[i];
                    if (e == null || !e.CanBeGrabbed) continue;
                    float d = Vector3.Distance(handJoint.position, e.transform.position + Vector3.up * 5f);
                    if (d <= enemyGrabRadius + 3.5f && d < bestDist)
                    {
                        bestDist = d;
                        best = e;
                    }
                }
            }

            if (best != null && best.BeginGrab(handJoint))
            {
                _grabbedEnemy = best;
                MechSoundManager.Play2D(MechSfx.EnemyGrab, 0.82f, 0.08f);
                if (_bhapticsFeedback != null)
                {
                    _bhapticsFeedback.PlayEnemyGrabThrow(isLeftArm, isThrow: false);
                }
                if (platformFeedback != null)
                {
                    float sideSign = isLeftArm ? 1f : -1f;
                    platformFeedback.AddImpulse(-3.5f, sideSign * 4.0f, 0.55f);
                }
                SendArmHaptic(0.75f, 0.18f);
                return true;
            }
            return false;
        }

        public void ThrowGrabbedEnemy()
        {
            if (_grabbedEnemy == null) return;

            var enemy = _grabbedEnemy;
            _grabbedEnemy = null;

            Vector3 swingVel = _handWorldVelSmoothed * enemyThrowSpeedBoost;
            Vector3 forwardDir = transform.root.forward;
            Vector3 throwVel;
            if (swingVel.magnitude >= 10f)
            {
                throwVel = swingVel + Vector3.up * 11f;
                if (throwVel.magnitude < minEnemyThrowSpeed)
                    throwVel = throwVel.normalized * minEnemyThrowSpeed + Vector3.up * 8f;
            }
            else
            {

                throwVel = forwardDir * (minEnemyThrowSpeed + 8f) + Vector3.up * 15f;
            }

            enemy.ReleaseAndThrow(throwVel, groundY: -10f);
            _punchOffset += Vector3.forward * (punchImpulse * 1.35f);
            MechSoundManager.Play2D(MechSfx.EnemyThrow, 0.90f, 0.08f);
            if (_bhapticsFeedback != null)
            {
                _bhapticsFeedback.PlayEnemyGrabThrow(isLeftArm, isThrow: true);
            }

            if (platformFeedback != null)
            {
                float sideSign = isLeftArm ? 1f : -1f;
                platformFeedback.AddImpulse(-7.0f, sideSign * 6.0f, 0.9f);
            }
            SendArmHaptic(0.95f, 0.22f);
        }

        private bool TrySwapNearbyArmModule()
        {
            var armHealth = GetComponent<MechArmHealth>();
            if (armHealth == null || handJoint == null) return false;

            var hits = Physics.OverlapSphere(handJoint.position, weaponGrabRadius + 1.2f);
            foreach (var col in hits)
            {
                var pickup = col.GetComponentInParent<MechArmPickup>();
                if (pickup != null && pickup.TrySwapArm(armHealth))
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryGrabNearbyWeapon()
        {
            var hits = Physics.OverlapSphere(handJoint.position, weaponGrabRadius);
            MechWeapon best = null;
            float bestDist = float.MaxValue;
            foreach (var col in hits)
            {
                var w = col.GetComponentInParent<MechWeapon>();
                if (w == null || w.IsHeld) continue;
                float d = Vector3.Distance(handJoint.position, w.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = w;
                }
            }

            if (best != null)
            {
                _heldWeapon = best;
                _heldWeapon.AttachToHand(this, handJoint, platformFeedback);
                if (platformFeedback != null)
                    platformFeedback.AddImpulse(pitchImpulse: -2f, rollImpulse: 0f, verticalBob: 0.3f);
                SendArmHaptic(0.6f, 0.14f);
                return true;
            }
            return false;
        }

        private void SendArmHaptic(float amplitude, float duration)
        {
            MechControllerHaptics.PulseHand(isLeftArm, amplitude, duration, ActiveGripInteractor);
        }

        private bool IsDropPressed()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                return true;

            _devices.Clear();
            var handChar = isLeftArm ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right;
            UnityEngine.XR.InputDevices.GetDevicesWithCharacteristics(handChar | InputDeviceCharacteristics.Controller, _devices);
            foreach (var dev in _devices)
            {
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool pressed))
                {
                    if (pressed && !_dropButtonWasPressed)
                    {
                        _dropButtonWasPressed = true;
                        return true;
                    }
                    _dropButtonWasPressed = pressed;
                }
            }
            return false;
        }

        private void LateUpdate()
        {
            if (_isSevered) return;
            if (shoulderJoint == null || elbowJoint == null || handJoint == null) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (_grabbedEnemy != null && (_grabbedEnemy.IsDefeated || !_grabbedEnemy.IsGrabbed))
            {
                _grabbedEnemy = null;
            }

            if (kb != null && kb.gKey.wasPressedThisFrame)
            {
                if (_grabbedEnemy != null)
                {
                    ThrowGrabbedEnemy();
                }
                else if (!TrySwapNearbyArmModule() && _heldWeapon == null)
                {
                    if (!TryGrabNearbyWeapon())
                    {
                        TryGrabNearbyEnemy();
                    }
                }
            }

            if (_grabbedEnemy != null)
            {
                bool desktopThrow = isLeftArm
                    ? ((kb != null && kb.qKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame))
                    : ((kb != null && kb.eKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame));
                if (desktopThrow || IsDropPressed())
                {
                    ThrowGrabbedEnemy();
                }
            }

            if (_heldWeapon != null && _heldWeapon.Kind == WeaponKind.Firearm)
            {
                bool desktopFireDown = isLeftArm
                    ? ((kb != null && kb.qKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame))
                    : ((kb != null && kb.eKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame));
                bool desktopFireHeld = isLeftArm
                    ? ((kb != null && kb.qKey.isPressed) || (mouse != null && mouse.leftButton.isPressed))
                    : ((kb != null && kb.eKey.isPressed) || (mouse != null && mouse.rightButton.isPressed));

                bool vrAutoHeld = _heldWeapon.IsFullAuto && controlGrip != null && controlGrip.IsTriggerHeld;
                if (desktopFireDown || (_heldWeapon.IsFullAuto && desktopFireHeld) || vrAutoHeld)
                {
                    if (_heldWeapon.TryFire(isLeftArm))
                    {
                        _punchOffset += Vector3.back * (_heldWeapon.IsFullAuto ? 0.18f : 0.40f);
                        SendArmHaptic(_heldWeapon.IsFullAuto ? 0.30f : 0.68f, 0.06f);
                    }
                }
            }

            if (_heldWeapon != null && IsDropPressed())
            {
                _heldWeapon.DetachFromHand(transform.TransformDirection(_handVelocity));
                _heldWeapon = null;
            }
            else if (_heldWeapon == null)
            {

                IsDropPressed();
            }

            Vector3 input = controlGrip != null ? controlGrip.NormalizedInput : Vector3.zero;
            Quaternion rotInput = controlGrip != null ? controlGrip.RotationOffset : Quaternion.identity;

            _punchOffset = Vector3.Lerp(_punchOffset, Vector3.zero, Time.deltaTime * 10f);

            Vector3 scaledOffset = new Vector3(
                input.x * reachScale.x,
                input.y * reachScale.y,
                input.z * reachScale.z
            );

            Vector3 targetLocalPos = restHandLocalOffset + scaledOffset + _punchOffset;
            _currentHandLocalPos = Vector3.SmoothDamp(_currentHandLocalPos, targetLocalPos, ref _handVelocity, positionSmoothTime);

            Vector3 worldTargetPos = transform.TransformPoint(_currentHandLocalPos);
            SolveTwoBoneIK(worldTargetPos, rotInput);

            if (Time.deltaTime > 0.0001f)
            {
                Vector3 instantWorldVel = (handJoint.position - _prevHandWorldPos) / Time.deltaTime;
                _handWorldVelSmoothed = Vector3.Lerp(_handWorldVelSmoothed, instantWorldVel, Time.deltaTime * 14f);
                _prevHandWorldPos = handJoint.position;
            }

            if (_heldWeapon == null && _grabbedEnemy == null && _handVelocity.magnitude > 2.2f && Time.time - _lastFistHitTime > 0.35f)
            {
                var hits = Physics.OverlapSphere(handJoint.position, 0.85f);
                foreach (var col in hits)
                {
                    var dummy = col.GetComponentInParent<EnemyDummy>();
                    if (dummy != null && !dummy.IsGrabbed && !dummy.IsBeingThrown)
                    {
                        _lastFistHitTime = Time.time;
                        int dmg = Mathf.RoundToInt(bareFistDamage * Mathf.Clamp(_handVelocity.magnitude / 5f, 0.8f, 2f));
                        Vector3 hitPt = col.ClosestPoint(handJoint.position);
                        dummy.TakeDamage(dmg, hitPt, transform.TransformDirection(_handVelocity));
                        MechSoundManager.Play3D(MechSfx.BareFistPunch, hitPt, 0.85f, 18f, 160f, 0.10f);
                        if (platformFeedback != null)
                            platformFeedback.AddImpulse(-7.5f, isLeftArm ? 4.5f : -4.5f, 0.9f);
                        if (_bhapticsFeedback != null)
                            _bhapticsFeedback.PlayWeaponRecoil(isLeftArm, heavy: true);
                        SendArmHaptic(0.95f, 0.22f);
                        break;
                    }
                }
            }
        }

        private void SolveTwoBoneIK(Vector3 targetPos, Quaternion handRotOffset)
        {
            Vector3 rootPos = shoulderJoint.position;
            Vector3 toTarget = targetPos - rootPos;
            float maxReach = (_upperLength + _lowerLength) * 0.995f;
            float minReach = Mathf.Abs(_upperLength - _lowerLength) + 0.05f;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);

            if (toTarget.sqrMagnitude < 0.0001f) toTarget = transform.forward;
            Vector3 dir = toTarget.normalized;

            float cosAngle = Mathf.Clamp(
                (_upperLength * _upperLength + dist * dist - _lowerLength * _lowerLength) / (2f * _upperLength * dist),
                -1f, 1f
            );
            float shoulderAngleRad = Mathf.Acos(cosAngle);

            Vector3 poleDir = poleHint != null
                ? (poleHint.position - rootPos).normalized
                : (-transform.up + (isLeftArm ? -transform.right : transform.right) * 0.45f).normalized;
            Vector3 projPole = poleDir - Vector3.Dot(poleDir, dir) * dir;
            if (projPole.sqrMagnitude < 0.0001f) projPole = -transform.up;
            projPole.Normalize();

            Vector3 upperDir = (dir * Mathf.Cos(shoulderAngleRad) + projPole * Mathf.Sin(shoulderAngleRad)).normalized;
            Vector3 elbowPos = rootPos + upperDir * _upperLength;

            Vector3 stableUp = transform.up;
            if (Mathf.Abs(Vector3.Dot(upperDir, stableUp)) > 0.96f) stableUp = -transform.forward;
            shoulderJoint.rotation = Quaternion.LookRotation(upperDir, stableUp);

            Vector3 lowerDir = (rootPos + dir * dist - elbowPos).normalized;
            Vector3 forearmUp = transform.up;
            if (Mathf.Abs(Vector3.Dot(lowerDir, forearmUp)) > 0.96f) forearmUp = -transform.forward;
            elbowJoint.position = elbowPos;
            Quaternion baseForearmRot = Quaternion.LookRotation(lowerDir, forearmUp);

            Vector3 handEuler = handRotOffset.eulerAngles;
            float wristRoll = Mathf.DeltaAngle(0f, handEuler.z);
            elbowJoint.rotation = baseForearmRot * Quaternion.Euler(0f, 0f, wristRoll * 0.45f);

            handJoint.position = rootPos + dir * dist;
            Quaternion targetHandRot = baseForearmRot * handRotOffset;
            handJoint.rotation = Quaternion.Slerp(handJoint.rotation, targetHandRot, Time.deltaTime * rotationSmoothSpeed);
        }
    }
}

