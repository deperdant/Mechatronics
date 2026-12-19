using UnityEngine;

namespace MechVR
{
    public enum GameDifficulty
    {
        Novice = 0,
        Pilot = 1,
        Hardcore = 2
    }

    public static class MechGameSettings
    {
        private const string PrefTimeOfDay = "MechVR_TimeOfDay";
        private const string PrefDifficulty = "MechVR_Difficulty";

        public static CityTimeOfDay TimeOfDay
        {
            get => (CityTimeOfDay)Mathf.Clamp(PlayerPrefs.GetInt(PrefTimeOfDay, (int)CityTimeOfDay.Night), 0, 1);
            set
            {
                PlayerPrefs.SetInt(PrefTimeOfDay, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static GameDifficulty Difficulty
        {
            get => (GameDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(PrefDifficulty, (int)GameDifficulty.Pilot), 0, 2);
            set
            {
                PlayerPrefs.SetInt(PrefDifficulty, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static string TimeOfDayLabel => TimeOfDay == CityTimeOfDay.Day ? "ДЕНЬ" : "НОЧЬ";

        public static string DifficultyLabel
        {
            get
            {
                switch (Difficulty)
                {
                    case GameDifficulty.Novice: return "НОВИЧОК";
                    case GameDifficulty.Hardcore: return "ХАРДКОР";
                    default: return "ПИЛОТ";
                }
            }
        }

        public static float EnemyHpMultiplier
        {
            get
            {
                switch (Difficulty)
                {
                    case GameDifficulty.Novice: return 0.72f;
                    case GameDifficulty.Hardcore: return 1.35f;
                    default: return 1.0f;
                }
            }
        }

        public static float EnemyDamageMultiplier
        {
            get
            {
                switch (Difficulty)
                {
                    case GameDifficulty.Novice: return 0.65f;
                    case GameDifficulty.Hardcore: return 1.40f;
                    default: return 1.0f;
                }
            }
        }

        public static float WaveBreakMultiplier
        {
            get
            {
                switch (Difficulty)
                {
                    case GameDifficulty.Novice: return 1.28f;
                    case GameDifficulty.Hardcore: return 0.72f;
                    default: return 1.0f;
                }
            }
        }

        public static float UltimateChargeMultiplier
        {
            get
            {
                switch (Difficulty)
                {
                    case GameDifficulty.Novice: return 1.35f;
                    case GameDifficulty.Hardcore: return 0.90f;
                    default: return 1.0f;
                }
            }
        }

        public static int ExtraEnemiesPerWave => Difficulty == GameDifficulty.Hardcore ? 3 : 0;
        public static int ExtraSimultaneousEnemies => Difficulty == GameDifficulty.Hardcore ? 3 : 0;
        public static float DropStaggerMultiplier => Difficulty == GameDifficulty.Hardcore ? 0.45f : 1.0f;
    }
}

