using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MechVR
{
    [Serializable]
    public struct MechPaintPreset
    {
        public string presetId;
        public string displayName;
        public Color primaryArmorColor;
        public Color secondaryArmorColor;
        public Color glowAccentColor;
        public Color uiSwatchColor;
        public Color uiAccentColor;
    }

    public class MechColorCustomizer : MonoBehaviour
    {
        public const string PrefKeyPaintIndex = "MechVR_PaintPresetIndex";

        [Header("Target Roots")]
        [SerializeField] private Transform giantMechRoot;
        [SerializeField] private Transform meshyMechRoot;
        [SerializeField] private bool allowKeyboardCycle = true;

        private static readonly MechPaintPreset[] DefaultPresets =
        {
            new MechPaintPreset
            {
                presetId = "vanguard",
                displayName = "АВАНГАРД",
                primaryArmorColor = Color.white,
                secondaryArmorColor = Color.white,
                glowAccentColor = new Color(0.06f, 0.94f, 1.00f),
                uiSwatchColor = new Color(0.90f, 0.94f, 0.98f),
                uiAccentColor = new Color(0.06f, 0.94f, 1.00f)
            },
            new MechPaintPreset
            {
                presetId = "eva01",
                displayName = "ЕВА-01",
                primaryArmorColor = new Color(0.46f, 0.24f, 0.78f),
                secondaryArmorColor = new Color(0.28f, 0.34f, 0.32f),
                glowAccentColor = new Color(0.32f, 1.00f, 0.16f),
                uiSwatchColor = new Color(0.48f, 0.22f, 0.84f),
                uiAccentColor = new Color(0.32f, 1.00f, 0.16f)
            },
            new MechPaintPreset
            {
                presetId = "crimson",
                displayName = "АЛЫЙ ШТОРМ",
                primaryArmorColor = new Color(0.88f, 0.14f, 0.18f),
                secondaryArmorColor = new Color(0.30f, 0.26f, 0.30f),
                glowAccentColor = new Color(1.00f, 0.76f, 0.10f),
                uiSwatchColor = new Color(0.90f, 0.16f, 0.20f),
                uiAccentColor = new Color(1.00f, 0.78f, 0.14f)
            },
            new MechPaintPreset
            {
                presetId = "stealth",
                displayName = "НОЧНОЙ ПРИЗРАК",
                primaryArmorColor = new Color(0.18f, 0.20f, 0.25f),
                secondaryArmorColor = new Color(0.12f, 0.13f, 0.17f),
                glowAccentColor = new Color(1.00f, 0.14f, 0.68f),
                uiSwatchColor = new Color(0.14f, 0.16f, 0.22f),
                uiAccentColor = new Color(1.00f, 0.16f, 0.70f)
            },
            new MechPaintPreset
            {
                presetId = "titan_gold",
                displayName = "ТИТАН-ЗОЛОТО",
                primaryArmorColor = new Color(0.96f, 0.72f, 0.22f),
                secondaryArmorColor = new Color(0.30f, 0.28f, 0.26f),
                glowAccentColor = new Color(1.00f, 0.42f, 0.06f),
                uiSwatchColor = new Color(0.94f, 0.70f, 0.20f),
                uiAccentColor = new Color(1.00f, 0.46f, 0.08f)
            },
            new MechPaintPreset
            {
                presetId = "arctic_cyber",
                displayName = "ЛЕДЯНОЙ КИБЕР",
                primaryArmorColor = new Color(0.18f, 0.56f, 0.96f),
                secondaryArmorColor = new Color(0.74f, 0.80f, 0.88f),
                glowAccentColor = new Color(0.38f, 0.96f, 1.00f),
                uiSwatchColor = new Color(0.18f, 0.56f, 0.96f),
                uiAccentColor = new Color(0.45f, 0.96f, 1.00f)
            }
        };

        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        private Material _primaryMatInstance;
        private Material _secondaryMatInstance;
        private Material _glowMatInstance;
        private Color _basePrimaryColor = Color.white;
        private Color _baseSecondaryColor = Color.white;
        private readonly List<Material> _meshyMatInstances = new List<Material>();
        private readonly List<Color> _meshyBaseColors = new List<Color>();

        private int _currentPresetIndex;
        private bool _materialsBound;
        private MechArmHealth[] _armHealths;

        public static int PresetCount => DefaultPresets.Length;
        public static MechPaintPreset GetPreset(int index)
        {
            if (DefaultPresets.Length == 0) return default;
            int clamped = ((index % DefaultPresets.Length) + DefaultPresets.Length) % DefaultPresets.Length;
            return DefaultPresets[clamped];
        }

        public int CurrentPresetIndex => _currentPresetIndex;
        public MechPaintPreset CurrentPreset => GetPreset(_currentPresetIndex);

        public event Action<int, MechPaintPreset> OnPresetChanged;

        private void Awake()
        {
            if (giantMechRoot == null)
            {
                var found = transform.Find("GiantMech") ?? GameObject.Find("GiantMech")?.transform;
                giantMechRoot = found;
            }
            if (meshyMechRoot == null)
            {
                var found = transform.Find("MeshyCyberMech") ?? GameObject.Find("MeshyCyberMech")?.transform;
                meshyMechRoot = found;
            }

            _currentPresetIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefKeyPaintIndex, 0), 0, DefaultPresets.Length - 1);
        }

        private void Start()
        {
            BindRuntimeMaterials();
            ApplyPreset(_currentPresetIndex, saveToPrefs: false, notify: true);

            _armHealths = GetComponentsInChildren<MechArmHealth>(true);
            foreach (var arm in _armHealths)
            {
                if (arm != null)
                    arm.OnArmInstalled += HandleArmInstalled;
            }
        }

        private void OnDestroy()
        {
            if (_armHealths != null)
            {
                foreach (var arm in _armHealths)
                {
                    if (arm != null)
                        arm.OnArmInstalled -= HandleArmInstalled;
                }
            }

            if (_primaryMatInstance != null) Destroy(_primaryMatInstance);
            if (_secondaryMatInstance != null) Destroy(_secondaryMatInstance);
            if (_glowMatInstance != null) Destroy(_glowMatInstance);
            for (int i = 0; i < _meshyMatInstances.Count; i++)
            {
                if (_meshyMatInstances[i] != null) Destroy(_meshyMatInstances[i]);
            }
            _meshyMatInstances.Clear();
            _meshyBaseColors.Clear();
        }

        private void Update()
        {
            if (!allowKeyboardCycle) return;
            var kb = Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame)
            {
                CycleNextPreset();
            }
        }

        private void HandleArmInstalled(MechArmHealth arm, ArmModuleType moduleType)
        {
            if (moduleType == ArmModuleType.StandardCyber)
            {

                BindGiantMechRenderers();
                ApplyPreset(_currentPresetIndex, saveToPrefs: false, notify: false);
            }
        }

        public void SelectPreset(int index)
        {
            int wrapped = ((index % DefaultPresets.Length) + DefaultPresets.Length) % DefaultPresets.Length;
            ApplyPreset(wrapped, saveToPrefs: true, notify: true);
        }

        public void CycleNextPreset()
        {
            SelectPreset((_currentPresetIndex + 1) % DefaultPresets.Length);
        }

        private void BindRuntimeMaterials()
        {
            if (_materialsBound) return;
            _materialsBound = true;
            BindGiantMechRenderers();
            BindMeshyMechRenderers();
        }

        private void BindGiantMechRenderers()
        {
            if (giantMechRoot == null) return;

            var renderers = giantMechRoot.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (ShouldSkipRenderer(r.transform)) continue;

                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string matName = m.name;

                    if (matName.StartsWith("Mech_ArmorWhite", StringComparison.OrdinalIgnoreCase))
                    {
                        if (_primaryMatInstance == null)
                        {
                            _primaryMatInstance = new Material(m) { name = "Mech_ArmorWhite_RuntimePaint" };
                            _basePrimaryColor = ReadBaseColor(m);
                        }
                        if (mats[i] != _primaryMatInstance)
                        {
                            mats[i] = _primaryMatInstance;
                            changed = true;
                        }
                    }
                    else if (matName.StartsWith("Mech_ArmorDark", StringComparison.OrdinalIgnoreCase))
                    {
                        if (_secondaryMatInstance == null)
                        {
                            _secondaryMatInstance = new Material(m) { name = "Mech_ArmorDark_RuntimePaint" };
                            _baseSecondaryColor = ReadBaseColor(m);
                        }
                        if (mats[i] != _secondaryMatInstance)
                        {
                            mats[i] = _secondaryMatInstance;
                            changed = true;
                        }
                    }
                    else if (matName.StartsWith("Mech_GlowCyan", StringComparison.OrdinalIgnoreCase))
                    {
                        if (_glowMatInstance == null)
                        {
                            _glowMatInstance = new Material(m) { name = "Mech_GlowCyan_RuntimePaint" };
                        }
                        if (mats[i] != _glowMatInstance)
                        {
                            mats[i] = _glowMatInstance;
                            changed = true;
                        }
                    }
                }

                if (changed)
                {
                    r.sharedMaterials = mats;
                }
            }
        }

        private void BindMeshyMechRenderers()
        {
            if (meshyMechRoot == null) return;
            var map = new Dictionary<Material, Material>();
            var renderers = meshyMechRoot.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (!map.TryGetValue(m, out var inst))
                    {
                        inst = new Material(m) { name = m.name + "_RuntimePaint" };
                        map[m] = inst;
                        _meshyMatInstances.Add(inst);
                        _meshyBaseColors.Add(ReadBaseColor(m));
                    }
                    mats[i] = inst;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static bool ShouldSkipRenderer(Transform t)
        {
            Transform cur = t;
            while (cur != null)
            {
                string n = cur.name;

                if (n.Contains("Cockpit") || n.Contains("HoloAssistant") || n.Contains("HeavyTitan") || n.Contains("OverclockedPlasma"))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private void ApplyPreset(int index, bool saveToPrefs, bool notify)
        {
            if (!_materialsBound) BindRuntimeMaterials();

            _currentPresetIndex = Mathf.Clamp(index, 0, DefaultPresets.Length - 1);
            var preset = DefaultPresets[_currentPresetIndex];

            if (_primaryMatInstance != null)
            {
                SetBaseColor(_primaryMatInstance, MultiplyRgb(_basePrimaryColor, preset.primaryArmorColor));
            }
            if (_secondaryMatInstance != null)
            {
                SetBaseColor(_secondaryMatInstance, MultiplyRgb(_baseSecondaryColor, preset.secondaryArmorColor));
            }
            if (_glowMatInstance != null)
            {
                SetBaseColor(_glowMatInstance, preset.glowAccentColor);
                _glowMatInstance.EnableKeyword("_EMISSION");
                if (_glowMatInstance.HasProperty(PropEmissionColor))
                    _glowMatInstance.SetColor(PropEmissionColor, preset.glowAccentColor * 3.4f);
            }

            Color meshyTint = Color.Lerp(Color.white, preset.primaryArmorColor, 0.55f);
            for (int i = 0; i < _meshyMatInstances.Count; i++)
            {
                if (_meshyMatInstances[i] != null)
                    SetBaseColor(_meshyMatInstances[i], MultiplyRgb(_meshyBaseColors[i], meshyTint));
            }

            if (saveToPrefs)
            {
                PlayerPrefs.SetInt(PrefKeyPaintIndex, _currentPresetIndex);
                PlayerPrefs.Save();
            }

            if (notify)
            {
                OnPresetChanged?.Invoke(_currentPresetIndex, preset);
            }
        }

        private static Color ReadBaseColor(Material mat)
        {
            if (mat == null) return Color.white;
            if (mat.HasProperty(PropBaseColor)) return mat.GetColor(PropBaseColor);
            if (mat.HasProperty(PropColor)) return mat.GetColor(PropColor);
            return Color.white;
        }

        private static void SetBaseColor(Material mat, Color col)
        {
            if (mat == null) return;
            if (mat.HasProperty(PropBaseColor)) mat.SetColor(PropBaseColor, col);
            if (mat.HasProperty(PropColor)) mat.SetColor(PropColor, col);
        }

        private static Color MultiplyRgb(Color a, Color b)
        {
            return new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a);
        }
    }
}

