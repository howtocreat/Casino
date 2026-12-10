using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    public sealed partial class CasinoView
    {
        private const string NoCharge = "USD 0.00";
        private const string MockCard = "测试信用卡 · •••• 4242";

        private VisualElement storeContentHost;
        private Button storeTabRechargeBtn;
        private Button storeTabDirectSaleBtn;
        private Button storeTabTreasureBtn;
        private VisualElement storeTabBodyHost;
        private Label storeFeedbackLabel;
        private Button cardMethodButton;
        private Button walletMethodButton;
        private Label checkoutPaymentSummaryValue;

        private StoreTab mountedStoreTab = (StoreTab)(-1);
        private int mountedStoreStep = -1;
        private string mountedPackId;
        private int mountedStoreCosmeticsRev = -1;
        private int mountedTreasureRev = -1;
        private long mountedStoreJincan = -1;
        private CosmeticCategory? directSaleCategoryFilter;
        private string directSaleSelection;
        private string treasurePreviewId = "table-golden-banquet";
        private VisualElement directSalePreview;
        private VisualElement treasurePreview;
        private VisualElement storeDialog;
        private VisualElement storeDialogReturnFocus;
        private bool quickRecharge;
        private TreasureDrawResult displayedTreasureResult;
        private readonly List<IVisualElementScheduledItem> treasureRevealTimers = new List<IVisualElementScheduledItem>();
        private readonly List<VisualElement> treasureHiddenCards = new List<VisualElement>();

        private void ResetStoreReferences()
        {
            CompleteTreasureReveal();
            CloseStoreDialog(restoreFocus: false);
            directSalePreview = null;
            treasurePreview = null;
            storeContentHost = null;
            storeTabRechargeBtn = null;
            storeTabDirectSaleBtn = null;
            storeTabTreasureBtn = null;
            storeTabBodyHost = null;
            storeFeedbackLabel = null;
            cardMethodButton = null;
            walletMethodButton = null;
            checkoutPaymentSummaryValue = null;
            mountedStoreTab = (StoreTab)(-1);
            mountedStoreStep = -1;
            mountedPackId = null;
            mountedStoreCosmeticsRev = -1;
            mountedTreasureRev = -1;
            mountedStoreJincan = -1;
        }

        private void CompleteTreasureReveal()
        {
            foreach (IVisualElementScheduledItem item in treasureRevealTimers)
                item?.Pause();
            treasureRevealTimers.Clear();
            foreach (VisualElement card in treasureHiddenCards)
                card.style.visibility = Visibility.Visible;
            treasureHiddenCards.Clear();
        }

        private void BuildStore(VisualElement body)
        {
            storeContentHost = Box("store-content-host");
            body.Add(Heading("雅局商店", "金灿为本机永久资产，可用于精品外观直售、藏宝阁祈愿及 1:10 兑换单机 QM 币。", "MACAU BOUTIQUE & TREASURE"));

            // 3-Tab Switcher
            var tabBar = Box("store-tabs");
            storeTabRechargeBtn = Btn("✦ 金灿充值", () => controller.SelectStoreTab(StoreTab.Recharge), "floor-tab store-tab", "store-tab-recharge");
            storeTabDirectSaleBtn = Btn("◈ 精品直售", () => controller.SelectStoreTab(StoreTab.DirectSale), "floor-tab store-tab", "store-tab-directsale");
            storeTabTreasureBtn = Btn("❖ 藏宝阁祈愿", () => controller.SelectStoreTab(StoreTab.Treasure), "floor-tab store-tab", "store-tab-treasure");
            tabBar.Add(storeTabRechargeBtn);
            tabBar.Add(storeTabDirectSaleBtn);
            tabBar.Add(storeTabTreasureBtn);
            body.Add(tabBar);

            storeFeedbackLabel = Txt(string.Empty, "shop-message");
            storeFeedbackLabel.name = "shop-feedback";
            storeFeedbackLabel.style.display = DisplayStyle.None;
            body.Add(storeFeedbackLabel);

            storeTabBodyHost = Box("store-tab-body");
            storeContentHost.Add(storeTabBodyHost);
            body.Add(storeContentHost);

            RefreshStore();
        }

        private void RefreshStore()
        {
            if (storeTabBodyHost == null)
                return;
            if (controller.CompactAnimations)
                CompleteTreasureReveal();

            StoreTab activeTab = controller.ActiveStoreTab;
            storeTabRechargeBtn?.EnableInClassList("choice-selected", activeTab == StoreTab.Recharge);
            storeTabDirectSaleBtn?.EnableInClassList("choice-selected", activeTab == StoreTab.DirectSale);
            storeTabTreasureBtn?.EnableInClassList("choice-selected", activeTab == StoreTab.Treasure);

            if (storeFeedbackLabel != null)
            {
                string msg = !string.IsNullOrWhiteSpace(controller.AccountWarning)
                    ? controller.AccountWarning
                    : controller.StoreFeedback;
                storeFeedbackLabel.text = msg ?? string.Empty;
                storeFeedbackLabel.style.display = string.IsNullOrWhiteSpace(msg) ? DisplayStyle.None : DisplayStyle.Flex;
            }

            JincanPack pack = activeTab == StoreTab.Recharge ? controller.CheckoutPack : null;
            bool completed = !string.IsNullOrWhiteSpace(controller.ReceiptId) && pack != null;
            int step = completed ? 2 : pack != null ? 1 : 0;
            string packId = pack?.Id;

            bool sameRechargeCheckout = activeTab == StoreTab.Recharge && mountedStoreTab == StoreTab.Recharge &&
                mountedStoreStep == step && mountedPackId == packId && step > 0;
            if (sameRechargeCheckout)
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

            bool needRebuild = mountedStoreTab != activeTab ||
                mountedStoreStep != step ||
                mountedPackId != packId ||
                mountedStoreCosmeticsRev != controller.CosmeticsRevision ||
                mountedTreasureRev != controller.TreasureDrawRevision ||
                mountedStoreJincan != controller.JincanBalance;

            if (!needRebuild)
                return;

            CompleteTreasureReveal();
            if (mountedStoreTab != activeTab)
            {
                CloseStoreDialog(restoreFocus: false);
                controller.StopBgmPreview(notify: false);
            }
            mountedStoreTab = activeTab;
            mountedStoreStep = step;
            mountedPackId = packId;
            mountedStoreCosmeticsRev = controller.CosmeticsRevision;
            mountedTreasureRev = controller.TreasureDrawRevision;
            mountedStoreJincan = controller.JincanBalance;
            cardMethodButton = null;
            walletMethodButton = null;
            checkoutPaymentSummaryValue = null;
            storeTabBodyHost.Clear();

            switch (activeTab)
            {
                case StoreTab.Recharge:
                    if (step == 2)
                        BuildStoreReceipt(storeTabBodyHost, pack);
                    else if (step == 1)
                        BuildCheckout(storeTabBodyHost, pack);
                    else
                        BuildJincanRechargeTab(storeTabBodyHost);
                    break;
                case StoreTab.DirectSale:
                    BuildDirectSaleTab(storeTabBodyHost);
                    break;
                case StoreTab.Treasure:
                    BuildTreasureTab(storeTabBodyHost);
                    break;
            }
        }

        // === Tab 1: 金灿充值 ===

        private void BuildJincanRechargeTab(VisualElement host)
        {
            host.Add(BuildStoreNotice("模拟金灿充值",
                $"标价为模拟美元金额，实际扣款为 {NoCharge}。金灿永久保存于 account.json；如需单机 QM 币，可点击右上角 QM 币「+」按 1:10 实时兑换。"));
            var quick = new Toggle("一键快捷到账") { value = quickRecharge, name = "shop-quick-recharge" };
            quick.AddToClassList("phase-shop-field");
            quick.tooltip = $"开启后，选择礼包即到账并显示凭条。实际扣款 {NoCharge}。";
            quick.RegisterValueChangedCallback(evt => quickRecharge = evt.newValue);
            host.Add(quick);

            var grid = Box("shop-grid");
            for (int index = 0; index < CasinoController.Packs.Count; index++)
                grid.Add(BuildJincanPackCard(CasinoController.Packs[index], index));
            host.Add(grid);
        }

        private Button BuildJincanPackCard(JincanPack pack, int index)
        {
            var card = Btn(string.Empty, () => ChangeStoreStep(() => controller.SelectPack(pack.Id, quickRecharge)),
                "shop-pack shop-pack-jincan", "shop-pack-" + pack.Id);
            card.EnableInClassList("shop-pack-edge", index % 4 == 3);
            card.EnableInClassList("shop-pack-edge-narrow", index % 2 == 1);
            bool isTopTier = pack.BonusJincan >= 600;
            card.EnableInClassList("shop-pack-match", isTopTier);
            card.tooltip = JincanAmount(pack.TotalJincan) + " 到账 · " + UsdAmount(pack.Usd);

            var header = Box("shop-pack-header");
            header.pickingMode = PickingMode.Ignore;
            header.Add(Txt("✦", "shop-pack-icon shop-pack-jincan-icon"));
            if (pack.BonusJincan > 0)
            {
                int bonusPct = Mathf.RoundToInt(pack.BonusJincan * 100f / pack.BaseJincan);
                var badge = Txt(isTopTier ? $"超值 +{bonusPct}%" : $"赠 +{pack.BonusJincan}", "shop-pack-match-badge");
                badge.name = "shop-match-" + pack.Id;
                header.Add(badge);
            }
            card.Add(header);

            var contents = Box("shop-pack-body");
            contents.pickingMode = PickingMode.Ignore;
            contents.Add(Txt(Amount(pack.TotalJincan), "shop-pack-coins"));
            contents.Add(Txt("金灿直充到账", "shop-pack-currency"));
            card.Add(contents);

            var breakdown = Box("shop-pack-breakdown");
            breakdown.pickingMode = PickingMode.Ignore;
            breakdown.Add(Txt("基础 " + Amount(pack.BaseJincan), "shop-pack-base"));
            var bonus = Txt("赠送 +" + Amount(pack.BonusJincan), "shop-pack-bonus");
            bonus.EnableInClassList("none", pack.BonusJincan == 0);
            breakdown.Add(bonus);
            card.Add(breakdown);

            var footer = Box("shop-pack-footer");
            footer.pickingMode = PickingMode.Ignore;
            footer.Add(Txt(UsdAmount(pack.Usd), "shop-pack-price"));
            footer.Add(Txt("›", "shop-pack-arrow"));
            card.Add(footer);
            return card;
        }

        private void BuildCheckout(VisualElement body, JincanPack pack)
        {
            body.Add(BuildStoreNotice("模拟结账 · 金灿直充",
                $"本单在游戏内模拟结算，实际扣款为 {NoCharge}。确认后金灿将永久写入本机账户。"));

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
            methods.Add(Txt("确认模拟支付后，金灿会立即发放至您的永久金灿余额。", "shop-payment-footer"));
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
            actions.Add(Btn("返回礼包列表", () => ChangeStoreStep(controller.CancelCheckout), "button-secondary", "shop-cancel"));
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

        private void BuildStoreReceipt(VisualElement body, JincanPack pack)
        {
            var receipt = Box("shop-receipt");
            receipt.name = "shop-receipt";
            receipt.Add(Txt("✓", "shop-receipt-mark"));
            receipt.Add(Txt("模拟支付成功 · 订单收据", "shop-title"));
            receipt.Add(Txt("订单 " + controller.ReceiptId, "shop-receipt-id"));
            AddPackSummary(receipt, pack, "本次到账");
            receipt.Add(ShopSummaryRow("当前金灿余额", "✦ " + JincanAmount(controller.JincanBalance)));
            receipt.Add(ShopSummaryRow("付款方式", PaymentName(controller.PaymentMethod)));
            receipt.Add(ShopSummaryRow("模拟订单额", UsdAmount(pack.Usd)));
            receipt.Add(ShopSummaryRow("实际扣款", NoCharge));
            var actions = Box("shop-actions");
            actions.Add(Btn("前往精品直售", () => controller.SelectStoreTab(StoreTab.DirectSale), "button-secondary", "shop-receipt-direct"));
            actions.Add(Btn("前往藏宝阁祈愿", () => controller.SelectStoreTab(StoreTab.Treasure), "button-secondary", "shop-receipt-treasure"));
            actions.Add(Btn("继续充值", () => ChangeStoreStep(controller.CancelCheckout), "button-primary", "shop-receipt-back"));
            receipt.Add(actions);
            body.Add(receipt);
        }

        // === Tab 2: 精品直售 ===

        private void BuildDirectSaleTab(VisualElement host)
        {
            host.Add(BuildStoreNotice("精品直售 · 永久外观",
                "使用金灿直接购入卡背皮肤、牌局背景、筹码外观、牌面风格、限定流光头像框、联机高级特效与原创爵士唱片，单机与联机共享生效。"));

            var filterRow = Box("floor-tabs store-category-filters");
            var allBtn = Btn("全部精品", () =>
            {
                directSaleCategoryFilter = null;
                mountedStoreCosmeticsRev = -1;
                RefreshStore();
            }, "floor-tab", "shop-filter-all");
            allBtn.EnableInClassList("choice-selected", !directSaleCategoryFilter.HasValue);
            filterRow.Add(allBtn);

            foreach (CosmeticCategory cat in Enum.GetValues(typeof(CosmeticCategory)))
            {
                CosmeticCategory captured = cat;
                var catBtn = Btn(CosmeticCategoryName(captured), () =>
                {
                    directSaleCategoryFilter = captured;
                    mountedStoreCosmeticsRev = -1;
                    RefreshStore();
                }, "floor-tab", "shop-filter-" + captured.ToString().ToLowerInvariant());
                catBtn.EnableInClassList("choice-selected", directSaleCategoryFilter == captured);
                filterRow.Add(catBtn);
            }
            host.Add(filterRow);

            var directItems = CosmeticCatalog.Items
                .Where(item => item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale) &&
                               (!directSaleCategoryFilter.HasValue || item.Category == directSaleCategoryFilter.Value))
                .ToArray();

            directSalePreview = Box("phase-cosmetic-showcase");
            directSalePreview.name = "shop-direct-preview";
            host.Add(directSalePreview);
            ShowDirectSalePreview(directItems.FirstOrDefault(item => item.Id == directSaleSelection), reveal: false);

            var grid = Box("cosmetic-grid");
            grid.name = "store-directsale-grid";
            foreach (CosmeticItem item in directItems)
                grid.Add(BuildDirectSaleCard(item));
            host.Add(grid);
        }

        private VisualElement BuildDirectSaleCard(CosmeticItem item)
        {
            bool owned = controller.OwnsCosmetic(item.Id);
            bool equipped = controller.IsCosmeticEquipped(item.Id);

            var card = Box("cosmetic-card " + CosmeticRarityClass(item.Rarity));
            card.name = "shop-item-" + item.Id;
            card.EnableInClassList("cosmetic-owned", owned);
            card.EnableInClassList("cosmetic-equipped", equipped);

            var topBar = Box("cosmetic-card-top");
            topBar.Add(Txt(CosmeticCategoryName(item.Category), "cosmetic-cat-tag"));
            topBar.Add(Txt(CosmeticRarityName(item.Rarity), "cosmetic-rarity-badge " + CosmeticRarityClass(item.Rarity)));
            card.Add(topBar);

            var thumbHost = Btn(string.Empty, () => ShowDirectSalePreview(item), "cosmetic-thumb-host cosmetic-thumb-btn",
                "shop-preview-" + item.Id);
            thumbHost.tooltip = "预览 " + item.Name;
            thumbHost.Add(BuildCosmeticThumbnail(item));
            card.Add(thumbHost);

            card.Add(Txt(item.Name, "cosmetic-card-title shell-truncate"));
            card.Add(Txt(item.Description, "cosmetic-card-desc"));
            card.RegisterCallback<ClickEvent>(evt =>
            {
                for (var target = evt.target as VisualElement; target != card; target = target?.parent)
                    if (target == null || target is Button)
                        return;
                ShowDirectSalePreview(item);
            });

            var footer = Box("cosmetic-card-footer");
            footer.Add(Txt(owned ? "已拥有" : $"✦ {item.JincanPrice:N0} 金灿",
                (owned ? "cosmetic-status-owned" : "cosmetic-price-tag") + " shell-truncate"));
            footer.Add(DirectSaleAction(item, string.Empty));
            card.Add(footer);
            return card;
        }

        private Button DirectSaleAction(CosmeticItem item, string suffix)
        {
            bool owned = controller.OwnsCosmetic(item.Id);
            bool equipped = controller.IsCosmeticEquipped(item.Id);
            var action = Btn(equipped ? "使用中" : owned ? "立即穿戴" : "立即购买", () =>
            {
                if (owned)
                    controller.EquipCosmetic(item.Id);
                else
                    controller.BuyCosmetic(item.Id);
            }, "button-primary cosmetic-action-btn", (owned ? "shop-equip-" : "shop-buy-") + item.Id + suffix);
            action.SetEnabled(!equipped);
            return action;
        }

        private void ShowDirectSalePreview(CosmeticItem item, bool reveal = true)
        {
            directSalePreview.Clear();
            directSalePreview.style.display = item == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (item == null)
                return;
            directSaleSelection = item.Id;
            var details = BuildShopPreview(directSalePreview, item);
            details.Add(DirectSaleAction(item, "-stage"));
            if (reveal)
            {
                ScrollStoreToTop();
                details.Q<Button>()?.Focus();
            }
        }

        private VisualElement BuildShopPreview(VisualElement host, CosmeticItem item)
        {
            var stage = Box("collection-preview-stage");
            PopulateLargeCosmeticPreview(stage, item);
            host.Add(stage);
            var details = Box("collection-preview-info");
            details.Add(RarityBadge(item.Rarity));
            details.Add(Txt(item.Name, "collection-preview-title shell-truncate"));
            details.Add(Txt(item.Description, "collection-preview-desc"));
            if (item.Category == CosmeticCategory.BgmTrack)
            {
                bool equipped = controller.IsCosmeticEquipped(item.Id);
                Button audition = null;
                string AuditionText() => equipped ? "当前播放中" :
                    controller.PreviewingBgmTrackId == item.Id ? "停止试听" : "试听此乐章";
                audition = Btn(AuditionText(), () =>
                {
                    if (controller.PreviewingBgmTrackId == item.Id)
                        controller.StopBgmPreview();
                    else
                        controller.PreviewBgmTrack(item.Id);
                    stage.Q<CasinoBgmDiscGraphic>()?.SetSpinning(controller.PreviewingBgmTrackId == item.Id);
                    audition.text = AuditionText();
                }, "button-secondary", "shop-stage-audition");
                audition.SetEnabled(!equipped);
                details.Add(audition);
            }
            host.Add(details);
            return details;
        }

        private static Label RarityBadge(CosmeticRarity rarity) =>
            Txt(CosmeticRarityName(rarity), "cosmetic-rarity-badge " + CosmeticRarityClass(rarity));

        // === Tab 3: 藏宝阁祈愿 ===

        private void BuildTreasureTab(VisualElement host)
        {
            AccountAssets assets = controller.AccountAssets;
            int legendary = assets?.LegendaryPityCounter ?? 0;
            int epic = assets?.EpicPityCounter ?? 0;
            long starlight = assets?.Starlight ?? 0;
            var panel = Box("treasure-control-panel");
            var funds = Box("phase-actions");
            funds.Add(Txt($"✦ 金灿 {controller.JincanBalance:N0}", "treasure-jincan-inline shell-truncate"));
            funds.Add(Txt($"❖ 藏宝星辉 {starlight:N0}", "treasure-pity-text shell-truncate"));
            panel.Add(funds);

            var meters = Box("phase-treasure-meters");
            bool softPity = legendary + 1 >= TreasureEngine.FirstSoftPity;
            meters.Add(PityMeter($"传说保底 {legendary} / {TreasureEngine.LegendaryPityLimit} · 距必得传说还差 {TreasureEngine.LegendaryPityLimit - legendary} 抽",
                legendary, TreasureEngine.LegendaryPityLimit, "treasure-pity", softPity));
            meters.Add(PityMeter($"史诗保底 {epic} / {TreasureEngine.EpicPityLimit}",
                epic, TreasureEngine.EpicPityLimit, "treasure-epic-pity", false));
            panel.Add(meters);
            if (softPity)
                panel.Add(Txt($"软保底递升 · 第 {legendary + 1} 抽出传说概率 {TreasureEngine.LegendaryProbability(legendary):0.0%}",
                    "treasure-soft-copy party-wrap"));

            panel.Add(BuildTreasureWish(assets));
            var drawRow = Box("treasure-draw-actions phase-actions");
            AddDraw("单次祈愿", 1);
            AddDraw("五连祈愿", 5);
            AddDraw("十连祈愿", 10);
            panel.Add(drawRow);
            void AddDraw(string title, int count)
            {
                drawRow.Add(Btn($"{title} · ✦ {TreasureEngine.DrawCost(count)} 金灿", () => RequestTreasureDraw(count),
                    (count == 10 ? "button-primary" : "button-secondary") + " treasure-draw-btn", "treasure-draw-" + count));
            }

            var links = Box("phase-actions");
            Button odds = null;
            odds = Btn("概率与保底规则", () => OpenStoreDialog("概率与保底规则", BuildTreasureOdds(), odds),
                "button-secondary", "treasure-open-odds");
            links.Add(odds);
            Button history = null;
            history = Btn($"最近 {TreasureEngine.HistoryLimit} 条抽卡历史",
                () => OpenStoreDialog("抽卡历史 · 最新在前", BuildTreasureHistory(), history),
                "button-secondary", "treasure-open-history");
            links.Add(history);
            panel.Add(links);
            host.Add(panel);

            if (controller.LastTreasureResult is TreasureDrawResult result && result.Code == AccountResultCode.Success)
                host.Add(BuildTreasureResultsPanel(result));

            CosmeticItem[] pool = CosmeticCatalog.Items
                .Where(item => item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw)).ToArray();
            int previewIndex = Math.Max(0, Array.FindIndex(pool, item => item.Id == treasurePreviewId));
            treasurePreview = Box("phase-cosmetic-showcase");
            treasurePreview.name = "treasure-preview-stage";
            host.Add(treasurePreview);

            var poolSection = Box("treasure-pool-section");
            poolSection.name = "treasure-preview-strip";
            var poolHeader = Box("treasure-pool-header");
            poolHeader.Add(Txt("奖池外观预览", "play-title"));
            poolHeader.Add(Txt("点击下方缩略卡片，即时在上方大舞台切换预览", "floor-muted"));
            poolSection.Add(poolHeader);

            var poolCards = new Dictionary<string, Button>(StringComparer.Ordinal);
            void ShowPreview(CosmeticItem item, bool scrollToPreview)
            {
                if (item == null)
                    return;
                treasurePreviewId = item.Id;
                foreach (var kv in poolCards)
                    kv.Value.EnableInClassList("choice-selected", kv.Key == item.Id);
                treasurePreview.Clear();
                BuildShopPreview(treasurePreview, item);
                ScrollView scroller = treasurePreview.GetFirstAncestorOfType<ScrollView>();
                if (scrollToPreview && scroller?.panel != null)
                    scroller.ScrollTo(treasurePreview);
            }

            CosmeticRarity[] rarityOrder = { CosmeticRarity.Legendary, CosmeticRarity.Epic, CosmeticRarity.Rare };
            foreach (CosmeticRarity rarity in rarityOrder)
            {
                CosmeticItem[] groupItems = pool.Where(item => item.Rarity == rarity).ToArray();
                if (groupItems.Length == 0)
                    continue;
                var groupHead = Box("treasure-pool-group-header");
                groupHead.Add(RarityBadge(rarity));
                groupHead.Add(Txt($"{groupItems.Length} 款", "treasure-pool-group-count"));
                poolSection.Add(groupHead);

                var strip = Box("treasure-pool-strip");
                foreach (CosmeticItem item in groupItems)
                {
                    CosmeticItem captured = item;
                    bool owned = controller.OwnsCosmetic(captured.Id);
                    var card = Btn(string.Empty, () => ShowPreview(captured, false),
                        "treasure-pool-card " + CosmeticRarityClass(captured.Rarity),
                        "treasure-pool-card-" + captured.Id);
                    card.tooltip = $"{CosmeticRarityName(captured.Rarity)} · {captured.Name}（{captured.Description}）";
                    var cardTop = Box("treasure-pool-card-top");
                    cardTop.pickingMode = PickingMode.Ignore;
                    cardTop.Add(Txt(CosmeticCategoryName(captured.Category), "cosmetic-cat-tag shell-truncate"));
                    if (owned)
                        cardTop.Add(Txt("已拥有", "treasure-pool-owned-dot"));
                    card.Add(cardTop);

                    var thumb = Box("treasure-pool-thumb");
                    thumb.pickingMode = PickingMode.Ignore;
                    thumb.Add(BuildCosmeticThumbnail(captured));
                    card.Add(thumb);

                    card.Add(Txt(captured.Name, "treasure-pool-card-name shell-truncate"));
                    poolCards[captured.Id] = card;
                    strip.Add(card);
                }
                poolSection.Add(strip);
            }
            host.Add(poolSection);
            ShowPreview(pool[previewIndex], false);

            var redemption = Box("treasure-control-panel");
            redemption.name = "treasure-redemption";
            redemption.Add(Txt("星辉定向兑换", "play-title"));
            foreach (CosmeticItem item in pool.Where(item => item.StarlightPrice.HasValue))
            {
                var row = Box("phase-redemption-row");
                row.Add(RarityBadge(item.Rarity));
                row.Add(Btn(item.Name, () => ShowPreview(item, true), "button-secondary shell-truncate phase-redemption-name", "treasure-preview-" + item.Id));
                bool owned = controller.OwnsCosmetic(item.Id);
                Button redeem = Btn(owned ? "已拥有" : $"兑换 · {item.StarlightPrice:N0} 星辉",
                    () => controller.RedeemTreasureCosmetic(item), "button-primary", "treasure-redeem-" + item.Id);
                redeem.SetEnabled(!owned && starlight >= item.StarlightPrice.Value);
                row.Add(redeem);
                redemption.Add(row);
            }
            host.Add(redemption);
        }

        private VisualElement BuildTreasureWish(AccountAssets assets)
        {
            var wish = Box("phase-wish-slot");
            IReadOnlyList<CosmeticItem> targets = TreasureEngine.LegendaryPool;
            int current = targets.ToList().FindIndex(item => item.Id == assets?.WishTargetId);
            var choices = new[] { "未选择心愿" }.Concat(targets.Select(item => item.Name)).ToList();
            var wishTarget = new DropdownField("心愿定轨", choices, current + 1) { name = "treasure-wish-target" };
            wishTarget.AddToClassList("phase-shop-field");
            Label status = Txt(assets?.WishFatePoints == 1 ? "已满轨·下次必中" : "0/1", "treasure-pity-text shell-truncate");
            status.name = "treasure-wish-status";
            status.tooltip = "选定目标后，获得非目标传说会累积一点定轨；满轨后下一次传说必为目标。";
            wish.Add(wishTarget);
            wish.Add(status);
            wishTarget.RegisterValueChangedCallback(evt =>
            {
                int index = wishTarget.index;
                string target = index <= 0 ? null : targets[index - 1].Id;
                if (assets?.WishFatePoints != 1)
                {
                    controller.SetTreasureWish(target);
                    wishTarget.SetValueWithoutNotify(choices[targets.ToList().FindIndex(item => item.Id == controller.AccountAssets?.WishTargetId) + 1]);
                    return;
                }
                wishTarget.SetValueWithoutNotify(evt.previousValue);
                var confirm = Box("phase-modal-copy");
                confirm.Add(Txt("更改心愿会清空当前定轨。请选择是否继续。", "party-wrap"));
                var actions = Box("phase-actions");
                actions.Add(Btn("保留当前心愿", () => CloseStoreDialog(), "button-secondary", "treasure-wish-keep"));
                actions.Add(Btn("确认更改", () =>
                {
                    CloseStoreDialog();
                    controller.SetTreasureWish(target);
                }, "button-primary", "treasure-wish-confirm"));
                confirm.Add(actions);
                OpenStoreDialog("更改心愿", confirm, wishTarget);
            });
            return wish;
        }

        private static VisualElement PityMeter(string caption, int value, int max, string name, bool soft)
        {
            var meter = Box("phase-treasure-meter");
            meter.EnableInClassList("treasure-soft-pity", soft);
            meter.EnableInClassList("phase-epic-meter", max == TreasureEngine.EpicPityLimit);
            var label = Txt(caption, "treasure-pity-text shell-truncate");
            label.name = name + "-label";
            meter.Add(label);
            var track = Box("treasure-pity-track");
            var fill = Box("treasure-pity-fill");
            fill.name = name + "-fill";
            fill.style.width = Length.Percent(value * 100f / max);
            fill.EnableInClassList("phase-epic-fill", max == TreasureEngine.EpicPityLimit);
            track.Add(fill);
            meter.Add(track);
            return meter;
        }

        private static VisualElement BuildTreasureOdds()
        {
            var content = Box("phase-treasure-disclosure");
            content.name = "treasure-odds-panel";
            foreach (TreasureOdds odds in TreasureEngine.BaseOdds)
            {
                string label = odds.Kind switch
                {
                    TreasurePrizeKind.LegendaryCosmetic => "传说外观",
                    TreasurePrizeKind.EpicCosmetic => "史诗外观",
                    TreasurePrizeKind.RareCosmetic => "稀有外观",
                    _ => "返还 5、10 或 20 金灿"
                };
                content.Add(ShopSummaryRow(label, $"{odds.Percent:0.##}%"));
            }
            decimal increase = TreasureEngine.LegendaryProbability(TreasureEngine.FirstSoftPity - 1) -
                TreasureEngine.LegendaryProbability(TreasureEngine.FirstSoftPity - 2);
            content.Add(Txt($"以上为基础概率。同品质的外观等概率出现，定轨生效时按心愿发放。返还档内 5、10、20 金灿的概率依次为 31.25%、37.5%、31.25%。", "phase-modal-copy party-wrap"));
            content.Add(Txt($"从第 {TreasureEngine.FirstSoftPity} 抽起，传说概率逐抽增加 {(increase * 100):0.##} 个百分点，其他基础概率按原比例压缩。第 {TreasureEngine.LegendaryPityLimit} 抽必出传说。连续 {TreasureEngine.EpicPityLimit - 1} 抽未出史诗或传说，第 {TreasureEngine.EpicPityLimit} 抽至少史诗。抽到传说时，两条保底均重新计数。", "phase-modal-copy party-wrap"));
            content.Add(Txt("选定心愿后，抽到其他传说会积 1 点定轨。满轨后，下次获得传说时必为心愿外观。更改或清除心愿会清空定轨。", "phase-modal-copy party-wrap"));
            content.Add(Txt($"每抽获得 {TreasureEngine.StarlightPerDraw} 星辉。重复外观额外获得星辉，稀有 +{TreasureEngine.DuplicateStarlightFor(CosmeticRarity.Rare)}、史诗 +{TreasureEngine.DuplicateStarlightFor(CosmeticRarity.Epic)}、传说 +{TreasureEngine.DuplicateStarlightFor(CosmeticRarity.Legendary)}。", "phase-modal-copy party-wrap"));
            return content;
        }

        private VisualElement BuildTreasureHistory()
        {
            var content = Box("phase-treasure-history");
            IReadOnlyList<TreasurePrize> history = controller.AccountAssets?.TreasureHistory ?? Array.Empty<TreasurePrize>();
            if (history.Count == 0)
                content.Add(Txt("完成祈愿后，这里会显示抽卡结果。", "floor-muted party-wrap"));
            for (int i = history.Count - 1; i >= 0; i--)
            {
                TreasurePrize prize = history[i];
                CosmeticCatalog.TryGet(prize.CosmeticId, out CosmeticItem item);
                var row = Box("phase-history-entry");
                row.Add(RarityBadge(item?.Rarity ?? CosmeticRarity.Common));
                row.Add(Txt(item?.Name ?? $"+{prize.JincanReturned} 金灿", "shell-truncate phase-history-name"));
                row.Add(Txt(PrizeDetails(prize), "shell-truncate"));
                content.Add(row);
            }
            return content;
        }

        private double nextTreasureDrawAt;

        internal void RequestTreasureDraw(int count)
        {
            double time = Time.realtimeSinceStartupAsDouble;
            if (!controller.CanDrawTreasure || time < nextTreasureDrawAt || treasureHiddenCards.Count > 0)
                return;

            nextTreasureDrawAt = time + .5;
            controller.DrawTreasure(count);
        }

        private VisualElement BuildTreasureResultsPanel(TreasureDrawResult result)
        {
            var panel = Box("treasure-results-panel");
            panel.name = "treasure-results-panel";
            var heading = Box("treasure-results-header");
            string title = result.Prizes.Count == 10 ? "十连祈愿揭晓" : result.Prizes.Count == 5 ? "五连祈愿揭晓" : "单次祈愿揭晓";
            heading.Add(Txt(title, "play-title shell-truncate"));
            heading.Add(Txt($"✦ 消耗 {result.JincanSpent} · 返还 {result.JincanReturned}　❖ 星辉 +{result.StarlightGranted}",
                "treasure-results-summary shell-truncate"));
            panel.Add(heading);

            var row = Box("treasure-results-row");
            bool stagger = !controller.CompactAnimations && !Application.isBatchMode &&
                !ReferenceEquals(displayedTreasureResult, result) && result.Prizes.Count > 1;
            displayedTreasureResult = result;
            for (int i = 0; i < result.Prizes.Count; i++)
            {
                VisualElement card = BuildTreasurePrizeCard(result.Prizes[i], i);
                row.Add(card);
                if (stagger)
                {
                    card.style.visibility = Visibility.Hidden;
                    treasureHiddenCards.Add(card);
                    treasureRevealTimers.Add(card.schedule.Execute(() =>
                    {
                        card.style.visibility = Visibility.Visible;
                        treasureHiddenCards.Remove(card);
                        if (treasureHiddenCards.Count == 0)
                            treasureRevealTimers.Clear();
                    }).StartingIn(i * 150L + 40L));
                }
            }
            panel.Add(row);
            panel.RegisterCallback<DetachFromPanelEvent>(_ => CompleteTreasureReveal());
            return panel;
        }

        private VisualElement BuildTreasurePrizeCard(TreasurePrize prize, int index)
        {
            CosmeticCatalog.TryGet(prize.CosmeticId, out CosmeticItem item);
            CosmeticRarity rarity = item?.Rarity ?? CosmeticRarity.Common;
            var card = Box("treasure-prize-card " + CosmeticRarityClass(rarity));
            card.name = "treasure-prize-" + index;
            card.Add(RarityBadge(rarity));
            if (item == null)
                card.Add(Txt("✦", "treasure-rebate-icon"));
            else
            {
                var thumb = Btn(string.Empty, () =>
                {
                    var showcase = Box("phase-cosmetic-showcase");
                    BuildShopPreview(showcase, item);
                    OpenStoreDialog("外观预览", showcase, card.Q<Button>());
                }, "treasure-prize-thumb cosmetic-thumb-btn", "treasure-prize-preview-" + index);
                thumb.tooltip = "预览 " + item.Name;
                thumb.Add(BuildCosmeticThumbnail(item));
                card.Add(thumb);
            }
            card.Add(Txt(item?.Name ?? $"+{prize.JincanReturned} 金灿", "treasure-prize-title shell-truncate"));
            card.Add(Txt(PrizeDetails(prize), "treasure-prize-sub party-wrap"));
            if (item != null && !controller.IsCosmeticEquipped(item.Id))
                card.Add(Btn("立即穿戴", () => controller.EquipCosmetic(item.Id),
                    "button-secondary cosmetic-action-btn", "treasure-equip-" + index));
            return card;
        }

        private static string PrizeDetails(TreasurePrize prize)
        {
            string reward = prize.Kind == TreasurePrizeKind.JincanRebate ? "返还" : prize.IsDuplicate ? "重复" : "新外观";
            string pity = prize.IsWishGuarantee ? " · 定轨" : prize.IsHardPity || prize.IsEpicPity ? " · 保底" : string.Empty;
            return $"{reward}{pity} · +{prize.StarlightGranted} 星辉";
        }

        private void OpenStoreDialog(string title, VisualElement content, VisualElement trigger)
        {
            CloseStoreDialog(restoreFocus: false);
            storeDialogReturnFocus = trigger;
            storeDialog = Box("casino global-overlay shell-confirmation");
            var panel = Box("shell-confirmation-panel phase-store-dialog");
            var header = Box("phase-actions phase-dialog-header");
            header.Add(Txt(title, "play-title shell-truncate"));
            var close = Btn("关闭", () => CloseStoreDialog(), "button-secondary", "store-dialog-close");
            header.Add(close);
            panel.Add(header);
            var scroller = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroller.AddToClassList("phase-dialog-scroll");
            scroller.Add(content);
            panel.Add(scroller);
            storeDialog.Add(panel);
            storeDialog.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == storeDialog)
                    CloseStoreDialog();
            });
            VisualElement host = root;
            for (var parent = root.parent; parent != null; parent = parent.parent)
                if (parent.name == "GlobalOverlayRoot")
                {
                    host = parent;
                    break;
                }
            host.Add(storeDialog);
            close.Focus();
        }

        private bool CloseStoreDialog(bool restoreFocus = true)
        {
            if (storeDialog == null)
                return false;
            storeDialog.RemoveFromHierarchy();
            storeDialog = null;
            if (restoreFocus && storeDialogReturnFocus?.panel != null)
                storeDialogReturnFocus.Focus();
            storeDialogReturnFocus = null;
            return true;
        }

        internal bool KeepStoreDialogFocus(VisualElement focused)
        {
            if (storeDialog == null)
                return false;
            if (!storeDialog.Contains(focused))
                storeDialog.Q<Button>("store-dialog-close")?.Focus();
            return true;
        }

        private void ScrollStoreToTop()
        {
            ScrollView scroller = scroll ?? root.GetFirstAncestorOfType<ScrollView>();
            if (scroller != null)
                scroller.scrollOffset = Vector2.zero;
        }

        private static VisualElement BuildStoreNotice(string title, string description)
        {
            var notice = Box("shop-intro");
            notice.Add(Txt(title, "shop-intro-label"));
            notice.Add(Txt(description, "shop-copy"));
            return notice;
        }

        private static void AddPackSummary(VisualElement summary, JincanPack pack, string heading)
        {
            summary.Add(ShopSummaryRow("基础金灿", "✦ " + JincanAmount(pack.BaseJincan)));
            summary.Add(ShopSummaryRow("赠送金灿", "+✦ " + JincanAmount(pack.BonusJincan)));
            summary.Add(ShopSummaryRow(heading, "✦ " + JincanAmount(pack.TotalJincan), total: true));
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
            ScrollStoreToTop();
            apply();
        }

        private static string PaymentName(CheckoutMethod method) =>
            method == CheckoutMethod.TestWallet ? "测试钱包" : "测试卡 · 4242";

        private static string UsdAmount(decimal amount) =>
            "USD " + amount.ToString("#,0.00", CultureInfo.InvariantCulture);
    }
}
