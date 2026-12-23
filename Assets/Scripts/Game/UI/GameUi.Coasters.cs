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
            OpenWindow("吧台 · 推杯垫", 846, 565, w =>
            {
                var header = Ui.Size(Ui.Row(w.Content, 58, 10), -1, 58);
                SocialFace(Ui.Size(Ui.Rect(header, "Opponent"), 54, 54), id);
                var score = Ui.Size(Ui.Label(header, "", 22, color: Ui.Accent), 0, 52, 1);
                score.fontStyle = FontStyle.Bold;
                var round = Ui.Size(Ui.Label(header, "", 17, TextAnchor.MiddleRight, Ui.Dim), 188, 52);
                var rules = Ui.Size(Ui.Label(w.Content, "你用金边杯垫。停得更靠近靶心就得 1 分，也可以把红杯垫撞开。", 17, color: Ui.Dim), -1, 42);
                var rail = Ui.Size(Ui.FlatPanel(w.Content, "Walnut", new Color32(111, 71, 41, 255)), -1, 254);
                var surface = Ui.Rect(rail.transform, "Coasters").Fill(8);
                var board = surface.gameObject.AddComponent<LeisureBoardGraphic>();
                board.Coasters = match;
                board.raycastTarget = true;
                var power = Ui.CapacityBar(w.Content, 0, Ui.ButtonHot, -1, 12).rectTransform;
                var call = Ui.Size(Ui.Label(w.Content, "", 18, TextAnchor.MiddleCenter, Ui.Accent), -1, 44);
                var actions = Ui.Row(w.Content, 44, 8);
                var help = Ui.Size(Ui.Label(actions, "按住左键蓄力，拖动瞄准，松开推出  ·  W/S 或 ↑↓ 调方向，空格蓄力", 16, color: Ui.Dim), 0, 44, 1);
                var again = Ui.Size(Ui.Button(actions, "再来一局", () => { w.Close(); OpenCoasters(id); }, 17), 0, 42, 1);
                var hang = Ui.Size(Ui.Button(actions, "一起出去玩", () => { w.Close(); OpenQuickOuting(id); }, 17, Ui.ButtonHot), 0, 42, 1);
                Ui.Size(Ui.Button(actions, "回吧台", w.Close, 17), 104, 42);
                again.gameObject.SetActive(false);
                hang.gameObject.SetActive(false);
                Vector3 last = Input.mousePosition;
                bool pressed = false;
                int hits = match.Hits, point = 0;
                void Paint()
                {
                    board.SetVerticesDirty();
                    score.text = $"你  {match.Mine}   比   {match.Theirs}  {rival}";
                    round.text = match.Done ? match.Mine == match.Theirs ? "平手" : match.Mine > match.Theirs ? "你赢了" : rival + "赢了"
                        : $"第 {match.Round} / 3 轮";
                    power.Anchor(0, 0, (float)match.Power, 1);
                    if (match.Scoring)
                    {
                        double by = Math.Abs(match.Distance(match.Rival) - match.Distance(match.Player));
                        call.text = match.LastPoint == 0 ? "两块一样近！" :
                            (match.LastPoint > 0 ? "你" : rival) + (by <= 6 ? "险胜！" : "拿下这一分！") +
                            $"   距靶心  ·  你 {match.Distance(match.Player):0.0}    {rival} {match.Distance(match.Rival):0.0}";
                        return;
                    }
                    call.text = finished ?? (match.RivalTurn ? rival + "先推…"
                        : match.Charging ? "松手推出 · 金点是预计落点，红点表示会碰边反弹" : match.Aiming ? "轮到你了，试着把红杯垫顶出去" : "看它停在哪儿…");
                }
                Paint();
                w.RefreshContent = () =>
                {
                    if (session != S || S.CurrentPlace?.Id != match.Bar || !inParty && !_ctrl.BarPlayerSeated) { w.Close(); return; }
                    if (_windows.LastOrDefault() != w || !Application.isFocused)
                    { match.CancelCharge(); pressed = false; return; }
                    if (finished != null) return;
                    Vector3 cursor = Input.mousePosition;
                    if (match.Aiming)
                    {
                        float key = (DirectionalInput.UpHeld ? 1 : 0) - (DirectionalInput.DownHeld ? 1 : 0);
                        if (key != 0) match.Aim(match.Angle + key * Math.Min(.06, Time.unscaledDeltaTime) * .40);
                        else if ((last != cursor || Input.GetMouseButtonDown(0)) &&
                            RectTransformUtility.ScreenPointToLocalPointInRectangle(surface, cursor, null, out var local)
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
                    match.Step(Time.unscaledDeltaTime, pressed || Input.GetKey(KeyCode.Space));
                    if (charging && !match.Charging || hits != match.Hits) SoundFx.Play(Sfx.BilliardHit);
                    hits = match.Hits;
                    if (point != match.Mine) SoundFx.Play(Sfx.BilliardPocket);
                    point = match.Mine;
                    if (match.Done)
                    {
                        finished = session.FinishCoasters(match) ?? "对方已离开吧台";
                        var visitor = session.UpcomingFriend(person: id);
                        rules.text = session.FriendVisit(id) is string lead && priorLead != lead
                            ? visitor != null ? $"{rival}介绍了客人  ·  {visitor.Product.Name}  ·  预算 {visitor.Budget}  ·  已记入日程"
                                : rival + "说，“" + lead + "”" : session.SharedMemory(id) ?? rival;
                        if (session.Relation(id) > before) UiFx.Pop(header, .05f, .22f);
                        rules.color = Ui.Good;
                        _barPeopleKey = null;
                        if (inParty) _barCounterWindow?.RequestRebuild();
                        help.gameObject.SetActive(false);
                        again.gameObject.SetActive(true);
                        hang.gameObject.SetActive(!session.CityActivityExclusive);
                        if (match.Mine > match.Theirs) SoundFx.Play(Sfx.Success);
                    }
                    Paint();
                };
            }, scrollContent: false);
        }
    }
}
