using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MechVR
{

    public class MechRepairPickup : MonoBehaviour
    {
        public static readonly List<MechRepairPickup> ActivePickups = new List<MechRepairPickup>();

        [Header("Repair Values")]
        [SerializeField] private float coreHealAmount = 350f;
        [SerializeField] private float armHealAmount = 175f;
        [SerializeField] private float pickupRadius = 5.8f;
        [SerializeField] private bool showWorldLabel = false;

        [Header("Animation")]
        [SerializeField] private float bobHeight = 0.35f;
        [SerializeField] private float spinSpeed = 55f;

        private Transform _visualPivot;
        private TextMeshPro _label;
        private MechHealth _playerHealth;
        private Vector3 _baseVisualLocalPos;
        private bool _consumed;

        public float CoreHealAmount => coreHealAmount;
        public float ArmHealAmount => armHealAmount;

        public event System.Action<MechRepairPickup> OnConsumed;

        private void OnEnable()
        {
            if (!ActivePickups.Contains(this)) ActivePickups.Add(this);
        }

        private void OnDisable()
        {
            ActivePickups.Remove(this);
        }

        public static MechRepairPickup Spawn(Vector3 groundPosition, Transform parent = null, float coreHeal = 350f, float armHeal = 175f)
        {
            var root = new GameObject("Pickup_RepairKit");
            root.transform.position = groundPosition;
            if (parent != null) root.transform.SetParent(parent, true);

            var pickup = root.AddComponent<MechRepairPickup>();
            pickup.coreHealAmount = coreHeal;
            pickup.armHealAmount = armHeal;
            pickup.BuildVisuals();
            return pickup;
        }

        private void Start()
        {
            if (_visualPivot == null) BuildVisuals();
            var chassis = GameObject.Find("MechChassis");
            if (chassis != null) _playerHealth = chassis.GetComponent<MechHealth>();
        }

        private void BuildVisuals()
        {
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

            Color healGreen = new Color(0.10f, 0.96f, 0.58f);
            var darkCase = MakeLit(new Color(0.08f, 0.11f, 0.14f), 0.6f, 0.55f);
            var whiteTrim = MakeLit(new Color(0.82f, 0.90f, 0.94f), 0.35f, 0.65f);
            var neonGreen = MakeLit(healGreen, 0.15f, 0.85f, healGreen * 2.4f);
            var beaconMat = MakeUnlit(new Color(0.10f, 0.96f, 0.58f, 1f));

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "RepairPadBase";
            Destroy(pad.GetComponent<Collider>());
            pad.transform.SetParent(transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            pad.transform.localScale = new Vector3(3.6f, 0.12f, 3.6f);
            pad.GetComponent<Renderer>().sharedMaterial = darkCase;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "RepairPadGlow";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            ring.transform.localScale = new Vector3(3.1f, 0.05f, 3.1f);
            ring.GetComponent<Renderer>().sharedMaterial = neonGreen;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "RepairBeaconBeam";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            beam.transform.localPosition = new Vector3(0f, 9.0f, 0f);
            beam.transform.localScale = new Vector3(0.12f, 9.0f, 0.12f);
            beam.GetComponent<Renderer>().sharedMaterial = beaconMat;

            _visualPivot = new GameObject("RepairCratePivot").transform;
            _visualPivot.SetParent(transform, false);
            _visualPivot.localPosition = new Vector3(0f, 3.2f, 0f);
            _baseVisualLocalPos = _visualPivot.localPosition;

            void AddPart(string n, PrimitiveType pt, Vector3 pos, Vector3 scl, Material mat)
            {
                var g = GameObject.CreatePrimitive(pt);
                g.name = n;
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(_visualPivot, false);
                g.transform.localPosition = pos;
                g.transform.localScale = scl;
                g.GetComponent<Renderer>().sharedMaterial = mat;
            }

            AddPart("CrateCore", PrimitiveType.Cube, Vector3.zero, new Vector3(1.8f, 1.35f, 1.4f), darkCase);
            AddPart("CrateTrimTop", PrimitiveType.Cube, new Vector3(0f, 0.72f, 0f), new Vector3(1.92f, 0.18f, 1.52f), whiteTrim);
            AddPart("CrateTrimBot", PrimitiveType.Cube, new Vector3(0f, -0.72f, 0f), new Vector3(1.92f, 0.18f, 1.52f), whiteTrim);

            AddPart("CrossFrontV", PrimitiveType.Cube, new Vector3(0f, 0f, 0.74f), new Vector3(0.28f, 0.92f, 0.08f), neonGreen);
            AddPart("CrossFrontH", PrimitiveType.Cube, new Vector3(0f, 0f, 0.74f), new Vector3(0.92f, 0.28f, 0.08f), neonGreen);
            AddPart("CrossBackV", PrimitiveType.Cube, new Vector3(0f, 0f, -0.74f), new Vector3(0.28f, 0.92f, 0.08f), neonGreen);
            AddPart("CrossBackH", PrimitiveType.Cube, new Vector3(0f, 0f, -0.74f), new Vector3(0.92f, 0.28f, 0.08f), neonGreen);

            var lightGo = new GameObject("RepairLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.5f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = healGreen;
            l.range = 14f;
            l.intensity = 24f;

            if (showWorldLabel)
            {

                var lblGo = new GameObject("RepairLabel");
                lblGo.transform.SetParent(transform, false);
                lblGo.transform.localPosition = new Vector3(0f, 5.8f, 0f);
                _label = lblGo.AddComponent<TextMeshPro>();
                _label.text = $"РЕМНАБОР\n<color=#1AF594>+{Mathf.RoundToInt(coreHealAmount)} ОЗ  /  +{Mathf.RoundToInt(armHealAmount)} РУКИ</color>";
                _label.fontSize = 8.5f;
                _label.fontStyle = FontStyles.Bold;
                _label.alignment = TextAlignmentOptions.Center;
                _label.textWrappingMode = TextWrappingModes.NoWrap;
                _label.color = Color.white;
            }
        }

        private void Update()
        {
            if (_consumed) return;

            if (_visualPivot != null)
            {
                _visualPivot.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
                _visualPivot.localPosition = _baseVisualLocalPos + Vector3.up * (Mathf.Sin(Time.time * 2.6f) * bobHeight);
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
            if (flatDist <= pickupRadius)
            {
                if (_playerHealth.ApplyRepairKit(coreHealAmount, armHealAmount))
                {
                    _consumed = true;
                    OnConsumed?.Invoke(this);
                    Destroy(gameObject);
                }
            }
        }
    }
}

