package com.uxcam.unity;

import android.app.Activity;
import android.app.Application;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.util.Log;
import android.view.SurfaceView;
import android.view.View;
import android.view.ViewGroup;

import androidx.annotation.Keep;

import com.unity3d.player.UnityPlayer;
import com.uxcam.OnVerificationListener;
import com.uxcam.UXCam;
import com.uxcam.UXCamHostGateway;
import com.uxcam.datamodel.UXConfig;
import com.uxcam.screenshot.model.UXCamBlur;
import com.uxcam.screenshot.model.UXCamOccludeAllTextFields;
import com.uxcam.screenshot.model.UXCamOcclusion;
import com.uxcam.screenshot.model.UXCamOverlay;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;
import org.json.JSONTokener;

import java.lang.ref.WeakReference;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashMap;
import java.util.Iterator;
import java.util.List;
import java.util.Map;
import java.util.UUID;

// Calls arrive on the Unity thread, not the UI thread. Start runs on the UI thread, and calls made while it is
// pending queue behind it to keep their order.
@Keep
public final class UXCamUnityBridge {

    private static final String TAG = "UXCamUnity";
    private static final Handler MAIN = new Handler(Looper.getMainLooper());

    private static volatile boolean sStartPending;

    private static final String HOST_STREAM_PRIVACY = "privacy.regions";
    // HostGroupState in the plugin's C#.
    private static final int HOST_GROUP_OMITTED = 0;
    private static final int HOST_GROUP_COMPLETE = 1;

    private static final String HOST_PROVIDER_ID = "unity-" + UUID.randomUUID();
    private static volatile HostRequirementCallback sHostCallback;
    // The view the SDK took as Unity's. It lets go of a view that is gone, and so does this.
    private static volatile WeakReference<View> sHostView = new WeakReference<>(null);
    private static boolean sUnityActivityWatched;
    private static boolean sHostRefusalLogged;

    private static final Object HOST_LOCK = new Object();
    // Guarded by HOST_LOCK: the size in dp of that view, what Unity sent last, and how many times it was sent.
    private static float[] sHostViewSize;
    private static HostSnapshot sHostSnapshot;
    private static long sHostFrameId;

    @Keep
    public interface VerificationCallback {
        void onResult(boolean verified, String error);
    }

    @Keep
    public interface HostRequirementCallback {
        void onRequirement(long revision, boolean textInputRequired);
    }

    @Keep
    public interface PendingUploadsCallback {
        void onResult(int count);
    }

    private UXCamUnityBridge() {
    }

    @Keep
    public static void startWithConfiguration(final Activity activity, final String configJson, final String pluginType,
                                              final String pluginVersion, final VerificationCallback callback) {
        sStartPending = true;
        MAIN.post(new Runnable() {
            @Override
            public void run() {
                try {
                    JSONObject json = new JSONObject(configJson);
                    UXConfig config = buildConfig(json);
                    // Must precede start so the session is attributed to the Unity plugin.
                    UXCam.pluginType(pluginType, pluginVersion);
                    if (callback != null) UXCam.addVerificationListener(new OneShotVerificationListener(callback));
                    UXCam.startWithConfigurationCrossPlatform(activity, config);
                } catch (Throwable t) {
                    Log.e(TAG, "startWithConfiguration failed", t);
                    if (callback != null) callback.onResult(false, String.valueOf(t.getMessage()));
                } finally {
                    sStartPending = false;
                }
            }
        });
    }

    @Keep
    public static void startNewSession() {
        dispatch(new Runnable() { @Override public void run() { UXCam.startNewSession(); } });
    }

    @Keep
    public static void stopSessionAndUploadData() {
        dispatch(new Runnable() { @Override public void run() { UXCam.stopSessionAndUploadData(); } });
    }

    @Keep
    public static void cancelCurrentSession() {
        dispatch(new Runnable() { @Override public void run() { UXCam.cancelCurrentSession(); } });
    }

    @Keep
    public static boolean isRecording() {
        try {
            return UXCam.isRecording();
        } catch (Throwable t) {
            Log.e(TAG, "isRecording failed", t);
            return false;
        }
    }

    @Keep
    public static void pauseScreenRecording() {
        dispatch(new Runnable() { @Override public void run() { UXCam.pauseScreenRecording(); } });
    }

    @Keep
    public static void resumeScreenRecording() {
        dispatch(new Runnable() { @Override public void run() { UXCam.resumeScreenRecording(); } });
    }

    @Keep
    public static void optInOverall() {
        dispatch(new Runnable() { @Override public void run() { UXCam.optInOverall(); } });
    }

    @Keep
    public static void optOutOverall() {
        dispatch(new Runnable() { @Override public void run() { UXCam.optOutOverall(); } });
    }

    @Keep
    public static boolean optInOverallStatus() {
        try {
            return UXCam.optInOverallStatus();
        } catch (Throwable t) {
            Log.e(TAG, "optInOverallStatus failed", t);
            return false;
        }
    }

    @Keep
    public static void optIntoVideoRecording() {
        dispatch(new Runnable() { @Override public void run() { UXCam.optIntoVideoRecording(); } });
    }

    @Keep
    public static void optOutOfVideoRecording() {
        dispatch(new Runnable() { @Override public void run() { UXCam.optOutOfVideoRecording(); } });
    }

    @Keep
    public static boolean optInVideoRecordingStatus() {
        try {
            return UXCam.optInVideoRecordingStatus();
        } catch (Throwable t) {
            Log.e(TAG, "optInVideoRecordingStatus failed", t);
            return false;
        }
    }

    @Keep
    public static void tagScreenName(final String screenName) {
        dispatch(new Runnable() { @Override public void run() { UXCam.tagScreenName(screenName); } });
    }

    @Keep
    public static void addScreenNameToIgnore(final String screenName) {
        dispatch(new Runnable() { @Override public void run() { UXCam.addScreenNameToIgnore(screenName); } });
    }

    @Keep
    public static void removeScreenNameToIgnore(final String screenName) {
        dispatch(new Runnable() { @Override public void run() { UXCam.removeScreenNameToIgnore(screenName); } });
    }

    @Keep
    public static void removeAllScreenNamesToIgnore() {
        dispatch(new Runnable() { @Override public void run() { UXCam.removeAllScreenNamesToIgnore(); } });
    }

    @Keep
    public static void setUserIdentity(final String userIdentity) {
        dispatch(new Runnable() { @Override public void run() { UXCam.setUserIdentity(userIdentity); } });
    }

    @Keep
    public static void setUserProperty(final String key, final String jsonValue) {
        dispatch(new Runnable() {
            @Override
            public void run() {
                Object value = parseScalar(jsonValue);
                if (value instanceof Boolean) UXCam.setUserProperty(key, (boolean) (Boolean) value);
                else if (value instanceof Integer) UXCam.setUserProperty(key, (int) (Integer) value);
                else if (value instanceof Float) UXCam.setUserProperty(key, (float) (Float) value);
                else if (value != null) UXCam.setUserProperty(key, value.toString());
            }
        });
    }

    @Keep
    public static void logEvent(final String eventName, final String propertiesJson) {
        dispatch(new Runnable() {
            @Override
            public void run() {
                Map<String, Object> properties = parseObject(propertiesJson);
                if (properties.isEmpty()) UXCam.logEvent(eventName);
                else UXCam.logEvent(eventName, properties);
            }
        });
    }

    @Keep
    public static void reportExceptionEvent(final String name, final String reason, final String framesJson,
                                            final String propertiesJson) {
        dispatch(new Runnable() {
            @Override
            public void run() {
                UnityException exception = new UnityException(reason.isEmpty() ? name : name + ": " + reason);
                exception.setStackTrace(parseFrames(framesJson));
                Map<String, Object> properties = parseObject(propertiesJson);
                if (properties.isEmpty()) UXCam.reportExceptionEvent(exception);
                else UXCam.reportExceptionEvent(exception, properties);
            }
        });
    }

    @Keep
    public static void setPushNotificationToken(final String token) {
        dispatch(new Runnable() { @Override public void run() { UXCam.setPushNotificationToken(token); } });
    }

    @Keep
    public static String urlForCurrentUser() {
        try {
            return UXCam.urlForCurrentUser();
        } catch (Throwable t) {
            Log.e(TAG, "urlForCurrentUser failed", t);
            return null;
        }
    }

    @Keep
    public static String urlForCurrentSession() {
        try {
            return UXCam.urlForCurrentSession();
        } catch (Throwable t) {
            Log.e(TAG, "urlForCurrentSession failed", t);
            return null;
        }
    }

    @Keep
    public static void pendingUploads(final PendingUploadsCallback callback) {
        try {
            UXCam.pendingUploads(new UXCam.OnPendingUploadsCallback() {
                @Override public void onResult(int count) { callback.onResult(count); }
            });
        } catch (Throwable t) {
            Log.e(TAG, "pendingUploads failed", t);
            callback.onResult(0);
        }
    }

    @Keep
    public static void deletePendingUploads() {
        dispatch(new Runnable() { @Override public void run() { UXCam.deletePendingUploads(); } });
    }

    @Keep
    public static void occludeSensitiveScreen(final boolean hide, final boolean hideGestures) {
        dispatch(new Runnable() { @Override public void run() { UXCam.occludeSensitiveScreen(hide, hideGestures); } });
    }

    @Keep
    public static void occludeAllTextFields(final boolean occlude) {
        dispatch(new Runnable() { @Override public void run() { UXCam.occludeAllTextFields(occlude); } });
    }

    @Keep
    public static void applyOcclusion(final String occlusionJson) {
        dispatch(new Runnable() {
            @Override
            public void run() {
                UXCamOcclusion occlusion = buildOcclusion(parseJsonObject(occlusionJson));
                if (occlusion != null) UXCam.applyOcclusion(occlusion);
            }
        });
    }

    @Keep
    public static void removeOcclusion(final String occlusionJson) {
        dispatch(new Runnable() {
            @Override
            public void run() {
                // The SDK matches occlusions to remove by type and screens, not by instance.
                UXCamOcclusion occlusion = buildOcclusion(parseJsonObject(occlusionJson));
                if (occlusion != null) UXCam.removeOcclusion(occlusion);
            }
        });
    }

    @Keep
    public static void attachHost(final HostRequirementCallback callback) {
        sHostCallback = callback;
        // The view tree belongs to the UI thread.
        MAIN.post(new Runnable() {
            @Override
            public void run() {
                watchUnityActivity();
                attachUnityView();
            }
        });
    }

    // On the Unity thread, because Unity keeps drawing while the UI thread is busy and these must not fall behind its
    // pixels. False while no view is attached, so that Unity sends the snapshot again.
    @Keep
    public static boolean sendHostSnapshot(long revision, int alwaysState, float[] always, int textInputState, float[] textInput) {
        if (sHostView.get() == null) {
            // An attachment has a revision of its own, which Unity answers once it has heard of it.
            MAIN.post(new Runnable() { @Override public void run() { attachUnityView(); } });
            return false;
        }
        synchronized (HOST_LOCK) {
            sHostSnapshot = new HostSnapshot(revision, alwaysState, always, textInputState, textInput);
            sendLastHostSnapshot();
        }
        return true;
    }

    // Holding HOST_LOCK, so frames are numbered in the order the SDK receives them.
    private static void sendLastHostSnapshot() {
        // Without values the SDK holds its frames back, as no rect can be placed in a view that has no size.
        byte[] values = sHostViewSize != null ? sHostSnapshot.toJson(sHostViewSize[0], sHostViewSize[1]) : null;
        UXCamHostGateway.send(HOST_STREAM_PRIVACY, sHostSnapshot.revision, ++sHostFrameId, values);
    }

    // On the UI thread. Attaches nothing while Unity has no view yet, or when the SDK refuses the one it has.
    private static void attachUnityView() {
        Activity activity = UnityPlayer.currentActivity;
        View content = activity != null ? activity.findViewById(android.R.id.content) : null;
        if (content == null) return;

        View attached = sHostView.get();
        if (attached != null && attached.getRootView() == content.getRootView()) return;

        // Rects from Unity are fractions of the surface it draws into.
        View surface = firstSurfaceView(content);
        View view = surface != null ? surface : content;
        try {
            String host = new JSONObject()
                    .put("protocolVersion", 1)
                    .put("providerId", HOST_PROVIDER_ID)
                    .put("captureFrame", false)
                    .toString();
            JSONObject reply = new JSONObject(UXCamHostGateway.attachHost(host, view, new UXCamHostGateway.Listener() {
                @Override
                public void onCommand(String command, String jsonArgs) {
                    onHostCommand(command, jsonArgs);
                }
            }));
            if (!reply.has("revision")) {
                if (!sHostRefusalLogged) {
                    sHostRefusalLogged = true;
                    Log.w(TAG, "The UXCam host gateway refused Unity's view, so nothing Unity hides reaches UXCam: " + reply);
                }
                return;
            }
            sHostView = new WeakReference<>(view);
            watchHostView(view);
            noteHostRequirement(reply);
        } catch (Throwable t) {
            Log.e(TAG, "Could not attach to the UXCam host gateway", t);
        }
    }

    private static View firstSurfaceView(View view) {
        if (view instanceof SurfaceView) return view;
        if (!(view instanceof ViewGroup)) return null;
        ViewGroup group = (ViewGroup) view;
        for (int i = 0; i < group.getChildCount(); i++) {
            View found = firstSurfaceView(group.getChildAt(i));
            if (found != null) return found;
        }
        return null;
    }

    // An activity that is created again has another view, and the SDK may not have seen the old one go.
    private static void watchUnityActivity() {
        Activity unity = UnityPlayer.currentActivity;
        if (unity == null || sUnityActivityWatched) return;
        sUnityActivityWatched = true;
        unity.getApplication().registerActivityLifecycleCallbacks(new Application.ActivityLifecycleCallbacks() {
            @Override
            public void onActivityResumed(Activity activity) {
                if (activity == UnityPlayer.currentActivity) attachUnityView();
            }

            @Override public void onActivityCreated(Activity activity, Bundle state) { }
            @Override public void onActivityStarted(Activity activity) { }
            @Override public void onActivityPaused(Activity activity) { }
            @Override public void onActivityStopped(Activity activity) { }
            @Override public void onActivitySaveInstanceState(Activity activity, Bundle state) { }
            @Override public void onActivityDestroyed(Activity activity) { }
        });
    }

    private static void watchHostView(View view) {
        view.addOnLayoutChangeListener(new View.OnLayoutChangeListener() {
            @Override
            public void onLayoutChange(View v, int left, int top, int right, int bottom,
                                       int oldLeft, int oldTop, int oldRight, int oldBottom) {
                if (v == sHostView.get()) publishHostViewSize(v);
            }
        });
        view.addOnAttachStateChangeListener(new View.OnAttachStateChangeListener() {
            @Override public void onViewAttachedToWindow(View v) { }

            @Override
            public void onViewDetachedFromWindow(View v) {
                if (v != sHostView.get()) return;
                // Posted, because the view is still being taken out of the tree.
                MAIN.post(new Runnable() { @Override public void run() { attachUnityView(); } });
            }
        });
        publishHostViewSize(view);
    }

    // The SDK only reads a snapshot measured for the size the view has now, so the last one goes out again when the
    // view is resized: Unity sends nothing new if what it hides kept its place on its surface.
    private static void publishHostViewSize(View view) {
        float density = view.getResources().getDisplayMetrics().density;
        float[] size = view.getWidth() > 0 && view.getHeight() > 0 && density > 0
                ? new float[] {view.getWidth() / density, view.getHeight() / density}
                : null;
        synchronized (HOST_LOCK) {
            if (Arrays.equals(size, sHostViewSize)) return;
            sHostViewSize = size;
            if (sHostSnapshot != null) sendLastHostSnapshot();
        }
    }

    // On the UI thread.
    private static void onHostCommand(String command, String jsonArgs) {
        try {
            if ("host.requirements".equals(command)) {
                noteHostRequirement(new JSONObject(jsonArgs));
            } else if ("host.ended".equals(command)) {
                // The view is gone. Unity owes this revision an answer too, which attaches once there is another view.
                noteHostRequirement(new JSONObject(jsonArgs));
                attachUnityView();
            }
        } catch (Throwable t) {
            Log.e(TAG, "Could not handle " + command, t);
        }
    }

    // Unity answers every revision, as the SDK holds back frames until it has an answer, and is told whether this
    // one wants text fields too.
    private static void noteHostRequirement(JSONObject requirement) throws JSONException {
        long revision = requirement.getLong("revision");
        JSONArray policies = requirement.optJSONArray("requiredPolicies");
        boolean textInput = false;
        for (int i = 0; policies != null && i < policies.length(); i++) {
            textInput |= HostSnapshot.TEXT_INPUT.equals(policies.optString(i));
        }
        sHostCallback.onRequirement(revision, textInput);
    }

    // Everything Unity hides, with rects as fractions of its surface.
    private static final class HostSnapshot {
        static final String ALWAYS = "always";
        static final String TEXT_INPUT = "textInput";

        final long revision;
        private final int alwaysState;
        private final float[] always;
        private final int textInputState;
        private final float[] textInput;

        HostSnapshot(long revision, int alwaysState, float[] always, int textInputState, float[] textInput) {
            this.revision = revision;
            this.alwaysState = alwaysState;
            this.always = always;
            this.textInputState = textInputState;
            this.textInput = textInput;
        }

        // In dp of a view that has this size.
        byte[] toJson(float width, float height) {
            try {
                JSONArray privacy = new JSONArray();
                addGroup(privacy, ALWAYS, alwaysState, always, width, height);
                addGroup(privacy, TEXT_INPUT, textInputState, textInput, width, height);
                return new JSONObject()
                        .put("referenceWidth", width)
                        .put("referenceHeight", height)
                        .put("privacy", privacy)
                        .toString()
                        .getBytes(StandardCharsets.UTF_8);
            } catch (JSONException e) {
                return null;
            }
        }

        // Adds nothing for a group the SDK did not ask for, which is how it is told nothing about that group. A rect
        // that can't be placed leaves the whole group unknown.
        private static void addGroup(JSONArray privacy, String policy, int state, float[] rects, float width, float height)
                throws JSONException {
            if (state == HOST_GROUP_OMITTED) return;

            JSONObject group = new JSONObject().put("policy", policy);
            privacy.put(group);
            if (state != HOST_GROUP_COMPLETE || rects == null) {
                group.put("state", "unknown");
                return;
            }

            JSONArray regions = new JSONArray();
            for (int i = 0; i + 3 < rects.length; i += 4) {
                double x = (double) rects[i] * width;
                double y = (double) rects[i + 1] * height;
                double w = (double) rects[i + 2] * width;
                double h = (double) rects[i + 3] * height;
                if (Double.isNaN(x + y + w + h) || Double.isInfinite(x + y + w + h)) {
                    group.put("state", "unknown");
                    return;
                }
                if (w > 0 && h > 0) regions.put(new JSONObject().put("rect", new JSONArray().put(x).put(y).put(w).put(h)));
            }
            group.put("state", "complete").put("regions", regions);
        }
    }

    private static void dispatch(final Runnable call) {
        Runnable safe = new Runnable() {
            @Override
            public void run() {
                try {
                    call.run();
                } catch (Throwable t) {
                    Log.e(TAG, "UXCam call failed", t);
                }
            }
        };
        if (sStartPending) MAIN.post(safe);
        else safe.run();
    }

    static UXConfig buildConfig(JSONObject json) throws JSONException {
        UXConfig.Builder builder = new UXConfig.Builder(json.getString("userAppKey"))
                .enableIntegrationLogging(json.optBoolean("enableIntegrationLogging", false))
                .enableMultiSessionRecord(json.optBoolean("enableMultiSessionRecord", true))
                .enableCrashHandling(json.optBoolean("enableCrashHandling", true))
                .enableAutomaticScreenNameTagging(json.optBoolean("enableAutomaticScreenNameTagging", false));
        // enableImprovedScreenCapture, enableAdvancedGestureRecognition and enableNetworkLogging are iOS-only.

        JSONArray occlusionsJson = json.optJSONArray("occlusions");
        if (occlusionsJson != null && occlusionsJson.length() > 0) {
            List<UXCamOcclusion> occlusions = new ArrayList<>();
            for (int i = 0; i < occlusionsJson.length(); i++) {
                UXCamOcclusion occlusion = buildOcclusion(occlusionsJson.optJSONObject(i));
                if (occlusion != null) occlusions.add(occlusion);
            }
            if (!occlusions.isEmpty()) builder.occlusions(occlusions);
        }
        return builder.build();
    }

    static UXCamOcclusion buildOcclusion(JSONObject json) {
        if (json == null) return null;
        List<String> screens = toStringList(json.optJSONArray("screens"));
        boolean exclude = json.optBoolean("excludeMentionedScreens", false);
        boolean hideGestures = json.optBoolean("hideGestures", true);

        switch (json.optInt("type")) {
            case 1: {
                UXCamOccludeAllTextFields.Builder builder = new UXCamOccludeAllTextFields.Builder().excludeMentionedScreens(exclude);
                if (!screens.isEmpty()) builder.screens(screens);
                return builder.build();
            }
            case 2: {
                // The overlay colour is fixed by the Android SDK.
                UXCamOverlay.Builder builder = new UXCamOverlay.Builder().excludeMentionedScreens(exclude).withoutGesture(hideGestures);
                if (!screens.isEmpty()) builder.screens(screens);
                return builder.build();
            }
            case 3: {
                UXCamBlur.Builder builder = new UXCamBlur.Builder()
                        .blurRadius(json.optInt("blurRadius", 10))
                        .excludeMentionedScreens(exclude)
                        .withoutGesture(hideGestures);
                if (!screens.isEmpty()) builder.screens(screens);
                return builder.build();
            }
            default:
                Log.w(TAG, "Unknown occlusion type: " + json.opt("type"));
                return null;
        }
    }

    static Object parseScalar(String json) {
        if (json == null || json.isEmpty()) return null;
        try {
            Object value = new JSONTokener(json).nextValue();
            if (value instanceof Boolean || value instanceof String) return value;
            if (value instanceof Integer) return value;
            if (value instanceof Long) {
                long l = (Long) value;
                return l >= Integer.MIN_VALUE && l <= Integer.MAX_VALUE ? (Object) (int) l : (Object) Long.toString(l);
            }
            if (value instanceof Number) return ((Number) value).floatValue();
            return null;
        } catch (JSONException e) {
            Log.w(TAG, "Invalid property value: " + json);
            return null;
        }
    }

    static JSONObject parseJsonObject(String json) {
        if (json == null || json.isEmpty()) return null;
        try {
            return new JSONObject(json);
        } catch (JSONException e) {
            Log.w(TAG, "Invalid JSON object: " + json);
            return null;
        }
    }

    static Map<String, Object> parseObject(String json) {
        JSONObject object = parseJsonObject(json);
        return object == null ? new HashMap<String, Object>() : toMap(object);
    }

    private static Map<String, Object> toMap(JSONObject object) {
        Map<String, Object> map = new HashMap<>();
        Iterator<String> keys = object.keys();
        while (keys.hasNext()) {
            String key = keys.next();
            map.put(key, unwrap(object.opt(key)));
        }
        return map;
    }

    private static Object unwrap(Object value) {
        if (value == null || value == JSONObject.NULL) return null;
        if (value instanceof JSONObject) return toMap((JSONObject) value);
        if (value instanceof JSONArray) {
            JSONArray array = (JSONArray) value;
            List<Object> list = new ArrayList<>(array.length());
            for (int i = 0; i < array.length(); i++) list.add(unwrap(array.opt(i)));
            return list;
        }
        return value;
    }

    private static List<String> toStringList(JSONArray array) {
        List<String> list = new ArrayList<>();
        if (array == null) return list;
        for (int i = 0; i < array.length(); i++) {
            String value = array.optString(i, null);
            if (value != null) list.add(value);
        }
        return list;
    }

    static StackTraceElement[] parseFrames(String json) {
        JSONArray frames;
        try {
            frames = json == null || json.isEmpty() ? new JSONArray() : new JSONArray(json);
        } catch (JSONException e) {
            frames = new JSONArray();
        }

        StackTraceElement[] elements = new StackTraceElement[frames.length()];
        for (int i = 0; i < frames.length(); i++) {
            JSONObject frame = frames.optJSONObject(i);
            String type = frame != null ? frame.optString("class", "") : "";
            String method = frame != null ? frame.optString("method", "") : "";
            String file = frame != null ? frame.optString("file", "") : "";
            int line = frame != null ? frame.optInt("line", -1) : -1;
            elements[i] = new StackTraceElement(type.isEmpty() ? "Unity" : type, method, file.isEmpty() ? null : file, line);
        }
        return elements;
    }

    @Keep
    static final class UnityException extends Exception {
        private static final long serialVersionUID = 1L;

        UnityException(String message) {
            super(message);
        }
    }

    private static final class OneShotVerificationListener implements OnVerificationListener {
        private final VerificationCallback callback;
        private boolean delivered;

        OneShotVerificationListener(VerificationCallback callback) {
            this.callback = callback;
        }

        @Override
        public void onVerificationSuccess() {
            deliver(true, null);
        }

        @Override
        public void onVerificationFailed(String errorMessage) {
            deliver(false, errorMessage);
        }

        private synchronized void deliver(boolean verified, String error) {
            if (delivered) return;
            delivered = true;
            // Unregister so later verifications (for example after startNewSession) don't call back again.
            UXCam.removeVerificationListener(this);
            try {
                callback.onResult(verified, error);
            } catch (Throwable t) {
                Log.e(TAG, "Verification callback failed", t);
            }
        }
    }
}
