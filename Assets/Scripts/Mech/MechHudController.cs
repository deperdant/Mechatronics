using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace MechVR
{

    public class MechHudController : MonoBehaviour
    {
        [Header("Gameplay Sources")]
        [SerializeField] private MechHealth playerHealth;
        [SerializeField] private EnemyDummy targetEnemy;
        [SerializeField] private MechLocomotion locomotion;
        [SerializeField] private MechArmController leftArm;
        [SerializeField] private MechArmController rightArm;
        [SerializeField] private Transform futuriftPlatform;
        [FormerlySerializedAs("entryPlug")]
        [SerializeField] private HoloCanopyController holoCanopy;

        [Header("Player HP UI")]
        [SerializeField] private Image playerHpFill;
        [SerializeField] private TextMeshProUGUI playerHpText;
        [SerializeField] private TextMeshProUGUI syncBatteryText;

        [Header("Enemy HP UI")]
        [SerializeField] private Image enemyHpFill;
        [SerializeField] private TextMeshProUGUI enemyHpText;
        [SerializeField] private TextMeshProUGUI enemyStatsText;

        [Header("Weapons & Telemetry UI")]
        [SerializeField] private TextMeshProUGUI weaponsText;
        [SerializeField] private TextMeshProUGUI telemetryText;

        [Header("Arm Integrity UI & Game Over")]
        [SerializeField] private Image leftArmHpFill;
        [SerializeField] private TextMeshProUGUI leftArmHpText;
        [SerializeField] private Image rightArmHpFill;
        [SerializeField] private TextMeshProUGUI rightArmHpText;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TextMeshProUGUI gameOverText;

        [Header("Proximity Loot Scanner UI (Bottom-Right)")]
        [SerializeField] private GameObject scannerPanel;
        [SerializeField] private Image scannerAccentBar;
        [SerializeField] private TextMeshProUGUI scannerTitleText;
        [SerializeField] private TextMeshProUGUI scannerDetailText;
        [SerializeField] private float scannerRange = 26f;

        [Header("Cyberpunk Colors & Settings")]
        [SerializeField] private Color healthyColor = new Color(0.08f, 0.94f, 1.0f);
        [SerializeField] private Color warnColor = new Color(1.0f, 0.22f, 0.68f);
        [SerializeField] private Color criticalColor = new Color(1.0f, 0.14f, 0.28f);
        [SerializeField] private float batterySeconds = 300f;

        private float _batteryRemaining;
        private GameObject _alertBannerObj;
        private Image _alertBannerBorder;
        private TextMeshProUGUI _alertBannerText;
        private float _alertTimer;
        private Color _alertAccentColor = new Color(1.0f, 0.14f, 0.36f);
        private MechReactorUltimate _reactorUltimate;
        private Image _ultFillImage;
        private TextMeshProUGUI _ultStatusText;

        private void Awake()
        {
            _batteryRemaining = batterySeconds;
            EnsureScannerPanelBound();
            EnsureUltimateBarCreated();
        }

        private void EnsureUltimateBarCreated()
        {
            _reactorUltimate = FindFirstObjectByType<MechReactorUltimate>();
            var existing = transform.Find("UltimateChargePanel");
            if (existing != null)
            {
                var fillTr = existing.Find("UltFill");
                if (fillTr != null) _ultFillImage = fillTr.GetComponent<Image>();
                var txtTr = existing.Find("UltText");
                if (txtTr != null) _ultStatusText = txtTr.GetComponent<TextMeshProUGUI>();
                return;
            }

            var panelGo = new GameObject("UltimateChargePanel", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(transform, false);
            var prt = panelGo.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0f);
            prt.anchorMax = new Vector2(0.5f, 0f);
            prt.pivot = new Vector2(0.5f, 0f);

            prt.anchoredPosition = new Vector2(0f, 40f);
            prt.sizeDelta = new Vector2(440f, 40f);
            panelGo.GetComponent<Image>().color = new Color(0.03f, 0.06f, 0.11f, 0.84f);

            var bgGo = new GameObject("UltBg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(panelGo.transform, false);
            var bgrt = bgGo.GetComponent<RectTransform>();
            bgrt.anchorMin = new Vector2(0f, 0f);
            bgrt.anchorMax = new Vector2(1f, 0f);
            bgrt.pivot = new Vector2(0.5f, 0f);
            bgrt.offsetMin = new Vector2(10f, 5f);
            bgrt.offsetMax = new Vector2(-10f, 13f);
            bgGo.GetComponent<Image>().color = new Color(0.10f, 0.14f, 0.22f, 0.92f);

            var fillGo = new GameObject("UltFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bgGo.transform, false);
            var frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            _ultFillImage = fillGo.GetComponent<Image>();
            _ultFillImage.type = Image.Type.Filled;
            _ultFillImage.fillMethod = Image.FillMethod.Horizontal;
            _ultFillImage.fillAmount = 0f;
            _ultFillImage.color = healthyColor;

            var txtGo = new GameObject("UltText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(panelGo.transform, false);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0.38f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = new Vector2(10f, 1f);
            trt.offsetMax = new Vector2(-10f, -2f);
            _ultStatusText = txtGo.GetComponent<TextMeshProUGUI>();
            if (playerHpText != null && playerHpText.font != null) _ultStatusText.font = playerHpText.font;
            _ultStatusText.fontSize = 13f;
            _ultStatusText.enableAutoSizing = true;
            _ultStatusText.fontSizeMin = 9f;
            _ultStatusText.fontSizeMax = 13.5f;
            _ultStatusText.textWrappingMode = TextWrappingModes.NoWrap;
            _ultStatusText.overflowMode = TextOverflowModes.Ellipsis;
            _ultStatusText.fontStyle = FontStyles.Bold;
            _ultStatusText.alignment = TextAlignmentOptions.Center;
            _ultStatusText.color = Color.white;
            _ultStatusText.text = "ЭНЕРГОЛУЧ: 0%";
        }

        private void EnsureScannerPanelBound()
        {
            if (scannerPanel != null) return;
            var existing = transform.Find("ProximityScannerPanel");
            if (existing != null)
            {
                scannerPanel = existing.gameObject;
                var acc = existing.Find("TopAccent");
                if (acc != null) scannerAccentBar = acc.GetComponent<Image>();
                var t1 = existing.Find("ScannerTitleText");
                if (t1 != null) scannerTitleText = t1.GetComponent<TextMeshProUGUI>();
                var t2 = existing.Find("ScannerDetailText");
                if (t2 != null) scannerDetailText = t2.GetComponent<TextMeshProUGUI>();
                return;
            }

            var panelGo = new GameObject("ProximityScannerPanel");
            panelGo.transform.SetParent(transform, false);
            var prt = panelGo.AddComponent<RectTransform>();
            prt.anchorMin = new Vector2(1f, 0f);
            prt.anchorMax = new Vector2(1f, 0f);
            prt.pivot = new Vector2(1f, 0f);
            prt.anchoredPosition = new Vector2(-18f, 16f);
            prt.sizeDelta = new Vector2(340f, 68f);
            var pImg = panelGo.AddComponent<Image>();
            pImg.color = new Color(0.03f, 0.05f, 0.09f, 0.72f);

            var accGo = new GameObject("TopAccent");
            accGo.transform.SetParent(panelGo.transform, false);
            var art = accGo.AddComponent<RectTransform>();
            art.anchorMin = new Vector2(0f, 1f);
            art.anchorMax = new Vector2(1f, 1f);
            art.pivot = new Vector2(0.5f, 1f);
            art.anchoredPosition = Vector2.zero;
            art.sizeDelta = new Vector2(0f, 3f);
            scannerAccentBar = accGo.AddComponent<Image>();
            scannerAccentBar.color = healthyColor;

            var titleGo = new GameObject("ScannerTitleText");
            titleGo.transform.SetParent(panelGo.transform, false);
            var trt = titleGo.AddComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.5f);
            trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0f, 14f);
            trt.sizeDelta = new Vector2(316f, 24f);
            scannerTitleText = titleGo.AddComponent<TextMeshProUGUI>();
            scannerTitleText.fontSize = 14f;
            scannerTitleText.enableAutoSizing = true;
            scannerTitleText.fontSizeMin = 10f;
            scannerTitleText.fontSizeMax = 14.5f;
            scannerTitleText.fontStyle = FontStyles.Bold;
            scannerTitleText.alignment = TextAlignmentOptions.Left;
            scannerTitleText.color = Color.white;
            scannerTitleText.textWrappingMode = TextWrappingModes.NoWrap;

            var detGo = new GameObject("ScannerDetailText");
            detGo.transform.SetParent(panelGo.transform, false);
            var drt = detGo.AddComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.5f, 0.5f);
            drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.anchoredPosition = new Vector2(0f, -14f);
            drt.sizeDelta = new Vector2(316f, 22f);
            scannerDetailText = detGo.AddComponent<TextMeshProUGUI>();
            scannerDetailText.fontSize = 11.5f;
            scannerDetailText.enableAutoSizing = true;
            scannerDetailText.fontSizeMin = 9f;
            scannerDetailText.fontSizeMax = 12f;
            scannerDetailText.alignment = TextAlignmentOptions.Left;
            scannerDetailText.color = new Color(0.76f, 0.88f, 0.96f);
            scannerDetailText.textWrappingMode = TextWrappingModes.NoWrap;

            scannerPanel = panelGo;
            scannerPanel.SetActive(false);
        }

        public void ShowAlertBanner(string title, string subtitle, float durationSeconds, Color accentColor)
        {
            EnsureAlertBannerCreated();
            if (_alertBannerObj == null) return;

            _alertAccentColor = accentColor;
            _alertTimer = Mathf.Max(0.2f, durationSeconds);
            _alertBannerObj.SetActive(true);
            if (_alertBannerText != null)
            {
                _alertBannerText.text = $"{title}\n<size=68%>{subtitle}</size>";
            }
        }

        private void EnsureAlertBannerCreated()
        {
            if (_alertBannerObj != null) return;

            var borderGo = new GameObject("InvasionAlertBanner");
            borderGo.transform.SetParent(transform, false);
            var brt = borderGo.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0.5f);
            brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(0f, 215f);
            brt.sizeDelta = new Vector2(620f, 76f);
            _alertBannerBorder = borderGo.AddComponent<Image>();
            _alertBannerBorder.color = new Color(1.0f, 0.14f, 0.36f, 0.92f);

            var bgGo = new GameObject("AlertBg");
            bgGo.transform.SetParent(borderGo.transform, false);
            var bgrt = bgGo.AddComponent<RectTransform>();
            bgrt.sizeDelta = new Vector2(610f, 66f);
            bgrt.anchoredPosition = Vector2.zero;
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.05f, 0.02f, 0.04f, 0.88f);

            var txtGo = new GameObject("AlertText");
            txtGo.transform.SetParent(bgGo.transform, false);
            var trt = txtGo.AddComponent<RectTransform>();
            trt.sizeDelta = new Vector2(590f, 60f);
            trt.anchoredPosition = Vector2.zero;
            _alertBannerText = txtGo.AddComponent<TextMeshProUGUI>();
            _alertBannerText.alignment = TextAlignmentOptions.Center;
            _alertBannerText.fontSize = 20f;
            _alertBannerText.enableAutoSizing = true;
            _alertBannerText.fontSizeMin = 13f;
            _alertBannerText.fontSizeMax = 21f;
            _alertBannerText.fontStyle = FontStyles.Bold;
            _alertBannerText.color = Color.white;
            _alertBannerText.textWrappingMode = TextWrappingModes.Normal;

            _alertBannerObj = borderGo;
            _alertBannerObj.SetActive(false);
        }

        private void Update()
        {
            UpdatePlayerPanel();
            UpdateEnemyPanel();
            UpdateWeaponsAndTelemetry();
            UpdateArmIntegrityAndGameOver();
            UpdateProximityScanner();
            UpdateAlertBanner();
            UpdateUltimateBar();
        }

        private void UpdateUltimateBar()
        {
            if (_reactorUltimate == null) _reactorUltimate = FindFirstObjectByType<MechReactorUltimate>();
            if (_reactorUltimate == null || _ultFillImage == null || _ultStatusText == null) return;

            float norm = _reactorUltimate.NormalizedCharge;
            _ultFillImage.fillAmount = _reactorUltimate.IsFiring ? 1f : norm;

            if (_reactorUltimate.IsFiring)
            {
                _ultFillImage.color = Color.white;
                _ultStatusText.text = "АВАНГАРД-ЛУЧ АКТИВЕН!";
                _ultStatusText.color = Color.white;
            }
            else if (_reactorUltimate.IsReady)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 10f);
                _ultFillImage.color = Color.Lerp(healthyColor, Color.white, pulse);
                _ultStatusText.text = "УЛЬТА 100% — ЗАЖМИТЕ ОБА КУРКА!";
                _ultStatusText.color = Color.Lerp(new Color(1f, 0.88f, 0.25f), Color.white, pulse);
            }
            else
            {
                _ultFillImage.color = healthyColor;
                _ultStatusText.text = $"ЭНЕРГОЛУЧ: {Mathf.FloorToInt(_reactorUltimate.Charge)}%";
                _ultStatusText.color = new Color(0.80f, 0.94f, 1.0f);
            }
        }

        private void UpdateAlertBanner()
        {
            if (_alertBannerObj == null || !_alertBannerObj.activeSelf) return;

            _alertTimer -= Time.deltaTime;
            if (_alertTimer <= 0f)
            {
                _alertBannerObj.SetActive(false);
                return;
            }

            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 9f));
            if (_alertBannerBorder != null)
            {
                _alertBannerBorder.color = new Color(_alertAccentColor.r, _alertAccentColor.g, _alertAccentColor.b, pulse);
            }
            if (_alertBannerText != null)
            {
                _alertBannerText.color = Color.Lerp(Color.white, _alertAccentColor, 0.25f * pulse);
            }
        }

        private void UpdateArmIntegrityAndGameOver()
        {
            if (playerHealth != null)
            {
                UpdateSingleArmBar(playerHealth.LeftArmHealth, leftArmHpFill, leftArmHpText, "Л");
                UpdateSingleArmBar(playerHealth.RightArmHealth, rightArmHpFill, rightArmHpText, "П");

                if (gameOverPanel != null)
                {
                    bool show = playerHealth.IsGameOver;
                    if (gameOverPanel.activeSelf != show) gameOverPanel.SetActive(show);
                    if (show && gameOverText != null)
                    {
                        gameOverText.text = $"{playerHealth.GameOverReason}\n<size=65%>ОТКЛЮЧЕНИЕ НЕЙРОСВЯЗИ...</size>";
                    }
                }
            }
        }

        private void UpdateSingleArmBar(MechArmHealth arm, Image fill, TextMeshProUGUI label, string prefix)
        {
            if (arm == null) return;
            float ratio = arm.NormalizedHp;
            if (fill != null)
            {
                fill.fillAmount = arm.IsSevered ? 0f : ratio;
                fill.color = ratio > 0.5f ? healthyColor : (ratio > 0.25f ? warnColor : criticalColor);
            }
            if (label != null)
            {
                if (arm.IsSevered)
                {
                    label.text = $"{prefix}-РУКА: ОТОРВАНА!";
                    label.color = criticalColor;
                }
                else
                {
                    string modTag = arm.CurrentModule == ArmModuleType.HeavyTitan ? "ТИТАН" : (arm.CurrentModule == ArmModuleType.OverclockedPlasma ? "ПЛАЗМА" : "КИБЕР");
                    label.text = $"{prefix} [{modTag}] {Mathf.CeilToInt(arm.CurrentHp)}/{Mathf.CeilToInt(arm.MaxHp)}";
                    label.color = ratio > 0.45f ? Color.white : warnColor;
                }
            }
        }

        private void UpdatePlayerPanel()
        {
            if (playerHealth != null)
            {
                float ratio = playerHealth.NormalizedHp;
                if (playerHpFill != null)
                {
                    playerHpFill.fillAmount = ratio;
                    playerHpFill.color = ratio > 0.5f ? healthyColor : (ratio > 0.25f ? warnColor : criticalColor);
                }
                if (playerHpText != null)
                {
                    playerHpText.text = $"АВАНГАРД-01  {Mathf.CeilToInt(playerHealth.CurrentHp)} / {Mathf.CeilToInt(playerHealth.MaxHp)}";
                }
            }

            if (syncBatteryText != null)
            {
                bool linked = holoCanopy == null || holoCanopy.IsActivated;
                if (linked && _batteryRemaining > 0f)
                {
                    _batteryRemaining = Mathf.Max(0f, _batteryRemaining - Time.deltaTime);
                }

                int mins = Mathf.FloorToInt(_batteryRemaining / 60f);
                int secs = Mathf.FloorToInt(_batteryRemaining % 60f);
                float spd = locomotion != null ? locomotion.WorldVelocity.magnitude : 0f;
                string mode = "СТОП";
                if (locomotion != null)
                {
                    if (!locomotion.IsGrounded) mode = "ПОЛЁТ";
                    else if (locomotion.IsSprinting) mode = "БЕГ";
                    else if (spd > 0.25f) mode = "ШАГ";
                }
                string linkStr = linked ? "В СЕТИ" : "ОЖИД.";
                syncBatteryText.text = $"{linkStr} | {mins:00}:{secs:00} | {spd:F1} м/с [{mode}]";
            }
        }

        private EnemyDummy FindBestTargetEnemy(Vector3 refPos)
        {
            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : refPos;
            Vector3 camFwd = cam != null ? cam.transform.forward : (locomotion != null ? locomotion.transform.forward : transform.forward);

            EnemyDummy best = null;
            float bestScore = float.MaxValue;
            for (int i = EnemyDummy.ActiveEnemies.Count - 1; i >= 0; i--)
            {
                var e = EnemyDummy.ActiveEnemies[i];
                if (e == null) { EnemyDummy.ActiveEnemies.RemoveAt(i); continue; }
                if (e.IsDefeated) continue;

                Vector3 toE = (e.transform.position + Vector3.up * 4f) - camPos;
                float dist = toE.magnitude;
                float dot = dist > 0.01f ? Vector3.Dot(camFwd, toE / dist) : 1f;

                float gazeFactor = dot > 0.45f ? Mathf.Lerp(0.35f, 1.0f, (1f - dot) / 0.55f) : 1.45f;
                float score = dist * gazeFactor;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        private void UpdateEnemyPanel()
        {
            Vector3 refPos = locomotion != null ? locomotion.transform.position : transform.position;
            var locked = FindBestTargetEnemy(refPos);
            if (locked != null) targetEnemy = locked;
            else if (targetEnemy != null && targetEnemy.IsDefeated) targetEnemy = null;

            if (targetEnemy == null)
            {
                if (enemyHpFill != null) enemyHpFill.fillAmount = 0f;
                bool standby = holoCanopy != null && !holoCanopy.IsActivated;
                if (standby)
                {
                    if (enemyHpText != null) enemyHpText.text = "РАДАР В ОЖИДАНИИ";
                    if (enemyStatsText != null) enemyStatsText.text = "АКТИВИРУЙТЕ КАБИНУ ДЛЯ СКАНА";
                }
                else if (KaijuMeteorDrop.ActiveDropsCount > 0)
                {
                    if (enemyHpText != null) enemyHpText.text = $"ОРБИТАЛЬНЫЙ СБРОС ({KaijuMeteorDrop.ActiveDropsCount})";
                    if (enemyStatsText != null) enemyStatsText.text = $"СМОТРИТЕ В НЕБО  |  УБИТО: {EnemyDummy.TotalKills}";
                }
                else
                {
                    if (enemyHpText != null) enemyHpText.text = $"СКАН СЕКТОРА   (УБИТО: {EnemyDummy.TotalKills})";
                    if (enemyStatsText != null) enemyStatsText.text = "АКТИВНЫХ КАЙДЗЮ НЕ ОБНАРУЖЕНО";
                }
                return;
            }

            float ratio = targetEnemy.NormalizedHp;
            if (enemyHpFill != null)
            {
                enemyHpFill.fillAmount = ratio;
                enemyHpFill.color = targetEnemy.IsDefeated ? warnColor : criticalColor;
            }

            if (enemyHpText != null)
            {
                string stateTag = targetEnemy.IsGrabbed ? " [ЗАХВАТ]" : (targetEnemy.IsBeingThrown ? " [БРОСОК]" : "");
                enemyHpText.text = targetEnemy.IsDefeated
                    ? $"{targetEnemy.DisplayName} — УНИЧТОЖЕН"
                    : $"{targetEnemy.DisplayName}{stateTag}   {Mathf.CeilToInt(targetEnemy.CurrentHp)}/{Mathf.CeilToInt(targetEnemy.MaxHp)}";
            }

            if (enemyStatsText != null)
            {
                float dist = Vector3.Distance(refPos, targetEnemy.transform.position);
                enemyStatsText.text = $"ДИСТ {dist:F0}м  |  УРОН -{targetEnemy.LastDamage}  |  УБИТО {EnemyDummy.TotalKills}";
            }
        }

        private void UpdateWeaponsAndTelemetry()
        {
            if (weaponsText != null)
            {
                string leftW = leftArm != null ? leftArm.HeldWeaponName.ToUpperInvariant() : "НЕТ";
                string rightW = rightArm != null ? rightArm.HeldWeaponName.ToUpperInvariant() : "НЕТ";
                weaponsText.text = $"Л: {leftW}\nП: {rightW}";
            }

            if (telemetryText != null)
            {
                float pitch = 0f, roll = 0f;
                if (futuriftPlatform != null)
                {
                    var e = futuriftPlatform.localEulerAngles;
                    pitch = e.x > 180f ? e.x - 360f : e.x;
                    roll = e.z > 180f ? e.z - 360f : e.z;
                }
                telemetryText.text = $"НАКЛОН   Т: {pitch:+0.0;-0.0;0.0}°   К: {roll:+0.0;-0.0;0.0}°";
            }
        }

        private void UpdateProximityScanner()
        {
            if (scannerPanel == null) return;

            Vector3 refPos = locomotion != null ? locomotion.transform.position : transform.position;
            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : refPos;
            Vector3 camFwd = cam != null ? cam.transform.forward : (locomotion != null ? locomotion.transform.forward : transform.forward);

            float bestScore = float.MaxValue;
            string bestTitle = null;
            string bestDetail = null;
            Color bestColor = healthyColor;

            void EvaluateCandidate(Vector3 itemPos, string title, string detail, Color col)
            {
                float dist = Vector2.Distance(new Vector2(refPos.x, refPos.z), new Vector2(itemPos.x, itemPos.z));
                if (dist > scannerRange) return;
                Vector3 toItem = (itemPos + Vector3.up * 2.5f) - camPos;
                float dot = toItem.sqrMagnitude > 0.01f ? Vector3.Dot(camFwd, toItem.normalized) : 1f;
                float gazeWeight = dot > 0.4f ? Mathf.Lerp(0.45f, 1.0f, (1f - dot) / 0.6f) : 1.5f;
                float score = dist * gazeWeight;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestTitle = $"{title}  ({dist:F0}м)";
                    bestDetail = detail;
                    bestColor = col;
                }
            }

            for (int i = MechWeapon.AllWeapons.Count - 1; i >= 0; i--)
            {
                var w = MechWeapon.AllWeapons[i];
                if (w == null) { MechWeapon.AllWeapons.RemoveAt(i); continue; }
                if (w.IsHeld || !w.gameObject.activeInHierarchy) continue;
                EvaluateCandidate(w.transform.position, $"ОРУЖИЕ: {w.WeaponName.ToUpperInvariant()}", w.GetScannerSummary(), healthyColor);
            }

            for (int i = MechArmPickup.ActivePickups.Count - 1; i >= 0; i--)
            {
                var a = MechArmPickup.ActivePickups[i];
                if (a == null) { MechArmPickup.ActivePickups.RemoveAt(i); continue; }
                a.GetScannerInfo(out string aTitle, out string aDetail, out Color aCol);
                EvaluateCandidate(a.transform.position, aTitle, aDetail, aCol);
            }

            for (int i = MechRepairPickup.ActivePickups.Count - 1; i >= 0; i--)
            {
                var k = MechRepairPickup.ActivePickups[i];
                if (k == null) { MechRepairPickup.ActivePickups.RemoveAt(i); continue; }
                EvaluateCandidate(
                    k.transform.position,
                    "РЕМНАБОР",
                    $"+{Mathf.RoundToInt(k.CoreHealAmount)} ОЗ | +{Mathf.RoundToInt(k.ArmHealAmount)} РУКИ | ПОДОЙТИ",
                    new Color(0.10f, 0.96f, 0.58f)
                );
            }

            if (bestTitle != null)
            {
                if (!scannerPanel.activeSelf) scannerPanel.SetActive(true);
                if (scannerTitleText != null)
                {
                    scannerTitleText.text = bestTitle;
                    scannerTitleText.color = bestColor;
                }
                if (scannerDetailText != null) scannerDetailText.text = bestDetail;
                if (scannerAccentBar != null) scannerAccentBar.color = bestColor;
            }
            else
            {
                if (scannerPanel.activeSelf) scannerPanel.SetActive(false);
            }
        }
    }
}

