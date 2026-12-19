using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace MechVR
{
    public enum LiraVoiceCue
    {
        Greeting,
        WaveStart,
        UltReady,
        UltFire,
        LowHp,
        ArmLost,
        ArmInstalled,
        WaveClear
    }

    public class HoloAssistantController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private Renderer[] holoRenderers;
        [SerializeField] private Light holoGlowLight;
        [SerializeField] private TMP_Text statusCalloutText;

        [Header("Behavior & Voice")]
        [SerializeField] private bool lookAtPilot = true;
        [SerializeField] private float lookTurnSpeed = 3.5f;
        [SerializeField] private float maxYawOffsetDeg = 42f;
        [SerializeField] private Color normalLightColor = new Color(0.18f, 0.88f, 1.0f);
        [SerializeField] private Color alertLightColor  = new Color(1.0f, 0.20f, 0.24f);
        [SerializeField, Range(0f, 1f)] private float voiceVolume = 0.88f;

        private static readonly int HashIsAlert = Animator.StringToHash("IsAlert");
        private static readonly int HashWave    = Animator.StringToHash("Wave");
        private static readonly int PropAlertBlend = Shader.PropertyToID("_AlertBlend");

        private static readonly Dictionary<LiraVoiceCue, string> CueResourceNames = new Dictionary<LiraVoiceCue, string>
        {
            { LiraVoiceCue.Greeting,     "LiraVoice/lira_greeting" },
            { LiraVoiceCue.WaveStart,    "LiraVoice/lira_wave_start" },
            { LiraVoiceCue.UltReady,     "LiraVoice/lira_ult_ready" },
            { LiraVoiceCue.UltFire,      "LiraVoice/lira_ult_fire" },
            { LiraVoiceCue.LowHp,        "LiraVoice/lira_low_hp" },
            { LiraVoiceCue.ArmLost,      "LiraVoice/lira_arm_lost" },
            { LiraVoiceCue.ArmInstalled, "LiraVoice/lira_arm_installed" },
            { LiraVoiceCue.WaveClear,    "LiraVoice/lira_wave_clear" }
        };

        private readonly Dictionary<LiraVoiceCue, AudioClip> _voiceCache = new Dictionary<LiraVoiceCue, AudioClip>();
        private readonly Dictionary<LiraVoiceCue, float> _lastCueTime = new Dictionary<LiraVoiceCue, float>();
        private AudioSource _voiceSource;

        private MaterialPropertyBlock _mpb;
        private Quaternion _baseLocalRot;
        private float _alertBlend;
        private bool _isAlert;
        private float _nextCheckTime;
        private float _calloutTimer;
        private MechHealth _mechHealth;
        private MechArmHealth[] _armHealths;
        private int _lastAliveCount;
        private bool _wasLowHp;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _baseLocalRot = transform.localRotation;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (holoRenderers == null || holoRenderers.Length == 0)
                holoRenderers = GetComponentsInChildren<Renderer>(true);

            _voiceSource = GetComponent<AudioSource>();
            if (_voiceSource == null) _voiceSource = gameObject.AddComponent<AudioSource>();
            _voiceSource.playOnAwake = false;
            _voiceSource.loop = false;
            _voiceSource.spatialBlend = 0.25f;
            _voiceSource.minDistance = 2f;
            _voiceSource.maxDistance = 25f;
        }

        private void OnEnable()
        {
            KaijuWaveSpawner.OnWaveStarted += HandleWaveStarted;
            KaijuWaveSpawner.OnWaveCleared += HandleWaveCleared;
            MechReactorUltimate.OnAnyUltimateReady += HandleUltimateReady;
            MechReactorUltimate.OnAnyUltimateFired += HandleUltimateFired;
        }

        private void OnDisable()
        {
            KaijuWaveSpawner.OnWaveStarted -= HandleWaveStarted;
            KaijuWaveSpawner.OnWaveCleared -= HandleWaveCleared;
            MechReactorUltimate.OnAnyUltimateReady -= HandleUltimateReady;
            MechReactorUltimate.OnAnyUltimateFired -= HandleUltimateFired;
            UnsubscribeArms();
        }

        private void Start()
        {
            _mechHealth = FindFirstObjectByType<MechHealth>();
            SubscribeArms();
            ApplyHoloVisuals(0f);
            TriggerGreeting();
        }

        private void SubscribeArms()
        {
            UnsubscribeArms();
            _armHealths = FindObjectsByType<MechArmHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (_armHealths == null) return;
            for (int i = 0; i < _armHealths.Length; i++)
            {
                if (_armHealths[i] == null) continue;
                _armHealths[i].OnArmSevered += HandleArmSevered;
                _armHealths[i].OnArmInstalled += HandleArmInstalled;
            }
        }

        private void UnsubscribeArms()
        {
            if (_armHealths == null) return;
            for (int i = 0; i < _armHealths.Length; i++)
            {
                if (_armHealths[i] == null) continue;
                _armHealths[i].OnArmSevered -= HandleArmSevered;
                _armHealths[i].OnArmInstalled -= HandleArmInstalled;
            }
        }

        public void SpeakCue(LiraVoiceCue cue, float minCooldown = 2.0f, bool interruptCurrent = false)
        {

        }

        private void HandleWaveStarted(int waveNum)
        {
            SetAlertMode(true, $"ВОЛНА {waveNum}!\nОБНАРУЖЕНЫ ЦЕЛИ!");
            SpeakCue(LiraVoiceCue.WaveStart, 4.0f, interruptCurrent: true);
        }

        private void HandleWaveCleared(int waveNum)
        {
            SetAlertMode(false, $"ВОЛНА {waveNum} ЗАЧИЩЕНА!\nОТЛИЧНАЯ РАБОТА!");
            SpeakCue(LiraVoiceCue.WaveClear, 4.0f, interruptCurrent: true);
        }

        private void HandleUltimateReady()
        {
            if (animator != null) animator.SetTrigger(HashWave);
            SetCallout("ЭНЕРГОЛУЧ 100%!\nЗАЖМИ ОБА КУРКА!", 5.0f);
            SpeakCue(LiraVoiceCue.UltReady, 6.0f, interruptCurrent: true);
        }

        private void HandleUltimateFired()
        {
            SetCallout("АВАНГАРД-ЛУЧ!\nПОЛНАЯ МОЩНОСТЬ!", 3.5f);
            SpeakCue(LiraVoiceCue.UltFire, 3.0f, interruptCurrent: true);
        }

        private void HandleArmSevered(MechArmHealth arm)
        {
            SetAlertMode(true, "РУКА ПОТЕРЯНА!\nИЩИ СМЕННЫЙ МОДУЛЬ!");
            SpeakCue(LiraVoiceCue.ArmLost, 5.0f, interruptCurrent: true);
        }

        private void HandleArmInstalled(MechArmHealth arm, ArmModuleType type)
        {
            if (animator != null) animator.SetTrigger(HashWave);
            SetCallout($"МОДУЛЬ ПОДКЛЮЧЁН!\n{MechArmHealth.GetModuleShortName(type)}", 4.0f);
            SpeakCue(LiraVoiceCue.ArmInstalled, 3.0f, interruptCurrent: true);
        }

        public void TriggerGreeting()
        {
            if (animator != null) animator.SetTrigger(HashWave);
            SetCallout("ЛИРА // ОНЛАЙН\nСИСТЕМЫ МЕХА ГОТОВЫ", 5.5f);
            SpeakCue(LiraVoiceCue.Greeting, 10.0f, interruptCurrent: false);
        }

        public void SetAlertMode(bool alert, string message = null)
        {
            _isAlert = alert;
            if (animator != null) animator.SetBool(HashIsAlert, alert);
            if (!string.IsNullOrEmpty(message))
                SetCallout(message, alert ? 4.5f : 3.5f);
        }

        public void SetCallout(string text, float duration = 4f)
        {
            if (statusCalloutText == null) return;
            statusCalloutText.text = text;
            _calloutTimer = duration;
        }

        private void Update()
        {

            if (Time.time >= _nextCheckTime)
            {
                _nextCheckTime = Time.time + 0.4f;
                EvaluateTacticalState();
            }

            float targetAlert = _isAlert ? 1f : 0f;
            if (Mathf.Abs(_alertBlend - targetAlert) > 0.002f)
            {
                _alertBlend = Mathf.MoveTowards(_alertBlend, targetAlert, Time.deltaTime * 2.8f);
                ApplyHoloVisuals(_alertBlend);
            }

            if (lookAtPilot && Camera.main != null && transform.parent != null)
            {
                Vector3 localPilot = transform.parent.InverseTransformPoint(Camera.main.transform.position);
                Vector3 toPilot = localPilot - transform.localPosition;
                toPilot.y = 0f;
                if (toPilot.sqrMagnitude > 0.001f)
                {
                    Quaternion desired = Quaternion.LookRotation(toPilot.normalized, Vector3.up);
                    float angle = Quaternion.Angle(_baseLocalRot, desired);
                    if (angle > maxYawOffsetDeg)
                        desired = Quaternion.Slerp(_baseLocalRot, desired, maxYawOffsetDeg / angle);
                    transform.localRotation = Quaternion.Slerp(transform.localRotation, desired, Time.deltaTime * lookTurnSpeed);
                }
            }

            if (_calloutTimer > 0f)
            {
                _calloutTimer -= Time.deltaTime;
                if (_calloutTimer <= 0f && statusCalloutText != null)
                    statusCalloutText.text = _isAlert ? "ТРЕВОГА // КОНТАКТ!" : "ЛИРА // СКАН СЕКТОРА";
            }
        }

        private void EvaluateTacticalState()
        {
            bool lowHp = _mechHealth != null && _mechHealth.NormalizedHp < 0.35f;
            if (lowHp && !_wasLowHp)
            {
                SpeakCue(LiraVoiceCue.LowHp, 16.0f, interruptCurrent: true);
            }
            _wasLowHp = lowHp;

            int aliveCount = 0;
            EnemyDummy nearest = null;
            float nearestDistSq = float.MaxValue;
            Vector3 myPos = transform.position;
            for (int i = 0; i < EnemyDummy.ActiveEnemies.Count; i++)
            {
                var e = EnemyDummy.ActiveEnemies[i];
                if (e == null || !e.gameObject.activeInHierarchy) continue;
                aliveCount++;
                float dSq = (e.transform.position - myPos).sqrMagnitude;
                if (dSq < nearestDistSq) { nearestDistSq = dSq; nearest = e; }
            }

            bool enemiesActive = aliveCount > 0;
            bool wantAlert = lowHp || enemiesActive;

            if (wantAlert != _isAlert || (enemiesActive && aliveCount > _lastAliveCount))
            {
                if (lowHp)
                    SetAlertMode(true, "КРИТИЧЕСКИЙ УРОН!\nНУЖЕН РЕМОНТ!");
                else if (enemiesActive)
                {
                    string dirHint = "ВПЕРЕДИ";
                    if (nearest != null && transform.parent != null)
                    {
                        Vector3 localDir = transform.parent.InverseTransformPoint(nearest.transform.position);
                        if (localDir.x < -8f) dirHint = "СЛЕВА";
                        else if (localDir.x > 8f) dirHint = "СПРАВА";
                        else if (localDir.z < -4f) dirHint = "СЗАДИ";
                    }
                    SetAlertMode(true, $"ПРОГНОЗ: УГРОЗА {dirHint}!\nЦЕЛЕЙ: {aliveCount}");
                }
                else
                    SetAlertMode(false, "СЕКТОР ЗАЧИЩЕН!\nОТЛИЧНАЯ РАБОТА!");
            }
            _lastAliveCount = aliveCount;
        }

        private void ApplyHoloVisuals(float blend)
        {
            if (holoRenderers != null)
            {
                for (int i = 0; i < holoRenderers.Length; i++)
                {
                    var r = holoRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(PropAlertBlend, blend);
                    r.SetPropertyBlock(_mpb);
                }
            }
            if (holoGlowLight != null)
            {
                holoGlowLight.color = Color.Lerp(normalLightColor, alertLightColor, blend);
                holoGlowLight.intensity = Mathf.Lerp(1.15f, 1.85f, blend);
            }
        }

        public void ConfigureEditor(Animator anim, Renderer[] rends, Light glow, TMP_Text txt)
        {
            animator = anim;
            holoRenderers = rends;
            holoGlowLight = glow;
            statusCalloutText = txt;
        }
    }
}

