using System.Collections.Generic;
using UnityEngine;

namespace MechVR
{

    [DefaultExecutionOrder(100)]
    public class MeshyMechVisualDriver : MonoBehaviour
    {
        [Header("Gameplay References (auto-resolved if empty)")]
        [SerializeField] private MechLocomotion locomotion;
        [SerializeField] private MechArmController leftArmController;
        [SerializeField] private MechArmController rightArmController;
        [SerializeField] private MechArmHealth leftArmHealth;
        [SerializeField] private MechArmHealth rightArmHealth;
        [SerializeField] private Transform cockpitPlatform;
        [SerializeField] private HangarBoardingController boardingController;

        [Header("Animation & Cockpit Tuning")]
        [SerializeField] private float walkRefSpeed = 6.5f;
        [SerializeField] private float runRefSpeed = 13.5f;
        [SerializeField] private float hideHeadDistance = 2.6f;
        [Tooltip("Shifts the Meshy body cleanly behind the VR pilot camera while inside the cockpit so chest armor never clips.")]
        [SerializeField] private float cockpitBackOffsetZ = -1.65f;
        [SerializeField] private float cockpitOffsetY = -0.60f;

        private Animator _animator;
        private SkinnedMeshRenderer _smr;

        private Transform _hips;
        private Transform _neck;
        private Transform _head;

        private struct ArmRig
        {
            public bool valid;
            public bool isLeft;
            public Transform shoulder;
            public Transform upperArm;
            public Transform foreArm;
            public Transform hand;

            public Quaternion shoulderBindLocalRot;
            public Vector3 upperBindDirLocal;
            public Vector3 upperBindUpLocal;
            public Vector3 foreBindDirLocal;
            public Vector3 foreBindUpLocal;
            public Vector3 handBindFwdLocal;
            public Vector3 handBindUpLocal;
            public float upperLenLocal;
            public float lowerLenLocal;
        }

        private ArmRig _leftRig;
        private ArmRig _rightRig;
        private Vector3 _hipsBindLocalPos;
        private bool _hasHipsBindPos;
        private Vector3 _baseLocalPos;
        private bool _initializedCockpitOffset;
        private Transform _chassisRoot;

        private static readonly int HashMoveSpeed = Animator.StringToHash("MoveSpeed");
        private static readonly int HashForwardSpeed = Animator.StringToHash("ForwardSpeed");
        private static readonly int HashIsSprinting = Animator.StringToHash("IsSprinting");
        private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashAnimSpeed = Animator.StringToHash("AnimSpeed");

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _animator = GetComponent<Animator>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            _smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (_smr != null)
            {

                _smr.updateWhenOffscreen = true;
            }

            AutoResolveReferences();
            ResolveSkeletonAndBindPoses();
        }

        private void AutoResolveReferences()
        {
            _chassisRoot = transform.root;
            if (locomotion == null) locomotion = GetComponentInParent<MechLocomotion>();
            if (locomotion != null) _chassisRoot = locomotion.transform;

            if (leftArmController == null || rightArmController == null)
            {
                foreach (var arm in _chassisRoot.GetComponentsInChildren<MechArmController>(true))
                {
                    if (arm.IsLeftArm && leftArmController == null) leftArmController = arm;
                    if (!arm.IsLeftArm && rightArmController == null) rightArmController = arm;
                }
            }

            if (leftArmHealth == null && leftArmController != null)
                leftArmHealth = leftArmController.GetComponent<MechArmHealth>();
            if (rightArmHealth == null && rightArmController != null)
                rightArmHealth = rightArmController.GetComponent<MechArmHealth>();

            if (cockpitPlatform == null)
            {
                var cp = _chassisRoot.Find("CockpitPlatform");
                if (cp != null) cockpitPlatform = cp;
            }

            if (boardingController == null)
                boardingController = FindFirstObjectByType<HangarBoardingController>();
        }

        private Transform FindBone(string suffix)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == suffix || t.name.EndsWith(":" + suffix))
                    return t;
            }
            return null;
        }

        private void ResolveSkeletonAndBindPoses()
        {
            _hips = FindBone("Hips");
            _neck = FindBone("Neck");
            _head = FindBone("Head");

            var bindModel = new Dictionary<Transform, Matrix4x4>();
            if (_smr != null && _smr.sharedMesh != null)
            {
                var bones = _smr.bones;
                var bps = _smr.sharedMesh.bindposes;

                Matrix4x4 smrInRoot = transform.worldToLocalMatrix * _smr.transform.localToWorldMatrix;
                for (int i = 0; i < bones.Length && i < bps.Length; i++)
                {
                    if (bones[i] != null)
                    {
                        bindModel[bones[i]] = smrInRoot * bps[i].inverse;
                    }
                }
            }

            if (_hips != null && bindModel.TryGetValue(_hips, out var hipsM))
            {
                Matrix4x4 parentM = (_hips.parent != null && bindModel.TryGetValue(_hips.parent, out var pm))
                    ? pm
                    : (_hips.parent != null ? transform.worldToLocalMatrix * _hips.parent.localToWorldMatrix : Matrix4x4.identity);
                Matrix4x4 localM = parentM.inverse * hipsM;
                _hipsBindLocalPos = localM.GetColumn(3);
                _hasHipsBindPos = true;
            }

            _leftRig = BuildArmRig(isLeft: true, bindModel);
            _rightRig = BuildArmRig(isLeft: false, bindModel);
        }

        private ArmRig BuildArmRig(bool isLeft, Dictionary<Transform, Matrix4x4> bindModel)
        {
            string p = isLeft ? "Left" : "Right";
            var rig = new ArmRig
            {
                isLeft = isLeft,
                shoulder = FindBone(p + "Shoulder"),
                upperArm = FindBone(p + "Arm"),
                foreArm = FindBone(p + "ForeArm"),
                hand = FindBone(p + "Hand")
            };

            if (rig.upperArm == null || rig.foreArm == null || rig.hand == null)
                return rig;

            if (rig.shoulder != null && bindModel.TryGetValue(rig.shoulder, out var shM))
            {
                Matrix4x4 parentM = (rig.shoulder.parent != null && bindModel.TryGetValue(rig.shoulder.parent, out var pm))
                    ? pm
                    : Matrix4x4.identity;
                rig.shoulderBindLocalRot = (parentM.inverse * shM).rotation;
            }
            else if (rig.shoulder != null)
            {
                rig.shoulderBindLocalRot = rig.shoulder.localRotation;
            }

            if (bindModel.TryGetValue(rig.upperArm, out var upM) &&
                bindModel.TryGetValue(rig.foreArm, out var foM) &&
                bindModel.TryGetValue(rig.hand, out var haM))
            {
                Vector3 upPos = upM.GetColumn(3);
                Vector3 foPos = foM.GetColumn(3);
                Vector3 haPos = haM.GetColumn(3);

                rig.upperLenLocal = Vector3.Distance(upPos, foPos);
                rig.lowerLenLocal = Vector3.Distance(foPos, haPos);

                Vector3 upperDirRoot = (foPos - upPos).normalized;
                Vector3 foreDirRoot = (haPos - foPos).normalized;

                Matrix4x4 upInv = upM.inverse;
                rig.upperBindDirLocal = upInv.MultiplyVector(upperDirRoot).normalized;
                rig.upperBindUpLocal = OrthogonalizeUp(rig.upperBindDirLocal, upInv.MultiplyVector(Vector3.up));

                Matrix4x4 foInv = foM.inverse;
                rig.foreBindDirLocal = foInv.MultiplyVector(foreDirRoot).normalized;
                rig.foreBindUpLocal = OrthogonalizeUp(rig.foreBindDirLocal, foInv.MultiplyVector(Vector3.up));

                Matrix4x4 haInv = haM.inverse;
                rig.handBindFwdLocal = haInv.MultiplyVector(foreDirRoot).normalized;
                rig.handBindUpLocal = OrthogonalizeUp(rig.handBindFwdLocal, haInv.MultiplyVector(Vector3.up));
            }
            else
            {
                rig.upperLenLocal = Vector3.Distance(rig.upperArm.position, rig.foreArm.position) / Mathf.Max(0.01f, transform.lossyScale.y);
                rig.lowerLenLocal = Vector3.Distance(rig.foreArm.position, rig.hand.position) / Mathf.Max(0.01f, transform.lossyScale.y);
                rig.upperBindDirLocal = Vector3.up;
                rig.upperBindUpLocal = Vector3.forward;
                rig.foreBindDirLocal = Vector3.up;
                rig.foreBindUpLocal = Vector3.forward;
                rig.handBindFwdLocal = Vector3.up;
                rig.handBindUpLocal = Vector3.forward;
            }

            rig.valid = true;
            return rig;
        }

        private static Vector3 OrthogonalizeUp(Vector3 forward, Vector3 desiredUp)
        {
            Vector3 proj = desiredUp - Vector3.Dot(desiredUp, forward) * forward;
            if (proj.sqrMagnitude < 0.0001f)
            {
                proj = Vector3.Cross(forward, Mathf.Abs(forward.y) < 0.9f ? Vector3.up : Vector3.right);
            }
            return proj.normalized;
        }

        private void Update()
        {
            UpdateAnimatorLocomotion();
        }

        private void UpdateAnimatorLocomotion()
        {
            if (_animator == null) return;

            bool inPreBoardingMenu = boardingController != null && !boardingController.HasBoarded;
            if (inPreBoardingMenu || locomotion == null || !locomotion.enabled)
            {
                _animator.SetFloat(HashMoveSpeed, 0f, 0.1f, Time.deltaTime);
                _animator.SetFloat(HashForwardSpeed, 0f, 0.1f, Time.deltaTime);
                _animator.SetBool(HashIsSprinting, false);
                _animator.SetBool(HashIsGrounded, true);
                _animator.SetFloat(HashAnimSpeed, 1f);
                return;
            }

            Vector3 worldVel = locomotion.WorldVelocity;
            float speed = worldVel.magnitude;
            float yawRate = Mathf.Abs(locomotion.YawRate);
            bool grounded = locomotion.IsGrounded;
            bool sprinting = locomotion.IsSprinting && speed > 4.0f;

            float effectiveSpeed = grounded ? (speed + yawRate * 0.025f) : 0f;
            Vector3 localVel = _chassisRoot != null
                ? _chassisRoot.InverseTransformDirection(worldVel)
                : worldVel;

            float forwardNorm = localVel.z / Mathf.Max(1f, walkRefSpeed);
            float refSpd = sprinting ? runRefSpeed : walkRefSpeed;
            float animSpeed = Mathf.Clamp(effectiveSpeed / Mathf.Max(1f, refSpd), 0.65f, 1.45f);

            _animator.SetFloat(HashMoveSpeed, effectiveSpeed, 0.10f, Time.deltaTime);
            _animator.SetFloat(HashForwardSpeed, forwardNorm, 0.10f, Time.deltaTime);
            _animator.SetBool(HashIsSprinting, sprinting);
            _animator.SetBool(HashIsGrounded, grounded);
            _animator.SetFloat(HashAnimSpeed, animSpeed);
        }

        private void LateUpdate()
        {

            if (_hips != null && _hasHipsBindPos)
            {
                Vector3 lp = _hips.localPosition;
                _hips.localPosition = new Vector3(_hipsBindLocalPos.x, lp.y, _hipsBindLocalPos.z);
            }

            UpdateHeadVisibility();

            DrivePlayerArm(ref _leftRig, leftArmController, leftArmHealth);
            DrivePlayerArm(ref _rightRig, rightArmController, rightArmHealth);
        }

        private void UpdateHeadVisibility()
        {
            if (_head == null) return;

            bool pilotInsideCockpit = true;
            if (boardingController != null && !boardingController.HasBoarded)
            {
                pilotInsideCockpit = false;
            }
            else if (cockpitPlatform != null && Camera.main != null)
            {
                pilotInsideCockpit = Vector3.Distance(Camera.main.transform.position, cockpitPlatform.position) < hideHeadDistance;
            }

            Vector3 targetHeadScale = pilotInsideCockpit ? Vector3.zero : Vector3.one;
            if (_head.localScale != targetHeadScale)
            {
                _head.localScale = targetHeadScale;
            }
            if (_neck != null)
            {
                Vector3 targetNeckScale = pilotInsideCockpit ? Vector3.zero : Vector3.one;
                if (_neck.localScale != targetNeckScale)
                    _neck.localScale = targetNeckScale;
            }

            Vector3 desiredLocalPos = pilotInsideCockpit
                ? _baseLocalPos + new Vector3(0f, cockpitOffsetY, cockpitBackOffsetZ)
                : _baseLocalPos;
            if (!_initializedCockpitOffset)
            {
                _initializedCockpitOffset = true;
                transform.localPosition = desiredLocalPos;
            }
            else
            {
                transform.localPosition = Vector3.Lerp(transform.localPosition, desiredLocalPos, Time.deltaTime * 12f);
            }
        }

        private void DrivePlayerArm(ref ArmRig rig, MechArmController controller, MechArmHealth health)
        {
            if (!rig.valid) return;

            if (rig.shoulder != null)
            {
                rig.shoulder.localRotation = rig.shoulderBindLocalRot;
            }

            bool severed = health != null && health.IsSevered;
            if (severed)
            {
                rig.foreArm.localScale = Vector3.zero;
                return;
            }

            float moduleScale = 1f;
            if (health != null)
            {
                if (health.CurrentModule == ArmModuleType.HeavyTitan) moduleScale = 1.15f;
                else if (health.CurrentModule == ArmModuleType.OverclockedPlasma) moduleScale = 0.96f;
            }
            rig.foreArm.localScale = Vector3.one * moduleScale;

            if (controller == null || controller.HandTransform == null) return;

            float scale = Mathf.Max(0.01f, transform.lossyScale.y);
            float upperLen = rig.upperLenLocal * scale;
            float lowerLen = rig.lowerLenLocal * scale;

            Vector3 rootPos = rig.upperArm.position;
            Vector3 targetPos = controller.HandTransform.position;
            Vector3 toTarget = targetPos - rootPos;

            float maxReach = (upperLen + lowerLen) * 0.992f;
            float minReach = Mathf.Abs(upperLen - lowerLen) + 0.08f;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);

            Transform chassis = _chassisRoot != null ? _chassisRoot : transform;
            if (toTarget.sqrMagnitude < 0.0001f) toTarget = chassis.forward;
            Vector3 dir = toTarget.normalized;

            float cosAngle = Mathf.Clamp(
                (upperLen * upperLen + dist * dist - lowerLen * lowerLen) / Mathf.Max(0.0001f, 2f * upperLen * dist),
                -1f, 1f
            );
            float shoulderAngleRad = Mathf.Acos(cosAngle);

            Vector3 poleDir = (-chassis.up + (rig.isLeft ? -chassis.right : chassis.right) * 0.55f - chassis.forward * 0.25f).normalized;
            Vector3 projPole = poleDir - Vector3.Dot(poleDir, dir) * dir;
            if (projPole.sqrMagnitude < 0.0001f) projPole = -chassis.up;
            projPole.Normalize();

            Vector3 upperDir = (dir * Mathf.Cos(shoulderAngleRad) + projPole * Mathf.Sin(shoulderAngleRad)).normalized;
            Vector3 elbowPos = rootPos + upperDir * upperLen;
            Vector3 lowerDir = (rootPos + dir * dist - elbowPos).normalized;

            Vector3 stableUp = chassis.up;
            if (Mathf.Abs(Vector3.Dot(upperDir, stableUp)) > 0.95f) stableUp = -chassis.forward;
            AlignBone(rig.upperArm, upperDir, stableUp, rig.upperBindDirLocal, rig.upperBindUpLocal);

            Vector3 foreUp = chassis.up;
            if (Mathf.Abs(Vector3.Dot(lowerDir, foreUp)) > 0.95f) foreUp = -chassis.forward;
            AlignBone(rig.foreArm, lowerDir, foreUp, rig.foreBindDirLocal, rig.foreBindUpLocal);

            Quaternion handTargetRot = controller.HandTransform.rotation;
            Vector3 handFwd = handTargetRot * Vector3.forward;
            Vector3 handUp = handTargetRot * Vector3.up;
            AlignBone(rig.hand, handFwd, handUp, rig.handBindFwdLocal, rig.handBindUpLocal);
        }

        private static void AlignBone(
            Transform bone,
            Vector3 desiredWorldDir,
            Vector3 desiredWorldUp,
            Vector3 localForwardAxis,
            Vector3 localUpAxis)
        {
            if (bone == null || desiredWorldDir.sqrMagnitude < 0.0001f) return;
            Quaternion desiredWorldBasis = Quaternion.LookRotation(desiredWorldDir.normalized, desiredWorldUp.normalized);
            Quaternion localBasis = Quaternion.LookRotation(localForwardAxis.normalized, localUpAxis.normalized);
            bone.rotation = desiredWorldBasis * Quaternion.Inverse(localBasis);
        }
    }
}

