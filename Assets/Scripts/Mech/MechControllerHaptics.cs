using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace MechVR
{

    public static class MechControllerHaptics
    {
        private static HapticImpulsePlayer _leftPlayer;
        private static HapticImpulsePlayer _rightPlayer;
        private static float _nextLookupTime;
        private static readonly List<UnityEngine.XR.InputDevice> Devices = new List<UnityEngine.XR.InputDevice>();

        private static void EnsurePlayersCached()
        {
            if (_leftPlayer != null && _rightPlayer != null) return;
            if (Time.unscaledTime < _nextLookupTime) return;
            _nextLookupTime = Time.unscaledTime + 1.0f;

            var players = Object.FindObjectsByType<HapticImpulsePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                if (p == null) continue;
                string full = GetHierarchyLowerName(p.transform);
                if (full.Contains("left")) _leftPlayer = p;
                else if (full.Contains("right")) _rightPlayer = p;
            }
        }

        private static string GetHierarchyLowerName(Transform t)
        {
            string s = t.name;
            if (t.parent != null) s = t.parent.name + "/" + s;
            return s.ToLowerInvariant();
        }

        public static void PulseHand(bool isLeftHand, float amplitude, float duration, IXRSelectInteractor activeInteractor = null)
        {
            float amp = Mathf.Clamp01(amplitude);
            float dur = Mathf.Clamp(duration, 0.04f, 0.65f);
            if (amp <= 0.01f) return;

            bool sent = false;

            if (activeInteractor != null && activeInteractor.transform != null)
            {
                var interactorPlayer = activeInteractor.transform.GetComponentInParent<HapticImpulsePlayer>();
                if (interactorPlayer != null && interactorPlayer.SendHapticImpulse(amp, dur))
                {
                    sent = true;
                }
            }

            if (!sent)
            {
                EnsurePlayersCached();
                var player = isLeftHand ? _leftPlayer : _rightPlayer;
                if (player != null && player.SendHapticImpulse(amp, dur))
                {
                    sent = true;
                }
            }

            if (!sent)
            {
                var usage = isLeftHand ? UnityEngine.InputSystem.CommonUsages.LeftHand : UnityEngine.InputSystem.CommonUsages.RightHand;
                var rumbleDev = InputSystem.GetDevice<XRControllerWithRumble>(usage);
                if (rumbleDev != null)
                {
                    rumbleDev.SendImpulse(amp, dur);
                    sent = true;
                }
            }

            if (!sent)
            {
                PulseLegacyXRNode(isLeftHand ? XRNode.LeftHand : XRNode.RightHand, amp, dur);
            }
        }

        public static void PulseBothHands(float amplitude, float duration)
        {
            PulseHand(true, amplitude, duration);
            PulseHand(false, amplitude, duration);
        }

        private static void PulseLegacyXRNode(XRNode node, float amplitude, float duration)
        {
            Devices.Clear();
            InputDevices.GetDevicesAtXRNode(node, Devices);
            for (int i = 0; i < Devices.Count; i++)
            {
                var dev = Devices[i];
                if (dev.isValid && dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                {
                    dev.SendHapticImpulse(0u, amplitude, duration);
                }
            }
        }
    }
}

