package com.artemiev.mahjong.crash;

import android.app.Activity;
import android.util.Log;

import com.google.firebase.FirebaseApp;
import com.google.firebase.FirebaseOptions;
import com.google.firebase.crashlytics.FirebaseCrashlytics;

/**
 * Thin Java bridge to Firebase Crashlytics, initialized manually
 * from the three config values in CrashConfig.cs, so the text
 * repository needs no google-services.json and no Unity plugin.
 * The NDK artifact in Gradle also captures IL2CPP native crashes.
 * Symbol upload for native stacks needs the Crashlytics Gradle
 * plugin in the app module, which Unity generates, so native
 * reports may arrive unsymbolicated until that is added; Java and
 * recorded C# exceptions are readable as they are.
 */
public final class MahjongCrashlytics {
    private static final String TAG = "MahjongCrashlytics";
    private static volatile boolean initialized = false;

    private MahjongCrashlytics() {
    }

    public static synchronized void initialize(Activity activity,
                                               String apiKey,
                                               String appId,
                                               String projectId) {
        if (activity == null || initialized) return;
        try {
            if (FirebaseApp.getApps(activity).isEmpty()) {
                FirebaseOptions options = new FirebaseOptions.Builder()
                        .setApiKey(apiKey)
                        .setApplicationId(appId)
                        .setProjectId(projectId)
                        .build();
                FirebaseApp.initializeApp(
                        activity.getApplicationContext(), options);
            }
            FirebaseCrashlytics.getInstance()
                    .setCrashlyticsCollectionEnabled(true);
            initialized = true;
        } catch (Exception error) {
            Log.w(TAG, "Crashlytics init failed", error);
        }
    }

    public static boolean isInitialized() {
        return initialized;
    }

    public static void setUserId(String userId) {
        if (!initialized) return;
        FirebaseCrashlytics.getInstance().setUserId(userId);
    }

    public static void setCustomKey(String key, String value) {
        if (!initialized) return;
        FirebaseCrashlytics.getInstance().setCustomKey(key, value);
    }

    /** Breadcrumb shown in the Logs tab of the next report. */
    public static void log(String message) {
        if (!initialized) return;
        FirebaseCrashlytics.getInstance().log(message);
    }

    /** Records a Unity C# exception as a non-fatal issue. */
    public static void recordException(String message, String stackTrace) {
        if (!initialized) return;
        Exception error = new Exception(
                message + "\n" + stackTrace);
        FirebaseCrashlytics.getInstance().recordException(error);
    }

    /** Hidden delivery test: five taps on the version stamp. */
    public static void testCrash() {
        if (!initialized) return;
        FirebaseCrashlytics.getInstance().log("hidden test crash");
        throw new RuntimeException(
                "Mahjong hidden test crash, delivery check");
    }
}
