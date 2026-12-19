using UnityEngine;

namespace MechVR
{

    public class MissionLaunchPad : MonoBehaviour
    {
        [SerializeField] private TrainingTutorialManager tutorialManager;
        [SerializeField] private bool allowEarlyLaunch = true;
        [SerializeField] private float activationRadius = 7.5f;

        private Transform _mechChassis;
        private bool _triggered;

        private void Start()
        {
            var chassis = GameObject.Find("MechChassis");
            if (chassis != null) _mechChassis = chassis.transform;
        }

        private void Update()
        {
            if (_triggered || _mechChassis == null || tutorialManager == null) return;
            if (!allowEarlyLaunch && !tutorialManager.IsReadyToDeploy) return;

            Vector3 a = new Vector3(_mechChassis.position.x, 0f, _mechChassis.position.z);
            Vector3 b = new Vector3(transform.position.x, 0f, transform.position.z);
            if (Vector3.Distance(a, b) <= activationRadius)
            {
                _triggered = true;
                tutorialManager.BeginCityLaunch();
            }
        }
    }
}

