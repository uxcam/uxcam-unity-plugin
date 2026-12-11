using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UXCamSDK.Internal;

namespace UXCamSDK.Tests
{
    public class HostGatewayTests
    {
        const float ScreenWidth = 1000f;
        const float ScreenHeight = 2000f;

        static readonly List<Rect> Nothing = new List<Rect>();

        RecordingPlatform m_Platform;

        [SetUp]
        public void SetUp()
        {
            HostGateway.Reset();
            m_Platform = new RecordingPlatform();
        }

        [TearDown]
        public void TearDown() => HostGateway.Reset();

        static List<Rect> At(float x) => new List<Rect> { new Rect(x, 200f, 100f, 100f) };

        void Send(List<Rect> always, List<Rect> textInput = null) =>
            HostGateway.Send(m_Platform, ScreenWidth, ScreenHeight, always, textInput);

        // The two policies are kept the same way, so what holds for one group is checked for both.
        void SendAs(bool textInput, List<Rect> rects)
        {
            if (textInput) Send(Nothing, rects);
            else Send(rects);
        }

        float[] RectsOf(bool textInput, int sent) =>
            textInput ? m_Platform.Sent[sent].TextInput : m_Platform.Sent[sent].Always;

        HostGroupState StateOf(bool textInput, int sent) =>
            textInput ? m_Platform.Sent[sent].TextInputState : m_Platform.Sent[sent].AlwaysState;

        [Test]
        public void NothingIsSentBeforeTheHostIsAttached()
        {
            Send(At(100f));
            HostGateway.LoseTrack(m_Platform);

            Assert.IsEmpty(m_Platform.Sent);
        }

        [Test]
        public void WhatTheAppHidesIsSentWithTheRevisionItAnswers()
        {
            m_Platform.AttachGateway(revision: 7);

            Send(At(100f));

            var sent = m_Platform.Sent.Single();
            Assert.AreEqual(7, sent.Revision);
            Assert.AreEqual(HostGroupState.Complete, sent.AlwaysState);
            Assert.AreEqual(4, sent.Always.Length);
            Assert.AreEqual(0.1f, sent.Always[0], 0.001f);
        }

        [Test]
        public void NothingToHideIsStillAnAnswer()
        {
            m_Platform.AttachGateway();

            Send(Nothing);

            var sent = m_Platform.Sent.Single();
            Assert.AreEqual(HostGroupState.Complete, sent.AlwaysState);
            Assert.IsEmpty(sent.Always);
        }

        [Test]
        public void TextFieldsAreLeftOutUntilTheSdkAsksForThem()
        {
            m_Platform.AttachGateway(textInput: false);

            Send(Nothing, At(300f));

            var sent = m_Platform.Sent.Single();
            Assert.AreEqual(HostGroupState.Omitted, sent.TextInputState);
            Assert.IsEmpty(sent.TextInput);
        }

        [Test]
        public void TextFieldsGoInAGroupOfTheirOwnOnceTheSdkAsks()
        {
            m_Platform.AttachGateway(textInput: true);

            Send(At(100f), At(300f));

            var sent = m_Platform.Sent.Single();
            Assert.AreEqual(HostGroupState.Complete, sent.AlwaysState);
            Assert.AreEqual(0.1f, sent.Always[0], 0.001f);
            Assert.AreEqual(HostGroupState.Complete, sent.TextInputState);
            Assert.AreEqual(0.3f, sent.TextInput[0], 0.001f);
        }

        [Test]
        public void ARequirementThatStopsAskingForTextFieldsLeavesThemOutAgain()
        {
            m_Platform.AttachGateway(revision: 1, textInput: true);
            Send(Nothing, At(300f));

            m_Platform.AttachGateway(revision: 2, textInput: false);
            Send(Nothing, At(300f));

            Assert.AreEqual(HostGroupState.Omitted, m_Platform.Sent[1].TextInputState);
        }

        [Test]
        public void AnOlderRequirementDoesNotReplaceANewerOne()
        {
            m_Platform.AttachGateway(revision: 5, textInput: true);
            m_Platform.AttachGateway(revision: 4, textInput: false);

            Send(Nothing, Nothing);

            var sent = m_Platform.Sent.Single();
            Assert.AreEqual(5, sent.Revision);
            Assert.AreEqual(HostGroupState.Complete, sent.TextInputState);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AnUnchangedFrameIsSentOnce(bool textInput)
        {
            m_Platform.AttachGateway(textInput: textInput);

            SendAs(textInput, At(100f));
            SendAs(textInput, At(100f));

            Assert.AreEqual(1, m_Platform.Sent.Count);
        }

        [Test]
        public void ANewRevisionIsAnsweredEvenWhenNothingMoved()
        {
            m_Platform.AttachGateway(revision: 1);
            Send(At(100f));

            m_Platform.AttachGateway(revision: 2);
            Send(At(100f));

            Assert.AreEqual(new long[] { 1, 2 }, m_Platform.Sent.Select(s => s.Revision).ToArray());
        }

        [Test]
        public void AChangedNativeViewResendsWhatLooksUnchanged()
        {
            m_Platform.AttachGateway();
            Send(new List<Rect> { new Rect(100f, 200f, 100f, 200f) });

            m_Platform.ViewChanged = true;
            Send(new List<Rect> { new Rect(100f, 200f, 100f, 200f) });

            Assert.AreEqual(2, m_Platform.Sent.Count);
            CollectionAssert.AreEqual(m_Platform.Sent[0].Always, m_Platform.Sent[1].Always);
        }

        [Test]
        public void ASnapshotTheBridgeCouldNotHandToTheSdkIsSentAgain()
        {
            m_Platform.AttachGateway();
            m_Platform.Delivers = false;
            Send(At(100f));
            Send(At(100f));
            Assert.AreEqual(2, m_Platform.Sent.Count);

            m_Platform.Delivers = true;
            Send(At(100f));
            Send(At(100f));
            Assert.AreEqual(3, m_Platform.Sent.Count);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EachAnswerAlsoHoldsThePositionsOfFramesThatCanStillBeOnScreen(bool textInput)
        {
            m_Platform.AttachGateway(textInput: textInput);

            SendAs(textInput, At(100f));
            SendAs(textInput, At(200f));
            SendAs(textInput, At(300f));
            SendAs(textInput, At(400f));

            CollectionAssert.AreEqual(new[] { 4, 8, 12, 12 }, Enumerable.Range(0, 4).Select(i => RectsOf(textInput, i).Length).ToArray());
            Assert.AreEqual(0.4f, RectsOf(textInput, 3)[0], 0.001f);
            Assert.AreEqual(0.3f, RectsOf(textInput, 3)[4], 0.001f);
            Assert.AreEqual(0.2f, RectsOf(textInput, 3)[8], 0.001f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WhatStopsMovingIsReportedAloneOnceItsOldFramesHaveLeftTheScreen(bool textInput)
        {
            m_Platform.AttachGateway(textInput: textInput);
            SendAs(textInput, At(100f));
            SendAs(textInput, At(200f));

            SendAs(textInput, At(200f));
            SendAs(textInput, At(200f));
            SendAs(textInput, At(200f));

            CollectionAssert.AreEqual(new[] { 4, 8, 4 }, Enumerable.Range(0, 3).Select(i => RectsOf(textInput, i).Length).ToArray());
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WhatLeavesTheScreenStaysHiddenUntilItsFramesHaveToo(bool textInput)
        {
            m_Platform.AttachGateway(textInput: textInput);
            SendAs(textInput, At(100f));

            SendAs(textInput, Nothing);
            SendAs(textInput, Nothing);
            Assert.AreEqual(1, m_Platform.Sent.Count);

            SendAs(textInput, Nothing);
            Assert.AreEqual(2, m_Platform.Sent.Count);
            Assert.IsEmpty(RectsOf(textInput, 1));
        }

        [Test]
        public void OnlyTheGroupThatCannotBeLocatedIsUnknown()
        {
            m_Platform.AttachGateway(textInput: true);

            Send(At(100f), null);
            m_Platform.AttachGateway(revision: 2, textInput: true);
            Send(null, At(300f));

            Assert.AreEqual(HostGroupState.Complete, m_Platform.Sent[0].AlwaysState);
            Assert.AreEqual(HostGroupState.Unknown, m_Platform.Sent[0].TextInputState);
            Assert.IsEmpty(m_Platform.Sent[0].TextInput);
            Assert.AreEqual(HostGroupState.Unknown, m_Platform.Sent[1].AlwaysState);
            Assert.AreEqual(HostGroupState.Complete, m_Platform.Sent[1].TextInputState);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WhatCannotBeLocatedIsReportedOnce(bool textInput)
        {
            m_Platform.AttachGateway(textInput: textInput);

            SendAs(textInput, null);
            SendAs(textInput, null);

            Assert.AreEqual(1, m_Platform.Sent.Count);
            Assert.AreEqual(HostGroupState.Unknown, StateOf(textInput, 0));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LocatingItAgainAnswersEvenIfThePositionsMatchWhatWasLastSent(bool textInput)
        {
            m_Platform.AttachGateway(textInput: textInput);
            SendAs(textInput, At(100f));

            SendAs(textInput, null);
            SendAs(textInput, At(100f));

            CollectionAssert.AreEqual(
                new[] { HostGroupState.Complete, HostGroupState.Unknown, HostGroupState.Complete },
                Enumerable.Range(0, 3).Select(i => StateOf(textInput, i)).ToArray());
        }

        [Test]
        public void LosingTrackLeavesEveryGroupTheSdkAskedForUnknown()
        {
            m_Platform.AttachGateway(revision: 1, textInput: false);
            HostGateway.LoseTrack(m_Platform);

            m_Platform.AttachGateway(revision: 2, textInput: true);
            HostGateway.LoseTrack(m_Platform);

            Assert.AreEqual(HostGroupState.Unknown, m_Platform.Sent[0].AlwaysState);
            Assert.AreEqual(HostGroupState.Omitted, m_Platform.Sent[0].TextInputState);
            Assert.AreEqual(HostGroupState.Unknown, m_Platform.Sent[1].AlwaysState);
            Assert.AreEqual(HostGroupState.Unknown, m_Platform.Sent[1].TextInputState);
        }

        [Test]
        public void LosingTrackIsReportedOnceUntilSomethingIsLocatedAgain()
        {
            m_Platform.AttachGateway();

            HostGateway.LoseTrack(m_Platform);
            HostGateway.LoseTrack(m_Platform);
            Assert.AreEqual(1, m_Platform.Sent.Count);

            Send(At(100f));
            HostGateway.LoseTrack(m_Platform);
            Assert.AreEqual(3, m_Platform.Sent.Count);
        }

        [Test]
        public void LosingTrackIsReportedAgainForANewRevision()
        {
            m_Platform.AttachGateway(revision: 1);
            HostGateway.LoseTrack(m_Platform);

            m_Platform.AttachGateway(revision: 2);
            HostGateway.LoseTrack(m_Platform);

            Assert.AreEqual(new long[] { 1, 2 }, m_Platform.Sent.Select(s => s.Revision).ToArray());
        }

        [Test]
        public void ABridgeThatCannotBeToldDoesNotThrowIntoTheFlushLoop()
        {
            m_Platform.AttachGateway();
            m_Platform.SendsThatThrow = 1;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Could not tell UXCam"));

            Assert.DoesNotThrow(() => HostGateway.LoseTrack(m_Platform));
        }
    }
}
