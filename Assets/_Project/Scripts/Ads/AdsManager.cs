using Mahjong.Core;
using Mahjong.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Mahjong.Ads
{
    /// <summary>
    /// Anchored adaptive banner at the bottom of the screen.
    ///
    /// On Android the real AdMob banner is created by the thin Java
    /// bridge in Assets/Plugins/Android/MahjongAds.androidlib, after
    /// the UMP consent flow allows ad requests. In the editor, and on
    /// Android while no ad is loaded, a local placeholder with our
    /// own rotating creatives occupies exactly the reserved strip,
    /// so the layout Sasha sees in Play matches the device layout.
    ///
    /// The strip height is reserved through ReservedBottomPixels:
    /// SafeAreaFitter lifts every screen above it, so the banner
    /// never covers tiles or buttons. The loading screen hides the
    /// banner and the reservation with it.
    ///
    /// Advertising ID note: this code never reads, stores or sends
    /// the Advertising ID. The Google Mobile Ads SDK uses it inside
    /// itself under the AD_ID permission. The anonymous User ID in
    /// SaveData is a separate local value for support and is never
    /// linked to the Advertising ID.
    /// </summary>
    public sealed class AdsManager : MonoBehaviour
    {
        public static AdsManager Instance { get; private set; }

        /// <summary>Pixels reserved at the bottom for the banner.</summary>
        public static float ReservedBottomPixels
        {
            get { return Instance != null && Instance._visible
                ? Instance._bannerHeightPixels : 0f; }
        }

        /// <summary>True when UMP requires a privacy options entry.</summary>
        public static bool PrivacyOptionsRequired
        {
            get { return Instance != null && Instance._privacyRequired; }
        }

        private RectTransform _layer;
        private RectTransform _placeholder;
        private Text _adLabel;
        private Text _promo;
        private Text _testLabel;
        private bool _visible;
        private bool _nativeLoaded;
        private bool _privacyRequired;
        private float _bannerHeightPixels;
        private float _pollTimer;
        private float _rotateTimer;
        private int _promoIndex;
        private string _language;
        private Vector2Int _lastScreen;
        private bool _bridgeStarted;

        private static readonly string[] PromoKeys =
            { "ad_promo1", "ad_promo2", "ad_promo3" };

        public void Init(RectTransform layer)
        {
            Instance = this;
            _layer = layer;
            _bannerHeightPixels = EstimateBannerHeightPixels();
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            BuildPlaceholder();
            RefreshTexts();
            ApplyPlaceholderLayout();
            _placeholder.gameObject.SetActive(false);
        }

        public void SetBannerVisible(bool visible)
        {
            _visible = visible;
            if (_placeholder != null)
                _placeholder.gameObject.SetActive(visible && !_nativeLoaded);
            if (visible) StartBridgeIfNeeded();
            CallBridgeSetVisible(visible);
        }

        /// <summary>
        /// Opens the UMP privacy options form on Android. Returns
        /// false in the editor, where there is no form to show.
        /// </summary>
        public bool ShowPrivacyOptions()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var bridge = new AndroidJavaClass(
                    "com.artemiev.mahjong.ads.MahjongAds"))
                using (AndroidJavaObject activity = CurrentActivity())
                {
                    if (activity == null) return false;
                    bridge.CallStatic("showPrivacyOptions", activity);
                    return true;
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Mahjong ads: privacy options failed: " + error.Message);
                return false;
            }
#else
            return false;
#endif
        }

        private void Update()
        {
            if (_placeholder == null) return;

            if (_language != Loc.Current) RefreshTexts();

            _rotateTimer += Time.unscaledDeltaTime;
            if (_rotateTimer > 6f)
            {
                _rotateTimer = 0f;
                _promoIndex = (_promoIndex + 1) % PromoKeys.Length;
                _promo.text = Loc.T(PromoKeys[_promoIndex]);
            }

            bool screenChanged = Screen.width != _lastScreen.x ||
                                 Screen.height != _lastScreen.y;
            if (screenChanged)
            {
                _lastScreen = new Vector2Int(Screen.width, Screen.height);
                _bannerHeightPixels = EstimateBannerHeightPixels();
                CallBridgeRefresh();
            }

            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer > 0.25f)
            {
                _pollTimer = 0f;
                PollBridge();
            }

            ApplyPlaceholderLayout();
        }

        private void BuildPlaceholder()
        {
            _placeholder = UiKit.Rect(_layer, "BannerPlaceholder",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                Vector2.zero, Vector2.zero);
            var background = _placeholder.gameObject.AddComponent<Image>();
            background.sprite = UiKit.Rounded;
            background.type = Image.Type.Sliced;
            background.color = new Color(0.07f, 0.30f, 0.28f, 0.96f);
            background.raycastTarget = true;

            RectTransform line = UiKit.Rect(_placeholder, "GoldLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -4f), Vector2.zero);
            var lineImage = line.gameObject.AddComponent<Image>();
            lineImage.color = UiKit.Gold;
            lineImage.raycastTarget = false;

            _adLabel = UiKit.Label(_placeholder, "AdLabel", "", 26,
                UiKit.Gold, TextAnchor.MiddleLeft);
            _adLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _adLabel.rectTransform.anchorMax = new Vector2(0.24f, 1f);
            _adLabel.rectTransform.offsetMin = new Vector2(28f, 0f);
            _adLabel.rectTransform.offsetMax = Vector2.zero;

            _promo = UiKit.Label(_placeholder, "Promo", "", 38,
                UiKit.Cream, TextAnchor.MiddleCenter);
            _promo.rectTransform.anchorMin = new Vector2(0.20f, 0f);
            _promo.rectTransform.anchorMax = new Vector2(0.80f, 1f);
            _promo.rectTransform.offsetMin = Vector2.zero;
            _promo.rectTransform.offsetMax = Vector2.zero;

            _testLabel = UiKit.Label(_placeholder, "TestLabel", "", 26,
                new Color(1f, 0.97f, 0.90f, 0.75f), TextAnchor.MiddleRight, false);
            _testLabel.rectTransform.anchorMin = new Vector2(0.76f, 0f);
            _testLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _testLabel.rectTransform.offsetMin = Vector2.zero;
            _testLabel.rectTransform.offsetMax = new Vector2(-28f, 0f);
        }

        private void RefreshTexts()
        {
            _language = Loc.Current;
            if (_adLabel == null) return;
            _adLabel.text = Loc.T("ad_label");
            _promo.text = Loc.T(PromoKeys[_promoIndex]);
            _testLabel.text = AdsConfig.UseTestAds ? Loc.T("ad_test") : "";
        }

        private void ApplyPlaceholderLayout()
        {
            if (_placeholder == null || Screen.height <= 0) return;
            float safeBottom = Screen.safeArea.yMin / Screen.height;
            float height = _bannerHeightPixels / Screen.height;
            _placeholder.anchorMin = new Vector2(0f, safeBottom);
            _placeholder.anchorMax = new Vector2(1f, safeBottom + height);
            _placeholder.offsetMin = Vector2.zero;
            _placeholder.offsetMax = Vector2.zero;
        }

        private static float Density()
        {
            return Screen.dpi > 0f ? Screen.dpi / 160f : 2.625f;
        }

        private static float EstimateBannerHeightPixels()
        {
            // Large anchored adaptive banners are 50 to 150 dp tall.
            // 64 dp portrait and 50 dp landscape is a close estimate
            // until the Android bridge reports the exact AdSize.
            float heightDp = Screen.height >= Screen.width ? 64f : 50f;
            return heightDp * Density();
        }

        private int WidthDp()
        {
            return Mathf.Max(320, Mathf.RoundToInt(Screen.width / Density()));
        }

        private int BottomInsetPixels()
        {
            return Mathf.RoundToInt(Screen.safeArea.yMin);
        }

        // ---------- Android bridge ----------

        private void StartBridgeIfNeeded()
        {
            if (_bridgeStarted) return;
            _bridgeStarted = true;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var bridge = new AndroidJavaClass(
                    "com.artemiev.mahjong.ads.MahjongAds"))
                using (AndroidJavaObject activity = CurrentActivity())
                {
                    if (activity == null) return;
                    bridge.CallStatic("initialize", activity,
                        AdsConfig.BannerAdUnitId, WidthDp(), BottomInsetPixels());
                    bridge.CallStatic("setBannerVisible", _visible);
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Mahjong ads: bridge start failed: " + error.Message);
            }
#endif
        }

        private void CallBridgeSetVisible(bool visible)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_bridgeStarted) return;
            try
            {
                using (var bridge = new AndroidJavaClass(
                    "com.artemiev.mahjong.ads.MahjongAds"))
                {
                    bridge.CallStatic("setBannerVisible", visible);
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Mahjong ads: set visible failed: " + error.Message);
            }
#endif
        }

        private void CallBridgeRefresh()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_bridgeStarted) return;
            try
            {
                using (var bridge = new AndroidJavaClass(
                    "com.artemiev.mahjong.ads.MahjongAds"))
                using (AndroidJavaObject activity = CurrentActivity())
                {
                    if (activity == null) return;
                    bridge.CallStatic("refreshBanner", activity,
                        WidthDp(), BottomInsetPixels());
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Mahjong ads: refresh failed: " + error.Message);
            }
#endif
        }

        private void PollBridge()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_bridgeStarted) return;
            try
            {
                using (var bridge = new AndroidJavaClass(
                    "com.artemiev.mahjong.ads.MahjongAds"))
                {
                    _nativeLoaded = bridge.CallStatic<bool>("isBannerLoaded");
                    _privacyRequired =
                        bridge.CallStatic<bool>("isPrivacyOptionsRequired");
                    int heightPx = bridge.CallStatic<int>("getBannerHeightPx");
                    if (heightPx > 0) _bannerHeightPixels = heightPx;
                }
                if (_placeholder != null)
                    _placeholder.gameObject.SetActive(_visible && !_nativeLoaded);
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Mahjong ads: poll failed: " + error.Message);
            }
#else
            _nativeLoaded = false;
            _privacyRequired = true;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject CurrentActivity()
        {
            using (var unityPlayer = new AndroidJavaClass(
                "com.unity3d.player.UnityPlayer"))
            {
                return unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            }
        }
#endif
    }
}
