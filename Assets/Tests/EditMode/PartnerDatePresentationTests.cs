using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Session;
using PCShopSell.Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Tests
{
    public sealed class PartnerDatePresentationTests
    {
        [TestCase(1280, 720)]
        [TestCase(960, 600)]
        public void EveryResponseFitsTheSharedDateLayout(int width, int height)
        {
            var root = new GameObject("DateLayoutReview", typeof(RectTransform), typeof(Canvas));
            var rect = root.GetComponent<RectTransform>();
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            rect.sizeDelta = new Vector2(width, height);
            try
            {
                var shell = GameUi.BuildDateSceneShell(rect, "约会", true, true);
                var first = Ui.Button(shell.Options, "", null, 17);
                var second = Ui.Button(shell.Options, "", null, 17);
                Ui.Size(first, 0, -1, 1);
                Ui.Size(second, 0, -1, 1);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                Assert.Greater(shell.Stage.rect.height, 300);
                foreach (var person in CityLifeCatalog.People.Where(p => GameSession.IsRomanceCandidate(p.Id)))
                    for (int chapter = 0; chapter < 2; chapter++)
                    {
                        var scene = GameSession.PartnerDateChapterFor(person.Id, chapter);
                        foreach (var pair in new[] { (first, scene.First.Label), (second, scene.Second.Label) })
                        {
                            var text = pair.Item1.GetComponentInChildren<Text>();
                            text.text = pair.Item2;
                            Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1,
                                width + "px " + person.Id + " " + pair.Item2);
                            Assert.GreaterOrEqual(((RectTransform)pair.Item1.transform).rect.height, 36);
                        }
                    }
                var buttons = shell.Options.GetComponentsInChildren<Button>();
                var a = (RectTransform)buttons[0].transform;
                var b = (RectTransform)buttons[1].transform;
                Assert.LessOrEqual(a.anchoredPosition.x + a.rect.width * (1 - a.pivot.x),
                    b.anchoredPosition.x - b.rect.width * b.pivot.x + 1);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase("life_singer")]
        [TestCase("resident_ningxi")]
        public void LongPerformanceKeepsBlinkingWithoutRepeatingTheGesture(string person)
        {
            var root = new GameObject("LongDateReview", typeof(RectTransform));
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(1280, 720);
            try
            {
                var draw = GameUi.BuildPartnerDateShots(rect, person, 0, () => -1, 12, 40);
                draw(12);
                var elbow = root.GetComponentsInChildren<RectTransform>().Single(t => t.name.EndsWith("Elbow", System.StringComparison.Ordinal));
                var angle = elbow.localRotation;
                foreach (float time in new[] { 13.5f, 25.5f, 37.5f })
                {
                    draw(time);
                    var eyes = root.GetComponentsInChildren<SingerEyePatch>();
                    Assert.AreEqual(2, eyes.Length);
                    Assert.IsTrue(eyes.All(eye => eye.color.a > .9f), "长时间演出仍应眨眼：" + time);
                    Assert.Less(Quaternion.Angle(angle, elbow.localRotation), .05f, "不重播抬手动作");
                    draw(time + .4f);
                    Assert.IsTrue(eyes.All(eye => eye.color.a < .01f), "眨眼后应睁开");
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
