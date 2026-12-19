using System;
using System.Collections.Generic;
using UnityEngine;

namespace MechVR
{
    public enum MechSfx
    {
        FootstepStomp,
        JumpTakeoff,
        HeavyLanding,
        CanopyBoot,
        CanopyPanelOpen,
        BoardingElevator,
        PistolFire,
        PulseRifleFire,
        WeaponReload,
        WeaponPickup,
        WeaponDrop,
        MeleeSlashHit,
        BareFistPunch,
        ShieldBlock,
        ShieldBreak,
        EnemyGrab,
        EnemyThrow,
        ThrowSlamImpact,
        EnemyHit,
        EnemyCritHit,
        EnemyDefeated,
        EnemyAttackSlash,
        EnemyLaserBeam,
        StalkerPounce,
        PlayerHullHit,
        ArmSevered,
        ArmAttached,
        RepairKit,
        InvasionAlert,
        MeteorWhistle,
        MeteorExplosion,
        DeathCoreExplosion,
        CatapultLaunch,
        UiClick
    }

    public class MechSoundManager : MonoBehaviour
    {
        private static MechSoundManager _instance;
        public static MechSoundManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<MechSoundManager>();
                    if (_instance == null)
                    {
                        var go = new GameObject("MechSoundManager");
                        _instance = go.AddComponent<MechSoundManager>();
                    }
                }
                return _instance;
            }
        }

        [Range(0f, 1.2f)]
        [SerializeField] private float masterVolume = 0.58f;

        private readonly Dictionary<MechSfx, AudioClip> _clips = new Dictionary<MechSfx, AudioClip>();
        private readonly Dictionary<MechSfx, float> _lastPlayTime = new Dictionary<MechSfx, float>();
        private AudioSource _cockpit2DSource;
        private AudioSource _ambientLoopSource;
        private AudioClip _reactorHumClip;
        private bool _initialized;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            InitializeAudio();
        }

        private void InitializeAudio()
        {
            if (_initialized) return;
            _initialized = true;

            EnsureAudioListener();

            _cockpit2DSource = gameObject.AddComponent<AudioSource>();
            _cockpit2DSource.spatialBlend = 0f;
            _cockpit2DSource.playOnAwake = false;

            _ambientLoopSource = gameObject.AddComponent<AudioSource>();
            _ambientLoopSource.spatialBlend = 0f;
            _ambientLoopSource.loop = true;
            _ambientLoopSource.playOnAwake = false;
            _ambientLoopSource.volume = 0.08f * masterVolume;

            LoadStudioClips();
        }

        private void LoadStudioClips()
        {
            foreach (MechSfx sfx in Enum.GetValues(typeof(MechSfx)))
            {
                var clip = Resources.Load<AudioClip>($"MechAudio/{sfx}");
                if (clip != null)
                {
                    _clips[sfx] = clip;
                }
            }
            _reactorHumClip = Resources.Load<AudioClip>("MechAudio/ReactorAmbience");
        }

        private void EnsureAudioListener()
        {
            var existing = FindFirstObjectByType<AudioListener>();
            if (existing != null && existing.enabled && existing.gameObject.activeInHierarchy) return;

            var cam = Camera.main;
            if (cam == null)
            {
                var rig = GameObject.Find("XR Origin (XR Rig)");
                if (rig != null) cam = rig.GetComponentInChildren<Camera>(true);
            }
            if (cam != null && cam.GetComponent<AudioListener>() == null)
            {
                cam.gameObject.AddComponent<AudioListener>();
            }
        }

        private bool CanPlayNow(MechSfx sfx)
        {
            float minGap = (sfx == MechSfx.PulseRifleFire) ? 0.06f : 0.085f;
            float now = Time.unscaledTime;
            if (_lastPlayTime.TryGetValue(sfx, out float prev) && (now - prev) < minGap)
                return false;
            _lastPlayTime[sfx] = now;
            return true;
        }

        private static float GetCategoryGain(MechSfx sfx)
        {
            switch (sfx)
            {
                case MechSfx.UiClick:
                case MechSfx.CanopyPanelOpen:
                    return 0.55f;
                case MechSfx.PulseRifleFire:
                    return 0.58f;
                case MechSfx.PistolFire:
                case MechSfx.EnemyLaserBeam:
                    return 0.68f;
                case MechSfx.InvasionAlert:
                case MechSfx.MeteorWhistle:
                    return 0.62f;
                case MechSfx.MeteorExplosion:
                case MechSfx.EnemyDefeated:
                case MechSfx.DeathCoreExplosion:
                case MechSfx.ThrowSlamImpact:
                    return 0.78f;
                case MechSfx.FootstepStomp:
                    return 0.52f;
                default:
                    return 0.75f;
            }
        }

        public static void Play2D(MechSfx sfx, float volume = 1f, float pitchJitter = 0.05f)
        {
            var mgr = Instance;
            if (mgr == null) return;
            mgr.InitializeAudio();
            if (!mgr.CanPlayNow(sfx)) return;
            if (!mgr._clips.TryGetValue(sfx, out var clip) || clip == null) return;

            float clampedJitter = Mathf.Min(pitchJitter, 0.08f);
            mgr._cockpit2DSource.pitch = 1f + UnityEngine.Random.Range(-clampedJitter, clampedJitter);
            float finalVol = Mathf.Clamp(volume * GetCategoryGain(sfx) * mgr.masterVolume, 0f, 0.85f);
            mgr._cockpit2DSource.PlayOneShot(clip, finalVol);
        }

        public static void Play3D(MechSfx sfx, Vector3 worldPos, float volume = 1f, float minDist = 14f, float maxDist = 180f, float pitchJitter = 0.06f)
        {
            var mgr = Instance;
            if (mgr == null) return;
            mgr.InitializeAudio();
            if (!mgr.CanPlayNow(sfx)) return;
            if (!mgr._clips.TryGetValue(sfx, out var clip) || clip == null) return;

            var go = new GameObject($"SFX_{sfx}");
            go.transform.position = worldPos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 0.85f;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            float clampedJitter = Mathf.Min(pitchJitter, 0.08f);
            src.pitch = 1f + UnityEngine.Random.Range(-clampedJitter, clampedJitter);
            src.volume = Mathf.Clamp(volume * GetCategoryGain(sfx) * mgr.masterVolume, 0f, 0.85f);
            src.Play();
            Destroy(go, clip.length + 0.15f);
        }

        public static void StartReactorAmbience()
        {
            var mgr = Instance;
            if (mgr == null) return;
            mgr.InitializeAudio();
            if (mgr._reactorHumClip == null) return;
            if (mgr._ambientLoopSource.clip == mgr._reactorHumClip && mgr._ambientLoopSource.isPlaying) return;
            mgr._ambientLoopSource.clip = mgr._reactorHumClip;
            mgr._ambientLoopSource.pitch = 0.85f;
            mgr._ambientLoopSource.volume = 0.08f * mgr.masterVolume;
            mgr._ambientLoopSource.Play();
        }

        public static void StartDeathVoidAmbience()
        {
            var mgr = Instance;
            if (mgr == null) return;
            mgr.InitializeAudio();
            if (mgr._reactorHumClip == null) return;
            mgr._ambientLoopSource.clip = mgr._reactorHumClip;
            mgr._ambientLoopSource.pitch = 0.55f;
            mgr._ambientLoopSource.volume = 0.14f * mgr.masterVolume;
            mgr._ambientLoopSource.Play();
        }

        public static void StopAmbience()
        {
            if (_instance != null && _instance._ambientLoopSource != null)
                _instance._ambientLoopSource.Stop();
        }
    }
}

