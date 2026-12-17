namespace Mahjong.PlayGames
{
    /// <summary>
    /// The single place for the Google Play Games Services project ID.
    ///
    /// Replace the placeholder below with the numeric project ID from
    /// Play Console, Grow users, Play Games Services, Setup and
    /// management, Configuration, shown under the game name. It is
    /// digits only, not an OAuth client ID. The editor setup copies
    /// it into the Android manifest on the next project open, so this
    /// file is the only edit needed. While the placeholder is in
    /// place the SDK is never initialized, sign in stays quietly
    /// unavailable and the game plays exactly as before, offline
    /// with local progress. Full Console steps:
    /// docs/google-play-games-setup.md.
    /// </summary>
    public static class PlayGamesConfig
    {
        /// <summary>Placeholder until Sasha pastes the real ID.</summary>
        public const string PlaceholderAppId = "000000000000";

        /// <summary>Play Games Services project ID, digits only.</summary>
        public const string PlayGamesAppId = PlaceholderAppId;

        /// <summary>True once a real project ID is in place.</summary>
        public static bool IsConfigured
        {
            get
            {
                string id = PlayGamesAppId;
                if (string.IsNullOrEmpty(id)) return false;
                if (id == PlaceholderAppId) return false;
                foreach (char c in id)
                    if (c < '0' || c > '9') return false;
                return id.Length >= 6;
            }
        }
    }
}
