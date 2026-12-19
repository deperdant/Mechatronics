using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.XR;

namespace MechVR
{

    public class HangarBoardingController : MonoBehaviour
    {
        [Header("Boarding Anchors")]
        [SerializeField] private Transform boardingSpawnAnchor;
        [SerializeField] private Transform entryApproachAnchor;
        [SerializeField] private Transform cockpitPlatform;
        [SerializeField] private Transform xrOrigin;

        [Header("Deck Walking Settings")]
        [SerializeField] private float deckWalkSpeed = 3.2f;
        [SerializeField] private float deckSprintSpeed = 5.0f;
        [SerializeField] private float deckTurnSpeed = 75f;
        [SerializeField] private Vector2 deckHalfBounds = new Vector2(4.0f, 3.0f);

        [Header("Mech Systems (enabled after boarding)")]
        [SerializeField] private MechLocomotion mechLocomotion;
        [SerializeField] private GameObject cockpitHudCanvas;
        [FormerlySerializedAs("entryPlugEnclosure")]
        [SerializeField] private GameObject holoCanopyEnclosure;
        [FormerlySerializedAs("entryPlugHud")]
        [SerializeField] private GameObject cockpitBootHud;
        [SerializeField] private TrainingTutorialManager tutorialManager;
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private MechBhapticsFeedback bhapticsFeedback;

        [Header("Start Menu UI")]
        [SerializeField] private GameObject startMenuCanvas;
        [SerializeField] private TextMeshProUGUI menuStatusText;
        [SerializeField] private TextMeshProUGUI switchModelButtonLabel;
        [SerializeField] private MechVisualSwitcher mechVisualSwitcher;
        [SerializeField] private MechColorCustomizer mechColorCustomizer;
        [SerializeField] private TextMeshProUGUI colorStatusLabel;
        [SerializeField] private UnityEngine.UI.Image[] colorSwatchBorders;
        [SerializeField] private TextMeshProUGUI timeOfDayButtonLabel;
        [SerializeField] private UnityEngine.UI.Image timeOfDayButtonBg;
        [SerializeField] private TextMeshProUGUI difficultyButtonLabel;
        [SerializeField] private UnityEngine.UI.Image difficultyButtonBg;
        [SerializeField] private float boardingDuration = 3.2f;

        private readonly List<UnityEngine.XR.InputDevice> _xrDevices = new List<UnityEngine.XR.InputDevice>();
        private MenuHandPointer _handPointer;
        private Camera _xrCamera;
        private bool _isBoarding;
        private bool _hasBoarded;

        public bool HasBoarded => _hasBoarded;

        private void Awake()
        {

            if (xrOrigin != null && boardingSpawnAnchor != null)
            {
                xrOrigin.SetParent(null, true);
                xrOrigin.position = boardingSpawnAnchor.position;
                xrOrigin.rotation = boardingSpawnAnchor.rotation;
            }

            if (xrOrigin != null)
            {
                _xrCamera = xrOrigin.GetComponentInChildren<Camera>(true);
            }

            if (mechLocomotion != null) mechLocomotion.enabled = false;
            if (cockpitHudCanvas != null) cockpitHudCanvas.SetActive(false);
            if (holoCanopyEnclosure != null) holoCanopyEnclosure.SetActive(false);
            if (cockpitBootHud != null) cockpitBootHud.SetActive(false);
            if (tutorialManager != null) tutorialManager.enabled = false;
            if (startMenuCanvas != null)
            {
                startMenuCanvas.SetActive(true);
                var canvas = startMenuCanvas.GetComponent<Canvas>();
                if (canvas != null && canvas.worldCamera == null && _xrCamera != null)
                {
                    canvas.worldCamera = _xrCamera;
                }

                _handPointer = GetComponent<MenuHandPointer>();
                if (_handPointer == null) _handPointer = gameObject.AddComponent<MenuHandPointer>();
                _handPointer.Configure(canvas, xrOrigin);
            }

            if (mechVisualSwitcher == null)
                mechVisualSwitcher = FindFirstObjectByType<MechVisualSwitcher>();
            RefreshSwitchModelButtonLabel();

            if (mechColorCustomizer == null)
                mechColorCustomizer = FindFirstObjectByType<MechColorCustomizer>();
            if (mechColorCustomizer != null)
            {
                mechColorCustomizer.OnPresetChanged += HandlePaintPresetChanged;
                RefreshColorPickerUI(mechColorCustomizer.CurrentPresetIndex, mechColorCustomizer.CurrentPreset);
            }

            RefreshSessionOptionsUI();
        }

        private void OnDestroy()
        {
            if (mechColorCustomizer != null)
                mechColorCustomizer.OnPresetChanged -= HandlePaintPresetChanged;
        }

        private void HandlePaintPresetChanged(int index, MechPaintPreset preset)
        {
            RefreshColorPickerUI(index, preset);
        }

        public void SelectMechColor(int presetIndex)
        {
            if (_isBoarding) return;
            if (mechColorCustomizer == null)
                mechColorCustomizer = FindFirstObjectByType<MechColorCustomizer>();
            if (mechColorCustomizer != null)
            {
                mechColorCustomizer.SelectPreset(presetIndex);
                MechSoundManager.Play2D(MechSfx.UiClick, 0.72f, 0.08f);
            }
        }

        public void CycleMechColor()
        {
            if (_isBoarding) return;
            if (mechColorCustomizer == null)
                mechColorCustomizer = FindFirstObjectByType<MechColorCustomizer>();
            if (mechColorCustomizer != null)
            {
                mechColorCustomizer.CycleNextPreset();
                MechSoundManager.Play2D(MechSfx.UiClick, 0.72f, 0.08f);
            }
        }

        private void RefreshColorPickerUI(int activeIndex, MechPaintPreset preset)
        {
            if (colorStatusLabel != null)
            {
                colorStatusLabel.text = $"РАСЦВЕТКА МЕХА: <color=#FFFFFF>{preset.displayName}</color>";
            }

            if (colorSwatchBorders != null)
            {
                for (int i = 0; i < colorSwatchBorders.Length; i++)
                {
                    if (colorSwatchBorders[i] == null) continue;
                    bool selected = i == activeIndex;
                    colorSwatchBorders[i].color = selected
                        ? new Color(1.0f, 1.0f, 1.0f, 1.0f)
                        : new Color(0.25f, 0.42f, 0.56f, 0.45f);
                    colorSwatchBorders[i].transform.localScale = selected ? Vector3.one * 1.10f : Vector3.one;
                }
            }
        }

        private void RefreshSwitchModelButtonLabel()
        {
            if (switchModelButtonLabel != null && mechVisualSwitcher != null)
            {
                switchModelButtonLabel.text = $"ОБЛИК: {mechVisualSwitcher.ActiveModelDisplayName}";
            }
        }

        public void ToggleMechModel()
        {
            if (_isBoarding) return;
            if (mechVisualSwitcher == null)
                mechVisualSwitcher = FindFirstObjectByType<MechVisualSwitcher>();
            if (mechVisualSwitcher != null)
            {
                mechVisualSwitcher.ToggleModel();
                RefreshSwitchModelButtonLabel();
            }
        }

        public void ToggleCityTimeOfDay()
        {
            if (_isBoarding) return;
            MechGameSettings.TimeOfDay = MechGameSettings.TimeOfDay == CityTimeOfDay.Night
                ? CityTimeOfDay.Day
                : CityTimeOfDay.Night;
            MechSoundManager.Play2D(MechSfx.UiClick, 0.72f, 0.06f);
            RefreshSessionOptionsUI();
        }

        public void CycleDifficulty()
        {
            if (_isBoarding) return;
            int next = ((int)MechGameSettings.Difficulty + 1) % 3;
            MechGameSettings.Difficulty = (GameDifficulty)next;
            MechSoundManager.Play2D(MechSfx.UiClick, 0.72f, 0.06f);
            RefreshSessionOptionsUI();
        }

        private void RefreshSessionOptionsUI()
        {
            bool isDay = MechGameSettings.TimeOfDay == CityTimeOfDay.Day;
            if (timeOfDayButtonLabel != null)
            {
                timeOfDayButtonLabel.text = isDay ? "ГОРОД: ДЕНЬ" : "ГОРОД: НОЧЬ";
            }
            if (timeOfDayButtonBg != null)
            {
                timeOfDayButtonBg.color = isDay
                    ? new Color(0.16f, 0.48f, 0.78f, 0.92f)
                    : new Color(0.12f, 0.14f, 0.34f, 0.92f);
            }

            if (difficultyButtonLabel != null)
            {
                difficultyButtonLabel.text = $"СЛОЖНОСТЬ: {MechGameSettings.DifficultyLabel}";
            }
            if (difficultyButtonBg != null)
            {
                switch (MechGameSettings.Difficulty)
                {
                    case GameDifficulty.Novice:
                        difficultyButtonBg.color = new Color(0.10f, 0.50f, 0.32f, 0.92f);
                        break;
                    case GameDifficulty.Hardcore:
                        difficultyButtonBg.color = new Color(0.68f, 0.12f, 0.18f, 0.92f);
                        break;
                    default:
                        difficultyButtonBg.color = new Color(0.54f, 0.36f, 0.08f, 0.92f);
                        break;
                }
            }
        }

        private void Update()
        {
            if (_hasBoarded || _isBoarding) return;

            UpdateDeckLocomotion();

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                    StartBoarding();
                else if (kb.nKey.wasPressedThisFrame)
                    ToggleCityTimeOfDay();
                else if (kb.vKey.wasPressedThisFrame)
                    CycleDifficulty();
            }
        }

        private void UpdateDeckLocomotion()
        {
            if (xrOrigin == null) return;
            if (_xrCamera == null) _xrCamera = xrOrigin.GetComponentInChildren<Camera>(true);

            Vector2 moveInput = ReadStick(InputDeviceCharacteristics.Left);
            Vector2 turnInput = ReadStick(InputDeviceCharacteristics.Right);
            bool sprint = ReadLeftStickClick();

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed) moveInput.y += 1f;
                if (kb.sKey.isPressed) moveInput.y -= 1f;
                if (kb.dKey.isPressed) moveInput.x += 1f;
                if (kb.aKey.isPressed) moveInput.x -= 1f;
                if (kb.eKey.isPressed) turnInput.x += 1f;
                if (kb.qKey.isPressed) turnInput.x -= 1f;
                if (kb.leftShiftKey.isPressed) sprint = true;
            }

            moveInput = Vector2.ClampMagnitude(moveInput, 1f);

            if (Mathf.Abs(turnInput.x) > 0.14f)
            {
                Vector3 pivot = _xrCamera != null ? _xrCamera.transform.position : xrOrigin.position;
                xrOrigin.RotateAround(pivot, Vector3.up, turnInput.x * deckTurnSpeed * Time.deltaTime);
            }

            if (moveInput.sqrMagnitude > 0.02f)
            {
                Transform refT = _xrCamera != null ? _xrCamera.transform : xrOrigin;
                Vector3 fwd = refT.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = xrOrigin.forward;
                fwd.Normalize();

                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                float speed = sprint ? deckSprintSpeed : deckWalkSpeed;
                Vector3 delta = (fwd * moveInput.y + right * moveInput.x) * (speed * Time.deltaTime);
                xrOrigin.position += delta;
            }

            Vector3 headWorld = _xrCamera != null ? _xrCamera.transform.position : xrOrigin.position;
            Vector3 headLocal = transform.InverseTransformPoint(headWorld);
            float clampedX = Mathf.Clamp(headLocal.x, -deckHalfBounds.x, deckHalfBounds.x);
            float clampedZ = Mathf.Clamp(headLocal.z, -deckHalfBounds.y, deckHalfBounds.y);
            if (!Mathf.Approximately(clampedX, headLocal.x) || !Mathf.Approximately(clampedZ, headLocal.z))
            {
                Vector3 clampedWorld = transform.TransformPoint(new Vector3(clampedX, headLocal.y, clampedZ));
                Vector3 correction = clampedWorld - headWorld;
                correction.y = 0f;
                xrOrigin.position += correction;
            }

            float deckY = boardingSpawnAnchor != null ? boardingSpawnAnchor.position.y : transform.position.y;
            if (Mathf.Abs(xrOrigin.position.y - deckY) > 0.01f)
            {
                xrOrigin.position = new Vector3(xrOrigin.position.x, deckY, xrOrigin.position.z);
            }
        }

        private Vector2 ReadStick(InputDeviceCharacteristics hand)
        {
            _xrDevices.Clear();
            InputDevices.GetDevicesWithCharacteristics(hand | InputDeviceCharacteristics.Controller, _xrDevices);
            foreach (var dev in _xrDevices)
            {
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 axis))
                {
                    if (axis.magnitude > 0.14f) return axis;
                }
            }
            return Vector2.zero;
        }

        private bool ReadLeftStickClick()
        {
            _xrDevices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller, _xrDevices);
            foreach (var dev in _xrDevices)
            {
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out bool clicked) && clicked)
                    return true;
            }
            return false;
        }

        public void StartBoarding()
        {
            if (_hasBoarded || _isBoarding) return;
            _isBoarding = true;
            if (_handPointer != null) _handPointer.enabled = false;
            MechSoundManager.Play2D(MechSfx.UiClick, 0.8f, 0.04f);
            MechSoundManager.Play2D(MechSfx.BoardingElevator, 0.72f, 0.03f);
            StartCoroutine(BoardingDeliveryRoutine());
        }

        public void DirectToCityBattle()
        {
            if (_isBoarding) return;
            _isBoarding = true;
            if (_handPointer != null) _handPointer.enabled = false;
            MechSoundManager.Play2D(MechSfx.UiClick, 0.8f, 0.04f);
            if (bhapticsFeedback != null) bhapticsFeedback.PlayNeuralLinkSync();
            SceneManager.LoadScene("NeoCityBattle");
        }

        public void QuitApplication()
        {
            if (_isBoarding) return;
            MechSoundManager.Play2D(MechSfx.UiClick, 0.8f, 0.04f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator BoardingDeliveryRoutine()
        {
            if (menuStatusText != null)
            {
                menuStatusText.text = "ЗАПУСК ПОДЪЁМНИКА...\n<size=70%>ПОСАДКА ПИЛОТА В АВАНГАРД-01</size>";
            }
            if (bhapticsFeedback != null) bhapticsFeedback.PlayNeuralLinkSync();

            yield return new WaitForSeconds(0.45f);

            if (startMenuCanvas != null) startMenuCanvas.SetActive(false);

            if (xrOrigin != null && cockpitPlatform != null)
            {
                Vector3 startPos = xrOrigin.position;
                Quaternion startRot = xrOrigin.rotation;

                Vector3 midPos = entryApproachAnchor != null
                    ? entryApproachAnchor.position
                    : cockpitPlatform.position + new Vector3(0f, 3.8f, -2.5f);
                Quaternion midRot = cockpitPlatform.rotation;

                Vector3 endPos = cockpitPlatform.position;
                Quaternion endRot = cockpitPlatform.rotation;

                float stage1 = boardingDuration * 0.65f;
                float t = 0f;
                while (t < stage1)
                {
                    t += Time.deltaTime;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / stage1));
                    xrOrigin.position = Vector3.Lerp(startPos, midPos, k);
                    xrOrigin.rotation = Quaternion.Slerp(startRot, midRot, k);
                    yield return null;
                }

                float stage2 = boardingDuration * 0.35f;
                t = 0f;
                while (t < stage2)
                {
                    t += Time.deltaTime;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / stage2));
                    xrOrigin.position = Vector3.Lerp(midPos, endPos, k);
                    xrOrigin.rotation = Quaternion.Slerp(midRot, endRot, k);
                    yield return null;
                }

                xrOrigin.SetParent(cockpitPlatform, false);
                xrOrigin.localPosition = Vector3.zero;
                xrOrigin.localRotation = Quaternion.identity;
            }

            MechSoundManager.Play2D(MechSfx.HeavyLanding, 0.75f, 0.06f);
            if (platformFeedback != null) platformFeedback.AddImpulse(-7.5f, 0f, 1.3f);
            if (bhapticsFeedback != null) bhapticsFeedback.PlayLandingImpact();

            if (holoCanopyEnclosure != null) holoCanopyEnclosure.SetActive(true);
            if (cockpitBootHud != null) cockpitBootHud.SetActive(true);
            if (cockpitHudCanvas != null) cockpitHudCanvas.SetActive(true);
            if (mechLocomotion != null) mechLocomotion.enabled = true;
            if (tutorialManager != null) tutorialManager.enabled = true;

            _isBoarding = false;
            _hasBoarded = true;
        }
    }
}

