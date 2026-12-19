using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace MechVR
{

    public class MechDeathSequence : MonoBehaviour
    {
        [Header("Core References (auto-discovered if empty)")]
        [SerializeField] private Transform xrOrigin;
        [SerializeField] private MechLocomotion locomotion;
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private MechBhapticsFeedback bhapticsFeedback;
        [SerializeField] private GameObject cockpitHudCanvas;
        [SerializeField] private GameObject holoCanopyEnclosure;
        [SerializeField] private GameObject cockpitBootHud;

        [Header("Scene Navigation")]
        [SerializeField] private string hangarSceneName = "CyberTrainingBay";

        [Header("Timing")]
        [SerializeField] private float collapseDuration = 2.15f;
        [SerializeField] private float voidFadeInDuration = 0.85f;
        [SerializeField] private Vector3 voidWorldOrigin = new Vector3(0f, -350f, 0f);

        private bool _isPlaying;
        private bool _inVoidMenu;
        private string _deathReason = "НЕЙРОСВЯЗЬ ПРЕРВАНА";

        private GameObject _fadeSphere;
        private Material _fadeMat;
        private GameObject _voidChamberRoot;
        private readonly List<Light> _flickerLights = new List<Light>();
        private readonly List<Renderer> _flickerRenderers = new List<Renderer>();
        private readonly List<Color> _flickerBaseColors = new List<Color>();
        private readonly List<float> _flickerPhases = new List<float>();
        private readonly List<Transform> _floatingShards = new List<Transform>();
        private TextMeshProUGUI _voidHeaderText;
        private readonly List<UnityEngine.XR.InputDevice> _xrDevices = new List<UnityEngine.XR.InputDevice>();

        public bool IsPlaying => _isPlaying;
        public bool IsInVoidMenu => _inVoidMenu;

        private void Awake()
        {
            AutoResolveReferences();
        }

        private void AutoResolveReferences()
        {
            if (locomotion == null) locomotion = GetComponent<MechLocomotion>();
            if (platformFeedback == null) platformFeedback = GetComponentInChildren<MechPlatformFeedback>(true);
            if (bhapticsFeedback == null) bhapticsFeedback = GetComponent<MechBhapticsFeedback>();

            if (xrOrigin == null)
            {
                var rig = GameObject.Find("XR Origin (XR Rig)");
                if (rig != null) xrOrigin = rig.transform;
            }
            if (cockpitHudCanvas == null)
            {
                var hud = GetComponentInChildren<MechHudController>(true);
                if (hud != null) cockpitHudCanvas = hud.gameObject;
            }
            if (holoCanopyEnclosure == null)
            {
                var canopy = GetComponentInChildren<HoloCanopyController>(true);
                if (canopy != null) holoCanopyEnclosure = canopy.gameObject;
            }
            if (cockpitBootHud == null && platformFeedback != null)
            {
                var boot = platformFeedback.transform.Find("CockpitBootHUD");
                if (boot != null) cockpitBootHud = boot.gameObject;
            }
        }

        public void BeginDeathSequence(string reason)
        {
            if (_isPlaying) return;
            _isPlaying = true;
            _deathReason = string.IsNullOrEmpty(reason) ? "НЕЙРОСВЯЗЬ ПРЕРВАНА" : reason;

            AutoResolveReferences();
            StartCoroutine(DeathSequenceRoutine());
        }

        private IEnumerator DeathSequenceRoutine()
        {

            if (locomotion != null) locomotion.enabled = false;
            foreach (var arm in GetComponentsInChildren<MechArmController>(true))
            {
                arm.enabled = false;
            }

            MechSoundManager.StopAmbience();
            MechSoundManager.Play2D(MechSfx.DeathCoreExplosion, 1.0f, 0.03f);
            if (bhapticsFeedback != null)
            {
                bhapticsFeedback.PlayDeathSequence();
            }

            float fallSide = Random.value < 0.5f ? -1f : 1f;
            if (platformFeedback != null)
            {
                platformFeedback.AddImpulse(4.5f, fallSide * 3.5f, 0f);
                platformFeedback.SetSustainedTilt(7.5f, fallSide * 4.5f, suppressIdle: true);
            }
            SendBothControllerHaptics(0.95f, 0.35f);

            CreateFadeDome();

            float elapsed = 0f;
            bool secondaryShockFired = false;
            bool groundSlamFired = false;
            Vector3 chassisStartPos = transform.position;

            while (elapsed < collapseDuration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / collapseDuration);

                if (!secondaryShockFired && elapsed >= 0.45f)
                {
                    secondaryShockFired = true;
                    if (platformFeedback != null)
                        platformFeedback.AddImpulse(3.0f, fallSide * 2.0f, 0f);
                    SendBothControllerHaptics(0.80f, 0.25f);
                }

                if (!groundSlamFired && elapsed >= 1.15f)
                {
                    groundSlamFired = true;
                    MechSoundManager.Play2D(MechSfx.HeavyLanding, 0.95f, 0.05f);
                    if (platformFeedback != null)
                    {
                        platformFeedback.AddImpulse(4.5f, fallSide * 3.5f, 0f);
                        platformFeedback.SetSustainedTilt(10.0f, fallSide * 6.0f, suppressIdle: true);
                    }
                    SendBothControllerHaptics(1.0f, 0.40f);
                }

                float slump = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.5f) / 1.1f));
                transform.position = chassisStartPos + Vector3.down * (slump * 0.9f);

                if (cockpitHudCanvas != null)
                {
                    if (u > 0.72f)
                        cockpitHudCanvas.SetActive(false);
                    else if (u > 0.20f)
                        cockpitHudCanvas.SetActive(Mathf.PerlinNoise(Time.time * 28f, 1.3f) > 0.42f);
                }

                if (_fadeMat != null)
                {
                    float strobe = Mathf.Sin(elapsed * 9.5f) * 0.5f + 0.5f;
                    Color flashCol = Color.Lerp(new Color(0.75f, 0.04f, 0.18f), new Color(0.02f, 0.01f, 0.03f), Mathf.SmoothStep(0.25f, 0.85f, u));
                    float alpha = u < 0.72f
                        ? Mathf.Clamp01(0.20f + u * 0.68f + strobe * 0.12f * (1f - u))
                        : Mathf.Lerp(0.80f, 1.0f, (u - 0.72f) / 0.28f);
                    SetFadeColor(new Color(flashCol.r, flashCol.g, flashCol.b, alpha));
                }

                yield return null;
            }

            SetFadeColor(new Color(0.01f, 0.01f, 0.02f, 1f));
            if (cockpitHudCanvas != null) cockpitHudCanvas.SetActive(false);
            if (holoCanopyEnclosure != null) holoCanopyEnclosure.SetActive(false);
            if (cockpitBootHud != null) cockpitBootHud.SetActive(false);

            if (platformFeedback != null)
            {
                platformFeedback.ResetToNeutral(suppressIdle: true);
            }

            EnsureEventSystem();

            BuildAndEnterDarkFlickeringVoid();
            MechSoundManager.StartDeathVoidAmbience();

            yield return new WaitForSeconds(0.25f);

            float fadeT = 0f;
            while (fadeT < voidFadeInDuration)
            {
                fadeT += Time.deltaTime;
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fadeT / voidFadeInDuration));
                SetFadeColor(new Color(0.01f, 0.01f, 0.02f, a));
                yield return null;
            }

            if (_fadeSphere != null) _fadeSphere.SetActive(false);
            _inVoidMenu = true;
        }

        private void Update()
        {
            if (!_inVoidMenu) return;

            float t = Time.time;

            for (int i = 0; i < _flickerLights.Count; i++)
            {
                var l = _flickerLights[i];
                if (l == null) continue;
                float p = _flickerPhases[i % _flickerPhases.Count];
                float flicker = ComputeCyberFlicker(t, p);
                l.intensity = (i == 0 ? 18f : 12f) * flicker;
            }

            for (int i = 0; i < _flickerRenderers.Count; i++)
            {
                var r = _flickerRenderers[i];
                if (r == null) continue;
                float p = _flickerPhases[i % _flickerPhases.Count];
                float flicker = ComputeCyberFlicker(t, p);
                var baseCol = _flickerBaseColors[i];
                var mat = r.material;
                Color litCol = baseCol * Mathf.Clamp(flicker * 1.15f, 0.04f, 1.35f);
                litCol.a = 1f;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", litCol);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", litCol);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", baseCol * (2.6f * flicker));
            }

            for (int i = 0; i < _floatingShards.Count; i++)
            {
                var s = _floatingShards[i];
                if (s == null) continue;
                s.Rotate(12f * Time.deltaTime, 22f * Time.deltaTime, 8f * Time.deltaTime, Space.Self);
                var pos = s.localPosition;
                pos.y += Mathf.Sin(t * 1.4f + i * 1.7f) * 0.25f * Time.deltaTime;
                s.localPosition = pos;
            }

            if (_voidHeaderText != null)
            {
                float hf = 0.55f + 0.45f * ComputeCyberFlicker(t, 7.3f);
                _voidHeaderText.alpha = hf;
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                {
                    RestartCurrentScene();
                }
                else if (kb.bKey.wasPressedThisFrame)
                {
                    ReturnToHangar();
                }
                else if (kb.escapeKey.wasPressedThisFrame)
                {
                    QuitSimulation();
                }
            }
        }

        private static float ComputeCyberFlicker(float time, float phase)
        {
            float n1 = Mathf.PerlinNoise(time * 7.5f + phase, phase * 0.7f);
            float n2 = Mathf.PerlinNoise(time * 24.0f + phase * 3.1f, 2.5f);
            float slowPulse = Mathf.Sin(time * 1.9f + phase) * 0.5f + 0.5f;

            if (n1 < 0.24f) return 0.03f;

            if (n2 > 0.84f) return 1.35f;

            return Mathf.Clamp(0.18f + slowPulse * 0.42f + (n2 - 0.5f) * 0.45f, 0.05f, 1.15f);
        }

        private void CreateFadeDome()
        {
            Camera cam = Camera.main;
            if (cam == null && xrOrigin != null) cam = xrOrigin.GetComponentInChildren<Camera>(true);
            if (cam == null) return;

            _fadeSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _fadeSphere.name = "DeathBlackoutDome";
            Destroy(_fadeSphere.GetComponent<Collider>());
            _fadeSphere.transform.SetParent(cam.transform, false);
            _fadeSphere.transform.localPosition = Vector3.zero;

            _fadeSphere.transform.localScale = Vector3.one * -0.45f;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            _fadeMat = new Material(shader);
            if (_fadeMat.HasProperty("_Surface")) _fadeMat.SetFloat("_Surface", 1f);
            if (_fadeMat.HasProperty("_Blend")) _fadeMat.SetFloat("_Blend", 0f);
            if (_fadeMat.HasProperty("_ZWrite")) _fadeMat.SetFloat("_ZWrite", 0f);
            if (_fadeMat.HasProperty("_AlphaClip")) _fadeMat.SetFloat("_AlphaClip", 0f);
            _fadeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _fadeMat.SetOverrideTag("RenderType", "Transparent");
            _fadeMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _fadeMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _fadeMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            _fadeMat.renderQueue = 4500;

            SetFadeColor(new Color(0.8f, 0.05f, 0.2f, 0f));
            _fadeSphere.GetComponent<Renderer>().sharedMaterial = _fadeMat;
        }

        private void SetFadeColor(Color col)
        {
            if (_fadeMat == null) return;
            _fadeMat.color = col;
            if (_fadeMat.HasProperty("_BaseColor")) _fadeMat.SetColor("_BaseColor", col);
        }

        private void EnsureEventSystem()
        {
            var es = FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                var go = new GameObject("EventSystem");
                es = go.AddComponent<EventSystem>();
                go.AddComponent<XRUIInputModule>();
            }
            else if (es.GetComponent<XRUIInputModule>() == null)
            {
                es.gameObject.AddComponent<XRUIInputModule>();
            }
        }

        private void BuildAndEnterDarkFlickeringVoid()
        {
            if (_voidChamberRoot != null) Destroy(_voidChamberRoot);

            _flickerLights.Clear();
            _flickerRenderers.Clear();
            _flickerBaseColors.Clear();
            _flickerPhases.Clear();
            _floatingShards.Clear();

            _voidChamberRoot = new GameObject("DeathFlickeringVoid");
            _voidChamberRoot.transform.position = voidWorldOrigin;

            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) l.enabled = false;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.015f, 0.015f, 0.025f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? litShader;

            Material MakeVoidMat(Color baseCol, float metallic, float smoothness, Color? emission = null)
            {
                var m = new Material(litShader);
                m.color = baseCol;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                if (emission.HasValue)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emission.Value);
                }
                return m;
            }

            Material MakeNeonMat(Color neonCol)
            {
                var m = new Material(unlitShader);
                m.color = neonCol;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", neonCol);
                return m;
            }

            var pitchBlack = MakeVoidMat(new Color(0.012f, 0.012f, 0.018f), 0.1f, 0.15f);
            var darkFloorMat = MakeVoidMat(new Color(0.025f, 0.028f, 0.042f), 0.55f, 0.78f);

            void AddWall(string n, Vector3 pos, Vector3 scale, Material mat, bool keepCol = false)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = n;
                if (!keepCol) Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(_voidChamberRoot.transform, false);
                go.transform.localPosition = pos;
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = mat;
            }

            AddWall("VoidFloor", new Vector3(0f, -0.5f, 0f), new Vector3(36f, 1f, 36f), darkFloorMat, keepCol: true);
            AddWall("VoidCeiling", new Vector3(0f, 15f, 0f), new Vector3(36f, 1f, 36f), pitchBlack);
            AddWall("VoidWallN", new Vector3(0f, 7.5f, 18f), new Vector3(36f, 16f, 1f), pitchBlack);
            AddWall("VoidWallS", new Vector3(0f, 7.5f, -18f), new Vector3(36f, 16f, 1f), pitchBlack);
            AddWall("VoidWallE", new Vector3(18f, 7.5f, 0f), new Vector3(1f, 16f, 36f), pitchBlack);
            AddWall("VoidWallW", new Vector3(-18f, 7.5f, 0f), new Vector3(1f, 16f, 36f), pitchBlack);

            Color crimsonNeon = new Color(1.0f, 0.10f, 0.34f);
            Color magentaNeon = new Color(1.0f, 0.14f, 0.65f);
            Color cyanNeon = new Color(0.08f, 0.90f, 1.0f);

            for (int i = -5; i <= 5; i++)
            {
                Color lineCol = (i % 2 == 0) ? crimsonNeon : cyanNeon;
                var lineMat = MakeNeonMat(lineCol * 0.85f);

                var gx = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gx.name = $"GridLineX_{i}";
                Destroy(gx.GetComponent<Collider>());
                gx.transform.SetParent(_voidChamberRoot.transform, false);
                gx.transform.localPosition = new Vector3(0f, 0.02f, i * 2.4f);
                gx.transform.localScale = new Vector3(30f, 0.025f, 0.055f);
                var rx = gx.GetComponent<Renderer>();
                rx.sharedMaterial = lineMat;
                _flickerRenderers.Add(rx);
                _flickerBaseColors.Add(lineCol * 0.85f);
                _flickerPhases.Add(i * 1.37f + 0.4f);

                var gz = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gz.name = $"GridLineZ_{i}";
                Destroy(gz.GetComponent<Collider>());
                gz.transform.SetParent(_voidChamberRoot.transform, false);
                gz.transform.localPosition = new Vector3(i * 2.4f, 0.02f, 0f);
                gz.transform.localScale = new Vector3(0.055f, 0.025f, 30f);
                var rz = gz.GetComponent<Renderer>();
                rz.sharedMaterial = lineMat;
                _flickerRenderers.Add(rz);
                _flickerBaseColors.Add(lineCol * 0.85f);
                _flickerPhases.Add(i * 2.11f + 3.1f);
            }

            for (int i = 0; i < 12; i++)
            {
                float angle = (i / 12f) * Mathf.PI * 2f;
                float radius = 8.5f;
                Vector3 p = new Vector3(Mathf.Sin(angle) * radius, 4.2f, Mathf.Cos(angle) * radius);
                Color stripCol = (i % 3 == 0) ? cyanNeon : ((i % 3 == 1) ? crimsonNeon : magentaNeon);
                var smat = MakeNeonMat(stripCol);

                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = $"VoidNeonPillar_{i}";
                Destroy(bar.GetComponent<Collider>());
                bar.transform.SetParent(_voidChamberRoot.transform, false);
                bar.transform.localPosition = p;
                bar.transform.LookAt(_voidChamberRoot.transform.position + Vector3.up * 4.2f);
                bar.transform.localScale = new Vector3(0.16f, 8.5f, 0.16f);
                var r = bar.GetComponent<Renderer>();
                r.sharedMaterial = smat;
                _flickerRenderers.Add(r);
                _flickerBaseColors.Add(stripCol);
                _flickerPhases.Add(i * 2.7f + 1.1f);

                var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = $"VoidShard_{i}";
                Destroy(shard.GetComponent<Collider>());
                shard.transform.SetParent(_voidChamberRoot.transform, false);
                float sr = Random.Range(4.2f, 7.6f);
                shard.transform.localPosition = new Vector3(Mathf.Sin(angle + 0.25f) * sr, Random.Range(1.0f, 4.8f), Mathf.Cos(angle + 0.25f) * sr);
                shard.transform.localScale = new Vector3(Random.Range(0.18f, 0.45f), Random.Range(0.22f, 0.55f), Random.Range(0.18f, 0.40f));
                var srend = shard.GetComponent<Renderer>();
                srend.sharedMaterial = smat;
                _flickerRenderers.Add(srend);
                _flickerBaseColors.Add(stripCol * 0.9f);
                _flickerPhases.Add(i * 1.9f + 5.2f);
                _floatingShards.Add(shard.transform);
            }

            void AddFlickerLight(string n, Vector3 pos, Color col, float range, float phase)
            {
                var lgo = new GameObject(n);
                lgo.transform.SetParent(_voidChamberRoot.transform, false);
                lgo.transform.localPosition = pos;
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = col;
                l.range = range;
                l.intensity = 15f;
                _flickerLights.Add(l);
                _flickerPhases.Add(phase);
            }

            AddFlickerLight("VoidLight_Crimson", new Vector3(0f, 6.0f, 2.5f), crimsonNeon, 22f, 0.5f);
            AddFlickerLight("VoidLight_Cyan", new Vector3(-5.5f, 3.8f, 4.5f), cyanNeon, 18f, 4.2f);
            AddFlickerLight("VoidLight_Magenta", new Vector3(5.5f, 3.8f, -3.5f), magentaNeon, 18f, 8.9f);

            float headYaw = 0f;
            if (xrOrigin != null)
            {
                xrOrigin.SetParent(null, true);
                xrOrigin.position = voidWorldOrigin;
                xrOrigin.rotation = Quaternion.identity;

                var cam = xrOrigin.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    headYaw = cam.transform.eulerAngles.y;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.01f, 0.01f, 0.018f, 1f);
                    cam.useOcclusionCulling = false;
                }
            }

            var archPivot = new GameObject("VoidArchPivot");
            archPivot.transform.SetParent(_voidChamberRoot.transform, false);
            archPivot.transform.localPosition = Vector3.zero;
            archPivot.transform.localRotation = Quaternion.Euler(0f, headYaw, 0f);
            for (int a = 0; a < 2; a++)
            {
                float zDist = a == 0 ? 4.8f : 8.2f;
                float halfW = a == 0 ? 2.8f : 4.2f;
                float h = a == 0 ? 3.8f : 5.2f;
                Color archCol = a == 0 ? crimsonNeon : cyanNeon;
                var amat = MakeNeonMat(archCol);

                void AddArchBar(string bn, Vector3 lp, Vector3 ls, float ph)
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    g.name = bn;
                    Destroy(g.GetComponent<Collider>());
                    g.transform.SetParent(archPivot.transform, false);
                    g.transform.localPosition = lp;
                    g.transform.localScale = ls;
                    var rr = g.GetComponent<Renderer>();
                    rr.sharedMaterial = amat;
                    _flickerRenderers.Add(rr);
                    _flickerBaseColors.Add(archCol);
                    _flickerPhases.Add(ph);
                }

                AddArchBar($"Arch{a}_L", new Vector3(-halfW, h * 0.5f, zDist), new Vector3(0.09f, h, 0.09f), a * 3.1f + 0.8f);
                AddArchBar($"Arch{a}_R", new Vector3(halfW, h * 0.5f, zDist), new Vector3(0.09f, h, 0.09f), a * 3.1f + 1.4f);
                AddArchBar($"Arch{a}_Top", new Vector3(0f, h, zDist), new Vector3(halfW * 2f + 0.09f, 0.09f, 0.09f), a * 3.1f + 2.2f);
            }

            BuildVoidMenuCanvas(headYaw);
        }

        private void BuildVoidMenuCanvas(float playerYawDegrees)
        {
            var pivot = new GameObject("DeathMenuPivot");
            pivot.transform.SetParent(_voidChamberRoot.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            pivot.transform.localRotation = Quaternion.Euler(0f, playerYawDegrees, 0f);

            var canvasGo = new GameObject("DeathMenuCanvas");
            canvasGo.transform.SetParent(pivot.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 0f, 2.65f);
            canvasGo.transform.localRotation = Quaternion.identity;
            canvasGo.transform.localScale = Vector3.one * 0.0022f;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = canvas.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(980f, 680f);

            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>();

            var borderGo = CreateUiPanel(canvasGo.transform, "OuterBorder", new Vector2(980f, 680f), new Color(1.0f, 0.12f, 0.36f, 0.85f));
            var bgGo = CreateUiPanel(borderGo.transform, "InnerBackground", new Vector2(966f, 666f), new Color(0.03f, 0.035f, 0.06f, 0.94f));

            var topBar = CreateUiPanel(bgGo.transform, "TopAccent", new Vector2(966f, 8f), new Color(0.08f, 0.94f, 1.0f, 0.95f));
            topBar.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 329f);

            _voidHeaderText = CreateTmpText(bgGo.transform, "HeaderTitle", "НЕЙРОСВЯЗЬ ПРЕРВАНА", 56f, new Color(1.0f, 0.16f, 0.42f), FontStyles.Bold);
            _voidHeaderText.enableAutoSizing = true;
            _voidHeaderText.fontSizeMin = 30f;
            _voidHeaderText.fontSizeMax = 56f;
            _voidHeaderText.rectTransform.anchoredPosition = new Vector2(0f, 235f);
            _voidHeaderText.rectTransform.sizeDelta = new Vector2(900f, 90f);

            var sub = CreateTmpText(
                bgGo.transform,
                "DeathReasonText",
                $"{_deathReason}\n<color=#14F0FF>УНИЧТОЖЕНО КАЙДЗЮ: {EnemyDummy.TotalKills}</color>",
                28f,
                new Color(0.85f, 0.88f, 0.96f),
                FontStyles.Normal
            );
            sub.enableAutoSizing = true;
            sub.fontSizeMin = 18f;
            sub.fontSizeMax = 28f;
            sub.rectTransform.anchoredPosition = new Vector2(0f, 130f);
            sub.rectTransform.sizeDelta = new Vector2(900f, 95f);

            CreateCyberButton(
                bgGo.transform,
                "RebootButton",
                "ПЕРЕЗАПУСК СЕКТОРА",
                new Vector2(0f, -10f),
                new Vector2(680f, 84f),
                new Color(0.05f, 0.32f, 0.42f, 0.96f),
                new Color(0.08f, 0.94f, 1.0f, 1f),
                RestartCurrentScene
            );

            CreateCyberButton(
                bgGo.transform,
                "HangarButton",
                "ВЕРНУТЬСЯ В АНГАР",
                new Vector2(0f, -112f),
                new Vector2(680f, 80f),
                new Color(0.34f, 0.06f, 0.24f, 0.96f),
                new Color(1.0f, 0.22f, 0.68f, 1f),
                ReturnToHangar
            );

            CreateCyberButton(
                bgGo.transform,
                "ExitButton",
                "ВЫХОД ИЗ СИСТЕМЫ",
                new Vector2(0f, -210f),
                new Vector2(680f, 74f),
                new Color(0.14f, 0.14f, 0.19f, 0.95f),
                new Color(0.68f, 0.72f, 0.82f, 1f),
                QuitSimulation
            );

            var hint = CreateTmpText(
                bgGo.transform,
                "ControlsHint",
                "Наведите руку на кнопку и нажмите КУРОК",
                21f,
                new Color(0.55f, 0.65f, 0.78f, 0.85f),
                FontStyles.Normal
            );
            hint.enableAutoSizing = true;
            hint.fontSizeMin = 14f;
            hint.fontSizeMax = 22f;
            hint.rectTransform.anchoredPosition = new Vector2(0f, -288f);
            hint.rectTransform.sizeDelta = new Vector2(900f, 45f);

            var pointer = _voidChamberRoot.AddComponent<MenuHandPointer>();
            pointer.Configure(canvas, xrOrigin);
        }

        private static GameObject CreateUiPanel(Transform parent, string name, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static TextMeshProUGUI CreateTmpText(Transform parent, string name, string text, float fontSize, Color color, FontStyles style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static void CreateCyberButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPos,
            Vector2 size,
            Color fillCol,
            Color accentCol,
            UnityEngine.Events.UnityAction onClick)
        {
            var frameGo = CreateUiPanel(parent, name + "_Frame", size + new Vector2(8f, 8f), accentCol);
            frameGo.GetComponent<RectTransform>().anchoredPosition = anchoredPos;

            var btnGo = CreateUiPanel(frameGo.transform, name, size, fillCol);
            var img = btnGo.GetComponent<Image>();
            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var txt = CreateTmpText(btnGo.transform, "Label", label, 28f, Color.white, FontStyles.Bold);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 18f;
            txt.fontSizeMax = 28f;
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.rectTransform.sizeDelta = size - new Vector2(28f, 12f);
        }

        public void RestartCurrentScene()
        {
            MechSoundManager.Play2D(MechSfx.UiClick, 0.8f, 0.03f);
            MechSoundManager.StopAmbience();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void ReturnToHangar()
        {
            MechSoundManager.Play2D(MechSfx.UiClick, 0.8f, 0.03f);
            MechSoundManager.StopAmbience();
            if (!string.IsNullOrEmpty(hangarSceneName))
            {
                SceneManager.LoadScene(hangarSceneName);
            }
            else
            {
                SceneManager.LoadScene(0);
            }
        }

        public void QuitSimulation()
        {
            MechSoundManager.Play2D(MechSfx.UiClick, 0.8f, 0.03f);
            MechSoundManager.StopAmbience();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SendBothControllerHaptics(float amplitude, float duration)
        {
            _xrDevices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, _xrDevices);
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

