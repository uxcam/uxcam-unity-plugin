using System.Reflection;
using NUnit.Framework;

namespace UXCamSDK.Tests
{
    public class UXCamTests
    {
        RecordingPlatform m_Platform;

        [SetUp]
        public void SetUp()
        {
            m_Platform = new RecordingPlatform();
            UsePlatform(m_Platform);
        }

        [TearDown]
        public void TearDown() => UsePlatform(null);

        static void UsePlatform(RecordingPlatform platform) =>
            typeof(UXCam).GetField("s_Platform", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, platform);

        [Test]
        public void ShowingTheScreenAgainHidesNoGestures()
        {
            UXCam.OccludeSensitiveScreen(true);
            UXCam.OccludeSensitiveScreen(false);

            Assert.That(m_Platform.ScreenOcclusions, Is.EqualTo(new[] { (true, true), (false, false) }));
        }

        [Test]
        public void AHiddenScreenCanKeepItsGestures()
        {
            UXCam.OccludeSensitiveScreen(true, hideGestures: false);

            Assert.That(m_Platform.ScreenOcclusions, Is.EqualTo(new[] { (true, false) }));
        }
    }
}
