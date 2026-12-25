using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static readonly CompanyDepartment[] BuildingFloors = {
            CompanyDepartment.Finance, CompanyDepartment.Research, CompanyDepartment.Personnel,
            CompanyDepartment.Marketing, CompanyDepartment.Operations
        };
        private static readonly string[] RoomArt = { "personnel", "research", "finance", "operations", "marketing" };
        private static readonly float[] DeskX = { .118f, .269f, .418f, .581f, .731f, .881f };
        private RectTransform _departmentOverlay, _departmentAnchor, _departmentHighlight;
        private static Sprite _companyCircle, _companyDashedCircle;

        private void BuildCompanyBuilding(Transform parent, Window window, CompanyGovernance g, UiReveal reveal)
        {
            var company = S.CompanyRecordFor(g.Ticker);
            var strip = Ui.Row(parent, 47, 7);
            Ui.Size(Ui.Button(strip, GameText.Format("总经理 · {0}", S.GovernanceManagerName(g)),
                () => OpenCompanyAppointment(window, g, company, true), 17, Ui.ButtonSecondary,
                S.CompanyOperationBlocker(g) == null), 300, 46).Tip(GameText.Translate(GameSession.CompanySpecialtyName(g.GmSpecialty)));
            if (company != null)
            {
                Ui.Size(Ui.Button(strip, GameText.Translate("店长"), () => OpenCompanyStoreAppointments(window, g, company), 17), 123, 46);
                Ui.Size(Ui.Button(strip, GameText.Translate(_companyRosterOpen ? "公司大楼" : "员工名册"), () =>
                {
                    _companyRosterOpen = !_companyRosterOpen;
                    _companyPageMotion = !_companyRosterOpen;
                    CloseDepartmentPopover();
                    window.Rebuild();
                }, 17), 145, 46);
            }
            if (_companyRosterOpen && company != null) { BuildCompanyRoster(parent, window, company); return; }

            var split = Ui.Row(parent, -1, 9);
            split.GetComponent<LayoutElement>().flexibleHeight = 1;
            var building = Ui.Rect(split, "CompanyBuilding");
            Ui.Size(building, 0, -1, 3.45f);
            Ui.VList(building, 0, 0);
            var idle = CanAnimateUi ? building.gameObject.AddComponent<CompanyBuildingIdleMotion>() : null;
            var roof = Ui.Row(building, 26, 0);
            Ui.Size(Ui.Rect(roof, "DepartmentLegendSpace"), 123, 24);
            CompanyBuildingArt(roof, "roof", -1, 26);
            for (int index = 0; index < BuildingFloors.Length; index++)
            {
                var department = BuildingFloors[index];
                var state = company?.Departments.FirstOrDefault(d => d.Department == department);
                var posts = state == null ? Array.Empty<CompanyPost>() :
                    company.Posts.Where(p => p.InDepartment(department)).OrderByDescending(p => p.Leader).ToArray();
                var efficiency = S.CompanyDepartmentMetrics(company, department);
                var shell = Ui.Row(building, 96, 0);
                var floor = Ui.Rect(shell, "BuildingFloorMotion");
                Ui.Size(floor, 0, 96, 1);
                var staging = Ui.Row(floor, 96, 0).Fill();
                float delay = .06f * (4 - index);
                reveal?.Fade(staging, delay, .19f, 0);
                reveal?.Slide(staging, delay, new Vector2(0, -8));
                RectTransform room = null;
                void Inspect()
                {
                    if (state == null)
                    {
                        if (company == null) return;
                        var cost = S.CompanyDepartmentEstablishmentCost(department);
                        ConfirmAction(GameText.Translate(GameSession.CompanyDepartmentName(department)),
                            GameText.Format("设立部门 · {0}", cost), "设立部门", () =>
                            {
                                if (!S.EstablishCompanyDepartment(company.BrandId, department)) return;
                                _companyPageMotion = true;
                                window.Rebuild();
                            });
                        return;
                    }
                    OpenDepartmentPopover(window, g, company, state, room);
                }
                var name = Ui.Size(Ui.Button(staging, "", Inspect, 16, Ui.ButtonBg, company != null), 123, 94);
                var plaque = Ui.Rect(name.transform, "DepartmentPlaque").Fill(7);
                Ui.VList(plaque, 5, 0);
                var sign = Ui.Row(plaque, 24, 3);
                var glyph = Ui.Size(Ui.Rect(sign, "DepartmentGlyph"), 20, 20).gameObject.AddComponent<CompanyDepartmentGlyph>();
                glyph.Configure(department, Ui.Accent);
                glyph.raycastTarget = false;
                var departmentName = GameText.Translate(GameSession.CompanyDepartmentName(department));
                Ui.Size(Ui.Label(sign, departmentName, 17), 0, 24, 1);
                if (state == null) Line(plaque, company == null ? GameText.Translate("由当地团队经营") :
                    GameText.Format("未设立 · {0}", S.CompanyDepartmentEstablishmentCost(department)), 13, Ui.Dim);
                else
                {
                    DepartmentMeter(plaque, (float)efficiency.Efficiency, 7, reveal, delay, marks: false);
                    Line(plaque, GameText.Format("效率 {0:P0}", efficiency.Efficiency), 14, EfficiencyTint(efficiency.Efficiency));
                }

                var art = CompanyBuildingArt(staging, RoomArt[(int)department], -1, 96);
                room = art.rectTransform;
                art.color = state != null || company == null ? Color.white : new Color(.76f, .72f, .64f);
                var gateway = room.gameObject.AddComponent<Button>();
                gateway.targetGraphic = art;
                gateway.interactable = company != null;
                gateway.transition = Selectable.Transition.None;
                gateway.onClick.AddListener(Inspect);
                if (state == null) continue;
                int total = state.OrdinarySeats + 1;
                var leader = posts.FirstOrDefault(post => post.Leader);
                var ordinary = posts.Where(post => !post.Leader).ToArray();
                bool needsAction = leader == null || posts.Any(p => S.EmployeeNeedsAttention(S.FindEmployee(p.EmployeeId))) ||
                    state.Project >= 0 && posts.Length == 0;
                if (needsAction)
                {
                    var badge = Ui.Label(room, "!", 17, TextAnchor.MiddleCenter, Color.white);
                    var plate = Ui.Panel(room, "DepartmentAttention", Ui.Warn);
                    Ui.Round(plate);
                    plate.rectTransform.Anchor(1, 1, 1, 1, -28, -24, 8, -4);
                    badge.rectTransform.SetParent(plate.transform, false);
                    badge.rectTransform.Fill();
                    badge.raycastTarget = false;
                    plate.raycastTarget = false;
                    plate.Tip(GameText.Translate(leader == null ? "负责人空缺" : "部门有待处理事项"));
                    reveal?.Pop(plate.transform, delay + .11f);
                    idle?.Alerts.Add(plate.rectTransform);
                }
                for (int seat = 0; seat < Math.Min(total, DeskX.Length); seat++)
                {
                    int slot = seat;
                    var desk = Ui.Rect(room, "Desk_" + seat);
                    desk.anchorMin = desk.anchorMax = new Vector2(DeskX[seat], .57f);
                    desk.sizeDelta = new Vector2(48, 48);
                    if (seat == 5 && total > DeskX.Length)
                    {
                        Ui.Button(desk, "+" + (total - 5), Inspect, 16, Ui.ButtonSecondary).GetComponent<RectTransform>().Fill();
                        continue;
                    }
                    var post = seat == 0 ? leader : ordinary.ElementAtOrDefault(seat - 1);
                    var employee = S.FindEmployee(post?.EmployeeId)?.Person;
                    Action click = employee != null ? Inspect : slot == 0
                        ? () => OpenCompanyAppointment(window, g, company, false, department)
                        : () => OpenCompanyStaffPicker(window, company, department, false);
                    CompanySeat(desk, employee, post?.Leader == true, click, 46, idle);
                    if (employee?.OnDuty(S.Clock.Now) == true) idle?.MannedDesks.Add(desk);
                    reveal?.Pop(desk, delay + .06f + .03f * seat);
                }
            }
            var ground = Ui.Row(building, 34, 0);
            Ui.Size(Ui.Rect(ground, "DepartmentsBottomSpace"), 123, 34);
            CompanyBuildingArt(ground, "ground", -1, 34);
            var aside = CompanyCard(split, company == null ? "当地团队" : "待处理", 1);
            if (company != null)
            {
                var roster = S.CompanyRoster(company).ToArray();
                int requests = roster.Count(S.EmployeeNeedsAttention);
                int vacancies = company.Departments.Count(d => S.CompanyDepartmentLeader(company, d.Department) == null);
                int arrivals = S.CompanyShops(company).Any(s => s.Place == S.RecruitmentInterviewPlace)
                    ? S.Candidates.Count(S.CandidateAvailable) : 0;
                CompanyButton(aside, GameText.Format("员工请求 {0}", requests), () => OpenCompanyShiftRequests(window, company));
                CompanyButton(aside, GameText.Format("招聘面试 {0}", arrivals), () => OpenCompanyRecruiting(company));
                CompanyButton(aside, GameText.Format("空缺岗位 {0}", vacancies), () =>
                {
                    var empty = company.Departments.FirstOrDefault(d => S.CompanyDepartmentLeader(company, d.Department) == null);
                    if (empty != null) OpenCompanyAppointment(window, g, company, false, empty.Department);
                }, vacancies == 0 ? "暂无空缺" : null);
            }
            else
            {
                var head = Ui.Row(aside,77);
                Reading(head,UiIcon.Profile,"总经理专长",GameSession.CompanySpecialtyName(g.GmSpecialty),Ui.Accent);
                var trust = Ui.Row(aside,77);
                Reading(trust,UiIcon.Relations,"公司信任",GameText.Format("{0} / 100",g.Trust),g.Trust<60?Ui.Warn:Ui.Good);
                Para(aside,"部门由当地团队管理。点击总经理可调整任命。",16,Ui.Dim);
                WithArt(CompanyButton(aside,"查看公司月报",()=>OpenCompanyMonthlyReport(g,window)),UiIcon.Report,26);
            }
        }

        private static RawImage CompanyBuildingArt(Transform parent, string id, float width, float height)
        {
            var rect = Ui.Size(Ui.Rect(parent, "CompanyRoom_" + id), width, height, width < 0 ? 1 : 0);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>("CompanyBuilding/" + id);
            return image;
        }

        private static Color EfficiencyTint(double value) => value < .40 ? Ui.Warn : value < .70 ? Ui.Accent : Ui.Good;

        private static void DepartmentMeter(Transform parent, float value, int height, UiReveal reveal, float delay,
            bool marks, float from = 0)
        {
            var track = Ui.Size(Ui.Panel(parent, "DepartmentMeter", Ui.PanelBg), -1, height).rectTransform;
            var fill = Ui.Panel(track, "EfficiencyFill", marks ? Ui.ButtonHot : EfficiencyTint(value));
            fill.rectTransform.Anchor(0, 0, Mathf.Clamp01(value), 1);
            reveal?.FillBar(fill, delay, Mathf.Clamp01(from), Mathf.Clamp01(value), marks ? .5f : from > 0 ? .25f : .4f);
            if (!marks) return;
            var cursor = Ui.Panel(track, "EfficiencyCursor", Ui.Chrome);
            cursor.raycastTarget = false;
            cursor.rectTransform.Anchor(value, 0, value, 1, -2, -3, -2, -3);
            if (reveal != null)
                reveal.Add(cursor.transform, delay, .5f, progress =>
                {
                    float x = Mathf.Lerp(from, value, progress);
                    cursor.rectTransform.anchorMin = new Vector2(x, 0);
                    cursor.rectTransform.anchorMax = new Vector2(x, 1);
                });
            var legend = Ui.Size(Ui.Rect(parent, "EfficiencyMarks"), -1, 22);
            foreach (float tick in new[] { .1f, .4f, .7f, 1f })
            {
                float x = Mathf.Min(tick, .96f);
                var marker = Ui.Label(legend, tick.ToString("P0"), 13, TextAnchor.MiddleCenter, value >= tick ? Ui.Accent : Ui.Dim);
                marker.rectTransform.anchorMin = new Vector2(x, 0);
                marker.rectTransform.anchorMax = new Vector2(x, 1);
                marker.rectTransform.sizeDelta = new Vector2(51, 0);
                if (value >= tick) reveal?.Pop(marker.transform, delay + .42f * tick, .92f);
            }
        }

        private void CompanySeat(RectTransform parent, Employee employee, bool leader, Action click, int size,
            CompanyBuildingIdleMotion idle = null)
        {
            var ring = Ui.Panel(parent, "SeatRing", employee == null ? Ui.Edge : SatisfactionRing(employee));
            ring.rectTransform.Fill();
            ring.sprite = CompanyCircle(employee == null);
            ring.type = Image.Type.Simple;
            var button = parent.gameObject.AddComponent<Button>();
            button.targetGraphic = ring;
            button.onClick.AddListener(() => click());
            if (employee == null)
            {
                Ui.Label(ring.transform, "＋", 22, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Fill();
                button.Tip(GameText.Translate("从公司名册调入"));
                return;
            }
            var mask = Ui.Panel(ring.transform, "RoundPortrait", Ui.PanelBg);
            mask.rectTransform.Fill(3);
            mask.sprite = CompanyCircle(false);
            mask.type = Image.Type.Simple;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            PortraitThumb(mask.transform, S.PersonIdOf(employee), size, null);
            var portrait = (RectTransform)mask.transform.GetChild(0);
            portrait.Fill(-1);
            foreach (var graphic in portrait.GetComponentsInChildren<Graphic>())
                graphic.raycastTarget = false;
            if (leader)
                Ui.Label(parent, "♛", 18, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Anchor(1, 1, 1, 1, -16, -12, -4, -5);
            if ((employee.Wellbeing?.Energy ?? 100) < 30)
            {
                var sleep = Ui.Label(parent, "Z", 15, TextAnchor.MiddleCenter, Color.white);
                sleep.rectTransform.Anchor(1, 0, 1, 0, -12, 1, -5, -16);
                idle?.Sleep.Add(sleep);
            }
            button.Tip(employee.Name);
        }

        private static Color SatisfactionRing(Employee employee)
        {
            double satisfaction = employee.Wellbeing?.Satisfaction ?? 65;
            return satisfaction >= 80 ? new Color32(100, 151, 101, 255) :
                satisfaction >= 60 ? Ui.Good : satisfaction >= 40 ? Ui.Accent : Ui.Warn;
        }

        private static Sprite CompanyCircle(bool dashed)
        {
            var cached = dashed ? _companyDashedCircle : _companyCircle;
            if (cached != null) return cached;
            const int length = 64;
            var texture = new Texture2D(length, length, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var pixels = new Color32[length * length];
            for (int y = 0; y < length; y++)
            for (int x = 0; x < length; x++)
            {
                var point = new Vector2(x - 31.5f, y - 31.5f);
                float radius = point.magnitude;
                float alpha = Mathf.Clamp01(31.5f - radius);
                if (dashed) alpha *= Mathf.Clamp01(radius - 28f) * (Mathf.Cos(14 * Mathf.Atan2(point.y, point.x)) > -.25f ? 1 : 0);
                pixels[y * length + x] = new Color(1, 1, 1, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var result = Sprite.Create(texture, new Rect(0, 0, length, length), Vector2.one * .5f);
            if (dashed) _companyDashedCircle = result;
            else _companyCircle = result;
            return result;
        }
    }

    internal sealed class CompanyBuildingIdleMotion : MonoBehaviour
    {
        internal readonly List<RectTransform> Alerts = new List<RectTransform>();
        internal readonly List<RectTransform> MannedDesks = new List<RectTransform>();
        internal readonly List<Text> Sleep = new List<Text>();
        internal CanvasGroup Selection;

        private IEnumerator Start()
        {
            float start = Time.unscaledTime;
            float nextDesk = UnityEngine.Random.Range(4f, 8f);
            RectTransform hopping = null;
            Vector2 resting = Vector2.zero;
            while (true)
            {
                float elapsed = Time.unscaledTime - start;
                if (Selection != null) Selection.alpha = .8f + .2f * Mathf.Sin(elapsed * 2 * Mathf.PI / 1.4f);
                float alert = Mathf.Repeat(elapsed, 5f) / .3f;
                float tilt = elapsed >= 5 && alert < 1 ? Mathf.Sin(alert * 4 * Mathf.PI) * 8 * (1 - alert) : 0;
                foreach (var mark in Alerts) mark.localRotation = Quaternion.Euler(0, 0, tilt);
                for (int i = 0; i < Sleep.Count; i++)
                {
                    float progress = Mathf.Repeat(elapsed + .3f * i, 2f) / 2;
                    var mark = Sleep[i];
                    mark.rectTransform.anchoredPosition = new Vector2(-3.5f, 8.5f + progress * 6);
                    mark.color = new Color(1, 1, 1, 1 - progress);
                }
                if (hopping == null && elapsed >= nextDesk && MannedDesks.Count > 0)
                {
                    hopping = MannedDesks[UnityEngine.Random.Range(0, MannedDesks.Count)];
                    resting = hopping.anchoredPosition;
                }
                if (hopping != null)
                {
                    float progress = Mathf.Clamp01((elapsed - nextDesk) / .25f);
                    hopping.anchoredPosition = resting + new Vector2(0, 2 * Mathf.Sin(Mathf.PI * progress));
                    if (progress >= 1)
                    {
                        hopping = null;
                        nextDesk = elapsed + UnityEngine.Random.Range(4f, 8f);
                    }
                }
                yield return null;
            }
        }
    }
}
