using System.Collections.Generic;
using UnityEngine;

namespace MechVR
{
    public enum ArmModuleType
    {
        StandardCyber = 0,
        HeavyTitan = 1,
        OverclockedPlasma = 2
    }

    [System.Serializable]
    public class ModularArmVisualSet
    {
        public ArmModuleType moduleType;
        public GameObject upperVisual;
        public GameObject forearmVisual;
        public GameObject handVisual;
    }

    public class MechArmHealth : MonoBehaviour
    {
        [Header("Arm Stats")]
        [SerializeField] private string armLabel = "Л-РУКА";
        [SerializeField] private bool isLeftArm = true;
        [SerializeField] private float maxHp = 350f;
        [SerializeField] private ArmModuleType currentModule = ArmModuleType.StandardCyber;

        [Header("References")]
        [SerializeField] private MechArmController armController;
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private MechBhapticsFeedback bhapticsFeedback;
        [SerializeField] private Transform detachableSegment;
        [SerializeField] private Transform handSegment;
        [SerializeField] private Transform shoulderStump;
        [SerializeField] private ModularArmVisualSet[] modularArmSets;

        private bool HasModularVisuals => modularArmSets != null && modularArmSets.Length > 0;

        private float _currentHp;
        private bool _isSevered;
        private Renderer[] _armRenderers;
        private readonly Dictionary<Renderer, Color> _baseColors = new Dictionary<Renderer, Color>();
        private readonly Dictionary<Renderer, Color> _baseEmissions = new Dictionary<Renderer, Color>();
        private Vector3 _baseElbowScale = Vector3.one;
        private Vector3 _baseHandScale = Vector3.one;
        private GameObject _stumpGlowObj;
        private float _flashTimer;
        private float _healFlashTimer;
        private bool _hasDamageGlowActive;

        public string ArmLabel => armLabel;
        public bool IsLeftArm => isLeftArm;
        public float CurrentHp => _currentHp;
        public float MaxHp => maxHp;
        public float NormalizedHp => maxHp > 0.01f ? Mathf.Clamp01(_currentHp / maxHp) : 0f;
        public bool IsSevered => _isSevered;
        public ArmModuleType CurrentModule => currentModule;
        public MechArmController ArmController => armController;

        public event System.Action<MechArmHealth> OnArmSevered;
        public event System.Action<MechArmHealth, ArmModuleType> OnArmInstalled;

        private void Awake()
        {
            _currentHp = maxHp;
            if (armController == null) armController = GetComponent<MechArmController>();
            if (detachableSegment != null) _baseElbowScale = detachableSegment.localScale;
            if (handSegment != null) _baseHandScale = handSegment.localScale;
            if (HasModularVisuals) ApplyModularArmSet(currentModule, visible: true);
            CacheRenderers();
        }

        public void ConfigureModularArmSets(ModularArmVisualSet[] sets)
        {
            modularArmSets = sets;
            if (HasModularVisuals) ApplyModularArmSet(currentModule, visible: !_isSevered);
            CacheRenderers();
        }

        private void ApplyModularArmSet(ArmModuleType activeType, bool visible)
        {
            if (!HasModularVisuals) return;
            for (int i = 0; i < modularArmSets.Length; i++)
            {
                var set = modularArmSets[i];
                if (set == null) continue;
                bool on = visible && set.moduleType == activeType;
                if (set.upperVisual != null) set.upperVisual.SetActive(on);
                if (set.forearmVisual != null) set.forearmVisual.SetActive(on);
                if (set.handVisual != null) set.handVisual.SetActive(on);
            }
        }

        private ModularArmVisualSet GetActiveModularSet()
        {
            if (!HasModularVisuals) return null;
            for (int i = 0; i < modularArmSets.Length; i++)
                if (modularArmSets[i] != null && modularArmSets[i].moduleType == currentModule)
                    return modularArmSets[i];
            return modularArmSets[0];
        }

        private void CacheRenderers()
        {
            var list = new List<Renderer>();
            if (HasModularVisuals)
            {
                var active = GetActiveModularSet();
                if (active != null)
                {
                    if (active.upperVisual != null) list.AddRange(active.upperVisual.GetComponentsInChildren<Renderer>(true));
                    if (active.forearmVisual != null) list.AddRange(active.forearmVisual.GetComponentsInChildren<Renderer>(true));
                    if (active.handVisual != null) list.AddRange(active.handVisual.GetComponentsInChildren<Renderer>(true));
                }
            }
            else
            {
                if (detachableSegment != null) list.AddRange(detachableSegment.GetComponentsInChildren<Renderer>(true));
                if (handSegment != null) list.AddRange(handSegment.GetComponentsInChildren<Renderer>(true));
            }
            _armRenderers = list.ToArray();
            _baseColors.Clear();
            _baseEmissions.Clear();

            foreach (var r in _armRenderers)
            {
                if (r == null || r.sharedMaterial == null) continue;
                var m = r.sharedMaterial;
                Color bc = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
                Color ec = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                _baseColors[r] = bc;
                _baseEmissions[r] = ec;
            }
        }

        private void Update()
        {

            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (isLeftArm && kb.kKey.wasPressedThisFrame) TakeDamage(120f);
                if (!isLeftArm && kb.lKey.wasPressedThisFrame) TakeDamage(120f);
            }

            if (_isSevered) return;

            if (_healFlashTimer > 0f)
            {
                _healFlashTimer -= Time.deltaTime;
                _hasDamageGlowActive = true;
                SetDamageEmission(_healFlashTimer > 0f ? new Color(0.08f, 0.96f, 0.72f) * 2.0f : GetCriticalGlow());
            }
            else if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                _hasDamageGlowActive = true;
                SetDamageEmission(_flashTimer > 0f ? new Color(1.0f, 0.15f, 0.05f) * 2.5f : GetCriticalGlow());
            }
            else if (NormalizedHp < 0.45f)
            {
                _hasDamageGlowActive = true;
                SetDamageEmission(GetCriticalGlow());
            }
            else if (_hasDamageGlowActive)
            {
                _hasDamageGlowActive = false;
                RestoreModuleEmission();
            }
        }

        private Color GetCriticalGlow()
        {
            if (NormalizedHp >= 0.45f) return Color.black;
            float pulse = (Mathf.Sin(Time.time * 10f) * 0.5f + 0.5f) * 1.4f;
            return new Color(1.0f, 0.25f, 0.05f) * pulse;
        }

        public void TakeDamage(float amount)
        {
            if (_isSevered || amount <= 0f) return;

            _currentHp = Mathf.Max(0f, _currentHp - amount);
            _flashTimer = 0.18f;

            if (detachableSegment != null)
            {
                FloatingDamageText.Spawn(detachableSegment.position + Vector3.up * 0.5f, Mathf.RoundToInt(amount), _currentHp <= 0f);
            }

            if (_currentHp <= 0f)
            {
                SeverArm();
            }
        }

        public bool HealArm(float amount)
        {
            if (_isSevered || amount <= 0f || _currentHp >= maxHp - 0.1f) return false;
            _currentHp = Mathf.Min(maxHp, _currentHp + amount);
            _healFlashTimer = 0.35f;
            return true;
        }

        private void SeverArm()
        {
            if (_isSevered) return;
            _isSevered = true;

            if (armController != null)
            {
                armController.DisableDueToDamage();
            }

            if (platformFeedback != null)
            {
                float sideSign = isLeftArm ? -1f : 1f;
                platformFeedback.AddImpulse(pitchImpulse: -10f, rollImpulse: sideSign * 14f, verticalBob: 1.6f);
            }

            if (bhapticsFeedback != null)
            {
                bhapticsFeedback.PlayArmSevered(isLeftArm);
            }
            MechSoundManager.Play2D(MechSfx.ArmSevered, 0.95f, 0.05f);

            if (HasModularVisuals)
            {
                SpawnSeveredDebris();
                ApplyModularArmSet(currentModule, visible: false);
            }
            else
            {
                if (detachableSegment != null)
                {
                    SpawnSeveredDebris();
                    detachableSegment.gameObject.SetActive(false);
                }
                if (handSegment != null)
                {
                    handSegment.gameObject.SetActive(false);
                }
            }

            if (shoulderStump != null && _stumpGlowObj == null)
            {
                _stumpGlowObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _stumpGlowObj.name = "SeveredStumpGlow";
                _stumpGlowObj.transform.SetParent(shoulderStump, false);
                _stumpGlowObj.transform.localPosition = HasModularVisuals ? Vector3.zero : new Vector3(0f, 0f, 1.8f);
                _stumpGlowObj.transform.localScale = Vector3.one * 0.72f;
                var c = _stumpGlowObj.GetComponent<Collider>();
                if (c != null) Destroy(c);
                var r = _stumpGlowObj.GetComponent<Renderer>();
                r.material.color = new Color(1.0f, 0.18f, 0.08f);
                r.material.EnableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", new Color(1.0f, 0.18f, 0.08f) * 3.0f);
            }

            OnArmSevered?.Invoke(this);
        }

        private void SpawnSeveredDebris()
        {
            Transform anchor = (HasModularVisuals && shoulderStump != null) ? shoulderStump : detachableSegment;
            if (anchor == null) return;

            var debrisRoot = new GameObject($"{armLabel}_SeveredDebris");
            debrisRoot.transform.position = anchor.position;
            debrisRoot.transform.rotation = anchor.rotation;

            if (HasModularVisuals)
            {
                var active = GetActiveModularSet();
                if (active != null)
                {
                    void ClonePart(GameObject src, string nm)
                    {
                        if (src == null) return;
                        var cl = Instantiate(src, debrisRoot.transform);
                        cl.name = nm;
                        cl.SetActive(true);
                        cl.transform.position = src.transform.position;
                        cl.transform.rotation = src.transform.rotation;
                        cl.transform.localScale = src.transform.lossyScale;
                    }
                    ClonePart(active.upperVisual,   "DebrisUpperArm");
                    ClonePart(active.forearmVisual, "DebrisForearm");
                    ClonePart(active.handVisual,    "DebrisHand");
                }
            }
            else
            {
                var elbowClone = Instantiate(detachableSegment.gameObject, debrisRoot.transform);
                elbowClone.name = "DebrisElbow";
                elbowClone.transform.localPosition = Vector3.zero;
                elbowClone.transform.localRotation = Quaternion.identity;

                if (handSegment != null)
                {
                    var handClone = Instantiate(handSegment.gameObject, debrisRoot.transform);
                    handClone.name = "DebrisHand";
                    handClone.transform.position = handSegment.position;
                    handClone.transform.rotation = handSegment.rotation;
                }
            }

            foreach (var rbChild in debrisRoot.GetComponentsInChildren<Rigidbody>(true)) Destroy(rbChild);
            foreach (var colChild in debrisRoot.GetComponentsInChildren<Collider>(true)) Destroy(colChild);

            var col = debrisRoot.AddComponent<BoxCollider>();
            col.size = new Vector3(0.8f, 0.8f, 2.8f);
            col.center = new Vector3(0f, 0f, 1.4f);

            var rb = debrisRoot.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.mass = 40f;

            float sideSign = isLeftArm ? -1f : 1f;
            Vector3 ejectDir = transform.right * (sideSign * 11f) + Vector3.up * 8.5f + transform.forward * 5f;
            rb.linearVelocity = ejectDir;
            rb.angularVelocity = new Vector3(Random.Range(-6f, 6f), Random.Range(-6f, 6f), sideSign * 7f);

            Destroy(debrisRoot, 12f);
        }

        public void InstallArmModule(ArmModuleType moduleType)
        {
            bool wasSevered = _isSevered;

            if (HasModularVisuals && !wasSevered && detachableSegment != null)
            {
                SpawnSeveredDebris();
            }

            currentModule = moduleType;
            _isSevered = false;

            if (_stumpGlowObj != null)
            {
                Destroy(_stumpGlowObj);
                _stumpGlowObj = null;
            }

            if (detachableSegment != null) detachableSegment.gameObject.SetActive(true);
            if (handSegment != null) handSegment.gameObject.SetActive(true);

            float punchMult = 1.0f;
            float smoothScale = 1.0f;
            Vector3 scaleMod = Vector3.one;
            Color armorTint = new Color(0.09f, 0.10f, 0.14f);
            Color glowTint = new Color(0.08f, 0.94f, 1.0f);

            switch (moduleType)
            {
                case ArmModuleType.HeavyTitan:
                    maxHp = 550f;
                    punchMult = 1.55f;
                    smoothScale = 1.15f;
                    scaleMod = new Vector3(1.24f, 1.24f, 1.04f);
                    armorTint = new Color(0.24f, 0.20f, 0.14f);
                    glowTint = new Color(1.0f, 0.62f, 0.10f);
                    break;

                case ArmModuleType.OverclockedPlasma:
                    maxHp = 320f;
                    punchMult = 1.85f;
                    smoothScale = 0.72f;
                    scaleMod = new Vector3(0.95f, 0.95f, 1.08f);
                    armorTint = new Color(0.10f, 0.08f, 0.24f);
                    glowTint = new Color(0.92f, 0.16f, 1.0f);
                    break;

                default:
                    maxHp = 350f;
                    punchMult = 1.0f;
                    smoothScale = 1.0f;
                    scaleMod = Vector3.one;
                    armorTint = new Color(0.09f, 0.10f, 0.14f);
                    glowTint = new Color(0.08f, 0.94f, 1.0f);
                    break;
            }

            _currentHp = maxHp;
            _healFlashTimer = 0.45f;

            if (HasModularVisuals)
            {
                ApplyModularArmSet(moduleType, visible: true);
                var activeSet = GetActiveModularSet();
                if (activeSet != null)
                {
                    Vector3 visScale = moduleType == ArmModuleType.HeavyTitan
                        ? new Vector3(1.16f, 1.16f, 1.03f)
                        : (moduleType == ArmModuleType.OverclockedPlasma ? new Vector3(0.95f, 0.95f, 1.06f) : Vector3.one);
                    if (activeSet.upperVisual != null) activeSet.upperVisual.transform.localScale = visScale;
                    if (activeSet.forearmVisual != null) activeSet.forearmVisual.transform.localScale = visScale;
                    if (activeSet.handVisual != null) activeSet.handVisual.transform.localScale = visScale;
                }
                CacheRenderers();
            }
            else
            {
                if (detachableSegment != null) detachableSegment.localScale = Vector3.Scale(_baseElbowScale, scaleMod);
                if (handSegment != null) handSegment.localScale = Vector3.Scale(_baseHandScale, scaleMod);
                ApplyModuleVisuals(armorTint, glowTint);
            }

            if (armController != null)
            {
                armController.EnableAndApplyModule(moduleType, punchMult, smoothScale);
            }

            if (platformFeedback != null)
            {
                float sideSign = isLeftArm ? 1f : -1f;
                platformFeedback.AddImpulse(pitchImpulse: -4.0f, rollImpulse: sideSign * 5.0f, verticalBob: 0.65f);
            }
            if (bhapticsFeedback != null)
            {
                bhapticsFeedback.PlayArmAttached(isLeftArm);
            }
            MechSoundManager.Play2D(MechSfx.ArmAttached, 0.85f, 0.06f);

            Vector3 popupPos = detachableSegment != null ? detachableSegment.position + Vector3.up * 0.8f : transform.position + Vector3.up * 2f;
            string verb = wasSevered ? "ВОССТАНОВЛЕНА" : "ЗАМЕНЕНА";
            FloatingDamageText.SpawnText(popupPos, $"{armLabel} {verb}: {GetModuleShortName(moduleType)}!", glowTint);

            OnArmInstalled?.Invoke(this, moduleType);
        }

        public static string GetModuleShortName(ArmModuleType type)
        {
            switch (type)
            {
                case ArmModuleType.HeavyTitan: return "ТИТАН-РУКА";
                case ArmModuleType.OverclockedPlasma: return "ПЛАЗМА-РУКА";
                default: return "КИБЕР-РУКА";
            }
        }

        private void ApplyModuleVisuals(Color armorTint, Color glowTint)
        {
            if (_armRenderers == null) return;
            foreach (var r in _armRenderers)
            {
                if (r == null) continue;
                var mat = r.material;
                string n = r.gameObject.name.ToLowerInvariant();
                bool isGlowPart = n.Contains("glow") || n.Contains("knuckle") || n.Contains("band");
                if (isGlowPart)
                {
                    mat.color = glowTint;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", glowTint);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", glowTint * 2.2f);
                    _baseColors[r] = glowTint;
                    _baseEmissions[r] = glowTint * 2.2f;
                }
                else
                {
                    mat.color = armorTint;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", armorTint);
                    _baseColors[r] = armorTint;
                    _baseEmissions[r] = Color.black;
                }
            }
        }

        private void RestoreModuleEmission()
        {
            if (_armRenderers == null) return;
            foreach (var r in _armRenderers)
            {
                if (r == null) continue;
                if (_baseEmissions.TryGetValue(r, out var baseEm))
                {
                    if (baseEm.maxColorComponent > 0.01f)
                    {
                        r.material.EnableKeyword("_EMISSION");
                        r.material.SetColor("_EmissionColor", baseEm);
                    }
                    else
                    {
                        r.material.SetColor("_EmissionColor", Color.black);
                    }
                }
            }
        }

        private void SetDamageEmission(Color col)
        {
            if (_armRenderers == null) return;
            foreach (var r in _armRenderers)
            {
                if (r == null) continue;
                r.material.EnableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", col);
            }
        }
    }
}

