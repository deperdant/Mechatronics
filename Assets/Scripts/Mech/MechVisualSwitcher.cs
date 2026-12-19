using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MechVR
{
    public enum MechVisualModel
    {
        MeshyCyberMech = 0,
        ProceduralOriginal = 1
    }

    public class MechVisualSwitcher : MonoBehaviour
    {
        private const string PrefKey = "MechVR_SelectedVisualModel_v2";

        [Header("Active Visual Model")]
        [SerializeField] private MechVisualModel activeModel = MechVisualModel.ProceduralOriginal;
        [SerializeField] private bool rememberAcrossScenes = true;

        [Header("Enemies & Weapons Style")]
        [Tooltip("ON = стилизованные 3D-модели. OFF = классические процедурные модели.")]
        [SerializeField] private bool useStylizedEnemiesAndWeapons = true;

        [Header("Model Roots")]
        [SerializeField] private GameObject meshyMechRoot;
        [SerializeField] private Transform proceduralGiantMechRoot;

        private readonly List<Renderer> _proceduralBodyRenderers = new List<Renderer>();
        private bool _renderersCached;
        private Transform _vanguardHead;
        private Transform _cockpitPlatform;
        private HangarBoardingController _boardingController;

        public MechVisualModel ActiveModel => activeModel;
        public string ActiveModelDisplayName => activeModel == MechVisualModel.MeshyCyberMech
            ? "КИБЕР-МЕХ (АЛЬТ.)"
            : "АВАНГАРД-01 (МОДУЛЬНЫЙ)";

        public event System.Action<MechVisualModel> OnModelChanged;

        private void Awake()
        {
            AutoFindRoots();
            CacheProceduralBodyRenderers();

            if (rememberAcrossScenes && PlayerPrefs.HasKey(PrefKey))
            {
                int saved = PlayerPrefs.GetInt(PrefKey, (int)activeModel);
                if (saved == 0 || saved == 1)
                {
                    activeModel = (MechVisualModel)saved;
                }
            }

            useStylizedEnemiesAndWeapons = MechModelStyleManager.UseStylizedModels;
            ApplyActiveModel(savePref: false);

            if (!useStylizedEnemiesAndWeapons)
            {
                RefreshSceneWeaponVisuals(false);
            }
        }

        private void Update()
        {

            UpdateVanguardHeadCockpitVisibility();

            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
            {
                ToggleModel();
            }

            if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
            {
                ToggleEnemiesAndWeaponsStyle();
            }
        }

        private void UpdateVanguardHeadCockpitVisibility()
        {
            if (activeModel != MechVisualModel.ProceduralOriginal || proceduralGiantMechRoot == null) return;
            if (_vanguardHead == null) _vanguardHead = proceduralGiantMechRoot.Find("MechHead");
            if (_vanguardHead == null) return;
            if (_cockpitPlatform == null) _cockpitPlatform = transform.Find("CockpitPlatform");
            if (_boardingController == null) _boardingController = FindFirstObjectByType<HangarBoardingController>();

            bool insideCockpit = true;
            if (_boardingController != null && !_boardingController.HasBoarded)
                insideCockpit = false;
            else if (_cockpitPlatform != null && Camera.main != null)
                insideCockpit = Vector3.Distance(Camera.main.transform.position, _cockpitPlatform.position) < 2.6f;

            if (_vanguardHead.gameObject.activeSelf == insideCockpit)
                _vanguardHead.gameObject.SetActive(!insideCockpit);
        }

        public void ToggleEnemiesAndWeaponsStyle()
        {
            useStylizedEnemiesAndWeapons = !MechModelStyleManager.UseStylizedModels;
            MechModelStyleManager.UseStylizedModels = useStylizedEnemiesAndWeapons;
            RefreshSceneWeaponVisuals(useStylizedEnemiesAndWeapons);
            MechSoundManager.Play2D(MechSfx.UiClick, 0.75f, 0.05f);
            Debug.Log($"[MechVisualSwitcher] Enemies & Weapons style switched to: {(useStylizedEnemiesAndWeapons ? "STYLIZED MESHY" : "CLASSIC ORIGINAL")}");
        }

        private static void RefreshSceneWeaponVisuals(bool useStylized)
        {
            var weapons = FindObjectsByType<MechWeapon>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < weapons.Length; i++)
            {
                var w = weapons[i];
                if (w == null) continue;
                var arch = MechWeaponFactory.GuessArchetype(w);
                MechWeaponFactory.RebuildWeaponVisuals(w, arch, useStylized);
            }
        }

        public void ToggleModel()
        {
            var next = activeModel == MechVisualModel.MeshyCyberMech
                ? MechVisualModel.ProceduralOriginal
                : MechVisualModel.MeshyCyberMech;
            SetModel(next);
        }

        public void SetModel(MechVisualModel model)
        {
            activeModel = model;
            ApplyActiveModel(savePref: true);
            MechSoundManager.Play2D(MechSfx.UiClick, 0.75f, 0.05f);
            OnModelChanged?.Invoke(activeModel);
        }

        private void AutoFindRoots()
        {
            if (proceduralGiantMechRoot == null)
            {
                var gm = transform.Find("GiantMech");
                if (gm != null) proceduralGiantMechRoot = gm;
            }
            if (meshyMechRoot == null)
            {
                var m = transform.Find("MeshyCyberMech");
                if (m != null) meshyMechRoot = m.gameObject;
            }
        }

        private void CacheProceduralBodyRenderers()
        {
            if (_renderersCached || proceduralGiantMechRoot == null) return;
            _renderersCached = true;
            _proceduralBodyRenderers.Clear();

            foreach (var r in proceduralGiantMechRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;

                if (r.GetComponentInParent<MechWeapon>() != null) continue;
                _proceduralBodyRenderers.Add(r);
            }
        }

        public void ApplyActiveModel(bool savePref = false)
        {
            AutoFindRoots();
            if (Application.isPlaying)
            {
                CacheProceduralBodyRenderers();
            }

            bool useMeshy = activeModel == MechVisualModel.MeshyCyberMech && meshyMechRoot != null;

            if (meshyMechRoot != null)
            {
                meshyMechRoot.SetActive(useMeshy);
            }

            if (Application.isPlaying && _renderersCached)
            {
                for (int i = 0; i < _proceduralBodyRenderers.Count; i++)
                {
                    var r = _proceduralBodyRenderers[i];
                    if (r != null) r.enabled = !useMeshy;
                }
            }
            else if (proceduralGiantMechRoot != null)
            {
                foreach (var r in proceduralGiantMechRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || r.GetComponentInParent<MechWeapon>() != null) continue;
                    r.enabled = !useMeshy;
                }
            }

            if (savePref && rememberAcrossScenes && Application.isPlaying)
            {
                PlayerPrefs.SetInt(PrefKey, (int)activeModel);
                PlayerPrefs.Save();
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                ApplyActiveModel(savePref: false);
            }
        }
#endif
    }
}

