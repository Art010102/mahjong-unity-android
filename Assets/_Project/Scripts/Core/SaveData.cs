using System;
using UnityEngine;

namespace Mahjong.Core
{
    /// <summary>Progress and personal records persistence in PlayerPrefs.</summary>
    public static class SaveData
    {
        public const int LevelCount = 100;

        private const string KeyUnlocked = "mj_unlocked";
        private const string KeyStars = "mj_stars_";
        private const string KeyBest = "mj_best_";
        private const string KeyBestTime = "mj_besttime_";
        private const string KeyBestCombo = "mj_bestcombo_";
        private const string KeyTotalTime = "mj_total_time";
        private const string KeySound = "mj_sound";
        private const string KeyMusic = "mj_music";
        private const string KeyLanguage = "mj_lang";
        private const string KeyUserId = "mj_user_id";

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

        /// <summary>Best completion time in seconds, 0 when not recorded yet.</summary>
        public static float BestTime(int level)
        {
            return PlayerPrefs.GetFloat(KeyBestTime + level, 0f);
        }

        /// <summary>Best combo reached on the level, 0 when not recorded yet.</summary>
        public static int BestCombo(int level)
        {
            return PlayerPrefs.GetInt(KeyBestCombo + level, 0);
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

        public static int LevelsCompleted
        {
            get
            {
                int done = 0;
                for (int i = 0; i < LevelCount; i++)
                    if (Stars(i) > 0) done++;
                return done;
            }
        }

        public static int TotalBestScore
        {
            get
            {
                int total = 0;
                for (int i = 0; i < LevelCount; i++) total += BestScore(i);
                return total;
            }
        }

        public static int OverallBestCombo
        {
            get
            {
                int best = 0;
                for (int i = 0; i < LevelCount; i++)
                    if (BestCombo(i) > best) best = BestCombo(i);
                return best;
            }
        }

        /// <summary>Total seconds in finished levels since records began.</summary>
        public static float TotalPlayTime
        {
            get { return PlayerPrefs.GetFloat(KeyTotalTime, 0f); }
        }

        public static void RecordWin(int level, int stars, int score,
            float timeSeconds, int bestCombo)
        {
            if (stars > Stars(level)) PlayerPrefs.SetInt(KeyStars + level, stars);
            if (score > BestScore(level)) PlayerPrefs.SetInt(KeyBest + level, score);
            float bestTime = BestTime(level);
            if (timeSeconds > 0f && (bestTime <= 0f || timeSeconds < bestTime))
                PlayerPrefs.SetFloat(KeyBestTime + level, timeSeconds);
            if (bestCombo > BestCombo(level))
                PlayerPrefs.SetInt(KeyBestCombo + level, bestCombo);
            if (timeSeconds > 0f)
                PlayerPrefs.SetFloat(KeyTotalTime, TotalPlayTime + timeSeconds);
            if (level + 1 > Unlocked && level + 1 < LevelCount) Unlocked = level + 1;
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Writes a merged cloud save into PlayerPrefs. Values are
        /// already merged without losses by PlayGames CloudSave:
        /// maximum stars, scores, combos and unlocked, minimum
        /// best times.
        /// </summary>
        public static void ApplyCloudMerge(int unlocked, int[] stars,
            int[] bestScores, float[] bestTimes, int[] bestCombos,
            float totalPlayTime)
        {
            if (unlocked > Unlocked) Unlocked = unlocked;
            for (int i = 0; i < LevelCount; i++)
            {
                if (stars[i] > Stars(i))
                    PlayerPrefs.SetInt(KeyStars + i,
                        Mathf.Clamp(stars[i], 0, 3));
                if (bestScores[i] > BestScore(i))
                    PlayerPrefs.SetInt(KeyBest + i, bestScores[i]);
                float bestTime = BestTime(i);
                if (bestTimes[i] > 0f &&
                    (bestTime <= 0f || bestTimes[i] < bestTime))
                    PlayerPrefs.SetFloat(KeyBestTime + i, bestTimes[i]);
                if (bestCombos[i] > BestCombo(i))
                    PlayerPrefs.SetInt(KeyBestCombo + i, bestCombos[i]);
            }
            if (totalPlayTime > TotalPlayTime)
                PlayerPrefs.SetFloat(KeyTotalTime, totalPlayTime);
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

        /// <summary>Chosen language code, empty until the player picks one.</summary>
        public static string Language
        {
            get { return PlayerPrefs.GetString(KeyLanguage, ""); }
            set { PlayerPrefs.SetString(KeyLanguage, value); PlayerPrefs.Save(); }
        }

        /// <summary>
        /// Anonymous local User ID: a random UUID created once on
        /// first launch and kept in PlayerPrefs. It carries no
        /// personal data, is shown in the records screen for support,
        /// and is never linked to the Advertising ID, which our code
        /// does not read at all.
        /// </summary>
        public static string UserId
        {
            get
            {
                string id = PlayerPrefs.GetString(KeyUserId, "");
                if (string.IsNullOrEmpty(id))
                {
                    id = Guid.NewGuid().ToString("D");
                    PlayerPrefs.SetString(KeyUserId, id);
                    PlayerPrefs.Save();
                }
                return id;
            }
        }
    }
}
