using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    /// <summary>
    /// Top-level Collection Hall (收藏室) showcasing all 25 cosmetics across 7 categories,
    /// with a large live vector preview / BGM audition stage, ownership highlighting,
    /// one-click equip, and direct links to Direct Sale or Treasure Pavilion for locked items.
    /// </summary>
    public sealed partial class CasinoView
    {
        private CosmeticCategory activeCollectionCategory = CosmeticCategory.CardBack;
        private string selectedCollectionItemId;
        private VisualElement collectionRootHost;
        private readonly Dictionary<CosmeticCategory, Button> collectionTabButtons = new Dictionary<CosmeticCategory, Button>();
        private Label collectionSummaryLabel;
        private Label collectionFeedbackLabel;
        private VisualElement collectionPreviewHost;
        private VisualElement collectionGridHost;

        private void ResetCollectionReferences()
        {
            collectionRootHost = null;
            collectionTabButtons.Clear();
            collectionSummaryLabel = null;
            collectionFeedbackLabel = null;
            collectionPreviewHost = null;
            collectionGridHost = null;
        }

        private void BuildCollection(VisualElement body)
        {
            collectionRootHost = Box("collection-view");
            collectionRootHost.name = "collection-view";

            collectionRootHost.Add(Heading("收藏室",
                "总览全部 7 类雅局珍藏外观：点亮项支持一键穿戴，未解锁项可预览并直达精品直售或藏宝阁祈愿。",
                "COLLECTION HALL"));

            var summaryBar = Box("collection-summary-bar");
            collectionSummaryLabel = Txt(string.Empty, "collection-summary-text");
            collectionSummaryLabel.name = "collection-summary-count";
            summaryBar.Add(collectionSummaryLabel);
            summaryBar.Add(Btn("前往雅局商店  ›", () => NavigateToStoreTabFromView(StoreTab.DirectSale),
                "button-secondary collection-shop-link", "collection-goto-shop"));
            collectionRootHost.Add(summaryBar);

            collectionFeedbackLabel = Txt(string.Empty, "shop-message");
            collectionFeedbackLabel.name = "collection-feedback";
            collectionFeedbackLabel.style.display = DisplayStyle.None;
            collectionRootHost.Add(collectionFeedbackLabel);

            // 7 Category Tabs
            var tabs = Box("floor-tabs collection-tabs");
            collectionTabButtons.Clear();
            foreach (CosmeticCategory category in Enum.GetValues(typeof(CosmeticCategory)))
            {
                CosmeticCategory captured = category;
                var tab = Btn(CosmeticCategoryName(captured), () => SelectCollectionCategory(captured),
                    "floor-tab collection-tab", "collection-tab-" + captured.ToString().ToLowerInvariant());
                collectionTabButtons[captured] = tab;
                tabs.Add(tab);
            }
            collectionRootHost.Add(tabs);

            // Large live real-time preview stage
            collectionPreviewHost = Box("collection-preview-panel");
            collectionPreviewHost.name = "collection-preview-panel";
            collectionRootHost.Add(collectionPreviewHost);

            // Category items grid (both owned & locked)
            collectionGridHost = Box("cosmetic-grid collection-grid");
            collectionGridHost.name = "collection-grid";
            collectionRootHost.Add(collectionGridHost);

            body.Add(collectionRootHost);

            EnsureValidSelectedCollectionItem();
            RefreshCollection();
        }

        internal void SelectCollectionCategory(CosmeticCategory category)
        {
            if (activeCollectionCategory != category)
            {
                if (activeCollectionCategory == CosmeticCategory.BgmTrack)
                    controller.StopBgmPreview(notify: false);
                activeCollectionCategory = category;
                selectedCollectionItemId = controller.EquippedCosmetic(category);
            }
            RefreshCollection();
        }

        internal void SelectCollectionItem(string itemId)
        {
            if (!CosmeticCatalog.TryGet(itemId, out CosmeticItem item))
                return;
            activeCollectionCategory = item.Category;
            selectedCollectionItemId = item.Id;
            if (item.Category == CosmeticCategory.BgmTrack)
                controller.PreviewBgmTrack(item.Id);
            RefreshCollection();
        }

        private void EnsureValidSelectedCollectionItem()
        {
            if (string.IsNullOrEmpty(selectedCollectionItemId) ||
                !CosmeticCatalog.TryGet(selectedCollectionItemId, out CosmeticItem item) ||
                item.Category != activeCollectionCategory)
            {
                selectedCollectionItemId = controller.EquippedCosmetic(activeCollectionCategory);
            }
        }

        private void RefreshCollection()
        {
            if (collectionRootHost == null)
                return;

            EnsureValidSelectedCollectionItem();

            int totalOwned = CosmeticCatalog.Items.Count(item => controller.OwnsCosmetic(item.Id));
            if (collectionSummaryLabel != null)
                collectionSummaryLabel.text = $"珍藏总进度：已拥有 {totalOwned} / {CosmeticCatalog.Items.Count} 款外观 · 永久保存于本机账户";

            if (collectionFeedbackLabel != null)
            {
                string msg = controller.CollectionFeedback;
                collectionFeedbackLabel.text = msg ?? string.Empty;
                collectionFeedbackLabel.style.display = string.IsNullOrWhiteSpace(msg) ? DisplayStyle.None : DisplayStyle.Flex;
            }

            foreach (var kv in collectionTabButtons)
            {
                int catTotal = CosmeticCatalog.Items.Count(i => i.Category == kv.Key);
                int catOwned = CosmeticCatalog.Items.Count(i => i.Category == kv.Key && controller.OwnsCosmetic(i.Id));
                kv.Value.text = $"{CosmeticCategoryName(kv.Key)} ({catOwned}/{catTotal})";
                kv.Value.EnableInClassList("choice-selected", kv.Key == activeCollectionCategory);
            }

            CosmeticCatalog.TryGet(selectedCollectionItemId, out CosmeticItem selected);
            selected ??= CosmeticCatalog.GetDefault(activeCollectionCategory);
            RebuildCollectionPreview(selected);
            RebuildCollectionGrid();
        }

        private void RebuildCollectionPreview(CosmeticItem item)
        {
            if (collectionPreviewHost == null || item == null)
                return;

            collectionPreviewHost.Clear();
            bool owned = controller.OwnsCosmetic(item.Id);
            bool equipped = controller.IsCosmeticEquipped(item.Id);

            var stage = Box("collection-preview-stage");
            stage.name = "collection-preview-stage";
            PopulateLargeCosmeticPreview(stage, item);
            collectionPreviewHost.Add(stage);

            var info = Box("collection-preview-info");
            var headerRow = Box("collection-preview-header");
            headerRow.Add(Txt(CosmeticCategoryName(item.Category), "cosmetic-cat-tag"));
            headerRow.Add(Txt(CosmeticRarityName(item.Rarity), "cosmetic-rarity-badge " + CosmeticRarityClass(item.Rarity)));
            if (equipped)
                headerRow.Add(Txt("使用中", "cosmetic-status-equipped"));
            else if (owned)
                headerRow.Add(Txt("已获得", "cosmetic-status-owned"));
            else
                headerRow.Add(Txt("未获得 · 预览模式", "cosmetic-status-locked"));
            info.Add(headerRow);

            info.Add(Txt(item.Name, "collection-preview-title"));
            info.Add(Txt(item.Description, "collection-preview-desc"));
            info.Add(Txt("获取途径：" + DescribeAcquisition(item), "collection-preview-source"));

            var actions = Box("collection-preview-actions");
            if (owned)
            {
                var equipBtn = Btn(equipped ? "当前使用中" : "立即穿戴", () => controller.EquipCosmetic(item.Id),
                    equipped ? "button-secondary" : "button-primary", "collection-preview-equip");
                equipBtn.SetEnabled(!equipped);
                actions.Add(equipBtn);
            }
            else
            {
                if (item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale))
                {
                    actions.Add(Btn($"前往精品直售（✦ {item.JincanPrice:N0}）",
                        () => NavigateToStoreTabFromView(StoreTab.DirectSale),
                        "button-primary", "collection-preview-goto-direct"));
                }
                if (item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw))
                {
                    actions.Add(Btn("前往藏宝阁祈愿  ›",
                        () => NavigateToStoreTabFromView(StoreTab.Treasure),
                        item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale) ? "button-secondary" : "button-primary",
                        "collection-preview-goto-treasure"));
                }
            }

            if (item.Category == CosmeticCategory.BgmTrack)
            {
                bool previewing = controller.PreviewingBgmTrackId == item.Id;
                string auditionLabel = equipped ? "当前播放中" : previewing ? "停止试听" : "试听此乐章";
                var auditionBtn = Btn(auditionLabel, () =>
                {
                    if (previewing)
                        controller.StopBgmPreview();
                    else
                        controller.PreviewBgmTrack(item.Id);
                }, "button-secondary", "collection-preview-audition");
                auditionBtn.SetEnabled(!equipped);
                actions.Add(auditionBtn);
            }

            info.Add(actions);
            collectionPreviewHost.Add(info);
        }

        private void PopulateLargeCosmeticPreview(VisualElement stage, CosmeticItem item)
        {
            switch (item.Category)
            {
                case CosmeticCategory.CardBack:
                {
                    var fan = Box("collection-preview-cards");
                    for (int i = 0; i < 3; i++)
                    {
                        var card = new VectorPlayingCard(overrideBackId: item.Id, overrideFaceId: controller.EquippedCosmetic(CosmeticCategory.CardFace));
                        card.AddToClassList("collection-large-card");
                        if (i == 2)
                            card.SetFace(new Card(1, Suit.Spades));
                        else
                            card.SetBack();
                        fan.Add(card);
                    }
                    stage.Add(fan);
                    break;
                }
                case CosmeticCategory.CardFace:
                {
                    var hand = Box("collection-preview-cards");
                    Card[] sample = { new Card(1, Suit.Spades), new Card(13, Suit.Hearts), new Card(12, Suit.Diamonds), new Card(11, Suit.Clubs) };
                    foreach (Card c in sample)
                    {
                        var card = new VectorPlayingCard(overrideBackId: controller.EquippedCosmetic(CosmeticCategory.CardBack), overrideFaceId: item.Id);
                        card.AddToClassList("collection-large-card");
                        card.SetFace(c);
                        hand.Add(card);
                    }
                    stage.Add(hand);
                    break;
                }
                case CosmeticCategory.TableTheme:
                {
                    var felt = new CasinoTableFeltArt(ovalMode: true, overrideThemeId: item.Id);
                    felt.AddToClassList("collection-large-felt");
                    stage.Add(felt);
                    break;
                }
                case CosmeticCategory.ChipStyle:
                {
                    var stackWrap = Box("collection-preview-chips");
                    var rackRow = Box("collection-preview-chip-row");
                    int[] denoms = { 10, 50, 100, 500, 1000, 5000, 25000 };
                    foreach (int d in denoms)
                        rackRow.Add(new CasinoChipGraphic(d, mini: false, overrideStyleId: item.Id));
                    stackWrap.Add(rackRow);

                    var colRow = Box("collection-preview-chip-cols");
                    colRow.Add(Txt("联机实体码柱预览：", "floor-muted"));
                    for (int i = 0; i < 5; i++)
                        colRow.Add(new PartyChipColumn(i, 12, overrideStyleId: item.Id));
                    stackWrap.Add(colRow);
                    stage.Add(stackWrap);
                    break;
                }
                case CosmeticCategory.AvatarFrame:
                {
                    (_, int emblem, int tierFrame, Texture2D customTex, _, _) = GetActiveIdentity();
                    var avatar = new CasinoAvatar(emblem, tierFrame, customTex, cosmeticFrameOverride: item.Id);
                    avatar.AddToClassList("collection-large-avatar");
                    stage.Add(avatar);
                    break;
                }
                case CosmeticCategory.PartyEffect:
                {
                    var fxWrap = Box("collection-preview-fx-wrap");
                    var fx = new CasinoPartyEffectPreview(item.Id);
                    fx.AddToClassList("collection-large-fx");
                    fxWrap.Add(fx);
                    fxWrap.Add(Btn("演示互动特效", () =>
                    {
                        fx.TriggerDemo();
                        CasinoSoundCue cue = item.Id switch
                        {
                            "party-effect-dragon" => CasinoSoundCue.HonorUnlock,
                            "party-effect-champagne" => CasinoSoundCue.PartyChampagne,
                            _ => CasinoSoundCue.PartyFlowers
                        };
                        controller.Audio?.Play(cue, 0.78f);
                    }, "button-secondary collection-fx-demo-btn", "collection-demo-effect"));
                    stage.Add(fxWrap);
                    break;
                }
                case CosmeticCategory.BgmTrack:
                {
                    var disc = new CasinoBgmDiscGraphic(item.Id);
                    disc.AddToClassList("collection-large-disc");
                    disc.SetSpinning(controller.PreviewingBgmTrackId == item.Id || controller.IsCosmeticEquipped(item.Id));
                    stage.Add(disc);
                    break;
                }
            }
        }

        private void RebuildCollectionGrid()
        {
            if (collectionGridHost == null)
                return;

            collectionGridHost.Clear();
            var items = CosmeticCatalog.Items.Where(i => i.Category == activeCollectionCategory).ToArray();
            foreach (CosmeticItem item in items)
                collectionGridHost.Add(BuildCollectionCard(item));
        }

        private VisualElement BuildCollectionCard(CosmeticItem item)
        {
            bool owned = controller.OwnsCosmetic(item.Id);
            bool equipped = controller.IsCosmeticEquipped(item.Id);
            bool selected = item.Id == selectedCollectionItemId;

            var card = Box("cosmetic-card collection-item-card " + CosmeticRarityClass(item.Rarity));
            card.name = "collection-card-" + item.Id;
            card.EnableInClassList("cosmetic-owned", owned);
            card.EnableInClassList("cosmetic-locked", !owned);
            card.EnableInClassList("cosmetic-equipped", equipped);
            card.EnableInClassList("choice-selected", selected);

            card.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 0 && evt.target is not Button)
                    SelectCollectionItem(item.Id);
            });

            var topBar = Box("cosmetic-card-top");
            topBar.Add(Txt(CosmeticRarityName(item.Rarity), "cosmetic-rarity-badge " + CosmeticRarityClass(item.Rarity)));
            topBar.Add(Txt(equipped ? "使用中" : owned ? "已获得" : "未获得",
                equipped ? "cosmetic-status-equipped" : owned ? "cosmetic-status-owned" : "cosmetic-status-locked"));
            card.Add(topBar);

            var thumbBtn = Btn(string.Empty, () => SelectCollectionItem(item.Id), "cosmetic-thumb-btn", "collection-select-" + item.Id);
            thumbBtn.tooltip = "点击在大预览区查看「" + item.Name + "」";
            var thumbHost = Box("cosmetic-thumb-host");
            thumbHost.pickingMode = PickingMode.Ignore;
            thumbHost.Add(BuildCosmeticThumbnail(item));
            thumbBtn.Add(thumbHost);
            card.Add(thumbBtn);

            card.Add(Txt(item.Name, "cosmetic-card-title"));
            card.Add(Txt(item.Description, "cosmetic-card-desc"));

            var footer = Box("cosmetic-card-footer");
            if (owned)
            {
                footer.Add(Txt(item.Acquisition == CosmeticAcquisition.Free ? "默认解锁" : "已入藏", "cosmetic-source-label"));
                if (equipped)
                {
                    var btn = Btn("使用中", null, "button-secondary cosmetic-action-btn", "collection-equip-" + item.Id);
                    btn.SetEnabled(false);
                    footer.Add(btn);
                }
                else
                {
                    footer.Add(Btn("穿戴", () =>
                    {
                        selectedCollectionItemId = item.Id;
                        controller.EquipCosmetic(item.Id);
                    }, "button-primary cosmetic-action-btn", "collection-equip-" + item.Id));
                }
            }
            else
            {
                bool direct = item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale);
                bool treasure = item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw);
                footer.Add(Txt(DescribeShortSource(item), "cosmetic-source-label"));
                if (direct)
                {
                    footer.Add(Btn("前往商店", () => NavigateToStoreTabFromView(StoreTab.DirectSale),
                        "button-secondary cosmetic-action-btn", "collection-goto-" + item.Id));
                }
                else if (treasure)
                {
                    footer.Add(Btn("前往祈愿", () => NavigateToStoreTabFromView(StoreTab.Treasure),
                        "button-secondary cosmetic-action-btn", "collection-goto-" + item.Id));
                }
            }
            card.Add(footer);
            return card;
        }

        // === Shared Cosmetic Metadata & Vector Thumbnail Helpers ===

        private VisualElement BuildCosmeticThumbnail(CosmeticItem item)
        {
            var wrap = Box("cosmetic-thumb-content");
            wrap.pickingMode = PickingMode.Ignore;
            switch (item.Category)
            {
                case CosmeticCategory.CardBack:
                {
                    var card = new VectorPlayingCard(overrideBackId: item.Id);
                    card.AddToClassList("cosmetic-thumb-card");
                    card.SetBack();
                    wrap.Add(card);
                    break;
                }
                case CosmeticCategory.CardFace:
                {
                    var c1 = new VectorPlayingCard(overrideFaceId: item.Id);
                    c1.AddToClassList("cosmetic-thumb-card");
                    c1.SetFace(new Card(1, Suit.Spades));
                    var c2 = new VectorPlayingCard(overrideFaceId: item.Id);
                    c2.AddToClassList("cosmetic-thumb-card");
                    c2.SetFace(new Card(12, Suit.Diamonds));
                    wrap.Add(c1);
                    wrap.Add(c2);
                    break;
                }
                case CosmeticCategory.TableTheme:
                {
                    var felt = new CasinoTableFeltArt(ovalMode: true, overrideThemeId: item.Id);
                    felt.AddToClassList("cosmetic-thumb-felt");
                    wrap.Add(felt);
                    break;
                }
                case CosmeticCategory.ChipStyle:
                {
                    wrap.Add(new CasinoChipGraphic(100, mini: false, overrideStyleId: item.Id));
                    wrap.Add(new CasinoChipGraphic(500, mini: false, overrideStyleId: item.Id));
                    wrap.Add(new CasinoChipGraphic(5000, mini: false, overrideStyleId: item.Id));
                    break;
                }
                case CosmeticCategory.AvatarFrame:
                {
                    (_, int emblem, int tierFrame, Texture2D customTex, _, _) = GetActiveIdentity();
                    var av = new CasinoAvatar(emblem, tierFrame, customTex, cosmeticFrameOverride: item.Id);
                    av.AddToClassList("cosmetic-thumb-avatar");
                    wrap.Add(av);
                    break;
                }
                case CosmeticCategory.PartyEffect:
                {
                    var fx = new CasinoPartyEffectPreview(item.Id);
                    fx.AddToClassList("cosmetic-thumb-fx");
                    wrap.Add(fx);
                    break;
                }
                case CosmeticCategory.BgmTrack:
                {
                    var disc = new CasinoBgmDiscGraphic(item.Id);
                    disc.AddToClassList("cosmetic-thumb-disc");
                    wrap.Add(disc);
                    break;
                }
            }
            return wrap;
        }

        internal static string CosmeticCategoryName(CosmeticCategory category) => category switch
        {
            CosmeticCategory.CardBack => "卡背皮肤",
            CosmeticCategory.TableTheme => "牌局背景",
            CosmeticCategory.ChipStyle => "筹码外观",
            CosmeticCategory.CardFace => "牌面风格",
            CosmeticCategory.AvatarFrame => "头像框",
            CosmeticCategory.PartyEffect => "互动特效",
            CosmeticCategory.BgmTrack => "大堂唱片",
            _ => category.ToString()
        };

        internal static string CosmeticRarityName(CosmeticRarity rarity) => rarity switch
        {
            CosmeticRarity.Rare => "稀有",
            CosmeticRarity.Epic => "史诗",
            CosmeticRarity.Legendary => "传说",
            _ => "经典"
        };

        internal static string CosmeticRarityClass(CosmeticRarity rarity) => rarity switch
        {
            CosmeticRarity.Rare => "rarity-rare",
            CosmeticRarity.Epic => "rarity-epic",
            CosmeticRarity.Legendary => "rarity-legendary",
            _ => "rarity-common"
        };

        private static string DescribeAcquisition(CosmeticItem item)
        {
            if (item.Acquisition == CosmeticAcquisition.Free)
                return "初始默认赠送";
            bool direct = item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale);
            bool treasure = item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw);
            if (direct && treasure)
                return $"精品直售（✦ {item.JincanPrice:N0} 金灿）或 藏宝阁祈愿";
            if (direct)
                return $"精品直售（✦ {item.JincanPrice:N0} 金灿）";
            return "藏宝阁祈愿限定";
        }

        private static string DescribeShortSource(CosmeticItem item)
        {
            bool direct = item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale);
            bool treasure = item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw);
            if (direct && treasure)
                return $"直售 ✦{item.JincanPrice:N0} / 祈愿";
            if (direct)
                return $"精品直售 · ✦ {item.JincanPrice:N0}";
            return "藏宝阁祈愿限定";
        }
    }
}
