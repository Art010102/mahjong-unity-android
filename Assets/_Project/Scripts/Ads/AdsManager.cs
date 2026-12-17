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
    /// Overlap is impossible by construction, not by estimate: the
    /// Java side keeps the native AdView invisible until this class
    /// confirms, through confirmReserve, that the reserved strip is
    /// at least the real AdSize height. The estimate below only
    /// sizes the placeholder before the real height is known.
    /// While a popup is open the native banner is suppressed (but
    /// the reservation stays, so nothing jumps), because a native
    /// view always draws above the Unity canvas and would otherwise
    /// take taps meant for the popup dim.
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
        private bool _suppressed;
        private bool _nativeLoaded;
        private bool _privacyRequired;
        private float _bannerHeightPixels;
        private float _pollTimer;
        private float _rotateTimer;
        private int _promoIndex;
        private string _language;
        private Vector2Int _lastScreen;
        private Rect _lastSafeArea;
        private float _refreshDueAt = -1f;
#if UNITY_ANDROID && !UNITY_EDITOR
        private int _confirmedGeneration = -1;
        // Native banner confirmation state, read only by the
        // Android bridge poll. Guarded so the editor compile
        // does not flag write-only fields.
        private int _confirmedHeightPx;
        private int _awaitGeneration = -1;
        private float _awaitUntil;
#endif
        private bool _bridgeStarted;

        private static readonly string[] PromoKeys =
            { "ad_promo1", "ad_promo2", "ad_promo3" };

        public void Init(RectTransform layer)
        {
            Instance = this;
            _layer = layer;
            _bannerHeightPixels = EstimateBannerHeightPixels();
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            _lastSafeArea = Screen.safeArea;
            BuildPlaceholder();
            RefreshTexts();
            ApplyPlaceholderLayout();
            _placeholder.gameObject.SetActive(false);
        }

        public void SetBannerVisible(bool visible)
        {
            _visible = visible;
            _suppressed = false;
            RefreshPlaceholderActive();
            if (visible) StartBridgeIfNeeded();
            CallBridgeSetVisible(visible);
            CallBridgeSetSuppressed(false);
        }

        /// <summary>
        /// Hides the native banner while a popup is open, keeping
        /// the reserved strip so the layout does not jump.
        /// </summary>
        public void SetBannerSuppressed(bool suppressed)
        {
            if (_suppressed == suppressed) return;
            _suppressed = suppressed;
            RefreshPlaceholderActive();
            CallBridgeSetSuppressed(suppressed);
        }

        private void RefreshPlaceholderActive()
        {
            if (_placeholder != null)
                _placeholder.gameObject.SetActive(
                    _visible && !_nativeLoaded && !_suppressed);
        }

        private void OnApplicationPause(bool paused)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_bridgeStarted) return;
            try
            {
                using (var bridge = new AndroidJavaClass(
                    "com.artemiev.mahjong.ads.MahjongAds"))
                {
                    bridge.CallStatic(paused ? "pauseBanner" : "resumeBanner");
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Mahjong ads: pause/resume failed: " + error.Message);
            }
#endif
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
            bool safeChanged = Screen.safeArea != _lastSafeArea;
            if (screenChanged || safeChanged)
            {
                _lastScreen = new Vector2Int(Screen.width, Screen.height);
                _lastSafeArea = Screen.safeArea;
                if (screenChanged)
                    _bannerHeightPixels = EstimateBannerHeightPixels();
#if UNITY_ANDROID && !UNITY_EDITOR
                _confirmedHeightPx = 0;
#endif
                // Rotation settles over a few frames and the safe
                // area can lag the size. Recreate the native banner
                // once, with the final insets, instead of thrashing
                // AdView creation on every intermediate value. The
                // placeholder follows the safe area every frame.
                _refreshDueAt = Time.realtimeSinceStartup + 0.35f;
                // The old native banner has the old size and
                // margins. Hide it until the recreated banner is
                // reserved and confirmed; the poll restores the
                // popup suppression state after confirmation.
                CallBridgeSetSuppressed(true);
            }
            if (_refreshDueAt > 0f &&
                Time.realtimeSinceStartup >= _refreshDueAt)
            {
                _refreshDueAt = -1f;
                CallBridgeRefresh();
                // Wait for the recreated banner (new generation)
                // before confirming or unsuppressing, so the old
                // banner with stale margins cannot flash back. The
                // timeout covers refresh before ads initialize.
#if UNITY_ANDROID && !UNITY_EDITOR
                _awaitGeneration = _confirmedGeneration;
                _awaitUntil = Time.realtimeSinceStartup + 2f;
#endif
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
            if (_placeholder == null || Screen.width <= 0 || Screen.height <= 0)
                return;
            Rect safe = Screen.safeArea;
            var anchorMin = new Vector2(safe.xMin / Screen.width,
                safe.yMin / Screen.height);
            var anchorMax = new Vector2(safe.xMax / Screen.width,
                (safe.yMin + _bannerHeightPixels) / Screen.height);
            if (_placeholder.anchorMin != anchorMin ||
                _placeholder.anchorMax != anchorMax)
            {
                _placeholder.anchorMin = anchorMin;
                _placeholder.anchorMax = anchorMax;
                _placeholder.offsetMin = Vector2.zero;
                _placeholder.offsetMax = Vector2.zero;
            }

            // Placeholder text sized in dp, so it stays readable in
            // landscape and on tablets where canvas units shrink.
            if (_layer != null && _promo != null)
            {
                float unitsPerDp = Density() * _layer.rect.width / Screen.width;
                float stripUnits = _bannerHeightPixels / Screen.height *
                                   _layer.rect.height;
                int promoSize = Mathf.RoundToInt(Mathf.Clamp(
                    15f * unitsPerDp, 24f, Mathf.Max(24f, stripUnits * 0.44f)));
                int sideSize = Mathf.RoundToInt(Mathf.Clamp(
                    10f * unitsPerDp, 18f, Mathf.Max(18f, stripUnits * 0.32f)));
                if (_promo.fontSize != promoSize)
                {
                    _promo.fontSize = promoSize;
                    _promo.resizeTextMaxSize = promoSize;
                    _promo.resizeTextMinSize =
                        Mathf.Max(16, Mathf.RoundToInt(promoSize * 0.52f));
                }
                if (_adLabel.fontSize != sideSize)
                {
                    _adLabel.fontSize = sideSize;
                    _adLabel.resizeTextMaxSize = sideSize;
                    _testLabel.fontSize = sideSize;
                    _testLabel.resizeTextMaxSize = sideSize;
                }
            }
        }

        private static float Density()
        {
#if UNITY_EDITOR
            // Simulate a typical phone so the Play view strip matches
            // the device instead of the desktop monitor dpi.
            return 2.625f;
#else
            return Screen.dpi > 0f ? Screen.dpi / 160f : 2.625f;
#endif
        }

        private static float EstimateBannerHeightPixels()
        {
            // Large anchored adaptive banners grow with width, up to
            // 150 dp. This estimate only sizes the placeholder; the
            // native banner cannot appear until the real height is
            // reserved and confirmed, so an underestimate can never
            // cover content. Mirrored in tools/check_screens.py.
            float safeWidthDp = Screen.safeArea.width / Density();
            float heightDp;
            if (Screen.height >= Screen.width)
                heightDp = safeWidthDp <= 500f ? 64f
                    : Mathf.Min(120f, 64f + (safeWidthDp - 500f) * 0.15f);
            else
                heightDp = safeWidthDp <= 700f ? 50f
                    : Mathf.Min(80f, 50f + (safeWidthDp - 700f) * 0.06f);
            return heightDp * Density();
        }

        private int WidthDp()
        {
            return Mathf.Max(320,
                Mathf.RoundToInt(Screen.safeArea.width / Density()));
        }

        private int LeftInsetPixels()
        {
            return Mathf.RoundToInt(Screen.safeArea.xMin);
        }

        private int RightInsetPixels()
        {
            return Mathf.RoundToInt(Screen.width - Screen.safeArea.xMax);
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
                        AdsConfig.BannerAdUnitId, WidthDp(),
                        LeftInsetPixels(), RightInsetPixels(),
                        BottomInsetPixels());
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

        private void CallBridgeSetSuppressed(bool suppressed)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_bridgeStarted) return;
            try
            {
                using (var bridge = new AndroidJavaClass(
                    "com.artemiev.mahjong.ads.MahjongAds"))
                {
                    bridge.CallStatic("setBannerSuppressed", suppressed);
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Mahjong ads: set suppressed failed: " + error.Message);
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
                        WidthDp(), LeftInsetPixels(), RightInsetPixels(),
                        BottomInsetPixels());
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
                    int generation =
                        bridge.CallStatic<int>("getBannerGeneration");
                    bool awaitingRecreate = _awaitGeneration >= 0 &&
                        generation == _awaitGeneration &&
                        Time.realtimeSinceStartup < _awaitUntil;
                    if (!awaitingRecreate) _awaitGeneration = -1;
                    if (heightPx > 0 && _refreshDueAt < 0f &&
                        !awaitingRecreate)
                    {
                        // Reserve first, confirm second: only after
                        // SafeAreaFitter can lift content above the
                        // real height may the native banner appear.
                        // Generation tells a recreated banner from
                        // the previous one, so confirmation repeats
                        // after rotation or late consent init.
                        _bannerHeightPixels = heightPx;
                        if (_confirmedHeightPx != heightPx ||
                            _confirmedGeneration != generation)
                        {
                            _confirmedHeightPx = heightPx;
                            _confirmedGeneration = generation;
                            bridge.CallStatic("confirmReserve", heightPx);
                            bridge.CallStatic("setBannerSuppressed", _suppressed);
                        }
                    }
                }
                RefreshPlaceholderActive();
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
