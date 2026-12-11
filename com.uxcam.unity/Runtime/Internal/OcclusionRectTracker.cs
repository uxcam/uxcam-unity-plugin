using System;
using System.Collections.Generic;
using UnityEngine;

namespace UXCamSDK.Internal
{
    internal enum ScreenPlacement
    {
        // Nothing of it is on screen, so there is nothing to hide.
        NotDrawn,
        Located,
        // It is drawn, but nothing can say where.
        Unknown,
    }

    // Collects everything Unity hides once per frame, for the host gateway to send to the native SDK.
    internal static class OcclusionRectTracker
    {
        static readonly List<UXCamOcclude> s_Components = new List<UXCamOcclude>();
        static readonly Dictionary<string, Rect[]> s_ManualRects = new Dictionary<string, Rect[]>();
        static readonly List<Rect> s_AppRects = new List<Rect>();
        static readonly List<Rect> s_TextFieldRects = new List<Rect>();
        // Kept, as a method group would allocate a delegate every frame.
        static readonly Func<List<Rect>, bool> s_LocateAppRects = LocateAppRects;
        static readonly Func<List<Rect>, bool> s_LocateTextFields = TextFieldOcclusion.CollectScreenRects;
        static bool s_LoggedFlushFailure;
        static bool s_LoggedLocateFailure;

        internal static void Register(UXCamOcclude component)
        {
            if (!s_Components.Contains(component)) s_Components.Add(component);
        }

        internal static void Unregister(UXCamOcclude component)
        {
            s_Components.Remove(component);
        }

        internal static void SetManualRects(string id, IEnumerable<Rect> rects)
        {
            if (rects == null)
                s_ManualRects.Remove(id);
            else
                s_ManualRects[id] = new List<Rect>(rects).ToArray();
        }

        internal static void Flush(IUXCamPlatform platform, float screenWidth, float screenHeight) =>
            Flush(platform, screenWidth, screenHeight, s_LocateTextFields);

        internal static void Flush(IUXCamPlatform platform, float screenWidth, float screenHeight,
            Func<List<Rect>, bool> locateTextFields)
        {
            if (screenWidth <= 0f || screenHeight <= 0f) return;

            // Already attached, unless native code started UXCam instead of UXCam.StartWithConfiguration.
            HostGateway.Attach(platform);

            bool appLocated = Locate(s_AppRects, s_LocateAppRects, "what UXCam Occlude hides");
            bool fieldsLocated = HostGateway.TextInputRequired && Locate(s_TextFieldRects, locateTextFields, "text fields");
            HostGateway.Send(platform, screenWidth, screenHeight,
                appLocated ? s_AppRects : null, fieldsLocated ? s_TextFieldRects : null);
        }

        // Called every frame from a coroutine, which an exception would end, and every later flush with it.
        internal static void FlushOrLoseTrack(IUXCamPlatform platform, float screenWidth, float screenHeight)
        {
            try
            {
                Flush(platform, screenWidth, screenHeight);
            }
            catch (Exception e)
            {
                if (!s_LoggedFlushFailure)
                {
                    s_LoggedFlushFailure = true;
                    UXCamLog.Error("Could not update occlusion rects: " + e);
                }
                HostGateway.LoseTrack(platform);
            }
        }

        // False when something that is drawn can't be located, which includes a finder that throws.
        static bool Locate(List<Rect> rects, Func<List<Rect>, bool> locate, string what)
        {
            rects.Clear();
            try
            {
                return locate(rects);
            }
            catch (Exception e)
            {
                if (!s_LoggedLocateFailure)
                {
                    s_LoggedLocateFailure = true;
                    UXCamLog.Error($"Could not locate {what}, so the screen stays hidden in the recording: {e.Message}");
                }
                return false;
            }
        }

        static bool LocateAppRects(List<Rect> rects)
        {
            bool located = true;
            for (int i = s_Components.Count - 1; i >= 0; i--)
            {
                var component = s_Components[i];
                if (component == null)
                {
                    s_Components.RemoveAt(i);
                    continue;
                }

                var placement = component.Locate(out var rect);
                if (placement == ScreenPlacement.Located) rects.Add(rect);
                else if (placement == ScreenPlacement.Unknown) located = false;
            }

            foreach (var manual in s_ManualRects.Values) rects.AddRange(manual);
            return located;
        }

        internal static void Reset()
        {
            s_Components.Clear();
            s_ManualRects.Clear();
            s_AppRects.Clear();
            s_TextFieldRects.Clear();
            s_LoggedFlushFailure = false;
            s_LoggedLocateFailure = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Reset();
    }
}
