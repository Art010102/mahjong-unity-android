package com.artemiev.mahjong.playgames;

import android.app.Activity;
import android.util.Log;

import com.google.android.gms.games.AuthenticationResult;
import com.google.android.gms.games.GamesSignInClient;
import com.google.android.gms.games.PlayGames;
import com.google.android.gms.games.PlayGamesSdk;
import com.google.android.gms.games.Player;
import com.google.android.gms.games.SnapshotsClient;
import com.google.android.gms.games.snapshot.Snapshot;
import com.google.android.gms.games.snapshot.SnapshotContents;
import com.google.android.gms.games.snapshot.SnapshotMetadataChange;

import java.nio.charset.StandardCharsets;

/**
 * Thin Java bridge to Google Play Games Services v2
 * (play-services-games-v2). Unity C# talks to the static methods
 * below through AndroidJavaClass and polls state, the same pattern
 * as the AdMob bridge. No Unity plugin, no binary files.
 *
 * Sign in: PlayGamesSdk.initialize triggers the automatic platform
 * authentication at launch. We then read isAuthenticated and, if it
 * failed, call signIn exactly once automatically. After that only
 * the in game button retries, so the player is never spammed with
 * prompts. There is no sign out in v2, account management lives in
 * the OS settings.
 *
 * Saved Games: one snapshot named mahjong_progress holds the JSON
 * progress. A sync cycle opens it with RESOLUTION_POLICY_MANUAL,
 * hands the cloud data (and the conflicting data, when a conflict
 * exists) to C#, C# merges local plus cloud without losses and
 * calls commitMerged, which either commits the open snapshot or
 * resolves the conflict with the merged contents. Saves live in
 * the player's Google account, the developer runs no servers.
 */
public final class MahjongPlayGames {
    private static final String TAG = "MahjongPlayGames";
    private static final String SNAPSHOT_NAME = "mahjong_progress";

    // Auth states polled from C#.
    public static final int AUTH_UNAVAILABLE = 0;
    public static final int AUTH_CHECKING = 1;
    public static final int AUTH_SIGNED_OUT = 2;
    public static final int AUTH_SIGNING_IN = 3;
    public static final int AUTH_SIGNED_IN = 4;
    public static final int AUTH_ERROR = 5;

    // Snapshot sync states polled from C#.
    public static final int SYNC_IDLE = 0;
    public static final int SYNC_LOADING = 1;
    public static final int SYNC_READY_TO_MERGE = 2;
    public static final int SYNC_COMMITTING = 3;
    public static final int SYNC_DONE = 4;
    public static final int SYNC_ERROR = 5;

    private static volatile int authState = AUTH_UNAVAILABLE;
    private static volatile int syncState = SYNC_IDLE;
    private static volatile String playerName = "";
    private static volatile String playerId = "";
    private static volatile String lastError = "";
    private static volatile String cloudData = "";
    private static volatile String conflictingData = "";
    private static volatile boolean hasConflict = false;
    private static boolean initialized = false;
    private static boolean autoSignInTried = false;

    private static Snapshot openSnapshot = null;
    private static SnapshotsClient.SnapshotConflict pendingConflict = null;

    private MahjongPlayGames() {
    }

    /** Initializes the SDK and starts automatic sign in. */
    public static synchronized void initialize(Activity activity) {
        if (activity == null || initialized) return;
        initialized = true;
        try {
            PlayGamesSdk.initialize(activity.getApplicationContext());
        } catch (Exception error) {
            authState = AUTH_ERROR;
            lastError = String.valueOf(error.getMessage());
            Log.w(TAG, "PlayGamesSdk.initialize failed", error);
            return;
        }
        checkAuthenticated(activity, true);
    }

    /** Manual sign in from the in game button. */
    public static void signIn(Activity activity) {
        if (activity == null) return;
        if (!initialized) {
            initialize(activity);
            return;
        }
        if (authState == AUTH_SIGNING_IN || authState == AUTH_SIGNED_IN) return;
        doSignIn(activity);
    }

    private static void checkAuthenticated(final Activity activity,
                                           final boolean automatic) {
        authState = AUTH_CHECKING;
        try {
            GamesSignInClient client = PlayGames.getGamesSignInClient(activity);
            client.isAuthenticated().addOnCompleteListener(task -> {
                boolean authenticated = task.isSuccessful()
                        && task.getResult() != null
                        && task.getResult().isAuthenticated();
                if (authenticated) {
                    onSignedIn(activity);
                } else if (automatic && !autoSignInTried) {
                    // One automatic attempt, then only the button.
                    autoSignInTried = true;
                    doSignIn(activity);
                } else {
                    authState = AUTH_SIGNED_OUT;
                }
            });
        } catch (Exception error) {
            authState = AUTH_ERROR;
            lastError = String.valueOf(error.getMessage());
            Log.w(TAG, "isAuthenticated failed", error);
        }
    }

    private static void doSignIn(final Activity activity) {
        authState = AUTH_SIGNING_IN;
        try {
            GamesSignInClient client = PlayGames.getGamesSignInClient(activity);
            client.signIn().addOnCompleteListener(task -> {
                AuthenticationResult result = task.isSuccessful()
                        ? task.getResult() : null;
                if (result != null && result.isAuthenticated()) {
                    onSignedIn(activity);
                } else {
                    authState = AUTH_SIGNED_OUT;
                    if (task.getException() != null) {
                        lastError = String.valueOf(
                                task.getException().getMessage());
                        Log.w(TAG, "signIn failed", task.getException());
                    }
                }
            });
        } catch (Exception error) {
            authState = AUTH_ERROR;
            lastError = String.valueOf(error.getMessage());
            Log.w(TAG, "signIn threw", error);
        }
    }

    private static void onSignedIn(Activity activity) {
        authState = AUTH_SIGNED_IN;
        try {
            PlayGames.getPlayersClient(activity).getCurrentPlayer()
                    .addOnCompleteListener(task -> {
                        if (task.isSuccessful() && task.getResult() != null) {
                            Player player = task.getResult();
                            playerName = player.getDisplayName() == null
                                    ? "" : player.getDisplayName();
                            playerId = player.getPlayerId() == null
                                    ? "" : player.getPlayerId();
                        }
                    });
        } catch (Exception error) {
            Log.w(TAG, "getCurrentPlayer failed", error);
        }
    }

    /**
     * Starts one sync cycle: opens the snapshot with manual
     * conflict resolution and exposes its data to C# for merging.
     */
    public static synchronized void beginSync(Activity activity) {
        if (activity == null || authState != AUTH_SIGNED_IN) return;
        if (syncState == SYNC_LOADING || syncState == SYNC_COMMITTING
                || syncState == SYNC_READY_TO_MERGE) return;
        syncState = SYNC_LOADING;
        cloudData = "";
        conflictingData = "";
        hasConflict = false;
        openSnapshot = null;
        pendingConflict = null;
        try {
            SnapshotsClient client = PlayGames.getSnapshotsClient(activity);
            client.open(SNAPSHOT_NAME, true,
                    SnapshotsClient.RESOLUTION_POLICY_MANUAL)
                    .addOnCompleteListener(task -> {
                        if (!task.isSuccessful() || task.getResult() == null) {
                            syncState = SYNC_ERROR;
                            if (task.getException() != null) {
                                lastError = String.valueOf(
                                        task.getException().getMessage());
                                Log.w(TAG, "snapshot open failed",
                                        task.getException());
                            }
                            return;
                        }
                        SnapshotsClient.DataOrConflict<Snapshot> result =
                                task.getResult();
                        try {
                            if (result.isConflict()) {
                                pendingConflict = result.getConflict();
                                hasConflict = true;
                                cloudData = readSnapshot(
                                        pendingConflict.getSnapshot());
                                conflictingData = readSnapshot(
                                        pendingConflict.getConflictingSnapshot());
                            } else {
                                openSnapshot = result.getData();
                                cloudData = readSnapshot(openSnapshot);
                            }
                            syncState = SYNC_READY_TO_MERGE;
                        } catch (Exception error) {
                            syncState = SYNC_ERROR;
                            lastError = String.valueOf(error.getMessage());
                            Log.w(TAG, "snapshot read failed", error);
                        }
                    });
        } catch (Exception error) {
            syncState = SYNC_ERROR;
            lastError = String.valueOf(error.getMessage());
            Log.w(TAG, "beginSync threw", error);
        }
    }

    private static String readSnapshot(Snapshot snapshot) throws Exception {
        if (snapshot == null) return "";
        byte[] bytes = snapshot.getSnapshotContents().readFully();
        if (bytes == null || bytes.length == 0) return "";
        return new String(bytes, StandardCharsets.UTF_8);
    }

    /**
     * Commits the merged JSON from C#: resolves the pending
     * conflict with merged contents, or writes and closes the open
     * snapshot. Offline, Play Games caches locally and syncs later.
     */
    public static synchronized void commitMerged(Activity activity,
                                                 String mergedData,
                                                 long progressValue) {
        if (activity == null || syncState != SYNC_READY_TO_MERGE) return;
        syncState = SYNC_COMMITTING;
        byte[] bytes = (mergedData == null ? "" : mergedData)
                .getBytes(StandardCharsets.UTF_8);
        SnapshotMetadataChange change = new SnapshotMetadataChange.Builder()
                .setDescription("Mahjong: Garten der Steine progress")
                .setProgressValue(progressValue)
                .build();
        try {
            SnapshotsClient client = PlayGames.getSnapshotsClient(activity);
            if (pendingConflict != null) {
                SnapshotContents contents =
                        pendingConflict.getResolutionSnapshotContents();
                contents.writeBytes(bytes);
                String conflictId = pendingConflict.getConflictId();
                String snapshotId = pendingConflict.getSnapshot()
                        .getMetadata().getSnapshotId();
                pendingConflict = null;
                client.resolveConflict(conflictId, snapshotId, change, contents)
                        .addOnCompleteListener(task -> {
                            if (task.isSuccessful()
                                    && task.getResult() != null
                                    && !task.getResult().isConflict()) {
                                // Resolved and reopened: close it clean.
                                Snapshot snapshot = task.getResult().getData();
                                if (snapshot != null) {
                                    client.discardAndClose(snapshot);
                                }
                                syncState = SYNC_DONE;
                            } else if (task.isSuccessful()
                                    && task.getResult() != null
                                    && task.getResult().isConflict()) {
                                // Another conflict raced us. C# starts
                                // a fresh cycle and merges again.
                                syncState = SYNC_ERROR;
                                lastError = "conflict again";
                            } else {
                                syncState = SYNC_ERROR;
                                if (task.getException() != null) {
                                    lastError = String.valueOf(
                                            task.getException().getMessage());
                                    Log.w(TAG, "resolveConflict failed",
                                            task.getException());
                                }
                            }
                        });
            } else if (openSnapshot != null) {
                Snapshot snapshot = openSnapshot;
                openSnapshot = null;
                snapshot.getSnapshotContents().writeBytes(bytes);
                client.commitAndClose(snapshot, change)
                        .addOnCompleteListener(task -> {
                            if (task.isSuccessful()) {
                                syncState = SYNC_DONE;
                            } else {
                                syncState = SYNC_ERROR;
                                if (task.getException() != null) {
                                    lastError = String.valueOf(
                                            task.getException().getMessage());
                                    Log.w(TAG, "commitAndClose failed",
                                            task.getException());
                                }
                            }
                        });
            } else {
                syncState = SYNC_ERROR;
                lastError = "no open snapshot";
            }
        } catch (Exception error) {
            syncState = SYNC_ERROR;
            lastError = String.valueOf(error.getMessage());
            Log.w(TAG, "commitMerged threw", error);
        }
    }

    /** C# acknowledges SYNC_DONE or SYNC_ERROR and returns to idle. */
    public static synchronized void resetSync() {
        if (syncState == SYNC_DONE || syncState == SYNC_ERROR) {
            syncState = SYNC_IDLE;
            cloudData = "";
            conflictingData = "";
            hasConflict = false;
        }
    }

    public static int getAuthState() {
        return authState;
    }

    public static int getSyncState() {
        return syncState;
    }

    public static String getPlayerName() {
        return playerName;
    }

    public static String getPlayerId() {
        return playerId;
    }

    public static String getCloudData() {
        return cloudData;
    }

    public static String getConflictingData() {
        return conflictingData;
    }

    public static boolean getHasConflict() {
        return hasConflict;
    }

    public static String getLastError() {
        return lastError;
    }
}
