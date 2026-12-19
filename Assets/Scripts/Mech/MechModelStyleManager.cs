using UnityEngine;

namespace MechVR
{

    public static class MechModelStyleManager
    {
        private const string PrefKey = "MechVR_UseStylizedEnemiesAndWeapons";
        private static bool? _cached;

        public static event System.Action<bool> OnStyleChanged;

        public static bool UseStylizedModels
        {
            get
            {
                if (!_cached.HasValue)
                {
                    _cached = PlayerPrefs.GetInt(PrefKey, 1) != 0;
                }
                return _cached.Value;
            }
            set
            {
                bool changed = !_cached.HasValue || _cached.Value != value;
                _cached = value;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
                if (changed)
                {
                    OnStyleChanged?.Invoke(value);
                }
            }
        }

        public static void Toggle()
        {
            UseStylizedModels = !UseStylizedModels;
        }
    }
}

