using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UXCamSDK.Internal;

namespace UXCamSDK.Tests
{
    public class OcclusionRectTrackerTests
    {
        const float ScreenWidth = 1000f;
        const float ScreenHeight = 2000f;

        RecordingPlatform m_Platform;
        int m_TextFieldSearches;

        [SetUp]
        public void SetUp()
        {
            OcclusionRectTracker.Reset();
            HostGateway.Reset();
            m_Platform = new RecordingPlatform();
            m_TextFieldSearches = 0;
        }

        [TearDown]
        public void TearDown()
        {
            OcclusionRectTracker.Reset();
            HostGateway.Reset();
        }

        void HideARectInCode() => OcclusionRectTracker.SetManualRects("test", new[] { new Rect(100f, 200f, 100f, 100f) });

        bool OneTextField(List<Rect> rects)
        {
            m_TextFieldSearches++;
            rects.Add(new Rect(300f, 200f, 100f, 100f));
            return true;
        }

        void Flush(Func<List<Rect>, bool> locateTextFields = null) =>
            OcclusionRectTracker.Flush(m_Platform, ScreenWidth, ScreenHeight, locateTextFields ?? OneTextField);

        [Test]
        public void AFlushAttachesUnityWhenUXCamWasNotStartedFromUnity()
        {
            Flush();
            Flush();

            Assert.AreEqual(1, m_Platform.Attaches);
        }

        [Test]
        public void WhatTheAppHidesGoesInTheAlwaysGroup()
        {
            m_Platform.AttachGateway();
            HideARectInCode();

            Flush();

            Assert.AreEqual(4, m_Platform.Sent.Single().Always.Length);
        }

        [Test]
        public void TextFieldsAreOnlyLookedForWhileTheSdkAsks()
        {
            m_Platform.AttachGateway(revision: 1, textInput: false);
            Flush();
            Assert.AreEqual(0, m_TextFieldSearches);

            m_Platform.AttachGateway(revision: 2, textInput: true);
            Flush();

            Assert.AreEqual(1, m_TextFieldSearches);
            Assert.AreEqual(4, m_Platform.Sent[1].TextInput.Length);
            Assert.IsEmpty(m_Platform.Sent[1].Always);
        }

        [Test]
        public void ARectThatIsNotANumberIsLeftOut()
        {
            m_Platform.AttachGateway();
            OcclusionRectTracker.SetManualRects("test", new[] { new Rect(float.NaN, 200f, 100f, 100f) });

            Flush();
            Flush();

            Assert.IsEmpty(m_Platform.Sent.Single().Always);
        }

        [Test]
        public void AFinderThatThrowsLeavesTextFieldsUnknownAndLogsOnce()
        {
            m_Platform.AttachGateway(textInput: true);
            HideARectInCode();
            LogAssert.Expect(LogType.Error, new Regex("Could not locate text fields"));

            Flush(rects => throw new InvalidOperationException("broken field"));
            Flush(rects => throw new InvalidOperationException("broken field"));

            var sent = m_Platform.Sent.Single();
            Assert.AreEqual(HostGroupState.Unknown, sent.TextInputState);
            Assert.AreEqual(HostGroupState.Complete, sent.AlwaysState);
            Assert.AreEqual(4, sent.Always.Length);
        }

        [Test]
        public void AnExceptionInTheFlushLosesTrackInsteadOfEscaping()
        {
            m_Platform.AttachGateway();
            HideARectInCode();
            m_Platform.SendsThatThrow = 1;
            LogAssert.Expect(LogType.Error, new Regex("Could not update occlusion rects"));

            Assert.DoesNotThrow(() => OcclusionRectTracker.FlushOrLoseTrack(m_Platform, ScreenWidth, ScreenHeight));

            Assert.AreEqual(HostGroupState.Unknown, m_Platform.Sent.Single().AlwaysState);
        }
    }
}
