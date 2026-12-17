using System;
using Mahjong.Core;
using UnityEngine;

namespace Mahjong.PlayGames
{
    /// <summary>
    /// Google Play Games Services v2: automatic sign in at launch
    /// and cloud progress through Saved Games snapshots.
    ///
    /// On Android with a real project ID in PlayGamesConfig the Java
    /// bridge initializes the SDK, which authenticates the player
    /// automatically, and this class polls its state. On sign in it
    /// runs a sync cycle: download the snapshot, merge it with the
    /// local progress without losses, upload the merged result.
    /// The same cycle runs after every win and when the app is
    /// paused. Local PlayerPrefs progress always stays, offline
    /// play is unchanged, and saves live in the player's Google
    /// account. The developer runs no servers and needs no
    /// Google Cloud backend for this.
    ///
    /// In the editor, and while the placeholder ID is in place,
    /// nothing is initialized and the state stays Unavailable, so
    /// the game behaves exactly as before.
    /// </summary>
    public sealed class PlayGamesManager : MonoBehaviour
    {
        public enum AuthState
        {
            Unavailable, Checking, SignedOut, SigningIn, SignedIn, Error
        }

        public static PlayGamesManager Instance { get; private set; }

        public AuthState State { get; private set; }
        public string PlayerName { get; private set; }

        /// <summary>Raised after a cloud merge changed local data.</summary>
        public event Action ProgressMerged;

#if UNITY_ANDROID && !UNITY_EDITOR
        // Bridge polling and sync state, used only on Android.
        // Guarded so the editor compile stays warning free.
        private float _pollTimer;
        private bool _syncQueued;
        private bool _initialSyncDone;
#endif

        private const string BridgeClass =
            "com.artemiev.mahjong.playgames.MahjongPlayGames";

        public void Init()
        {
            Instance = this;
            PlayerName = "";
            State = AuthState.Unavailable;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!PlayGamesConfig.IsConfigured)
            {
                Debug.Log("Mahjong Play Games: placeholder project ID, " +
                          "sign in unavailable. See " +
                          "docs/google-play-games-setup.md.");
                return;
            }
            State = AuthState.Checking;
            CallBridge("initialize");
#endif
        }

        /// <summary>Manual sign in from the menu button.</summary>
        public void SignIn()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!PlayGamesConfig.IsConfigured) return;
            if (State == AuthState.SignedIn ||
                State == AuthState.SigningIn) return;
            State = AuthState.SigningIn;
            CallBridge("signIn");
#endif
        }

        /// <summary>
        /// Queues one download, merge, upload cycle. Safe to call
        /// any time: without sign in it does nothing, while a cycle
        /// runs it coalesces into one more cycle after it.
        /// </summary>
        public void RequestSync()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            _syncQueued = true;
#endif
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && State == AuthState.SignedIn) RequestSync();
        }

        private void Update()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!PlayGamesConfig.IsConfigured) return;
            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer < 0.4f) return;
            _pollTimer = 0f;
            PollBridge();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void PollBridge()
        {
            try
            {
                using (var bridge = new AndroidJavaClass(BridgeClass))
                {
                    int auth = bridge.CallStatic<int>("getAuthState");
                    AuthState next = (AuthState)Mathf.Clamp(auth, 0, 5);
                    if (next != State)
                    {
                        State = next;
                        if (State == AuthState.SignedIn &&
                            !_initialSyncDone)
                        {
                            _initialSyncDone = true;
                            RequestSync();
                        }
                    }
                    string name = bridge.CallStatic<string>("getPlayerName");
                    if (!string.IsNullOrEmpty(name)) PlayerName = name;

                    int sync = bridge.CallStatic<int>("getSyncState");
                    if (sync == 2)
                    {
                        // Ready to merge: cloud, conflicting, local.
                        string cloud =
                            bridge.CallStatic<string>("getCloudData");
                        string conflicting =
                            bridge.CallStatic<string>("getConflictingData");
                        CloudSave merged = CloudSave.Merge(
                            CloudSave.FromLocal(),
                            CloudSave.Parse(cloud),
                            CloudSave.Parse(conflicting));
                        merged.ApplyToLocal();
                        if (ProgressMerged != null) ProgressMerged();
                        using (AndroidJavaObject activity = CurrentActivity())
                        {
                            if (activity != null)
                                bridge.CallStatic("commitMerged", activity,
                                    merged.ToJson(), merged.ProgressValue);
                        }
                    }
                    else if (sync == 4 || sync == 5)
                    {
                        if (sync == 5)
                            Debug.LogWarning("Mahjong Play Games sync: " +
                                bridge.CallStatic<string>("getLastError"));
                        bridge.CallStatic("resetSync");
                    }
                    else if (sync == 0 && _syncQueued &&
                             State == AuthState.SignedIn)
                    {
                        _syncQueued = false;
                        using (AndroidJavaObject activity = CurrentActivity())
                        {
                            if (activity != null)
                                bridge.CallStatic("beginSync", activity);
                        }
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("Mahjong Play Games poll failed: " +
                                 error.Message);
            }
        }

        private void CallBridge(string method)
        {
            try
            {
                using (var bridge = new AndroidJavaClass(BridgeClass))
                using (AndroidJavaObject activity = CurrentActivity())
                {
                    if (activity != null)
                        bridge.CallStatic(method, activity);
                }
            }
            catch (Exception error)
            {
                State = AuthState.Error;
                Debug.LogWarning("Mahjong Play Games " + method +
                                 " failed: " + error.Message);
            }
        }

        private static AndroidJavaObject CurrentActivity()
        {
            using (var unityPlayer = new AndroidJavaClass(
                "com.unity3d.player.UnityPlayer"))
            {
                return unityPlayer.GetStatic<AndroidJavaObject>(
                    "currentActivity");
            }
        }
#endif
    }

    /// <summary>
    /// Cloud snapshot payload, JSON in one Saved Games snapshot.
    /// Well under the 3 MB snapshot limit. Merge never loses
    /// progress: stars, scores, combos and unlocked levels take the
    /// maximum, best times take the minimum, settings come from
    /// the most recently updated copy.
    /// </summary>
    [Serializable]
    public sealed class CloudSave
    {
        public int version = 1;
        public int unlocked;
        public int[] stars = new int[SaveData.LevelCount];
        public int[] bestScores = new int[SaveData.LevelCount];
        public float[] bestTimes = new float[SaveData.LevelCount];
        public int[] bestCombos = new int[SaveData.LevelCount];
        public float totalPlayTime;
        public string language = "";
        public bool soundOn = true;
        public bool musicOn = true;
        public long updatedAtUnix;

        public long ProgressValue
        {
            get
            {
                long total = unlocked;
                for (int i = 0; i < stars.Length; i++) total += stars[i];
                return total;
            }
        }

        public static CloudSave FromLocal()
        {
            var save = new CloudSave
            {
                unlocked = SaveData.Unlocked,
                totalPlayTime = SaveData.TotalPlayTime,
                language = SaveData.Language,
                soundOn = SaveData.SoundOn,
                musicOn = SaveData.MusicOn,
                updatedAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            for (int i = 0; i < SaveData.LevelCount; i++)
            {
                save.stars[i] = SaveData.Stars(i);
                save.bestScores[i] = SaveData.BestScore(i);
                save.bestTimes[i] = SaveData.BestTime(i);
                save.bestCombos[i] = SaveData.BestCombo(i);
            }
            return save;
        }

        public static CloudSave Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                CloudSave save = JsonUtility.FromJson<CloudSave>(json);
                if (save == null) return null;
                save.Normalize();
                return save;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void Normalize()
        {
            stars = Sized(stars);
            bestScores = Sized(bestScores);
            bestCombos = Sized(bestCombos);
            if (bestTimes == null || bestTimes.Length != SaveData.LevelCount)
            {
                var copy = new float[SaveData.LevelCount];
                if (bestTimes != null)
                    Array.Copy(bestTimes, copy,
                        Math.Min(bestTimes.Length, copy.Length));
                bestTimes = copy;
            }
            if (language == null) language = "";
            unlocked = Mathf.Clamp(unlocked, 0, SaveData.LevelCount - 1);
        }

        private static int[] Sized(int[] values)
        {
            if (values != null && values.Length == SaveData.LevelCount)
                return values;
            var copy = new int[SaveData.LevelCount];
            if (values != null)
                Array.Copy(values, copy,
                    Math.Min(values.Length, copy.Length));
            return copy;
        }

        public static CloudSave Merge(params CloudSave[] saves)
        {
            var merged = new CloudSave();
            CloudSave newest = null;
            foreach (CloudSave save in saves)
            {
                if (save == null) continue;
                save.Normalize();
                merged.unlocked = Math.Max(merged.unlocked, save.unlocked);
                merged.totalPlayTime =
                    Math.Max(merged.totalPlayTime, save.totalPlayTime);
                merged.updatedAtUnix =
                    Math.Max(merged.updatedAtUnix, save.updatedAtUnix);
                for (int i = 0; i < SaveData.LevelCount; i++)
                {
                    merged.stars[i] =
                        Math.Max(merged.stars[i], save.stars[i]);
                    merged.bestScores[i] =
                        Math.Max(merged.bestScores[i], save.bestScores[i]);
                    merged.bestCombos[i] =
                        Math.Max(merged.bestCombos[i], save.bestCombos[i]);
                    float time = save.bestTimes[i];
                    if (time > 0f && (merged.bestTimes[i] <= 0f ||
                                      time < merged.bestTimes[i]))
                        merged.bestTimes[i] = time;
                }
                if (newest == null ||
                    save.updatedAtUnix >= newest.updatedAtUnix)
                    newest = save;
            }
            if (newest != null)
            {
                merged.language = newest.language;
                merged.soundOn = newest.soundOn;
                merged.musicOn = newest.musicOn;
            }
            merged.updatedAtUnix =
                DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return merged;
        }

        public void ApplyToLocal()
        {
            SaveData.ApplyCloudMerge(unlocked, stars, bestScores,
                bestTimes, bestCombos, totalPlayTime);
            // Settings only travel when the cloud copy is newer
            // than this session: language and sound were merged
            // from the newest copy, and the local copy is stamped
            // now, so on the same device they stay as the player
            // left them. A second device picks them up here.
            if (!string.IsNullOrEmpty(language) &&
                language != SaveData.Language)
                Loc.SetLanguage(language);
            if (soundOn != SaveData.SoundOn)
            {
                SaveData.SoundOn = soundOn;
                SaveData.MusicOn = musicOn;
            }
        }

        public string ToJson()
        {
            return JsonUtility.ToJson(this);
        }
    }
}
