using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MechVR
{

    public class EnemyDummy : MonoBehaviour
    {
        public static readonly List<EnemyDummy> ActiveEnemies = new List<EnemyDummy>();
        public static int TotalKills { get; private set; }

        [Header("Identity & Stats")]
        [SerializeField] private string enemyDisplayName = "КАЙДЗЮ-01";
        [SerializeField] private float maxHp = 1000f;
        [SerializeField] private bool destroyOnDefeat = false;
        [SerializeField] private float respawnDelay = 2.5f;
        [SerializeField] private bool canBeGrabbed = true;
        [SerializeField] private float grabVerticalOffset = -4.2f;

        [Header("Visuals")]
        [SerializeField] private bool showWorldLabel = false;
        [SerializeField] private Renderer[] flashRenderers;
        [SerializeField] private Transform wobblePivot;
        [SerializeField] private TextMeshPro statusText;
        [SerializeField] private Transform hpBarFill;

        private float _currentHp;
        private float _flashTimer;
        private float _respawnTimer;
        private bool _isDefeated;
        private int _lastDamage;
        private int _totalDamage;
        private static readonly int PropHitFlash = Shader.PropertyToID("_HitFlashColor");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static Material _cachedImpactRingMat;
        private MaterialPropertyBlock _mpb;
        private bool _flashActive;
        private Vector3 _wobbleEuler;
        private Vector3 _wobbleVel;

        private bool _isGrabbed;
        private bool _isBeingThrown;
        private Transform _grabHand;
        private Vector3 _grabLocalOffset;
        private Vector3 _throwVelocity;
        private Vector3 _throwOriginPos;
        private Vector3 _throwSpinAxis;
        private float _throwGroundY = -10f;
        private float _throwElapsed;
        private float _grabCooldownTimer;

        public string DisplayName => enemyDisplayName;
        public float CurrentHp => _currentHp;
        public float MaxHp => maxHp;
        public float NormalizedHp => maxHp > 0.01f ? Mathf.Clamp01(_currentHp / maxHp) : 0f;
        public int LastDamage => _lastDamage;
        public int TotalDamage => _totalDamage;
        public bool IsDefeated => _isDefeated;
        public bool IsGrabbed => _isGrabbed;
        public bool IsBeingThrown => _isBeingThrown;
        public bool CanBeGrabbed => canBeGrabbed && !_isDefeated && !_isGrabbed && !_isBeingThrown && _grabCooldownTimer <= 0f;

        public event System.Action OnDefeated;
        public static event System.Action<EnemyDummy, int> OnAnyEnemyDamaged;
        public static event System.Action<EnemyDummy> OnAnyEnemyDefeated;

        public void ApplyDifficultyHealthScale(float multiplier)
        {
            float m = Mathf.Clamp(multiplier, 0.35f, 3.0f);
            maxHp = Mathf.Round(maxHp * m);
            _currentHp = maxHp;
            UpdateUI();
        }

        private void OnEnable()
        {
            if (!ActiveEnemies.Contains(this)) ActiveEnemies.Add(this);
        }

        private void OnDisable()
        {
            ActiveEnemies.Remove(this);
        }

        private void Awake()
        {
            if (destroyOnDefeat)
            {
                maxHp = Mathf.Round(maxHp * MechGameSettings.EnemyHpMultiplier);
            }
            _currentHp = maxHp;
            _mpb = new MaterialPropertyBlock();
            if (!showWorldLabel)
            {
                if (statusText != null)
                {
                    var uiParent = statusText.transform.parent;
                    if (uiParent != null && (uiParent.name == "EnemyUI" || uiParent.name == "DummyUI"))
                        uiParent.gameObject.SetActive(false);
                    else
                        statusText.gameObject.SetActive(false);
                }
            }
            UpdateUI();
        }

        public static EnemyDummy FindNearest(Vector3 worldPos)
        {
            EnemyDummy best = null;
            float bestSqr = float.MaxValue;
            for (int i = ActiveEnemies.Count - 1; i >= 0; i--)
            {
                var e = ActiveEnemies[i];
                if (e == null) { ActiveEnemies.RemoveAt(i); continue; }
                if (e.IsDefeated) continue;
                float sqr = (e.transform.position - worldPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = e;
                }
            }
            return best;
        }

        public bool BeginGrab(Transform handTransform)
        {
            if (!CanBeGrabbed || handTransform == null) return false;
            _isGrabbed = true;
            _isBeingThrown = false;
            _grabHand = handTransform;

            _grabLocalOffset = new Vector3(0f, grabVerticalOffset, 2.2f);
            FloatingDamageText.SpawnText(transform.position + Vector3.up * 4.5f, "СХВАЧЕН!", new Color(0.08f, 0.94f, 1.0f));
            return true;
        }

        public void ReleaseAndThrow(Vector3 worldThrowVelocity, float groundY = -10f)
        {
            if (!_isGrabbed) return;
            _isGrabbed = false;
            _grabHand = null;
            _isBeingThrown = true;
            _throwVelocity = worldThrowVelocity;
            _throwOriginPos = transform.position;
            _throwGroundY = groundY;
            _throwElapsed = 0f;
            _grabCooldownTimer = 3.8f;
            _throwSpinAxis = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.5f, 0.5f), Random.Range(-1f, 1f)).normalized;
            if (_throwSpinAxis.sqrMagnitude < 0.01f) _throwSpinAxis = Vector3.right;
        }

        public void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection, bool isCritical = false)
        {
            if (_isDefeated || amount <= 0) return;

            _currentHp = Mathf.Max(0f, _currentHp - amount);
            _lastDamage = amount;
            _totalDamage += amount;
            _flashTimer = 0.14f;
            OnAnyEnemyDamaged?.Invoke(this, amount);

            Vector3 localDir = transform.InverseTransformDirection(hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : -transform.forward);
            _wobbleVel += new Vector3(localDir.z, 0f, -localDir.x) * (isCritical ? 180f : 110f);

            FloatingDamageText.Spawn(hitPoint, amount, isCritical);
            MechSoundManager.Play3D(
                isCritical ? MechSfx.EnemyCritHit : MechSfx.EnemyHit,
                hitPoint,
                isCritical ? 0.78f : 0.62f,
                22f,
                200f,
                0.12f
            );

            if (_currentHp <= 0f)
            {
                _isDefeated = true;
                _isGrabbed = false;
                _grabHand = null;
                _isBeingThrown = false;
                TotalKills++;
                _respawnTimer = destroyOnDefeat ? 1.2f : respawnDelay;
                MechSoundManager.Play3D(MechSfx.EnemyDefeated, transform.position + Vector3.up * 4f, 0.95f, 28f, 240f, 0.08f);
                OnDefeated?.Invoke();
                OnAnyEnemyDefeated?.Invoke(this);
            }

            UpdateUI();
        }

        private void Update()
        {
            if (_grabCooldownTimer > 0f && !_isBeingThrown)
            {
                _grabCooldownTimer -= Time.deltaTime;
            }

            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                SetRendererFlash(_flashTimer > 0f);
            }

            if (_isGrabbed)
            {
                if (_grabHand == null)
                {
                    ReleaseAndThrow(Vector3.down * 6f, _throwGroundY);
                }
                else
                {
                    Vector3 targetPos = _grabHand.TransformPoint(_grabLocalOffset);
                    transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * 22f);

                    float struggle = Mathf.Sin(Time.time * 18f) * 10f;
                    transform.rotation = Quaternion.Slerp(transform.rotation, _grabHand.rotation * Quaternion.Euler(struggle, 0f, struggle * 0.7f), Time.deltaTime * 14f);
                }
            }
            else if (_isBeingThrown)
            {
                UpdateThrownFlight();
            }

            if (wobblePivot != null)
            {
                _wobbleVel += (-_wobbleEuler * 65f - _wobbleVel * 7f) * Time.deltaTime;
                _wobbleEuler += _wobbleVel * Time.deltaTime;
                wobblePivot.localRotation = Quaternion.Euler(_wobbleEuler);
            }

            if (statusText != null && Camera.main != null)
            {
                var t = statusText.transform;
                t.rotation = Quaternion.LookRotation(t.position - Camera.main.transform.position);
            }

            if (_isDefeated)
            {
                _respawnTimer -= Time.deltaTime;
                if (destroyOnDefeat)
                {
                    transform.localScale = Vector3.Lerp(transform.localScale, Vector3.zero, Time.deltaTime * 4f);
                    if (_respawnTimer <= 0f)
                    {
                        Destroy(gameObject);
                    }
                }
                else if (_respawnTimer <= 0f)
                {
                    _isDefeated = false;
                    _currentHp = maxHp;
                    _lastDamage = 0;
                    _totalDamage = 0;
                    UpdateUI();
                }
            }
        }

        private void UpdateThrownFlight()
        {
            float dt = Time.deltaTime;
            _throwElapsed += dt;
            _throwVelocity += Vector3.down * (34f * dt);

            Vector3 step = _throwVelocity * dt;
            float dist = step.magnitude;

            transform.Rotate(_throwSpinAxis, 240f * dt, Space.World);

            if (dist > 0.05f && _throwElapsed > 0.08f)
            {
                Vector3 center = transform.position + Vector3.up * 4.5f;
                var hits = Physics.SphereCastAll(center, 2.4f, step.normalized, dist + 0.5f, ~0, QueryTriggerInteraction.Ignore);
                foreach (var h in hits)
                {
                    if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;

                    if (h.collider.GetComponentInParent<MechHealth>() != null) continue;

                    var otherEnemy = h.collider.GetComponentInParent<EnemyDummy>();
                    if (otherEnemy != null && otherEnemy != this && !otherEnemy.IsDefeated)
                    {
                        int splashDmg = Mathf.RoundToInt(Mathf.Clamp(_throwVelocity.magnitude * 5.2f, 110f, 260f));
                        otherEnemy.TakeDamage(splashDmg, h.point, _throwVelocity, isCritical: true);
                        TriggerThrowImpact(h.point, bonusMultiplier: 1.25f);
                        return;
                    }

                    TriggerThrowImpact(h.point, bonusMultiplier: 1.15f);
                    return;
                }
            }

            transform.position += step;

            if (transform.position.y <= _throwGroundY || _throwElapsed > 4.5f)
            {
                transform.position = new Vector3(transform.position.x, Mathf.Max(_throwGroundY, transform.position.y), transform.position.z);
                TriggerThrowImpact(transform.position + Vector3.up * 2f, bonusMultiplier: 1.0f);
            }
        }

        private void TriggerThrowImpact(Vector3 impactPoint, float bonusMultiplier)
        {
            _isBeingThrown = false;
            _grabCooldownTimer = Mathf.Max(_grabCooldownTimer, 3.8f);
            float impactSpeed = _throwVelocity.magnitude;
            float flownDist = Vector3.Distance(_throwOriginPos, transform.position);

            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);

            if (impactSpeed < 16f || flownDist < 5.5f || _throwElapsed < 0.20f)
            {
                return;
            }

            int slamDamage = Mathf.RoundToInt(Mathf.Clamp(impactSpeed * 5.2f * bonusMultiplier, 110f, 320f));

            SpawnThrowImpactBurst(impactPoint);
            MechSoundManager.Play3D(MechSfx.ThrowSlamImpact, impactPoint, 1.0f, 28f, 260f, 0.08f);
            FloatingDamageText.SpawnText(impactPoint + Vector3.up * 4f, $"УДАР! -{slamDamage}!", new Color(1.0f, 0.25f, 0.65f));
            TakeDamage(slamDamage, impactPoint, _throwVelocity, isCritical: true);

            var chassis = GameObject.Find("MechChassis");
            if (chassis != null)
            {
                var platform = chassis.GetComponentInChildren<MechPlatformFeedback>(true);
                if (platform != null) platform.AddImpulse(-4.5f, Random.Range(-3f, 3f), 0.9f);
                var bhaptics = chassis.GetComponent<MechBhapticsFeedback>();
                if (bhaptics != null) bhaptics.PlayMeteorImpact(impactPoint);
            }
        }

        private static void SpawnThrowImpactBurst(Vector3 pos)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "ThrowImpactRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = pos;
            ring.transform.localScale = new Vector3(11f, 0.22f, 11f);
            if (_cachedImpactRingMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
                _cachedImpactRingMat = new Material(shader);
                var col = new Color(1.0f, 0.16f, 0.62f);
                _cachedImpactRingMat.color = col;
                if (_cachedImpactRingMat.HasProperty("_BaseColor")) _cachedImpactRingMat.SetColor("_BaseColor", col);
            }
            ring.GetComponent<Renderer>().sharedMaterial = _cachedImpactRingMat;
            Destroy(ring, 0.28f);
        }

        private void SetRendererFlash(bool active)
        {
            if (flashRenderers == null || active == _flashActive) return;
            _flashActive = active;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            for (int i = 0; i < flashRenderers.Length; i++)
            {
                var r = flashRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                if (active)
                {
                    _mpb.SetColor(PropHitFlash, new Color(1.4f, 0.9f, 1.1f, 1f));
                    _mpb.SetColor(PropBaseColor, new Color(1.0f, 0.72f, 0.85f, 1f));
                }
                else
                {
                    _mpb.Clear();
                }
                r.SetPropertyBlock(_mpb);
            }
        }

        private void UpdateUI()
        {
            if (hpBarFill != null)
            {
                float ratio = Mathf.Clamp01(_currentHp / maxHp);
                hpBarFill.localScale = new Vector3(ratio, 1f, 1f);
            }

            if (statusText != null)
            {
                statusText.text = _isDefeated
                    ? $"{enemyDisplayName} УНИЧТОЖЕН!"
                    : $"{enemyDisplayName}  {Mathf.CeilToInt(_currentHp)}/{Mathf.CeilToInt(maxHp)}";
            }
        }
    }
}

