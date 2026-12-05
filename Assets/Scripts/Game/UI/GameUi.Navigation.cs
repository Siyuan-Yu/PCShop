using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private sealed class NavigationPage
        {
            public string Id, Title;
            public Action<Window> Build;
            public List<Vector2> Scroll;
            public float Width, Height;
        }
        private sealed class NavigationWindow
        {
            public Window Window;
            public NavigationPage Page;
            public readonly List<NavigationPage> Back = new List<NavigationPage>();
        }
        private readonly Dictionary<string, NavigationWindow> _navigation = new Dictionary<string, NavigationWindow>();
        private readonly Dictionary<string, double> _multiplierDrafts = new Dictionary<string, double>();

        private Action PriceMultiplierEditor(Transform parent, string key, string title, Func<double> savedValue, double minimum, double maximum, double step, Action<double> apply, Action refresh = null, string draftKey = null, Action<double> onPreview = null)
        {
            draftKey = draftKey ?? key;
            double saved = savedValue();
            double Draft() => _multiplierDrafts.TryGetValue(draftKey, out double value) ? Math.Max(minimum, Math.Min(maximum, value)) : saved;
            double draft = Draft();
            var label = Line(parent, "", 17, Ui.Good);
            Button save = null;
            var slider = Ui.Slider(parent, (float)minimum, (float)maximum, (float)draft, value =>
            {
                double next = Math.Max(minimum, Math.Min(maximum, Math.Round(value / step) * step));
                if (next == draft) return;
                draft = next;
                _multiplierDrafts[draftKey] = draft;
                Preview();
            });
            slider.name = key;
            var row = Ui.Row(parent, 40, 6);
            save = Ui.Size(Ui.Button(row, GameText.Format("确认{0}", GameText.Translate(title)), () => { apply(draft); ClearDraft(); }, 17, Ui.ButtonHot, false), -1, 40, 1);
            save.name = "Save_" + key;
            Ui.FitButtonWidth(Ui.Button(row, GameText.Translate("还原"), ClearDraft, 17, Ui.ButtonSecondary), 40);
            Preview();
            return Sync;

            void Preview()
            {
                bool changed = Math.Abs(draft - saved) > .001;
                label.text = GameText.Format("{0} {1:0.00}× · {2}", GameText.Translate(title), draft,
                    GameText.Translate(changed ? "待确认" : "已保存"));
                if (save != null) save.interactable = changed;
                onPreview?.Invoke(draft);
            }
            void Sync()
            {
                saved = savedValue();
                draft = Draft();
                slider.SetValueWithoutNotify((float)draft);
                Preview();
            }
            void ClearDraft()
            {
                _multiplierDrafts.Remove(draftKey);
                Sync();
                refresh?.Invoke();
            }
        }

        // Primary screens reuse one window. Detail dialogs keep their parent and its draft.
        private Window OpenWorkspace(string group, string page, string title, float width, float height, Action<Window> build,
            bool isTab = false, bool scrollContent = true)
        {
            if (!_navigation.TryGetValue(group, out var state) || state.Window == null || state.Window.Closed)
            {
                state = new NavigationWindow(); _navigation[group] = state;
            }
            bool changing = state.Page != null && state.Page.Id != page;
            if (isTab && state.Page != null)
            {
                width = state.Page.Width;
                height = state.Page.Height;
            }
            if (changing && !isTab)
            {
                state.Page.Scroll = Ui.SaveScroll(state.Window.Root);
                int previous = state.Back.FindIndex(p => p.Id == page);
                if (previous >= 0) state.Back.RemoveRange(previous, state.Back.Count - previous);
                else { state.Back.Add(state.Page); if (state.Back.Count > 12) state.Back.RemoveAt(0); }
            }
            state.Page = new NavigationPage { Id = page, Title = title, Build = build, Width = width, Height = height };
            void Render(Window w)
            {
                if (state.Back.Count > 0)
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("‹ 返回上一页"), () => BackWorkspace(state), 16, Ui.ButtonSecondary), -1, 30).name = "WorkspaceBack";
                build(w);
            }
            if (state.Window == null || state.Window.Closed)
                state.Window = OpenWindow(title, width, height, Render, scrollContent: scrollContent);
            else
            {
                var w = state.Window; w.TitleText.text = GameText.Translate(title);
                if (!isTab) ((RectTransform)w.Root.Find("Panel")).sizeDelta = new Vector2(width, height);
                w.ResetScrollOnRebuild |= changing;
                w.Builder = Render; w.Root.SetAsLastSibling(); w.Rebuild(); w.Fitter.Fit();
            }
            state.Window.Root.name = "Workspace_" + group;
            return state.Window;
        }

        private void BackWorkspace(NavigationWindow state)
        {
            if (state.Back.Count == 0) return;
            var page = state.Back[state.Back.Count - 1]; state.Back.RemoveAt(state.Back.Count - 1);
            state.Page = page;
            var w = state.Window;
            w.TitleText.text = GameText.Translate(page.Title);
            ((RectTransform)w.Root.Find("Panel")).sizeDelta = new Vector2(page.Width, page.Height);
            w.Builder = win =>
            {
                if (state.Back.Count > 0) Ui.Size(Ui.Button(win.Content, GameText.Translate("‹ 返回上一页"), () => BackWorkspace(state), 16, Ui.ButtonSecondary), -1, 30).name = "WorkspaceBack";
                page.Build(win);
            };
            w.Rebuild(); w.Fitter.Fit(); Ui.RestoreScroll(w.Root, w.Root, page.Scroll);
        }

        private Button HelpLink(Transform parent, string title, string text)
        {
            var button = Ui.Size(Ui.Button(parent, GameText.Format("说明 · {0}", GameText.Translate(title)),
                () => OpenHelp(title, text), 15), -1, 30);
            button.name = "Help_" + title;
            return button;
        }

        private void OpenHelp(string title, string text) =>
            OpenWorkspace("help", title, GameText.Translate(title), 720, 580, w => Para(w.Content, GameText.Translate(text), 18));

        private static void DraftQuantityHints(Transform parent)
        {
            foreach(var button in parent.GetComponentsInChildren<Button>())
                if(button.name.StartsWith("QuantityPlus_")||button.name.StartsWith("QuantityMinus_"))
                    button.Tip("点击或长按调整草稿，保存后生效。");
        }

        private Place PreferredAgency(Place property = null)
        {
            if (property != null) return S.AgencyFor(property);
            if (S.InAgency) return S.CurrentPlace;
            if (S.PlayerShopPlace != null) return S.AgencyFor(S.PlayerShopPlace);
            return S.City.OfKind(PlaceKind.Agency).OrderBy(p => { var a = S.DoorOf(p); return a.X * a.X + a.Y * a.Y; }).FirstOrDefault();
        }

        private void GoToPropertyAgency(Place property = null)
        {
            if(property!=null)
            {
                _agencyMyProperties=false;
                _agencyResidential=property.Kind==PlaceKind.Home;
                _agencySelectedId=property.Id;
                _residentialSelectedId=property.Id;
            }
            var agency = PreferredAgency(property);
            if (agency == null) { Toast("当前没有可前往的中介。"); return; }
            CloseModalWindows();
            if (S.CurrentPlace == agency) OnEnteredPlace(agency);
            else _ctrl.GoToPlace(agency);
        }
    }
}
