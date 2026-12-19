using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MechVR
{

    public class MechHealth : MonoBehaviour
    {
        [Header("Player Mech Stats")]
        [SerializeField] private float maxHp = 1000f;
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private MechBhapticsFeedback bhapticsFeedback;
        [SerializeField] private MechDeathSequence deathSequence;

        [Header("Limb Damage & Game Over")]
        [SerializeField] private MechArmHealth leftArmHealth;
        [SerializeField] private MechArmHealth rightArmHealth;
        [SerializeField] private float armDamageShare = 0.85f;
        [SerializeField] private bool gameOverWhenBothArmsSevered = false;
        [SerializeField] private float fallbackRebootDelaySeconds = 4.0f;

        private float _currentHp;
        private bool _isGameOver;
        private float _rebootTimer;
        private string _gameOverReason = "";
        private MechArmController[] _armControllers;

        public float CurrentHp => _currentHp;
        public float MaxHp => maxHp;
        public float NormalizedHp => maxHp > 0.01f ? Mathf.Clamp01(_currentHp / maxHp) : 0f;
        public MechArmHealth LeftArmHealth => leftArmHealth;
        public MechArmHealth RightArmHealth => rightArmHealth;
        public bool IsGameOver => _isGameOver;
        public float RebootRemaining => _rebootTimer;
        public string GameOverReason => _gameOverReason;

        public event System.Action<string> OnPlayerDied;

        private void Awake()
        {
            _currentHp = maxHp;
            _armControllers = GetComponentsInChildren<MechArmController>(true);
            if (deathSequence == null)
                deathSequence = GetComponent<MechDeathSequence>();
        }

        private void OnEnable()
        {
            if (leftArmHealth != null) leftArmHealth.OnArmSevered += HandleArmSevered;
            if (rightArmHealth != null) rightArmHealth.OnArmSevered += HandleArmSevered;
        }

        private void OnDisable()
        {
            if (leftArmHealth != null) leftArmHealth.OnArmSevered -= HandleArmSevered;
            if (rightArmHealth != null) rightArmHealth.OnArmSevered -= HandleArmSevered;
        }

        private void HandleArmSevered(MechArmHealth severedArm)
        {
            if (_isGameOver) return;

            bool leftGone = leftArmHealth != null && leftArmHealth.IsSevered;
            bool rightGone = rightArmHealth != null && rightArmHealth.IsSevered;
            if (leftGone && rightGone)
            {
                if (gameOverWhenBothArmsSevered)
                {
                    TriggerGameOver("ОБЕ РУКИ ОТОРВАНЫ — НЕЙРОСВЯЗЬ ПОТЕРЯНА");
                }
                else
                {

                    FloatingDamageText.SpawnText(
                        transform.position + transform.forward * 5f + Vector3.up * 3.5f,
                        "ОБЕ РУКИ ПОТЕРЯНЫ! НАЙДИТЕ МОДУЛЬ РУКИ!",
                        new Color(1.0f, 0.22f, 0.55f)
                    );
                }
            }
        }

        public void TakeDamage(float amount, Vector3? attackerWorldPos = null, bool isLaser = false)
        {
            if (_isGameOver || amount <= 0f) return;
            amount *= MechGameSettings.EnemyDamageMultiplier;

            bool blockedByShield = false;
            if (_armControllers == null || _armControllers.Length == 0)
                _armControllers = GetComponentsInChildren<MechArmController>(true);

            bool frontArc = true;
            if (attackerWorldPos.HasValue)
            {
                Vector3 toAttacker = attackerWorldPos.Value - transform.position;
                toAttacker.y = 0f;
                if (toAttacker.sqrMagnitude > 0.1f)
                    frontArc = Vector3.Dot(transform.forward, toAttacker.normalized) > -0.25f;
            }

            if (frontArc && _armControllers != null)
            {
                foreach (var arm in _armControllers)
                {
                    if (arm == null || arm.HeldWeapon == null || !arm.HeldWeapon.IsShieldActive) continue;

                    amount = arm.HeldWeapon.AbsorbIncomingDamage(amount, out bool didBlock, out bool shieldBroke);
                    if (didBlock)
                    {
                        blockedByShield = true;
                        if (bhapticsFeedback != null)
                            bhapticsFeedback.PlayShieldBlock(arm.IsLeftArm);

                        Vector3 popupPos = arm.HeldWeapon != null ? arm.HeldWeapon.transform.position : (transform.position + transform.forward * 4f);
                        FloatingDamageText.SpawnText(
                            popupPos,
                            shieldBroke ? "ЩИТ ПРОБИТ!" : "БЛОК!",
                            shieldBroke ? new Color(1f, 0.22f, 0.58f) : new Color(0.08f, 0.94f, 1.0f)
                        );
                        break;
                    }
                }
            }

            _currentHp = Mathf.Max(0f, _currentHp - amount);
            if (!blockedByShield)
            {
                MechSoundManager.Play2D(MechSfx.PlayerHullHit, 0.85f, 0.08f);

                if (platformFeedback != null)
                {
                    float pitchKick = -9.5f;
                    float rollKick = Random.value < 0.5f ? -5.5f : 5.5f;
                    if (attackerWorldPos.HasValue)
                    {
                        Vector3 toAttacker = attackerWorldPos.Value - transform.position;
                        toAttacker.y = 0f;
                        if (toAttacker.sqrMagnitude > 0.05f)
                        {
                            Vector3 localDir = transform.InverseTransformDirection(toAttacker.normalized);

                            float hitScale = Mathf.Clamp(amount / 42f, 0.75f, 1.45f) * (isLaser ? 0.90f : 1.15f);
                            pitchKick = -localDir.z * 10.5f * hitScale;
                            if (Mathf.Abs(pitchKick) < 4.5f)
                                pitchKick = (localDir.z >= 0f ? -1f : 1f) * 6.5f * hitScale;

                            rollKick = localDir.x * 8.5f * hitScale;
                        }
                    }
                    platformFeedback.AddImpulse(pitchKick, rollKick, 1.2f);
                }

                MechControllerHaptics.PulseBothHands(Mathf.Clamp(0.65f + amount / 120f, 0.72f, 1.0f), isLaser ? 0.22f : 0.28f);

                if (bhapticsFeedback != null)
                {
                    bhapticsFeedback.PlayDirectionalHit(attackerWorldPos, amount, isLaser);
                }

                ApplyDamageToRandomIntactArm(amount * armDamageShare);
            }

            if (_currentHp <= 0f)
            {
                TriggerGameOver("ЯДРО АВАНГАРД-01 ПОВРЕЖДЕНО — СВЯЗЬ ПОТЕРЯНА");
            }
        }

        private void ApplyDamageToRandomIntactArm(float armDamage)
        {
            bool leftAlive = leftArmHealth != null && !leftArmHealth.IsSevered;
            bool rightAlive = rightArmHealth != null && !rightArmHealth.IsSevered;

            if (leftAlive && rightAlive)
            {
                var target = Random.value < 0.5f ? leftArmHealth : rightArmHealth;
                target.TakeDamage(armDamage);
            }
            else if (leftAlive)
            {
                leftArmHealth.TakeDamage(armDamage);
            }
            else if (rightAlive)
            {
                rightArmHealth.TakeDamage(armDamage);
            }
        }

        public void TriggerGameOver(string reason)
        {
            if (_isGameOver) return;
            _isGameOver = true;
            _gameOverReason = reason;
            _rebootTimer = fallbackRebootDelaySeconds;

            OnPlayerDied?.Invoke(reason);

            if (deathSequence == null)
                deathSequence = GetComponent<MechDeathSequence>();

            if (deathSequence != null)
            {
                deathSequence.BeginDeathSequence(reason);
            }
            else
            {

                if (platformFeedback != null) platformFeedback.AddImpulse(16f, Random.Range(-12f, 12f), 2.2f);
                if (bhapticsFeedback != null) bhapticsFeedback.PlayDeathSequence();
            }
        }

        private void Update()
        {

            if (!_isGameOver && Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame)
            {
                _currentHp = 0f;
                TriggerGameOver("ЯДРО СТРАЙКЕР-09 ПОВРЕЖДЕНО — СВЯЗЬ ПОТЕРЯНА");
                return;
            }

            if (!_isGameOver) return;

            if (deathSequence != null) return;

            _rebootTimer -= Time.deltaTime;
            if (_rebootTimer <= 0f)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        public void Heal(float amount)
        {
            if (amount <= 0f || _isGameOver) return;
            _currentHp = Mathf.Min(maxHp, _currentHp + amount);
        }

        public bool ApplyRepairKit(float coreHealAmount, float armHealAmount)
        {
            if (_isGameOver) return false;

            bool healedCore = _currentHp < maxHp - 0.5f;
            if (healedCore)
            {
                _currentHp = Mathf.Min(maxHp, _currentHp + coreHealAmount);
            }

            bool healedLeft = leftArmHealth != null && leftArmHealth.HealArm(armHealAmount);
            bool healedRight = rightArmHealth != null && rightArmHealth.HealArm(armHealAmount);

            if (!healedCore && !healedLeft && !healedRight)
                return false;

            MechSoundManager.Play2D(MechSfx.RepairKit, 0.85f, 0.05f);
            if (platformFeedback != null)
            {
                platformFeedback.AddImpulse(-2.2f, 0f, -0.35f);
            }
            if (bhapticsFeedback != null)
            {
                bhapticsFeedback.PlayRepairPulse();
            }

            string msg = healedCore
                ? $"+{Mathf.RoundToInt(coreHealAmount)} ОЗ ЯДРА ВОССТАНОВЛЕНО"
                : $"+{Mathf.RoundToInt(armHealAmount)} БРОНИ РУК ВОССТАНОВЛЕНО";

            FloatingDamageText.SpawnText(
                transform.position + transform.forward * 4.5f + Vector3.up * 3.0f,
                msg,
                new Color(0.10f, 0.96f, 0.65f)
            );
            return true;
        }

        public bool HasSeveredArm =>
            (leftArmHealth != null && leftArmHealth.IsSevered) ||
            (rightArmHealth != null && rightArmHealth.IsSevered);

        public void ResetFullHp()
        {
            _currentHp = maxHp;
        }
    }
}

