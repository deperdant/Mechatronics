using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace MechVR
{

    [RequireComponent(typeof(XRGrabInteractable))]
    public class MechControlGrip : MonoBehaviour
    {
        [Header("Cockpit Anchor")]
        [Tooltip("Rest transform in cockpit local space. Created automatically at Start if unassigned.")]
        [SerializeField] private Transform restAnchor;

        [Header("Grip Limits & Feel")]
        [SerializeField] private float maxDisplacement = 0.38f;
        [SerializeField] private float maxTiltAngle = 135f;
        [SerializeField] private float returnSpeed = 14f;
        [SerializeField] private Renderer statusRingRenderer;
        [SerializeField] private Color idleRingColor = new Color(0.08f, 0.92f, 1.0f);
        [SerializeField] private Color activeRingColor = new Color(1.0f, 0.16f, 0.62f);

        private XRGrabInteractable _grabInteractable;
        private IXRSelectInteractor _activeInteractor;
        private Vector3 _grabHandOffsetLocal;
        private Quaternion _grabHandRotOffset;
        private Vector3 _currentOffset;
        private Quaternion _currentRotOffset = Quaternion.identity;
        private bool _isTriggerHeld;

        public bool IsGrabbed => _activeInteractor != null;
        public bool IsTriggerHeld => _isTriggerHeld && _activeInteractor != null;
        public IXRSelectInteractor ActiveInteractor => _activeInteractor;

        public Vector3 NormalizedInput => maxDisplacement > 0.001f ? _currentOffset / maxDisplacement : Vector3.zero;

        public Quaternion RotationOffset => _currentRotOffset;

        public event System.Action OnActivated;
        public event System.Action OnDeactivated;

        private void Awake()
        {
            _grabInteractable = GetComponent<XRGrabInteractable>();

            _grabInteractable.trackPosition = false;
            _grabInteractable.trackRotation = false;
            _grabInteractable.trackScale = false;
            _grabInteractable.throwOnDetach = false;
            _grabInteractable.unparentTransformOnGrab = false;
            _grabInteractable.retainTransformParent = true;
            _grabInteractable.forceGravityOnDetach = false;

            if (TryGetComponent<Rigidbody>(out var rb))
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        private void Start()
        {
            if (restAnchor == null)
            {
                var anchorGo = new GameObject($"{name}_RestAnchor");
                anchorGo.transform.SetParent(transform.parent, false);
                anchorGo.transform.localPosition = transform.localPosition;
                anchorGo.transform.localRotation = transform.localRotation;
                restAnchor = anchorGo.transform;
            }
        }

        private void OnEnable()
        {
            _grabInteractable.selectEntered.AddListener(HandleSelectEntered);
            _grabInteractable.selectExited.AddListener(HandleSelectExited);
            _grabInteractable.activated.AddListener(HandleActivated);
            _grabInteractable.deactivated.AddListener(HandleDeactivated);
        }

        private void OnDisable()
        {
            _grabInteractable.selectEntered.RemoveListener(HandleSelectEntered);
            _grabInteractable.selectExited.RemoveListener(HandleSelectExited);
            _grabInteractable.activated.RemoveListener(HandleActivated);
            _grabInteractable.deactivated.RemoveListener(HandleDeactivated);
        }

        private void HandleSelectEntered(SelectEnterEventArgs args)
        {
            _activeInteractor = args.interactorObject;
            EnsureParentedToCockpit();

            var handTransform = GetHandTransform(_activeInteractor);
            var parentSpace = restAnchor != null && restAnchor.parent != null ? restAnchor.parent : transform.parent;
            if (handTransform != null && parentSpace != null && restAnchor != null)
            {
                _grabHandOffsetLocal = parentSpace.InverseTransformPoint(handTransform.position) - restAnchor.localPosition;
                _grabHandRotOffset = Quaternion.Inverse(handTransform.rotation) * restAnchor.rotation;
            }
            _currentOffset = Vector3.zero;
            _currentRotOffset = Quaternion.identity;
            SetRingGlow(activeRingColor, 2.4f);
            MechSoundManager.Play2D(MechSfx.UiClick, 0.45f, 0.08f);
            if (_activeInteractor != null)
            {
                bool isLeft = _activeInteractor.transform != null && _activeInteractor.transform.name.ToLowerInvariant().Contains("left");
                MechControllerHaptics.PulseHand(isLeft, 0.45f, 0.08f, _activeInteractor);
            }
        }

        private void HandleSelectExited(SelectExitEventArgs args)
        {
            if (_activeInteractor == args.interactorObject)
            {
                _activeInteractor = null;
                _isTriggerHeld = false;
                EnsureParentedToCockpit();
                SetRingGlow(idleRingColor, 1.3f);
            }
        }

        private void EnsureParentedToCockpit()
        {
            if (restAnchor != null && restAnchor.parent != null && transform.parent != restAnchor.parent)
            {
                transform.SetParent(restAnchor.parent, false);
            }
        }

        private Transform GetHandTransform(IXRSelectInteractor interactor)
        {
            if (interactor == null) return null;

            return interactor.transform != null ? interactor.transform : interactor.GetAttachTransform(_grabInteractable);
        }

        private void SetRingGlow(Color col, float intensity)
        {
            if (statusRingRenderer == null) return;
            statusRingRenderer.material.color = col;
            statusRingRenderer.material.EnableKeyword("_EMISSION");
            statusRingRenderer.material.SetColor("_EmissionColor", col * intensity);
        }

        private void HandleActivated(ActivateEventArgs args)
        {
            _isTriggerHeld = true;
            OnActivated?.Invoke();
        }

        private void HandleDeactivated(DeactivateEventArgs args)
        {
            _isTriggerHeld = false;
            OnDeactivated?.Invoke();
        }

        private void LateUpdate()
        {
            if (restAnchor == null) return;

            EnsureParentedToCockpit();
            var parentSpace = restAnchor.parent != null ? restAnchor.parent : transform.parent;

            if (_activeInteractor != null && parentSpace != null)
            {
                var handTransform = GetHandTransform(_activeInteractor);
                if (handTransform != null)
                {
                    Vector3 handLocal = parentSpace.InverseTransformPoint(handTransform.position);
                    Vector3 rawOffset = (handLocal - restAnchor.localPosition) - _grabHandOffsetLocal;

                    _currentOffset = Vector3.ClampMagnitude(rawOffset, maxDisplacement);

                    Quaternion targetWorldRot = handTransform.rotation * _grabHandRotOffset;
                    Quaternion localDelta = Quaternion.Inverse(restAnchor.rotation) * targetWorldRot;
                    localDelta.ToAngleAxis(out float angle, out Vector3 axis);
                    if (angle > 180f) angle -= 360f;
                    angle = Mathf.Clamp(angle, -maxTiltAngle, maxTiltAngle);
                    _currentRotOffset = float.IsNaN(axis.x) || axis.sqrMagnitude < 0.0001f
                        ? Quaternion.identity
                        : Quaternion.AngleAxis(angle, axis.normalized);
                }
            }
            else
            {
                _currentOffset = Vector3.Lerp(_currentOffset, Vector3.zero, Time.deltaTime * returnSpeed);
                _currentRotOffset = Quaternion.Slerp(_currentRotOffset, Quaternion.identity, Time.deltaTime * returnSpeed);
            }

            transform.localPosition = restAnchor.localPosition + _currentOffset;
            transform.localRotation = restAnchor.localRotation * _currentRotOffset;
        }
    }
}

