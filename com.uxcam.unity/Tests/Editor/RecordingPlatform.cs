using System;
using System.Collections.Generic;
using UXCamSDK.Internal;

namespace UXCamSDK.Tests
{
    // Stands in for a native bridge and keeps what the plugin sends it.
    sealed class RecordingPlatform : IUXCamPlatform
    {
        internal readonly struct Snapshot
        {
            internal readonly long Revision;
            internal readonly HostGroupState AlwaysState;
            internal readonly float[] Always;
            internal readonly HostGroupState TextInputState;
            internal readonly float[] TextInput;

            internal Snapshot(long revision, HostGroupState alwaysState, float[] always,
                HostGroupState textInputState, float[] textInput)
            {
                Revision = revision;
                AlwaysState = alwaysState;
                Always = always;
                TextInputState = textInputState;
                TextInput = textInput;
            }
        }

        internal readonly List<Snapshot> Sent = new List<Snapshot>();
        internal readonly List<(bool Hide, bool HideGestures)> ScreenOcclusions = new List<(bool, bool)>();
        internal Action<long, bool> Requirement;
        internal int Attaches;
        internal bool Delivers = true;
        internal int SendsThatThrow;
        internal bool ViewChanged;

        public bool HostViewChanged() => ViewChanged;

        public void AttachHost(Action<long, bool> onRequirement)
        {
            Requirement = onRequirement;
            Attaches++;
        }

        // Attaches the plugin to this platform's gateway and has it hear of a revision, as a native SDK would.
        internal void AttachGateway(long revision = 1, bool textInput = false)
        {
            HostGateway.Attach(this);
            Requirement(revision, textInput);
            UXCamMainThread.Drain();
        }

        public bool SendHostSnapshot(long revision, HostGroupState alwaysState, float[] always,
            HostGroupState textInputState, float[] textInput)
        {
            if (SendsThatThrow > 0)
            {
                SendsThatThrow--;
                throw new InvalidOperationException("bridge is gone");
            }
            Sent.Add(new Snapshot(revision, alwaysState, always, textInputState, textInput));
            return Delivers;
        }

        public void StartWithConfiguration(UXCamConfiguration configuration, Action<bool> onVerified) { }
        public void StartNewSession() { }
        public void StopSessionAndUploadData() { }
        public void CancelCurrentSession() { }
        public bool IsRecording() => false;
        public void PauseScreenRecording() { }
        public void ResumeScreenRecording() { }
        public void OptInOverall() { }
        public void OptOutOverall() { }
        public bool OptInOverallStatus() => true;
        public void OptIntoVideoRecording() { }
        public void OptOutOfVideoRecording() { }
        public bool OptInVideoRecordingStatus() => true;
        public void TagScreenName(string screenName, bool isAutomatic) { }
        public void AddScreenNameToIgnore(string screenName) { }
        public void RemoveScreenNameToIgnore(string screenName) { }
        public void RemoveAllScreenNamesToIgnore() { }
        public void SetUserIdentity(string userIdentity) { }
        public void SetUserProperty(string key, string jsonValue) { }
        public void LogEvent(string eventName, string propertiesJson) { }
        public void ReportExceptionEvent(string name, string reason, string framesJson, string propertiesJson) { }
        public void SetPushNotificationToken(string token) { }
        public string UrlForCurrentUser() => null;
        public string UrlForCurrentSession() => null;
        public void PendingUploads(Action<int> onResult) => onResult(0);
        public void DeletePendingUploads() { }
        public void OccludeSensitiveScreen(bool hide, bool hideGestures) => ScreenOcclusions.Add((hide, hideGestures));
        public void OccludeAllTextFields(bool occlude) { }
        public void ApplyOcclusion(string occlusionJson) { }
        public void RemoveOcclusion(string occlusionJson) { }
    }
}
