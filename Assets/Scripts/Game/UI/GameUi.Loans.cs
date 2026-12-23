using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private long _loanAmountYuan = 1000;
        private int _loanMonths = 1;
        private const string LoanInterestRules = "月息按原本金算单利。每 30 天为一个计息月，不足一个月按一个月。提前结清只付已用月份的利息。";
        private const float LoanReminderHeight = 96f;
        private RectTransform _loanReminderHud;
        private Text _loanReminderTitle, _loanReminderDue, _loanReminderCash;
        private (GameSession Session, int Day, int LedgerRevision, bool AtBank) _loanReminderStamp;
        private bool _loanReminderHasPending;

        private void BuildLoanReminderHud(Transform parent)
        {
            var button = Ui.Button(parent, "", OpenLoanReminder, 18, Ui.PanelBg);
            button.name = "LoanReminderHud";
            _loanReminderHud = (RectTransform)button.transform;
            _loanReminderHud.anchorMin = _loanReminderHud.anchorMax = _loanReminderHud.pivot = Vector2.one;
            _loanReminderHud.sizeDelta = new Vector2(UpcomingScheduleWidth, LoanReminderHeight);
            _loanReminderTitle = Ui.Label(_loanReminderHud, "", 18, color: Ui.Accent);
            _loanReminderTitle.rectTransform.Anchor(0, 1, 1, 1, 14, -32, 32, 6);
            var arrow = Ui.Label(_loanReminderHud, "›", 20, TextAnchor.MiddleRight, Ui.Dim);
            arrow.rectTransform.Anchor(1, 1, 1, 1, -30, -32, 14, 6);
            _loanReminderDue = Ui.Label(_loanReminderHud, "", 17);
            _loanReminderDue.rectTransform.Anchor(0, 1, 1, 1, 14, -61, 14, 33);
            _loanReminderCash = Ui.Label(_loanReminderHud, "", 17);
            _loanReminderCash.rectTransform.Anchor(0, 1, 1, 1, 14, -88, 14, 62);
            _loanReminderHud.gameObject.SetActive(false);
        }

        private void UpdateLoanReminderHud()
        {
            int today = S.Clock.Today.TotalDays;
            var stamp = (S, today, S.Ledger.Revision, S.AtBank);
            if (!_loanReminderStamp.Equals(stamp))
            {
                _loanReminderStamp = stamp;
                RefreshLoanReminder(today);
            }

            bool visible = _loanReminderHasPending && !MainMenuOpen && !S.IsGameOver && !ExpoHudOpen;
            if (_loanReminderHud.gameObject.activeSelf != visible)
                _loanReminderHud.gameObject.SetActive(visible);
        }

        private void RefreshLoanReminder(int today)
        {
            int count = 0;
            int dueDay = int.MaxValue;
            Money due = Money.Zero;
            Money payoff = Money.Zero;
            foreach (var loan in S.AppLoans)
            {
                if (loan.Repaid) continue;
                count++;
                if (loan.DueDay < dueDay)
                {
                    dueDay = loan.DueDay;
                    due = loan.TotalDue;
                    payoff = S.LoanPayoff(loan);
                }
                else if (loan.DueDay == dueDay)
                {
                    due += loan.TotalDue;
                    payoff += S.LoanPayoff(loan);
                }
            }
            _loanReminderHasPending = count > 0 && (dueDay - today <= 7 || dueDay - today <= 14 && S.Ledger.Balance < payoff);
            if (!_loanReminderHasPending) return;

            bool nearDue = dueDay - today <= 7;
            _loanReminderHud.sizeDelta = new Vector2(UpcomingScheduleWidth, nearDue ? LoanReminderHeight : 68f);
            _loanReminderCash.gameObject.SetActive(nearDue);
            Money shortfall = payoff - S.Ledger.Balance;
            string action = GameText.Translate(S.AtBank || S.BankPlace == null ? "查看贷款" : "前往银行");
            _loanReminderTitle.text = count == 1 ? GameText.Format("还款提醒 · {0}", action) : GameText.Format("{0} 笔待还 · {1}", count, action);
            _loanReminderDue.text = GameText.Format("最近到期 {0} · {1}", due, LoanCountdown(dueDay - today));
            if (!nearDue) return;
            _loanReminderCash.text = GameText.Format("今日结清 {0}", payoff) + (shortfall.IsPositive ? GameText.Format(" · 差 {0}", shortfall) : "");
            _loanReminderCash.color = shortfall.IsPositive ? Ui.Warn : Ui.Good;
        }

        private static string LoanCountdown(int days) => days <= 0 ? GameText.Translate("今天还款") : GameText.Format("还剩 {0} 天", days);

        private void OpenLoanReminder()
        {
            if (S.AtBank)
            {
                if (!AnyModalOpen || _windows.LastOrDefault() == _bankWindow)
                    OpenBank(S.CurrentPlace, BankPage.Loans);
                return;
            }
            if (AnyModalOpen) return;
            if (S.BankPlace != null) _ctrl.GoToPlace(S.BankPlace);
            else OpenLoansApp(showRecords: true);
        }

        private void OpenLoansApp() => OpenLoansApp(showRecords: false);

        private void OpenLoansApp(bool showRecords)
        {
            string blocker = S.AppBlocker(PhoneApps.Loans);
            if (blocker != null)
            {
                Toast(S.HasSmartphone ? blocker : "没有智能手机，借款和还款请到「旧塔支行」柜台办理。");
                return;
            }
            var draft = new PhoneLoanDeskDraft { Amount = _loanAmountYuan.ToString(), ShowRecords = showRecords };
            OpenPhoneAppWindow("周转借款", w => BuildLoanDesk(w, draft), scrollContent: false);
        }

        private AppLoan LoanQuote(long yuan, int months) => new AppLoan
        {
            PrincipalCents = Money.FromYuan(yuan).Cents,
            StartDay = S.Clock.Today.TotalDays,
            Months = months
        };

        private IEnumerable<AppLoan> LoanRecords() => S.AppLoans.OrderBy(l => l.Repaid)
            .ThenBy(l => l.Repaid ? 0 : l.DueDay).ThenByDescending(l => l.Id);

        private void ConfirmLoanApplication(AppLoan quote, bool atBank, Action completed)
        {
            if (OpeningMealRestricted) return;
            var session = S;
            var application = session.BeginLoanApplication(quote.Principal.Yuan, quote.Months, atBank);
            if (application == null) return;
            AvatarPreview preview = null;
            const float motionSeconds = .56f;
            LoanGesture? moving = null;
            float motionStart = 0;
            string feedback = "";
            bool correct = false;

            OpenWindow(atBank ? "柜台借款 · 动作验证" : "手机借款 · 动作验证", 760, 570, w =>
            {
                Line(w.Content, GameText.Format("预计到账 {0} · 期限 {1} 个月 · 每月利息 {2}", quote.Principal, quote.Months, quote.MonthlyInterest), 20, Ui.Accent);
                Para(w.Content, GameText.Format("首月内结清 {0}。{1} 到期自动扣除本息 {2}，总余额不足{3}。",
                    Ui.Emphasize(session.LoanPayoff(quote).ToString()), LocalizedDate(new GameDate(quote.DueDay)),
                    Ui.Emphasize(quote.TotalDue.ToString()), Ui.Emphasize(GameText.Translate("可扣为负数"), Ui.Warn)), 16, Ui.Dim);

                var row = Ui.Row(w.Content, 244, 18);
                var frame = Ui.Size(Ui.FlatPanel(row, "LoanVerificationPreview", Ui.FlatWell, Ui.FlatHotEdge), 192, 244);
                frame.raycastTarget = true;
                if (CanAnimateUi && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    if (preview == null)
                    {
                        preview = new AvatarPreview(verification: true);
                        preview.PrepareVerification(session.Outfit.Id);
                    }
                    var view = Ui.Rect(frame.transform, "LoanVerificationAvatar").Fill(2).gameObject.AddComponent<RawImage>();
                    view.texture = preview.Texture;
                    view.raycastTarget = false;
                }
                var instructions = Ui.Size(Ui.Rect(row, "LoanVerificationInstructions"), 0, 244, 1);
                Ui.VList(instructions, 8, 8);
                var progress = Line(instructions, "", 16, Ui.Accent);
                var prompt = Line(instructions, "", 28);
                var hint = Para(instructions, "", 17, Ui.Dim);
                var response = Para(instructions, "", 17, Ui.Good);
                var gestures = Ui.Row(w.Content, 43, 8);
                var buttons = new List<Button>();
                var actions = Ui.Row(w.Content, 46, 8);
                Ui.Size(Ui.Button(actions, GameText.Translate("取消申请"), () => { w.Close(); SoundFx.Play(Sfx.Cancel); }, 17, Ui.ButtonSecondary), 150, 46);
                var submit = Ui.Size(Ui.Button(actions, GameText.Format("确认借款 · 到账 {0}", quote.Principal), null, 19, Ui.ButtonHot), 0, 46, 1);
                submit.onClick.AddListener(() =>
                {
                    if (w.Closed || moving.HasValue || S != session) return;
                    if (!session.BorrowAppLoan(application))
                    {
                        feedback = session.AppLoanOfferBlocker(application.AmountYuan, application.Months, atBank, GameText.Render) ?? GameText.Translate("请重新发起借款申请。");
                        correct = false;
                        Refresh();
                        return;
                    }
                    w.Close();
                    completed();
                });
                submit.name = "LoanVerificationSubmit";
                foreach (var gesture in new[] { LoanGesture.Nod, LoanGesture.ShakeHead, LoanGesture.Wave })
                {
                    var button = Ui.Size(Ui.Button(gestures, GameText.Translate(LoanGestureName(gesture)), () => Perform(gesture), 18), 0, 43, 1);
                    button.name = "LoanGesture_" + gesture;
                    buttons.Add(button);
                }
                frame.gameObject.AddComponent<LoanGestureInput>().Perform = Perform;

                void Perform(LoanGesture gesture)
                {
                    if (w.Closed || moving.HasValue || !application.NextGesture.HasValue || S != session) return;
                    correct = session.PerformLoanGesture(application, gesture);
                    feedback = GameText.Translate(correct ? "动作已识别" : "动作和提示不一致，再试一次。");
                    if (preview != null)
                    {
                        moving = gesture;
                        motionStart = Time.unscaledTime;
                    }
                    Refresh();
                }

                void Refresh()
                {
                    var next = application.NextGesture;
                    string blocker = next.HasValue ? null : session.AppLoanOfferBlocker(application.AmountYuan, application.Months, atBank);
                    progress.text = GameText.Format("动作验证 {0} / {1}", application.CompletedGestures, LoanApplication.GestureCount);
                    prompt.text = moving.HasValue ? GameText.Translate("正在识别…") : next.HasValue ? GameText.Format("请{0}", GameText.Translate(LoanGestureName(next.Value))) : GameText.Translate("验证通过");
                    hint.text = moving.HasValue ? "" : next.HasValue
                        ? GameText.Format("{0}，也可点下方的动作按钮。", GameText.Translate(LoanGestureHint(next.Value)))
                        : GameText.Translate("确认后发放这笔借款。");
                    response.text = moving.HasValue ? "" : blocker ?? feedback;
                    response.color = blocker == null && correct ? Ui.Good : Ui.Warn;
                    foreach (var button in buttons) button.interactable = !moving.HasValue && next.HasValue;
                    submit.interactable = !moving.HasValue && !next.HasValue && blocker == null;
                }

                w.RefreshContent = () =>
                {
                    if (!moving.HasValue) return;
                    float fraction = Mathf.Clamp01((Time.unscaledTime - motionStart) / motionSeconds);
                    preview.RenderGesture(moving.Value, fraction);
                    if (fraction < 1) return;
                    moving = null;
                    Refresh();
                };
                Refresh();
            }, onClosed: () =>
            {
                session.CancelLoanApplication(application);
                preview?.Destroy();
            }, scrollContent: false);
        }

        private static string LoanGestureName(LoanGesture gesture) => gesture switch
        {
            LoanGesture.Nod => "点头", LoanGesture.ShakeHead => "摇头", _ => "挥手"
        };

        private static string LoanGestureHint(LoanGesture gesture) => gesture switch
        {
            LoanGesture.Nod => "在角色画面上下拖动", LoanGesture.ShakeHead => "在角色画面左右拖动",
            _ => "在角色画面斜向上拖动"
        };

        private void ConfirmLoanRepayment(Window w, AppLoan loan, bool atBank = false)
        {
            Money payoff = S.LoanPayoff(loan);
            string interest = loan.NoInterest ? GameText.Translate("无息") : GameText.Format("按 {0} 个月计息", loan.InterestMonthsAt(S.Clock.Today.TotalDays));
            ConfirmBusiness(GameText.Format("提前结清贷款 #{0}", loan.Id),
                GameText.Format("本次支付 {0}，其中本金 {1}、利息 {2}（{3}）。\n到期应还 {4}。现在结清可少付利息 {5}。",
                    payoff, loan.Principal, payoff - loan.Principal, interest, loan.TotalDue, loan.TotalDue - payoff), () =>
                {
                    if (atBank && S.BankBlocker() is string blocker) { Toast(blocker); return; }
                    if (S.RepayAppLoan(loan.Id)) w.Rebuild();
                });
        }

        private void BuildLoanCredit(Transform parent)
        {
            Line(parent, GameText.Format("可借 {0} · 总额度 {1}", Money.FromYuan(S.AppLoanAvailableYuan), Money.FromYuan(S.AppLoanCreditLimitYuan)), 20, Ui.Accent);
            Para(parent, GameText.Format("名望 {0:0.0} · 未还本金占用 {1}\n基础额度 {2}，名望每满 1 点加 {3}，封顶 {4}。柜台和手机共用额度。",
                S.PlayerShop.Reputation, S.AppLoanUsedCredit, Money.FromYuan(GameSession.AppLoanBaseCreditYuan),
                Money.FromYuan(GameSession.AppLoanCreditPerReputationYuan), Money.FromYuan(GameSession.AppLoanMaximumYuan)), 15, Ui.Dim);
        }

        private void BuildLoanRecord(Transform parent, Window w, AppLoan loan, bool atBank)
        {
            var card = Ui.FlatPanel(parent, (atBank ? "BankLoan_" : "AppLoan_") + loan.Id, Ui.FlatBand).rectTransform;
            Ui.VList(card, 4, 10);
            string lender = loan.NoInterest ? GameText.Format(" · {0}的无息借款", GameText.Translate(S.CityPerson(loan.Lender)?.Name ?? "朋友")) : "";
            Line(card, GameText.Format("借款 #{0} · 本金 {1} · {2} 借入", loan.Id, loan.Principal, LocalizedDate(new GameDate(loan.StartDay))) + lender, 16, Ui.Dim);
            if (loan.Repaid)
            {
                Line(card, GameText.Format("{0} 已结清 · 实付利息 {1}", LocalizedDate(new GameDate(loan.RepaidDay)), Money.FromCents(loan.PaidInterestCents)), 17, Ui.Dim);
                return;
            }

            Money payoff = S.LoanPayoff(loan);
            Money shortfall = payoff - S.Ledger.Balance;
            var row = Ui.Row(card, 38);
            Ui.Size(Ui.Label(row, GameText.Format("今日结清 {0}", payoff), 21, color: Ui.Accent), 0, -1, 1);
            var repay = Ui.Size(Ui.Button(row, GameText.Translate("提前结清"), () => ConfirmLoanRepayment(w, loan, atBank), 16,
                Ui.ButtonHot, !shortfall.IsPositive && (!atBank || S.BankBlocker() == null)), 120, 36);
            repay.name = (atBank ? "BankRepay_" : "AppLoanRepay_") + loan.Id;
            string accrued = loan.NoInterest ? GameText.Translate("无息") : GameText.Format("按 {0} 个月计息 {1}", loan.InterestMonthsAt(S.Clock.Today.TotalDays), payoff - loan.Principal);
            Para(card, GameText.Format("{0} · {1} 到期应还 {2}（含利息 {3}）", accrued, LocalizedDate(new GameDate(loan.DueDay)), Ui.Emphasize(loan.TotalDue.ToString()), loan.TermInterest), 16, Ui.Dim);
            if (shortfall.IsPositive) Line(card, GameText.Format("今天结清还差 {0}", shortfall), 15, Ui.Warn);
            else if (loan.TotalDue > payoff) Line(card, GameText.Format("现在结清可少付利息 {0}", loan.TotalDue - payoff), 15, Ui.Good);
        }

        private sealed class PhoneLoanDeskDraft
        {
            public string Amount;
            public bool ShowRecords, ShowRules;
        }

        private void BuildLoanDesk(Window w, PhoneLoanDeskDraft draft)
        {
            const int overviewHeight = 116;
            var overview = Ui.Row(w.Content, overviewHeight, 12);
            LoanOverviewCard("PhoneLoanCredit", "当前可借", Money.FromYuan(S.AppLoanAvailableYuan), Ui.Accent,
                GameText.Format("总额度 {0} · 与柜台共用", Money.FromYuan(S.AppLoanCreditLimitYuan)));
            Money cash = S.Ledger.Balance;
            LoanOverviewCard("PhoneLoanCash", "当前现金", cash, cash.IsNegative ? Ui.Warn : Ui.TextColor,
                GameText.Format("贷款待还 {0}", S.AppLoanDebt));

            var tabs = Ui.Row(w.Content, 40, 6);
            Ui.Tab(tabs, GameText.Translate("申请借款"), () => ChangePage(false), !draft.ShowRecords, 205).name = "PhoneLoanApplyTab";
            Ui.Tab(tabs, GameText.Translate("我的贷款"), () => ChangePage(true), draft.ShowRecords, 205).name = "PhoneLoanRecordsTab";
            if (draft.ShowRecords) BuildPhoneLoanRecords(w);
            else BuildPhoneLoanApplication(w, draft);

            void ChangePage(bool showRecords)
            {
                if (draft.ShowRecords == showRecords) return;
                draft.ShowRecords = showRecords;
                w.Rebuild();
            }

            void LoanOverviewCard(string name, string label, Money value, Color ink, string detail)
            {
                var card = Ui.Size(Ui.FlatPanel(overview, name, Ui.FlatBand), 0, overviewHeight, 1).rectTransform;
                Ui.VList(card, 0, 10);
                Line(card, GameText.Translate(label), 15, Ui.Dim);
                Line(card, GameText.CompactAmount(value), 26, ink).FullAmountTip(value);
                Line(card, detail, 15, Ui.Dim);
            }
        }

        private void BuildPhoneLoanApplication(Window w, PhoneLoanDeskDraft draft)
        {
            var columns = Ui.Row(w.Content, 304, 12);
            var form = Ui.Size(Ui.FlatPanel(columns, "PhoneLoanForm"), 0, 304, 1).rectTransform;
            var preview = Ui.Size(Ui.FlatPanel(columns, "PhoneLoanPreview", Ui.FlatBand), 0, 304, 1).rectTransform;
            Ui.VList(form, 5, 12);
            Ui.VList(preview, 5, 12);
            Line(form, GameText.Translate("选择金额和期限"), 21, Ui.Accent);
            Line(form, GameText.Format("借款金额（每 ¥{0:N0} 一档）", GameSession.AppLoanAmountStep), 17);
            var amountControls = Ui.Row(form, 38, 5);
            var input = BankAmountInput(amountControls, "QuantityValue_appLoanAmount", draft.Amount, 8);
            input.textComponent.alignment = TextAnchor.MiddleCenter;
            var less = AmountButton("−", -1, "QuantityMinus_appLoanAmount");
            less.transform.SetAsFirstSibling();
            var more = AmountButton("+", 1, "QuantityPlus_appLoanAmount");
            var presets = Ui.Row(form, 34);
            foreach (long amount in new long[] { 1000, 5000, 10000, 50000 })
            {
                long selectedAmount = amount;
                Ui.Size(Ui.Button(presets, "¥" + amount.ToString("N0"), () => input.text = selectedAmount.ToString(),
                    17, Ui.ButtonBg, amount <= S.AppLoanAvailableYuan), 0, 34, 1);
            }

            Line(form, GameText.Translate("借款期限"), 17);

            Line(preview, GameText.Translate("还款预览"), 21, Ui.Accent);
            var principal = BankQuoteRow(preview, GameText.Translate("到账本金"), Ui.TextColor);
            var interest = BankQuoteRow(preview, GameText.Format("到期利息 · 月息 {0}%", GameSession.AppLoanMonthlyRatePercent), Ui.TextColor);
            var early = BankQuoteRow(preview, GameText.Translate("首月内结清"), Ui.Good);
            var dueCard = Ui.Size(Ui.FlatPanel(preview, "PhoneLoanDue", Ui.FlatWell, Ui.FlatHotEdge), -1, 90).rectTransform;
            Ui.VList(dueCard, 1, 9);
            var due = BankQuoteRow(dueCard, GameText.Translate("到期应还"), Ui.Accent);
            due.value.fontSize = 25;
            var date = Line(dueCard, "", 15, Ui.Dim);

            var feedback = Line(w.Content, "", 16, Ui.Warn);
            AppLoan quote = null;
            var apply = Ui.Size(Ui.Button(w.Content, GameText.Translate("申请借款 · 开始验证"), null, 19, Ui.ButtonHot), -1, 46);
            apply.name = "PhoneLoanApply";
            apply.onClick.AddListener(() =>
            {
                RefreshQuote(input.text);
                if (quote == null) return;
                ConfirmLoanApplication(quote, false, () =>
                {
                    draft.ShowRecords = true;
                    w.Rebuild();
                });
            });
            var months = Ui.Size(Ui.Choice(form, Enumerable.Range(1, GameSession.AppLoanMaximumMonths).Select(n => GameText.Format("{0} 个月", n)),
                _loanMonths - 1, i => { _loanMonths = i + 1; RefreshQuote(input.text); }), -1, 38);
            months.name = "PhoneLoanMonths";
            input.onValueChanged.AddListener(RefreshQuote);
            RefreshQuote(input.text);
            BankDisclosure(w, "额度、扣款与提前结清规则", draft.ShowRules, () => draft.ShowRules = !draft.ShowRules,
                GameText.Format("基础额度 {0}，名望每满 1 点增加 {1}，最高 {2}。", Money.FromYuan(GameSession.AppLoanBaseCreditYuan),
                    Money.FromYuan(GameSession.AppLoanCreditPerReputationYuan), Money.FromYuan(GameSession.AppLoanMaximumYuan))
                + "\n" + GameText.Translate(LoanInterestRules) + " " + GameText.Translate("到期自动扣款，现金不足时先划转活期存款。"));

            Button AmountButton(string label, int direction, string key)
            {
                var button = Ui.Size(Ui.Button(amountControls, label, null, 21), 38, 36);
                button.name = key;
                var repeat = button.gameObject.AddComponent<HoldRepeat>();
                repeat.Owner = w;
                repeat.Key = key;
                repeat.Commit = n =>
                {
                    long amount = _loanAmountYuan + direction * n * (long)GameSession.AppLoanAmountStep;
                    input.text = Math.Min(S.AppLoanAvailableYuan, Math.Max(GameSession.AppLoanAmountStep, amount)).ToString();
                };
                button.onClick.AddListener(repeat.ClickOnce);
                return button;
            }

            void RefreshQuote(string amount)
            {
                draft.Amount = amount;
                long.TryParse(amount, NumberStyles.None, CultureInfo.InvariantCulture, out long yuan);
                string blocker = S.AppLoanOfferBlocker(yuan, _loanMonths, atBank: false, render: GameText.Render);
                bool valid = blocker == null;
                if (valid) _loanAmountYuan = yuan;
                quote = valid ? LoanQuote(yuan, _loanMonths) : null;
                long available = S.AppLoanAvailableYuan;
                less.interactable = available > 0 && (!valid || yuan > GameSession.AppLoanAmountStep);
                more.interactable = available > 0 && (!valid || yuan < available);
                principal.value.text = valid ? quote.Principal.ToString() : "—";
                interest.value.text = valid ? quote.TermInterest.ToString() : "—";
                early.value.text = valid ? S.LoanPayoff(quote).ToString() : "—";
                due.value.text = valid ? quote.TotalDue.ToString() : "—";
                date.text = valid ? GameText.Format("{0} 自动扣款", LocalizedDate(new GameDate(quote.DueDay))) : "";
                feedback.text = GameText.Translate(blocker) ?? "";
                feedback.gameObject.SetActive(!valid);
                apply.interactable = valid;
            }
        }

        private void BuildPhoneLoanRecords(Window w)
        {
            if (S.AppLoans.Count == 0)
            {
                Line(w.Content, GameText.Translate("暂无借款记录。"), 17, Ui.Dim);
                return;
            }
            var list = Ui.Scroll(w.Content, PhoneAppHeight - 266);
            foreach (var loan in LoanRecords())
            {
                BuildLoanRecord(list, w, loan, atBank: false);
                if (loan.Repaid || !S.IsClassmateLoan(loan) || loan.ExtensionDays != 0) continue;
                string reason = S.FriendLoanExtensionBlocker(loan);
                Ui.Size(Ui.Button(list, GameText.Translate("和陈志衡商量延期 30 天"), () => { if (S.ExtendFriendLoan(loan.Id)) w.Rebuild(); },
                    17, Ui.ButtonBg, reason == null), -1, 38);
                if (reason != null) Line(list, reason, 15, Ui.Dim);
            }
        }
    }

    internal sealed class LoanGestureInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action<LoanGesture> Perform;
        private Vector2 _start;
        private bool _tracking;
        private int _pointerId;

        public void OnPointerDown(PointerEventData e)
        {
            if (_tracking || e.button != PointerEventData.InputButton.Left) return;
            _tracking = RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out _start);
            _pointerId = e.pointerId;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!_tracking || e.pointerId != _pointerId || e.button != PointerEventData.InputButton.Left) return;
            _tracking = false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var end)) return;
            Vector2 delta = end - _start;
            if (delta.sqrMagnitude < 32 * 32) return;
            float horizontal = Mathf.Abs(delta.x), vertical = Mathf.Abs(delta.y);
            if (vertical > horizontal * 1.35f) Perform?.Invoke(LoanGesture.Nod);
            else if (horizontal > vertical * 1.35f) Perform?.Invoke(LoanGesture.ShakeHead);
            else if (delta.y > 0) Perform?.Invoke(LoanGesture.Wave);
        }

        private void OnDisable() => _tracking = false;
    }
}
