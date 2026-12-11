using System;

namespace UXCamSDK.Internal
{
    internal interface IUXCamPlatform
    {
        void StartWithConfiguration(UXCamConfiguration configuration, Action<bool> onVerified);
        void StartNewSession();
        void StopSessionAndUploadData();
        void CancelCurrentSession();
        bool IsRecording();
        void PauseScreenRecording();
        void ResumeScreenRecording();

        void OptInOverall();
        void OptOutOverall();
        bool OptInOverallStatus();
        void OptIntoVideoRecording();
        void OptOutOfVideoRecording();
        bool OptInVideoRecordingStatus();

        void TagScreenName(string screenName, bool isAutomatic);
        void AddScreenNameToIgnore(string screenName);
        void RemoveScreenNameToIgnore(string screenName);
        void RemoveAllScreenNamesToIgnore();

        void SetUserIdentity(string userIdentity);
        void SetUserProperty(string key, string jsonValue);
        void LogEvent(string eventName, string propertiesJson);
        void ReportExceptionEvent(string name, string reason, string framesJson, string propertiesJson);
        void SetPushNotificationToken(string token);
        string UrlForCurrentUser();
        string UrlForCurrentSession();
        void PendingUploads(Action<int> onResult);
        void DeletePendingUploads();

        void OccludeSensitiveScreen(bool hide, bool hideGestures);
        void OccludeAllTextFields(bool occlude);
        void ApplyOcclusion(string occlusionJson);
        void RemoveOcclusion(string occlusionJson);

        // Makes Unity the native SDK's host, which then reports each revision a host snapshot has to answer and
        // whether that revision wants text fields too.
        void AttachHost(Action<long, bool> onRequirement);

        // Everything Unity hides, as the answer to one revision. Rects are x, y, width, height quadruples, normalised
        // to the Unity surface with the origin top-left, and are only read from a Complete group. False when it could
        // not be handed to the SDK, so that it is sent again.
        bool SendHostSnapshot(long revision, HostGroupState alwaysState, float[] always,
            HostGroupState textInputState, float[] textInput);

        // True when the last snapshot no longer fits the native view, so that it is sent again even if nothing moved.
        bool HostViewChanged();
    }

    // The values cross into the native bridges.
    internal enum HostGroupState
    {
        // The SDK did not ask for this group.
        Omitted = 0,
        // These are all of the group's rects.
        Complete = 1,
        // The plugin can't say where the group's content is, so the SDK must not record the frame as it is.
        Unknown = 2,
    }

    internal static class UXCamPlatformFactory
    {
        internal static IUXCamPlatform Create()
        {
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                return new UXCamPlatformIOS();
#elif UNITY_ANDROID && !UNITY_EDITOR
                return new UXCamPlatformAndroid();
#else
                return new UXCamPlatformNoop();
#endif
            }
            catch (Exception e)
            {
                UXCamLog.Error("Could not load the native UXCam bridge; UXCam is disabled. " + e.Message);
                return new UXCamPlatformNoop();
            }
        }
    }
}
