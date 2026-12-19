using System.Collections;
using Bhaptics.SDK2;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace MechVR
{

    public class MechBhapticsFeedback : MonoBehaviour
    {
        [Header("bHaptics Connection")]
        [SerializeField] private bool autoRunBhapticsPlayer = true;
        [SerializeField] private string fallbackAppId = "p4fZNOU6ShHYBxos8Zmr";
        [SerializeField] private string fallbackApiKey = "BJ4Sacbew0qVfqONoMSM";

        [Header("Intensity & Feature Toggles")]
        [Range(0.1f, 1.5f)]
        [SerializeField] private float globalIntensity = 1.0f;
        [SerializeField] private bool vestOnEnemyHit = true;
        [SerializeField] private bool vestOnArmSever = true;
        [SerializeField] private bool vestOnLanding = true;
        [FormerlySerializedAs("vestOnEntryPlugSync")]
        [SerializeField] private bool vestOnNeuralLinkSync = true;
        [SerializeField] private bool vestOnDeath = true;

        [Header("Optional bHaptics Portal Event IDs (leave empty to use built-in motor patterns)")]
        [SerializeField] private string meleeHitEventId = "";
        [SerializeField] private string laserHitEventId = "";
        [SerializeField] private string armSeverEventId = "";
        [SerializeField] private string deathEventId = "";

        private readonly int[] _motors = new int[32];
        private readonly int[] _motors40 = new int[40];
        private readonly float[] _pathX = new float[16];
        private readonly float[] _pathY = new float[16];
        private readonly int[] _pathI = new int[16];
        private BhapticsLegacyWsBridge _legacyWs;
        private int _detectedVestMotorCount = 32;
        private string _detectedVestName = "Unknown";
        private bool _hasConnectedPhysicalVest;
        private bool _ready;
        private float _reconnectTimer;
        private float _lastInitCallTime = -10f;
        private float _devicePollTimer;
        private bool _loggedStatus;
        private bool _loggedConnectedOnce;

        public bool IsVestReady => _ready || (_legacyWs != null && _legacyWs.IsConnected);
        public bool HasConnectedPhysicalVest => _hasConnectedPhysicalVest;

        private void Start()
        {
            _legacyWs = new BhapticsLegacyWsBridge("CyberMechVR", "CyberMechVR");
            EnsureInitialized(forceRefresh: true);
            _legacyWs.TryConnectIfNeeded(forceNow: true);
        }

        private void OnDestroy()
        {
            _legacyWs?.DisposeSocket();
            _legacyWs = null;
        }

        private void EnsureInitialized(bool forceRefresh = false)
        {
            var settings = BhapticsSettings.Instance;
            string appId = (settings != null && !string.IsNullOrEmpty(settings.AppId)) ? settings.AppId : fallbackAppId;
            string apiKey = (settings != null && !string.IsNullOrEmpty(settings.ApiKey)) ? settings.ApiKey : fallbackApiKey;
            string deploy = (settings != null && !string.IsNullOrEmpty(settings.DefaultDeploy)) ? settings.DefaultDeploy : "{}";

            bool wsConnected = IsSdk2WsConnected();
            bool needInit = !BhapticsSDK2.IsInitialized && !wsConnected;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN || UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            if (!wsConnected && (forceRefresh || Time.realtimeSinceStartup - _lastInitCallTime >= 4.0f))
            {
                needInit = true;
            }
#endif
            if (needInit && (Time.realtimeSinceStartup - _lastInitCallTime >= 2.5f))
            {
                _lastInitCallTime = Time.realtimeSinceStartup;
                BhapticsLibrary.Initialize(appId, apiKey, deploy, autoRequestBluetoothPermission: true);
            }

            _ready = forceRefresh
                ? BhapticsLibrary.IsBhapticsAvailableForce(autoRunBhapticsPlayer)
                : BhapticsLibrary.IsBhapticsAvailable(autoRunBhapticsPlayer);

            DetectConnectedVestHardware();

            bool ws15882 = IsSdk2WsConnected();
            bool ws15881 = _legacyWs != null && _legacyWs.IsConnected;
            if (!_loggedStatus || (!_loggedConnectedOnce && (ws15882 || ws15881)))
            {
                _loggedStatus = true;
                if (ws15882 || ws15881) _loggedConnectedOnce = true;

                if (!_ready && !ws15881)
                {
                    Debug.Log($"[MechBhaptics] Waiting for bHaptics Player (SDK2 ws15882={ws15882}, Legacy ws15881={ws15881}). Auto-reconnect active.");
                }
                else
                {
                    string physNote = _hasConnectedPhysicalVest
                        ? $"Vest={_detectedVestName} (payload={_detectedVestMotorCount}m)"
                        : "NO PHYSICAL VEST PAIRED in bHaptics Player (Visualizer active; pair vest via '+' in bHaptics Player)";
                    Debug.Log($"[MechBhaptics] Ready! SDK2={_ready} (ws15882={ws15882}), Legacy15881={ws15881}, {physNote}");
                }
            }
        }

        private static bool IsSdk2WsConnected()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN || UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            try { return bhaptics_library.wsIsConnected(); } catch { return false; }
#else
            return BhapticsSDK2.IsInitialized;
#endif
        }

        private void DetectConnectedVestHardware()
        {
            _hasConnectedPhysicalVest = false;
            var devs = BhapticsLibrary.GetDevices();
            if (devs == null) return;
            for (int i = 0; i < devs.Count; i++)
            {
                var d = devs[i];
                if (d == null || d.Position != PositionType.Vest) continue;
                if (d.IsConnected) _hasConnectedPhysicalVest = true;
                string name = d.DeviceName ?? "";
                _detectedVestName = string.IsNullOrEmpty(name) ? "TactSuit" : name;
                string upper = name.ToUpperInvariant();
                if (upper.Contains("X40") || upper.Contains("TACTOT"))
                    _detectedVestMotorCount = 40;
                else

                    _detectedVestMotorCount = 32;
                if (d.IsConnected) break;
            }
        }

        private int[] BuildMotorPayloadForHardware()
        {
            if (_detectedVestMotorCount == 40)
            {

                for (int side = 0; side < 2; side++)
                {
                    int srcBase = side * 16;
                    int dstBase = side * 20;
                    for (int dstRow = 0; dstRow < 5; dstRow++)
                    {
                        float srcRowF = dstRow * 0.75f;
                        int r0 = Mathf.Clamp(Mathf.FloorToInt(srcRowF), 0, 3);
                        int r1 = Mathf.Clamp(Mathf.CeilToInt(srcRowF), 0, 3);
                        float frac = srcRowF - r0;
                        for (int col = 0; col < 4; col++)
                        {
                            float v = Mathf.Lerp(_motors[srcBase + r0 * 4 + col], _motors[srcBase + r1 * 4 + col], frac);
                            _motors40[dstBase + dstRow * 4 + col] = Mathf.Clamp(Mathf.RoundToInt(v), 0, 100);
                        }
                    }
                }
                return _motors40;
            }

            return _motors;
        }

        private int SendPathFallbackSdk2(int durationMillis)
        {
            int count = 0;
            for (int row = 0; row < 4 && count < 16; row++)
            {
                for (int col = 0; col < 4 && count < 16; col++)
                {
                    int v = Mathf.Max(_motors[row * 4 + col], _motors[16 + row * 4 + col]);
                    if (v <= 0) continue;
                    _pathX[count] = (col + 0.5f) / 4f;
                    _pathY[count] = (row + 0.5f) / 4f;
                    _pathI[count] = Mathf.Clamp(v, 1, 100);
                    count++;
                }
            }
            if (count == 0) return -1;

            float[] xs = new float[count];
            float[] ys = new float[count];
            int[] ints = new int[count];
            System.Array.Copy(_pathX, xs, count);
            System.Array.Copy(_pathY, ys, count);
            System.Array.Copy(_pathI, ints, count);
            return BhapticsLibrary.PlayPath((int)PositionType.Vest, xs, ys, ints, durationMillis);
        }

        private float _lastBuiltInEventTime = -5f;

        private void PlayBuiltInVestEvent(string key, float intensity, float duration = 1.0f, float angleX = 0f, float offsetY = 0f, float minInterval = 0.12f)
        {
            if (Time.time - _lastBuiltInEventTime < minInterval) return;
            if (!_ready && !IsSdk2WsConnected()) return;
            _lastBuiltInEventTime = Time.time;
            float clampedInt = Mathf.Clamp(intensity * globalIntensity, 0.18f, 1.8f);
            BhapticsLibrary.PlayParam(key, clampedInt, Mathf.Clamp(duration, 0.35f, 1.8f), angleX, offsetY);
        }

        private void SendVestMotors(int durationMillis)
        {
            int dur = Mathf.Max(100, durationMillis);

            if (!_ready) EnsureInitialized(forceRefresh: false);

            bool sdk2Available = _ready || IsSdk2WsConnected();
            if (sdk2Available)
            {
                int[] payload = BuildMotorPayloadForHardware();
                int res = BhapticsLibrary.PlayMotors((int)PositionType.Vest, payload, dur);
                if (res < 0)
                {
                    if (SendPathFallbackSdk2(dur) < 0)
                    {
                        EnsureInitialized(forceRefresh: true);
                        if (_ready)
                        {
                            payload = BuildMotorPayloadForHardware();
                            BhapticsLibrary.PlayMotors((int)PositionType.Vest, payload, dur);
                        }
                    }
                }
            }

            if (_legacyWs != null)
            {
                if (!_legacyWs.IsConnected) _legacyWs.TryConnectIfNeeded(forceNow: false);
                if (_legacyWs.IsConnected)
                {
                    _legacyWs.SubmitVestGrid(_motors, dur);
                }
            }
        }

        private void Update()
        {

            bool sdk2Up = _ready && IsSdk2WsConnected();
            bool legacyUp = _legacyWs != null && _legacyWs.IsConnected;
            if (!sdk2Up && !legacyUp)
            {
                _reconnectTimer += Time.deltaTime;
                if (_reconnectTimer >= 3.0f)
                {
                    _reconnectTimer = 0f;
                    EnsureInitialized(forceRefresh: true);
                    _legacyWs?.TryConnectIfNeeded(forceNow: true);
                }
            }
            else if (sdk2Up)
            {

                _devicePollTimer += Time.deltaTime;
                if (_devicePollTimer >= 4.0f)
                {
                    _devicePollTimer = 0f;
                    bool hadVest = _hasConnectedPhysicalVest;
                    DetectConnectedVestHardware();
                    if (!hadVest && _hasConnectedPhysicalVest)
                    {
                        Debug.Log($"[MechBhaptics] Physical vest connected: {_detectedVestName} (payload={_detectedVestMotorCount}m)");
                    }
                }
            }

            if (Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame)
            {
                EnsureInitialized(forceRefresh: true);
                _legacyWs?.TryConnectIfNeeded(forceNow: true);
                BhapticsLibrary.PingAll();
                PlayBuiltInVestEvent("explosionbody", 1.1f, 0.9f, 0f, 0f, 0f);
                PlayDirectionalHit(transform.position + transform.forward * 10f, 95f, false);
                var pf = GetComponentInChildren<MechPlatformFeedback>(true);
                if (pf != null) pf.AddImpulse(-9.5f, 4.5f, 1.0f);
                MechControllerHaptics.PulseBothHands(0.90f, 0.24f);
                Debug.Log($"[MechBhaptics] TEST [B]: sdk2Ready={_ready}, sdk2Ws15882={IsSdk2WsConnected()}, legacyWs15881={(_legacyWs != null && _legacyWs.IsConnected)}, physVest={_hasConnectedPhysicalVest}, vest={_detectedVestName} ({_detectedVestMotorCount}m)");
            }
        }

        public void PlayDirectionalHit(Vector3? attackerWorldPos, float damageAmount, bool isLaser)
        {
            if (!vestOnEnemyHit) return;
            if (!_ready) EnsureInitialized();

            Vector3 localDir = Vector3.forward;
            float angleX = 0f;
            if (attackerWorldPos.HasValue)
            {
                Vector3 toAttacker = attackerWorldPos.Value - transform.position;
                toAttacker.y = 0f;
                if (toAttacker.sqrMagnitude > 0.01f)
                {
                    localDir = transform.InverseTransformDirection(toAttacker.normalized);
                    angleX = BhapticsHelpers.Angle(transform.forward, toAttacker.normalized);
                }
            }

            float dmgScale = Mathf.Clamp(damageAmount / 55f, 0.5f, 1.25f) * globalIntensity;

            string customEvent = isLaser ? laserHitEventId : meleeHitEventId;
            if (!string.IsNullOrEmpty(customEvent))
            {
                BhapticsLibrary.PlayParam(customEvent, Mathf.Clamp(dmgScale, 0.2f, 2f), 1.0f, angleX, 0f);
                return;
            }

            PlayBuiltInVestEvent("explosionbody", Mathf.Clamp(dmgScale, 0.45f, 1.6f), isLaser ? 1.15f : 0.85f, angleX, 0f, 0.10f);

            if (isLaser)
            {
                StartCoroutine(LaserBeamPattern(localDir, dmgScale));
            }
            else
            {
                StartCoroutine(MeleeSlashPattern(localDir, dmgScale));
            }
        }

        public void PlayArmSevered(bool isLeftArm)
        {
            if (!vestOnArmSever) return;
            if (!_ready) EnsureInitialized();

            if (!string.IsNullOrEmpty(armSeverEventId))
            {
                float angle = isLeftArm ? 270f : 90f;
                BhapticsLibrary.PlayParam(armSeverEventId, Mathf.Clamp(globalIntensity, 0.2f, 2f), 1.0f, angle, 0.2f);
                return;
            }

            PlayBuiltInVestEvent("explosionbody", 1.35f, 1.1f, isLeftArm ? 270f : 90f, 0.2f, 0.08f);
            StartCoroutine(ArmSeverPattern(isLeftArm));
        }

        public void PlayFootstepStomp(bool isLeft, float intensity = 1f)
        {
            ClearMotors();
            int colA = isLeft ? 0 : 2;
            int colB = isLeft ? 1 : 3;
            int v = ScaleMotor(34f * intensity * globalIntensity);
            SetMotor(true, 3, colA, v);
            SetMotor(true, 3, colB, v);
            SetMotor(false, 3, colA, ScaleMotor(v * 0.7f));
            SendVestMotors(110);
        }

        public void PlayEnemyGrabThrow(bool isLeftArm, bool isThrow)
        {
            ClearMotors();
            int colA = isLeftArm ? 0 : 2;
            int colB = isLeftArm ? 1 : 3;
            int v = ScaleMotor((isThrow ? 88f : 64f) * globalIntensity);
            for (int row = 0; row <= 2; row++)
            {
                SetMotor(true, row, colA, v);
                SetMotor(true, row, colB, ScaleMotor(v * 0.8f));
                if (isThrow) SetMotor(false, row, colA, ScaleMotor(v * 0.55f));
            }
            SendVestMotors(isThrow ? 200 : 140);
        }

        public void PlayLandingImpact()
        {
            if (!vestOnLanding) return;

            ClearMotors();
            int lower = ScaleMotor(75f * globalIntensity);
            int mid = ScaleMotor(38f * globalIntensity);
            for (int col = 0; col < 4; col++)
            {
                SetMotor(true, 3, col, lower);
                SetMotor(false, 3, col, lower);
                SetMotor(true, 2, col, mid);
                SetMotor(false, 2, col, mid);
            }
            PlayBuiltInVestEvent("pingbody", 0.90f, 0.9f, 0f, -0.35f, 0.15f);
            SendVestMotors(220);
        }

        public void PlayNeuralLinkSync()
        {
            if (!vestOnNeuralLinkSync) return;
            if (!_ready) EnsureInitialized();
            StartCoroutine(NeuralLinkWavePattern());
        }

        public void PlayWeaponRecoil(bool isLeftArm, bool heavy)
        {
            ClearMotors();
            int colA = isLeftArm ? 0 : 2;
            int colB = isLeftArm ? 1 : 3;
            int strength = ScaleMotor((heavy ? 72f : 42f) * globalIntensity);
            SetMotor(true, 0, colA, strength);
            SetMotor(true, 0, colB, strength);
            SetMotor(true, 1, colA, ScaleMotor(strength * 0.65f));
            if (heavy)
            {
                SetMotor(false, 0, colA, ScaleMotor(strength * 0.45f));
            }
            PlayBuiltInVestEvent("pingbody", heavy ? 0.85f : 0.48f, heavy ? 0.85f : 0.55f, isLeftArm ? 315f : 45f, 0.25f, heavy ? 0.12f : 0.16f);
            SendVestMotors(heavy ? 125 : 90);
        }

        public void PlayShieldBlock(bool isLeftArm)
        {
            ClearMotors();
            int colStart = isLeftArm ? 0 : 1;
            int colEnd = isLeftArm ? 2 : 3;
            int val = ScaleMotor(82f * globalIntensity);
            for (int row = 0; row < 3; row++)
            {
                for (int col = colStart; col <= colEnd; col++)
                {
                    SetMotor(true, row, col, val);
                }
            }
            PlayBuiltInVestEvent("pingbody", 1.05f, 1.0f, isLeftArm ? 320f : 40f, 0.05f, 0.10f);
            SendVestMotors(190);
        }

        public void PlayDeathSequence()
        {
            if (!vestOnDeath) return;
            if (!_ready) EnsureInitialized();

            if (!string.IsNullOrEmpty(deathEventId))
            {
                BhapticsLibrary.PlayParam(deathEventId, Mathf.Clamp(globalIntensity, 0.2f, 2f), 1.0f, 0f, 0f);
                return;
            }

            PlayBuiltInVestEvent("explosionbody", 1.55f, 1.35f, 0f, 0f, 0.05f);
            StartCoroutine(DeathSequencePattern());
        }

        public void PlayRepairPulse()
        {
            if (!_ready) EnsureInitialized();
            StartCoroutine(RepairWavePattern());
        }

        public void PlayArmAttached(bool isLeftArm)
        {
            if (!_ready) EnsureInitialized();
            StartCoroutine(ArmAttachPattern(isLeftArm));
        }

        public void PlayInvasionAlert()
        {
            if (!_ready) EnsureInitialized();
            StartCoroutine(InvasionAlertPattern());
        }

        public void PlayMeteorImpact(Vector3 impactWorldPos)
        {
            if (!_ready) EnsureInitialized();
            float dist = Vector3.Distance(transform.position, impactWorldPos);
            float distScale = Mathf.Clamp(1.15f - dist / 140f, 0.25f, 1.0f) * globalIntensity;
            StartCoroutine(MeteorImpactPattern(distScale));
        }

        private IEnumerator MeleeSlashPattern(Vector3 localDir, float scale)
        {
            bool front = localDir.z >= -0.15f;
            float targetCol = Mathf.Lerp(0f, 3f, (localDir.x + 1f) * 0.5f);

            ClearMotors();
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 4; col++)
                {
                    float colDist = Mathf.Abs(col - targetCol);
                    float falloff = Mathf.Clamp01(1.15f - colDist * 0.38f);
                    int val = ScaleMotor(95f * falloff * scale);
                    SetMotor(front, row, col, val);

                    SetMotor(!front, row, col, ScaleMotor(28f * falloff * scale));
                }
            }
            SendVestMotors(180);

            yield return new WaitForSeconds(0.14f);

            ClearMotors();
            int rumble = ScaleMotor(50f * scale);
            for (int i = 0; i < 32; i++) _motors[i] = rumble;
            SendVestMotors(200);
        }

        private IEnumerator LaserBeamPattern(Vector3 localDir, float scale)
        {
            bool front = localDir.z >= -0.15f;
            float targetCol = Mathf.Lerp(0.5f, 2.5f, (localDir.x + 1f) * 0.5f);

            ClearMotors();
            for (int row = 1; row <= 2; row++)
            {
                for (int col = 0; col < 4; col++)
                {
                    float falloff = Mathf.Clamp01(1.2f - Mathf.Abs(col - targetCol) * 0.45f);
                    SetMotor(front, row, col, ScaleMotor(92f * falloff * scale));
                }
            }
            SendVestMotors(320);

            yield return new WaitForSeconds(0.26f);

            ClearMotors();
            int heat = ScaleMotor(42f * scale);
            for (int col = 0; col < 4; col++)
            {
                SetMotor(front, 0, col, heat);
                SetMotor(front, 3, col, heat);
            }
            SendVestMotors(180);
        }

        private IEnumerator ArmSeverPattern(bool isLeftArm)
        {
            int colStart = isLeftArm ? 0 : 2;
            int colEnd = isLeftArm ? 1 : 3;

            ClearMotors();
            for (int row = 0; row < 4; row++)
            {
                float rowWeight = row <= 1 ? 1.0f : 0.72f;
                for (int col = colStart; col <= colEnd; col++)
                {
                    int val = ScaleMotor(100f * rowWeight * globalIntensity);
                    SetMotor(true, row, col, val);
                    SetMotor(false, row, col, val);
                }
            }
            SendVestMotors(360);

            yield return new WaitForSeconds(0.30f);

            ClearMotors();
            int spasm = ScaleMotor(65f * globalIntensity);
            for (int col = colStart; col <= colEnd; col++)
            {
                SetMotor(true, 0, col, spasm);
                SetMotor(false, 0, col, spasm);
            }
            SendVestMotors(240);
        }

        private IEnumerator NeuralLinkWavePattern()
        {
            for (int row = 3; row >= 0; row--)
            {
                ClearMotors();
                int v = ScaleMotor(62f * globalIntensity);
                for (int col = 0; col < 4; col++)
                {
                    SetMotor(true, row, col, v);
                    SetMotor(false, row, col, v);
                }
                SendVestMotors(150);
                yield return new WaitForSeconds(0.12f);
            }
        }

        private IEnumerator DeathSequencePattern()
        {

            int blast = ScaleMotor(100f * globalIntensity);
            for (int i = 0; i < 32; i++) _motors[i] = blast;
            SendVestMotors(380);
            yield return new WaitForSeconds(0.36f);

            for (int arc = 0; arc < 3; arc++)
            {
                ClearMotors();
                int spark = ScaleMotor((85f - arc * 10f) * globalIntensity);
                int rowA = arc % 4;
                int rowB = (arc + 2) % 4;
                for (int col = 0; col < 4; col++)
                {
                    bool hitCell = ((col + arc) % 2 == 0);
                    if (hitCell)
                    {
                        SetMotor(true, rowA, col, spark);
                        SetMotor(false, rowB, 3 - col, spark);
                    }
                }
                SendVestMotors(150);
                yield return new WaitForSeconds(0.22f);
            }

            for (int row = 3; row >= 0; row--)
            {
                ClearMotors();
                int slam = ScaleMotor((95f - (3 - row) * 12f) * globalIntensity);
                for (int col = 0; col < 4; col++)
                {
                    SetMotor(true, row, col, slam);
                    SetMotor(false, row, col, slam);
                }
                SendVestMotors(140);
                yield return new WaitForSeconds(0.09f);
            }

            yield return new WaitForSeconds(0.25f);

            float[] pulseStrengths = { 58f, 32f };
            for (int p = 0; p < pulseStrengths.Length; p++)
            {
                ClearMotors();
                int v = ScaleMotor(pulseStrengths[p] * globalIntensity);
                SetMotor(true, 1, 1, v);
                SetMotor(true, 1, 2, v);
                SetMotor(true, 2, 1, ScaleMotor(v * 0.7f));
                SetMotor(true, 2, 2, ScaleMotor(v * 0.7f));
                PlayBuiltInVestEvent("pingbody", 0.90f, 0.9f, 0f, -0.35f, 0.15f);
            SendVestMotors(220);
                yield return new WaitForSeconds(0.42f);
            }
        }

        private IEnumerator RepairWavePattern()
        {
            for (int row = 3; row >= 0; row--)
            {
                ClearMotors();
                int v = ScaleMotor(55f * globalIntensity);
                for (int col = 0; col < 4; col++)
                {
                    SetMotor(true, row, col, v);
                    SetMotor(false, row, col, ScaleMotor(v * 0.7f));
                }
                SendVestMotors(130);
                yield return new WaitForSeconds(0.09f);
            }
        }

        private IEnumerator ArmAttachPattern(bool isLeftArm)
        {
            int colStart = isLeftArm ? 0 : 2;
            int colEnd = isLeftArm ? 1 : 3;

            ClearMotors();
            int lockVal = ScaleMotor(88f * globalIntensity);
            for (int col = colStart; col <= colEnd; col++)
            {
                SetMotor(true, 0, col, lockVal);
                SetMotor(false, 0, col, lockVal);
                SetMotor(true, 1, col, ScaleMotor(lockVal * 0.65f));
            }
            SendVestMotors(200);
            yield return new WaitForSeconds(0.16f);

            ClearMotors();
            int syncVal = ScaleMotor(48f * globalIntensity);
            for (int row = 0; row < 3; row++)
            {
                for (int col = colStart; col <= colEnd; col++)
                {
                    SetMotor(true, row, col, syncVal);
                }
            }
            SendVestMotors(160);
        }

        private IEnumerator InvasionAlertPattern()
        {
            for (int beat = 0; beat < 2; beat++)
            {
                ClearMotors();
                int v = ScaleMotor(68f * globalIntensity);
                for (int col = 0; col < 4; col++)
                {
                    SetMotor(true, 0, col, v);
                    SetMotor(true, 1, col, ScaleMotor(v * 0.7f));
                }
                SendVestMotors(160);
                yield return new WaitForSeconds(0.28f);
            }
        }

        private IEnumerator MeteorImpactPattern(float scale)
        {

            for (int row = 3; row >= 0; row--)
            {
                ClearMotors();
                int v = ScaleMotor((92f - (3 - row) * 10f) * scale);
                for (int col = 0; col < 4; col++)
                {
                    SetMotor(true, row, col, v);
                    SetMotor(false, row, col, ScaleMotor(v * 0.75f));
                }
                SendVestMotors(130);
                yield return new WaitForSeconds(0.06f);
            }
        }

        private void ClearMotors()
        {
            for (int i = 0; i < 32; i++) _motors[i] = 0;
        }

        private void SetMotor(bool front, int row, int col, int value)
        {
            int idx = (front ? 0 : 16) + row * 4 + col;
            if (idx >= 0 && idx < 32)
            {
                _motors[idx] = Mathf.Clamp(value, 0, 100);
            }
        }

        private static int ScaleMotor(float raw)
        {
            return Mathf.Clamp(Mathf.RoundToInt(raw), 0, 100);
        }
    }
}

