using NUnit.Framework;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class MusicResourceTests
    {
        [TestCase("Opening")]
        [TestCase("Business")]
        [TestCase("Expansion")]
        [TestCase("Expo")]
        [TestCase("Evening")]
        [TestCase("Circuit")]
        [TestCase("Arcade")]
        [TestCase("CardRoom")]
        [TestCase("Fairground")]
        [TestCase("Lakeside")]
        [TestCase("Court")]
        public void MusicLoopIsAvailable(string track) => AssertClip(track, 45, 90);

        [TestCase("Champion")]
        [TestCase("ShopOpen")]
        [TestCase("StockUp")]
        [TestCase("StockDown")]
        public void StingerIsAvailable(string cue) => AssertClip("Stingers/Stinger_" + cue, 3, 12);

        [Test]
        public void ShopArrangementsShareSampleLength()
        {
            var business = AssertClip("Business", 45, 90);
            var expansion = AssertClip("Expansion", 45, 90);
            Assert.That(expansion.samples, Is.EqualTo(business.samples));
        }

        private static AudioClip AssertClip(string path, float minSeconds, float maxSeconds)
        {
            var clip = Resources.Load<AudioClip>("ShopMusic/" + path);
            Assert.That(clip, Is.Not.Null, path);
            Assert.That(clip.channels, Is.EqualTo(2), path);
            Assert.That(clip.frequency, Is.EqualTo(44100), path);
            Assert.That(clip.length, Is.InRange(minSeconds, maxSeconds), path);
            return clip;
        }
    }
}
