using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace MechVR
{

    public class MechLocomotion : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private MechBhapticsFeedback bhapticsFeedback;

        [Header("Movement Tuning")]
        [SerializeField] private float walkSpeed = 7.0f;
        [SerializeField] private float sprintSpeed = 13.0f;
        [SerializeField] private float acceleration = 7.5f;
        [SerializeField] private float airControlFactor = 0.45f;
        [SerializeField] private float turnSpeed = 52f;
        [SerializeField] private float deadzone = 0.16f;

        [Header("Jump & Gravity")]
        [SerializeField] private float jumpSpeed = 14.0f;
        [SerializeField] private float gravity = 25f;
        [SerializeField] private float takeoffPitchImpulse = -3.8f;
        [SerializeField] private float landingPitchImpulse = 4.2f;

        [Header("G-Force & Manual Joystick Tilt (VR Comfort)")]
        [SerializeField] private float accelPitchTorque = 2.6f;
        [Tooltip("Max forward pitch lean when pushing Right Joystick UP (Unity +X -> Futurift forward).")]
        [SerializeField] private float joystickForwardTiltMax = 7.0f;
        [Tooltip("Max backward pitch lean when pulling Right Joystick DOWN (Unity -X -> Futurift backward).")]
        [SerializeField] private float joystickBackwardTiltMax = 8.5f;
        [Tooltip("Optional upper torso transform that visually leans slightly with cockpit pitch.")]
        [SerializeField] private Transform mechTorsoPivot;

        private readonly List<UnityEngine.XR.InputDevice> _devices = new List<UnityEngine.XR.InputDevice>();
        private CharacterController _characterController;
        private Vector3 _currentVelocity;
        private Vector3 _previousVelocity;
        private Vector3 _smoothedLocalAccel;
        private float _currentYawRate;
        private float _verticalVelocity;
        private bool _wasGrounded = true;
        private bool _jumpWasPressed;
        private bool _isSprinting;
        private float _manualLeanPitch;
        private Quaternion _baseTorsoLocalRot = Quaternion.identity;

        public Vector3 WorldVelocity => _currentVelocity;
        public float YawRate => _currentYawRate;
        public bool IsGrounded => _wasGrounded;
        public bool IsSprinting => _isSprinting;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            if (mechTorsoPivot == null)
            {
                var t = transform.Find("GiantMech/MechTorso");
                if (t != null) mechTorsoPivot = t;
            }
            if (mechTorsoPivot != null)
            {
                _baseTorsoLocalRot = mechTorsoPivot.localRotation;
            }
        }

        private void Start()
        {
            if (_characterController != null)
            {

                _characterController.slopeLimit = 50f;
                _characterController.stepOffset = 1.2f;

                foreach (var col in GetComponentsInChildren<Collider>(true))
                {
                    if (col != _characterController)
                    {
                        Physics.IgnoreCollision(_characterController, col, true);
                    }
                }
            }
        }

        private void Update()
        {
            Vector2 moveInput = ReadStick(InputDeviceCharacteristics.Left);
            Vector2 turnInput = ReadStick(InputDeviceCharacteristics.Right);
            bool sprintInput = ReadSprintPressed();

            float manualPitchAxis = Mathf.Abs(turnInput.y) > deadzone ? turnInput.y : 0f;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed) moveInput.y += 1f;
                if (Keyboard.current.sKey.isPressed) moveInput.y -= 1f;
                if (Keyboard.current.dKey.isPressed) moveInput.x += 1f;
                if (Keyboard.current.aKey.isPressed) moveInput.x -= 1f;
                if (Keyboard.current.eKey.isPressed) turnInput.x += 1f;
                if (Keyboard.current.qKey.isPressed) turnInput.x -= 1f;
                if (Keyboard.current.leftShiftKey.isPressed) sprintInput = true;

                if (Keyboard.current.upArrowKey.isPressed) manualPitchAxis += 1f;
                if (Keyboard.current.downArrowKey.isPressed) manualPitchAxis -= 1f;
            }

            moveInput = Vector2.ClampMagnitude(moveInput, 1f);
            float turnAxis = Mathf.Abs(turnInput.x) > deadzone ? turnInput.x : 0f;
            manualPitchAxis = Mathf.Clamp(manualPitchAxis, -1f, 1f);
            _isSprinting = sprintInput && moveInput.magnitude > 0.2f;

            _currentYawRate = Mathf.Lerp(_currentYawRate, turnAxis * turnSpeed, Time.deltaTime * 9f);
            transform.Rotate(0f, _currentYawRate * Time.deltaTime, 0f, Space.World);

            float targetSpeed = _isSprinting ? sprintSpeed : walkSpeed;
            Vector3 desiredDir = transform.forward * moveInput.y + transform.right * moveInput.x;
            Vector3 targetVel = desiredDir * targetSpeed;

            float accelRate = _wasGrounded ? acceleration : acceleration * airControlFactor;
            _currentVelocity = Vector3.Lerp(_currentVelocity, targetVel, Time.deltaTime * accelRate);

            bool grounded = (_characterController != null && _characterController.isGrounded) || transform.position.y <= 0.03f;
            if (grounded && !_wasGrounded)
            {
                MechSoundManager.Play2D(MechSfx.HeavyLanding, 0.85f, 0.08f);
                if (platformFeedback != null)
                {
                    platformFeedback.AddImpulse(landingPitchImpulse, 0f, 0f);
                }
                if (bhapticsFeedback != null)
                {
                    bhapticsFeedback.PlayLandingImpact();
                }
                SendBothHaptics(0.55f, 0.18f);
            }

            if (grounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -3.0f;
            }

            if (grounded && IsJumpPressed())
            {
                _verticalVelocity = jumpSpeed;
                grounded = false;
                MechSoundManager.Play2D(MechSfx.JumpTakeoff, 0.78f, 0.08f);
                if (platformFeedback != null)
                {
                    platformFeedback.AddImpulse(takeoffPitchImpulse, 0f, 0f);
                }
                SendBothHaptics(0.45f, 0.14f);
            }
            else if (!grounded)
            {
                IsJumpPressed();
                _verticalVelocity -= gravity * Time.deltaTime;
            }

            _wasGrounded = grounded;

            if (_characterController != null && _characterController.enabled)
            {
                Vector3 beforePos = transform.position;
                Vector3 totalMove = (_currentVelocity + Vector3.up * _verticalVelocity) * Time.deltaTime;
                _characterController.Move(totalMove);

                if (transform.position.y < -0.5f)
                {
                    transform.position = new Vector3(transform.position.x, 0f, transform.position.z);
                    if (_verticalVelocity < 0f) _verticalVelocity = -3.0f;
                }

                if (Time.deltaTime > 0.0001f)
                {
                    Vector3 actualDelta = transform.position - beforePos;
                    actualDelta.y = 0f;
                    _currentVelocity = actualDelta / Time.deltaTime;
                }
            }
            else
            {
                transform.position += _currentVelocity * Time.deltaTime;
            }

            float targetManualPitch = manualPitchAxis >= 0f
                ? manualPitchAxis * joystickForwardTiltMax
                : manualPitchAxis * joystickBackwardTiltMax;

            _manualLeanPitch = Mathf.Lerp(_manualLeanPitch, targetManualPitch, Time.deltaTime * 4.5f);

            if (mechTorsoPivot != null)
            {
                mechTorsoPivot.localRotation = _baseTorsoLocalRot * Quaternion.Euler(_manualLeanPitch * 0.7f, 0f, 0f);
            }

            if (platformFeedback != null)
            {
                platformFeedback.SetManualTilt(_manualLeanPitch, 0f);

                float safeDt = Mathf.Max(Time.deltaTime, 0.01f);
                Vector3 rawLocalAccel = transform.InverseTransformDirection((_currentVelocity - _previousVelocity) / safeDt);
                rawLocalAccel = Vector3.ClampMagnitude(rawLocalAccel, 12f);
                _smoothedLocalAccel = Vector3.Lerp(_smoothedLocalAccel, rawLocalAccel, Time.deltaTime * 5f);

                float pitchRate = -_smoothedLocalAccel.z * 0.10f * accelPitchTorque;
                platformFeedback.AddContinuousTorque(pitchRate, 0f);
            }

            _previousVelocity = _currentVelocity;
        }

        private bool IsJumpPressed()
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                return true;

            bool anyPressed = false;
            _devices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, _devices);
            foreach (var dev in _devices)
            {
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool pressed) && pressed)
                {
                    anyPressed = true;
                    break;
                }
            }

            bool triggered = anyPressed && !_jumpWasPressed;
            _jumpWasPressed = anyPressed;
            return triggered;
        }

        private bool ReadSprintPressed()
        {
            _devices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller, _devices);
            foreach (var dev in _devices)
            {
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out bool clicked) && clicked)
                    return true;
            }
            return false;
        }

        private Vector2 ReadStick(InputDeviceCharacteristics hand)
        {
            _devices.Clear();
            InputDevices.GetDevicesWithCharacteristics(hand | InputDeviceCharacteristics.Controller, _devices);
            foreach (var dev in _devices)
            {
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 axis))
                {
                    if (axis.magnitude > deadzone) return axis;
                }
            }
            return Vector2.zero;
        }

        private void SendBothHaptics(float amplitude, float duration)
        {
            _devices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, _devices);
            foreach (var dev in _devices)
            {
                if (dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                {
                    dev.SendHapticImpulse(0, amplitude, duration);
                }
            }
        }
    }
}

