using System;
using Mahjong.Core;
using UnityEngine;

namespace Mahjong.Crash
{
    /// <summary>
    /// Crash reporting through Firebase Crashlytics on Android.
    /// Fatal Java and IL2CPP native crashes are captured by the
    /// SDK itself. Unhandled C# exceptions seen in the Unity log
    /// are recorded as non-fatal issues. Custom keys carry the
    /// game version, the anonymous local User ID, language,
    /// current screen and level. The Advertising ID is never put
    /// into crash reports. While CrashConfig holds placeholders
    /// everything here is a quiet no-op.
    /// </summary>
    public sealed class CrashReporter : MonoBehaviour
    {
        public static CrashReporter Instance { get; private set; }

        private string _lastException;
        private float _lastExceptionAt;
#if UNITY_ANDROID && !UNITY_EDITOR
        private string _screen = "loading";
#endif

        private const string BridgeClass =
            "com.artemiev.mahjong.crash.MahjongCrashlytics";

        public bool IsActive
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return CrashConfig.IsConfigured;
#else
                return false;
#endif
            }
        }

        public void Init()
        {
            Instance = this;
            Application.logMessageReceived += OnLogMessage;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!CrashConfig.IsConfigured)
            {
                Debug.Log("Mahjong Crashlytics: placeholder config, " +
                          "crash collection off. See " +
                          "docs/google-play-games-setup.md.");
                return;
            }
            CallBridge("initialize", CrashConfig.ApiKey,
                CrashConfig.AppId, CrashConfig.ProjectId);
            CallBridge("setUserId", SaveData.UserId);
            SetKey("game_version", GameApp.BuildStamp);
            SetKey("language", Loc.Current);
            SetKey("screen", _screen);
            Breadcrumb("app start");
#endif
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLogMessage;
        }

        /// <summary>Current screen breadcrumb and custom key.</summary>
        public void SetScreen(string screen, int level = -1)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            _screen = screen;
#endif
            SetKey("screen", screen);
            SetKey("level", level >= 0 ? (level + 1).ToString() : "");
            SetKey("language", Loc.Current);
            Breadcrumb("screen: " + screen +
                       (level >= 0 ? " level " + (level + 1) : ""));
        }

        public void Breadcrumb(string message)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (IsActive) CallBridge("log", message);
#endif
        }

        /// <summary>Hidden delivery test from the version stamp.</summary>
        public void TestCrash()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (IsActive) CallBridge("testCrash");
#endif
        }

        private void SetKey(string key, string value)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (IsActive) CallBridge("setCustomKey", key, value ?? "");
#endif
        }

        private void OnLogMessage(string condition, string stackTrace,
            LogType type)
        {
            if (type != LogType.Exception) return;
            // The same exception can repeat every frame; record it
            // at most once per ten seconds.
            float now = Time.realtimeSinceStartup;
            if (condition == _lastException &&
                now - _lastExceptionAt < 10f) return;
            _lastException = condition;
            _lastExceptionAt = now;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (IsActive)
                CallBridge("recordException", condition,
                    stackTrace ?? "");
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void CallBridge(string method, params string[] args)
        {
            try
            {
                using (var bridge = new AndroidJavaClass(BridgeClass))
                {
                    if (method == "initialize")
                    {
                        using (AndroidJavaObject activity =
                               CurrentActivity())
                        {
                            if (activity != null)
                                bridge.CallStatic(method, activity,
                                    args[0], args[1], args[2]);
                        }
                    }
                    else if (args.Length == 0)
                    {
                        bridge.CallStatic(method);
                    }
                    else if (args.Length == 1)
                    {
                        bridge.CallStatic(method, args[0]);
                    }
                    else
                    {
                        bridge.CallStatic(method, args[0], args[1]);
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("Mahjong Crashlytics " + method +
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
}
