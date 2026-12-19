using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MechVR
{

    public class CityWeaponPod : MonoBehaviour
    {
        public static readonly List<CityWeaponPod> ActivePods = new List<CityWeaponPod>();

        [Header("Pod Identity & Spawning")]
        [SerializeField] private string podLabel = "КАПСУЛА 01";
        [SerializeField] private bool randomizeWeapon = true;
        [SerializeField] private MechWeaponArchetype fixedArchetype = MechWeaponArchetype.PulseRifle;
        [SerializeField] private float respawnDelaySeconds = 18f;
        [SerializeField] private bool managedByLootDirector = false;
        [SerializeField] private bool showWorldLabel = false;

        [Header("Animation & Visuals")]
        [SerializeField] private Transform weaponMount;
        [SerializeField] private float restMountHeight = 5.4f;
        [SerializeField] private float retractedMountHeight = 0.2f;
        [SerializeField] private float liftSpeed = 4.2f;
        [SerializeField] private float spinSpeed = 38f;
        [SerializeField] private Renderer beaconRenderer;
        [SerializeField] private Light podLight;
        [SerializeField] private TextMeshPro statusLabel;

        [Header("Beacon Colors")]
        [SerializeField] private Color readyColor = new Color(0.08f, 0.94f, 1.0f);
        [SerializeField] private Color resupplyColor = new Color(1.0f, 0.16f, 0.62f);

        private MechWeapon _currentWeapon;
        private float _respawnTimer;
        private bool _isStocked;
        private float _currentHeight;

        public MechWeapon CurrentWeapon => _currentWeapon;
        public bool IsStocked => _isStocked;
        public bool IsManagedByDirector => managedByLootDirector;
        public string PodLabel => podLabel;

        private void OnEnable()
        {
            if (!ActivePods.Contains(this)) ActivePods.Add(this);
        }

        private void OnDisable()
        {
            ActivePods.Remove(this);
        }

        public void ConfigurePod(string label, bool randomize, MechWeaponArchetype fixedType, float respawnSec, Transform mount, Renderer beacon, Light lightComp, TextMeshPro tmp)
        {
            podLabel = label;
            randomizeWeapon = randomize;
            fixedArchetype = fixedType;
            respawnDelaySeconds = respawnSec;
            weaponMount = mount;
            beaconRenderer = beacon;
            podLight = lightComp;
            statusLabel = tmp;
        }

        private void Start()
        {
            if (!showWorldLabel && statusLabel != null)
            {
                statusLabel.gameObject.SetActive(false);
            }

            if (weaponMount == null)
            {
                var m = new GameObject("WeaponMount").transform;
                m.SetParent(transform, false);
                m.localPosition = new Vector3(0f, restMountHeight, 0f);
                weaponMount = m;
            }

            var existing = weaponMount.GetComponentInChildren<MechWeapon>();

            if (managedByLootDirector)
            {
                if (existing != null) Destroy(existing.gameObject);
                _isStocked = false;
                _currentWeapon = null;
                _currentHeight = retractedMountHeight;
                weaponMount.localPosition = new Vector3(0f, _currentHeight, 0f);
                SetVisualState(false);
                UpdateLabel();
                return;
            }

            if (existing != null)
            {
                if (randomizeWeapon)
                {
                    Destroy(existing.gameObject);
                    SpawnNewWeapon();
                }
                else
                {
                    AttachToPod(existing);
                }
            }
            else
            {
                SpawnNewWeapon();
            }
        }

        public bool ActivateRandomDrop()
        {
            if (_isStocked) return false;
            SpawnNewWeapon();
            return true;
        }

        private void SpawnNewWeapon()
        {
            var archetype = randomizeWeapon ? MechWeaponFactory.PickRandomCityArchetype() : fixedArchetype;
            _currentHeight = retractedMountHeight;
            weaponMount.localPosition = new Vector3(0f, _currentHeight, 0f);

            var weapon = MechWeaponFactory.CreateWeapon(archetype, weaponMount.position, weaponMount.rotation, weaponMount);
            weapon.transform.localPosition = Vector3.zero;
            weapon.transform.localRotation = Quaternion.identity;

            AttachToPod(weapon);
        }

        private void AttachToPod(MechWeapon weapon)
        {
            _currentWeapon = weapon;
            _isStocked = true;
            _currentWeapon.OnPickedUp += HandleWeaponTaken;
            SetVisualState(true);
            UpdateLabel();
        }

        private void HandleWeaponTaken(MechWeapon taken)
        {
            if (taken != null)
                taken.OnPickedUp -= HandleWeaponTaken;

            _currentWeapon = null;
            _isStocked = false;
            _respawnTimer = respawnDelaySeconds;
            SetVisualState(false);
            UpdateLabel();
        }

        private void SetVisualState(bool ready)
        {
            Color col = ready ? readyColor : resupplyColor;
            if (beaconRenderer != null)
            {
                var mat = beaconRenderer.material;
                mat.color = col;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", col * (ready ? 2.6f : 0.75f));
            }
            if (podLight != null)
            {
                podLight.color = col;
                podLight.intensity = ready ? 32f : 6f;
            }
        }

        private void UpdateLabel()
        {
            if (statusLabel == null) return;
            if (_isStocked && _currentWeapon != null)
            {
                statusLabel.text = $"{podLabel}\n<color=#14F0FF>[{_currentWeapon.WeaponName}]</color>";
            }
            else if (managedByLootDirector)
            {
                statusLabel.text = $"{podLabel}\n<color=#886699>ОЖИДАНИЕ</color>";
            }
            else
            {
                statusLabel.text = $"{podLabel}\n<color=#FF2A9E>ПОПОЛНЕНИЕ {Mathf.CeilToInt(_respawnTimer)}с</color>";
            }
        }

        private void Update()
        {
            if (statusLabel != null && Camera.main != null)
            {
                var st = statusLabel.transform;
                st.rotation = Quaternion.LookRotation(st.position - Camera.main.transform.position);
            }

            if (_isStocked)
            {
                if (_currentWeapon == null)
                {
                    HandleWeaponTaken(null);
                    return;
                }

                _currentHeight = Mathf.MoveTowards(_currentHeight, restMountHeight, liftSpeed * Time.deltaTime);
                float bob = (_currentHeight >= restMountHeight - 0.05f) ? Mathf.Sin(Time.time * 2.2f) * 0.22f : 0f;
                weaponMount.localPosition = new Vector3(0f, _currentHeight + bob, 0f);
                weaponMount.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
            }
            else
            {
                _currentHeight = Mathf.MoveTowards(_currentHeight, retractedMountHeight, liftSpeed * 1.4f * Time.deltaTime);
                weaponMount.localPosition = new Vector3(0f, _currentHeight, 0f);

                if (managedByLootDirector) return;

                _respawnTimer -= Time.deltaTime;
                UpdateLabel();

                if (_respawnTimer <= 0f)
                {
                    SpawnNewWeapon();
                }
            }
        }
    }
}

