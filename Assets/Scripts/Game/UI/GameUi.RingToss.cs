using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const string RingTutorialFlag = "tutorial:ringtoss";
        private const string RingControlsHint = "← → 或 A/D 长按转向 · 按住空格或鼠标左键蓄力 · 松开投出";

        private Action<float> BuildRingTossControls(Window window, CityActivity activity, RectTransform stage,
            RectTransform footer, AmusementRideCamera view)
        {
            var session = S;
            var court = view.RingStage;
            int limit = GameSession.RingsPerPerson(activity);
            string[] names = new[] { GameText.Translate("你") }.Concat(activity.Participants.Select(p =>
                session.CityPerson(p.PersonId)?.Name ?? GameText.Translate("同行者"))).ToArray();
            int[] used = new int[names.Length];
            var hits = names.Select(_ => new List<string>()).ToArray();
            var taken = new HashSet<int>();
            var scores = new (Image Fill, Text Name, Image[] Rings, RectTransform Prizes)[names.Length];

            var scoreboard = Ui.FlatPanel(window.Content, "RingScoreboard", Ui.PanelBg).rectTransform;
            scoreboard.Anchor(.028f, .964f, .028f, .964f, 0, -12 - 44 * names.Length, -550, 0);
            Ui.VList(scoreboard, 3, 7);
            for (int i = 0; i < names.Length; i++)
            {
                var plate = Ui.Size(Ui.FlatPanel(scoreboard, "RingPlayer", Ui.PanelBg2), -1, 39);
                var row = Ui.Row(plate.transform, 39, 3);
                row.Fill(4);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var name = Ui.Size(Ui.Label(row, names[i], 16), 90, 31);
                name.resizeTextForBestFit = true; name.resizeTextMinSize = 11; name.resizeTextMaxSize = 17;
                var circles = new Image[limit];
                for (int ring = 0; ring < limit; ring++)
                {
                    circles[ring] = Ui.Size(Ui.Rect(row, "UnusedCircle").gameObject.AddComponent<Image>(), 13, 13);
                    circles[ring].sprite = CircleSprite(); circles[ring].raycastTarget = false;
                    var inside = Ui.Rect(circles[ring].transform, "CircleCentre").Anchor(.21f, .21f, .79f, .79f).gameObject.AddComponent<Image>();
                    inside.sprite = CircleSprite(); inside.raycastTarget = false;
                }
                var icons = Ui.Row(row, 31, 1);
                var prizes = Ui.Size((RectTransform)icons.transform, 0, 31, 1);
                scores[i] = (plate, name, circles, prizes);
            }

            var tray = Ui.FlatPanel(window.Content, "RingPrizeTray", Ui.PanelBg).rectTransform.Anchor(.84f, .89f, .968f, .964f);
            Ui.Label(tray, "◇", 26, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Anchor(.04f, 0, .23f, 1);
            var prizeCount = Ui.Label(tray, "", 20, TextAnchor.MiddleCenter, Ui.Accent);
            prizeCount.rectTransform.Anchor(.23f, 0, .98f, 1);
            var tag = Ui.FlatPanel(stage, "RingGrandPrize", Ui.Chrome).rectTransform;
            tag.GetComponent<Image>().raycastTarget = false;
            Ui.Label(tag, GameText.Translate("大奖"), 17, TextAnchor.MiddleCenter, Ui.ChromeGold).rectTransform.Fill(2);
            var aimSuccess = Ui.Label(stage, "✓", 27, TextAnchor.MiddleCenter, new Color(.28f, .84f, .29f));
            aimSuccess.raycastTarget = false;
            aimSuccess.gameObject.SetActive(false);

            var bar = Ui.FlatPanel(window.Content, "RingCharge", Ui.Chrome).rectTransform.Anchor(.29f, .103f, .71f, .154f);
            var track = Ui.FlatPanel(bar, "RingRange", Ui.ChromeButton).rectTransform.Anchor(.045f, .54f, .955f, .85f);
            var fill = Ui.FlatPanel(track, "RingRangeFill", Ui.ChromeGold).rectTransform;
            string[] distances = { "近", "中", "远" };
            for (int i = 0; i < distances.Length; i++)
            {
                float x = .065f + i * .435f;
                Ui.Label(bar, GameText.Translate(distances[i]), 16, TextAnchor.MiddleCenter, Ui.ChromeInk)
                    .rectTransform.Anchor(x - .05f, 0, x + .05f, .51f);
            }
            var hint = Ui.Label(footer, GameText.Translate(RingControlsHint), 18, color: Ui.ChromeInk);
            hint.resizeTextForBestFit = true; hint.resizeTextMinSize = 12; hint.resizeTextMaxSize = 18;
            hint.rectTransform.Anchor(.016f, .46f, .58f, .96f);
            var footerResult = Ui.Label(footer, "", 17, color: Ui.ChromeGold);
            footerResult.rectTransform.Anchor(.016f, .03f, .58f, .46f);
            footerResult.gameObject.SetActive(false);
            var remaining = Ui.Label(footer, "", 19, TextAnchor.MiddleRight, Ui.ChromeGold);
            remaining.rectTransform.Anchor(.58f, 0, .745f, 1);
            var status = Ui.FlatPanel(stage, "RingResult", Ui.Chrome).rectTransform;
            status.gameObject.SetActive(false);
            var statusText = Ui.Label(status, "", 18, TextAnchor.MiddleCenter, Ui.ChromeInk);
            statusText.rectTransform.Fill(6);
            statusText.resizeTextForBestFit = true; statusText.resizeTextMinSize = 14; statusText.resizeTextMaxSize = 18;
            var banner = Ui.FlatPanel(stage, "RingGrandWin", Ui.ButtonHot).rectTransform.Anchor(.27f, .76f, .73f, .86f);
            banner.gameObject.SetActive(false);
            Ui.Label(banner, GameText.Format("套中大奖！获得「{0}」", RingPrizeName(GameSession.RingGrandPrize)),
                23, TextAnchor.MiddleCenter, Ui.ChromeInk).rectTransform.Fill(5);
            var sparks = new RectTransform[12];
            for (int i = 0; i < sparks.Length; i++)
            {
                var spark = Ui.Rect(stage, "GoldenConfetti").gameObject.AddComponent<Image>();
                spark.color = i % 2 == 0 ? Ui.ChromeGold : new Color(1, .86f, .46f);
                spark.raycastTarget = false;
                spark.gameObject.SetActive(false);
                sparks[i] = spark.rectTransform;
            }

            float angle = 0, priorAxis = 0, charge = .5f, chargeCycle = 0, lastRange = .5f;
            float idle = 0, flightAge = 2f, feedbackAge = 4f, prizeAge = 1f;
            int chargeInput = 0, flyingPerson = 0, projectedHit = -1;
            bool keyboard = true, finalToss = false, skipQueued = false;
            Vector2 previousMouse = Input.mousePosition;
            RectTransform tutorial = null, flyingIcon = null;
            RingThrowResult lastThrow = default;
            var skip = Ui.Button(footer, GameText.Translate("快进同伴"), () => skipQueued = true, 17, Ui.ButtonSecondary);
            ((RectTransform)skip.transform).Anchor(.761f, .15f, .921f, .85f);
            var help = Ui.Button(footer, "?", ShowTutorial, 20, Ui.ButtonBg);
            ((RectTransform)help.transform).Anchor(.935f, .15f, .980f, .85f);

            foreach (var record in GameSession.RingThrowHistory(activity))
            {
                AddRecord(record.Person, record.Item, record.Prize);
                court.Restore(record);
            }
            UpdateBoard();
            remaining.text = GameText.Format("剩余 {0} 圈", Math.Max(0, limit - used[0]));
            skip.interactable = GameSession.RingNextPerson(activity, used) > 0;
            fill.Anchor(0, 0, charge, 1);
            view.RenderRing(angle, 0, 0, false);
            int initialGrand = GameSession.RingTossLayout.Count - 1;
            tag.gameObject.SetActive(!taken.Contains(initialGrand));
            Project(tag, court.ItemPoint(initialGrand) + Vector3.up * .63f, 68, 27);
            if (!session.Flags.Contains(RingTutorialFlag)) ShowTutorial();

            return dt =>
            {
                if (tutorial != null) { view.RenderRing(angle, dt, 0, false); return; }
                if (dt <= 0) return;

                int next = GameSession.RingNextPerson(activity, used);
                if (flightAge < .8f)
                {
                    if (next > 0 && Input.GetKeyDown(KeyCode.Space)) skipQueued = true;
                    flightAge = Mathf.Min(.8f, flightAge + dt);
                    court.AnimateThrow(flightAge);
                    if (flightAge >= .8f) ShowFeedback();
                }
                else
                {
                    if (next == 0) { skipQueued = false; ReadPlayerInput(dt); }
                    if (next > 0)
                    {
                        idle += dt;
                        if (skipQueued || Input.GetKeyDown(KeyCode.Space)) { skipQueued = false; ThrowCompanions(skipAll: true); }
                        else if (idle >= .05f) ThrowCompanions(skipAll: false);
                    }
                    if (next < 0 && finalToss && feedbackAge >= (lastThrow.Kind == RingThrowKind.Hit ? .72f : 3f))
                    {
                        if (!FinishActivityBeforeShowingSettlement(activity.Id, () => session.FinishManualCityActivity(activity.Id))) return;
                        var frame = CopySportFrame(view.Texture);
                        window.Close();
                        ShowSportReceipt(session, activity, frame, GameText.Translate("投圈结束"), "");
                        return;
                    }
                    if (next < 0 && !finalToss)
                    {
                        finalToss = true;
                        feedbackAge = 4;
                    }
                }
                feedbackAge += dt;
                prizeAge += dt;
                next = GameSession.RingNextPerson(activity, used);
                bool aiming = next == 0 && flightAge >= .8f;
                var point = LandingPoint(charge);
                var prediction = aiming ? GameSession.ClassifyRing(point.x, point.y, taken) : default;
                projectedHit = aiming && prediction.Kind == RingThrowKind.Hit ? prediction.ItemIndex : -1;
                court.Aim(angle, point, projectedHit, aiming);
                bar.gameObject.SetActive(aiming);
                fill.Anchor(0, 0, charge, 1);
                hint.text = next > 0 ? GameText.Format("轮到{0}…", names[next]) : GameText.Translate(RingControlsHint);
                remaining.text = GameText.Format("剩余 {0} 圈", Math.Max(0, limit - used[0]));
                skip.interactable = next > 0 && !skipQueued;
                help.interactable = flightAge >= .8f && chargeInput == 0;
                float push = CanAnimateUi && flightAge < .25f ? .03f * Mathf.Sin(Mathf.PI * flightAge / .25f) : 0;
                AnimateReward();
                view.RenderRing(angle, dt, push, CanAnimateUi);
                int grand = GameSession.RingTossLayout.Count - 1;
                tag.gameObject.SetActive(!taken.Contains(grand));
                Project(tag, court.ItemPoint(grand) + Vector3.up * .63f, 68, 27);
                aimSuccess.gameObject.SetActive(projectedHit >= 0);
                if (projectedHit >= 0) Project(aimSuccess.rectTransform, court.ItemPoint(projectedHit) + Vector3.up * .40f, 35, 33);
                status.gameObject.SetActive(feedbackAge < 3f);
                footerResult.gameObject.SetActive(feedbackAge < 3f);
                if (feedbackAge < 3f)
                {
                    Project(status, new Vector3((float)lastThrow.X, .58f, (float)lastThrow.Z), 325, 34);
                    statusText.canvasRenderer.SetAlpha(Mathf.Clamp01((3 - feedbackAge) / .28f));
                    status.GetComponent<Image>().canvasRenderer.SetAlpha(Mathf.Clamp01((3 - feedbackAge) / .28f));
                }
            };

            void ReadPlayerInput(float dt)
            {
                Vector2 mouse = Input.mousePosition;
                if (chargeInput == 0)
                {
                    float axis = DirectionalInput.Horizontal;
                    if (axis != priorAxis)
                    {
                        priorAxis = axis;
                        idle = 0;
                        if (axis != 0) keyboard = true;
                    }
                    else if ((mouse - previousMouse).sqrMagnitude > 4 && PointerOnStage(mouse, out var pointer))
                    {
                        if (court.TryPointerAim(pointer, out float target)) { angle = target; keyboard = false; }
                        previousMouse = mouse;
                    }
                    if (keyboard && axis != 0)
                    {
                        float gain = Mathf.Lerp(35, 90, Mathf.Clamp01(idle / .50f));
                        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) gain *= .30f;
                        angle = Mathf.Clamp(angle + axis * gain * dt, -60, 60);
                        idle += dt;
                    }
                    if (Input.GetKeyDown(KeyCode.Space)) chargeInput = 1;
                    else if (Input.GetMouseButtonDown(0) && PointerOnStage(mouse, out _)) chargeInput = 2;
                    if (chargeInput != 0) { previousMouse = mouse; chargeCycle = 0; charge = 0; }
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) { chargeInput = 0; charge = lastRange; return; }
                if (chargeInput == 1 ? !Input.GetKey(KeyCode.Space) : !Input.GetMouseButton(0))
                {
                    chargeInput = 0;
                    lastRange = charge;
                    Vector2 at = LandingPoint(charge);
                    if (session.ThrowParkRing(activity.Id, at.x, at.y) is RingThrowResult result) StartThrow(0, result);
                    return;
                }
                // Split long frames so a small green window cannot be stepped over at low frame rates.
                int steps = Mathf.Max(1, Mathf.CeilToInt(dt / .008f));
                for (int i = 0; i < steps; i++)
                {
                    Vector2 at = LandingPoint(charge);
                    bool green = GameSession.ClassifyRing(at.x, at.y, taken).Kind == RingThrowKind.Hit;
                    chargeCycle = Mathf.Repeat(chargeCycle + dt / steps * (green ? .25f : .50f), 2f);
                    charge = Mathf.PingPong(chargeCycle, 1);
                }
            }

            Vector2 LandingPoint(float amount)
            {
                float reach = Mathf.Lerp((float)GameSession.RingMinDistance, (float)GameSession.RingMaxDistance, amount);
                float heading = angle * Mathf.Deg2Rad;
                return new Vector2(Mathf.Sin(heading), Mathf.Cos(heading)) * reach;
            }

            bool PointerOnStage(Vector2 mouse, out Vector2 viewport)
            {
                viewport = default;
                if (RectTransformUtility.RectangleContainsScreenPoint(scoreboard, mouse)
                    || RectTransformUtility.RectangleContainsScreenPoint(tray, mouse)
                    || RectTransformUtility.RectangleContainsScreenPoint(bar, mouse)
                    || !RectTransformUtility.RectangleContainsScreenPoint(stage, mouse)) return false;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, mouse, null, out var local)) return false;
                viewport = Rect.PointToNormalized(stage.rect, local);
                return true;
            }

            void ThrowCompanions(bool skipAll)
            {
                if (tutorial != null || flightAge < .8f || _windows.LastOrDefault() != window) return;
                int person = GameSession.RingNextPerson(activity, used);
                while (person > 0 && session.ThrowCompanionParkRing(activity.Id) is RingThrowResult result)
                {
                    AddRecord(person, result.PrizeId == null ? -1 : result.ItemIndex, result.PrizeId);
                    int next = GameSession.RingNextPerson(activity, used);
                    if (!skipAll || next <= 0) { StartThrow(person, result, recorded: true); return; }
                    court.Restore((person, result.PrizeId == null ? -1 : result.ItemIndex, result.PrizeId, result.X, result.Z));
                    person = next;
                }
            }

            void AddRecord(int person, int item, string prize)
            {
                used[person]++;
                if (item >= 0) taken.Add(item);
                if (prize != null) hits[person].Add(prize);
            }

            void StartThrow(int person, RingThrowResult result, bool recorded = false)
            {
                if (!recorded) AddRecord(person, result.PrizeId == null ? -1 : result.ItemIndex, result.PrizeId);
                finalToss = GameSession.RingNextPerson(activity, used) < 0;
                if (flyingIcon != null)
                {
                    court.RemovePrize(lastThrow.ItemIndex);
                    Kill.It(flyingIcon.gameObject);
                    flyingIcon = null;
                }
                lastThrow = result;
                flyingPerson = person;
                idle = 0;
                feedbackAge = 4;
                flightAge = CanAnimateUi ? 0 : .8f;
                court.Launch(person, result, CanAnimateUi);
                if (!CanAnimateUi) ShowFeedback();
            }

            void ShowFeedback()
            {
                UpdateBoard();
                feedbackAge = 0;
                string text = RingResultText(lastThrow, flyingPerson == 0 ? null : names[flyingPerson]);
                statusText.text = footerResult.text = text;
                if (lastThrow.PrizeId == null) { SoundFx.Play(Sfx.BasketBounce); return; }
                prizeAge = 0;
                SoundFx.Play(lastThrow.PrizeId == GameSession.RingGrandPrize ? Sfx.Success : Sfx.Coin);
                if (flyingPerson == 0 && CanAnimateUi) flyingIcon = FillItemPortrait(stage, lastThrow.PrizeId);
                else court.RemovePrize(lastThrow.ItemIndex);
            }

            void AnimateReward()
            {
                if (flyingIcon != null)
                {
                    float time = Mathf.SmoothStep(0, 1, Mathf.Clamp01(prizeAge / .5f));
                    if (time >= 1)
                    {
                        court.RemovePrize(lastThrow.ItemIndex);
                        Kill.It(flyingIcon.gameObject);
                        flyingIcon = null;
                    }
                    else
                    {
                        court.LiftPrize(lastThrow.ItemIndex, Mathf.Clamp01(time * 3));
                        var at = court.Project(court.ItemPoint(lastThrow.ItemIndex) + Vector3.up * .48f);
                        var world = stage.InverseTransformPoint(tray.TransformPoint(tray.rect.center));
                        Vector2 target = Rect.PointToNormalized(stage.rect, world);
                        Vector2 path = Vector2.Lerp(at, target, time) + Vector2.up * (.12f * Mathf.Sin(time * Mathf.PI));
                        PlaceAt(flyingIcon, path, 48, 48);
                        flyingIcon.gameObject.SetActive(time > .16f);
                    }
                }
                bool grandWin = lastThrow.PrizeId == GameSession.RingGrandPrize && feedbackAge < 2f;
                banner.gameObject.SetActive(grandWin);
                for (int i = 0; i < sparks.Length; i++)
                {
                    bool visible = grandWin && CanAnimateUi && feedbackAge < .9f;
                    sparks[i].gameObject.SetActive(visible);
                    if (!visible) continue;
                    float phase = Mathf.Clamp01(feedbackAge / .9f), turn = i * Mathf.PI * 2 / sparks.Length;
                    var point = new Vector2(.5f + Mathf.Cos(turn) * .27f * phase, .81f + Mathf.Sin(turn) * .16f * phase - phase * phase * .07f);
                    PlaceAt(sparks[i], point, 8, 4);
                    sparks[i].localRotation = Quaternion.Euler(0, 0, i * 29 + phase * 185);
                }
            }

            void UpdateBoard()
            {
                int next = GameSession.RingNextPerson(activity, used);
                for (int i = 0; i < scores.Length; i++)
                {
                    var score = scores[i];
                    var surface = i == next ? Ui.SelectionSurface : Ui.PanelBg2;
                    score.Fill.color = surface;
                    score.Name.color = i == next ? Ui.Accent : Ui.TextColor;
                    for (int j = 0; j < score.Rings.Length; j++)
                    {
                        score.Rings[j].color = j < used[i] ? Ui.Accent : Ui.Dim;
                        score.Rings[j].transform.GetChild(0).gameObject.SetActive(j >= used[i]);
                        score.Rings[j].transform.GetChild(0).GetComponent<Image>().color = surface;
                    }
                    Ui.Clear(score.Prizes);
                    foreach (var group in hits[i].GroupBy(id => id))
                    {
                        var portrait = ItemPortrait(score.Prizes, group.Key, 26);
                        if (group.Count() > 1) Ui.Label(portrait, "×" + group.Count(), 12, TextAnchor.LowerRight, Ui.Accent).rectTransform.Fill();
                    }
                }
                prizeCount.text = GameText.Format("奖品 {0} 件", hits[0].Count);
            }

            void ShowTutorial()
            {
                if (tutorial != null || _windows.LastOrDefault() != window) return;
                tutorial = Ui.Panel(window.Content, "RingTutorial", new Color(0, 0, 0, .57f)).rectTransform.Fill();
                var paper = Ui.FlatPanel(tutorial, "RingTutorialCard", Ui.PanelBg).rectTransform.Anchor(.25f, .31f, .75f, .70f);
                Ui.VList(paper, 10, 17);
                Line(paper, GameText.Translate("怎样投圈"), 25, Ui.Accent);
                var row = Ui.Row(paper, 112, 9);
                foreach (var (symbol, text) in new[] { ("←  →", "长按转动方向"), ("◉  ━", "按住空格或左键蓄力"), ("◎  ✓", "松手投圈") })
                {
                    var panel = Ui.Size(Ui.FlatPanel(row, "RingTutorialStep", Ui.PanelBg2), 0, 105, 1);
                    Ui.Label(panel.transform, symbol, 30, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Anchor(0, .47f, 1, 1);
                    Ui.Label(panel.transform, GameText.Translate(text), 17, TextAnchor.MiddleCenter).rectTransform.Anchor(0, 0, 1, .48f);
                }
                Para(paper, GameText.Translate("绿圈时松手必定套中。套中哪件就带走哪件。"), 18, Ui.TextColor);
                Ui.Size(Ui.Button(paper, GameText.Translate("开始"), () =>
                {
                    session.Flags.Add(RingTutorialFlag);
                    tutorial.gameObject.SetActive(false);
                    Kill.It(tutorial.gameObject);
                    tutorial = null;
                }, 20, Ui.ButtonHot), -1, 44);
            }

            void Project(RectTransform rect, Vector3 local, float width, float height) => PlaceAt(rect, court.Project(local), width, height);

            static void PlaceAt(RectTransform rect, Vector2 point, float width, float height)
            {
                float x = Mathf.Clamp(point.x, .10f, .90f), y = Mathf.Clamp(point.y, .08f, .92f);
                rect.Anchor(x, y, x, y, -width / 2, -height / 2, -width / 2, -height / 2);
            }
        }

        private static string RingPrizeName(string id) => GameText.Translate(GameSession.RingPrizeTitle(id));

        private static string RingResultText(RingThrowResult result, string companion)
        {
            if (result.Kind == RingThrowKind.Miss) return GameText.Translate("落空了，这一片没有物品");
            var item = GameSession.RingTossLayout[result.ItemIndex];
            string name = RingPrizeName(item.Id);
            if (result.Kind == RingThrowKind.Hit)
            {
                if (companion != null) return GameText.Format("{0}套中「{1}」", companion, name);
                return GameText.Format(item.Grand ? "套中大奖！获得「{0}」" : "套中了！获得「{0}」", name);
            }
            double x = result.X - item.X, z = result.Z - item.Z;
            string direction = Math.Abs(x) >= Math.Abs(z) ? x < 0 ? "左边" : "右边" : z < 0 ? "前面" : "后面";
            return GameText.Format(result.Kind == RingThrowKind.NearMiss ? "圈落在「{0}」的{1}，差一点" : "圈落在「{0}」的{1}",
                name, GameText.Translate(direction));
        }
    }
}
