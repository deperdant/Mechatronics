using Futurift.DataSenders;
using Futurift.Options;
using UnityEngine;

namespace Futurift
{
    public class SimpleController : MonoBehaviour
    {
        [SerializeField] private string ipAddress = "127.0.0.1";
        [SerializeField] private int port = 6065;
        [Tooltip("In Unity +X pitches forward (nose down), whereas Futurift hardware +Pitch tilts backward (range -15..+21). Keep true so VR & capsule tilt in the same direction.")]
        [SerializeField] private bool invertPitch = true;
        [SerializeField] private bool invertRoll = false;

        private FutuRiftController _controller;

        private void Awake()
        {
            var udpOptions = new UdpOptions
            {
                ip = ipAddress,
                port = port
            };

            _controller = new FutuRiftController(new UdpPortSender(udpOptions));
        }
        
        private void Update()
        {
            var euler = transform.localEulerAngles;
            float pitch = (euler.x > 180 ? euler.x - 360 : euler.x);
            float roll = (euler.z > 180 ? euler.z - 360 : euler.z);
            _controller.Pitch = invertPitch ? -pitch : pitch;
            _controller.Roll = invertRoll ? -roll : roll;
        }

        private void OnEnable()
        {
            _controller?.Start();
        }

        private void OnDisable()
        {
            _controller?.Stop();
        }
    }
}