using System;
using System.Collections.Generic;
using PCShopSell.Core.Common;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Window _propertyContract;
        private readonly Queue<Action> _propertyContractPopups = new Queue<Action>();
        private bool PropertyContractOpen => _propertyContract != null && !_propertyContract.Closed;

        private void ShowPendingPropertyContractPopup()
        {
            if (!_ctrl.Placing && S.PendingEvent == null && !PropertyContractOpen && !PopupOpen && _propertyContractPopups.Count > 0)
                _propertyContractPopups.Dequeue().Invoke();
        }

        private void OpenPropertyContract(string title, string property, string details, Money due,
            Action<Transform> buildFees, string terms, bool purchase, Func<bool> sign, Action refresh,
            string confirmName, string blocker = null, Action<Transform> referral = null, int height = 610,
            Action<Transform> warning = null)
        {
            bool submitted = false;
            _propertyContract = OpenWindow(title, 760, height, contract =>
            {
                var sheet = Ui.PaperPanel(contract.Content, "ContractPaper", lifted: true);
                var content = sheet.rectTransform;
                Ui.VList(content, 6, 18);
                Ui.Trim(content, "ContractPaperEdge", Ui.FlatWellEdge, 2);
                var heading = Ui.Label(content, GameText.Translate(title), 32, TextAnchor.MiddleCenter);
                heading.fontStyle = FontStyle.Bold;
                Ui.Size(heading, -1, 42);
                Ui.Size(Ui.Label(content, S.InAgency ? GameText.Format("{0}经办", LocalizedPlaceTitle(S.CurrentPlace.Id)) : GameText.Translate("房产中介经办"),
                    15, TextAnchor.MiddleCenter, Ui.Dim), -1, 22);
                Ui.Size(Ui.Panel(content, "ContractRule", Ui.FlatButtonEdge), -1, 1);

                var columns = Ui.Row(content, -1, 18);
                var subject = Ui.Size(Ui.Rect(columns, "ContractSubject"), 0, -1, 1);
                Ui.VList(subject, 4, 0);
                Line(subject, GameText.Translate(purchase ? "购买标的" : "租赁标的"), 18, Ui.Accent);
                var propertyName = Para(subject, property, 23);
                propertyName.fontStyle = FontStyle.Bold;
                Para(subject, details, 16, Ui.Dim);

                var fees = Ui.Size(Ui.Rect(columns, "ContractFees"), 0, -1, 1);
                Ui.VList(fees, 4, 0);
                Line(fees, GameText.Translate(purchase ? "购买费用" : "首次应付"), 18, Ui.Accent);
                buildFees(fees);

                warning?.Invoke(content);
                Ui.Size(Ui.Panel(content, "PaymentRule", Ui.FlatWellEdge), -1, 1).raycastTarget = false;
                var amounts = Ui.Row(content, 55, 10);
                var payable = Ui.Size(Ui.Rect(amounts, "ContractPayment"), 0, -1, 1);
                Ui.VList(payable, 0, 0);
                Line(payable, GameText.Translate(due.IsNegative ? "本次净退回" : "本次实付"), 17, Ui.TextColor);
                Line(payable, GameText.Amount(due.Abs()), 26, Ui.Good).fontStyle = FontStyle.Bold;
                string balanceLabel = GameText.Translate(due.IsPositive ? "付款后余额" : "结算后余额");
                var balance = Ui.Label(amounts, balanceLabel + "  " + GameText.Amount(S.Ledger.Balance - due), 18,
                    TextAnchor.LowerRight, Ui.TextColor);
                balance.fontStyle = FontStyle.Bold;
                Ui.Size(balance, 240, -1);
                Ui.Size(Ui.Panel(content, "TermsRule", Ui.FlatWellEdge), -1, 1).raycastTarget = false;

                Para(content, terms, 17);
                if (blocker != null) Para(content, blocker, 16, Ui.Warn);
                referral?.Invoke(content);
                Ui.Size(Ui.Panel(content, "SignatureRule", Ui.FlatButtonEdge), -1, 1);
                Line(content, GameText.Translate(purchase ? "买受人签名" : "承租人签名"), 17, Ui.Accent);
                var signing = Ui.Row(content, 60, 12);
                var signatureBox = Ui.Size(Ui.Rect(signing, "ContractSignature"), 330, 60);
                Ui.Panel(signatureBox, "SignatureLine", Ui.FlatButtonEdge).rectTransform.Anchor(0, 0, 1, 0, 0, 0, 0, -1);
                var pending = Ui.Label(signatureBox, GameText.Translate("待签署"), 15, TextAnchor.LowerLeft, Ui.Dim);
                pending.rectTransform.Fill(4);
                var mask = Ui.Rect(signatureBox, "SignatureReveal").Fill(2).gameObject.AddComponent<RectMask2D>();
                var signature = SignatureLabel(mask.transform, S.Identity.Name);
                signature.rectTransform.Fill();
                signature.enabled = false;
                var stamp = Ui.Label(signing, GameText.Translate("已签约"), 21, TextAnchor.MiddleLeft, Ui.Warn);
                stamp.fontStyle = FontStyle.Bold;
                stamp.gameObject.SetActive(false);

                var actions = Ui.Row(contract.Content, 44, 10);
                var back = Ui.Size(Ui.Button(actions, GameText.Translate("再看看"), () =>
                {
                    contract.Close();
                    if (!submitted) SoundFx.Play(Sfx.Cancel);
                }, 18, Ui.ButtonSecondary), 176, 44);
                Button confirm = null;
                confirm = Ui.Size(Ui.Button(actions, GameText.Translate(due.IsPositive ? "确认签约并付款" : "确认签约并结算"), () =>
                {
                    if (submitted || blocker != null) return;
                    submitted = true;
                    if (!sign())
                    {
                        contract.Close();
                        return;
                    }
                    SoundFx.Play(Sfx.Confirm);
                    if (contract.Closed) return;
                    back.interactable = confirm.interactable = false;
                    balance.text = balanceLabel + "  " + GameText.Amount(S.Ledger.Balance);
                    pending.gameObject.SetActive(false);
                    signature.enabled = true;
                    var reveal = NewUiReveal();
                    if (reveal == null)
                    {
                        mask.padding = Vector4.zero;
                        stamp.gameObject.SetActive(true);
                        back.GetComponentInChildren<Text>().text = GameText.Translate("完成");
                        back.interactable = true;
                        return;
                    }
                    contract.Closable = false;
                    mask.padding = new Vector4(0, 0, mask.rectTransform.rect.width, 0);
                    reveal.Add(mask.transform, 0, .68f, progress => mask.padding = new Vector4(0, 0, mask.rectTransform.rect.width * (1-progress), 0));
                    reveal.Add(stamp.transform, .68f, .80f, progress =>
                    {
                        if (progress > 0) stamp.gameObject.SetActive(true);
                        if (progress >= 1f) contract.Close();
                    });
                    PlayUiReveal(reveal);
                }, 18, Ui.ButtonHot, blocker == null), -1, 44, 1);
                confirm.name = confirmName;
            }, onClosed: () =>
            {
                _propertyContract = null;
                if (submitted) refresh?.Invoke();
            }, showTitleBar: false, fitContent: true);
        }
    }

}
