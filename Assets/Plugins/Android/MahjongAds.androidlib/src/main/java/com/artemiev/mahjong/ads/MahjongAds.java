package com.artemiev.mahjong.ads;

import android.app.Activity;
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
    private static int bottomInsetPx;
    private static boolean bannerVisible;
    private static boolean consentFlowStarted;
    private static boolean adsInitialized;
    private static volatile boolean bannerLoaded;
    private static volatile boolean privacyOptionsRequired;
    private static volatile int bannerHeightPx;
    private static AdView adView;
    private static ConsentInformation consentInformation;

    private MahjongAds() {
    }

    public static synchronized void initialize(
            Activity hostActivity, String bannerAdUnitId,
            int bannerWidthDp, int safeBottomInsetPx) {
        activity = hostActivity;
        adUnitId = bannerAdUnitId;
        widthDp = bannerWidthDp;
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
        if (activity == null) {
            return;
        }
        activity.runOnUiThread(() -> {
            if (adView != null) {
                adView.setVisibility(visible ? View.VISIBLE : View.GONE);
            }
        });
    }

    public static synchronized void refreshBanner(
            Activity hostActivity, int bannerWidthDp, int safeBottomInsetPx) {
        activity = hostActivity;
        widthDp = bannerWidthDp;
        bottomInsetPx = safeBottomInsetPx;
        if (adsInitialized) {
            activity.runOnUiThread(MahjongAds::createBanner);
        }
    }

    public static void showPrivacyOptions(Activity hostActivity) {
        activity = hostActivity;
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

    public static boolean isBannerLoaded() {
        return bannerLoaded;
    }

    public static boolean isPrivacyOptionsRequired() {
        return privacyOptionsRequired;
    }

    public static int getBannerHeightPx() {
        return bannerHeightPx;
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
        if (adsInitialized || activity == null) {
            return;
        }
        adsInitialized = true;
        MobileAds.initialize(activity,
                initializationStatus ->
                        activity.runOnUiThread(MahjongAds::createBanner));
    }

    private static void createBanner() {
        if (activity == null || adUnitId == null) {
            return;
        }
        ViewGroup content =
                activity.findViewById(android.R.id.content);
        if (content == null) {
            return;
        }
        if (adView != null) {
            content.removeView(adView);
            adView.destroy();
            adView = null;
            bannerLoaded = false;
        }

        AdSize adSize =
                AdSize.getLargeAnchoredAdaptiveBannerAdSize(activity, widthDp);
        float density = activity.getResources().getDisplayMetrics().density;
        bannerHeightPx = Math.round(adSize.getHeight() * density);

        adView = new AdView(activity);
        adView.setAdUnitId(adUnitId);
        adView.setAdSize(adSize);
        adView.setAdListener(new AdListener() {
            @Override
            public void onAdLoaded() {
                bannerLoaded = true;
            }

            @Override
            public void onAdFailedToLoad(LoadAdError loadAdError) {
                bannerLoaded = false;
            }
        });

        FrameLayout.LayoutParams params = new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT);
        params.gravity = Gravity.BOTTOM | Gravity.CENTER_HORIZONTAL;
        params.bottomMargin = bottomInsetPx;
        adView.setLayoutParams(params);
        adView.setVisibility(bannerVisible ? View.VISIBLE : View.GONE);
        content.addView(adView);
        adView.loadAd(new AdRequest.Builder().build());
    }
}
