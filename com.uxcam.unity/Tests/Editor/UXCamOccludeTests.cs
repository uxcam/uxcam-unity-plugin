using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UXCamSDK.Internal;

namespace UXCamSDK.Tests
{
    public class UXCamOccludeTests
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

        void Flush() => OcclusionRectTracker.Flush(m_Platform, ScreenWidth, ScreenHeight);

        // Edit mode does not run OnEnable, which is where the component registers itself.
        static UXCamOcclude Occlude(RenderMode canvasMode)
        {
            var element = new GameObject("Secret", typeof(RectTransform));
            element.transform.SetParent(TextFieldOcclusionTests.CreateCanvas(canvasMode).transform, false);
            TextFieldOcclusionTests.Place(element.transform);

            var occlude = element.AddComponent<UXCamOcclude>();
            typeof(UXCamOcclude).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(occlude, null);
            return occlude;
        }

        [Test]
        public void AnOccludeComponentOnAnOverlayCanvasIsSentWithItsPadding()
        {
            Occlude(RenderMode.ScreenSpaceOverlay);
            m_Platform.AttachGateway();

            Flush();

            var sent = m_Platform.Sent.Single();
            Assert.AreEqual(HostGroupState.Complete, sent.AlwaysState);
            Assert.AreEqual((300f + 2f * UXCamOcclude.DefaultPadding) / ScreenWidth, sent.Always[2], 0.001f);
            Assert.AreEqual((100f + 2f * UXCamOcclude.DefaultPadding) / ScreenHeight, sent.Always[3], 0.001f);
        }

        [Test]
        public void AnOccludeComponentWithNoCameraToProjectThroughLeavesWhatTheAppHidesUnknown()
        {
            Occlude(RenderMode.WorldSpace);
            m_Platform.AttachGateway();
            LogAssert.Expect(LogType.Warning, new Regex("no camera to project it through"));

            Flush();
            Flush();

            Assert.AreEqual(HostGroupState.Unknown, m_Platform.Sent.Single().AlwaysState);
        }

        [Test]
        public void AnOccludeComponentOnADisabledCanvasHidesNothing()
        {
            var occlude = Occlude(RenderMode.WorldSpace);
            occlude.GetComponentInParent<Canvas>().enabled = false;
            m_Platform.AttachGateway();

            Flush();

            var sent = m_Platform.Sent.Single();
            Assert.AreEqual(HostGroupState.Complete, sent.AlwaysState);
            Assert.IsEmpty(sent.Always);
        }
    }
}
