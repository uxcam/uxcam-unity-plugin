using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
#if UXCAM_TMP
using TMPro;
#endif
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UXCamSDK.Internal;

namespace UXCamSDK.Tests
{
    public class TextFieldOcclusionTests
    {
        const float ScreenWidth = 1000f;
        const float ScreenHeight = 2000f;

        RecordingPlatform m_Platform;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            OcclusionRectTracker.Reset();
            HostGateway.Reset();
            m_Platform = new RecordingPlatform();
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            OcclusionRectTracker.Reset();
            HostGateway.Reset();
        }

        internal static Canvas CreateCanvas(RenderMode mode)
        {
            var canvas = new GameObject("Canvas", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = mode;
            return canvas;
        }

        internal static RectTransform Place(Component field)
        {
            var rect = (RectTransform)field.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(100f, 200f);
            rect.sizeDelta = new Vector2(300f, 100f);
            return rect;
        }

        static InputField CreateInputField(Canvas canvas)
        {
            var field = new GameObject("Field", typeof(RectTransform), typeof(InputField)).GetComponent<InputField>();
            field.transform.SetParent(canvas.transform, false);
            Place(field);
            return field;
        }

        [Test]
        public void AnInputFieldOnAnOverlayCanvasIsFound()
        {
            CreateInputField(CreateCanvas(RenderMode.ScreenSpaceOverlay));
            var rects = new List<Rect>();

            Assert.IsTrue(TextFieldOcclusion.CollectScreenRects(rects));

            Assert.AreEqual(1, rects.Count);
        }

#if UXCAM_TMP
        [Test]
        public void ATextMeshProFieldIsFound()
        {
            var canvas = CreateCanvas(RenderMode.ScreenSpaceOverlay);
            var field = new GameObject("TMP", typeof(RectTransform)).AddComponent<TMP_InputField>();
            field.transform.SetParent(canvas.transform, false);
            Place(field);
            var rects = new List<Rect>();

            Assert.IsTrue(TextFieldOcclusion.CollectScreenRects(rects));

            Assert.AreEqual(1, rects.Count);
        }
#endif

        [Test]
        public void AFieldOnACameraCanvasIsProjectedThroughItsCamera()
        {
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -500f);
            var canvas = CreateCanvas(RenderMode.ScreenSpaceCamera);
            canvas.worldCamera = camera;
            CreateInputField(canvas);
            var rects = new List<Rect>();

            Assert.IsTrue(TextFieldOcclusion.CollectScreenRects(rects));

            Assert.AreEqual(1, rects.Count);
        }

        [Test]
        public void AWorldSpaceFieldUsesTheMainCamera()
        {
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0f, 0f, -500f);
            CreateInputField(CreateCanvas(RenderMode.WorldSpace));
            var rects = new List<Rect>();

            Assert.IsTrue(TextFieldOcclusion.CollectScreenRects(rects));

            Assert.AreEqual(1, rects.Count);
        }

        [Test]
        public void AWorldSpaceFieldWithNoCameraToProjectThroughCannotBeLocated()
        {
            CreateInputField(CreateCanvas(RenderMode.WorldSpace));
            var rects = new List<Rect>();

            Assert.IsFalse(TextFieldOcclusion.CollectScreenRects(rects));

            Assert.IsEmpty(rects);
        }

        [Test]
        public void AFieldOnADisabledCanvasIsNotDrawnSoItIsNotLost()
        {
            var canvas = CreateCanvas(RenderMode.WorldSpace);
            CreateInputField(canvas);
            canvas.enabled = false;
            var rects = new List<Rect>();

            Assert.IsTrue(TextFieldOcclusion.CollectScreenRects(rects));

            Assert.IsEmpty(rects);
        }

        [Test]
        public void AnUnlocatableFieldBesideALocatedOneLeavesTextFieldsUnknown()
        {
            CreateInputField(CreateCanvas(RenderMode.ScreenSpaceOverlay));
            CreateInputField(CreateCanvas(RenderMode.WorldSpace));
            m_Platform.AttachGateway(textInput: true);

            OcclusionRectTracker.Flush(m_Platform, ScreenWidth, ScreenHeight);

            Assert.AreEqual(HostGroupState.Unknown, m_Platform.Sent.Single().TextInputState);
        }
    }
}
