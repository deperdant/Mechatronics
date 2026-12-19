using UnityEngine;
using UnityEngine.Serialization;

namespace MechVR
{

    [RequireComponent(typeof(EnemyDummy))]
    public class KaijuEnemyAI : MonoBehaviour
    {
        public enum KaijuType { MeleeGoliath, FloatingSentinel, LeapingStalker }

        [Header("Archetype")]
        [FormerlySerializedAs("angelType")]
        [SerializeField] private KaijuType kaijuType = KaijuType.MeleeGoliath;
        [SerializeField] private float moveSpeed = 4.8f;
        [SerializeField] private float turnSpeed = 3.5f;
        [SerializeField] private float attackRange = 9.0f;
        [SerializeField] private float preferredHoverHeight = 12.0f;

        [Header("Combat")]
        [SerializeField] private float attackDamage = 45f;
        [SerializeField] private float attackCooldown = 2.8f;
        [SerializeField] private float groundY = -10f;

        [Header("Stalker Leap Settings")]
        [SerializeField] private float leapMinRange = 8.5f;
        [SerializeField] private float leapMaxRange = 32.0f;
        [SerializeField] private float leapCooldown = 4.2f;
        [SerializeField] private float leapTelegraphSeconds = 0.55f;
        [SerializeField] private float leapFlightSeconds = 0.72f;
        [SerializeField] private float leapArcHeight = 8.5f;
        [SerializeField] private float leapImpactDamage = 34f;

        [Header("Animated Parts")]
        [SerializeField] private Animator enemyAnimator;
        [SerializeField] private Transform leftArmPivot;
        [SerializeField] private Transform rightArmPivot;
        [SerializeField] private Transform leftLegPivot;
        [SerializeField] private Transform rightLegPivot;
        [SerializeField] private Transform crystalSpinPivot;
        [SerializeField] private bool spinAroundForwardAxis = false;
        [SerializeField] private Transform beamVisual;
        [SerializeField] private Transform bodyPivot;

        private EnemyDummy _enemy;
        private Transform _playerTarget;
        private MechHealth _playerHealth;
        private HoloCanopyController _holoCanopy;
        private float _attackTimer;
        private float _animPhase;
        private float _attackSwingTimer;
        private float _beamShowTimer;

        private enum StalkerState { Hunting, TelegraphCrouch, MidAirLeap }
        private StalkerState _stalkerState = StalkerState.Hunting;
        private float _leapCooldownTimer;
        private float _stalkerStateTimer;
        private Vector3 _leapStartPos;
        private Vector3 _leapEndPos;
        private float _weaveSeed;
        private Vector3 _baseBodyLocalPos;
        private Vector3 _baseBodyLocalScale = Vector3.one;
        private Quaternion _baseBodyLocalRot = Quaternion.identity;

        public bool IsMidAirLeaping => kaijuType == KaijuType.LeapingStalker && _stalkerState == StalkerState.MidAirLeap;

        private void Awake()
        {
            _enemy = GetComponent<EnemyDummy>();
            _weaveSeed = Random.Range(0f, 100f);
            if (enemyAnimator == null) enemyAnimator = GetComponentInChildren<Animator>(true);

            if (kaijuType == KaijuType.LeapingStalker)
            {
                attackRange = Mathf.Max(attackRange, 10.5f);
                attackDamage = Mathf.Max(attackDamage, 32f);
                leapImpactDamage = Mathf.Max(leapImpactDamage, 38f);
                attackCooldown = Mathf.Min(attackCooldown, 1.85f);
            }
            else if (kaijuType == KaijuType.MeleeGoliath)
            {
                attackRange = Mathf.Max(attackRange, 10.5f);
            }
            if (bodyPivot != null)
            {
                _baseBodyLocalPos = bodyPivot.localPosition;
                _baseBodyLocalScale = bodyPivot.localScale;
                _baseBodyLocalRot = bodyPivot.localRotation;
            }
        }

        private void Start()
        {
            var chassis = GameObject.Find("MechChassis");
            if (chassis != null)
            {
                _playerTarget = chassis.transform;
                _playerHealth = chassis.GetComponent<MechHealth>();
                _holoCanopy = chassis.GetComponentInChildren<HoloCanopyController>(true);
            }
            _attackTimer = Random.Range(0.8f, attackCooldown);
            _leapCooldownTimer = Random.Range(0.4f, 0.9f);
            if (beamVisual != null) beamVisual.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_enemy == null || _enemy.IsDefeated || _playerTarget == null) return;

            if (_enemy.IsGrabbed || _enemy.IsBeingThrown)
            {
                _stalkerState = StalkerState.Hunting;
                if (bodyPivot != null)
                {
                    bodyPivot.localPosition = _baseBodyLocalPos;
                    bodyPivot.localRotation = _baseBodyLocalRot;
                    bodyPivot.localScale = _baseBodyLocalScale;
                }
                return;
            }

            if (_holoCanopy != null && !_holoCanopy.IsActivated) return;

            Vector3 targetPos = _playerTarget.position;
            Vector3 toPlayer = targetPos - transform.position;
            Vector3 flatToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
            float flatDist = flatToPlayer.magnitude;

            if (flatDist > 0.5f && _stalkerState != StalkerState.MidAirLeap)
            {
                Quaternion targetRot = Quaternion.LookRotation(flatToPlayer.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
            }

            switch (kaijuType)
            {
                case KaijuType.MeleeGoliath:
                    UpdateMeleeGoliath(flatToPlayer, flatDist);
                    break;
                case KaijuType.FloatingSentinel:
                    UpdateFloatingSentinel(flatToPlayer, flatDist);
                    break;
                case KaijuType.LeapingStalker:
                    UpdateLeapingStalker(flatToPlayer, flatDist);
                    break;
            }
        }

        private void MoveHorizontallyAvoidingBuildings(Vector3 desiredDir, float speed, float keepY)
        {
            desiredDir.y = 0f;
            if (desiredDir.sqrMagnitude < 0.0001f) return;
            desiredDir.Normalize();

            float step = speed * Time.deltaTime;
            float probeRadius = kaijuType == KaijuType.LeapingStalker ? 1.8f : 2.4f;
            float probeDist = step + 2.6f;
            float probeY = kaijuType == KaijuType.FloatingSentinel ? Mathf.Max(keepY, groundY + 6f) : (groundY + 4.5f);
            Vector3 probeOrigin = new Vector3(transform.position.x, probeY, transform.position.z);

            Vector3 chosenDir = desiredDir;
            if (IsBlockedByBuilding(probeOrigin, probeRadius, desiredDir, probeDist, out RaycastHit blockHit))
            {

                Vector3 slide = Vector3.ProjectOnPlane(desiredDir, blockHit.normal);
                slide.y = 0f;
                if (slide.sqrMagnitude > 0.02f && !IsBlockedByBuilding(probeOrigin, probeRadius, slide.normalized, probeDist, out _))
                {
                    chosenDir = slide.normalized;
                }
                else
                {

                    float[] angles = { 35f, -35f, 70f, -70f, 110f, -110f, 145f, -145f };
                    bool found = false;
                    for (int i = 0; i < angles.Length; i++)
                    {
                        Vector3 cand = Quaternion.Euler(0f, angles[i], 0f) * desiredDir;
                        if (!IsBlockedByBuilding(probeOrigin, probeRadius, cand, probeDist + 1.0f, out _))
                        {
                            chosenDir = cand;
                            found = true;
                            break;
                        }
                    }

                    if (!found)
                    {
                        Vector3 pushOut = new Vector3(blockHit.normal.x, 0f, blockHit.normal.z);
                        chosenDir = pushOut.sqrMagnitude > 0.01f ? pushOut.normalized : desiredDir * 0.4f;
                    }
                }
            }

            if (chosenDir.sqrMagnitude > 0.001f)
            {
                Vector3 nextPos = transform.position + chosenDir * step;
                nextPos.y = keepY;
                transform.position = nextPos;
            }
        }

        private bool IsBlockedByBuilding(Vector3 origin, float radius, Vector3 dir, float maxDist, out RaycastHit bestHit)
        {
            bestHit = default;
            var hits = Physics.SphereCastAll(origin, radius, dir, maxDist, ~0, QueryTriggerInteraction.Ignore);
            float closest = float.MaxValue;
            bool blocked = false;
            for (int i = 0; i < hits.Length; i++)
            {

                if (hits[i].distance <= 0.01f) continue;
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col.GetComponentInParent<EnemyDummy>() != null) continue;
                if (col.GetComponentInParent<MechHealth>() != null) continue;
                if (col is TerrainCollider) continue;

                if (hits[i].normal.y > 0.72f) continue;

                if (hits[i].distance < closest)
                {
                    closest = hits[i].distance;
                    bestHit = hits[i];
                    blocked = true;
                }
            }
            return blocked;
        }

        private void UpdateMeleeGoliath(Vector3 flatToPlayer, float flatDist)
        {
            bool moving = flatDist > attackRange;
            if (moving)
            {
                MoveHorizontallyAvoidingBuildings(flatToPlayer.normalized, moveSpeed, groundY);
                _animPhase += Time.deltaTime * 5.2f;
            }
            else
            {
                _animPhase = Mathf.Lerp(_animPhase, 0f, Time.deltaTime * 4f);
            }

            float legSwing = moving ? Mathf.Sin(_animPhase) * 28f : 0f;
            if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);

            _attackTimer -= Time.deltaTime;
            if (!moving && _attackTimer <= 0f)
            {
                _attackTimer = attackCooldown;
                _attackSwingTimer = 0.72f;
                if (enemyAnimator != null) enemyAnimator.SetTrigger("Attack");
                MechSoundManager.Play3D(MechSfx.EnemyAttackSlash, transform.position + Vector3.up * 5f, 0.82f, 22f, 180f, 0.10f);
                if (_playerHealth != null)
                {
                    _playerHealth.TakeDamage(attackDamage, transform.position, isLaser: false);
                }
            }

            if (enemyAnimator != null)
            {
                enemyAnimator.SetFloat("Speed", moving ? 1f : 0f, 0.12f, Time.deltaTime);
            }

            if (_attackSwingTimer > 0f)
            {
                _attackSwingTimer -= Time.deltaTime;
                float swingT = Mathf.Sin((_attackSwingTimer / 0.72f) * Mathf.PI);
                float swingAngle = swingT * -95f;
                if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(swingAngle, 0f, -15f);
                if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(swingAngle * 0.6f, 0f, 15f);

                if (enemyAnimator == null && leftArmPivot == null && bodyPivot != null)
                {
                    bodyPivot.localPosition = _baseBodyLocalPos + new Vector3(0f, swingT * 0.6f, swingT * 1.45f);
                    bodyPivot.localRotation = _baseBodyLocalRot * Quaternion.Euler(swingT * 28f, swingT * 22f, -swingT * 8f);
                    bodyPivot.localScale = Vector3.Scale(_baseBodyLocalScale, new Vector3(1f + swingT * 0.08f, 1f - swingT * 0.06f, 1f + swingT * 0.08f));
                }
            }
            else
            {
                float armSway = moving ? -legSwing * 0.7f : Mathf.Sin(Time.time * 2f) * 6f;
                if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(armSway, 0f, 12f);
                if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(-armSway, 0f, -12f);

                if (enemyAnimator == null && leftLegPivot == null && bodyPivot != null)
                {
                    float stompHop = moving ? Mathf.Abs(Mathf.Sin(_animPhase)) * 0.65f : 0f;
                    float waddleRoll = moving ? Mathf.Sin(_animPhase) * 8.5f : 0f;
                    float forwardLean = moving ? 8.0f : Mathf.Sin(Time.time * 2.2f + _weaveSeed) * 2.5f;
                    float breathe = 1f + Mathf.Sin(Time.time * 2.8f + _weaveSeed) * 0.03f;
                    float squash = moving ? (1f - Mathf.Abs(Mathf.Sin(_animPhase)) * 0.05f) : breathe;

                    bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, _baseBodyLocalPos + new Vector3(0f, stompHop, 0f), Time.deltaTime * 12f);
                    bodyPivot.localRotation = Quaternion.Slerp(bodyPivot.localRotation, _baseBodyLocalRot * Quaternion.Euler(forwardLean, 0f, waddleRoll), Time.deltaTime * 10f);
                    bodyPivot.localScale = Vector3.Lerp(bodyPivot.localScale, Vector3.Scale(_baseBodyLocalScale, new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash))), Time.deltaTime * 10f);
                }
            }
        }

        private void UpdateFloatingSentinel(Vector3 flatToPlayer, float flatDist)
        {
            float hoverY = groundY + preferredHoverHeight + Mathf.Sin(Time.time * 1.6f) * 1.6f;
            Vector3 moveDir = Vector3.zero;
            if (flatDist > attackRange)
            {
                moveDir = flatToPlayer.normalized;
            }
            else if (flatDist < attackRange * 0.6f)
            {
                moveDir = -flatToPlayer.normalized * 0.5f;
            }
            else
            {
                moveDir = Vector3.Cross(Vector3.up, flatToPlayer.normalized) * 0.55f;
            }

            float nextY = Mathf.Lerp(transform.position.y, hoverY, Time.deltaTime * 2.5f);
            MoveHorizontallyAvoidingBuildings(moveDir, moveSpeed, nextY);

            if (crystalSpinPivot != null)
            {
                if (spinAroundForwardAxis)
                {
                    float spinRate = _beamShowTimer > 0f ? 140f : 42f;
                    crystalSpinPivot.Rotate(0f, 0f, spinRate * Time.deltaTime, Space.Self);
                }
                else
                {
                    crystalSpinPivot.Rotate(0f, 32f * Time.deltaTime, 0f, Space.Self);
                }
            }

            _attackTimer -= Time.deltaTime;
            if (flatDist <= attackRange + 8f && _attackTimer <= 0f)
            {
                _attackTimer = attackCooldown;
                _beamShowTimer = 0.45f;
                MechSoundManager.Play3D(MechSfx.EnemyLaserBeam, transform.position, 0.85f, 28f, 240f, 0.08f);
                if (_playerHealth != null)
                {
                    _playerHealth.TakeDamage(attackDamage, transform.position, isLaser: true);
                }
            }

            if (beamVisual != null)
            {
                if (_beamShowTimer > 0f)
                {
                    _beamShowTimer -= Time.deltaTime;
                    beamVisual.gameObject.SetActive(true);
                    Vector3 aimTarget = _playerTarget.position + Vector3.up * 0.5f;
                    Vector3 beamDir = aimTarget - transform.position;
                    float len = beamDir.magnitude;
                    beamVisual.position = transform.position + beamDir * 0.5f;
                    beamVisual.rotation = Quaternion.LookRotation(beamDir.normalized);
                    beamVisual.localScale = new Vector3(0.45f, 0.45f, len);
                }
                else
                {
                    beamVisual.gameObject.SetActive(false);
                }
            }
        }

        private void UpdateLeapingStalker(Vector3 flatToPlayer, float flatDist)
        {
            _leapCooldownTimer -= Time.deltaTime;

            if (_stalkerState == StalkerState.TelegraphCrouch)
            {
                _stalkerStateTimer -= Time.deltaTime;

                if (bodyPivot != null)
                {
                    bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, _baseBodyLocalPos + new Vector3(0f, -1.15f, -0.35f), Time.deltaTime * 14f);
                    if (leftLegPivot == null)
                    {
                        bodyPivot.localRotation = Quaternion.Slerp(bodyPivot.localRotation, _baseBodyLocalRot * Quaternion.Euler(24f, 0f, 0f), Time.deltaTime * 14f);
                        bodyPivot.localScale = Vector3.Lerp(bodyPivot.localScale, Vector3.Scale(_baseBodyLocalScale, new Vector3(1.16f, 0.72f, 1.12f)), Time.deltaTime * 14f);
                    }
                }
                if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(35f, 0f, 28f);
                if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(35f, 0f, -28f);
                if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.Euler(-38f, 0f, 0f);
                if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.Euler(-38f, 0f, 0f);

                if (enemyAnimator != null)
                {
                    enemyAnimator.SetFloat("Speed", 0f, 0.08f, Time.deltaTime);
                    enemyAnimator.SetBool("IsLeaping", false);
                }

                if (_stalkerStateTimer <= 0f)
                {

                    _stalkerState = StalkerState.MidAirLeap;
                    _stalkerStateTimer = leapFlightSeconds;
                    if (enemyAnimator != null)
                    {
                        enemyAnimator.SetBool("IsLeaping", true);
                        enemyAnimator.SetTrigger("JumpAttack");
                    }
                    _leapStartPos = new Vector3(transform.position.x, groundY, transform.position.z);
                    Vector3 dir = flatToPlayer.sqrMagnitude > 0.01f ? flatToPlayer.normalized : transform.forward;
                    float jumpDist = Mathf.Clamp(flatDist - 6.8f, 4.5f, leapMaxRange);

                    if (IsBlockedByBuilding(_leapStartPos + Vector3.up * 4.5f, 2.0f, dir, jumpDist, out RaycastHit leapWall))
                    {
                        jumpDist = Mathf.Max(2.0f, leapWall.distance - 2.5f);
                    }
                    _leapEndPos = _leapStartPos + dir * jumpDist;
                    _leapEndPos.y = groundY;
                    MechSoundManager.Play3D(MechSfx.StalkerPounce, transform.position + Vector3.up * 3f, 0.88f, 22f, 180f, 0.10f);
                    FloatingDamageText.SpawnText(transform.position + Vector3.up * 5.2f, "ПРЫЖОК!", new Color(0.28f, 1.0f, 0.16f));
                }
                return;
            }

            if (_stalkerState == StalkerState.MidAirLeap)
            {
                _stalkerStateTimer -= Time.deltaTime;
                float u = 1f - Mathf.Clamp01(_stalkerStateTimer / Mathf.Max(0.1f, leapFlightSeconds));
                Vector3 pos = Vector3.Lerp(_leapStartPos, _leapEndPos, u);
                pos.y = groundY + Mathf.Sin(u * Mathf.PI) * leapArcHeight;
                transform.position = pos;

                if (bodyPivot != null)
                {
                    bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, _baseBodyLocalPos, Time.deltaTime * 10f);
                    if (leftLegPivot == null)
                    {
                        bodyPivot.localRotation = Quaternion.Slerp(bodyPivot.localRotation, _baseBodyLocalRot * Quaternion.Euler(34f, 0f, 0f), Time.deltaTime * 12f);
                        bodyPivot.localScale = Vector3.Lerp(bodyPivot.localScale, Vector3.Scale(_baseBodyLocalScale, new Vector3(0.90f, 1.16f, 0.94f)), Time.deltaTime * 12f);
                    }
                }

                if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(-78f, 0f, 18f);
                if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(-78f, 0f, -18f);
                if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.Euler(42f, 0f, 0f);
                if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.Euler(42f, 0f, 0f);

                if (_stalkerStateTimer <= 0f)
                {
                    _stalkerState = StalkerState.Hunting;
                    _leapCooldownTimer = leapCooldown;
                    if (enemyAnimator != null) enemyAnimator.SetBool("IsLeaping", false);
                    transform.position = new Vector3(transform.position.x, groundY, transform.position.z);

                    float postDist = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(_playerTarget.position.x, _playerTarget.position.z)
                    );
                    if (postDist <= attackRange + 4.5f && _playerHealth != null)
                    {
                        _attackSwingTimer = 0.45f;
                        MechSoundManager.Play3D(MechSfx.EnemyAttackSlash, transform.position + Vector3.up * 4f, 0.85f, 20f, 170f, 0.12f);
                        _playerHealth.TakeDamage(leapImpactDamage, transform.position, isLaser: false);
                    }
                }
                return;
            }

            if (bodyPivot != null)
                bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, _baseBodyLocalPos, Time.deltaTime * 8f);

            if (_leapCooldownTimer <= 0f && flatDist >= leapMinRange && flatDist <= leapMaxRange
                && !IsBlockedByBuilding(transform.position + Vector3.up * 4.5f, 2.0f, flatToPlayer.normalized, Mathf.Min(flatDist, 14f), out _))
            {
                _stalkerState = StalkerState.TelegraphCrouch;
                _stalkerStateTimer = leapTelegraphSeconds;
                return;
            }

            bool moving = flatDist > attackRange;
            if (moving)
            {
                Vector3 dir = flatToPlayer.normalized;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                float weave = Mathf.Sin(Time.time * 3.8f + _weaveSeed) * (flatDist > 14f ? 0.35f : 0.08f);
                Vector3 moveDir = (dir + side * weave).normalized;
                MoveHorizontallyAvoidingBuildings(moveDir, moveSpeed, groundY);
                _animPhase += Time.deltaTime * 11.5f;
            }
            else
            {
                _animPhase = Mathf.Lerp(_animPhase, 0f, Time.deltaTime * 6f);
            }

            float legSwing = moving ? Mathf.Sin(_animPhase) * 42f : 0f;
            if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);

            _attackTimer -= Time.deltaTime;
            if (flatDist <= attackRange + 2.5f && _attackTimer <= 0f)
            {
                _attackTimer = attackCooldown;
                _attackSwingTimer = 0.55f;
                if (enemyAnimator != null) enemyAnimator.SetTrigger("Attack");
                MechSoundManager.Play3D(MechSfx.EnemyAttackSlash, transform.position + Vector3.up * 4f, 0.85f, 20f, 170f, 0.15f);
                if (_playerHealth != null)
                {
                    _playerHealth.TakeDamage(attackDamage, transform.position, isLaser: false);
                }
            }

            if (enemyAnimator != null)
            {
                enemyAnimator.SetBool("IsLeaping", false);
                enemyAnimator.SetFloat("Speed", moving ? 1f : 0f, 0.10f, Time.deltaTime);
            }

            if (_attackSwingTimer > 0f)
            {
                _attackSwingTimer -= Time.deltaTime;
                float swingT = Mathf.Sin((_attackSwingTimer / 0.55f) * Mathf.PI);
                float swingAngle = swingT * -105f;
                if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(swingAngle, 0f, 20f);
                if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(swingAngle * 0.85f, 0f, -20f);

                if (enemyAnimator == null && leftArmPivot == null && bodyPivot != null)
                {
                    bodyPivot.localPosition = _baseBodyLocalPos + new Vector3(0f, swingT * 0.45f, swingT * 1.55f);
                    bodyPivot.localRotation = _baseBodyLocalRot * Quaternion.Euler(swingT * 30f, swingT * -28f, swingT * 12f);
                    bodyPivot.localScale = _baseBodyLocalScale;
                }
            }
            else
            {
                float armPump = moving ? -legSwing * 0.75f : Mathf.Sin(Time.time * 4.5f) * 8f;
                if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(armPump - 18f, 0f, 16f);
                if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(-armPump - 18f, 0f, -16f);

                if (enemyAnimator == null && leftLegPivot == null && bodyPivot != null)
                {
                    float hop = moving ? Mathf.Abs(Mathf.Sin(_animPhase)) * 0.65f : 0f;
                    float bank = moving ? Mathf.Sin(_animPhase * 0.5f) * 11f : Mathf.Sin(Time.time * 3.5f + _weaveSeed) * 3f;
                    float lean = moving ? 18f : 6f;
                    bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, _baseBodyLocalPos + new Vector3(0f, hop, 0f), Time.deltaTime * 14f);
                    bodyPivot.localRotation = Quaternion.Slerp(bodyPivot.localRotation, _baseBodyLocalRot * Quaternion.Euler(lean, 0f, bank), Time.deltaTime * 12f);
                    bodyPivot.localScale = Vector3.Lerp(bodyPivot.localScale, _baseBodyLocalScale, Time.deltaTime * 10f);
                }
            }
        }
    }
}

