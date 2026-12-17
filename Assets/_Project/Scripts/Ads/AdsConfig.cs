namespace Mahjong.Ads
{
    /// <summary>
    /// The single place for AdMob identifiers.
    ///
    /// Right now these are Google's official TEST identifiers for
    /// Android. Test ads earn no money. Before publishing, create the
    /// app and an anchored adaptive banner unit in your own AdMob
    /// account and replace the two values below with your real App ID
    /// and banner ad unit ID, then set UseTestAds to false. The editor
    /// setup copies AndroidAppId into the Android manifest on the
    /// next project open, so this file is the only edit needed.
    /// </summary>
    public static class AdsConfig
    {
        /// <summary>True while Google test identifiers are in use.</summary>
        public const bool UseTestAds = true;

        /// <summary>
        /// AdMob App ID for Android. Currently Google's sample test
        /// App ID ca-app-pub-3940256099942544~3347511713.
        /// </summary>
        public const string AndroidAppId =
            "ca-app-pub-3940256099942544~3347511713";

        /// <summary>
        /// Anchored adaptive banner ad unit for Android. Currently
        /// Google's test unit ca-app-pub-3940256099942544/9214589741.
        /// </summary>
        public const string BannerAdUnitId =
            "ca-app-pub-3940256099942544/9214589741";
    }
}
