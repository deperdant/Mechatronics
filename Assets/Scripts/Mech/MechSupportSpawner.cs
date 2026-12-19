using System.Collections.Generic;
using UnityEngine;

namespace MechVR
{

    public class MechSupportSpawner : MonoBehaviour
    {
        [Header("Mode")]
        [SerializeField] private bool spawnAllImmediately = false;

        [Header("Repair Kit Candidate Points")]
        [SerializeField] private Vector3[] repairKitPositions = new Vector3[]
        {
            new Vector3(0f, -10f, 34f),
            new Vector3(-32f, -10f, 36f),
            new Vector3(32f, -10f, 52f),
            new Vector3(0f, -10f, 96f),
        };
        [SerializeField] private int maxActiveRepairKits = 3;
        [SerializeField] private Vector2 repairSpawnIntervalRange = new Vector2(8f, 15f);
        [SerializeField] private float coreHealAmount = 350f;
        [SerializeField] private float armHealAmount = 175f;

        [Header("Replacement Arm Candidate Points")]
        [SerializeField] private Vector3[] armModulePositions = new Vector3[]
        {
            new Vector3(-11f, -10f, 13f),
            new Vector3(11f, -10f, 13f),
            new Vector3(-22f, -10f, 68f),
            new Vector3(22f, -10f, 68f),
        };
        [SerializeField] private int maxActiveArmModules = 3;
        [SerializeField] private Vector2 armSpawnIntervalRange = new Vector2(7f, 14f);

        [Header("Managed City Weapon Pods (Random Activation)")]
        [SerializeField] private int maxActiveWeaponPods = 4;
        [SerializeField] private Vector2 weaponPodIntervalRange = new Vector2(5f, 10f);

        private MechRepairPickup[] _activeKits;
        private MechArmPickup[] _activeArms;
        private readonly List<CityWeaponPod> _managedPods = new List<CityWeaponPod>();
        private MechHealth _playerHealth;
        private float _nextKitTimer;
        private float _nextArmTimer;
        private float _nextPodTimer;

        public void ConfigurePoints(
            Vector3[] repairPts,
            Vector3[] armPts,
            bool immediateAll = false,
            int maxKits = 3,
            int maxArms = 3,
            int maxPods = 4)
        {
            repairKitPositions = repairPts;
            armModulePositions = armPts;
            spawnAllImmediately = immediateAll;
            maxActiveRepairKits = maxKits;
            maxActiveArmModules = maxArms;
            maxActiveWeaponPods = maxPods;
        }

        private void Start()
        {
            var chassis = GameObject.Find("MechChassis");
            if (chassis != null) _playerHealth = chassis.GetComponent<MechHealth>();

            int kCount = repairKitPositions != null ? repairKitPositions.Length : 0;
            _activeKits = new MechRepairPickup[kCount];

            int aCount = armModulePositions != null ? armModulePositions.Length : 0;
            _activeArms = new MechArmPickup[aCount];

            _managedPods.Clear();
            foreach (var pod in FindObjectsByType<CityWeaponPod>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (pod.IsManagedByDirector) _managedPods.Add(pod);
            }

            if (spawnAllImmediately)
            {
                for (int i = 0; i < kCount; i++) SpawnKitAt(i);
                for (int i = 0; i < aCount; i++) SpawnArmAt(i);
            }
            else
            {

                _nextPodTimer = Random.Range(1.5f, 3.5f);
                _nextKitTimer = Random.Range(4.0f, 8.0f);
                _nextArmTimer = Random.Range(3.0f, 7.0f);
            }
        }

        private void Update()
        {
            bool lowHp = _playerHealth != null && _playerHealth.NormalizedHp < 0.45f;
            bool severed = _playerHealth != null && _playerHealth.HasSeveredArm;

            if (spawnAllImmediately)
            {

                if (_activeKits != null)
                {
                    for (int i = 0; i < _activeKits.Length; i++)
                    {
                        if (_activeKits[i] == null)
                        {
                            _nextKitTimer -= Time.deltaTime;
                            if (_nextKitTimer <= 0f) { SpawnKitAt(i); _nextKitTimer = 8f; }
                            break;
                        }
                    }
                }
                if (_activeArms != null)
                {
                    for (int i = 0; i < _activeArms.Length; i++)
                    {
                        if (_activeArms[i] == null)
                        {
                            _nextArmTimer -= Time.deltaTime;
                            if (_nextArmTimer <= 0f) { SpawnArmAt(i); _nextArmTimer = 8f; }
                            break;
                        }
                    }
                }
                return;
            }

            if (_activeKits != null && _activeKits.Length > 0 && CountActive(_activeKits) < maxActiveRepairKits)
            {
                _nextKitTimer -= Time.deltaTime * (lowHp ? 2.4f : 1.0f);
                if (_nextKitTimer <= 0f)
                {
                    TrySpawnRandomEmptyKit();
                    _nextKitTimer = Random.Range(repairSpawnIntervalRange.x, repairSpawnIntervalRange.y);
                }
            }

            if (_activeArms != null && _activeArms.Length > 0 && CountActive(_activeArms) < maxActiveArmModules)
            {
                _nextArmTimer -= Time.deltaTime * (severed ? 2.6f : 1.0f);
                if (_nextArmTimer <= 0f)
                {
                    TrySpawnRandomEmptyArm();
                    _nextArmTimer = Random.Range(armSpawnIntervalRange.x, armSpawnIntervalRange.y);
                }
            }

            if (_managedPods.Count > 0 && CountStockedPods() < maxActiveWeaponPods)
            {
                _nextPodTimer -= Time.deltaTime;
                if (_nextPodTimer <= 0f)
                {
                    TryActivateRandomStandbyPod();
                    _nextPodTimer = Random.Range(weaponPodIntervalRange.x, weaponPodIntervalRange.y);
                }
            }
        }

        private void TrySpawnRandomEmptyKit()
        {
            var free = new List<int>();
            for (int i = 0; i < _activeKits.Length; i++)
                if (_activeKits[i] == null) free.Add(i);

            if (free.Count == 0) return;
            int idx = free[Random.Range(0, free.Count)];
            SpawnKitAt(idx);
        }

        private void TrySpawnRandomEmptyArm()
        {
            var free = new List<int>();
            for (int i = 0; i < _activeArms.Length; i++)
                if (_activeArms[i] == null) free.Add(i);

            if (free.Count == 0) return;
            int idx = free[Random.Range(0, free.Count)];
            SpawnArmAt(idx);
        }

        private void TryActivateRandomStandbyPod()
        {
            var standby = new List<CityWeaponPod>();
            for (int i = 0; i < _managedPods.Count; i++)
            {
                if (_managedPods[i] != null && !_managedPods[i].IsStocked)
                    standby.Add(_managedPods[i]);
            }
            if (standby.Count == 0) return;
            standby[Random.Range(0, standby.Count)].ActivateRandomDrop();
        }

        private void SpawnKitAt(int index)
        {
            if (index < 0 || index >= repairKitPositions.Length) return;
            var kit = MechRepairPickup.Spawn(repairKitPositions[index], transform, coreHealAmount, armHealAmount);
            _activeKits[index] = kit;
            kit.OnConsumed += _ => { _activeKits[index] = null; };
        }

        private void SpawnArmAt(int index)
        {
            if (index < 0 || index >= armModulePositions.Length) return;
            ArmModuleType chosen;
            if (spawnAllImmediately)
            {

                chosen = (index % 2 == 0) ? ArmModuleType.HeavyTitan : ArmModuleType.OverclockedPlasma;
            }
            else
            {
                float r = Random.value;
                chosen = r < 0.45f ? ArmModuleType.HeavyTitan
                    : (r < 0.88f ? ArmModuleType.OverclockedPlasma : ArmModuleType.StandardCyber);
            }

            var armPickup = MechArmPickup.Spawn(armModulePositions[index], chosen, transform);
            _activeArms[index] = armPickup;
            armPickup.OnConsumed += _ => { _activeArms[index] = null; };
        }

        private static int CountActive<T>(T[] arr) where T : Object
        {
            int c = 0;
            for (int i = 0; i < arr.Length; i++) if (arr[i] != null) c++;
            return c;
        }

        private int CountStockedPods()
        {
            int c = 0;
            for (int i = 0; i < _managedPods.Count; i++)
                if (_managedPods[i] != null && _managedPods[i].IsStocked) c++;
            return c;
        }
    }
}

