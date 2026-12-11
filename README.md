# UXCam for Unity

Session replay, heatmaps and product analytics for Unity games and apps on **iOS** and **Android**.

- Replay sessions, with screens named after your Unity scenes.
- Hide sensitive content, such as password fields and payment screens, in recordings.
- Log events, user properties and exceptions from C#.

**Jump to:** [Install](#install) · [Quick start](#quick-start) · [Hide sensitive content](#hide-sensitive-content) ·
[Consent](#consent) · [Troubleshooting](#troubleshooting)

## Requirements

| | Minimum |
|---|---|
| Unity | 2022.3 LTS |
| iOS | 15.0 |
| Android | 5.0 (API 21) |
| UXCam | An app key. [Sign up](https://app.uxcam.com/signup) to get one |

If your Unity version needs a newer iOS or Android version, that minimum applies instead.

UXCam records on iOS and Android devices. In the Editor and on other platforms its calls do nothing, so you don't need
`#if` around them.

## Install

### 1. Add the package

1. In Unity, open **Window > Package Manager**.
2. Click **+** and choose **Add package from git URL** (**Install package from git URL** in Unity 6).
3. Enter this URL:

```
https://github.com/uxcam/uxcam-unity-plugin.git?path=com.uxcam.unity#v1.0.0
```

Or add it to `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.uxcam.unity": "https://github.com/uxcam/uxcam-unity-plugin.git?path=com.uxcam.unity#v1.0.0"
  }
}
```

Unity needs [Git](https://git-scm.com/downloads) on your computer to add a package from a URL. It also installs
Unity's External Dependency Manager (EDM), which adds the native UXCam SDKs to your builds.

### 2. Set up iOS

1. In *Player Settings > iOS > Other Settings*, set **Target minimum iOS Version** to 15.0 or later.
2. In *Project Settings > External Dependency Manager > iOS Resolver*, keep **Swift Package Manager Integration** on.
   UXCam is added as a Swift package.

### 3. Set up Android

1. In *Player Settings > Android > Publishing Settings*, turn on **Custom Main Gradle Template** and
   **Custom Gradle Settings Template**.
2. In *Project Settings > External Dependency Manager > Android Resolver*, keep
   **Copy and Patch settingsTemplate.gradle** on. EDM then adds UXCam and its Maven repository,
   `https://sdk.uxcam.com/android`, to your Gradle files.

> **Already using Google's EDM4U** (`com.google.external-dependency-manager`)? Unity's EDM replaces it and offers to
> switch when both are installed. See Unity's
> [EDM guide](https://docs.unity3d.com/Packages/com.unity.external-dependency-manager@2.1/manual/get-started-with-edm.html).

### Update to a new version

Change the version after `#v` in the package URL. See the [releases](https://github.com/uxcam/uxcam-unity-plugin/releases)
for what's new.

## Quick start

1. Open **Edit > Project Settings > UXCam** and click **Create UXCam Settings**.
2. Paste your app key from the [UXCam dashboard](https://app.uxcam.com). If iOS and Android are separate apps in UXCam,
   fill in the two overrides.
3. Choose whether to record screen video: see [Consent](#consent).
4. Build to a device and use the app, then send it to the background. Your session appears in the dashboard.

### Start from code

To start UXCam yourself, for example after the user agrees, turn off **Start Automatically** and call:

```csharp
using UXCamSDK;

if (userAgreedToVideo) UXCam.OptIntoVideoRecording();
else UXCam.OptOutOfVideoRecording();

var configuration = new UXCamConfiguration("YOUR_APP_KEY");
UXCam.StartWithConfiguration(configuration, verified => Debug.Log($"UXCam recording: {verified}"));
```

To use the values from Project Settings instead:

```csharp
UXCam.StartWithConfiguration(UXCamSettings.Load().ToConfiguration(Application.platform));
```

Call UXCam from the Unity main thread. Its callbacks arrive there too.

To remove automatic start from your build, add the scripting define `UXCAM_DISABLE_AUTO_INIT`.

### Try the sample

Import *Package Manager > UXCam > Samples > Basic Integration*.

## Settings

Set these in **Project Settings > UXCam**, or as properties of `UXCamConfiguration` when you start from code.

| Setting | Property | Default | What it does |
|---|---|---|---|
| Start Automatically | | On | Starts UXCam after the first scene loads |
| Tag Scenes as Screens | `TagScenesAutomatically` | On | Uses the active scene's name as the screen name |
| Report Unhandled C# Exceptions | `CaptureUnhandledExceptions` | Off | Sends unhandled C# exceptions to UXCam |
| Multi-Session Record | `EnableMultiSessionRecord` | On | Starts a new session each time the app returns from the background |
| Crash Handling | `EnableCrashHandling` | On | Captures native crashes |
| Integration Logging | `EnableIntegrationLogging` | Off | Prints SDK logs to Xcode or Logcat. Turn it off for release builds |
| Improved Screen Capture | `EnableImprovedScreenCapture` | Off | iOS only. Uses the improved screen capture pipeline |
| Advanced Gesture Recognition | `EnableAdvancedGestureRecognition` | On | iOS only. Records swipes, pinches and rotations as well as taps |
| Network Logging | `EnableNetworkLogging` | Off | iOS only. Records requests made through `NSURLSession` |
| Log Calls in the Editor | | On | Prints UXCam calls to the Console in the Editor |
| Preview Occlusion in Game View | | On | Outlines hidden areas in the Game view in Play Mode |

## Screens

Each active scene is recorded as a screen. Tag screens within a scene, such as menus and dialogs, yourself:

```csharp
UXCam.TagScreenName("Shop");
```

To leave a screen out of the timeline:

```csharp
UXCam.AddScreenNameToIgnore("Cutscene");
```

An ignored screen's video and touches are still recorded. To keep it out of the video, see
[Hide sensitive content](#hide-sensitive-content).

## Events and users

```csharp
UXCam.SetUserIdentity(player.Id);
UXCam.SetUserProperty("plan", "premium");

UXCam.LogEvent("Purchase", new Dictionary<string, object>
{
    ["item"] = "gems",
    ["amount"] = 500,
    ["price"] = 4.99,
});
```

Event properties can be strings, numbers, booleans, or nested dictionaries and lists of those. User properties can be
strings, numbers or booleans.

## Hide sensitive content

Choose what to hide before you release, then watch a session in the dashboard to confirm it's hidden.

| To hide | Use |
|---|---|
| A UI element or game object | The [`UXCam Occlude`](#a-ui-element-or-game-object) component |
| All text fields | [`UXCam.OccludeAllTextFields`](#all-text-fields) |
| The whole screen, for a while | [`UXCam.OccludeSensitiveScreen`](#a-whole-screen) |
| Screens by name | [`UXCamBlur` or `UXCamOverlay`](#screens-by-name) |
| Any area of the screen | [`UXCam.SetOcclusionRects`](#any-area-of-the-screen) |

### A UI element or game object

Add **UXCam > UXCam Occlude** to a UI element, or to a 2D or 3D object with a `Renderer`. It's hidden while the
component is enabled.

```csharp
accountNumber.gameObject.AddComponent<UXCamOcclude>();
```

- **Padding** adds a margin, useful for objects that move fast.
- **Camera** is the camera that draws the object. Set it if that isn't the canvas camera (for UI) or `Camera.main`
  (for everything else).

If UXCam can't tell where the object is on screen, for example when it's partly behind the camera, it hides the whole
screen.

In Play Mode, hidden areas are outlined in red in the Game view.

### All text fields

```csharp
UXCam.OccludeAllTextFields(true);
```

This hides every `InputField` and `TMP_InputField`, and the native input box above the keyboard. You can also turn it on
for your app with a text field rule in the UXCam dashboard.

For text fields made with UI Toolkit or `OnGUI`, use [`SetOcclusionRects`](#any-area-of-the-screen). For a field whose
component is disabled but still visible, use `UXCam Occlude`. The Game view preview doesn't outline text fields.

### A whole screen

```csharp
UXCam.OccludeSensitiveScreen(true);
// Show the sensitive content
UXCam.OccludeSensitiveScreen(false);
```

Touches aren't recorded while the screen is hidden. To keep recording them, pass `hideGestures: false`.

### Screens by name

Blur a screen, or cover it with a solid colour, whenever it's shown:

```csharp
var blur = new UXCamBlur { BlurRadius = 15 };
blur.Screens.Add("Payment");
configuration.Occlusions.Add(blur); // before UXCam starts
```

Use `UXCamOverlay` for a solid colour. To change this during a session, call `UXCam.ApplyOcclusion(blur)` and
`UXCam.RemoveOcclusion(blur)`.

### Any area of the screen

For content without a game object, such as an `OnGUI` panel, pass rectangles in screen pixels, measured from the bottom
left:

```csharp
UXCam.SetOcclusionRects("debug-panel", new[] { new Rect(0, 0, 400, 300) });
UXCam.ClearOcclusionRects("debug-panel");
```

## Consent

Until you set a user's choice, these defaults apply:

| | iOS | Android |
|---|---|---|
| Sessions and events | On | On |
| Screen video | **Off** | **On** |

To get the same result on both platforms, set the video choice before UXCam starts:

```csharp
if (userAgreedToVideo) UXCam.OptIntoVideoRecording();
else UXCam.OptOutOfVideoRecording();
```

With **Start Automatically**, do this in `Awake` in your first scene. If UXCam must not start until the user agrees,
turn **Start Automatically** off and [start from code](#start-from-code).

| Call | Effect |
|---|---|
| `UXCam.OptIntoVideoRecording()` | Records screen video |
| `UXCam.OptOutOfVideoRecording()` | Doesn't record screen video. Events and analytics are still collected |
| `UXCam.OptOutOverall()` | Stops all data collection |
| `UXCam.OptInOverall()` | Starts data collection again |

Changing the video choice during a session starts a new session. Choices are kept on the device until the app is
reinstalled or its data is cleared. Read them with `UXCam.OptInVideoRecordingStatus()` and
`UXCam.OptInOverallStatus()`.

To learn what UXCam collects and how to delete a user's data, see
[Privacy and compliance](https://developer.uxcam.com/docs/privacy-and-compliance) and the
[Data Deletion API](https://developer.uxcam.com/docs/data-deletion-api).

## Errors and crashes

Report a handled exception with its stack trace:

```csharp
UXCam.ReportExceptionEvent(exception);
```

To report unhandled C# exceptions as well, turn on **Report Unhandled C# Exceptions**. An exception that repeats is
reported at most once every 5 seconds. **Crash Handling** captures native crashes.

## Control recording

| Call | Effect |
|---|---|
| `UXCam.StartNewSession()` | Ends the current session and starts a new one |
| `UXCam.StopSessionAndUploadData()` | Ends the current session and uploads it |
| `UXCam.CancelCurrentSession()` | Ends the current session and discards it |
| `UXCam.PauseScreenRecording()`, `UXCam.ResumeScreenRecording()` | Pauses and resumes screen recording |
| `UXCam.IsRecording()` | Whether a session is being recorded |
| `UXCam.UrlForCurrentSession()`, `UXCam.UrlForCurrentUser()` | Dashboard links, once the session has started |
| `UXCam.PendingUploads(count => { ... })` | How many sessions are waiting to upload |
| `UXCam.DeletePendingUploads()` | Deletes the sessions waiting to upload |
| `UXCam.SetPushNotificationToken(token)` | Links sessions to the push notifications that opened them |

## Platform differences

| Feature | iOS | Android |
|---|---|---|
| Improved Screen Capture, Advanced Gesture Recognition and Network Logging settings | Yes | No effect |
| `UXCamBlur.BlurType` | Yes | Default blur |
| `UXCamOverlay.Color` | Yes | Default colour |
| `ExcludeMentionedScreens` with `ApplyOcclusion` | Set it in `UXCamConfiguration.Occlusions` instead | Yes |

## Troubleshooting

**No sessions in the dashboard.** UXCam doesn't record in the Editor, so check on a device. Then check your app key, and
turn on **Integration Logging** to see what the SDK reports in Xcode, or in Logcat with `adb logcat -s UXCam UXCamUnity`.

**Sessions have no video.** Call `UXCam.OptIntoVideoRecording()` before UXCam starts. See [Consent](#consent).

**iOS build: `'UXCam/UXCam.h' file not found`, or undefined `UXCam` symbols.** Turn on **Swift Package Manager
Integration** in *Project Settings > External Dependency Manager > iOS Resolver*, then build the Xcode project again.

**Android build: `package com.uxcam does not exist`.** Run *Assets > External Dependency Manager >
Android Resolver > Resolve*, then check that the [Gradle templates](#3-set-up-android) are on.

**Android build: `Could not find com.uxcam:uxcam`.** Check that `settingsTemplate.gradle` lists
`https://sdk.uxcam.com/android`. If it doesn't, see [Set up Android](#3-set-up-android).

## Support

- [UXCam help centre](https://help.uxcam.com)
- [UXCam developer docs](https://developer.uxcam.com)
- [Report a problem with the plugin](https://github.com/uxcam/uxcam-unity-plugin/issues)

## License

This plugin is available under the [BSD 3-Clause License](LICENSE). The native UXCam SDKs it installs are covered by
UXCam's [terms and conditions](https://help.uxcam.com/en/articles/10222767-terms-and-conditions).
