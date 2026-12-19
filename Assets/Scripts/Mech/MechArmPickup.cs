using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace MechVR
{

    public class MechArmPickup : MonoBehaviour
    {
        public static readonly List<MechArmPickup> ActivePickups = new List<MechArmPickup>();

        [Header("Module Settings")]
        [SerializeField] private ArmModuleType moduleType = ArmModuleType.HeavyTitan;
        [SerializeField] private float interactRadius = 7.5f;
        [SerializeField] private float handReachRadius = 4.6f;
        [SerializeField] private bool showWorldLabel = false;

        [Header("Animation")]
        [SerializeField] private float bobHeight = 0.30f;
        [SerializeField] private float spinSpeed = 42f;

        private Transform _visualPivot;
        private TextMeshPro _label;
        private MechHealth _playerHealth;
        private Vector3 _baseVisualLocalPos;
        private bool _consumed;
        private bool _leftTriggerWasPressed;
        private bool _rightTriggerWasPressed;
        private readonly List<UnityEngine.XR.InputDevice> _xrDevices = new List<UnityEngine.XR.InputDevice>();

        public ArmModuleType ModuleType => moduleType;
        public event System.Action<MechArmPickup> OnConsumed;

        private void OnEnable()
        {
            if (!ActivePickups.Contains(this)) ActivePickups.Add(this);
        }

        private void OnDisable()
        {
            ActivePickups.Remove(this);
        }

        public void GetScannerInfo(out string title, out string detail, out Color accent)
        {
            GetModuleColors(out _, out accent, out string statsLine);
            title = $"РУКА: {MechArmHealth.GetModuleShortName(moduleType)}";
            detail = $"{statsLine} | Л/П КУРОК";
        }

        public static MechArmPickup Spawn(Vector3 groundPosition, ArmModuleType type, Transform parent = null)
        {
            var root = new GameObject($"Pickup_Arm_{type}");
            root.transform.position = groundPosition;
            if (parent != null) root.transform.SetParent(parent, true);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 3.6f, 0f);
            col.size = new Vector3(3.4f, 4.2f, 3.4f);
            col.isTrigger = true;

            var pickup = root.AddComponent<MechArmPickup>();
            pickup.moduleType = type;
            pickup.BuildVisuals();
            return pickup;
        }

        private void Start()
        {
            if (_visualPivot == null) BuildVisuals();
            var chassis = GameObject.Find("MechChassis");
            if (chassis != null) _playerHealth = chassis.GetComponent<MechHealth>();
        }

        private void GetModuleColors(out Color armor, out Color accent, out string statsLine)
        {
            switch (moduleType)
            {
                case ArmModuleType.HeavyTitan:
                    armor = new Color(0.24f, 0.20f, 0.14f);
                    accent = new Color(1.0f, 0.62f, 0.10f);
                    statsLine = "550 ОЗ | 1.55x УДАР";
                    break;
                case ArmModuleType.OverclockedPlasma:
                    armor = new Color(0.10f, 0.08f, 0.24f);
                    accent = new Color(0.92f, 0.16f, 1.0f);
                    statsLine = "320 ОЗ | 1.85x ПЛАЗМА";
                    break;
                default:
                    armor = new Color(0.09f, 0.11f, 0.15f);
                    accent = new Color(0.08f, 0.94f, 1.0f);
                    statsLine = "350 ОЗ | БАЛАНС";
                    break;
            }
        }

        private void BuildVisuals()
        {
            GetModuleColors(out Color armorCol, out Color accentCol, out _);

            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? litShader;

            Material MakeLit(Color c, float met, float sm, Color? em = null)
            {
                var m = new Material(litShader);
                m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", met);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
                if (em.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", em.Value); }
                return m;
            }

            Material MakeUnlit(Color c)
            {
                var m = new Material(unlitShader);
                m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                return m;
            }

            var baseSteel = MakeLit(new Color(0.08f, 0.09f, 0.12f), 0.65f, 0.5f);
            var armorMat = MakeLit(armorCol, 0.68f, 0.62f);
            var glowMat = MakeLit(accentCol, 0.15f, 0.85f, accentCol * 2.4f);
            var frameMat = MakeLit(new Color(0.14f, 0.16f, 0.20f), 0.75f, 0.55f);
            var beamMat = MakeUnlit(accentCol);

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "ArmDockBase";
            Destroy(pad.GetComponent<Collider>());
            pad.transform.SetParent(transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            pad.transform.localScale = new Vector3(3.8f, 0.14f, 3.8f);
            pad.GetComponent<Renderer>().sharedMaterial = baseSteel;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "ArmDockRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            ring.transform.localScale = new Vector3(3.3f, 0.05f, 3.3f);
            ring.GetComponent<Renderer>().sharedMaterial = glowMat;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "ArmBeaconBeam";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            beam.transform.localPosition = new Vector3(0f, 10.5f, 0f);
            beam.transform.localScale = new Vector3(0.10f, 10.5f, 0.10f);
            beam.GetComponent<Renderer>().sharedMaterial = beamMat;

            _visualPivot = new GameObject("ArmVisualPivot").transform;
            _visualPivot.SetParent(transform, false);
            _visualPivot.localPosition = new Vector3(0f, 3.7f, 0f);
            _baseVisualLocalPos = _visualPivot.localPosition;

            var realArmPrefab = Resources.Load<GameObject>($"VanguardArms/PickupVisual_{moduleType}");
            if (realArmPrefab != null)
            {
                var inst = Instantiate(realArmPrefab, _visualPivot);
                inst.name = $"Real3DArm_{moduleType}";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * 0.62f;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }
            else
            {
                void AddPart(string n, PrimitiveType pt, Vector3 pos, Vector3 scl, Material mat, Vector3? euler = null)
                {
                    var g = GameObject.CreatePrimitive(pt);
                    g.name = n;
                    Destroy(g.GetComponent<Collider>());
                    g.transform.SetParent(_visualPivot, false);
                    g.transform.localPosition = pos;
                    g.transform.localScale = scl;
                    if (euler.HasValue) g.transform.localEulerAngles = euler.Value;
                    g.GetComponent<Renderer>().sharedMaterial = mat;
                }

                float bulk = moduleType == ArmModuleType.HeavyTitan ? 1.22f : 1.0f;
                AddPart("ElbowJoint", PrimitiveType.Sphere, new Vector3(0f, -1.35f, 0f), Vector3.one * (0.78f * bulk), frameMat);
                AddPart("ForearmArmor", PrimitiveType.Cube, new Vector3(0f, -0.25f, 0f), new Vector3(0.70f * bulk, 1.85f, 0.72f * bulk), armorMat);
                AddPart("ForearmGlowStrip", PrimitiveType.Cube, new Vector3(0f, -0.25f, 0.39f * bulk), new Vector3(0.28f, 1.55f, 0.08f), glowMat);
                AddPart("WristCuff", PrimitiveType.Cube, new Vector3(0f, 0.72f, 0f), new Vector3(0.82f * bulk, 0.30f, 0.82f * bulk), frameMat);
                AddPart("Palm", PrimitiveType.Cube, new Vector3(0f, 1.25f, 0f), new Vector3(0.82f * bulk, 0.78f, 0.46f * bulk), armorMat);
                AddPart("KnuckleGlow", PrimitiveType.Cube, new Vector3(0f, 1.48f, 0.26f * bulk), new Vector3(0.76f * bulk, 0.22f, 0.10f), glowMat);

                for (int f = 0; f < 4; f++)
                {
                    float fx = (-0.27f + f * 0.18f) * bulk;
                    AddPart($"Finger_{f}", PrimitiveType.Cube, new Vector3(fx, 1.85f, 0.05f), new Vector3(0.13f, 0.46f, 0.20f), frameMat, new Vector3(14f, 0f, 0f));
                }
            }

            var lightGo = new GameObject("ArmModuleLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 4.0f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = accentCol;
            l.range = 15f;
            l.intensity = 26f;

            if (showWorldLabel)
            {
                var lblGo = new GameObject("ArmLabel");
                lblGo.transform.SetParent(transform, false);
                lblGo.transform.localPosition = new Vector3(0f, 6.7f, 0f);
                _label = lblGo.AddComponent<TextMeshPro>();
                _label.fontSize = 8.2f;
                _label.fontStyle = FontStyles.Bold;
                _label.alignment = TextAlignmentOptions.Center;
                _label.textWrappingMode = TextWrappingModes.NoWrap;
                _label.color = Color.white;
                UpdateLabelText(inRange: false);
            }
        }

        private void UpdateLabelText(bool inRange)
        {
            if (_label == null) return;
            GetModuleColors(out _, out Color accentCol, out string statsLine);
            string hex = ColorUtility.ToHtmlStringRGB(accentCol);
            string name = MechArmHealth.GetModuleShortName(moduleType);
            string hint = inRange
                ? "<color=#1AF594>Л-КУРОК: ЛЕВАЯ   |   П-КУРОК: ПРАВАЯ</color>"
                : "<color=#B8C8E0>ПОДОЙДИТЕ И НАЖМИТЕ КУРОК</color>";

            _label.text = $"МОДУЛЬ РУКИ: <color=#{hex}>{name}</color>\n<size=72%>{statsLine}</size>\n<size=60%>{hint}</size>";
        }

        public bool TrySwapArm(MechArmHealth targetArm)
        {
            if (_consumed || targetArm == null) return false;
            ConsumeAndInstall(targetArm);
            return true;
        }

        private void ConsumeAndInstall(MechArmHealth targetArm)
        {
            _consumed = true;
            targetArm.InstallArmModule(moduleType);
            OnConsumed?.Invoke(this);
            Destroy(gameObject);
        }

        private bool IsVrTriggerPressedThisFrame(bool isLeft, ref bool wasPressed)
        {
            bool pressed = false;

            var targetArm = _playerHealth != null ? (isLeft ? _playerHealth.LeftArmHealth : _playerHealth.RightArmHealth) : null;
            if (targetArm != null && targetArm.ArmController != null && targetArm.ArmController.IsTriggerHeld)
            {
                pressed = true;
            }
            if (!pressed)
            {
                _xrDevices.Clear();
                var hand = isLeft ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right;
                InputDevices.GetDevicesWithCharacteristics(hand | InputDeviceCharacteristics.Controller, _xrDevices);
                foreach (var dev in _xrDevices)
                {
                    if ((dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool trig) && trig) ||
                        (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool grip) && grip))
                    {
                        pressed = true;
                        break;
                    }
                }
            }

            bool edge = pressed && !wasPressed;
            wasPressed = pressed;
            return edge;
        }

        private bool CanVrTriggerEquipArm(MechArmHealth arm)
        {
            if (arm == null) return false;

            if (arm.IsSevered) return true;

            var ctrl = arm.ArmController;
            if (ctrl != null && ctrl.HandTransform != null)
            {
                Vector3 moduleCenter = transform.position + Vector3.up * 3.6f;
                if (Vector3.Distance(ctrl.HandTransform.position, moduleCenter) <= handReachRadius)
                    return true;
            }
            return ctrl == null || ctrl.HeldWeapon == null || ctrl.HeldWeapon.Kind != WeaponKind.Firearm;
        }

        private void Update()
        {
            if (_consumed) return;

            if (_visualPivot != null)
            {
                _visualPivot.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
                _visualPivot.localPosition = _baseVisualLocalPos + Vector3.up * (Mathf.Sin(Time.time * 2.2f) * bobHeight);
            }

            if (_label != null && Camera.main != null)
            {
                var t = _label.transform;
                t.rotation = Quaternion.LookRotation(t.position - Camera.main.transform.position);
            }

            if (_playerHealth == null)
            {
                var chassis = GameObject.Find("MechChassis");
                if (chassis != null) _playerHealth = chassis.GetComponent<MechHealth>();
                if (_playerHealth == null) return;
            }

            Vector3 pPos = _playerHealth.transform.position;
            float flatDist = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(transform.position.x, transform.position.z));
            bool inRange = flatDist <= interactRadius;
            UpdateLabelText(inRange);

            bool leftVrEdge = IsVrTriggerPressedThisFrame(isLeft: true, ref _leftTriggerWasPressed);
            bool rightVrEdge = IsVrTriggerPressedThisFrame(isLeft: false, ref _rightTriggerWasPressed);

            if (!inRange) return;

            var leftArm = _playerHealth.LeftArmHealth;
            var rightArm = _playerHealth.RightArmHealth;

            if (leftVrEdge && CanVrTriggerEquipArm(leftArm))
            {
                ConsumeAndInstall(leftArm);
                return;
            }
            if (rightVrEdge && CanVrTriggerEquipArm(rightArm))
            {
                ConsumeAndInstall(rightArm);
                return;
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame && leftArm != null)
                {
                    ConsumeAndInstall(leftArm);
                    return;
                }
                if (kb.digit2Key.wasPressedThisFrame && rightArm != null)
                {
                    ConsumeAndInstall(rightArm);
                    return;
                }
                if (kb.gKey.wasPressedThisFrame)
                {
                    if (leftArm != null && leftArm.IsSevered)
                    {
                        ConsumeAndInstall(leftArm);
                        return;
                    }
                    if (rightArm != null && rightArm.IsSevered)
                    {
                        ConsumeAndInstall(rightArm);
                        return;
                    }
                    if (leftArm != null)
                    {
                        ConsumeAndInstall(leftArm);
                        return;
                    }
                }
            }
        }
    }
}

