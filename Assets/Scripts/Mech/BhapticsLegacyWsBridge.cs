using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace MechVR
{

    public class BhapticsLegacyWsBridge
    {
        private readonly string _endpointUrl;
        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private volatile bool _isConnecting;
        private float _nextConnectAttemptTime;
        private int _frameCounter;

        public bool IsConnected => _ws != null && _ws.State == WebSocketState.Open;

        public BhapticsLegacyWsBridge(string appId = "CyberMechVR", string appName = "CyberMechVR")
        {
            string safeId = Uri.EscapeDataString(appId);
            string safeName = Uri.EscapeDataString(appName);
            _endpointUrl = $"ws://127.0.0.1:15881/v2/feedbacks?app_id={safeId}&app_name={safeName}";
        }

        public void TryConnectIfNeeded(bool forceNow = false)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN || UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            if (IsConnected || _isConnecting) return;
            if (!forceNow && Time.realtimeSinceStartup < _nextConnectAttemptTime) return;

            _nextConnectAttemptTime = Time.realtimeSinceStartup + 4.0f;
            _isConnecting = true;
            _ = ConnectAsync();
#endif
        }

        private async Task ConnectAsync()
        {
            try
            {
                DisposeSocket();
                _cts = new CancellationTokenSource();
                _ws = new ClientWebSocket();
                using (var timeoutCts = new CancellationTokenSource(1200))
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, timeoutCts.Token))
                {
                    await _ws.ConnectAsync(new Uri(_endpointUrl), linked.Token);
                }
                Debug.Log("[MechBhaptics] Connected to local bHaptics Player WebSocket (port 15881)!");
            }
            catch
            {
                DisposeSocket();
            }
            finally
            {
                _isConnecting = false;
            }
        }

        public bool SubmitVestGrid(int[] motors32, int durationMillis)
        {
            if (!IsConnected || motors32 == null || motors32.Length < 32) return false;

            int dur = Mathf.Max(100, durationMillis);
            string frontDots = BuildDotPoints20Json(motors32, 0);
            string backDots = BuildDotPoints20Json(motors32, 16);
            if (string.IsNullOrEmpty(frontDots) && string.IsNullOrEmpty(backDots)) return false;

            _frameCounter++;
            var sb = new StringBuilder(640);
            sb.Append("{\"Submit\":[");
            bool wroteOne = false;
            if (!string.IsNullOrEmpty(frontDots))
            {
                sb.Append("{\"Type\":\"frame\",\"Key\":\"mech_front_");
                sb.Append(_frameCounter);
                sb.Append("\",\"Frame\":{\"Position\":\"VestFront\",\"DurationMillis\":");
                sb.Append(dur);
                sb.Append(",\"DotPoints\":[");
                sb.Append(frontDots);
                sb.Append("],\"PathPoints\":[]}}");
                wroteOne = true;
            }
            if (!string.IsNullOrEmpty(backDots))
            {
                if (wroteOne) sb.Append(',');
                sb.Append("{\"Type\":\"frame\",\"Key\":\"mech_back_");
                sb.Append(_frameCounter);
                sb.Append("\",\"Frame\":{\"Position\":\"VestBack\",\"DurationMillis\":");
                sb.Append(dur);
                sb.Append(",\"DotPoints\":[");
                sb.Append(backDots);
                sb.Append("],\"PathPoints\":[]}}");
            }
            sb.Append("]}");

            _ = SendRawAsync(sb.ToString());
            return true;
        }

        private static string BuildDotPoints20Json(int[] motors32, int offset)
        {
            var sb = new StringBuilder(320);
            bool any = false;

            for (int dstRow = 0; dstRow < 5; dstRow++)
            {
                float srcRowF = dstRow * 0.75f;
                int r0 = Mathf.Clamp(Mathf.FloorToInt(srcRowF), 0, 3);
                int r1 = Mathf.Clamp(Mathf.CeilToInt(srcRowF), 0, 3);
                float frac = srcRowF - r0;
                for (int col = 0; col < 4; col++)
                {
                    float val = Mathf.Lerp(motors32[offset + r0 * 4 + col], motors32[offset + r1 * 4 + col], frac);
                    int intensity = Mathf.Clamp(Mathf.RoundToInt(val), 0, 100);
                    if (intensity <= 0) continue;
                    int dotIndex = dstRow * 4 + col;
                    if (any) sb.Append(',');
                    sb.Append("{\"Index\":");
                    sb.Append(dotIndex);
                    sb.Append(",\"Intensity\":");
                    sb.Append(intensity);
                    sb.Append('}');
                    any = true;
                }
            }
            return any ? sb.ToString() : null;
        }

        private async Task SendRawAsync(string json)
        {
            var ws = _ws;
            if (ws == null || ws.State != WebSocketState.Open) return;
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                var segment = new ArraySegment<byte>(bytes);
                await ws.SendAsync(segment, WebSocketMessageType.Text, true, _cts != null ? _cts.Token : CancellationToken.None);
            }
            catch
            {
                DisposeSocket();
            }
        }

        public void DisposeSocket()
        {
            try
            {
                _cts?.Cancel();
                _cts?.Dispose();
            }
            catch { }
            _cts = null;

            try
            {
                _ws?.Dispose();
            }
            catch { }
            _ws = null;
        }
    }
}

