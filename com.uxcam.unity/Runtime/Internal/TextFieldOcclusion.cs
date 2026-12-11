using System.Collections.Generic;
using UnityEngine;
#if UXCAM_UGUI
using UnityEngine.UI;
#endif
#if UXCAM_TMP
using TMPro;
#endif

namespace UXCamSDK.Internal
{
    // Finds the text fields Unity draws into its own surface, where the native SDKs, which only find native text views,
    // can't see them.
    internal static class TextFieldOcclusion
    {
#if UXCAM_UGUI
        static bool s_WarnedNoCamera;
        static Selectable[] s_Selectables = new Selectable[32];

        // False when a field is drawn somewhere this can't work out.
        internal static bool CollectScreenRects(List<Rect> rects)
        {
            // Selectable keeps a registry of active, enabled selectables, which is cheaper than searching the scene.
            if (s_Selectables.Length < Selectable.allSelectableCount)
                s_Selectables = new Selectable[Mathf.NextPowerOfTwo(Selectable.allSelectableCount)];
            int count = Selectable.AllSelectablesNoAlloc(s_Selectables);

            bool located = true;
            for (int i = 0; i < count; i++)
            {
                var selectable = s_Selectables[i];
                s_Selectables[i] = null;
                if (!IsTextField(selectable)) continue;

                var rectTransform = selectable.transform as RectTransform;
                var canvas = selectable.GetComponentInParent<Canvas>();
                if (rectTransform == null || canvas == null) continue;

                var placement = UXCamOcclude.LocateUI(rectTransform, canvas.rootCanvas, null, out var rect);
                if (placement == ScreenPlacement.Unknown)
                {
                    located = false;
                    WarnNoCamera(selectable);
                }
                if (placement != ScreenPlacement.Located) continue;

                UXCamOcclude.Inflate(ref rect, UXCamOcclude.DefaultPadding);
                rects.Add(rect);
            }
            return located;
        }

        static void WarnNoCamera(Selectable field)
        {
            if (s_WarnedNoCamera) return;
            s_WarnedNoCamera = true;
            Debug.LogWarning($"[UXCam] The text field '{field.name}' has no camera to project it through, so UXCam can't tell where it is and hides the whole screen while it is drawn. Set its canvas's Event Camera.", field);
        }

        static bool IsTextField(Selectable selectable)
        {
            if (selectable is InputField) return true;
#if UXCAM_TMP
            if (selectable is TMP_InputField) return true;
#endif
            return false;
        }
#else
        internal static bool CollectScreenRects(List<Rect> rects) => true;
#endif
    }
}
