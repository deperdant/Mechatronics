using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace MechVR
{
    [System.Serializable]
    public class WaveDefinition
    {
        public string waveTitle = "ВОЛНА 1";
        public string waveSubtitle = "ОДИНОЧНАЯ ЦЕЛЬ";
        [Tooltip("Maximum number of enemies from this wave allowed alive simultaneously.")]
        public int maxSimultaneous = 1;
        [Tooltip("Delay in seconds between orbital meteor drops within this wave.")]
        public float dropStaggerSeconds = 3.5f;
        public KaijuEnemyAI.KaijuType[] enemies = new[] { KaijuEnemyAI.KaijuType.MeleeGoliath };
    }

    public class KaijuWaveSpawner : MonoBehaviour
    {
        [Header("Enemy Prefabs (Stylized Meshy - Default)")]
        [FormerlySerializedAs("sachielPrefab")]
        [SerializeField] private GameObject goliathPrefab;
        [FormerlySerializedAs("ramielPrefab")]
        [SerializeField] private GameObject sentinelPrefab;
        [SerializeField] private GameObject stalkerPrefab;

        [Header("Classic Original Enemy Prefabs (Rollback)")]
        [SerializeField] private GameObject classicGoliathPrefab;
        [SerializeField] private GameObject classicSentinelPrefab;
        [SerializeField] private GameObject classicStalkerPrefab;

        [Header("Invasion Sequence")]
        [SerializeField] private HoloCanopyController holoCanopy;
        [SerializeField] private float calmDelayAfterActivation = 1.0f;
        [Tooltip("Safe preparation time (seconds) after activating the mech so the player can grab weapons before enemies arrive.")]
        [SerializeField] private float preparationSeconds = 11.0f;
        [Tooltip("If the player leaves the spawn area beyond this distance (meters), Wave 1 starts early.")]
        [SerializeField] private float earlyTriggerLeaveRadius = 42.0f;
        [SerializeField] private float warningBannerDuration = 3.8f;
        [SerializeField] private float meteorFallDuration = 1.85f;
        [Tooltip("Calm breather duration (seconds) after clearing a wave so the pilot can repair or swap arms.")]
        [SerializeField] private float waveBreakSeconds = 7.5f;

        [Header("Progressive Beginner-Friendly Waves")]
        [SerializeField] private List<WaveDefinition> waves = new List<WaveDefinition>();

        [Header("Spawn Safe Zone & Endless Escalation")]
        [Tooltip("Enemies will never drop closer than this distance (meters) from the player's starting spawn point.")]
        [SerializeField] private float minDistanceFromSpawn = 98.0f;
        [Tooltip("Enemies will never drop closer than this distance (meters) from the player's current position.")]
        [SerializeField] private float minDistanceFromPlayer = 75.0f;
        [SerializeField] private int initialWaveCount = 1;
        [SerializeField] private int maxActiveEnemies = 4;
        [SerializeField] private float spawnInterval = 8.0f;
        [SerializeField] private float groundY = -10f;
        [SerializeField] private Vector3[] initialDropPoints = new Vector3[]
        {
            new Vector3(-14f, -10f, 122f),
            new Vector3(16f, -10f, 148f),
        };
        [SerializeField] private Vector3[] spawnPoints = new Vector3[]
        {
            new Vector3(-12f, -10f, 122f),
            new Vector3(12f, -10f, 152f),
            new Vector3(0f, -10f, 212f),
            new Vector3(144f, -10f, 126f),
            new Vector3(-144f, -10f, 126f),
            new Vector3(144f, -10f, 0f),
            new Vector3(-144f, -10f, 0f),
            new Vector3(144f, -10f, 210f),
            new Vector3(-144f, -10f, 210f),
            new Vector3(144f, -10f, -126f),
            new Vector3(-144f, -10f, -126f),
            new Vector3(0f, -10f, -126f),
            new Vector3(82f, -10f, 126f),
            new Vector3(-82f, -10f, 126f),
            new Vector3(86f, -10f, 0f),
            new Vector3(-86f, -10f, 0f),
        };

        private int _spawnedCount;
        private int _currentWaveNumber = 1;
        private bool _invasionStarted;
        private bool _sequenceRunning;
        private Vector3 _playerSpawnOrigin;

        public static event System.Action<bool> OnInvasionAlertChanged;
        public static event System.Action<int> OnWaveStarted;
        public static event System.Action<int> OnWaveCleared;
        public static bool IsAlertActive { get; private set; }

        public int CurrentWave => Mathf.Max(1, _currentWaveNumber);
        public bool HasInvasionStarted => _invasionStarted;

        private void Awake()
        {
            EnsureDefaultWaves();
        }

        private void EnsureDefaultWaves()
        {
            if (waves != null && waves.Count > 0) return;

            waves = new List<WaveDefinition>
            {

                new WaveDefinition
                {
                    waveTitle = "ВОЛНА 1 // ПЕРВЫЙ КОНТАКТ",
                    waveSubtitle = "1× ГОЛИАФ — ОТРАБОТАЙ УДАРЫ, ЗАХВАТ И ОРУЖИЕ",
                    maxSimultaneous = 1,
                    dropStaggerSeconds = 3.0f,
                    enemies = new[] { KaijuEnemyAI.KaijuType.MeleeGoliath }
                },

                new WaveDefinition
                {
                    waveTitle = "ВОЛНА 2 // ПАРНЫЙ ШТУРМ",
                    waveSubtitle = "2× ГОЛИАФ — ДЕРЖИ ДИСТАНЦИЮ И ПРИКРЫВАЙ ФЛАНГИ",
                    maxSimultaneous = 2,
                    dropStaggerSeconds = 3.8f,
                    enemies = new[]
                    {
                        KaijuEnemyAI.KaijuType.MeleeGoliath,
                        KaijuEnemyAI.KaijuType.MeleeGoliath
                    }
                },

                new WaveDefinition
                {
                    waveTitle = "ВОЛНА 3 // БЫСТРЫЕ ОХОТНИКИ",
                    waveSubtitle = "2× СТАЛКЕР — ЛОВИ ИХ В ПРЫЖКЕ!",
                    maxSimultaneous = 2,
                    dropStaggerSeconds = 4.0f,
                    enemies = new[]
                    {
                        KaijuEnemyAI.KaijuType.LeapingStalker,
                        KaijuEnemyAI.KaijuType.LeapingStalker
                    }
                },

                new WaveDefinition
                {
                    waveTitle = "ВОЛНА 4 // ВОЗДУШНАЯ УГРОЗА",
                    waveSubtitle = "2× СЕНТИНЕЛ — ЛАЗЕРНЫЕ ДРОНЫ, ЦЕЛЬСЯ ВЫШЕ!",
                    maxSimultaneous = 2,
                    dropStaggerSeconds = 4.0f,
                    enemies = new[]
                    {
                        KaijuEnemyAI.KaijuType.FloatingSentinel,
                        KaijuEnemyAI.KaijuType.FloatingSentinel
                    }
                },

                new WaveDefinition
                {
                    waveTitle = "ВОЛНА 5 // СМЕШАННЫЙ ОТРЯД",
                    waveSubtitle = "ГОЛИАФЫ + СТАЛКЕР (ДО 2 ОДНОВРЕМЕННО)",
                    maxSimultaneous = 2,
                    dropStaggerSeconds = 3.5f,
                    enemies = new[]
                    {
                        KaijuEnemyAI.KaijuType.MeleeGoliath,
                        KaijuEnemyAI.KaijuType.LeapingStalker,
                        KaijuEnemyAI.KaijuType.MeleeGoliath
                    }
                },

                new WaveDefinition
                {
                    waveTitle = "ВОЛНА 6 // ПОЛНАЯ ТРЕВОГА",
                    waveSubtitle = "ВСЕ ТИПЫ ВРАГОВ — КОМБИНИРУЙ БЛИЖНИЙ И ДАЛЬНИЙ БОЙ!",
                    maxSimultaneous = 2,
                    dropStaggerSeconds = 3.2f,
                    enemies = new[]
                    {
                        KaijuEnemyAI.KaijuType.MeleeGoliath,
                        KaijuEnemyAI.KaijuType.FloatingSentinel,
                        KaijuEnemyAI.KaijuType.LeapingStalker
                    }
                }
            };
        }

        private void Start()
        {
            EnsureDefaultWaves();
            SetAlertState(false);

            if (holoCanopy == null)
            {
                holoCanopy = FindFirstObjectByType<HoloCanopyController>();
            }
            var chassis = GameObject.Find("MechChassis");
            if (chassis != null)
            {
                _playerSpawnOrigin = chassis.transform.position;
            }
        }

        private void Update()
        {
            if (goliathPrefab == null && sentinelPrefab == null && stalkerPrefab == null) return;

            if (!_invasionStarted && !_sequenceRunning)
            {
                if (holoCanopy == null || holoCanopy.IsActivated)
                {
                    _sequenceRunning = true;
                    StartCoroutine(WaveLoopRoutine());
                }
            }
        }

        private void SetAlertState(bool active)
        {
            if (IsAlertActive == active && _invasionStarted) return;
            IsAlertActive = active;
            OnInvasionAlertChanged?.Invoke(active);
        }

        private int CountAliveOrDroppingEnemies()
        {
            int alive = KaijuMeteorDrop.ActiveDropsCount;
            for (int i = 0; i < EnemyDummy.ActiveEnemies.Count; i++)
            {
                var e = EnemyDummy.ActiveEnemies[i];
                if (e != null && !e.IsDefeated) alive++;
            }
            return alive;
        }

        private IEnumerator WaveLoopRoutine()
        {
            var chassis = GameObject.Find("MechChassis");
            if (chassis != null)
            {
                _playerSpawnOrigin = chassis.transform.position;
            }

            if (calmDelayAfterActivation > 0f)
            {
                yield return new WaitForSeconds(calmDelayAfterActivation);
            }

            var hud = FindFirstObjectByType<MechHudController>();
            float prepTime = Mathf.Max(4.0f, preparationSeconds);
            if (hud != null)
            {
                hud.ShowAlertBanner(
                    "АВАНГАРД-01 В СЕТИ — ГОТОВЬТЕСЬ К БОЮ",
                    $"БЕЗОПАСНАЯ ЗОНА: ВОЗЬМИТЕ ОРУЖИЕ ({Mathf.CeilToInt(prepTime)}с)",
                    Mathf.Min(prepTime, 6.0f),
                    new Color(0.08f, 0.94f, 1.0f)
                );
            }

            float prepElapsed = 0f;
            while (prepElapsed < prepTime)
            {
                prepElapsed += Time.deltaTime;
                if (prepElapsed >= 3.0f && chassis != null)
                {
                    Vector2 pFlat = new Vector2(chassis.transform.position.x, chassis.transform.position.z);
                    Vector2 sFlat = new Vector2(_playerSpawnOrigin.x, _playerSpawnOrigin.z);
                    if (Vector2.Distance(pFlat, sFlat) >= earlyTriggerLeaveRadius)
                        break;
                }
                yield return null;
            }

            _invasionStarted = true;
            _currentWaveNumber = 1;

            while (true)
            {
                WaveDefinition wave = GetWaveDefinition(_currentWaveNumber);
                yield return StartCoroutine(RunSingleWaveRoutine(wave, _currentWaveNumber, chassis, hud));

                SetAlertState(false);
                OnWaveCleared?.Invoke(_currentWaveNumber);
                float breakDur = Mathf.Max(3.0f, waveBreakSeconds * MechGameSettings.WaveBreakMultiplier);
                if (hud != null)
                {
                    hud.ShowAlertBanner(
                        $"ВОЛНА {_currentWaveNumber} ЗАЧИЩЕНА!",
                        $"ПЕРЕДЫШКА {Mathf.CeilToInt(breakDur)}с — ПОДБЕРИ РЕМОНТ ИЛИ СМЕННУЮ РУКУ",
                        Mathf.Min(breakDur - 0.5f, 5.0f),
                        new Color(0.10f, 0.96f, 0.58f)
                    );
                }

                yield return new WaitForSeconds(breakDur);
                _currentWaveNumber++;
            }
        }

        private WaveDefinition GetWaveDefinition(int waveNum)
        {
            WaveDefinition baseWave = null;
            int idx = waveNum - 1;
            if (waves != null && idx >= 0 && idx < waves.Count && waves[idx] != null && waves[idx].enemies != null && waves[idx].enemies.Length > 0)
            {
                baseWave = waves[idx];
            }
            else
            {

                int extra = Mathf.Max(0, waveNum - (waves != null ? waves.Count : 6));
                int totalEnemies = Mathf.Clamp(3 + extra, 4, 8);
                int maxSim = Mathf.Clamp(waveNum >= 9 ? maxActiveEnemies : 3, 2, Mathf.Max(2, maxActiveEnemies));
                var list = new KaijuEnemyAI.KaijuType[totalEnemies];
                for (int i = 0; i < totalEnemies; i++)
                {
                    int r = (waveNum + i) % 3;
                    list[i] = r == 0
                        ? KaijuEnemyAI.KaijuType.MeleeGoliath
                        : (r == 1 ? KaijuEnemyAI.KaijuType.LeapingStalker : KaijuEnemyAI.KaijuType.FloatingSentinel);
                }

                baseWave = new WaveDefinition
                {
                    waveTitle = $"ВОЛНА {waveNum} // УСИЛЕННЫЙ НАТИСК",
                    waveSubtitle = $"СМЕШАННАЯ ГРУППА: {totalEnemies} ЦЕЛЕЙ (ДО {maxSim} ОДНОВРЕМЕННО)",
                    maxSimultaneous = maxSim,
                    dropStaggerSeconds = Mathf.Max(2.2f, 3.4f - extra * 0.2f),
                    enemies = list
                };
            }

            int extraCount = MechGameSettings.ExtraEnemiesPerWave;
            if (extraCount <= 0) return baseWave;

            int baseLen = baseWave.enemies.Length;
            int newTotal = Mathf.Clamp(baseLen + extraCount + (waveNum >= 3 ? 1 : 0), 4, 12);
            var boosted = new KaijuEnemyAI.KaijuType[newTotal];
            for (int i = 0; i < baseLen; i++) boosted[i] = baseWave.enemies[i];
            for (int i = baseLen; i < newTotal; i++)
            {
                int pick = (waveNum + i) % 3;
                boosted[i] = pick == 0
                    ? KaijuEnemyAI.KaijuType.MeleeGoliath
                    : (pick == 1 ? KaijuEnemyAI.KaijuType.LeapingStalker : KaijuEnemyAI.KaijuType.FloatingSentinel);
            }

            int boostedSim = Mathf.Clamp(baseWave.maxSimultaneous + MechGameSettings.ExtraSimultaneousEnemies, 4, 8);
            return new WaveDefinition
            {
                waveTitle = $"{baseWave.waveTitle} [ХАРДКОР]",
                waveSubtitle = $"МАССИРОВАННЫЙ ШТУРМ: {newTotal} ЦЕЛЕЙ (ДО {boostedSim} СРАЗУ!)",
                maxSimultaneous = boostedSim,
                dropStaggerSeconds = Mathf.Max(0.85f, baseWave.dropStaggerSeconds * MechGameSettings.DropStaggerMultiplier),
                enemies = boosted
            };
        }

        private IEnumerator RunSingleWaveRoutine(WaveDefinition wave, int waveNum, GameObject chassis, MechHudController hud)
        {

            SetAlertState(true);
            OnWaveStarted?.Invoke(waveNum);
            MechSoundManager.Play2D(MechSfx.InvasionAlert, 0.85f, 0.02f);

            if (hud != null)
            {
                hud.ShowAlertBanner(
                    $"[!] {wave.waveTitle} [!]",
                    wave.waveSubtitle,
                    warningBannerDuration,
                    new Color(1.0f, 0.14f, 0.36f)
                );
            }

            if (chassis != null)
            {
                var bhaptics = chassis.GetComponent<MechBhapticsFeedback>();
                if (bhaptics != null) bhaptics.PlayInvasionAlert();

                var platform = chassis.GetComponentInChildren<MechPlatformFeedback>(true);
                if (platform != null) platform.AddImpulse(-2.2f, 0f, 0.40f);
            }

            yield return new WaitForSeconds(Mathf.Max(1.2f, warningBannerDuration * 0.60f));

            int maxSim = Mathf.Max(1, wave.maxSimultaneous);
            float stagger = Mathf.Max(1.5f, wave.dropStaggerSeconds);

            for (int i = 0; i < wave.enemies.Length; i++)
            {

                while (CountAliveOrDroppingEnemies() >= maxSim)
                {
                    yield return new WaitForSeconds(0.45f);
                }

                SpawnSpecificEnemyMeteor(wave.enemies[i], useInitialPoints: (waveNum == 1 && i < 2), idxInWave: i);

                if (i < wave.enemies.Length - 1)
                {
                    yield return new WaitForSeconds(stagger);
                }
            }

            yield return new WaitForSeconds(meteorFallDuration + 0.5f);
            while (CountAliveOrDroppingEnemies() > 0)
            {
                yield return new WaitForSeconds(0.4f);
            }
        }

        private void SpawnSpecificEnemyMeteor(KaijuEnemyAI.KaijuType kind, bool useInitialPoints, int idxInWave)
        {
            var chassis = GameObject.Find("MechChassis");
            Vector3 playerPos = chassis != null ? chassis.transform.position : _playerSpawnOrigin;
            Vector3 playerFwd = chassis != null ? chassis.transform.forward : Vector3.forward;
            playerFwd.y = 0f;
            if (playerFwd.sqrMagnitude < 0.01f) playerFwd = Vector3.forward;
            playerFwd.Normalize();

            Vector3 chosen;
            if (useInitialPoints && initialDropPoints != null && idxInWave < initialDropPoints.Length)
            {
                chosen = EnforceSafeDropPoint(initialDropPoints[idxInWave], playerPos, playerFwd, idxInWave);
            }
            else
            {
                chosen = (spawnPoints != null && spawnPoints.Length > 0)
                    ? spawnPoints[_spawnedCount % spawnPoints.Length]
                    : (playerPos + playerFwd * (minDistanceFromSpawn + 24f));

                bool foundValid = false;
                if (spawnPoints != null && spawnPoints.Length > 0)
                {
                    for (int attempt = 0; attempt < spawnPoints.Length * 2; attempt++)
                    {
                        Vector3 candidate = spawnPoints[Random.Range(0, spawnPoints.Length)];
                        float dPlayer = FlatDistance(playerPos, candidate);
                        float dSpawn = FlatDistance(_playerSpawnOrigin, candidate);
                        if (dSpawn >= minDistanceFromSpawn && dPlayer >= minDistanceFromPlayer && dPlayer <= 215f)
                        {
                            chosen = candidate;
                            foundValid = true;
                            break;
                        }
                    }
                }
                if (!foundValid)
                {
                    chosen = EnforceSafeDropPoint(chosen, playerPos, playerFwd, _spawnedCount);
                }
            }

            LaunchMeteorAt(chosen, playerPos, kind);
            _spawnedCount++;
        }

        private Vector3 EnforceSafeDropPoint(Vector3 rawPoint, Vector3 playerPos, Vector3 fallbackDir, int index)
        {
            Vector3 pt = new Vector3(rawPoint.x, groundY, rawPoint.z);

            float dSpawn = FlatDistance(_playerSpawnOrigin, pt);
            if (dSpawn < minDistanceFromSpawn)
            {
                Vector3 dir = new Vector3(pt.x - _playerSpawnOrigin.x, 0f, pt.z - _playerSpawnOrigin.z);
                if (dir.sqrMagnitude < 1f) dir = fallbackDir;
                dir.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                float lateral = (index % 2 == 0 ? -1f : 1f) * 18f;
                float dist = minDistanceFromSpawn + 18f + (index % 3) * 16f;
                pt = new Vector3(_playerSpawnOrigin.x + dir.x * dist + side.x * lateral, groundY, _playerSpawnOrigin.z + dir.z * dist + side.z * lateral);
            }

            float dPlayer = FlatDistance(playerPos, pt);
            if (dPlayer < minDistanceFromPlayer)
            {
                Vector3 dir = new Vector3(pt.x - playerPos.x, 0f, pt.z - playerPos.z);
                if (dir.sqrMagnitude < 1f) dir = fallbackDir;
                dir.Normalize();
                float dist = minDistanceFromPlayer + 22f;
                pt = new Vector3(playerPos.x + dir.x * dist, groundY, playerPos.z + dir.z * dist);
            }

            return pt;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void LaunchMeteorAt(Vector3 groundPoint, Vector3 playerPos, KaijuEnemyAI.KaijuType kind)
        {
            bool useStylized = MechModelStyleManager.UseStylizedModels;
            GameObject activeGoliath  = (!useStylized && classicGoliathPrefab  != null) ? classicGoliathPrefab  : goliathPrefab;
            GameObject activeSentinel = (!useStylized && classicSentinelPrefab != null) ? classicSentinelPrefab : sentinelPrefab;
            GameObject activeStalker  = (!useStylized && classicStalkerPrefab  != null) ? classicStalkerPrefab  : stalkerPrefab;

            GameObject prefab = null;
            bool isSentinel = false;
            Color? customMeteor = null;
            Color? customPlasma = null;

            switch (kind)
            {
                case KaijuEnemyAI.KaijuType.LeapingStalker:
                    prefab = activeStalker != null ? activeStalker : activeGoliath;
                    customMeteor = new Color(0.26f, 1.0f, 0.14f);
                    customPlasma = new Color(0.75f, 1.0f, 0.12f);
                    break;
                case KaijuEnemyAI.KaijuType.FloatingSentinel:
                    prefab = activeSentinel != null ? activeSentinel : activeGoliath;
                    isSentinel = true;
                    break;
                default:
                    prefab = activeGoliath != null ? activeGoliath : (activeStalker != null ? activeStalker : activeSentinel);
                    break;
            }

            if (prefab == null) return;

            Vector3 groundImpact = new Vector3(groundPoint.x, groundY, groundPoint.z);
            Vector3 finalPos = isSentinel
                ? new Vector3(groundPoint.x, groundY + 12f, groundPoint.z)
                : groundImpact;

            Vector3 lookDir = playerPos - finalPos;
            lookDir.y = 0f;
            Quaternion finalRot = lookDir.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : Quaternion.identity;

            float dur = kind == KaijuEnemyAI.KaijuType.LeapingStalker ? meteorFallDuration * 0.82f : meteorFallDuration;
            KaijuMeteorDrop.Launch(prefab, groundImpact, finalPos, finalRot, isSentinel, dur, customMeteor, customPlasma);
        }
    }
}

