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
        private string treasurePreviewThemeId = "table-golden-banquet";
        private readonly List<IVisualElementScheduledItem> treasureRevealTimers = new List<IVisualElementScheduledItem>();

        private void ResetStoreReferences()
        {
            CancelTreasureRevealTimers();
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

        private void CancelTreasureRevealTimers()
        {
            foreach (IVisualElementScheduledItem item in treasureRevealTimers)
                item?.Pause();
            treasureRevealTimers.Clear();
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

            CancelTreasureRevealTimers();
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

            var grid = Box("shop-grid");
            for (int index = 0; index < CasinoController.Packs.Count; index++)
                grid.Add(BuildJincanPackCard(CasinoController.Packs[index], index));
            host.Add(grid);
        }

        private Button BuildJincanPackCard(JincanPack pack, int index)
        {
            var card = Btn(string.Empty, () => ChangeStoreStep(() => controller.SelectPack(pack.Id)),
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

            var thumbHost = Box("cosmetic-thumb-host");
            thumbHost.Add(BuildCosmeticThumbnail(item));
            card.Add(thumbHost);

            card.Add(Txt(item.Name, "cosmetic-card-title"));
            card.Add(Txt(item.Description, "cosmetic-card-desc"));

            var footer = Box("cosmetic-card-footer");
            if (owned)
            {
                footer.Add(Txt(equipped ? "使用中" : "已拥有", equipped ? "cosmetic-status-equipped" : "cosmetic-status-owned"));
                if (equipped)
                {
                    var btn = Btn("使用中", null, "button-secondary cosmetic-action-btn", "shop-equip-" + item.Id);
                    btn.SetEnabled(false);
                    footer.Add(btn);
                }
                else
                {
                    footer.Add(Btn("立即穿戴", () => controller.EquipCosmetic(item.Id),
                        "button-primary cosmetic-action-btn", "shop-equip-" + item.Id));
                }
            }
            else
            {
                long price = item.JincanPrice ?? 0;
                footer.Add(Txt($"✦ {price:N0} 金灿", "cosmetic-price-tag"));
                footer.Add(Btn("立即购买", () => controller.BuyCosmetic(item.Id),
                    "button-primary cosmetic-action-btn", "shop-buy-" + item.Id));
            }
            card.Add(footer);
            return card;
        }

        // === Tab 3: 藏宝阁祈愿 ===

        private void BuildTreasureTab(VisualElement host)
        {
            var featuredThemes = CosmeticCatalog.Items
                .Where(item => item.Category == CosmeticCategory.TableTheme &&
                               item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw))
                .ToArray();

            if (!featuredThemes.Any(t => t.Id == treasurePreviewThemeId) && featuredThemes.Length > 0)
                treasurePreviewThemeId = featuredThemes[0].Id;

            CosmeticItem previewItem = featuredThemes.FirstOrDefault(t => t.Id == treasurePreviewThemeId) ?? featuredThemes[0];

            // Top showcase banner: big live vector table felt preview + selector pills
            var showcase = Box("treasure-showcase");
            var previewStage = Box("treasure-preview-stage");
            previewStage.name = "treasure-preview-stage";
            var feltArt = new CasinoTableFeltArt(ovalMode: true, overrideThemeId: previewItem.Id);
            feltArt.AddToClassList("treasure-preview-felt");
            previewStage.Add(feltArt);

            var previewOverlay = Box("treasure-preview-caption");
            previewOverlay.Add(Txt(CosmeticRarityName(previewItem.Rarity) + " · 牌局背景",
                "cosmetic-rarity-badge " + CosmeticRarityClass(previewItem.Rarity)));
            previewOverlay.Add(Txt(previewItem.Name, "treasure-preview-title"));
            previewOverlay.Add(Txt(previewItem.Description, "treasure-preview-desc"));
            if (controller.OwnsCosmetic(previewItem.Id))
                previewOverlay.Add(Txt(controller.IsCosmeticEquipped(previewItem.Id) ? "✓ 已拥有 · 使用中" : "✓ 已拥有", "cosmetic-status-owned"));
            previewStage.Add(previewOverlay);
            showcase.Add(previewStage);

            var themeStrip = Box("treasure-theme-strip");
            foreach (CosmeticItem theme in featuredThemes)
            {
                CosmeticItem captured = theme;
                bool owned = controller.OwnsCosmetic(captured.Id);
                var tile = Btn(string.Empty, () =>
                {
                    treasurePreviewThemeId = captured.Id;
                    mountedStoreCosmeticsRev = -1;
                    RefreshStore();
                }, "treasure-theme-card " + CosmeticRarityClass(captured.Rarity), "treasure-theme-" + captured.Id);
                tile.EnableInClassList("choice-selected", captured.Id == previewItem.Id);

                var miniFelt = new CasinoTableFeltArt(ovalMode: true, overrideThemeId: captured.Id);
                miniFelt.AddToClassList("treasure-theme-thumb");
                tile.Add(miniFelt);

                var info = Box("treasure-theme-info");
                info.pickingMode = PickingMode.Ignore;
                info.Add(Txt(captured.Name, "treasure-theme-name"));
                info.Add(Txt(CosmeticRarityName(captured.Rarity) + (owned ? " · 已拥有" : " · 未拥有"), "treasure-theme-meta"));
                tile.Add(info);
                themeStrip.Add(tile);
            }
            showcase.Add(themeStrip);
            host.Add(showcase);

            // Pity bar + Draw Controls
            var controlPanel = Box("treasure-control-panel");
            int pity = controller.TreasurePityCounter;
            int remaining = controller.DrawsUntilLegendaryPity;

            var pityHeader = Box("treasure-pity-header");
            var pityLabel = Txt($"十连保底进度：{pity} / {TreasureEngine.LegendaryPityLimit} · 距必得传说还差 {remaining} 抽", "treasure-pity-text");
            pityLabel.name = "treasure-pity-label";
            pityHeader.Add(pityLabel);
            pityHeader.Add(Txt($"当前金灿：✦ {Amount(controller.JincanBalance)}", "treasure-jincan-inline"));
            controlPanel.Add(pityHeader);

            var pityTrack = Box("treasure-pity-track");
            var pityFill = Box("treasure-pity-fill");
            pityFill.name = "treasure-pity-fill";
            pityFill.style.width = Length.Percent(Mathf.Clamp01(pity / (float)TreasureEngine.LegendaryPityLimit) * 100f);
            pityTrack.Add(pityFill);
            controlPanel.Add(pityTrack);

            var drawRow = Box("treasure-draw-actions");
            var singleBtn = Btn($"单次祈愿  ·  ✦ {TreasureEngine.SingleDrawCost} 金灿",
                () => RequestTreasureDraw(1), "button-secondary treasure-draw-btn", "treasure-draw-1");
            var fiveBtn = Btn($"五连祈愿（9折）  ·  ✦ {TreasureEngine.FiveDrawCost} 金灿",
                () => RequestTreasureDraw(5), "button-primary treasure-draw-btn", "treasure-draw-5");
            drawRow.Add(singleBtn);
            drawRow.Add(fiveBtn);
            controlPanel.Add(drawRow);
            host.Add(controlPanel);

            // Draw results reveal section (if drawn in this session)
            if (controller.LastTreasureResult != null && controller.LastTreasureResult.Code == AccountResultCode.Success)
                host.Add(BuildTreasureResultsPanel(controller.LastTreasureResult));

            // Transparent odds disclosure
            var oddsBox = Box("treasure-odds-panel");
            oddsBox.name = "treasure-odds-panel";
            oddsBox.Add(Txt("概率公示与保底规则", "play-title"));
            var oddsRow = Box("treasure-odds-grid");
            foreach (TreasureOdds odds in TreasureEngine.BaseOdds)
            {
                string label = odds.Kind switch
                {
                    TreasurePrizeKind.LegendaryTableTheme => "传说牌局背景",
                    TreasurePrizeKind.EpicTableTheme => "史诗牌局背景",
                    _ => $"返还 {odds.RebateJincan} 金灿"
                };
                var pill = Box("treasure-odds-pill");
                pill.Add(Txt(label, "treasure-odds-name"));
                pill.Add(Txt(odds.Percent + "%", "treasure-odds-pct"));
                oddsRow.Add(pill);
            }
            oddsBox.Add(oddsRow);
            oddsBox.Add(Txt(
                $"每抽必有奖。连续 {TreasureEngine.LegendaryPityLimit - 1} 抽未获得传说背景时，第 {TreasureEngine.LegendaryPityLimit} 抽必出传说背景（未拥有优先）。" +
                $"重复获得传说背景自动折算 +{TreasureEngine.LegendaryDuplicateJincan} 金灿，重复史诗背景自动折算 +{TreasureEngine.EpicDuplicateJincan} 金灿。",
                "rule-paragraph"));
            host.Add(oddsBox);
        }

        private double nextTreasureDrawAt;

        internal void RequestTreasureDraw(int count)
        {
            double time = Time.realtimeSinceStartupAsDouble;
            if (controller.ActivePage != CasinoPage.Store || controller.ActiveStoreTab != StoreTab.Treasure ||
                time < nextTreasureDrawAt)
                return;

            nextTreasureDrawAt = time + 0.5;
            controller.DrawTreasure(count);
        }

        private VisualElement BuildTreasureResultsPanel(TreasureDrawResult result)
        {
            var panel = Box("treasure-results-panel");
            panel.name = "treasure-results-panel";
            var heading = Box("treasure-results-header");
            heading.Add(Txt(result.Prizes.Count == 5 ? "五连祈愿揭晓" : "单次祈愿揭晓", "play-title"));
            heading.Add(Txt($"消耗 ✦ {result.JincanSpent} · 返还/折算 ✦ +{result.JincanReturned}", "treasure-results-summary"));
            panel.Add(heading);

            var row = Box("treasure-results-row");
            bool stagger = !controller.CompactAnimations && !Application.isBatchMode && result.Prizes.Count > 1;
            for (int i = 0; i < result.Prizes.Count; i++)
            {
                TreasurePrize prize = result.Prizes[i];
                VisualElement card = BuildTreasurePrizeCard(prize, i);
                if (stagger)
                {
                    card.style.opacity = 0f;
                    VisualElement capturedCard = card;
                    var timer = card.schedule.Execute(() => capturedCard.style.opacity = 1f).StartingIn(i * 150L + 40L);
                    treasureRevealTimers.Add(timer);
                }
                row.Add(card);
            }
            panel.Add(row);
            return panel;
        }

        private VisualElement BuildTreasurePrizeCard(TreasurePrize prize, int index)
        {
            string rarityClass = prize.Kind switch
            {
                TreasurePrizeKind.LegendaryTableTheme => "rarity-legendary",
                TreasurePrizeKind.EpicTableTheme => "rarity-epic",
                _ => "rarity-common"
            };
            var card = Box("treasure-prize-card " + rarityClass);
            card.name = "treasure-prize-" + index;

            if (prize.Kind == TreasurePrizeKind.JincanRebate)
            {
                card.Add(Txt("金灿返还", "cosmetic-rarity-badge rarity-common"));
                card.Add(Txt("✦", "treasure-rebate-icon"));
                card.Add(Txt($"+{prize.JincanReturned} 金灿", "treasure-prize-title"));
                card.Add(Txt("已自动入账", "treasure-prize-sub"));
                return card;
            }

            CosmeticCatalog.TryGet(prize.CosmeticId, out CosmeticItem item);
            string badge = prize.IsHardPity ? "保底 · 传说" :
                prize.Kind == TreasurePrizeKind.LegendaryTableTheme ? "传说背景" : "史诗背景";
            card.Add(Txt(badge, "cosmetic-rarity-badge " + rarityClass));

            var felt = new CasinoTableFeltArt(ovalMode: true, overrideThemeId: prize.CosmeticId);
            felt.AddToClassList("treasure-prize-thumb");
            card.Add(felt);

            card.Add(Txt(item?.Name ?? prize.CosmeticId, "treasure-prize-title"));
            if (prize.IsDuplicate)
            {
                card.Add(Txt($"已拥有 · 折算 ✦ +{prize.JincanReturned} 金灿", "treasure-prize-duplicate"));
            }
            else
            {
                card.Add(Txt("新解锁外观", "treasure-prize-new"));
                if (item != null && !controller.IsCosmeticEquipped(item.Id))
                {
                    card.Add(Btn("立即穿戴", () => controller.EquipCosmetic(item.Id),
                        "button-primary cosmetic-action-btn", "treasure-equip-" + item.Id));
                }
            }
            return card;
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
