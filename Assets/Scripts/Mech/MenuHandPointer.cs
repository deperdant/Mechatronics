using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace MechVR
{

    public class MenuHandPointer : MonoBehaviour
    {
        [Header("Target Menu")]
        [SerializeField] private Canvas targetMenuCanvas;
        [SerializeField] private Transform xrOrigin;
        [SerializeField] private float maxRayDistance = 12f;
        [SerializeField] private float directPokeDistance = 0.22f;

        [Header("Visuals")]
        [SerializeField] private Color idleRayColor = new Color(0.08f, 0.90f, 1.0f, 0.55f);
        [SerializeField] private Color hoverRayColor = new Color(1.0f, 0.18f, 0.68f, 0.95f);
        [SerializeField] private float rayWidth = 0.008f;

        private class HandPointerState
        {
            public bool isLeft;
            public Transform handTransform;
            public LineRenderer line;
            public GameObject cursorDot;
            public Material lineMat;
            public Material dotMat;
            public Button hoveredButton;
            public bool triggerWasPressed;
        }

        private readonly List<HandPointerState> _hands = new List<HandPointerState>();
        private readonly List<UnityEngine.XR.InputDevice> _xrDevices = new List<UnityEngine.XR.InputDevice>();
        private readonly Dictionary<Button, Vector3> _baseButtonScales = new Dictionary<Button, Vector3>();
        private readonly Dictionary<Button, Color> _baseButtonColors = new Dictionary<Button, Color>();
        private Button[] _cachedButtons;
        private float _lastClickTime;
        private bool _pointersVisible;

        public void Configure(Canvas menuCanvas, Transform origin)
        {
            targetMenuCanvas = menuCanvas;
            xrOrigin = origin;
            CacheMenuButtons();
            EnsureHandsInitialized();
        }

        private void Start()
        {
            if (xrOrigin == null)
            {
                var rig = GameObject.Find("XR Origin (XR Rig)");
                if (rig != null) xrOrigin = rig.transform;
            }
            CacheMenuButtons();
            EnsureHandsInitialized();
        }

        private void OnDisable()
        {
            SetPointersVisible(false);
            ResetAllButtonVisuals();
        }

        private void OnDestroy()
        {
            foreach (var h in _hands)
            {
                if (h.line != null) Destroy(h.line.gameObject);
                if (h.cursorDot != null) Destroy(h.cursorDot);
            }
            _hands.Clear();
        }

        private void CacheMenuButtons()
        {
            _baseButtonScales.Clear();
            _baseButtonColors.Clear();
            if (targetMenuCanvas == null)
            {
                _cachedButtons = null;
                return;
            }

            _cachedButtons = targetMenuCanvas.GetComponentsInChildren<Button>(true);
            foreach (var btn in _cachedButtons)
            {
                if (btn == null) continue;
                _baseButtonScales[btn] = btn.transform.localScale;
                if (btn.targetGraphic != null)
                {
                    _baseButtonColors[btn] = btn.targetGraphic.color;
                }
            }
        }

        private void EnsureHandsInitialized()
        {
            if (_hands.Count >= 2) return;
            if (xrOrigin == null) return;

            Transform leftT = FindControllerTransform(xrOrigin, isLeft: true);
            Transform rightT = FindControllerTransform(xrOrigin, isLeft: false);

            if (leftT != null && !HasHand(true)) _hands.Add(CreateHandState(true, leftT));
            if (rightT != null && !HasHand(false)) _hands.Add(CreateHandState(false, rightT));
        }

        private bool HasHand(bool isLeft)
        {
            for (int i = 0; i < _hands.Count; i++)
                if (_hands[i].isLeft == isLeft) return true;
            return false;
        }

        private static Transform FindControllerTransform(Transform origin, bool isLeft)
        {
            string exactName = isLeft ? "Left Controller" : "Right Controller";
            foreach (var t in origin.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == exactName) return t;
            }

            string keyword = isLeft ? "left" : "right";
            foreach (var t in origin.GetComponentsInChildren<Transform>(true))
            {
                string lower = t.name.ToLowerInvariant();
                if (lower.Contains(keyword) && (lower.Contains("controller") || lower.Contains("hand")))
                    return t;
            }
            return null;
        }

        private HandPointerState CreateHandState(bool isLeft, Transform handTransform)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");

            var lineGo = new GameObject(isLeft ? "MenuLaser_Left" : "MenuLaser_Right");
            lineGo.transform.SetParent(transform, false);
            var lr = lineGo.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = rayWidth;
            lr.endWidth = rayWidth * 0.45f;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var lineMat = new Material(shader);
            SetMatColor(lineMat, idleRayColor);
            lr.material = lineMat;

            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = isLeft ? "MenuCursorDot_Left" : "MenuCursorDot_Right";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(transform, false);
            dot.transform.localScale = Vector3.one * 0.028f;
            var dotMat = new Material(shader);
            SetMatColor(dotMat, hoverRayColor);
            dot.GetComponent<Renderer>().sharedMaterial = dotMat;
            dot.SetActive(false);

            return new HandPointerState
            {
                isLeft = isLeft,
                handTransform = handTransform,
                line = lr,
                cursorDot = dot,
                lineMat = lineMat,
                dotMat = dotMat
            };
        }

        private static void SetMatColor(Material mat, Color col)
        {
            if (mat == null) return;
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        }

        private void Update()
        {
            bool menuActive = targetMenuCanvas != null && targetMenuCanvas.gameObject.activeInHierarchy;
            if (!menuActive)
            {
                if (_pointersVisible)
                {
                    SetPointersVisible(false);
                    ResetAllButtonVisuals();
                }
                return;
            }

            if (_hands.Count < 2) EnsureHandsInitialized();
            if (_cachedButtons == null || _cachedButtons.Length == 0) CacheMenuButtons();
            SetPointersVisible(true);

            var canvasRt = targetMenuCanvas.transform as RectTransform;
            var hoveredThisFrame = new HashSet<Button>();

            for (int i = 0; i < _hands.Count; i++)
            {
                var hand = _hands[i];
                if (hand.handTransform == null || !hand.handTransform.gameObject.activeInHierarchy)
                {
                    if (hand.line != null) hand.line.enabled = false;
                    if (hand.cursorDot != null) hand.cursorDot.SetActive(false);
                    continue;
                }

                Vector3 origin = hand.handTransform.position;
                Vector3 dir = hand.handTransform.forward;

                bool hitCanvas = RaycastCanvasPlane(canvasRt, origin, dir, out Vector3 hitPoint, out Button hitButton);

                if (hitButton == null)
                {
                    hitButton = FindDirectPokeButton(origin, out Vector3 pokePoint);
                    if (hitButton != null)
                    {
                        hitCanvas = true;
                        hitPoint = pokePoint;
                    }
                }

                if (hand.line != null)
                {
                    hand.line.enabled = true;
                    Vector3 endPos = hitCanvas ? hitPoint : (origin + dir * Mathf.Min(maxRayDistance, 4.5f));
                    hand.line.SetPosition(0, origin);
                    hand.line.SetPosition(1, endPos);

                    Color beamCol = hitButton != null ? hoverRayColor : idleRayColor;
                    hand.line.startColor = beamCol;
                    hand.line.endColor = new Color(beamCol.r, beamCol.g, beamCol.b, hitButton != null ? 0.95f : 0.15f);
                    SetMatColor(hand.lineMat, beamCol);
                }

                if (hand.cursorDot != null)
                {
                    hand.cursorDot.SetActive(hitCanvas);
                    if (hitCanvas)
                    {
                        hand.cursorDot.transform.position = hitPoint - targetMenuCanvas.transform.forward * 0.008f;
                        float dotSize = hitButton != null ? 0.036f : 0.022f;
                        hand.cursorDot.transform.localScale = Vector3.one * dotSize;
                        SetMatColor(hand.dotMat, hitButton != null ? hoverRayColor : idleRayColor);
                    }
                }

                if (hitButton != hand.hoveredButton)
                {
                    hand.hoveredButton = hitButton;
                    if (hitButton != null)
                    {
                        MechSoundManager.Play2D(MechSfx.UiClick, 0.30f, 0.12f);
                        SendHandHaptic(hand.isLeft, 0.22f, 0.035f);
                    }
                }

                if (hitButton != null)
                {
                    hoveredThisFrame.Add(hitButton);
                }

                bool pressedNow = IsHandSelectPressed(hand.isLeft);
                bool justPressed = pressedNow && !hand.triggerWasPressed;
                hand.triggerWasPressed = pressedNow;

                if (justPressed && hitButton != null && hitButton.interactable && Time.unscaledTime - _lastClickTime > 0.30f)
                {
                    _lastClickTime = Time.unscaledTime;
                    SendHandHaptic(hand.isLeft, 0.70f, 0.10f);
                    hitButton.onClick?.Invoke();
                }
            }

            UpdateButtonHoverVisuals(hoveredThisFrame);
        }

        private bool RaycastCanvasPlane(RectTransform canvasRt, Vector3 rayOrigin, Vector3 rayDir, out Vector3 hitWorldPos, out Button hitButton)
        {
            hitWorldPos = Vector3.zero;
            hitButton = null;
            if (canvasRt == null) return false;

            Plane canvasPlane = new Plane(canvasRt.forward, canvasRt.position);
            Ray ray = new Ray(rayOrigin, rayDir);
            if (!canvasPlane.Raycast(ray, out float enter)) return false;
            if (enter < 0.02f || enter > maxRayDistance) return false;

            hitWorldPos = ray.GetPoint(enter);
            Vector3 localInCanvas = canvasRt.InverseTransformPoint(hitWorldPos);

            Rect canvasRect = canvasRt.rect;
            bool insideCanvas = localInCanvas.x >= canvasRect.xMin - 40f && localInCanvas.x <= canvasRect.xMax + 40f &&
                                localInCanvas.y >= canvasRect.yMin - 40f && localInCanvas.y <= canvasRect.yMax + 40f;
            if (!insideCanvas) return false;

            if (_cachedButtons != null)
            {
                for (int i = 0; i < _cachedButtons.Length; i++)
                {
                    var btn = _cachedButtons[i];
                    if (btn == null || !btn.gameObject.activeInHierarchy || !btn.interactable) continue;
                    var brt = btn.transform as RectTransform;
                    if (brt == null) continue;

                    Vector3 localInBtn = brt.InverseTransformPoint(hitWorldPos);
                    if (brt.rect.Contains(new Vector2(localInBtn.x, localInBtn.y)))
                    {
                        hitButton = btn;
                        break;
                    }
                }
            }

            return true;
        }

        private Button FindDirectPokeButton(Vector3 handPos, out Vector3 hitPoint)
        {
            hitPoint = Vector3.zero;
            if (_cachedButtons == null) return null;

            for (int i = 0; i < _cachedButtons.Length; i++)
            {
                var btn = _cachedButtons[i];
                if (btn == null || !btn.gameObject.activeInHierarchy || !btn.interactable) continue;
                var brt = btn.transform as RectTransform;
                if (brt == null) continue;

                Vector3 localPos = brt.InverseTransformPoint(handPos);
                float worldZDist = Mathf.Abs(localPos.z) * brt.lossyScale.z;
                if (worldZDist <= directPokeDistance && brt.rect.Contains(new Vector2(localPos.x, localPos.y)))
                {
                    hitPoint = brt.TransformPoint(new Vector3(localPos.x, localPos.y, 0f));
                    return btn;
                }
            }
            return null;
        }

        private void UpdateButtonHoverVisuals(HashSet<Button> hovered)
        {
            if (_cachedButtons == null) return;
            foreach (var btn in _cachedButtons)
            {
                if (btn == null) continue;
                bool isHovered = hovered.Contains(btn);
                if (_baseButtonScales.TryGetValue(btn, out var baseScale))
                {
                    Vector3 targetScale = isHovered ? baseScale * 1.06f : baseScale;
                    btn.transform.localScale = Vector3.Lerp(btn.transform.localScale, targetScale, Time.unscaledDeltaTime * 16f);
                }
                if (btn.targetGraphic != null && _baseButtonColors.TryGetValue(btn, out var baseCol))
                {
                    Color targetCol = isHovered ? Color.Lerp(baseCol, Color.white, 0.32f) : baseCol;
                    btn.targetGraphic.color = Color.Lerp(btn.targetGraphic.color, targetCol, Time.unscaledDeltaTime * 16f);
                }
            }
        }

        private void ResetAllButtonVisuals()
        {
            foreach (var kv in _baseButtonScales)
            {
                if (kv.Key != null) kv.Key.transform.localScale = kv.Value;
            }
            foreach (var kv in _baseButtonColors)
            {
                if (kv.Key != null && kv.Key.targetGraphic != null) kv.Key.targetGraphic.color = kv.Value;
            }
        }

        private void SetPointersVisible(bool visible)
        {
            _pointersVisible = visible;
            for (int i = 0; i < _hands.Count; i++)
            {
                if (_hands[i].line != null) _hands[i].line.enabled = visible;
                if (_hands[i].cursorDot != null && !visible) _hands[i].cursorDot.SetActive(false);
                if (!visible) _hands[i].hoveredButton = null;
            }
        }

        private bool IsHandSelectPressed(bool isLeft)
        {
            _xrDevices.Clear();
            var handChar = isLeft ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right;
            InputDevices.GetDevicesWithCharacteristics(handChar | InputDeviceCharacteristics.Controller, _xrDevices);
            foreach (var dev in _xrDevices)
            {
                if (dev.TryGetFeatureValue(CommonUsages.trigger, out float trig) && trig > 0.55f)
                    return true;
                if (dev.TryGetFeatureValue(CommonUsages.triggerButton, out bool trigBtn) && trigBtn)
                    return true;
                if (dev.TryGetFeatureValue(CommonUsages.primaryButton, out bool prim) && prim)
                    return true;
                if (dev.TryGetFeatureValue(CommonUsages.grip, out float grip) && grip > 0.72f)
                    return true;
            }
            return false;
        }

        private void SendHandHaptic(bool isLeft, float amplitude, float duration)
        {
            _xrDevices.Clear();
            var handChar = isLeft ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right;
            InputDevices.GetDevicesWithCharacteristics(handChar | InputDeviceCharacteristics.Controller, _xrDevices);
            foreach (var dev in _xrDevices)
            {
                if (dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                {
                    dev.SendHapticImpulse(0, amplitude, duration);
                }
            }
        }
    }
}

