namespace Mahjong.Crash
{
    /// <summary>
    /// The single place for Firebase Crashlytics configuration.
    ///
    /// Create a Firebase project, add an Android app with package
    /// name com.artemiev.mahjongsadplitok, download
    /// google-services.json and copy three values from it:
    /// ApiKey from current_key, AppId from mobilesdk_app_id,
    /// ProjectId from project_id. While the placeholders are in
    /// place crash collection is quietly off and the game runs
    /// exactly as before. Steps: docs/google-play-games-setup.md.
    /// </summary>
    public static class CrashConfig
    {
        public const string ApiKey = "TODO_FIREBASE_API_KEY";
        public const string AppId = "TODO_FIREBASE_APP_ID";
        public const string ProjectId = "TODO_FIREBASE_PROJECT_ID";

        public static bool IsConfigured
        {
            get
            {
                return IsReal(ApiKey) && IsReal(AppId) &&
                       IsReal(ProjectId) &&
                       AppId.Contains(":android:");
            }
        }

        private static bool IsReal(string value)
        {
            return !string.IsNullOrEmpty(value) &&
                   !value.StartsWith("TODO");
        }
    }
}
