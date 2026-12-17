using UnityEngine;

namespace Mahjong.Core
{
    /// <summary>Progress persistence in PlayerPrefs.</summary>
    public static class SaveData
    {
        public const int LevelCount = 100;

        private const string KeyUnlocked = "mj_unlocked";
        private const string KeyStars = "mj_stars_";
        private const string KeyBest = "mj_best_";
        private const string KeySound = "mj_sound";
        private const string KeyMusic = "mj_music";

        /// <summary>Highest unlocked level index, 0 based. Always at least 0.</summary>
        public static int Unlocked
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(KeyUnlocked, 0), 0, LevelCount - 1); }
            private set { PlayerPrefs.SetInt(KeyUnlocked, Mathf.Clamp(value, 0, LevelCount - 1)); }
        }

        public static int Stars(int level)
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(KeyStars + level, 0), 0, 3);
        }

        public static int BestScore(int level)
        {
            return PlayerPrefs.GetInt(KeyBest + level, 0);
        }

        public static int TotalStars
        {
            get
            {
                int total = 0;
                for (int i = 0; i < LevelCount; i++) total += Stars(i);
                return total;
            }
        }

        public static void RecordWin(int level, int stars, int score)
        {
            if (stars > Stars(level)) PlayerPrefs.SetInt(KeyStars + level, stars);
            if (score > BestScore(level)) PlayerPrefs.SetInt(KeyBest + level, score);
            if (level + 1 > Unlocked && level + 1 < LevelCount) Unlocked = level + 1;
            PlayerPrefs.Save();
        }

        public static bool SoundOn
        {
            get { return PlayerPrefs.GetInt(KeySound, 1) == 1; }
            set { PlayerPrefs.SetInt(KeySound, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool MusicOn
        {
            get { return PlayerPrefs.GetInt(KeyMusic, 1) == 1; }
            set { PlayerPrefs.SetInt(KeyMusic, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}
