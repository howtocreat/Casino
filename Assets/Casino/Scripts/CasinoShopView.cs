using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    public sealed partial class CasinoView
    {
        private const string NoCharge = "USD 0.00";
        private const string MockCard = "测试信用卡 · •••• 4242";

        private VisualElement storeContentHost;
        private int mountedStoreStep = -1;
        private string mountedPackId;
        private Button cardMethodButton;
        private Button walletMethodButton;
        private Label checkoutPaymentSummaryValue;

        private void ResetStoreReferences()
        {
            storeContentHost = null;
            mountedStoreStep = -1;
            mountedPackId = null;
            cardMethodButton = null;
            walletMethodButton = null;
            checkoutPaymentSummaryValue = null;
        }

        private void BuildStore(VisualElement body)
        {
            storeContentHost = Box("store-content-host");
            body.Add(storeContentHost);
            RefreshStore();
        }

        private void RefreshStore()
        {
            if (storeContentHost == null)
                return;

            QmPack pack = controller.CheckoutPack;
            bool completed = !string.IsNullOrWhiteSpace(controller.ReceiptId) && pack != null;
            int step = completed ? 2 : pack != null ? 1 : 0;
            string packId = pack?.Id;

            if (mountedStoreStep == step && mountedPackId == packId)
            {
                if (step == 1)
                {
                    cardMethodButton?.EnableInClassList("choice-selected", controller.PaymentMethod == CheckoutMethod.TestCard);
                    walletMethodButton?.EnableInClassList("choice-selected", controller.PaymentMethod == CheckoutMethod.TestWallet);
                    if (checkoutPaymentSummaryValue != null)
                        checkoutPaymentSummaryValue.text = PaymentName(controller.PaymentMethod);
                }
                return;
            }

            mountedStoreStep = step;
            mountedPackId = packId;
            cardMethodButton = null;
            walletMethodButton = null;
            checkoutPaymentSummaryValue = null;
            storeContentHost.Clear();

            if (step == 2)
            {
                BuildStoreReceipt(storeContentHost, pack);
                return;
            }

            if (step == 1)
            {
                BuildCheckout(storeContentHost, pack);
                return;
            }

            storeContentHost.Add(Heading("QM 币商店", "选购礼包，查看基础币、赠送币和到账总数。", "QM COIN STORE"));
            storeContentHost.Add(BuildStoreNotice("模拟商店", "标价为模拟美元金额，实际扣款为 " + NoCharge + "。"));
            AddStoreFeedback(storeContentHost);
            var grid = Box("shop-grid");
            for (int index = 0; index < CasinoController.Packs.Count; index++)
                grid.Add(BuildPack(CasinoController.Packs[index], index));
            storeContentHost.Add(grid);
        }

        private Button BuildPack(QmPack pack, int index)
        {
            var card = Btn(string.Empty, () => ChangeStoreStep(() => controller.SelectPack(pack.Id)),
                "shop-pack", "shop-pack-" + pack.Id);
            card.EnableInClassList("shop-pack-edge", index % 4 == 3);
            card.EnableInClassList("shop-pack-edge-narrow", index % 2 == 1);
            bool isMatched = pack.BonusCoins > 0 && pack.BonusCoins == pack.BaseCoins;
            card.EnableInClassList("shop-pack-match", isMatched);
            card.tooltip = CoinAmount(pack.Coins) + " 到账 · " + UsdAmount(pack.Usd);

            var header = Box("shop-pack-header");
            header.pickingMode = PickingMode.Ignore;
            header.Add(Txt("◈", "shop-pack-icon"));
            if (isMatched)
            {
                var badge = Txt("充多少送多少", "shop-pack-match-badge");
                badge.name = "shop-match-" + pack.Id;
                header.Add(badge);
            }
            card.Add(header);

            var contents = Box("shop-pack-body");
            contents.pickingMode = PickingMode.Ignore;
            contents.Add(Txt(Amount(pack.Coins), "shop-pack-coins"));
            contents.Add(Txt("QM 币到账", "shop-pack-currency"));
            card.Add(contents);

            var breakdown = Box("shop-pack-breakdown");
            breakdown.pickingMode = PickingMode.Ignore;
            breakdown.Add(Txt("基础 " + Amount(pack.BaseCoins), "shop-pack-base"));
            var bonus = Txt("赠送 +" + Amount(pack.BonusCoins), "shop-pack-bonus");
            bonus.EnableInClassList("none", pack.BonusCoins == 0);
            breakdown.Add(bonus);
            card.Add(breakdown);

            var footer = Box("shop-pack-footer");
            footer.pickingMode = PickingMode.Ignore;
            footer.Add(Txt(UsdAmount(pack.Usd), "shop-pack-price"));
            footer.Add(Txt("›", "shop-pack-arrow"));
            card.Add(footer);
            return card;
        }

        private void BuildCheckout(VisualElement body, QmPack pack)
        {
            body.Add(Heading("订单与付款", "核对礼包数量和金额后，选择付款方式。", "CHECKOUT"));
            body.Add(BuildStoreNotice("模拟结账", "本单在游戏内模拟结算。实际扣款为 " + NoCharge + "。"));
            AddStoreFeedback(body);

            var checkout = Box("shop-checkout");
            var methods = Box("shop-main");
            methods.Add(Txt("付款方式", "shop-title"));
            methods.Add(Txt("选择一种内置测试方式。", "shop-method-hint"));
            var choices = Box("shop-methods");
            cardMethodButton = BuildPaymentMethod(CheckoutMethod.TestCard, "卡", MockCard,
                "使用预设卡片体验付款授权。", "shop-method-card");
            walletMethodButton = BuildPaymentMethod(CheckoutMethod.TestWallet, "钱", "测试钱包",
                "使用本地测试钱包体验结账。", "shop-method-wallet");
            choices.Add(cardMethodButton);
            choices.Add(walletMethodButton);
            methods.Add(choices);
            methods.Add(Txt("确认支付后，QM 币会发放到当前余额。", "shop-payment-footer"));
            checkout.Add(methods);

            var summary = Box("shop-summary");
            summary.Add(Txt("订单摘要", "shop-title"));
            AddPackSummary(summary, pack, "预计到账");
            summary.Add(Box("shop-summary-divider"));
            var paymentRow = ShopSummaryRow("付款方式", PaymentName(controller.PaymentMethod));
            checkoutPaymentSummaryValue = paymentRow.Q<Label>(className: "shop-summary-value");
            summary.Add(paymentRow);
            summary.Add(ShopSummaryRow("模拟应付", UsdAmount(pack.Usd), total: true));
            summary.Add(ShopSummaryRow("实际扣款", NoCharge));
            var actions = Box("shop-actions");
            actions.Add(Btn("确认模拟支付", () => ChangeStoreStep(controller.ConfirmCheckout), "button-primary", "shop-confirm"));
            actions.Add(Btn("返回商店", () => ChangeStoreStep(controller.CancelCheckout), "button-secondary", "shop-cancel"));
            summary.Add(actions);
            checkout.Add(summary);
            body.Add(checkout);
        }

        private Button BuildPaymentMethod(CheckoutMethod method, string iconText, string label, string description, string name)
        {
            bool selected = method == controller.PaymentMethod;
            var button = Btn(string.Empty, () => controller.SelectPayment(method), "shop-method", name);
            button.EnableInClassList("choice-selected", selected);
            button.tooltip = label;

            var radio = Box("shop-method-radio");
            radio.pickingMode = PickingMode.Ignore;
            var dot = Box("shop-method-radio-dot");
            dot.pickingMode = PickingMode.Ignore;
            radio.Add(dot);
            button.Add(radio);
            button.Add(Txt(iconText, "shop-method-icon"));

            var info = Box("shop-method-info");
            info.pickingMode = PickingMode.Ignore;
            info.Add(Txt(label, "shop-method-label"));
            info.Add(Txt(description, "shop-method-detail"));
            button.Add(info);
            return button;
        }

        private void BuildStoreReceipt(VisualElement body, QmPack pack)
        {
            body.Add(Heading("模拟支付成功", "本次购买的 QM 币已到账。", "MOCK RECEIPT"));
            var receipt = Box("shop-receipt");
            receipt.name = "shop-receipt";
            receipt.Add(Txt("✓", "shop-receipt-mark"));
            receipt.Add(Txt("订单收据", "shop-title"));
            receipt.Add(Txt("订单 " + controller.ReceiptId, "shop-receipt-id"));
            AddPackSummary(receipt, pack, "本次到账");
            receipt.Add(ShopSummaryRow("当前余额", CoinAmount(controller.Balance)));
            receipt.Add(ShopSummaryRow("付款方式", PaymentName(controller.PaymentMethod)));
            receipt.Add(ShopSummaryRow("模拟订单额", UsdAmount(pack.Usd)));
            receipt.Add(ShopSummaryRow("实际扣款", NoCharge));
            var actions = Box("shop-actions");
            actions.Add(Btn("返回大厅", () => controller.Navigate(CasinoPage.Lobby), "button-secondary", "shop-receipt-lobby"));
            actions.Add(Btn("继续选购", () => ChangeStoreStep(controller.CancelCheckout), "button-primary", "shop-receipt-back"));
            receipt.Add(actions);
            body.Add(receipt);
        }

        private static VisualElement BuildStoreNotice(string title, string description)
        {
            var notice = Box("shop-intro");
            notice.Add(Txt(title, "shop-intro-label"));
            notice.Add(Txt(description, "shop-copy"));
            return notice;
        }

        private void AddStoreFeedback(VisualElement content)
        {
            if (!string.IsNullOrWhiteSpace(controller.StoreFeedback))
            {
                var feedback = Txt(controller.StoreFeedback, "shop-message");
                feedback.name = "shop-feedback";
                content.Add(feedback);
            }
        }

        private static void AddPackSummary(VisualElement summary, QmPack pack, string heading)
        {
            summary.Add(ShopSummaryRow("基础数量", CoinAmount(pack.BaseCoins)));
            summary.Add(ShopSummaryRow("赠送数量", "+" + CoinAmount(pack.BonusCoins)));
            summary.Add(ShopSummaryRow(heading, CoinAmount(pack.Coins), total: true));
        }

        private static VisualElement ShopSummaryRow(string name, string value, bool total = false)
        {
            var row = Box(total ? "shop-summary-row shop-summary-total" : "shop-summary-row");
            row.Add(Txt(name, "shop-summary-label"));
            row.Add(Txt(value, "shop-summary-value"));
            return row;
        }

        private void ChangeStoreStep(Action apply)
        {
            if (scroll != null)
                scroll.scrollOffset = Vector2.zero;
            apply();
        }

        private static string PaymentName(CheckoutMethod method) =>
            method == CheckoutMethod.TestWallet ? "测试钱包" : "测试卡 · 4242";

        private static string UsdAmount(decimal amount) =>
            "USD " + amount.ToString("#,0.00", CultureInfo.InvariantCulture);
    }
}
