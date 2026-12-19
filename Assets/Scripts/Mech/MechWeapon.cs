using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MechVR
{
    public enum WeaponKind
    {
        Melee,
        Firearm,
        Shield
    }

    public class MechWeapon : MonoBehaviour
    {
        public static readonly List<MechWeapon> AllWeapons = new List<MechWeapon>();
        [Header("Identity & Category")]
        [SerializeField] private string weaponName = "Оружие";
        [SerializeField] private WeaponKind weaponKind = WeaponKind.Melee;

        [Header("Melee / Bash Stats")]
        [SerializeField] private float baseDamage = 40f;
        [SerializeField] private float hitCooldown = 0.25f;
        [SerializeField] private float minSwingSpeed = 1.2f;
        [SerializeField] private float impactRecoilPitch = -5f;
        [SerializeField] private float impactRecoilRoll = 3f;

        [Header("Firearm Stats")]
        [SerializeField] private bool isFullAuto = false;
        [SerializeField] private float fireDamage = 60f;
        [SerializeField] private float fireRateSeconds = 0.25f;
        [SerializeField] private float maxRange = 220f;
        [SerializeField] private float spreadDegrees = 1.2f;
        [SerializeField] private int maxAmmo = 18;
        [SerializeField] private float reloadSeconds = 1.6f;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Color tracerColor = new Color(1.0f, 0.72f, 0.15f);
        [SerializeField] private float tracerWidth = 0.16f;
        [SerializeField] private float fireRecoilPitch = -3.2f;
        [SerializeField] private float fireRecoilRoll = 1.6f;

        [Header("Shield Stats")]
        [SerializeField] private float maxShieldHp = 450f;
        [Range(0.1f, 0.98f)]
        [SerializeField] private float blockDamageReduction = 0.85f;
        [SerializeField] private float shieldRechargeRate = 0f;
        [SerializeField] private float shieldRechargeDelay = 3.0f;
        [SerializeField] private Color shieldFlashColor = new Color(0.25f, 0.92f, 1.0f);

        [Header("Attach Offset")]
        [SerializeField] private Vector3 gripLocalPosition = new Vector3(0f, 0.1f, 0.7f);
        [SerializeField] private Vector3 gripLocalEuler = new Vector3(90f, 0f, 0f);

        private Rigidbody _rb;
        private MechArmController _holder;
        private MechPlatformFeedback _feedback;
        private MechBhapticsFeedback _bhaptics;
        private Vector3 _prevWorldPos;
        private Vector3 _worldVelocity;
        private float _lastHitTime;
        private float _nextFireTime;
        private float _lastPlatformRecoilTime;
        private int _currentAmmo;
        private bool _isReloading;
        private float _reloadTimer;
        private float _currentShieldHp;
        private float _lastShieldHitTime;
        private Renderer[] _cachedRenderers;
        private Color[] _origColors;
        private float _shieldFlashTimer;

        public bool IsHeld => _holder != null;
        public string WeaponName => weaponName;
        public WeaponKind Kind => weaponKind;
        public bool IsFullAuto => isFullAuto;
        public int CurrentAmmo => _currentAmmo;
        public int MaxAmmo => maxAmmo;
        public bool IsReloading => _isReloading;
        public float CurrentShieldHp => _currentShieldHp;
        public float MaxShieldHp => maxShieldHp;
        public bool IsShieldActive => IsHeld && weaponKind == WeaponKind.Shield && _currentShieldHp > 0.5f;

        public event System.Action<MechWeapon> OnPickedUp;

        private void OnEnable()
        {
            if (!AllWeapons.Contains(this)) AllWeapons.Add(this);
        }

        private void OnDisable()
        {
            AllWeapons.Remove(this);
        }

        public string GetScannerSummary()
        {
            if (weaponKind == WeaponKind.Firearm)
                return $"{(isFullAuto ? "АВТО" : "ПОЛУАВТ")} | УРОН {Mathf.RoundToInt(fireDamage)} | {maxAmmo} ПАТР | КУРОК";
            if (weaponKind == WeaponKind.Shield)
                return $"ЩИТ {Mathf.RoundToInt(maxShieldHp)} ОЗ | {Mathf.RoundToInt(blockDamageReduction * 100f)}% БЛОК | КУРОК";
            return $"БЛИЖ. БОЙ | УРОН {Mathf.RoundToInt(baseDamage)} | КУРОК";
        }

        public string GetHudDisplayName()
        {
            if (weaponKind == WeaponKind.Firearm)
            {
                if (_isReloading) return $"{weaponName} [ПЕРЕЗАР.]";
                return $"{weaponName} [{_currentAmmo}/{maxAmmo}]";
            }
            if (weaponKind == WeaponKind.Shield)
            {
                return $"{weaponName} [{Mathf.CeilToInt(_currentShieldHp)}/{Mathf.CeilToInt(maxShieldHp)}]";
            }
            return weaponName;
        }

        public void ConfigureMelee(string name, float dmg, Vector3 gripPos, Vector3 gripEuler)
        {
            weaponName = name;
            weaponKind = WeaponKind.Melee;
            baseDamage = dmg;
            gripLocalPosition = gripPos;
            gripLocalEuler = gripEuler;
        }

        public void ConfigureFirearm(
            string name,
            bool fullAuto,
            float dmg,
            float cooldown,
            int ammo,
            float reloadSec,
            Transform muzzle,
            Color tracerCol,
            float width,
            float recoilP,
            float recoilR,
            Vector3 gripPos,
            Vector3 gripEuler)
        {
            weaponName = name;
            weaponKind = WeaponKind.Firearm;
            isFullAuto = fullAuto;
            fireDamage = dmg;
            fireRateSeconds = cooldown;
            maxAmmo = ammo;
            _currentAmmo = ammo;
            reloadSeconds = reloadSec;
            muzzlePoint = muzzle;
            tracerColor = tracerCol;
            tracerWidth = width;
            fireRecoilPitch = recoilP;
            fireRecoilRoll = recoilR;
            baseDamage = 25f;
            gripLocalPosition = gripPos;
            gripLocalEuler = gripEuler;
        }

        public void ConfigureShield(
            string name,
            float shieldHp,
            float reduction,
            float rechargePerSec,
            Color flashCol,
            Vector3 gripPos,
            Vector3 gripEuler)
        {
            weaponName = name;
            weaponKind = WeaponKind.Shield;
            maxShieldHp = shieldHp;
            _currentShieldHp = shieldHp;
            blockDamageReduction = reduction;
            shieldRechargeRate = rechargePerSec;
            shieldFlashColor = flashCol;
            baseDamage = 55f;
            gripLocalPosition = gripPos;
            gripLocalEuler = gripEuler;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _prevWorldPos = transform.position;
            _currentAmmo = maxAmmo;
            _currentShieldHp = maxShieldHp;
            CacheRenderers();
        }

        private void CacheRenderers()
        {
            _cachedRenderers = GetComponentsInChildren<Renderer>(true);
            _origColors = new Color[_cachedRenderers.Length];
            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                if (_cachedRenderers[i] != null && _cachedRenderers[i].sharedMaterial != null && _cachedRenderers[i].sharedMaterial.HasProperty("_BaseColor"))
                    _origColors[i] = _cachedRenderers[i].sharedMaterial.GetColor("_BaseColor");
                else if (_cachedRenderers[i] != null && _cachedRenderers[i].sharedMaterial != null)
                    _origColors[i] = _cachedRenderers[i].sharedMaterial.color;
            }
        }

        public void AttachToHand(MechArmController arm, Transform handJoint, MechPlatformFeedback feedback)
        {
            _holder = arm;
            _feedback = feedback;
            _bhaptics = arm != null ? arm.GetComponentInParent<MechBhapticsFeedback>() : null;

            if (_rb != null)
            {
                _rb.isKinematic = true;
                _rb.useGravity = false;
            }

            foreach (var col in GetComponentsInChildren<Collider>(true))
            {
                col.isTrigger = true;
            }

            transform.SetParent(handJoint, false);
            transform.localPosition = gripLocalPosition;
            transform.localEulerAngles = gripLocalEuler;
            _prevWorldPos = transform.position;

            MechSoundManager.Play2D(MechSfx.WeaponPickup, 0.78f, 0.06f);
            OnPickedUp?.Invoke(this);
        }

        public void DetachFromHand(Vector3 throwVelocity)
        {
            _holder = null;
            _feedback = null;
            _bhaptics = null;
            transform.SetParent(null, true);
            MechSoundManager.Play2D(MechSfx.WeaponDrop, 0.65f, 0.08f);

            var rootCol = GetComponent<Collider>();
            if (rootCol != null) rootCol.isTrigger = false;

            if (_rb != null)
            {
                _rb.isKinematic = false;
                _rb.useGravity = true;
                _rb.linearVelocity = throwVelocity * 0.5f;
            }
        }

        public bool TryFire(bool isLeftArm)
        {
            if (!IsHeld || weaponKind != WeaponKind.Firearm) return false;
            if (_isReloading) return false;
            if (Time.time < _nextFireTime) return false;

            if (_currentAmmo <= 0)
            {
                StartReload();
                return false;
            }

            _currentAmmo--;
            _nextFireTime = Time.time + fireRateSeconds;

            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : transform.position + transform.forward * 1.2f;
            Vector3 forward = muzzlePoint != null ? muzzlePoint.forward : transform.forward;

            if (spreadDegrees > 0.01f)
            {
                Quaternion spread = Quaternion.Euler(
                    Random.Range(-spreadDegrees, spreadDegrees),
                    Random.Range(-spreadDegrees, spreadDegrees),
                    0f
                );
                forward = spread * forward;
            }

            Vector3 endPoint = origin + forward * maxRange;
            bool hitAnything = false;

            var hits = Physics.SphereCastAll(origin, 0.65f, forward, maxRange, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var hit in hits)
            {
                if (hit.collider == null) continue;

                if (_holder != null && hit.collider.transform.IsChildOf(_holder.transform.root)) continue;
                if (hit.collider.transform.IsChildOf(transform)) continue;

                var dummy = hit.collider.GetComponentInParent<EnemyDummy>();
                if (dummy != null && !dummy.IsDefeated)
                {
                    bool isCrit = Random.value < (isFullAuto ? 0.16f : 0.28f);
                    int dmg = Mathf.RoundToInt(fireDamage * (isCrit ? 1.45f : 1.0f));
                    dummy.TakeDamage(dmg, hit.point, forward * 12f, isCrit);
                    endPoint = hit.point;
                    hitAnything = true;
                    break;
                }

                if (hit.collider.isTrigger) continue;

                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                {
                    hit.rigidbody.AddForceAtPosition(forward * (isFullAuto ? 180f : 380f), hit.point, ForceMode.Impulse);
                }

                endPoint = hit.point;
                hitAnything = true;
                break;
            }

            SpawnTracerAndMuzzleFlash(origin, endPoint, hitAnything);
            MechSoundManager.Play2D(
                isFullAuto ? MechSfx.PulseRifleFire : MechSfx.PistolFire,
                isFullAuto ? 0.56f : 0.85f,
                isFullAuto ? 0.12f : 0.08f
            );

            if (_feedback != null && Time.time - _lastPlatformRecoilTime >= (isFullAuto ? 0.18f : 0.12f))
            {
                _lastPlatformRecoilTime = Time.time;
                float sideSign = isLeftArm ? 1f : -1f;
                float mult = isFullAuto ? 0.55f : 0.95f;
                _feedback.AddImpulse(fireRecoilPitch * mult, sideSign * fireRecoilRoll * mult * 0.65f, 0f);
            }

            if (_bhaptics != null)
            {
                _bhaptics.PlayWeaponRecoil(isLeftArm, heavy: !isFullAuto);
            }

            MechControllerHaptics.PulseHand(
                isLeftArm,
                isFullAuto ? 0.65f : 0.92f,
                isFullAuto ? 0.09f : 0.15f,
                _holder != null ? _holder.ActiveGripInteractor : null
            );

            if (_currentAmmo <= 0)
            {
                StartReload();
            }

            return true;
        }

        private void StartReload()
        {
            if (_isReloading) return;
            _isReloading = true;
            _reloadTimer = reloadSeconds;
            MechSoundManager.Play2D(MechSfx.WeaponReload, 0.75f, 0.05f);
        }

        public float AbsorbIncomingDamage(float rawDamage, out bool didBlock, out bool shieldBroke)
        {
            didBlock = false;
            shieldBroke = false;
            if (!IsShieldActive || rawDamage <= 0f) return rawDamage;

            didBlock = true;
            _lastShieldHitTime = Time.time;
            float absorbed = rawDamage * blockDamageReduction;
            float chipDamage = rawDamage - absorbed;

            _currentShieldHp = Mathf.Max(0f, _currentShieldHp - absorbed);
            _shieldFlashTimer = 0.22f;
            ApplyShieldFlash(true);

            if (_feedback != null)
            {
                _feedback.AddImpulse(-5.8f, Random.Range(-3.5f, 3.5f), 0.7f);
            }
            if (_holder != null)
            {
                MechControllerHaptics.PulseHand(
                    _holder.IsLeftArm,
                    _currentShieldHp <= 0.1f ? 1.0f : 0.90f,
                    _currentShieldHp <= 0.1f ? 0.35f : 0.22f,
                    _holder.ActiveGripInteractor
                );
            }

            if (_currentShieldHp <= 0.1f)
            {
                shieldBroke = true;
                MechSoundManager.Play2D(MechSfx.ShieldBreak, 0.92f, 0.05f);

                if (_holder != null)
                {
                    _holder.ForceReleaseWeapon();
                }
                Destroy(gameObject, 0.2f);
            }
            else
            {
                MechSoundManager.Play2D(MechSfx.ShieldBlock, 0.85f, 0.08f);
            }

            return chipDamage;
        }

        private void ApplyShieldFlash(bool active)
        {
            if (_cachedRenderers == null || _cachedRenderers.Length == 0) CacheRenderers();
            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                var r = _cachedRenderers[i];
                if (r == null) continue;
                var mat = r.material;
                if (active)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", shieldFlashColor * 3.0f);
                }
                else
                {
                    mat.SetColor("_EmissionColor", Color.black);
                }
            }
        }

        private static Shader _cachedUnlitShader;
        private static readonly System.Collections.Generic.Dictionary<Color32, Material> _cachedTracerMats = new System.Collections.Generic.Dictionary<Color32, Material>();
        private static Material _cachedImpactMat;

        private static Material GetCachedTracerMat(Color col)
        {
            Color32 key = col;
            if (_cachedTracerMats.TryGetValue(key, out var existing) && existing != null) return existing;
            if (_cachedUnlitShader == null)
                _cachedUnlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            var m = new Material(_cachedUnlitShader);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            _cachedTracerMats[key] = m;
            return m;
        }

        private void SpawnTracerAndMuzzleFlash(Vector3 start, Vector3 end, bool showImpact)
        {
            var mat = GetCachedTracerMat(tracerColor);

            var bolt = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bolt.name = "MechTracerBolt";
            var col = bolt.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Vector3 delta = end - start;
            float len = Mathf.Max(0.5f, delta.magnitude);
            bolt.transform.position = start + delta * 0.5f;
            bolt.transform.up = delta.normalized;
            bolt.transform.localScale = new Vector3(tracerWidth, len * 0.5f, tracerWidth);
            bolt.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(bolt, 0.08f);

            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            var fcol = flash.GetComponent<Collider>();
            if (fcol != null) Destroy(fcol);
            flash.transform.position = start;
            flash.transform.localScale = Vector3.one * (isFullAuto ? 0.85f : 1.35f);
            flash.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(flash, 0.055f);

            if (showImpact)
            {
                var impact = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                impact.name = "BulletImpactSpark";
                var icol = impact.GetComponent<Collider>();
                if (icol != null) Destroy(icol);
                impact.transform.position = end;
                impact.transform.localScale = Vector3.one * (isFullAuto ? 1.1f : 1.7f);
                if (_cachedImpactMat == null)
                    _cachedImpactMat = GetCachedTracerMat(new Color(1f, 0.92f, 0.6f));
                impact.GetComponent<Renderer>().sharedMaterial = _cachedImpactMat;
                Destroy(impact, 0.09f);
            }
        }

        private void Update()
        {
            if (_isReloading)
            {
                _reloadTimer -= Time.deltaTime;
                if (_reloadTimer <= 0f)
                {
                    _isReloading = false;
                    _currentAmmo = maxAmmo;
                }
            }

            if (weaponKind == WeaponKind.Shield)
            {
                if (_shieldFlashTimer > 0f)
                {
                    _shieldFlashTimer -= Time.deltaTime;
                    if (_shieldFlashTimer <= 0f) ApplyShieldFlash(false);
                }

                if (shieldRechargeRate > 0f && _currentShieldHp > 0f && _currentShieldHp < maxShieldHp)
                {
                    if (Time.time - _lastShieldHitTime >= shieldRechargeDelay)
                    {
                        _currentShieldHp = Mathf.Min(maxShieldHp, _currentShieldHp + shieldRechargeRate * Time.deltaTime);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (Time.deltaTime > 0.0001f)
            {
                _worldVelocity = (transform.position - _prevWorldPos) / Time.deltaTime;
            }
            _prevWorldPos = transform.position;
        }

        private void OnTriggerEnter(Collider other)
        {
            TryHit(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TryHit(other);
        }

        private void TryHit(Collider other)
        {
            if (!IsHeld) return;
            if (Time.time - _lastHitTime < hitCooldown) return;

            var dummy = other.GetComponentInParent<EnemyDummy>();
            if (dummy == null || dummy.IsGrabbed) return;

            float speed = _worldVelocity.magnitude;
            if (speed < minSwingSpeed) return;

            _lastHitTime = Time.time;
            float speedMultiplier = Mathf.Clamp(speed / 6f, 0.7f, 2.5f);
            int finalDamage = Mathf.RoundToInt(baseDamage * speedMultiplier);
            bool isCrit = speedMultiplier >= 1.6f;

            Vector3 hitPoint = other.ClosestPoint(transform.position);
            dummy.TakeDamage(finalDamage, hitPoint, _worldVelocity, isCrit);
            MechSoundManager.Play3D(MechSfx.MeleeSlashHit, hitPoint, 0.85f, 18f, 160f, 0.12f);

            if (_feedback != null)
            {
                _feedback.AddImpulse(impactRecoilPitch * 1.15f, Random.Range(-impactRecoilRoll, impactRecoilRoll), 0.8f);
            }
            if (_bhaptics != null && _holder != null)
            {
                _bhaptics.PlayWeaponRecoil(_holder.IsLeftArm, heavy: true);
            }
            if (_holder != null)
            {
                MechControllerHaptics.PulseHand(
                    _holder.IsLeftArm,
                    isCrit ? 1.0f : 0.90f,
                    isCrit ? 0.24f : 0.17f,
                    _holder.ActiveGripInteractor
                );
            }
        }
    }
}

