package com.artemiev.mahjong.ads;

import android.app.Activity;
import android.os.Handler;
import android.os.Looper;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;

import com.google.android.gms.ads.AdListener;
import com.google.android.gms.ads.AdRequest;
import com.google.android.gms.ads.AdSize;
import com.google.android.gms.ads.AdView;
import com.google.android.gms.ads.LoadAdError;
import com.google.android.gms.ads.MobileAds;
import com.google.android.ump.ConsentInformation;
import com.google.android.ump.ConsentRequestParameters;
import com.google.android.ump.UserMessagingPlatform;

/**
 * Thin AdMob bridge for the Unity game. Banner only, no
 * interstitial and no rewarded ads.
 *
 * Consent comes first: the UMP flow runs at every launch, and the
 * Google Mobile Ads SDK is initialized only when
 * ConsentInformation.canRequestAds() allows ad requests. Without
 * consent for personalized ads the SDK itself decides what may be
 * served, this code never overrides that.
 *
 * The banner lives in its own strip at the bottom, inside the safe
 * area insets passed from Unity. It becomes visible only when all
 * of these hold: Unity wants it visible, no popup suppresses it, an
 * ad is loaded, and Unity has confirmed through confirmReserve that
 * the layout reserved at least the real banner height. That last
 * condition makes overlap with game content impossible even when
 * the adaptive height differs from the placeholder estimate, and
 * after rotation the recreated banner stays hidden until the new
 * reserve is confirmed.
 *
 * Advertising ID: this code never reads it. The Google Mobile Ads
 * SDK uses it internally under the AD_ID permission declared in
 * the library manifest. Nothing here links it to the game's
 * anonymous local User ID.
 *
 * State is exposed through static getters that the C# side polls,
 * so no UnityPlayer callback dependency is needed.
 */
public final class MahjongAds {

    private static Activity activity;
    private static String adUnitId;
    private static int widthDp = 360;
    private static int leftInsetPx;
    private static int rightInsetPx;
    private static int bottomInsetPx;
    private static boolean bannerVisible;
    private static boolean bannerSuppressed;
    private static boolean consentFlowStarted;
    private static boolean adsInitialized;
    private static volatile boolean bannerLoaded;
    private static volatile boolean privacyOptionsRequired;
    private static volatile int bannerHeightPx;
    private static volatile int bannerGeneration;
    private static int confirmedReservePx;
    private static int retryAttempt;
    private static AdView adView;
    private static ConsentInformation consentInformation;
    private static final Handler mainHandler =
            new Handler(Looper.getMainLooper());

    private static final Runnable retryLoad = () -> {
        if (adView != null && !bannerLoaded) {
            adView.loadAd(new AdRequest.Builder().build());
        }
    };

    private MahjongAds() {
    }

    public static synchronized void initialize(
            Activity hostActivity, String bannerAdUnitId,
            int bannerWidthDp, int safeLeftInsetPx,
            int safeRightInsetPx, int safeBottomInsetPx) {
        activity = hostActivity;
        adUnitId = bannerAdUnitId;
        widthDp = bannerWidthDp;
        leftInsetPx = safeLeftInsetPx;
        rightInsetPx = safeRightInsetPx;
        bottomInsetPx = safeBottomInsetPx;
        if (consentFlowStarted) {
            return;
        }
        consentFlowStarted = true;
        consentInformation =
                UserMessagingPlatform.getConsentInformation(activity);
        ConsentRequestParameters params =
                new ConsentRequestParameters.Builder()
                        .setTagForUnderAgeOfConsent(false)
                        .build();
        consentInformation.requestConsentInfoUpdate(
                activity,
                params,
                () -> {
                    updatePrivacyRequirement();
                    if (!isAlive(activity)) {
                        return;
                    }
                    UserMessagingPlatform.loadAndShowConsentFormIfRequired(
                            activity,
                            formError -> {
                                updatePrivacyRequirement();
                                if (consentInformation.canRequestAds()) {
                                    initializeAds();
                                }
                            });
                },
                requestConsentError -> {
                    updatePrivacyRequirement();
                    if (consentInformation.canRequestAds()) {
                        initializeAds();
                    }
                });
    }

    public static synchronized void setBannerVisible(boolean visible) {
        bannerVisible = visible;
        postUpdateVisibility();
    }

    /** Popup open: hide the native banner, keep the reserved strip. */
    public static synchronized void setBannerSuppressed(boolean suppressed) {
        bannerSuppressed = suppressed;
        postUpdateVisibility();
    }

    /**
     * Unity reserved this many pixels above the safe area bottom.
     * The banner may show only when the reserve covers its height.
     */
    public static synchronized void confirmReserve(int reservedHeightPx) {
        confirmedReservePx = reservedHeightPx;
        postUpdateVisibility();
    }

    public static synchronized void refreshBanner(
            Activity hostActivity, int bannerWidthDp, int safeLeftInsetPx,
            int safeRightInsetPx, int safeBottomInsetPx) {
        activity = hostActivity;
        widthDp = bannerWidthDp;
        leftInsetPx = safeLeftInsetPx;
        rightInsetPx = safeRightInsetPx;
        bottomInsetPx = safeBottomInsetPx;
        if (adsInitialized && isAlive(activity)) {
            activity.runOnUiThread(MahjongAds::createBanner);
        }
    }

    public static void showPrivacyOptions(Activity hostActivity) {
        activity = hostActivity;
        if (consentInformation == null) {
            consentInformation =
                    UserMessagingPlatform.getConsentInformation(activity);
        }
        UserMessagingPlatform.showPrivacyOptionsForm(
                activity,
                formError -> {
                    updatePrivacyRequirement();
                    if (consentInformation != null
                            && consentInformation.canRequestAds()) {
                        initializeAds();
                    }
                });
    }

    public static void pauseBanner() {
        mainHandler.post(() -> {
            if (adView != null) {
                adView.pause();
            }
        });
    }

    public static void resumeBanner() {
        mainHandler.post(() -> {
            if (adView != null) {
                adView.resume();
            }
        });
    }

    public static boolean isBannerLoaded() {
        return bannerLoaded;
    }

    public static boolean isPrivacyOptionsRequired() {
        return privacyOptionsRequired;
    }

    public static int getBannerHeightPx() {
        return bannerHeightPx;
    }

    /** Increments on every banner recreation, so Unity can tell a
     *  fresh banner from the previous one and re-confirm reserve. */
    public static int getBannerGeneration() {
        return bannerGeneration;
    }

    private static boolean isAlive(Activity host) {
        return host != null && !host.isFinishing() && !host.isDestroyed();
    }

    private static void updatePrivacyRequirement() {
        if (consentInformation == null) {
            return;
        }
        privacyOptionsRequired =
                consentInformation.getPrivacyOptionsRequirementStatus()
                        == ConsentInformation.PrivacyOptionsRequirementStatus.REQUIRED;
    }

    private static synchronized void initializeAds() {
        if (adsInitialized || !isAlive(activity)) {
            return;
        }
        adsInitialized = true;
        MobileAds.initialize(activity,
                initializationStatus ->
                        activity.runOnUiThread(MahjongAds::createBanner));
    }

    private static void postUpdateVisibility() {
        mainHandler.post(MahjongAds::updateVisibility);
    }

    /** Runs on the main thread. */
    private static void updateVisibility() {
        if (adView == null) {
            return;
        }
        boolean show = bannerVisible && !bannerSuppressed && bannerLoaded
                && confirmedReservePx >= bannerHeightPx
                && bannerHeightPx > 0;
        // INVISIBLE, not GONE, while suppressed or unconfirmed: the
        // strip keeps its size and an invisible view takes no taps.
        adView.setVisibility(show ? View.VISIBLE
                : bannerVisible ? View.INVISIBLE : View.GONE);
    }

    /** Runs on the main thread. */
    private static void createBanner() {
        if (!isAlive(activity) || adUnitId == null) {
            return;
        }
        ViewGroup content =
                activity.findViewById(android.R.id.content);
        if (content == null) {
            return;
        }
        mainHandler.removeCallbacks(retryLoad);
        if (adView != null) {
            content.removeView(adView);
            adView.destroy();
            adView = null;
        }
        bannerLoaded = false;
        confirmedReservePx = 0;
        bannerGeneration++;
        retryAttempt = 0;

        AdSize adSize =
                AdSize.getLargeAnchoredAdaptiveBannerAdSize(activity, widthDp);
        bannerHeightPx = adSize.getHeightInPixels(activity);

        adView = new AdView(activity);
        adView.setAdUnitId(adUnitId);
        adView.setAdSize(adSize);
        adView.setAdListener(new AdListener() {
            @Override
            public void onAdLoaded() {
                bannerLoaded = true;
                retryAttempt = 0;
                updateVisibility();
            }

            @Override
            public void onAdFailedToLoad(LoadAdError loadAdError) {
                bannerLoaded = false;
                updateVisibility();
                // No fill or no network must not mean no banner for
                // the whole session. Retry with growing delay; the
                // placeholder covers the strip meanwhile.
                long delayMs = Math.min(60000L, 5000L << Math.min(retryAttempt, 4));
                retryAttempt++;
                mainHandler.removeCallbacks(retryLoad);
                mainHandler.postDelayed(retryLoad, delayMs);
            }
        });

        FrameLayout.LayoutParams params = new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT);
        params.gravity = Gravity.BOTTOM | Gravity.CENTER_HORIZONTAL;
        params.leftMargin = leftInsetPx;
        params.rightMargin = rightInsetPx;
        params.bottomMargin = bottomInsetPx;
        adView.setLayoutParams(params);
        adView.setVisibility(View.INVISIBLE);
        content.addView(adView);
        adView.loadAd(new AdRequest.Builder().build());
    }
}
