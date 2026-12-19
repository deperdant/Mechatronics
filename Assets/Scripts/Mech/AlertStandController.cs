using UnityEngine;

namespace MechVR
{

    public class AlertStandController : MonoBehaviour
    {
        [Header("Materials")]
        [SerializeField] private Material standbyScreenMaterial;
        [SerializeField] private Material alertScreenMaterial;

        [Header("Behavior")]
        [SerializeField] private bool startInAlertMode = false;
        [SerializeField] private Light sirenLight;
        [SerializeField] private float pulseSpeed = 4.5f;

        private Renderer[] _renderers;
        private int[] _screenSlotIndices;
        private bool _isAlert;

        private void Awake()
        {
            CacheScreenSlots();
            SetAlertState(startInAlertMode);
        }

        private void OnEnable()
        {
            KaijuWaveSpawner.OnInvasionAlertChanged += HandleInvasionAlert;
            if (KaijuWaveSpawner.IsAlertActive)
            {
                SetAlertState(true);
            }
        }

        private void OnDisable()
        {
            KaijuWaveSpawner.OnInvasionAlertChanged -= HandleInvasionAlert;
        }

        private void HandleInvasionAlert(bool active)
        {
            SetAlertState(active);
        }

        public void Configure(Material idleMat, Material activeMat, Light beaconLight, bool defaultAlert = false)
        {
            standbyScreenMaterial = idleMat;
            alertScreenMaterial = activeMat;
            sirenLight = beaconLight;
            startInAlertMode = defaultAlert;
            CacheScreenSlots();
            SetAlertState(defaultAlert);
        }

        public void SetAlertState(bool active)
        {
            _isAlert = active;
            Material target = active ? alertScreenMaterial : standbyScreenMaterial;
            if (target != null && _renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    int slot = _screenSlotIndices[i];
                    if (slot < 0 || _renderers[i] == null) continue;
                    var mats = _renderers[i].sharedMaterials;
                    if (slot < mats.Length && mats[slot] != target)
                    {
                        mats[slot] = target;
                        _renderers[i].sharedMaterials = mats;
                    }
                }
            }

            if (sirenLight != null)
            {
                sirenLight.color = active
                    ? new Color(1.0f, 0.12f, 0.18f)
                    : new Color(0.10f, 0.85f, 1.0f);
                sirenLight.intensity = active ? 18f : 4f;
            }
        }

        private void Update()
        {
            if (sirenLight == null) return;
            if (_isAlert)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed * Mathf.PI);
                sirenLight.intensity = Mathf.Lerp(4f, 24f, pulse);
            }
        }

        private void CacheScreenSlots()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _screenSlotIndices = new int[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _screenSlotIndices[i] = -1;
                var mats = _renderers[i].sharedMaterials;
                for (int s = 0; s < mats.Length; s++)
                {
                    if (mats[s] == null) continue;
                    string n = mats[s].name;
                    if (n.StartsWith("Env_Sign_AlertStand"))
                    {
                        _screenSlotIndices[i] = s;
                        break;
                    }
                }
            }
        }
    }
}

