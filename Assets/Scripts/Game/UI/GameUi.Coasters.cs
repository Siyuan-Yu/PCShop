using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void OpenCoasters(string id)
        {
            var session = S;
            bool inParty = GameSession.IsBarVisit(session.RunningCityActivity) && !GameSession.IsBarWalkIn(session.RunningCityActivity);
            var match = _ctrl.BarPlayerSeated || inParty ? session.StartCoasters(id) : null;
            if (match == null) { Toast("对方已经离开吧台"); return; }
            string rival = BarName(id);
            string finished = null;
            string priorLead = S.FriendVisit(id);
            int before = S.Relation(id);
            OpenWindow("吧台 · 推杯垫", 0, 0, w =>
            {
                var art = Resources.Load<Texture2D>("EventCg/outing_bar");
                var rail = BuildActivityCgFrame(w.Content, "Walnut", art);
                var wood = rail.gameObject.AddComponent<RawImage>();
                wood.texture = art;
                wood.raycastTarget = false;
                // Keep the entire strip of felt available to the pointer. Only the wood carries controls.
                var header = Ui.FlatPanel(rail, "Scorecard", Ui.FlatWell, Ui.FlatButtonEdge)
                    .rectTransform.Anchor(.244f,.818f,.756f,.957f);
                var portrait = Ui.Rect(header, "Opponent").Anchor(0,.5f,0,.5f,14,-48,-110,-48);
                SocialFace(portrait, id);
                int rivalScore = match.Theirs;
                float response = 0;
                var score = Ui.Label(header, $"<b>{rival}</b>　·　{CoasterMatch.Title(match.Rule)}", 25);
                FitText(score, 17, 25);
                score.rectTransform.Anchor(0,.48f,.518f,1,127,0,0,6);
                var round = Ui.Label(header, "", 20, TextAnchor.MiddleRight, Ui.Accent);
                round.rectTransform.Anchor(.708f,.48f,1,1,0,0,22,6);
                var rules = Ui.Label(header, match.Goal, 20, color: Ui.Dim);
                rules.rectTransform.Anchor(0,0,1,.52f,127,7,20,0);
                FitText(rules,16,20);
                var gold = new Rect(match.Cooperative ? 761 : 397,638,359,358);
                var red = new Rect(26,638,359,358);
                // Match the printed rims on the board to the two scores.
                Text Tally(bool ours)
                {
                    float x = ours ? .533f : .661f;
                    var cell = Ui.Rect(header, "Tally").Anchor(x,.48f,x+.136f,1);
                    var disc = Ui.Rect(cell, "Rim").Anchor(0,.5f,0,.5f,0,-27,-54,-27);
                    MarketArtLayer.Create(disc, "outing_meal", sheet =>
                        sheet.Place(ours ? gold : red, new Vector2(32,32),60,60), 64);
                    var label = Ui.Label(cell, "", 27, color: Ui.Accent);
                    label.rectTransform.Anchor(0,0,1,1,60,0,0,0);
                    return label;
                }
                var surface = Ui.Rect(rail, "Coasters").Anchor(.046f,.248f,.954f,.752f);
                var board = surface.gameObject.AddComponent<LeisureBoardGraphic>();
                board.Coasters = match;
                board.raycastTarget = true;
                var inlays = MarketArtLayer.Create(surface, "outing_meal", board.PrintCoasters, (float)CoasterMatch.Width);
                var mine = Tally(true);
                var theirs = match.Cooperative ? null : Tally(false);
                var slip = Ui.FlatPanel(rail, "Turn", Ui.FlatWell, Ui.FlatButtonEdge).rectTransform
                    .Anchor(.229f,.076f,.752f,.171f);
                var actions = Ui.Row(slip, -1, 10).Fill(12);
                var help = Ui.Size(Ui.Rect(actions, "Controls"), 0, -1, 1);
                void Key(float start, float end, string key, string label, float size)
                {
                    var cell = Ui.Rect(help, "Input").Anchor(start,0,end,1);
                    var cap = Ui.FlatPanel(cell, "Key", Ui.Chrome).rectTransform;
                    cap.Anchor(0,.5f,0,.5f,3,-21,-size-3,-21);
                    Ui.Label(cap, key, 19, TextAnchor.MiddleCenter).rectTransform.Fill();
                    var hint = Ui.Label(cell, label, 20);
                    hint.rectTransform.Anchor(0,0,1,1,size+15,0,3,0);
                    FitText(hint,16,20);
                }
                Key(0,.44f,"左键","按住拖动，松手推出",80);
                Key(.44f,.775f,"W S  /  ↑ ↓","调方向",130);
                Key(.775f,1,"空格","蓄力",78);
                var call = Ui.Label(slip, "", 22, TextAnchor.MiddleCenter, Ui.Accent);
                call.rectTransform.Anchor(.02f,.565f,.98f,.99f);
                FitText(call,17,22);
                call.gameObject.SetActive(false);
                var again = Ui.Size(Ui.Button(actions, "再来一局", () => { w.Close(); OpenCoasters(id); }, 20), 0, -1, 1);
                var hang = Ui.Size(Ui.Button(actions, "一起出去玩", () => { w.Close(); OpenQuickOuting(id); }, 20, Ui.ButtonHot), 0, -1, 1);
                Ui.ButtonArtwork(hang, UiIcon.Walk);
                var leave = Ui.Button(rail, "回吧台", w.Close, 20);
                leave.GetComponent<RectTransform>().Anchor(1,1,1,1,-212,-95,30,29);
                Ui.ButtonArtwork(leave, UiIcon.Door, size: 36);
                again.gameObject.SetActive(false);
                hang.gameObject.SetActive(false);
                Vector3 last = Input.mousePosition;
                bool pressed = false;
                int hits = match.Hits, point = 0;
                void Paint()
                {
                    board.SetVerticesDirty();
                    inlays.SetVerticesDirty();
                    mine.text = match.Cooperative ? $"<b>{match.Mine} / 3</b>" : $"<b>{match.Mine}</b>";
                    if (theirs != null) theirs.text = $"<b>{match.Theirs}</b>";
                    round.text = match.Done && match.Cooperative ? "已结束" : match.Done ? match.Mine == match.Theirs ? "平手" : match.Mine > match.Theirs ? "你赢了" : rival + "赢了"
                        : $"第 {match.Round} / 3 轮";
                    if (match.Done) return;
                    if (match.Scoring && match.Cooperative)
                    {
                        rules.text = match.LastPoint > 0 ? "配合成功！" : match.Hint;
                        return;
                    }
                    if (match.Scoring)
                    {
                        double by = Math.Abs(match.Distance(match.Rival) - match.Distance(match.Player));
                        rules.text = match.LastPoint == 0 ? "两块一样近！" :
                            (match.LastPoint > 0 ? "你" : rival) + (by <= 6 ? "险胜！" : "拿下这一分！") +
                            $"   距靶心  ·  你 {match.Distance(match.Player):0.0}    {rival} {match.Distance(match.Rival):0.0}";
                        return;
                    }
                    rules.text = match.Charging ? "松手推出   ·   金点是落点，红点会碰边反弹"
                        : match.Round == 1 ? match.Goal : match.RivalTurn ? rival + "先推…" : match.Hint;
                }
                Paint();
                w.AnimateContent = dt =>
                {
                    if (session != S || S.CurrentPlace?.Id != match.Bar || !inParty && !_ctrl.BarPlayerSeated) { w.Close(); return; }
                    if (_windows.LastOrDefault() != w || dt <= 0)
                    { match.CancelCharge(); pressed = false; return; }
                    response = Mathf.Max(0, response - dt);
                    float bounce = Mathf.Sin(Mathf.PI * response / .42f);
                    portrait.localRotation = Quaternion.Euler(0, 0, -6 * bounce);
                    portrait.localScale = Vector3.one * (1 + .09f * bounce);
                    if (finished != null) return;
                    Vector3 cursor = Input.mousePosition;
                    if (match.Aiming)
                    {
                        float key = (DirectionalInput.UpHeld ? 1 : 0) - (DirectionalInput.DownHeld ? 1 : 0);
                        if (key != 0) match.Aim(match.Angle + key * Math.Min(.06, dt) * .40);
                        else if ((last != cursor || Input.GetMouseButtonDown(0)) &&
                            RectTransformUtility.ScreenPointToLocalPointInRectangle(surface, cursor, board.canvas.worldCamera, out var local)
                            && surface.rect.Contains(local))
                        {
                            Vector2 uv = Rect.PointToNormalized(surface.rect, local);
                            match.Aim(Math.Atan2(uv.y * 240 - 120, Math.Max(1, uv.x * 760 - 54)));
                            if (Input.GetMouseButtonDown(0)) pressed = true;
                        }
                    }
                    last = cursor;
                    pressed &= Input.GetMouseButton(0);
                    bool charging = match.Charging;
                    match.Step(dt, pressed || Input.GetKey(KeyCode.Space));
                    if (charging && !match.Charging || hits != match.Hits) SoundFx.Play(Sfx.BilliardHit);
                    if (match.Theirs != rivalScore || match.Mine != point || hits != match.Hits) response = .42f;
                    rivalScore = match.Theirs;
                    hits = match.Hits;
                    if (point != match.Mine) SoundFx.Play(Sfx.BilliardPocket);
                    point = match.Mine;
                    if (match.Done)
                    {
                        finished = session.FinishCoasters(match) ?? "对方已离开吧台";
                        var visitor = session.UpcomingFriend(person: id);
                        rules.text = session.FriendVisit(id) is string lead && priorLead != lead
                            ? visitor != null ? $"{rival}介绍了客人  ·  {visitor.Product.Name}  ·  预算 {visitor.Budget}  ·  已记入日程"
                                : lead : session.SharedMemory(id) ?? rival;
                        if (session.Relation(id) > before) UiFx.Pop(header, .05f, .22f);
                        rules.color = Ui.Good;
                        _barPeopleKey = null;
                        if (inParty) _barCounterWindow?.RequestRebuild();
                        help.gameObject.SetActive(false);
                        slip.Anchor(.229f,.049f,.752f,.201f);
                        actions.Anchor(.015f,.08f,.985f,.555f);
                        call.text = finished;
                        call.gameObject.SetActive(true);
                        again.GetComponentInChildren<Text>().text = "再来一局 · " + CoasterMatch.Title(session.NextCoasterRule(id));
                        again.Tip(session.CoasterPreview(id));
                        again.gameObject.SetActive(true);
                        hang.gameObject.SetActive(!session.CityActivityExclusive);
                        if (match.Mine > match.Theirs) SoundFx.Play(Sfx.Success);
                    }
                    Paint();
                };
            }, scrollContent: false, showTitleBar: false, fullScreen: true);
        }
    }
}
