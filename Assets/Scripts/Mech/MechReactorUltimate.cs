using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace MechVR
{

    public class MechReactorUltimate : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform chestEmitterAnchor;
        [SerializeField] private MechHealth mechHealth;
        [SerializeField] private MechColorCustomizer colorCustomizer;
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private MechBhapticsFeedback bhapticsFeedback;
        [SerializeField] private HoloCanopyController holoCanopy;

        [Header("Ultimate Tuning")]
        [SerializeField] private float chargePerDamage = 0.022f;
        [SerializeField] private float chargePerKill = 9.0f;
        [SerializeField] private float passiveChargePerSecond = 0.35f;
        [SerializeField] private float beamDuration = 3.2f;
        [SerializeField] private float beamRange = 135f;
        [SerializeField] private float beamRadius = 3.2f;
        [SerializeField] private float damageTickInterval = 0.15f;
        [SerializeField] private int damagePerTick = 115;

        private readonly List<UnityEngine.XR.InputDevice> _xrDevices = new List<UnityEngine.XR.InputDevice>();
        private float _charge;
        private bool _wasReady;
        private bool _isFiring;
        private float _bothTriggerHoldTimer;

        private GameObject _beamRig;
        private Transform _innerBeam;
        private Transform _outerBeam;
        private Transform _chargeCore;
        private Transform _impactSphere;
        private Light _beamLight;
        private Material _coreMat;
        private Material _outerMat;

        public float Charge => _charge;
        public float NormalizedCharge => Mathf.Clamp01(_charge / 100f);
        public bool IsReady => _charge >= 99.9f && !_isFiring;
        public bool IsFiring => _isFiring;

        public event System.Action OnUltimateReady;
        public event System.Action OnUltimateFired;
        public static event System.Action OnAnyUltimateReady;
        public static event System.Action OnAnyUltimateFired;

        private void Awake()
        {
            if (mechHealth == null) mechHealth = GetComponent<MechHealth>();
            if (colorCustomizer == null) colorCustomizer = GetComponent<MechColorCustomizer>();
            if (platformFeedback == null) platformFeedback = GetComponentInChildren<MechPlatformFeedback>(true);
            if (bhapticsFeedback == null) bhapticsFeedback = GetComponent<MechBhapticsFeedback>();
            if (holoCanopy == null) holoCanopy = GetComponentInChildren<HoloCanopyController>(true);
            if (chestEmitterAnchor == null)
            {
                var torso = transform.Find("GiantMech/MechTorso");
                chestEmitterAnchor = torso != null ? torso : transform;
            }
            BuildBeamRig();
        }

        private void OnEnable()
        {
            EnemyDummy.OnAnyEnemyDamaged += HandleEnemyDamaged;
            EnemyDummy.OnAnyEnemyDefeated += HandleEnemyDefeated;
        }

        private void OnDisable()
        {
            EnemyDummy.OnAnyEnemyDamaged -= HandleEnemyDamaged;
            EnemyDummy.OnAnyEnemyDefeated -= HandleEnemyDefeated;
        }

        private void OnDestroy()
        {
            if (_coreMat != null) Destroy(_coreMat);
            if (_outerMat != null) Destroy(_outerMat);
        }

        private void HandleEnemyDamaged(EnemyDummy enemy, int dmg)
        {
            if (_isFiring || dmg <= 0) return;
            AddCharge(dmg * chargePerDamage);
        }

        private void HandleEnemyDefeated(EnemyDummy enemy)
        {
            if (_isFiring) return;
            AddCharge(chargePerKill);
        }

        public void AddCharge(float rawAmount)
        {
            if (_isFiring || rawAmount <= 0f) return;
            if (mechHealth != null && mechHealth.IsGameOver) return;

            float mult = MechGameSettings.UltimateChargeMultiplier;
            _charge = Mathf.Clamp(_charge + rawAmount * mult, 0f, 100f);

            if (!_wasReady && _charge >= 99.9f)
            {
                _wasReady = true;
                MechSoundManager.Play2D(MechSfx.CanopyBoot, 0.72f, 0.08f);
                var hud = FindFirstObjectByType<MechHudController>();
                if (hud != null)
                {
                    hud.ShowAlertBanner(
                        "ЭНЕРГОЛУЧ ГОТОВ — 100%!",
                        "ЗАЖМИТЕ ОБА КУРКА ДЛЯ ЗАПУСКА УЛЬТЫ!",
                        4.2f,
                        GetActiveBeamColor()
                    );
                }
                OnUltimateReady?.Invoke();
                OnAnyUltimateReady?.Invoke();
            }
        }

        private void Update()
        {
            if (mechHealth != null && mechHealth.IsGameOver) return;

            bool cockpitOnline = holoCanopy == null || holoCanopy.IsActivated;
            if (!cockpitOnline) return;

            if (!_isFiring && _charge < 100f)
            {
                bool hasEnemies = EnemyDummy.ActiveEnemies.Count > 0;
                float rate = hasEnemies ? passiveChargePerSecond : passiveChargePerSecond * 0.35f;
                AddCharge(rate * Time.deltaTime);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.uKey.wasPressedThisFrame && !_isFiring)
            {
                if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)
                {
                    _charge = 100f;
                    _wasReady = true;
                }
                if (IsReady)
                {
                    TryFireUltimate();
                    return;
                }
            }

            if (IsReady)
            {
                bool bothTriggers = ReadTrigger(InputDeviceCharacteristics.Left) > 0.72f
                                 && ReadTrigger(InputDeviceCharacteristics.Right) > 0.72f;
                if (bothTriggers)
                {
                    _bothTriggerHoldTimer += Time.deltaTime;
                    if (_bothTriggerHoldTimer >= 0.30f)
                    {
                        _bothTriggerHoldTimer = 0f;
                        TryFireUltimate();
                    }
                }
                else
                {
                    _bothTriggerHoldTimer = 0f;
                }
            }
            else
            {
                _bothTriggerHoldTimer = 0f;
            }
        }

        public bool TryFireUltimate(bool forceEvenIfNotFull = false)
        {
            if (_isFiring) return false;
            if (!forceEvenIfNotFull && !IsReady) return false;

            _charge = 0f;
            _wasReady = false;
            StartCoroutine(FireBeamRoutine());
            return true;
        }

        private IEnumerator FireBeamRoutine()
        {
            _isFiring = true;
            Color accent = GetActiveBeamColor();
            ApplyBeamColor(accent);

            OnUltimateFired?.Invoke();
            OnAnyUltimateFired?.Invoke();

            var hud = FindFirstObjectByType<MechHudController>();
            if (hud != null)
            {
                hud.ShowAlertBanner("АВАНГАРД-ЛУЧ // ПОЛНАЯ МОЩНОСТЬ!", "СБРОС ЭНЕРГИИ ГРУДНОГО РЕАКТОРА", beamDuration, accent);
            }

            MechSoundManager.Play2D(MechSfx.CanopyBoot, 0.95f, 0.02f);
            if (bhapticsFeedback != null) bhapticsFeedback.PlayNeuralLinkSync();
            if (platformFeedback != null) platformFeedback.AddImpulse(-9.5f, 0f, 1.4f);
            MechControllerHaptics.PulseBothHands(0.95f, 0.35f);

            if (_beamRig != null) _beamRig.SetActive(true);

            float elapsed = 0f;
            float nextTick = 0f;
            float nextSfx = 0f;

            while (elapsed < beamDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / beamDuration);
                float envelope = t < 0.08f ? Mathf.Lerp(0.65f, 1.0f, t / 0.08f) : (t > 0.86f ? (1f - t) / 0.14f : 1f);
                float pulse = 1f + 0.16f * Mathf.Sin(Time.time * 42f);

                Vector3 origin = chestEmitterAnchor != null
                    ? chestEmitterAnchor.TransformPoint(new Vector3(0f, 0.25f, 2.85f))
                    : transform.position + transform.forward * 2.9f + Vector3.up * 0.25f;

                Vector3 aimDir = transform.forward;
                if (Camera.main != null)
                {
                    Vector3 camFwd = Camera.main.transform.forward;
                    if (Vector3.Dot(camFwd, transform.forward) > 0.35f)
                    {
                        aimDir = Vector3.Slerp(transform.forward, camFwd, 0.65f).normalized;
                    }
                }

                float actualLen = beamRange;
                if (Physics.Raycast(origin, aimDir, out RaycastHit envHit, beamRange, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (envHit.collider != null && envHit.collider.GetComponentInParent<EnemyDummy>() == null
                        && envHit.collider.GetComponentInParent<MechHealth>() == null)
                    {
                        actualLen = Mathf.Max(6f, envHit.distance);
                    }
                }

                Quaternion beamRot = Quaternion.LookRotation(aimDir, Vector3.up);
                _beamRig.transform.position = origin;
                _beamRig.transform.rotation = beamRot;

                if (_chargeCore != null)
                    _chargeCore.localScale = Vector3.one * (1.55f * envelope * pulse);

                if (_innerBeam != null)
                {
                    _innerBeam.localPosition = new Vector3(0f, 0f, actualLen * 0.5f);
                    _innerBeam.localScale = new Vector3(0.95f * envelope * pulse, actualLen * 0.5f, 0.95f * envelope * pulse);
                }

                if (_outerBeam != null)
                {
                    _outerBeam.localPosition = new Vector3(0f, 0f, actualLen * 0.5f);
                    _outerBeam.localScale = new Vector3(2.35f * envelope * pulse, actualLen * 0.5f, 2.35f * envelope * pulse);
                }

                if (_impactSphere != null)
                {
                    _impactSphere.localPosition = new Vector3(0f, 0f, actualLen);
                    _impactSphere.localScale = Vector3.one * (4.4f * envelope * pulse);
                }

                if (_beamLight != null)
                {
                    _beamLight.intensity = 12f * envelope * pulse;
                }

                if (Time.time >= nextSfx)
                {
                    nextSfx = Time.time + 0.34f;
                    MechSoundManager.Play2D(MechSfx.EnemyLaserBeam, 0.85f, 0.06f);
                    if (platformFeedback != null)
                        platformFeedback.AddImpulse(-4.8f, Random.Range(-2.2f, 2.2f), 0.4f);
                    MechControllerHaptics.PulseBothHands(0.76f, 0.24f);
                }

                if (elapsed >= 0.14f && Time.time >= nextTick)
                {
                    nextTick = Time.time + damageTickInterval;
                    var hits = Physics.SphereCastAll(origin, beamRadius, aimDir, actualLen, ~0, QueryTriggerInteraction.Ignore);
                    var damagedThisTick = new HashSet<EnemyDummy>();
                    for (int i = 0; i < hits.Length; i++)
                    {
                        var col = hits[i].collider;
                        if (col == null) continue;
                        var enemy = col.GetComponentInParent<EnemyDummy>();
                        if (enemy == null || enemy.IsDefeated || !damagedThisTick.Add(enemy)) continue;
                        Vector3 hitPt = hits[i].point.sqrMagnitude > 0.01f
                            ? hits[i].point
                            : enemy.transform.position + Vector3.up * 5f;
                        enemy.TakeDamage(damagePerTick, hitPt, aimDir, isCritical: true);
                    }
                }

                yield return null;
            }

            if (_beamRig != null) _beamRig.SetActive(false);
            _isFiring = false;
        }

        private Color GetActiveBeamColor()
        {
            if (colorCustomizer != null)
                return colorCustomizer.CurrentPreset.glowAccentColor;
            return new Color(0.08f, 0.94f, 1.0f);
        }

        private void ApplyBeamColor(Color accent)
        {
            if (_outerMat != null)
            {
                Color outerCol = new Color(accent.r, accent.g, accent.b, 0.42f);
                if (_outerMat.HasProperty("_BaseColor")) _outerMat.SetColor("_BaseColor", outerCol);
                _outerMat.color = outerCol;
            }
            if (_beamLight != null) _beamLight.color = accent;
        }

        private void BuildBeamRig()
        {
            _beamRig = new GameObject("ChestReactorUltimateBeam");
            _beamRig.transform.SetParent(transform, false);

            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");

            _coreMat = new Material(unlitShader) { name = "UltBeam_CoreMat" };
            _coreMat.color = new Color(1.0f, 0.98f, 1.0f, 1f);
            if (_coreMat.HasProperty("_BaseColor")) _coreMat.SetColor("_BaseColor", new Color(1.0f, 0.98f, 1.0f, 1f));

            _outerMat = new Material(unlitShader) { name = "UltBeam_OuterMat" };
            if (_outerMat.HasProperty("_Surface")) _outerMat.SetFloat("_Surface", 1f);
            if (_outerMat.HasProperty("_Blend")) _outerMat.SetFloat("_Blend", 2f);
            _outerMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _outerMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            _outerMat.SetInt("_ZWrite", 0);
            _outerMat.renderQueue = 3100;
            ApplyBeamColor(new Color(0.08f, 0.94f, 1.0f));

            _chargeCore = CreateRigPrimitive(PrimitiveType.Sphere, "ReactorChargeCore", _beamRig.transform, _coreMat, Quaternion.identity);
            _innerBeam  = CreateRigPrimitive(PrimitiveType.Cylinder, "InnerPlasmaBeam", _beamRig.transform, _coreMat, Quaternion.Euler(90f, 0f, 0f));
            _outerBeam  = CreateRigPrimitive(PrimitiveType.Cylinder, "OuterEnergyVortex", _beamRig.transform, _outerMat, Quaternion.Euler(90f, 0f, 0f));
            _impactSphere = CreateRigPrimitive(PrimitiveType.Sphere, "ImpactBurstSphere", _beamRig.transform, _outerMat, Quaternion.identity);

            var lightGo = new GameObject("UltBeamLight");
            lightGo.transform.SetParent(_beamRig.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 3.0f);
            _beamLight = lightGo.AddComponent<Light>();
            _beamLight.type = LightType.Point;
            _beamLight.range = 42f;
            _beamLight.intensity = 10f;
            _beamLight.shadows = LightShadows.None;

            _beamRig.SetActive(false);
        }

        private static Transform CreateRigPrimitive(PrimitiveType kind, string name, Transform parent, Material mat, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(kind);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = rot;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        private float ReadTrigger(InputDeviceCharacteristics hand)
        {
            _xrDevices.Clear();
            InputDevices.GetDevicesWithCharacteristics(hand | InputDeviceCharacteristics.Controller, _xrDevices);
            for (int i = 0; i < _xrDevices.Count; i++)
            {
                if (_xrDevices[i].TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float val))
                    return val;
            }
            return 0f;
        }
    }
}

