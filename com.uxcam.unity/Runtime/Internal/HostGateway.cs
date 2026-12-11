using System;
using System.Collections.Generic;
using UnityEngine;

namespace UXCamSDK.Internal
{
    // The native SDKs can't see into the surface Unity draws, so through their host gateway the plugin tells them
    // what to hide in it: one snapshot per frame that changed, with a group of rects per policy. "always" is what the
    // app hides itself, "textInput" is every text field, which the SDK asks for while one of its rules applies.
    internal static class HostGateway
    {
        // A frame reported here still has to pass through the render thread and the display, so older frames can be
        // what's on screen, for as long as a stalled render thread takes. The SDK's lookback goes by time, so it
        // can't cover that.
        const int FramesInFlight = 3;

        // Rects are compared at this precision so that sub-pixel jitter doesn't cause a native call every frame.
        const float Quantum = 1f / 4096f;

        // One policy's rects in the frames that can still be on screen, and what the SDK was last told about them.
        sealed class Group
        {
            static readonly float[] s_None = new float[0];

            readonly List<float>[] m_Frames = new List<float>[FramesInFlight];
            readonly List<float> m_Merged = new List<float>(16);
            readonly List<float> m_Sent = new List<float>(16);
            float[] m_SentArray = s_None;
            HostGroupState m_SentState;
            int m_Newest;

            internal Group()
            {
                for (int i = 0; i < m_Frames.Length; i++) m_Frames[i] = new List<float>(16);
            }

            // Null rects: nothing can say where this group's content is in this frame.
            internal HostGroupState Observe(List<Rect> rects, float screenWidth, float screenHeight)
            {
                if (rects == null) return HostGroupState.Unknown;

                m_Newest = (m_Newest + 1) % m_Frames.Length;
                var newest = m_Frames[m_Newest];
                newest.Clear();
                foreach (var rect in rects) AddNormalized(newest, rect, screenWidth, screenHeight);

                m_Merged.Clear();
                for (int age = 0; age < m_Frames.Length; age++)
                {
                    var frame = Frame(age);
                    if (age > 0 && Same(frame, Frame(age - 1))) continue;
                    m_Merged.AddRange(frame);
                }
                return HostGroupState.Complete;
            }

            List<float> Frame(int age) => m_Frames[(m_Newest + m_Frames.Length - age) % m_Frames.Length];

            internal bool WasSentAs(HostGroupState state)
            {
                if (state != m_SentState) return false;
                return state != HostGroupState.Complete || Same(m_Merged, m_Sent);
            }

            // The rects to send for the state, in the array they were last sent in while they are the same.
            internal float[] Send(HostGroupState state)
            {
                if (!WasSentAs(state))
                {
                    m_SentState = state;
                    m_Sent.Clear();
                    if (state == HostGroupState.Complete) m_Sent.AddRange(m_Merged);
                    m_SentArray = m_Sent.Count > 0 ? m_Sent.ToArray() : s_None;
                }
                return m_SentArray;
            }

            internal void Reset()
            {
                foreach (var frame in m_Frames) frame.Clear();
                m_Merged.Clear();
                m_Sent.Clear();
                m_SentArray = s_None;
                m_SentState = HostGroupState.Omitted;
                m_Newest = 0;
            }
        }

        static readonly Group s_Always = new Group();
        static readonly Group s_TextInput = new Group();
        static long s_Revision;
        static long s_SentRevision = -1;
        static bool s_Attached;
        static bool s_LoggedFailure;

        /// <summary>True while a rule of the SDK's, set in code or on the dashboard, hides text fields.</summary>
        internal static bool TextInputRequired { get; private set; }

        internal static void Attach(IUXCamPlatform platform)
        {
            if (s_Attached) return;
            s_Attached = true;
            platform.AttachHost((revision, textInputRequired) =>
                UXCamMainThread.Post(() => OnRequirement(revision, textInputRequired)));
        }

        static void OnRequirement(long revision, bool textInputRequired)
        {
            if (revision < s_Revision) return;
            s_Revision = revision;
            TextInputRequired = textInputRequired;
        }

        // A null list means nothing can say where that content is in this frame. An empty one is sent too: without
        // an answer, the SDK can't tell nothing to hide from no reply.
        internal static void Send(IUXCamPlatform platform, float screenWidth, float screenHeight,
            List<Rect> always, List<Rect> textInput)
        {
            if (!s_Attached) return;

            var alwaysState = s_Always.Observe(always, screenWidth, screenHeight);
            var textInputState = TextInputRequired
                ? s_TextInput.Observe(textInput, screenWidth, screenHeight)
                : HostGroupState.Omitted;

            SendIfChanged(platform, alwaysState, textInputState);
        }

        // Without this the SDK keeps trusting the last positions, and content that has moved would be recorded.
        internal static void LoseTrack(IUXCamPlatform platform)
        {
            if (!s_Attached) return;

            try
            {
                SendIfChanged(platform, HostGroupState.Unknown,
                    TextInputRequired ? HostGroupState.Unknown : HostGroupState.Omitted);
            }
            catch (Exception e)
            {
                if (s_LoggedFailure) return;
                s_LoggedFailure = true;
                UXCamLog.Error("Could not tell UXCam it lost track of what to hide: " + e.Message);
            }
        }

        static void SendIfChanged(IUXCamPlatform platform, HostGroupState alwaysState, HostGroupState textInputState)
        {
            if (s_SentRevision == s_Revision && s_Always.WasSentAs(alwaysState) &&
                s_TextInput.WasSentAs(textInputState) && !platform.HostViewChanged()) return;

            // What the bridge could not hand to the SDK is not remembered as sent, so the next frame sends it again.
            bool delivered = platform.SendHostSnapshot(s_Revision, alwaysState, s_Always.Send(alwaysState),
                textInputState, s_TextInput.Send(textInputState));
            s_SentRevision = delivered ? s_Revision : -1;
        }

        // Appends x, y, width, height normalised to the screen with the origin top-left, or nothing for a rect that
        // is off screen.
        static void AddNormalized(List<float> rects, Rect rect, float screenWidth, float screenHeight)
        {
            float xMin = Quantize(Mathf.Clamp01(rect.xMin / screenWidth));
            float xMax = Quantize(Mathf.Clamp01(rect.xMax / screenWidth));
            float yTop = Quantize(Mathf.Clamp01(1f - rect.yMax / screenHeight));
            float yBottom = Quantize(Mathf.Clamp01(1f - rect.yMin / screenHeight));

            // Written so that a rect that is not a number is left out too.
            if (!(xMax > xMin && yBottom > yTop)) return;
            rects.Add(xMin);
            rects.Add(yTop);
            rects.Add(xMax - xMin);
            rects.Add(yBottom - yTop);
        }

        static float Quantize(float value) => Mathf.Round(value / Quantum) * Quantum;

        static bool Same(List<float> a, List<float> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (!Mathf.Approximately(a[i], b[i])) return false;
            }
            return true;
        }

        internal static void Reset()
        {
            s_Attached = false;
            s_Always.Reset();
            s_TextInput.Reset();
            s_Revision = 0;
            TextInputRequired = false;
            s_SentRevision = -1;
            s_LoggedFailure = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Reset();
    }
}
