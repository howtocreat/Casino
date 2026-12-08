using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    public enum LobbyGameCategory
    {
        All = 0,
        PokerCards = 1,
        DiceWheel = 2,
        Electronic = 3
    }

    public sealed partial class CasinoView : IDisposable
    {
        private sealed class TableInfo
        {
            public readonly CasinoPage Page;
            public readonly string Title;
            public readonly string English;
            public readonly string Description;
            public readonly string Tip;
            public readonly string Symbol;
            public readonly LobbyGameCategory Category;
            public readonly int CoverIndex;

            public TableInfo(CasinoPage page, string title, string english, string description, string tip,
                LobbyGameCategory category, int coverIndex = -1, string symbol = "♠")
            {
                Page = page;
                Title = title;
                English = english;
                Description = description;
                Tip = tip;
                Category = category;
                CoverIndex = coverIndex;
                Symbol = symbol;
            }
        }

        private enum PlayPanelMode
        {
            None = 0,
            Betting = 1,
            PendingBlackjack = 2,
            PendingExtra = 3,
            HoldemBroke = 4,
            HoldemAwaitingNext = 5,
            HoldemRecruiting = 6,
            HoldemOtherTurn = 7,
            HoldemPlayerTurn = 8
        }

        private static readonly TableInfo[] Tables =
        {
            new TableInfo(CasinoPage.Baccarat, "百家乐", "BACCARAT", "比较庄闲两手牌的点数，澳门最具代表性的经典桌游", "两手点数各自只取个位，最接近 9 的一方获胜。", LobbyGameCategory.PokerCards, coverIndex: 0),
            new TableInfo(CasinoPage.Holdem, "德州扑克", "TEXAS HOLD’EM", "五档无限注包厢，自动组桌即时开局", "从两张底牌和五张公共牌中拼出最强五张牌组合。", LobbyGameCategory.PokerCards, coverIndex: -1, symbol: "A ♠ K"),
            new TableInfo(CasinoPage.Blackjack, "二十一点", "BLACKJACK", "在不爆牌的前提下精准迫近 21 点", "庄家 16 点及以下补牌，硬 17 或 18 至 21 点停牌。A＋6 是软 17，庄家仍须补牌。", LobbyGameCategory.PokerCards, coverIndex: 1),
            new TableInfo(CasinoPage.Roulette, "单零轮盘", "EUROPEAN ROULETTE", "预测 37 格欧式转轮落点颜色、单双或号码", "轮盘有 37 个号码。红黑、单双等外注开出 0 时落败。", LobbyGameCategory.DiceWheel, coverIndex: 3, symbol: "◎"),
            new TableInfo(CasinoPage.SicBo, "骰宝", "SIC BO", "猜三枚骰子的大小、总和点数或全围豹子", "三个相同点数称为全骰。开出全骰时，押大和押小都输。", LobbyGameCategory.DiceWheel, coverIndex: 2),
            new TableInfo(CasinoPage.StudPoker, "加勒比扑克", "CARIBBEAN STUD", "凭五张手牌与庄家明牌博弈，决定跟注或弃牌", "庄家至少要有 A、K 高牌才合格。继续比牌需额外押注。", LobbyGameCategory.PokerCards, coverIndex: -1, symbol: "♣"),
            new TableInfo(CasinoPage.Craps, "花旗骰", "CRAPS", "跟随射手掷双骰，在过线与定点之间掌控节奏", "首掷可能直接结算，也可能建立点数。之后掷到该点数或 7 可结束本轮。", LobbyGameCategory.DiceWheel, coverIndex: -1, symbol: "7"),
            new TableInfo(CasinoPage.FanTan, "番摊", "FAN-TAN", "传统粤澳银盅白玉筹粒，四枚一分猜余数", "每次移走四枚筹粒。最后剩下的 1、2、3 或 4 枚即是结果。", LobbyGameCategory.DiceWheel, coverIndex: -1, symbol: "四"),
            new TableInfo(CasinoPage.CasinoWar, "娱乐场之战", "CASINO WAR", "一牌定胜负，遇平手可加注续战或稳健退让", "A 最高。押比牌遇平手时，需要在追加 QM 币与退让之间选择。", LobbyGameCategory.PokerCards, coverIndex: -1, symbol: "A"),
            new TableInfo(CasinoPage.Slots, "经典老虎机", "THREE-REEL SLOTS", "三条机械黄铜转轴，中央单线即时派彩", "只凭中央一线结算，樱桃小奖从最左轴起算。", LobbyGameCategory.Electronic, coverIndex: -1, symbol: "7 · BAR · 7")
        };

        private static readonly int[] WheelOrder =
        {
            0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8,
            23, 10, 5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26
        };

        internal static int WheelSlotIndex(int number) => Math.Max(0, Array.IndexOf(WheelOrder, number));
        private static readonly int[][] DiePips =
        {
            new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 },
            new[] { 0, 2, 6, 8 }, new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 }
        };

        private readonly VisualElement root;
        private readonly CasinoController controller;
        private readonly Action returnToMenu;
        private readonly Texture2D heroArt;
        private readonly Texture2D covers;
        private readonly Texture2D heroShade;
        private Texture2D wheelArt;

        // Persistent root shell (never cleared via root.Clear())
        private bool shellMounted;
        private VisualElement soloHeaderInner;
        private VisualElement publicHeaderInner;
        private Label publicHeaderTitle;
        private Button publicHeaderBackBtn;
        private bool publicMode;
        private string publicTitle = string.Empty;
        private string publicBackLabel = "返回主菜单";
        private Action publicBackAction;
        private CasinoPage soloReturnPage = CasinoPage.Lobby;
        private ScrollView scroll;
        private VisualElement pageHost;
        private Label walletBalanceLabel;
        private Label jincanBalanceLabel;
        private Label publicJincanBalanceLabel;
        private CasinoAvatar topBarAvatar;
        private Label topBarNickname;
        private Button avatarCapsuleBtn;
        private VisualElement avatarDropdownOverlay;
        private CasinoAvatar dropdownAvatar;
        private Label dropdownNickname;
        private Label dropdownMeta;
        private bool avatarDropdownOpen;
        private VisualElement exchangeModalOverlay;
        private Label exchangeJincanBalanceLabel;
        private Label exchangeQmBalanceLabel;
        private TextField exchangeAmountField;
        private Label exchangePreviewLabel;
        private Label exchangeFeedbackLabel;
        private bool exchangeModalOpen;
        private long exchangeDraftAmount = 10;
        private readonly Dictionary<long, Button> exchangePresetButtons = new Dictionary<long, Button>();
        private readonly Dictionary<CasinoPage, Button> navButtons = new Dictionary<CasinoPage, Button>();
        private VisualElement tableStageElement;

        // Active page tracking for incremental updates
        private CasinoPage lastPage;
        private CasinoPage? mountedPage;
        private CasinoTable mountedTable;
        private string giftDraft = string.Empty;
        private bool confirmClearRecords;
        private readonly Dictionary<CasinoPage, string> displayedBetGroups = new Dictionary<CasinoPage, string>();
        private ScrollView betScroll;

        // Lobby incremental state
        private VisualElement lobbyHeroActions;
        private Button lobbyResumeButton;
        private VisualElement lobbyUnclaimedHost;
        private decimal lastLobbyUnclaimedTotal = -1m;
        private VisualElement lobbyGiftCopy;
        private Label lobbyGiftFeedback;
        private LobbyGameCategory activeLobbyCategory = LobbyGameCategory.All;
        private readonly Dictionary<LobbyGameCategory, Button> lobbyCategoryButtons = new Dictionary<LobbyGameCategory, Button>();
        private readonly List<(TableInfo Info, VisualElement Card, Label LiveStatLabel)> lobbyGameCards =
            new List<(TableInfo, VisualElement, Label)>();
        private Label lobbyLiveSummaryLabel;

        // Table page incremental state
        private Label tableSubtitleLabel;
        private VisualElement tableStageContent;
        private VisualElement tableResultBox;
        private Label tableResultMain;
        private Label tableResultNet;
        private RoadmapWidget tableRoadmap;
        private VisualElement tableTipBox;
        private VisualElement playPanel;
        private Label playFeedbackLabel;
        private VisualElement playBodyHost;
        private Label playLowBalanceNote;
        private PlayPanelMode mountedPlayMode;

        // Table stage incremental elements
        private readonly List<FeltBetSpot> feltSpots = new List<FeltBetSpot>();
        private readonly Dictionary<int, VisualElement> rouletteNumberCells = new Dictionary<int, VisualElement>();
        private readonly Dictionary<int, VisualElement> crapsPointCells = new Dictionary<int, VisualElement>();
        private Label crapsPuckLabel;
        private FanTanSilverCup fanTanCup;
        private VisualElement fanTanGroupsHost;
        private VisualElement fanTanRemainderHost;
        private Label fanTanSummaryLabel;
        private int lastFanTanBeads = -1;
        private int lastFanTanRem = -1;
        private int lastFanTanSwept = -1;
        private object lastAnimatedRound;
        private bool wasRevealing;
        private int lastSequencerRevision = -1;
        private VisualElement stageChipFlightLayer;
        private VisualElement chipFlightCarrier;
        private VisualElement chipFlightTokens;
        private Label chipFlightAmountLabel;
        private int mountedFlightId = -1;

        // Betting panel incremental elements
        private readonly Dictionary<int, Button> chipRackButtons = new Dictionary<int, Button>();
        private TextField customWagerField;
        private Button repeatBetButton;
        private Button doubleBetButton;
        private Button confirmPlayButton;
        private VisualElement adviceHost;
        private Label adviceTitleLabel;
        private Label adviceChoiceLabel;
        private VisualElement adviceDetailsHost;
        private VisualElement betsSectionHost;
        private Label selectedBetSummaryLabel;
        private DropdownField betGroupPicker;
        private VisualElement betOptionsListHost;
        private string mountedBetGroup;
        private readonly Dictionary<string, (Button Btn, Label RateLabel, bool IsNumber)> betOptionButtons =
            new Dictionary<string, (Button, Label, bool)>();
        private VisualElement oddsPanelHost;
        private VisualElement oddsLinesHost;

        private readonly Func<AchievementTracker> partyHonors;
        private readonly CasinoIdentityBridge identity;

        public CasinoView(VisualElement root, CasinoController controller, Action returnToMenu = null,
            Func<AchievementTracker> partyHonors = null)
            : this(root, controller, returnToMenu, partyHonors, null)
        {
        }

        internal CasinoView(VisualElement root, CasinoController controller, Action returnToMenu,
            Func<AchievementTracker> partyHonors, CasinoIdentityBridge identity)
        {
            this.root = root;
            this.controller = controller;
            this.returnToMenu = returnToMenu;
            this.partyHonors = partyHonors;
            this.identity = identity;
            heroArt = Resources.Load<Texture2D>("Art/Lobby");
            covers = Resources.Load<Texture2D>("Art/TableCovers");
            if (heroArt != null)
                heroShade = MakeHeroShade();

            var styles = Resources.Load<StyleSheet>("Casino");
            if (styles != null)
                root.styleSheets.Add(styles);
            root.AddToClassList("casino");
            controller.Changed += Render;
            controller.FloorChanged += UpdateLive;
            controller.AnnouncementChanged += ShowAnnouncement;
            controller.HonorToastChanged += RefreshHonorToast;
            controller.AnimationFrame += RefreshAnimationFrame;
            controller.AccountChanged += RefreshCurrencyDisplays;
            controller.CosmeticsChanged += OnCosmeticsChanged;
            if (this.identity != null)
                this.identity.Changed += RefreshIdentityPresentation;
            root.RegisterCallback<GeometryChangedEvent>(ResizeLayout);
        }

        internal void SetPublicMode(bool standalone, string title, string backLabel, Action onBack)
        {
            publicMode = standalone;
            publicTitle = title ?? string.Empty;
            publicBackLabel = string.IsNullOrWhiteSpace(backLabel) ? "返回主菜单" : backLabel;
            publicBackAction = onBack ?? returnToMenu;
            SetAvatarDropdownOpen(false);
            if (shellMounted)
                RefreshShellPresentation();
        }

        private void ResizeLayout(GeometryChangedEvent evt)
        {
            root.EnableInClassList("narrow", evt.newRect.width < 1050);
            root.EnableInClassList("small", evt.newRect.width < 760);
            root.EnableInClassList("phone-width", evt.newRect.width < 480);
        }

        public void Dispose()
        {
            controller.Changed -= Render;
            controller.FloorChanged -= UpdateLive;
            controller.AnnouncementChanged -= ShowAnnouncement;
            controller.HonorToastChanged -= RefreshHonorToast;
            controller.AnimationFrame -= RefreshAnimationFrame;
            controller.AccountChanged -= RefreshCurrencyDisplays;
            controller.CosmeticsChanged -= OnCosmeticsChanged;
            if (identity != null)
                identity.Changed -= RefreshIdentityPresentation;
            root.UnregisterCallback<GeometryChangedEvent>(ResizeLayout);
            root.Clear();
            ReleaseTexture(heroShade);
            ReleaseTexture(wheelArt);
        }

        private static void ReleaseTexture(Texture2D texture)
        {
            if (texture == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(texture);
            else
                UnityEngine.Object.DestroyImmediate(texture);
        }

        private void RefreshAnimationFrame()
        {
            if (!IsTablePage(lastPage) || controller.SeatedTable == null)
                return;
            if (controller.Sequencer.HasContinuousStageMotion)
                RefreshStage(lastPage);
            else
                UpdateChipFlightOverlay();
        }

        public void Render()
        {
            EnsureShellMounted();

            CasinoPage current = controller.ActivePage;
            if (IsTablePage(current) && controller.SeatedTable == null)
                return;
            bool pageChanged = mountedPage != current;
            bool tableChanged = IsTablePage(current) && mountedTable != controller.SeatedTable;
            lastPage = current;

            RefreshHeader();
            ShowAnnouncement();

            if (pageChanged || tableChanged)
            {
                if (pageChanged)
                    confirmClearRecords = false;
                MountPage(current);
                if (scroll != null)
                    scroll.scrollOffset = Vector2.zero;
            }
            else
            {
                RefreshCurrentPage();
            }
        }

        private static bool IsTablePage(CasinoPage page) => Array.Exists(Tables, t => t.Page == page);

        private void EnsureShellMounted()
        {
            if (shellMounted)
                return;

            shellMounted = true;
            root.Add(BuildHeader());
            root.Add(BuildAnnouncementBar());

            scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("main-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;

            var shellBody = Box("page");
            pageHost = Box("page-content");
            shellBody.Add(pageHost);

            var footer = Box("footer");
            footer.Add(Txt("澳门雅局", "footer-brand"));
            footer.Add(Txt("QM 币 · 游戏内虚拟币", "footer-note"));
            shellBody.Add(footer);

            scroll.Add(shellBody);
            root.Add(scroll);
            root.Add(BuildHonorToastOverlay());
            root.Add(BuildAvatarDropdownOverlay());
            root.Add(BuildExchangeModalOverlay());
            RefreshShellPresentation();
            RefreshIdentityPresentation();
            RefreshCurrencyDisplays();
        }

        private void RefreshShellPresentation()
        {
            if (soloHeaderInner != null)
                soloHeaderInner.style.display = publicMode ? DisplayStyle.None : DisplayStyle.Flex;
            if (publicHeaderInner != null)
                publicHeaderInner.style.display = publicMode ? DisplayStyle.Flex : DisplayStyle.None;
            if (publicHeaderTitle != null)
                publicHeaderTitle.text = publicTitle;
            if (publicHeaderBackBtn != null)
                publicHeaderBackBtn.text = publicBackLabel;
            if (announcement != null)
                announcement.style.display = publicMode ? DisplayStyle.None : DisplayStyle.Flex;
            if (publicMode)
                SetAvatarDropdownOpen(false);
        }

        private void RefreshHeader()
        {
            RefreshShellPresentation();
            RefreshCurrencyDisplays();

            bool onTable = IsTablePage(lastPage);
            foreach (var kv in navButtons)
            {
                bool active = kv.Key == lastPage || (kv.Key == CasinoPage.Floor && onTable);
                kv.Value.EnableInClassList("selected", active);
            }
            RefreshIdentityHeader();
        }

        private void RefreshCurrencyDisplays()
        {
            if (walletBalanceLabel != null)
                walletBalanceLabel.text = Amount(controller.Balance);
            string jincanText = Amount(controller.JincanBalance);
            if (jincanBalanceLabel != null)
                jincanBalanceLabel.text = jincanText;
            if (publicJincanBalanceLabel != null)
                publicJincanBalanceLabel.text = jincanText;
            if (exchangeModalOpen)
                RefreshExchangeModalPreview();
        }

        private void OnCosmeticsChanged()
        {
            ApplyStageThemeClass(tableStageElement);
            RefreshIdentityHeader();
            if (mountedPage == CasinoPage.Collection)
                RefreshCollection();
            else if (mountedPage == CasinoPage.Store)
                RefreshStore();
            else if (mountedPage == CasinoPage.Settings)
                RefreshSettings();
        }

        private void NavigateToStoreTabFromView(StoreTab tab, string feedback = null)
        {
            SetAvatarDropdownOpen(false);
            CloseExchangeModal();
            if (publicMode)
            {
                publicTitle = "雅局商店";
                RefreshShellPresentation();
            }
            controller.OpenStoreTab(tab, feedback);
        }

        private void RefreshIdentityPresentation()
        {
            RefreshIdentityHeader();
            if (mountedPage == CasinoPage.Settings)
                RefreshSettings();
            else if (mountedPage == CasinoPage.Holdem)
                RefreshHoldemStage();
        }

        private void RefreshIdentityHeader()
        {
            (string nickname, int emblem, int frame, Texture2D customTex, int slotNum, string title) = GetActiveIdentity();
            topBarAvatar?.SetArt(emblem, frame, customTex);
            if (topBarNickname != null)
                topBarNickname.text = nickname;
            dropdownAvatar?.SetArt(emblem, frame, customTex);
            if (dropdownNickname != null)
                dropdownNickname.text = nickname;
            if (dropdownMeta != null)
                dropdownMeta.text = string.IsNullOrEmpty(title) ? $"档案 {slotNum}" : $"档案 {slotNum} · {title}";
        }

        private (string Nickname, int Emblem, int Frame, Texture2D CustomTex, int Slot, string Title) GetActiveIdentity()
        {
            PartyProfile active = identity?.GetActiveProfile?.Invoke();
            int slotNum = identity?.GetActiveSlot?.Invoke() ?? controller.DefaultProfileSlot;
            if (active == null)
                return ("雅局玩家 " + slotNum, (slotNum - 1) % CasinoAvatar.Names.Length, 0, null, slotNum, null);
            Texture2D tex = active.CustomAvatar ? identity?.GetActiveAvatarTexture?.Invoke() : null;
            string title = identity?.GetActiveTitle?.Invoke();
            return (string.IsNullOrWhiteSpace(active.Nickname) ? "雅局玩家 " + slotNum : active.Nickname,
                active.Avatar, active.Frame, tex, slotNum, title);
        }

        private void SetAvatarDropdownOpen(bool open)
        {
            avatarDropdownOpen = open && !publicMode;
            if (avatarDropdownOverlay != null)
                avatarDropdownOverlay.style.display = avatarDropdownOpen ? DisplayStyle.Flex : DisplayStyle.None;
            avatarCapsuleBtn?.EnableInClassList("avatar-capsule-open", avatarDropdownOpen);
        }

        private void OpenSoloSubpage(CasinoPage page)
        {
            SetAvatarDropdownOpen(false);
            if (page == CasinoPage.Settings && controller.ActivePage != CasinoPage.Settings)
                soloReturnPage = IsTablePage(controller.ActivePage) ? CasinoPage.Floor : controller.ActivePage;
            controller.Navigate(page);
        }

        private void OpenProfileFromCurrentContext()
        {
            SetAvatarDropdownOpen(false);
            if (identity?.OpenProfileEditor == null)
                return;
            if (publicMode)
            {
                CasinoPage originPage = controller.ActivePage;
                string originTitle = publicTitle;
                string originBackLabel = publicBackLabel;
                Action originBackAction = publicBackAction;
                identity.OpenProfileEditor(() =>
                {
                    SetPublicMode(true, originTitle, originBackLabel, originBackAction);
                    root.style.display = DisplayStyle.Flex;
                    if (root.parent != null && root.parent.childCount >= 2)
                        root.parent[1].style.display = DisplayStyle.None;
                    controller.Navigate(originPage);
                    Render();
                }, "返回" + (string.IsNullOrWhiteSpace(originTitle) ? "上一页" : originTitle));
                return;
            }

            CasinoPage returnTarget = IsTablePage(controller.ActivePage) ? CasinoPage.Floor : controller.ActivePage;
            identity.OpenProfileEditor(() =>
            {
                controller.SetSoloPresentation(true);
                SetPublicMode(false, null, null, null);
                root.style.display = DisplayStyle.Flex;
                if (root.parent != null && root.parent.childCount >= 2)
                    root.parent[1].style.display = DisplayStyle.None;
                controller.Navigate(returnTarget);
                Render();
            }, "返回" + SoloPageLabel(returnTarget));
        }

        private static string SoloPageLabel(CasinoPage page) => page switch
        {
            CasinoPage.Lobby => "大厅",
            CasinoPage.Floor => "赌场",
            CasinoPage.Store => "商店",
            CasinoPage.Collection => "收藏室",
            CasinoPage.Achievements => "成就馆",
            CasinoPage.Focus => "专注",
            CasinoPage.Records => "对局记录",
            CasinoPage.Rules => "玩法百科",
            CasinoPage.Settings => "设置",
            _ => "单人模式"
        };

        private void MountPage(CasinoPage page)
        {
            ResetMountedReferences();
            mountedPage = page;
            mountedTable = IsTablePage(page) ? controller.SeatedTable : null;
            pageHost.Clear();

            switch (page)
            {
                case CasinoPage.Lobby:
                    BuildLobby(pageHost);
                    RefreshLobby();
                    break;
                case CasinoPage.Floor:
                    BuildFloor(pageHost);
                    break;
                case CasinoPage.Focus:
                    BuildFocus(pageHost);
                    break;
                case CasinoPage.Achievements:
                    BuildAchievements(pageHost);
                    break;
                case CasinoPage.Rules:
                    BuildRules(pageHost);
                    break;
                case CasinoPage.Records:
                    BuildRecords(pageHost);
                    break;
                case CasinoPage.Settings:
                    BuildSettings(pageHost);
                    break;
                case CasinoPage.Store:
                    BuildStore(pageHost);
                    break;
                case CasinoPage.Collection:
                    BuildCollection(pageHost);
                    break;
                default:
                    BuildTable(pageHost, FindTable(page));
                    RefreshTable(FindTable(page));
                    break;
            }
        }

        private void RefreshCurrentPage()
        {
            switch (lastPage)
            {
                case CasinoPage.Lobby:
                    RefreshLobby();
                    break;
                case CasinoPage.Floor:
                    RefreshFloorPage();
                    break;
                case CasinoPage.Focus:
                    UpdateFocus();
                    break;
                case CasinoPage.Achievements:
                    RefreshAchievements();
                    break;
                case CasinoPage.Rules:
                    break;
                case CasinoPage.Records:
                    RefreshRecords();
                    break;
                case CasinoPage.Settings:
                    RefreshSettings();
                    break;
                case CasinoPage.Store:
                    RefreshStore();
                    break;
                case CasinoPage.Collection:
                    RefreshCollection();
                    break;
                default:
                    RefreshTable(FindTable(lastPage));
                    break;
            }
        }

        private void ResetMountedReferences()
        {
            betScroll = null;
            tableClock = null;
            lobbyHeroActions = null;
            lobbyResumeButton = null;
            lobbyUnclaimedHost = null;
            lastLobbyUnclaimedTotal = -1m;
            lobbyGiftCopy = null;
            lobbyGiftFeedback = null;
            lobbyCategoryButtons.Clear();
            lobbyGameCards.Clear();
            lobbyLiveSummaryLabel = null;

            tableStageElement = null;
            tableSubtitleLabel = null;
            tableStageContent = null;
            tableResultBox = null;
            tableResultMain = null;
            tableResultNet = null;
            tableRoadmap = null;
            tableTipBox = null;
            playPanel = null;
            playFeedbackLabel = null;
            playBodyHost = null;
            playLowBalanceNote = null;
            mountedPlayMode = PlayPanelMode.None;

            feltSpots.Clear();
            rouletteNumberCells.Clear();
            crapsPointCells.Clear();
            crapsPuckLabel = null;
            fanTanCup = null;
            fanTanGroupsHost = null;
            fanTanRemainderHost = null;
            fanTanSummaryLabel = null;
            lastFanTanBeads = -1;
            lastFanTanRem = -1;
            lastFanTanSwept = -1;
            lastAnimatedRound = null;
            wasRevealing = false;
            lastSequencerRevision = -1;
            stageChipFlightLayer = null;
            chipFlightCarrier = null;
            chipFlightTokens = null;
            chipFlightAmountLabel = null;
            mountedFlightId = -1;

            chipRackButtons.Clear();
            customWagerField = null;
            repeatBetButton = null;
            doubleBetButton = null;
            confirmPlayButton = null;
            adviceHost = null;
            adviceTitleLabel = null;
            adviceChoiceLabel = null;
            adviceDetailsHost = null;
            betsSectionHost = null;
            selectedBetSummaryLabel = null;
            betGroupPicker = null;
            betOptionsListHost = null;
            mountedBetGroup = null;
            betOptionButtons.Clear();
            oddsPanelHost = null;
            oddsLinesHost = null;

            ResetFloorReferences();
            ResetFocusReferences();
            ResetAchievementsReferences();
            ResetInfoReferences();
            ResetStoreReferences();
            ResetCollectionReferences();
            ResetSlotsAndPokerReferences();
        }

        private VisualElement BuildHeader()
        {
            var header = Box("header");

            // 1. Solo mode top bar (slimmed to 5 primary nav items + wallet + avatar capsule dropdown)
            soloHeaderInner = Box("header-inner");
            header.Add(soloHeaderInner);

            var brand = Btn(string.Empty, () =>
            {
                SetAvatarDropdownOpen(false);
                controller.Navigate(CasinoPage.Lobby);
            }, "brand");
            brand.tooltip = "返回大厅";
            var seal = Box("brand-seal");
            seal.Add(Txt("M", "brand-mark"));
            var wordmark = Box("brand-wordmark");
            wordmark.Add(Txt("澳门雅局", "brand-name"));
            wordmark.Add(Txt("MACAU TABLE CLUB", "brand-caption"));
            brand.Add(seal);
            brand.Add(wordmark);
            soloHeaderInner.Add(brand);

            var nav = Box("main-nav");
            navButtons.Clear();
            AddNav(nav, "大厅", CasinoPage.Lobby, "nav-lobby");
            AddNav(nav, "赌场", CasinoPage.Floor, "nav-floor");
            AddNav(nav, "商店", CasinoPage.Store, "nav-store");
            AddNav(nav, "收藏室", CasinoPage.Collection, "nav-collection");
            AddNav(nav, "成就", CasinoPage.Achievements, "nav-achievements");
            soloHeaderInner.Add(nav);

            var rightGroup = Box("header-right");

            // 1) JinCan permanent currency capsule
            var jincanCapsule = Box("wallet currency-capsule currency-jincan");
            jincanCapsule.name = "jincan-capsule";
            jincanCapsule.Add(Txt("✦", "wallet-icon currency-jincan-icon"));
            var jincanBody = Box("wallet-body");
            jincanBody.Add(Txt("金灿", "wallet-caption"));
            jincanBalanceLabel = Txt(Amount(controller.JincanBalance), "wallet-amount currency-jincan-amount");
            jincanBalanceLabel.name = "jincan-balance";
            jincanBody.Add(jincanBalanceLabel);
            jincanCapsule.Add(jincanBody);
            var jincanPlus = Btn("+", () => NavigateToStoreTabFromView(StoreTab.Recharge), "currency-plus-btn currency-plus-jincan", "jincan-plus");
            jincanPlus.tooltip = "前往商店充值金灿";
            jincanCapsule.Add(jincanPlus);
            rightGroup.Add(jincanCapsule);

            // 2) QM Coins session currency capsule
            var wallet = Box("wallet currency-capsule currency-qm");
            wallet.name = "qm-capsule";
            wallet.Add(Txt("◈", "wallet-icon"));
            var walletBody = Box("wallet-body");
            walletBody.Add(Txt("QM 币", "wallet-caption"));
            walletBalanceLabel = Txt(Amount(controller.Balance), "wallet-amount");
            walletBalanceLabel.name = "chip-balance";
            walletBody.Add(walletBalanceLabel);
            wallet.Add(walletBody);
            var qmPlus = Btn("+", OpenExchangeModal, "currency-plus-btn currency-plus-qm", "qm-plus");
            qmPlus.tooltip = "使用金灿快捷兑换 QM 币（1 金灿 = 10 QM 币）";
            wallet.Add(qmPlus);
            rightGroup.Add(wallet);

            avatarCapsuleBtn = Btn(string.Empty, () => SetAvatarDropdownOpen(!avatarDropdownOpen), "avatar-capsule", "nav-avatar-capsule");
            avatarCapsuleBtn.tooltip = "玩家菜单与更多功能";
            topBarAvatar = new CasinoAvatar(0, 0);
            topBarAvatar.AddToClassList("avatar-capsule-emblem");
            avatarCapsuleBtn.Add(topBarAvatar);
            topBarNickname = Txt("雅局玩家", "avatar-capsule-name");
            topBarNickname.name = "nav-avatar-name";
            avatarCapsuleBtn.Add(topBarNickname);
            avatarCapsuleBtn.Add(Txt("▾", "avatar-capsule-caret"));
            rightGroup.Add(avatarCapsuleBtn);

            soloHeaderInner.Add(rightGroup);

            // 2. Unified top-level public page bar (when entered from Main Menu, no solo nav bar)
            publicHeaderInner = Box("header-inner public-header-inner");
            publicHeaderInner.style.display = DisplayStyle.None;
            var publicLeft = Box("public-header-left");
            var publicSeal = Box("brand-seal");
            publicSeal.Add(Txt("M", "brand-mark"));
            publicLeft.Add(publicSeal);
            var publicCopy = Box("brand-wordmark");
            publicHeaderTitle = Txt(string.Empty, "public-header-title");
            publicHeaderTitle.name = "public-header-title";
            publicCopy.Add(publicHeaderTitle);
            publicCopy.Add(Txt("MACAU TABLE CLUB", "brand-caption"));
            publicLeft.Add(publicCopy);
            publicHeaderInner.Add(publicLeft);

            var publicRight = Box("header-right");
            var publicJincan = Box("wallet currency-capsule currency-jincan");
            publicJincan.Add(Txt("✦", "wallet-icon currency-jincan-icon"));
            var publicJincanBody = Box("wallet-body");
            publicJincanBody.Add(Txt("金灿", "wallet-caption"));
            publicJincanBalanceLabel = Txt(Amount(controller.JincanBalance), "wallet-amount currency-jincan-amount");
            publicJincanBalanceLabel.name = "public-jincan-balance";
            publicJincanBody.Add(publicJincanBalanceLabel);
            publicJincan.Add(publicJincanBody);
            var publicJincanPlus = Btn("+", () => NavigateToStoreTabFromView(StoreTab.Recharge),
                "currency-plus-btn currency-plus-jincan", "public-jincan-plus");
            publicJincanPlus.tooltip = "前往商店充值金灿";
            publicJincan.Add(publicJincanPlus);
            publicRight.Add(publicJincan);

            publicHeaderBackBtn = Btn("返回主菜单", () =>
            {
                Action back = publicBackAction ?? returnToMenu;
                back?.Invoke();
            }, "button-secondary public-back-btn", "public-back");
            publicRight.Add(publicHeaderBackBtn);
            publicHeaderInner.Add(publicRight);
            header.Add(publicHeaderInner);

            return header;
        }

        private VisualElement BuildExchangeModalOverlay()
        {
            exchangeModalOverlay = Box("exchange-modal-overlay");
            exchangeModalOverlay.name = "qm-exchange-modal";
            exchangeModalOverlay.style.display = DisplayStyle.None;
            exchangeModalOverlay.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == exchangeModalOverlay)
                    CloseExchangeModal();
            });

            var dialog = Box("exchange-modal-dialog");
            var topRow = Box("exchange-modal-header");
            var titleCopy = Box("exchange-modal-title-copy");
            titleCopy.Add(Txt("JINCAN EXCHANGE", "eyebrow"));
            titleCopy.Add(Txt("金灿兑换 QM 币", "exchange-modal-title"));
            topRow.Add(titleCopy);
            topRow.Add(Btn("×", CloseExchangeModal, "button-secondary exchange-close-btn", "exchange-close"));
            dialog.Add(topRow);

            var ratePill = Box("exchange-rate-pill");
            ratePill.Add(Txt($"固定汇率 · 1 金灿 = {JincanExchange.QmPerJincan} QM 币", "exchange-rate-text"));
            dialog.Add(ratePill);

            var balances = Box("exchange-balances-row");
            var jCard = Box("exchange-balance-card");
            jCard.Add(Txt("当前金灿（永久保存）", "exchange-balance-label"));
            exchangeJincanBalanceLabel = Txt("✦ 0", "exchange-balance-value currency-jincan-amount");
            jCard.Add(exchangeJincanBalanceLabel);
            balances.Add(jCard);

            var qCard = Box("exchange-balance-card");
            qCard.Add(Txt("当前 QM 币（单机会话）", "exchange-balance-label"));
            exchangeQmBalanceLabel = Txt("◈ 10,000", "exchange-balance-value");
            qCard.Add(exchangeQmBalanceLabel);
            balances.Add(qCard);
            dialog.Add(balances);

            dialog.Add(Txt("选择预设金灿数量", "control-label"));
            var presets = Box("exchange-presets-row");
            exchangePresetButtons.Clear();
            long[] presetValues = { 10, 50, 100, 500 };
            foreach (long amount in presetValues)
            {
                long captured = amount;
                var presetBtn = Btn($"✦ {captured}  →  {captured * JincanExchange.QmPerJincan:N0} QM",
                    () => SetExchangeDraft(captured), "floor-tab exchange-preset-btn", "exchange-preset-" + captured);
                exchangePresetButtons[captured] = presetBtn;
                presets.Add(presetBtn);
            }
            dialog.Add(presets);

            exchangeAmountField = new TextField("自定义金灿数量")
            {
                name = "exchange-custom-input",
                maxLength = 10,
                value = exchangeDraftAmount.ToString(CultureInfo.InvariantCulture)
            };
            exchangeAmountField.AddToClassList("wager-input");
            exchangeAmountField.AddToClassList("exchange-input");
            exchangeAmountField.RegisterValueChangedCallback(evt =>
            {
                string next = evt.newValue;
                if (!string.IsNullOrEmpty(next) && (next[0] == '0' || next.Any(ch => ch < '0' || ch > '9')))
                {
                    exchangeAmountField.SetValueWithoutNotify(evt.previousValue);
                    return;
                }
                exchangeDraftAmount = long.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out long parsed) ? parsed : 0;
                RefreshExchangeModalPreview();
            });
            exchangeAmountField.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopPropagation();
                    ConfirmExchangeModal();
                }
            }, TrickleDown.TrickleDown);
            dialog.Add(exchangeAmountField);

            var previewBox = Box("exchange-preview-box");
            exchangePreviewLabel = Txt(string.Empty, "exchange-preview-text");
            exchangePreviewLabel.name = "exchange-preview";
            previewBox.Add(exchangePreviewLabel);
            dialog.Add(previewBox);

            exchangeFeedbackLabel = Txt(string.Empty, "exchange-feedback");
            exchangeFeedbackLabel.name = "exchange-feedback";
            exchangeFeedbackLabel.style.display = DisplayStyle.None;
            dialog.Add(exchangeFeedbackLabel);

            var actions = Box("exchange-modal-actions");
            actions.Add(Btn("取消", CloseExchangeModal, "button-secondary", "exchange-cancel"));
            actions.Add(Btn("确认兑换", ConfirmExchangeModal, "button-primary", "exchange-confirm"));
            dialog.Add(actions);

            exchangeModalOverlay.Add(dialog);
            return exchangeModalOverlay;
        }

        internal void OpenExchangeModal()
        {
            SetAvatarDropdownOpen(false);
            exchangeModalOpen = true;
            if (exchangeDraftAmount <= 0)
                exchangeDraftAmount = 10;
            if (exchangeAmountField != null)
                exchangeAmountField.SetValueWithoutNotify(exchangeDraftAmount.ToString(CultureInfo.InvariantCulture));
            if (exchangeFeedbackLabel != null)
            {
                exchangeFeedbackLabel.text = string.Empty;
                exchangeFeedbackLabel.style.display = DisplayStyle.None;
            }
            if (exchangeModalOverlay != null)
                exchangeModalOverlay.style.display = DisplayStyle.Flex;
            RefreshExchangeModalPreview();
        }

        internal void CloseExchangeModal()
        {
            exchangeModalOpen = false;
            if (exchangeModalOverlay != null)
                exchangeModalOverlay.style.display = DisplayStyle.None;
        }

        internal void SetExchangeDraft(long jincanAmount)
        {
            exchangeDraftAmount = Math.Max(0, jincanAmount);
            if (exchangeAmountField != null)
                exchangeAmountField.SetValueWithoutNotify(exchangeDraftAmount > 0 ? exchangeDraftAmount.ToString(CultureInfo.InvariantCulture) : string.Empty);
            RefreshExchangeModalPreview();
        }

        private void RefreshExchangeModalPreview()
        {
            if (exchangeJincanBalanceLabel != null)
                exchangeJincanBalanceLabel.text = "✦ " + Amount(controller.JincanBalance);
            if (exchangeQmBalanceLabel != null)
                exchangeQmBalanceLabel.text = "◈ " + Amount(controller.Balance);

            foreach (var kv in exchangePresetButtons)
                kv.Value.EnableInClassList("choice-selected", kv.Key == exchangeDraftAmount);

            if (exchangePreviewLabel == null)
                return;

            if (exchangeDraftAmount <= 0)
            {
                exchangePreviewLabel.text = "请输入要兑换的金灿数量（1 金灿 = 10 QM 币）。";
                exchangePreviewLabel.EnableInClassList("exchange-preview-warn", false);
                return;
            }

            JincanExchangeResult preview = controller.PreviewExchangeJincan(exchangeDraftAmount);
            decimal expectedQm = exchangeDraftAmount * (decimal)JincanExchange.QmPerJincan;
            if (preview.Code == AccountResultCode.Success)
            {
                exchangePreviewLabel.text =
                    $"消耗 ✦ {exchangeDraftAmount:N0} 金灿  →  实时到账 ◈ {Amount(preview.QmGranted)} QM 币（兑后余额 {Amount(preview.QmBalanceAfter)} QM 币）";
                exchangePreviewLabel.EnableInClassList("exchange-preview-warn", false);
            }
            else if (preview.Code == AccountResultCode.InsufficientJincan)
            {
                exchangePreviewLabel.text =
                    $"预计到账 ◈ {Amount(expectedQm)} QM 币 · 当前金灿余额不足（需 ✦ {exchangeDraftAmount:N0}，现有 ✦ {controller.JincanBalance:N0}），点击确认将自动跳转金灿充值。";
                exchangePreviewLabel.EnableInClassList("exchange-preview-warn", true);
            }
            else if (preview.Code == AccountResultCode.BalanceOverflow)
            {
                exchangePreviewLabel.text = "目标 QM 币余额超出单机上限，请减小兑换数额。";
                exchangePreviewLabel.EnableInClassList("exchange-preview-warn", true);
            }
            else
            {
                exchangePreviewLabel.text = "请输入大于 0 的有效金灿整数。";
                exchangePreviewLabel.EnableInClassList("exchange-preview-warn", true);
            }
        }

        internal void ConfirmExchangeModal()
        {
            if (!exchangeModalOpen)
                return;

            if (exchangeDraftAmount <= 0)
            {
                ShowExchangeFeedback("请输入大于 0 的金灿数量。");
                return;
            }

            JincanExchangeResult result = controller.ExchangeJincanToQm(exchangeDraftAmount);
            if (result.Code == AccountResultCode.Success)
            {
                CloseExchangeModal();
                return;
            }

            if (result.Code == AccountResultCode.InsufficientJincan)
            {
                long needed = exchangeDraftAmount;
                ShowExchangeFeedback($"金灿余额不足（需要 ✦ {needed:N0}），正在为您跳转金灿充值…");
                CloseExchangeModal();
                NavigateToStoreTabFromView(StoreTab.Recharge,
                    $"兑换 {needed:N0} 金灿需要更多余额（当前 ✦ {controller.JincanBalance:N0}），已自动关闭兑换窗口并跳转金灿充值。");
                return;
            }

            ShowExchangeFeedback(result.Code == AccountResultCode.BalanceOverflow
                ? "QM 币余额已达上限，无法继续兑换。"
                : "兑换未能完成，请检查输入数额。");
        }

        private void ShowExchangeFeedback(string message)
        {
            if (exchangeFeedbackLabel == null)
                return;
            exchangeFeedbackLabel.text = message ?? string.Empty;
            exchangeFeedbackLabel.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private VisualElement BuildAvatarDropdownOverlay()
        {
            avatarDropdownOverlay = Box("avatar-dropdown-overlay");
            avatarDropdownOverlay.name = "avatar-dropdown-overlay";
            avatarDropdownOverlay.style.display = DisplayStyle.None;
            avatarDropdownOverlay.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == avatarDropdownOverlay)
                    SetAvatarDropdownOpen(false);
            });

            var menu = Box("avatar-dropdown-menu");
            menu.name = "avatar-dropdown-menu";

            var header = Box("avatar-dropdown-header");
            dropdownAvatar = new CasinoAvatar(0, 0);
            dropdownAvatar.AddToClassList("avatar-dropdown-emblem");
            header.Add(dropdownAvatar);
            var copy = Box("avatar-dropdown-copy");
            dropdownNickname = Txt("雅局玩家", "avatar-dropdown-name");
            dropdownMeta = Txt("档案 1", "avatar-dropdown-meta");
            copy.Add(dropdownNickname);
            copy.Add(dropdownMeta);
            header.Add(copy);
            menu.Add(header);

            menu.Add(Box("avatar-dropdown-divider"));
            if (identity?.OpenProfileEditor != null)
                menu.Add(Btn("个人名片", OpenProfileFromCurrentContext, "avatar-dropdown-item", "nav-profile"));
            menu.Add(Btn("专注", () => OpenSoloSubpage(CasinoPage.Focus), "avatar-dropdown-item", "nav-focus"));
            menu.Add(Btn("对局记录", () => OpenSoloSubpage(CasinoPage.Records), "avatar-dropdown-item", "nav-records"));
            menu.Add(Btn("玩法百科", () => OpenSoloSubpage(CasinoPage.Rules), "avatar-dropdown-item", "nav-rules"));
            menu.Add(Btn("设置", () => OpenSoloSubpage(CasinoPage.Settings), "avatar-dropdown-item", "nav-settings"));

            if (returnToMenu != null)
            {
                menu.Add(Box("avatar-dropdown-divider"));
                menu.Add(Btn("返回主菜单", () =>
                {
                    SetAvatarDropdownOpen(false);
                    returnToMenu();
                }, "avatar-dropdown-item avatar-dropdown-exit", "nav-main-menu"));
            }

            avatarDropdownOverlay.Add(menu);
            return avatarDropdownOverlay;
        }

        private void AddNav(VisualElement nav, string text, CasinoPage page, string name)
        {
            var button = Btn(text, () =>
            {
                SetAvatarDropdownOpen(false);
                CloseExchangeModal();
                controller.Navigate(page);
            }, "nav-button", name);
            navButtons[page] = button;
            nav.Add(button);
        }

        private void BuildLobby(VisualElement body)
        {
            var hero = Box("hero lobby-hero");
            if (heroArt != null)
            {
                hero.Add(Photo(heroArt, "hero-photo", ScaleMode.ScaleAndCrop));
                hero.Add(Photo(heroShade, "hero-photo", ScaleMode.StretchToFill));
            }

            var frame = Box("hero-frame");
            frame.pickingMode = PickingMode.Ignore;
            hero.Add(frame);

            var heroRow = Box("hero-row");

            var copy = Box("hero-content");
            var kicker = Box("hero-kicker");
            kicker.Add(Box("gold-line"));
            kicker.Add(Txt("MACAU TABLE CLUB · 单人畅玩", "eyebrow"));
            copy.Add(kicker);
            copy.Add(Txt("澳门桌游馆", "hero-title"));
            copy.Add(Txt("86 桌四区分厅实况运转 · 10 种澳门经典玩法 · 启动即赠 10,000 QM 币", "hero-subtitle"));
            lobbyHeroActions = Box("floor-actions hero-actions");
            lobbyHeroActions.Add(Btn("快速进入赌场  ›", () => controller.Navigate(CasinoPage.Floor),
                "button-primary hero-button", "lobby-enter-floor"));
            lobbyHeroActions.Add(Btn($"快捷领礼金  +{controller.GiftCodeAmount}", () => controller.Redeem("777"),
                "button-secondary hero-button hero-gift-quick", "lobby-quick-gift"));
            copy.Add(lobbyHeroActions);
            heroRow.Add(copy);

            heroRow.Add(BuildGift());
            hero.Add(heroRow);
            body.Add(hero);

            lobbyUnclaimedHost = Box("lobby-unclaimed-host");
            body.Add(lobbyUnclaimedHost);

            var section = Box("section-heading lobby-section-bar");
            var leftHeading = Box("lobby-heading-left");
            leftHeading.Add(Txt("精选玩法", "section-title lobby-section-title"));

            var tabs = Box("lobby-category-tabs");
            lobbyCategoryButtons.Clear();
            AddLobbyCategoryTab(tabs, LobbyGameCategory.All, "全部 (10)", "lobby-cat-all");
            AddLobbyCategoryTab(tabs, LobbyGameCategory.PokerCards, "扑克牌类 (5)", "lobby-cat-pokercards");
            AddLobbyCategoryTab(tabs, LobbyGameCategory.DiceWheel, "骰轮传统 (4)", "lobby-cat-dicewheel");
            AddLobbyCategoryTab(tabs, LobbyGameCategory.Electronic, "电子机台 (1)", "lobby-cat-electronic");
            leftHeading.Add(tabs);
            section.Add(leftHeading);

            lobbyLiveSummaryLabel = Txt(string.Empty, "lobby-live-summary");
            section.Add(lobbyLiveSummaryLabel);
            body.Add(section);

            var grid = Box("game-grid lobby-game-grid");
            grid.name = "lobby-game-grid";
            lobbyGameCards.Clear();
            for (int i = 0; i < Tables.Length; i++)
            {
                (VisualElement card, Label liveStat) = BuildLobbyCard(Tables[i], i);
                lobbyGameCards.Add((Tables[i], card, liveStat));
                grid.Add(card);
            }
            body.Add(grid);

            ApplyLobbyCategoryFilter();
        }

        private void AddLobbyCategoryTab(VisualElement host, LobbyGameCategory category, string text, string name)
        {
            var btn = Btn(text, () => SelectLobbyCategory(category), "lobby-cat-tab", name);
            lobbyCategoryButtons[category] = btn;
            host.Add(btn);
        }

        internal void SelectLobbyCategory(LobbyGameCategory category)
        {
            activeLobbyCategory = category;
            ApplyLobbyCategoryFilter();
        }

        private void ApplyLobbyCategoryFilter()
        {
            foreach (var kv in lobbyCategoryButtons)
                kv.Value.EnableInClassList("choice-selected", kv.Key == activeLobbyCategory);

            int visibleIdx = 0;
            for (int i = 0; i < lobbyGameCards.Count; i++)
            {
                var entry = lobbyGameCards[i];
                bool match = activeLobbyCategory == LobbyGameCategory.All || entry.Info.Category == activeLobbyCategory;
                entry.Card.style.display = match ? DisplayStyle.Flex : DisplayStyle.None;
                if (match)
                {
                    entry.Card.EnableInClassList("grid-edge", visibleIdx % 4 == 3);
                    entry.Card.EnableInClassList("grid-edge-small", visibleIdx % 2 == 1);
                    visibleIdx++;
                }
            }
        }

        private static string LobbyCategoryName(LobbyGameCategory category) => category switch
        {
            LobbyGameCategory.PokerCards => "扑克牌类",
            LobbyGameCategory.DiceWheel => "骰轮传统",
            LobbyGameCategory.Electronic => "电子机台",
            _ => "全部"
        };

        private void RefreshLobby()
        {
            // During the current debug phase, keep the underlying ResumeSavedSession mechanism intact
            // while hiding the lobby resume button from the UI.
            if (lobbyResumeButton != null)
            {
                lobbyResumeButton.RemoveFromHierarchy();
                lobbyResumeButton = null;
            }

            if (lobbyUnclaimedHost != null)
            {
                decimal totalUnclaimed = controller.Floor.Tables.Sum(t => t.UnclaimedProfit);
                if (lastLobbyUnclaimedTotal != totalUnclaimed)
                {
                    lastLobbyUnclaimedTotal = totalUnclaimed;
                    lobbyUnclaimedHost.Clear();
                    BuildUnclaimed(lobbyUnclaimedHost);
                }
            }

            if (lobbyGiftCopy != null)
            {
                if (!string.IsNullOrEmpty(controller.GiftFeedback))
                {
                    if (lobbyGiftFeedback == null)
                    {
                        lobbyGiftFeedback = Txt(controller.GiftFeedback, "gift-feedback");
                        lobbyGiftFeedback.name = "gift-code-feedback";
                        lobbyGiftCopy.Add(lobbyGiftFeedback);
                    }
                    else
                    {
                        lobbyGiftFeedback.text = controller.GiftFeedback;
                    }
                }
                else if (lobbyGiftFeedback != null)
                {
                    lobbyGiftFeedback.RemoveFromHierarchy();
                    lobbyGiftFeedback = null;
                }
            }

            RefreshLobbyLiveStats();
        }

        private void RefreshLobbyLiveStats()
        {
            if (lobbyLiveSummaryLabel != null)
            {
                int activeTables = controller.Floor.Tables.Count(t => t.IsBusy || t.Guests.Count > 0);
                lobbyLiveSummaryLabel.text = $"{controller.Floor.Tables.Count} 桌实况 · {activeTables} 桌活跃 · {controller.Floor.Patrons.Count} 名赌客";
            }

            for (int i = 0; i < lobbyGameCards.Count; i++)
            {
                var entry = lobbyGameCards[i];
                if (entry.LiveStatLabel == null)
                    continue;
                int tableCount = 0;
                int guests = 0;
                foreach (CasinoTable t in controller.Floor.Tables)
                {
                    if (CasinoFloor.PageFor(t.Game) != entry.Info.Page)
                        continue;
                    tableCount++;
                    guests += t.Guests.Count;
                }
                string unit = entry.Info.Page == CasinoPage.Slots ? "台" : "桌";
                entry.LiveStatLabel.text = guests > 0 ? $"{tableCount} {unit} · {guests} 人在玩" : $"{tableCount} {unit} · 即刻入座";
            }
        }

        private (VisualElement Card, Label LiveStat) BuildLobbyCard(TableInfo info, int index)
        {
            var card = Box("game-card");
            card.name = "lobby-card-" + info.Page.ToString().ToLowerInvariant();
            card.EnableInClassList("grid-edge", index % 4 == 3);
            card.EnableInClassList("grid-edge-small", index % 2 == 1);

            var bodyBtn = Btn(string.Empty, () => controller.Navigate(info.Page), "game-card-body",
                "lobby-browse-" + info.Page.ToString().ToLowerInvariant());
            bodyBtn.tooltip = $"前往赌场查看 {info.Title} 所有桌台";

            int paletteIdx = info.CoverIndex >= 0 ? info.CoverIndex : (index % 4);
            var art = Box("game-art game-art-" + paletteIdx);
            art.pickingMode = PickingMode.Ignore;
            if (covers != null && info.CoverIndex >= 0 && info.CoverIndex < 4)
            {
                var image = Photo(covers, "cover-photo", ScaleMode.ScaleAndCrop);
                image.uv = new Rect(info.CoverIndex % 2 * 0.5f, (1 - info.CoverIndex / 2) * 0.5f, 0.5f, 0.5f);
                art.Add(image);
                var shade = Box("game-art-scrim");
                shade.pickingMode = PickingMode.Ignore;
                art.Add(shade);
            }
            else
            {
                var frame = Box("cover-frame");
                frame.EnableInClassList("cover-wide", info.Page == CasinoPage.Slots || info.Page == CasinoPage.Holdem);
                frame.pickingMode = PickingMode.Ignore;
                frame.Add(Txt(info.Symbol, "cover-symbol"));
                art.Add(frame);
            }

            var badges = Box("game-art-badges");
            badges.pickingMode = PickingMode.Ignore;
            var catPill = Txt(LobbyCategoryName(info.Category), "game-cat-pill");
            catPill.pickingMode = PickingMode.Ignore;
            badges.Add(catPill);
            var liveStat = Txt(string.Empty, "game-live-pill");
            liveStat.pickingMode = PickingMode.Ignore;
            badges.Add(liveStat);
            art.Add(badges);
            bodyBtn.Add(art);

            var content = Box("game-card-content");
            content.pickingMode = PickingMode.Ignore;
            var line = Box("game-card-title-row");
            line.pickingMode = PickingMode.Ignore;
            line.Add(Txt(info.Title, "game-card-title"));
            line.Add(Txt(info.English, "game-english"));
            content.Add(line);
            content.Add(Txt(info.Description, "game-description"));
            bodyBtn.Add(content);
            card.Add(bodyBtn);

            var footer = Box("game-card-footer");
            footer.Add(Txt(MinimumText(info.Page), "game-minimum"));
            var seatBtn = Btn("一键入座  ›", () => controller.QuickSeatGame(info.Page),
                "button-primary game-card-seat-btn", "open-" + info.Page.ToString().ToLowerInvariant());
            seatBtn.tooltip = $"直接入座 {info.Title} 推荐牌桌";
            footer.Add(seatBtn);
            card.Add(footer);

            return (card, liveStat);
        }

        private VisualElement BuildGift()
        {
            var gift = Box("gift hero-gift-dock");
            lobbyGiftCopy = Box("gift-copy");
            var headerRow = Box("gift-dock-header");
            var icon = Box("gift-icon");
            icon.Add(Txt("礼", "gift-icon-letter"));
            headerRow.Add(icon);
            var titles = Box("gift-dock-titles");
            titles.Add(Txt("礼券兑换", "gift-title"));
            titles.Add(Txt("赠码 777 可重复领取 " + CoinAmount(controller.GiftCodeAmount), "gift-description"));
            headerRow.Add(titles);
            lobbyGiftCopy.Add(headerRow);
            gift.Add(lobbyGiftCopy);

            var form = Box("gift-form");
            var input = new TextField { value = giftDraft, maxLength = 24 };
            input.name = "gift-code-input";
            input.tooltip = "输入赠码（如 777）";
            input.AddToClassList("gift-input");
            input.RegisterValueChangedCallback(evt => giftDraft = evt.newValue);
            input.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter)
                    return;

                evt.StopPropagation();
                controller.Redeem(input.value);
            }, TrickleDown.TrickleDown);
            form.Add(input);
            form.Add(Btn("兑换 QM 币", () => controller.Redeem(input.value), "button-primary gift-submit", "gift-code-submit"));
            gift.Add(form);
            return gift;
        }

        private static Image Photo(Texture2D texture, string classes, ScaleMode scale)
        {
            var image = new Image { image = texture, scaleMode = scale, pickingMode = PickingMode.Ignore };
            Classes(image, classes);
            return image;
        }

        private void BuildTable(VisualElement body, TableInfo info)
        {
            var links = Box("floor-table-links");
            links.Add(Btn("‹  返回赌场", controller.ReturnToFloor, "back-button"));
            body.Add(links);

            var heading = Heading(info.Title, controller.SeatedTable.Name + " · " + info.Description, info.English);
            tableSubtitleLabel = heading.Q<Label>(className: "page-subtitle");
            body.Add(heading);

            if (controller.SeatedTable.IsCommunal || info.Page is CasinoPage.Holdem or CasinoPage.Craps)
            {
                tableClock = Txt(string.Empty, "table-clock");
                body.Add(tableClock);
                UpdateTableClock();
            }

            var layout = Box("table-layout");
            var stage = Box("table-stage");
            tableStageElement = stage;
            stage.Add(new CasinoTableFeltArt(ovalMode: false));
            ApplyStageThemeClass(stage);
            var stamp = Box("table-stage-top");
            stamp.Add(Txt("◈", "table-mark"));
            stamp.Add(Txt(info.English, "table-stamp"));
            stage.Add(stamp);

            tableStageContent = Box("table-stage-content");
            MountStageStructure(tableStageContent, info.Page);
            stage.Add(tableStageContent);

            tableResultBox = Box("round-result");
            tableResultMain = Txt(string.Empty, "result-main");
            tableResultNet = Txt(string.Empty, "result-net");
            tableResultBox.Add(tableResultMain);
            tableResultBox.Add(tableResultNet);
            stage.Add(tableResultBox);

            tableRoadmap = new RoadmapWidget();
            stage.Add(tableRoadmap);

            tableTipBox = Box("table-tip");
            tableTipBox.Add(Txt(info.Tip, "table-tip-text"));
            tableTipBox.Add(Btn("完整玩法  ›", () => controller.Navigate(CasinoPage.Rules), "table-tip-link"));
            stage.Add(tableTipBox);

            MountChipFlightOverlay(stage);
            layout.Add(stage);

            playPanel = Box("play-panel");
            playPanel.Add(Txt("本局操作", "play-title"));
            playFeedbackLabel = Txt(string.Empty, "table-feedback");
            playPanel.Add(playFeedbackLabel);
            playBodyHost = Box("play-body-host");
            playPanel.Add(playBodyHost);
            playLowBalanceNote = Txt("余额低于本桌最低注额，可在大厅兑换赠码或前往商店领取模拟礼包。", "table-feedback");
            playPanel.Add(playLowBalanceNote);

            layout.Add(playPanel);
            body.Add(layout);
        }

        private VisualElement stageDynamicView;
        private VisualElement stageFeltView;
        private VisualElement rouletteWheelMarker;
        private Label rouletteWheelCenter;
        private Label rouletteWheelCaption;
        private VisualElement rouletteWheelImage;
        private Label sicBoTotalLabel;
        private readonly List<VisualElement> stageDiceElements = new List<VisualElement>();
        private Label additionalHeadingLabel;
        private Label additionalDescLabel;
        private VisualElement additionalStatusBox;

        private void MountStageStructure(VisualElement host, CasinoPage page)
        {
            stageDynamicView = Box("stage-dynamic-view");
            stageFeltView = null;
            rouletteWheelMarker = null;
            rouletteWheelCenter = null;
            rouletteWheelCaption = null;
            rouletteWheelImage = null;
            sicBoTotalLabel = null;
            stageDiceElements.Clear();
            additionalHeadingLabel = null;
            additionalDescLabel = null;
            additionalStatusBox = null;

            host.Add(stageDynamicView);

            switch (page)
            {
                case CasinoPage.Baccarat:
                    stageFeltView = BuildBaccaratFelt(feltSpots);
                    host.Add(stageFeltView);
                    break;

                case CasinoPage.SicBo:
                    var sbArea = Box("dice-area");
                    var sbRow = Box("dice-row");
                    for (int i = 0; i < 3; i++)
                    {
                        var d = BuildDie(0);
                        stageDiceElements.Add(d);
                        sbRow.Add(d);
                    }
                    sbArea.Add(sbRow);
                    sicBoTotalLabel = Txt("等待掷骰", "dice-total");
                    sbArea.Add(sicBoTotalLabel);
                    stageDynamicView.Add(sbArea);

                    stageFeltView = BuildSicBoFelt(feltSpots);
                    host.Add(stageFeltView);
                    break;

                case CasinoPage.Roulette:
                    var wheelArea = Box("wheel-area");
                    var wheel = Box("roulette-wheel");
                    if (wheelArt == null)
                        wheelArt = MakeWheel();
                    rouletteWheelImage = Photo(wheelArt, "wheel-art", ScaleMode.ScaleToFit);
                    wheel.Add(rouletteWheelImage);
                    rouletteWheelMarker = Box("wheel-marker");
                    rouletteWheelMarker.style.display = DisplayStyle.None;
                    wheel.Add(rouletteWheelMarker);
                    rouletteWheelCenter = Txt("—", "wheel-center");
                    wheel.Add(rouletteWheelCenter);
                    wheelArea.Add(wheel);
                    rouletteWheelCaption = Txt("0–36 · 单零", "wheel-caption");
                    wheelArea.Add(rouletteWheelCaption);
                    stageDynamicView.Add(wheelArea);

                    stageFeltView = BuildRouletteFelt(feltSpots, rouletteNumberCells, out _);
                    host.Add(stageFeltView);
                    break;

                case CasinoPage.Craps:
                    var crapsDiceArea = Box("dice-area");
                    var crapsRow = Box("dice-row");
                    for (int i = 0; i < 2; i++)
                    {
                        var d = BuildDie(0);
                        stageDiceElements.Add(d);
                        crapsRow.Add(d);
                    }
                    crapsDiceArea.Add(crapsRow);
                    stageDynamicView.Add(crapsDiceArea);
                    MountAdditionalStatus(stageDynamicView);

                    stageFeltView = BuildCrapsFelt(feltSpots, crapsPointCells, out crapsPuckLabel);
                    host.Add(stageFeltView);
                    break;

                case CasinoPage.FanTan:
                    var ftArea = Box("fantan-stage");
                    var cupRow = Box("fantan-cup-row");
                    fanTanCup = new FanTanSilverCup();
                    cupRow.Add(fanTanCup);

                    var jadeBoard = Box("fantan-jade-board");
                    fanTanGroupsHost = Box("fantan-groups-host");
                    fanTanRemainderHost = Box("fantan-beads");
                    jadeBoard.Add(fanTanGroupsHost);
                    jadeBoard.Add(fanTanRemainderHost);
                    cupRow.Add(jadeBoard);
                    ftArea.Add(cupRow);

                    fanTanSummaryLabel = Txt("银盅覆定 · 四粒一组", "dice-total");
                    ftArea.Add(fanTanSummaryLabel);
                    stageDynamicView.Add(ftArea);
                    MountAdditionalStatus(stageDynamicView);

                    stageFeltView = BuildFanTanFelt(feltSpots);
                    host.Add(stageFeltView);
                    break;

                case CasinoPage.Slots:
                    MountSlotsStage(stageDynamicView);
                    break;

                case CasinoPage.Holdem:
                    MountHoldemStage(stageDynamicView);
                    break;
            }
        }

        private void MountAdditionalStatus(VisualElement parent)
        {
            additionalStatusBox = Box("additional-status");
            additionalHeadingLabel = Txt(string.Empty, "additional-heading");
            additionalDescLabel = Txt(string.Empty, "additional-description");
            additionalStatusBox.Add(additionalHeadingLabel);
            additionalStatusBox.Add(additionalDescLabel);
            additionalStatusBox.style.display = DisplayStyle.None;
            parent.Add(additionalStatusBox);
        }

        private void RefreshTable(TableInfo info)
        {
            if (controller.SeatedTable == null)
                return;

            if (tableSubtitleLabel != null)
                tableSubtitleLabel.text = controller.SeatedTable.Name + " · " + info.Description;
            UpdateTableClock();

            RefreshStage(info.Page);
            RefreshRoundResult(info.Page);
            tableRoadmap?.Refresh(controller.SeatedTable);
            if (tableTipBox != null)
                tableTipBox.style.display = controller.ShowTips ? DisplayStyle.Flex : DisplayStyle.None;

            RefreshFeltOverlays(info.Page);
            RefreshPlayPanel(info.Page);
        }

        private void RefreshStage(CasinoPage page)
        {
            object currentRound = page switch
            {
                CasinoPage.Baccarat or CasinoPage.SicBo or CasinoPage.Roulette or CasinoPage.FanTan => controller.SeatedTable.PublicRound,
                CasinoPage.Blackjack => controller.Blackjack,
                CasinoPage.Slots => (object)controller.SpinningSlots ?? controller.Slots,
                CasinoPage.Holdem => controller.PlayerPokerRound,
                _ => controller.ExtraRound
            };
            bool startedReveal = controller.IsRevealing && !wasRevealing;
            bool roundJustChanged = !ReferenceEquals(lastAnimatedRound, currentRound);
            int seqRev = controller.Sequencer.VisualRevision;
            bool seqStepChanged = lastSequencerRevision != seqRev;
            wasRevealing = controller.IsRevealing;
            lastAnimatedRound = currentRound;
            lastSequencerRevision = seqRev;

            UpdateChipFlightOverlay();

            switch (page)
            {
                case CasinoPage.Baccarat:
                    if (roundJustChanged || startedReveal || seqStepChanged || stageDynamicView.childCount == 0)
                    {
                        stageDynamicView.Clear();
                        ShowBaccarat(stageDynamicView);
                    }
                    break;

                case CasinoPage.Blackjack:
                    stageDynamicView.Clear();
                    ShowBlackjack(stageDynamicView);
                    break;

                case CasinoPage.SicBo:
                    var sbRound = controller.SeatedTable.PublicRound as SicBoRound;
                    bool sbTumbling = controller.Sequencer.TryGetDiceTumble(controller.FloorTime, 0, out _);
                    bool showSb = sbRound != null && !controller.IsRevealing;
                    for (int i = 0; i < stageDiceElements.Count; i++)
                    {
                        int face = 0;
                        if (sbTumbling && controller.Sequencer.TryGetDiceTumble(controller.FloorTime, i, out int tf))
                            face = tf;
                        else if (showSb)
                            face = sbRound.Dice[i];
                        stageDiceElements[i].EnableInClassList("die-tumbling", sbTumbling);
                        UpdateDie(stageDiceElements[i], face);
                    }
                    if (sicBoTotalLabel != null)
                    {
                        if (sbTumbling)
                            sicBoTotalLabel.text = controller.Sequencer.StatusCaption;
                        else if (!showSb)
                            sicBoTotalLabel.text = "等待开盅掷骰";
                        else
                        {
                            string size = sbRound.IsTriple ? "全骰" : sbRound.Total <= 10 ? "小" : "大";
                            string parity = sbRound.Total % 2 == 0 ? "双" : "单";
                            sicBoTotalLabel.text = $"{sbRound.Total} 点 · {size} · {parity}";
                        }
                    }
                    break;

                case CasinoPage.Roulette:
                    var rlRound = controller.SeatedTable.PublicRound as RouletteRound;
                    bool isSpinningWheel = controller.Sequencer.TryGetRouletteSpin(
                        controller.FloorTime, out RouletteRound spinRl, out float wheelDeg, out float ballRad, out float ballRadiusPct, out bool pocketLanded);
                    bool showRl = rlRound != null && !controller.IsRevealing;
                    if (rouletteWheelImage != null)
                        rouletteWheelImage.style.rotate = new Rotate(new Angle(isSpinningWheel ? wheelDeg : 0f));

                    if (rouletteWheelMarker != null)
                    {
                        rouletteWheelMarker.style.display = (isSpinningWheel || showRl) ? DisplayStyle.Flex : DisplayStyle.None;
                        if (isSpinningWheel)
                        {
                            rouletteWheelMarker.style.left = Length.Percent(50f + Mathf.Sin(ballRad) * ballRadiusPct);
                            rouletteWheelMarker.style.top = Length.Percent(50f - Mathf.Cos(ballRad) * ballRadiusPct);
                        }
                        else if (showRl)
                        {
                            float angle = WheelSlotIndex(rlRound.Number) * Mathf.PI * 2f / WheelOrder.Length;
                            rouletteWheelMarker.style.left = Length.Percent(50f + Mathf.Sin(angle) * 37f);
                            rouletteWheelMarker.style.top = Length.Percent(50f - Mathf.Cos(angle) * 37f);
                        }
                    }

                    RouletteRound shownRoulette = isSpinningWheel && pocketLanded ? spinRl : (showRl ? rlRound : null);
                    int? highlightedPocket = shownRoulette?.Number;
                    foreach (var kv in rouletteNumberCells)
                        kv.Value.EnableInClassList("roulette-cell-winner", highlightedPocket.HasValue && kv.Key == highlightedPocket.Value);

                    if (rouletteWheelCenter != null)
                    {
                        rouletteWheelCenter.text = shownRoulette != null ? shownRoulette.Number.ToString(CultureInfo.InvariantCulture) : "—";
                        rouletteWheelCenter.EnableInClassList("wheel-zero", shownRoulette != null && shownRoulette.Number == 0);
                        rouletteWheelCenter.EnableInClassList("wheel-red", shownRoulette != null && shownRoulette.IsRed);
                    }
                    if (rouletteWheelCaption != null)
                    {
                        rouletteWheelCaption.text = isSpinningWheel && !pocketLanded ? controller.Sequencer.StatusCaption :
                            shownRoulette == null ? "0–36 · 单零" :
                            shownRoulette.Number == 0 ? "绿色 · 零" :
                            (shownRoulette.IsRed ? "红色" : "黑色") + " · " + (shownRoulette.Number % 2 == 0 ? "双数" : "单数");
                    }
                    break;

                case CasinoPage.Craps:
                    var crapsRound = controller.ExtraRound;
                    bool crapsTumbling = controller.Sequencer.TryGetDiceTumble(controller.FloorTime, 0, out _);
                    bool showCraps = crapsRound != null && !controller.IsRevealing;
                    bool hasDice = showCraps && crapsRound.LastDice.Count == 2;
                    for (int i = 0; i < stageDiceElements.Count; i++)
                    {
                        int face = 0;
                        if (crapsTumbling && controller.Sequencer.TryGetDiceTumble(controller.FloorTime, i, out int tf))
                            face = tf;
                        else if (hasDice)
                            face = crapsRound.LastDice[i];
                        stageDiceElements[i].EnableInClassList("die-tumbling", crapsTumbling);
                        UpdateDie(stageDiceElements[i], face);
                    }
                    RefreshAdditionalStatus(showCraps ? crapsRound : null);
                    RefreshCrapsPuck(showCraps ? crapsRound.CrapsPoint : (crapsRound?.CrapsPoint ?? 0));
                    break;

                case CasinoPage.FanTan:
                    var ftRound = controller.SeatedTable.PublicRound as AdditionalRound;
                    if (controller.Sequencer.TryGetFanTanSweep(out int sweepTotal, out int sweepRem, out bool cupOpen,
                        out int sweptGroups, out int remPile, out bool remReady))
                    {
                        RefreshFanTanVisual(sweepTotal, sweepRem, cupOpen, sweptGroups, remReady, controller.Sequencer.StatusCaption);
                        RefreshAdditionalStatus(null);
                    }
                    else
                    {
                        bool showFt = ftRound != null && !controller.IsRevealing;
                        int fullGroups = showFt ? (ftRound.FanTanTotalBeads - ftRound.FanTanRemainder) / 4 : 0;
                        RefreshFanTanVisual(showFt ? ftRound.FanTanTotalBeads : 0, showFt ? ftRound.FanTanRemainder : 0,
                            showFt, fullGroups, showFt, null);
                        RefreshAdditionalStatus(showFt ? ftRound : null);
                    }
                    break;

                case CasinoPage.StudPoker:
                case CasinoPage.CasinoWar:
                    stageDynamicView.Clear();
                    ShowCardAdditional(stageDynamicView, page);
                    break;

                case CasinoPage.Slots:
                    RefreshSlotsStage();
                    break;

                case CasinoPage.Holdem:
                    RefreshHoldemStage();
                    break;
            }
        }

        private void RefreshCrapsPuck(int activePoint)
        {
            if (crapsPuckLabel != null)
            {
                bool isOn = activePoint > 0;
                crapsPuckLabel.text = isOn ? $"ON · {activePoint}" : "OFF";
                crapsPuckLabel.EnableInClassList("craps-puck-on", isOn);
            }

            foreach (var kv in crapsPointCells)
                kv.Value.EnableInClassList("craps-point-active", kv.Key == activePoint);
        }

        private void RefreshFanTanVisual(int totalBeads, int remainder, bool cupLifted, int sweptGroups, bool showRemainder, string customCaption)
        {
            fanTanCup?.SetLifted(cupLifted);

            if (lastFanTanBeads != totalBeads || lastFanTanRem != remainder || lastFanTanSwept != sweptGroups)
            {
                lastFanTanBeads = totalBeads;
                lastFanTanRem = remainder;
                lastFanTanSwept = sweptGroups;

                if (fanTanGroupsHost != null)
                {
                    fanTanGroupsHost.Clear();
                    if (cupLifted && sweptGroups > 0)
                    {
                        int shownGroups = Math.Min(sweptGroups, 12);
                        for (int g = 0; g < shownGroups; g++)
                        {
                            var cluster = Box("fantan-four-group");
                            if (g == shownGroups - 1 && !showRemainder)
                                cluster.AddToClassList("fantan-group-fresh");
                            for (int b = 0; b < 4; b++)
                                cluster.Add(Box("fantan-jade-mini"));
                            fanTanGroupsHost.Add(cluster);
                        }
                        if (sweptGroups > shownGroups)
                            fanTanGroupsHost.Add(Txt($"+{sweptGroups - shownGroups} 组", "fantan-more-groups"));
                    }
                }
            }

            if (fanTanRemainderHost != null)
            {
                fanTanRemainderHost.Clear();
                for (int i = 0; i < 4; i++)
                {
                    var bead = Box("fantan-bead");
                    bead.EnableInClassList("active", showRemainder && remainder > 0 && i < remainder);
                    fanTanRemainderHost.Add(bead);
                }
            }

            if (fanTanSummaryLabel != null)
            {
                if (!string.IsNullOrEmpty(customCaption))
                    fanTanSummaryLabel.text = customCaption;
                else if (showRemainder && totalBeads > 0)
                    fanTanSummaryLabel.text = $"白玉筹粒共 {totalBeads} 粒 · 拨开 {(totalBeads - remainder) / 4} 组四粒 · 余 {remainder} 番";
                else
                    fanTanSummaryLabel.text = "银盅覆定 · 开盅后以竹拨四粒一组点算余数";
            }
        }

        private void RefreshAdditionalStatus(AdditionalRound round)
        {
            if (additionalStatusBox == null)
                return;
            if (round == null)
            {
                additionalStatusBox.style.display = DisplayStyle.None;
                return;
            }
            additionalStatusBox.style.display = DisplayStyle.Flex;
            additionalHeadingLabel.text = round.Heading;
            additionalDescLabel.text = round.Description;
        }

        private void RefreshFeltOverlays(CasinoPage page)
        {
            if (feltSpots.Count == 0 || controller.SeatedTable == null)
                return;

            CasinoTable table = controller.SeatedTable;
            string selectedKey = CurrentSelectedBetKey(page);
            IReadOnlyList<HouseBet> guestBets = table.IsCommunal ? table.VisibleGuestBets(controller.FloorTime) : Array.Empty<HouseBet>();

            foreach (FeltBetSpot spot in feltSpots)
            {
                int playerAmt = table.IsCommunal
                    ? table.PlayerBetOn(spot.Key)
                    : (string.Equals(spot.Key, selectedKey, StringComparison.OrdinalIgnoreCase) && controller.HasPendingRound
                        ? (int) (controller.ExtraRound?.ReservedWager ?? 0)
                        : 0);

                int guestAmt = 0;
                int guestCount = 0;
                for (int i = 0; i < guestBets.Count; i++)
                {
                    if (string.Equals(guestBets[i].Key, spot.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        guestAmt += guestBets[i].Amount;
                        guestCount++;
                    }
                }

                spot.RefreshChips(playerAmt, guestAmt, guestCount);

                bool isSelected = string.Equals(spot.Key, selectedKey, StringComparison.OrdinalIgnoreCase);
                spot.Element.EnableInClassList("choice-selected", isSelected);
                spot.Element.EnableInClassList("choice-recommended", IsRecommended(spot.Key));

                if (spot.Element.ClassListContains("roulette-multi-chip"))
                    spot.Element.style.display = (playerAmt > 0 || guestAmt > 0) ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private string CurrentSelectedBetKey(CasinoPage page) => page switch
        {
            CasinoPage.Baccarat => controller.SelectedBet,
            CasinoPage.SicBo => CasinoController.BetKey(controller.SicBoSelection),
            CasinoPage.Roulette => CasinoController.BetKey(controller.RouletteSelection),
            CasinoPage.Craps or CasinoPage.FanTan or CasinoPage.StudPoker or CasinoPage.CasinoWar => controller.ExtraSelection,
            _ => string.Empty
        };

        private static int? PartialBaccaratScore(IReadOnlyList<Card> cards, int visibleCount)
        {
            if (cards == null || visibleCount <= 0)
                return null;
            int total = 0;
            int n = Math.Min(visibleCount, cards.Count);
            for (int i = 0; i < n; i++)
                total += cards[i].Rank < 10 ? cards[i].Rank : 0;
            return total % 10;
        }

        private void ShowBaccarat(VisualElement stage)
        {
            if (controller.Sequencer.TryGetBaccaratState(out BaccaratRound seqRound, out int pVis, out int bVis, out _))
            {
                var pCards = seqRound.PlayerCards.Take(pVis).ToArray();
                var bCards = seqRound.BankerCards.Take(bVis).ToArray();
                var seqHands = Box("hands");
                seqHands.Add(BuildHand("闲家", pCards, PartialBaccaratScore(seqRound.PlayerCards, pVis),
                    Math.Max(0, 2 - pVis), false, animateLastCard: pVis > 0));
                seqHands.Add(BuildHand("庄家", bCards, PartialBaccaratScore(seqRound.BankerCards, bVis),
                    Math.Max(0, 2 - bVis), false, animateLastCard: bVis > 0));
                stage.Add(seqHands);
                return;
            }

            var round = controller.SeatedTable.PublicRound as BaccaratRound;
            bool show = round != null && !controller.IsRevealing;
            var hands = Box("hands");
            hands.Add(BuildHand("闲家", show ? round.PlayerCards : null, show ? round.PlayerScore : (int?)null,
                0, show && round.Winner == BaccaratBet.Player));
            hands.Add(BuildHand("庄家", show ? round.BankerCards : null, show ? round.BankerScore : (int?)null,
                0, show && round.Winner == BaccaratBet.Banker));
            stage.Add(hands);
        }

        private void ShowBlackjack(VisualElement stage)
        {
            if (controller.Sequencer.TryGetBlackjackState(out BlackjackRound seqBj, out int pVis, out int dVis, out bool showHoleBack, out _))
            {
                bool seqSplit = seqBj.Hands.Count > 1;
                var seqHands = Box(seqSplit ? "hands blackjack-split" : "hands");
                var dealerVisible = seqBj.DealerCards.Take(Math.Min(dVis, seqBj.DealerCards.Count)).ToArray();
                int? dScore = dealerVisible.Length > 0 ? BlackjackPoints.Count(dealerVisible).Total : (int?)null;
                var seqDealer = BuildHand("庄家", dealerVisible, dScore, showHoleBack ? 1 : 0, false, animateLastCard: dealerVisible.Length > 1);

                if (seqSplit)
                    seqHands.Add(seqDealer);

                for (int index = 0; index < seqBj.Hands.Count; index++)
                {
                    var hand = seqBj.Hands[index];
                    var pCards = pVis >= 99 ? hand.Cards : (IReadOnlyList<Card>)hand.Cards.Take(Math.Min(pVis, hand.Cards.Count)).ToArray();
                    int? pScore = pCards.Count > 0 ? BlackjackPoints.Count(pCards).Total : (int?)null;
                    string title = seqSplit ? "第 " + (index + 1) + " 手牌" : "玩家";
                    seqHands.Add(BuildHand(title, pCards, pScore, 0, false, "下注 " + CoinAmount(hand.Wager), animateLastCard: pVis < 99 && pCards.Count > 0));
                }

                if (!seqSplit)
                    seqHands.Add(seqDealer);
                stage.Add(seqHands);
                return;
            }

            var round = controller.Blackjack;
            bool show = round != null && !controller.IsRevealing;
            bool split = show && round.Hands.Count > 1;
            var hands = Box(split ? "hands blackjack-split" : "hands");
            var dealer = BuildHand("庄家", show ? round.DealerCards : null, show ? round.DealerScore : (int?)null,
                show && !round.IsFinished ? 1 : 0, false);

            if (!show)
            {
                hands.Add(BuildHand("玩家", null, null, 0, false));
                hands.Add(dealer);
            }
            else
            {
                if (split)
                    hands.Add(dealer);

                for (int index = 0; index < round.Hands.Count; index++)
                {
                    var hand = round.Hands[index];
                    bool active = index == round.ActiveHandIndex;
                    string title = split ? "第 " + (index + 1) + " 手牌" : "玩家";
                    string stake = "下注 " + CoinAmount(hand.Wager);
                    if (hand.IsSoft)
                        stake += " · 软点";
                    if (active && split)
                        stake += " · 当前手牌";
                    hands.Add(BuildHand(title, hand.Cards, hand.Score, 0, active, stake));
                }

                if (!split)
                    hands.Add(dealer);
            }

            stage.Add(hands);
        }

        private void ShowCardAdditional(VisualElement stage, CasinoPage page)
        {
            if (controller.Sequencer.TryGetExtraCardState(out AdditionalRound seqRound, out int pVis, out int dVis, out int dHidden))
            {
                int totalSlots = page == CasinoPage.StudPoker ? 5 : Math.Max(1, seqRound.PlayerCards.Count);
                var pCards = seqRound.PlayerCards.Take(Math.Min(pVis, seqRound.PlayerCards.Count)).ToArray();
                var dCards = seqRound.DealerCards.Take(Math.Min(dVis, seqRound.DealerCards.Count)).ToArray();
                var seqHands = Box("hands");
                seqHands.Add(BuildHand("玩家", pCards, null, Math.Max(0, totalSlots - pCards.Length), false, animateLastCard: pCards.Length > 0));
                seqHands.Add(BuildHand("庄家", dCards, null, dHidden, false, animateLastCard: dCards.Length > 0));
                stage.Add(seqHands);
                return;
            }

            var round = controller.ExtraRound;
            bool show = round != null && !controller.IsRevealing;
            int openingCards = page == CasinoPage.StudPoker ? 5 : 1;
            var hands = Box("hands");
            hands.Add(BuildHand("玩家", show ? round.PlayerCards : Array.Empty<Card>(), null,
                show ? 0 : openingCards, show && round.Result == null));
            hands.Add(BuildHand("庄家", show ? round.DealerCards : Array.Empty<Card>(), null,
                show ? round.HiddenDealerCards : openingCards, false));
            stage.Add(hands);

            if (show)
            {
                var status = Box("additional-status");
                status.Add(Txt(round.Heading, "additional-heading"));
                status.Add(Txt(round.Description, "additional-description"));
                stage.Add(status);
            }
        }

        private VisualElement BuildHand(string name, IReadOnlyList<Card> cards, int? score, int hidden, bool highlight, string meta = null, bool animateLastCard = false)
        {
            var hand = Box("hand");
            hand.EnableInClassList("hand-highlight", highlight);
            var heading = Box("hand-heading");
            heading.Add(Txt(name, "hand-name"));
            if (score.HasValue)
                heading.Add(Txt(score.Value + (hidden > 0 ? " 点可见" : " 点"), "hand-score"));
            hand.Add(heading);

            var row = Box("cards");
            if (cards == null)
            {
                row.Add(BackCard());
                row.Add(BackCard());
            }
            else
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    var cardEl = FaceCard(cards[i]);
                    if (animateLastCard && i == cards.Count - 1)
                        cardEl.AddToClassList("card-just-dealt");
                    row.Add(cardEl);
                }
                for (int i = 0; i < hidden; i++)
                    row.Add(BackCard());
            }
            hand.Add(row);
            if (!string.IsNullOrEmpty(meta))
                hand.Add(Txt(meta, "hand-meta"));
            return hand;
        }

        private void MountChipFlightOverlay(VisualElement stage)
        {
            stage.style.position = Position.Relative;
            stageChipFlightLayer = Box("stage-chip-flight-layer");
            stageChipFlightLayer.pickingMode = PickingMode.Ignore;
            chipFlightCarrier = Box("chip-flight-carrier");
            chipFlightCarrier.pickingMode = PickingMode.Ignore;
            chipFlightCarrier.style.display = DisplayStyle.None;
            chipFlightTokens = Box("chip-flight-tokens");
            chipFlightTokens.pickingMode = PickingMode.Ignore;
            chipFlightAmountLabel = Txt(string.Empty, "chip-flight-label");
            chipFlightCarrier.Add(chipFlightTokens);
            chipFlightCarrier.Add(chipFlightAmountLabel);
            stageChipFlightLayer.Add(chipFlightCarrier);
            stage.Add(stageChipFlightLayer);
        }

        private void UpdateChipFlightOverlay()
        {
            if (chipFlightCarrier == null)
                return;

            ChipFlightState flight = controller.Sequencer.LastChipFlight;
            double now = controller.FloorTime;
            if (!flight.IsActive(now))
            {
                chipFlightCarrier.style.display = DisplayStyle.None;
                return;
            }

            if (mountedFlightId != flight.Id)
            {
                mountedFlightId = flight.Id;
                chipFlightTokens.Clear();
                int whole = Math.Max(10, (int)Math.Min(int.MaxValue, decimal.Floor(flight.Amount)));
                IReadOnlyList<int> parts = WagerLimits.DecomposeChips(whole, 4);
                for (int i = 0; i < parts.Count; i++)
                {
                    var chip = new CasinoChipGraphic(parts[i]);
                    chip.style.marginLeft = i == 0 ? 0 : -10;
                    chipFlightTokens.Add(chip);
                }
                chipFlightAmountLabel.text = (flight.ToPlayer ? "+" : "−") + Amount(flight.Amount) + " QM";
                chipFlightCarrier.EnableInClassList("chip-flight-win", flight.ToPlayer);
                chipFlightCarrier.EnableInClassList("chip-flight-loss", !flight.ToPlayer);
            }

            chipFlightCarrier.style.display = DisplayStyle.Flex;
            float t = flight.Progress(now);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float xPct = flight.ToPlayer ? Mathf.Lerp(50f, 82f, ease) : Mathf.Lerp(50f, 50f, ease);
            float yPct = flight.ToPlayer ? Mathf.Lerp(18f, 86f, ease) : Mathf.Lerp(72f, 12f, ease);
            float alpha = t < 0.12f ? t / 0.12f : (t > 0.82f ? (1f - t) / 0.18f : 1f);
            chipFlightCarrier.style.left = Length.Percent(xPct);
            chipFlightCarrier.style.top = Length.Percent(yPct);
            chipFlightCarrier.style.opacity = Mathf.Clamp01(alpha);
        }

        private static VisualElement BackCard()
        {
            var card = new VectorPlayingCard();
            card.SetBack();
            return card;
        }

        private static VisualElement FaceCard(Card value)
        {
            var card = new VectorPlayingCard();
            card.SetFace(value);
            return card;
        }

        private static VisualElement BuildDie(int face)
        {
            var die = Box("die");
            for (int row = 0; row < 3; row++)
            {
                var dots = Box("pip-row");
                for (int col = 0; col < 3; col++)
                    dots.Add(Box("pip"));
                die.Add(dots);
            }
            UpdateDie(die, face);
            return die;
        }

        private static void UpdateDie(VisualElement die, int face)
        {
            die.EnableInClassList("die-placeholder", face == 0);
            for (int row = 0; row < 3; row++)
            {
                VisualElement dots = die[row];
                for (int col = 0; col < 3; col++)
                {
                    bool visible = face > 0 && Array.IndexOf(DiePips[face - 1], row * 3 + col) >= 0;
                    dots[col].EnableInClassList("pip-visible", visible);
                }
            }
        }

        private void AnimateReveal(VisualElement element, bool spin = false)
        {
            if (!controller.IsRevealing || element == null)
                return;

            float start = Time.unscaledTime;
            element.schedule.Execute(() =>
            {
                float elapsed = Time.unscaledTime - start;
                if (spin)
                    element.style.rotate = new Rotate(new Angle(elapsed * 810f));
                else
                    element.style.opacity = 0.75f + 0.25f * Mathf.Cos(elapsed * 18f);
            }).Every(16).ForDuration(440);
        }

        private void RefreshRoundResult(CasinoPage page)
        {
            if (tableResultBox == null)
                return;

            RoundResult result = CurrentResult(page);
            tableResultBox.EnableInClassList("round-pending", controller.IsRevealing);
            tableResultBox.EnableInClassList("round-win", !controller.IsRevealing && result?.Outcome == RoundOutcome.Win);
            tableResultBox.EnableInClassList("round-loss", !controller.IsRevealing && result?.Outcome == RoundOutcome.Loss);

            if (controller.IsRevealing)
            {
                string seqCaption = controller.Sequencer.StatusCaption;
                tableResultMain.text = !string.IsNullOrEmpty(seqCaption) ? seqCaption :
                    (string.IsNullOrEmpty(controller.TableFeedback) ? "正在揭晓结果…" : controller.TableFeedback);
                tableResultNet.style.display = DisplayStyle.None;
            }
            else if (result != null)
            {
                string outcome = page == CasinoPage.Holdem && controller.Poker.Round.Seats[0].Folded ? "本局弃牌" :
                    result.Outcome == RoundOutcome.Win ? "本局获胜" :
                    result.Outcome == RoundOutcome.Loss ? "本局落败" : "本局和局";
                tableResultMain.text = outcome;
                tableResultNet.text = Signed(result.Profit) + " QM 币";
                tableResultNet.style.display = DisplayStyle.Flex;
            }
            else
            {
                bool choosing = controller.HasPendingRound && controller.PendingPage == page;
                tableResultMain.text = choosing ? "请选择下一步" :
                    page == CasinoPage.Holdem ? "等候五人组桌" : "请选择筹码面额或点击绒布下注";
                tableResultNet.style.display = DisplayStyle.None;
            }
        }

        private RoundResult CurrentResult(CasinoPage page)
        {
            if (controller.SeatedTable.IsCommunal)
                return controller.SharedPlayerResult;
            return page switch
            {
                CasinoPage.Blackjack => controller.Blackjack?.Result,
                CasinoPage.Slots => controller.Slots?.Result,
                CasinoPage.Holdem => controller.PlayerPokerRound?.Result,
                _ => controller.ExtraRound?.Result
            };
        }

        private PlayPanelMode ResolvePlayPanelMode(CasinoPage page)
        {
            if (page == CasinoPage.Holdem)
            {
                HoldemRound hand = controller.PlayerPokerRound;
                if (controller.Sequencer.IsHoldemRunoutAnimating(hand, controller.CompactAnimations))
                    return PlayPanelMode.HoldemOtherTurn;
                if (!controller.Poker.InProgress)
                {
                    if (controller.PokerHolding == 0)
                        return PlayPanelMode.HoldemBroke;
                    return controller.AwaitingNextPokerHand ? PlayPanelMode.HoldemAwaitingNext : PlayPanelMode.HoldemRecruiting;
                }
                return hand?.Turn == 0 ? PlayPanelMode.HoldemPlayerTurn : PlayPanelMode.HoldemOtherTurn;
            }

            if (controller.HasPendingRound)
                return page == CasinoPage.Blackjack ? PlayPanelMode.PendingBlackjack : PlayPanelMode.PendingExtra;

            return PlayPanelMode.Betting;
        }

        private void RefreshPlayPanel(CasinoPage page)
        {
            if (playPanel == null)
                return;

            bool showFeedback = !string.IsNullOrEmpty(controller.TableFeedback) && !controller.IsRevealing;
            playFeedbackLabel.style.display = showFeedback ? DisplayStyle.Flex : DisplayStyle.None;
            if (showFeedback)
                playFeedbackLabel.text = controller.TableFeedback;

            int minimum = controller.MinimumWager;
            bool showLowBalance = page != CasinoPage.Holdem && !controller.HasPendingRound && !controller.IsRevealing && controller.Balance < minimum;
            playLowBalanceNote.style.display = showLowBalance ? DisplayStyle.Flex : DisplayStyle.None;

            PlayPanelMode mode = ResolvePlayPanelMode(page);
            if (mountedPlayMode != mode)
            {
                mountedPlayMode = mode;
                playBodyHost.Clear();
                chipRackButtons.Clear();
                betOptionButtons.Clear();
                mountedBetGroup = null;
                adviceHost = null;
                oddsPanelHost = null;

                switch (mode)
                {
                    case PlayPanelMode.Betting:
                        MountBettingControls(playBodyHost, page);
                        break;
                    case PlayPanelMode.PendingBlackjack:
                    case PlayPanelMode.PendingExtra:
                        MountPendingControls(playBodyHost, page);
                        break;
                    default:
                        MountHoldemControls(playBodyHost, mode);
                        break;
                }
            }

            switch (mode)
            {
                case PlayPanelMode.Betting:
                    UpdateBettingControls(page);
                    break;
                case PlayPanelMode.PendingBlackjack:
                case PlayPanelMode.PendingExtra:
                    playBodyHost.Clear();
                    MountPendingControls(playBodyHost, page);
                    break;
                default:
                    UpdateHoldemControls(mode);
                    break;
            }
        }

        private void MountBettingControls(VisualElement host, CasinoPage page)
        {
            host.Add(Txt($"澳门筹码架 · {MinimumText(page)}", "control-label"));

            var rack = Box("macau-chip-rack");
            rack.name = "macau-chip-rack";
            foreach (int denom in WagerLimits.ChipRack)
            {
                int value = denom;
                bool isPlaque = WagerLimits.IsPlaque(value);
                var btn = Btn(string.Empty, () => controller.SelectChip(value),
                    isPlaque ? "rack-token rack-plaque" : "rack-token rack-chip",
                    "chip-rack-" + value);
                btn.tooltip = isPlaque ? $"澳门贵宾方牌 {value:N0} QM 币" : $"圆码 {value:N0} QM 币";
                btn.Add(new CasinoChipGraphic(value));
                chipRackButtons[value] = btn;
                rack.Add(btn);
            }
            host.Add(rack);

            var quickRow = Box("wager-quick-row");
            repeatBetButton = Btn("重复上局", controller.RepeatLastBet, "button-secondary wager-quick-btn", "btn-repeat-bet");
            doubleBetButton = Btn("翻倍 ×2", controller.DoubleWager, "button-secondary wager-quick-btn", "btn-double-bet");
            quickRow.Add(repeatBetButton);
            quickRow.Add(doubleBetButton);
            host.Add(quickRow);

            customWagerField = PositiveIntegerField("wager-custom", controller.SelectedWager);
            void CommitWager()
            {
                if (controller.ActivePage != page || !controller.CanPlay)
                    return;
                if (decimal.TryParse(customWagerField.value, NumberStyles.None, CultureInfo.InvariantCulture, out decimal requested))
                    controller.SelectWager(requested);
                UpdateBettingControls(page);
            }
            BindAmountCommit(customWagerField, CommitWager);
            host.Add(customWagerField);

            MountAdviceBox(host);

            betsSectionHost = Box("bets-section-host");
            MountBetsSection(betsSectionHost, page);
            host.Add(betsSectionHost);

            confirmPlayButton = Btn(string.Empty, () =>
            {
                CommitWager();
                controller.Play();
            }, "button-primary table-action", "table-play");
            host.Add(confirmPlayButton);

            MountOddsBox(host);
        }

        private void UpdateBettingControls(CasinoPage page)
        {
            int wager = controller.SelectedWager;
            int selectedChip = controller.SelectedChip;
            bool canPlay = controller.CanPlay;

            foreach (var kv in chipRackButtons)
            {
                kv.Value.EnableInClassList("choice-selected", kv.Key == selectedChip);
                kv.Value.SetEnabled(!controller.IsRevealing && !controller.HasPendingRound);
            }

            repeatBetButton?.SetEnabled(controller.CanRepeatLastBet);
            doubleBetButton?.SetEnabled(controller.CanDoubleWager);

            if (customWagerField != null)
            {
                customWagerField.SetEnabled(canPlay);
                if (customWagerField.focusController?.focusedElement != customWagerField)
                    customWagerField.SetValueWithoutNotify(wager.ToString(CultureInfo.InvariantCulture));
            }

            if (confirmPlayButton != null)
            {
                confirmPlayButton.text = "确认下注  ·  " + CoinAmount(wager);
                confirmPlayButton.SetEnabled(canPlay);
            }

            UpdateAdviceBox();
            UpdateBetsSection(page);
        }

        private void MountAdviceBox(VisualElement host)
        {
            adviceHost = Box("strategy");
            adviceHost.name = "table-advice";
            adviceTitleLabel = Txt(controller.AdviceTitle, "strategy-title");
            adviceChoiceLabel = Txt(string.Empty, "strategy-choice");
            adviceDetailsHost = Box("strategy-details-host");
            adviceHost.Add(adviceTitleLabel);
            adviceHost.Add(adviceChoiceLabel);
            adviceHost.Add(adviceDetailsHost);
            host.Add(adviceHost);
        }

        private void UpdateAdviceBox()
        {
            if (adviceHost == null)
                return;

            bool visible = !controller.IsRevealing && !string.IsNullOrWhiteSpace(controller.AdviceText);
            adviceHost.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
                return;

            adviceTitleLabel.text = controller.AdviceTitle;
            adviceChoiceLabel.text = controller.AdviceText;
            adviceDetailsHost.Clear();
            string details = controller.AdviceDetails;
            if (!string.IsNullOrWhiteSpace(details))
            {
                foreach (string line in details.Split('\n'))
                    if (!string.IsNullOrWhiteSpace(line))
                        adviceDetailsHost.Add(Txt(line.Trim(), "strategy-detail"));
            }
        }

        private void MountOddsBox(VisualElement host)
        {
            oddsPanelHost = Box("odds-panel");
            oddsPanelHost.name = "table-odds-help";
            oddsPanelHost.Add(Txt("赔率与概率", "strategy-title"));
            oddsLinesHost = Box("odds-lines-host");
            oddsPanelHost.Add(oddsLinesHost);
            host.Add(oddsPanelHost);
        }

        private void UpdateOddsBox(IEnumerable<string> lines)
        {
            if (oddsPanelHost == null)
                return;

            string[] arr = lines != null && controller.ShowOdds && !controller.IsRevealing
                ? lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray()
                : Array.Empty<string>();
            oddsPanelHost.style.display = arr.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            oddsLinesHost.Clear();
            foreach (string line in arr)
                oddsLinesHost.Add(Txt(line, "odds-line"));
        }

        private void MountPendingControls(VisualElement panel, CasinoPage page)
        {
            MountAdviceBox(panel);
            UpdateAdviceBox();

            if (page == CasinoPage.Blackjack)
            {
                AddBlackjackActions(panel);
                MountOddsBox(panel);
                UpdateOddsBox(controller.BlackjackOddsText());
            }
            else
            {
                AddExtraActions(panel);
                MountOddsBox(panel);
                var round = controller.ExtraRound;
                UpdateOddsBox(round?.Actions.Select(action => action.Label + " · " + round.ActionOdds(action.Id)));
            }
        }

        private void AddBlackjackActions(VisualElement panel)
        {
            var actions = Box("pending-actions");
            AddAction(actions, "要牌", "Hit", controller.Hit);
            AddAction(actions, "停牌", "Stand", controller.Stand);
            if (controller.CanDoubleBlackjack)
                AddAction(actions, "加倍", "Double", controller.DoubleBlackjack);
            if (controller.CanSplitBlackjack)
                AddAction(actions, "分牌", "Split", controller.SplitBlackjack);
            if (controller.CanSurrenderBlackjack)
                AddAction(actions, "投降", "Surrender", controller.SurrenderBlackjack);
            panel.Add(actions);
        }

        private void AddExtraActions(VisualElement panel)
        {
            var round = controller.ExtraRound;
            if (round == null)
                return;

            var actions = Box("pending-actions pending-actions-extra");
            foreach (var move in round.Actions)
            {
                if (round.Game == GameKind.Craps && move.Id == "Roll")
                    continue;
                string label = move.Label;
                if (move.AdditionalWager > 0)
                    label += " · 加 " + CoinAmount(move.AdditionalWager);
                AddAction(actions, label, move.Id, () => controller.ActExtra(move.Id), move.AdditionalWager <= controller.Balance, move.Detail);
            }
            if (actions.childCount > 0)
                panel.Add(actions);
        }

        private void AddAction(VisualElement panel, string label, string key, Action action, bool enabled = true, string detail = null)
        {
            bool recommended = IsRecommended(key);
            string classes = (recommended ? "button-primary" : "button-secondary") + " pending-action";
            var button = Btn(label, action, classes, "action-" + key.ToLowerInvariant());
            if (controller.ShowOdds && !string.IsNullOrWhiteSpace(detail))
                button.tooltip = detail;
            button.SetEnabled(enabled && !controller.IsRevealing);
            panel.Add(button);
        }

        private bool IsRecommended(string key) =>
            string.Equals(controller.AdviceChoiceKey, key, StringComparison.OrdinalIgnoreCase);

        private IReadOnlyList<BetChoice> BuildBetChoices(CasinoPage page) => page switch
        {
            CasinoPage.Blackjack or CasinoPage.Slots => Array.Empty<BetChoice>(),
            CasinoPage.Baccarat => new[]
            {
                BaccaratOption(BaccaratBet.Player, "1:1"),
                BaccaratOption(BaccaratBet.Banker, "0.95:1"),
                BaccaratOption(BaccaratBet.Tie, "8:1"),
                BaccaratOption(BaccaratBet.PlayerPair, "11:1"),
                BaccaratOption(BaccaratBet.BankerPair, "11:1")
            },
            CasinoPage.SicBo => CasinoRules.SicBoOptions.Select(option =>
                new BetChoice(option.Label, option.Payout, CasinoRules.SicBoCategory(option.Kind), CasinoController.BetKey(option),
                    ReferenceEquals(option, controller.SicBoSelection), () => controller.SelectSicBo(option),
                    odds: controller.ShowOdds ? TableOdds.SicBoBetOdds(option).Describe() : null)).ToArray(),
            CasinoPage.Roulette => CasinoRules.RouletteOptions.Select(option =>
                new BetChoice(option.Label, option.Payout, CasinoRules.RouletteCategory(option.Kind), CasinoController.BetKey(option),
                    ReferenceEquals(option, controller.RouletteSelection), () => controller.SelectRoulette(option),
                    option.Kind == RouletteBet.Straight ? option.Numbers[0] : (int?)null,
                    controller.ShowOdds ? TableOdds.RouletteBetOdds(option).Describe() : null)).ToArray(),
            _ => AdditionalCasinoRules.Options(GameFor(page)).Select(option =>
                new BetChoice(option.Label, option.Detail, option.Group, option.Id,
                    option.Id == controller.ExtraSelection, () => controller.SelectExtra(option.Id),
                    odds: controller.ShowOdds ? AdditionalOdds(page, option) : null)).ToArray()
        };

        private void MountBetsSection(VisualElement panel, CasinoPage page)
        {
            IReadOnlyList<BetChoice> options = BuildBetChoices(page);
            if (options.Count == 0)
                return;

            if (options.Count == 1)
            {
                selectedBetSummaryLabel = Txt(options[0].Detail, "selected-bet");
                panel.Add(selectedBetSummaryLabel);
                return;
            }

            panel.Add(Txt("下注选项", "control-label"));
            selectedBetSummaryLabel = Txt(string.Empty, "selected-bet");
            panel.Add(selectedBetSummaryLabel);

            var groups = options.Select(option => option.Group).Distinct().ToList();
            if (groups.Count > 1)
            {
                betGroupPicker = new DropdownField(groups, 0)
                {
                    name = "bet-group",
                    tooltip = "展开并切换投注类别"
                };
                betGroupPicker.AddToClassList("bet-group");
                betGroupPicker.RegisterValueChangedCallback(evt =>
                {
                    displayedBetGroups[page] = evt.newValue;
                    UpdateBetsSection(page);
                });
                panel.Add(betGroupPicker);
            }

            betOptionsListHost = Box("bet-options-host");
            panel.Add(betOptionsListHost);
        }

        private void UpdateBetsSection(CasinoPage page)
        {
            IReadOnlyList<BetChoice> options = BuildBetChoices(page);
            if (options.Count == 0)
            {
                UpdateOddsBox(page == CasinoPage.Blackjack ? controller.BlackjackOddsText() : null);
                return;
            }

            if (options.Count == 1)
            {
                UpdateOddsBox(options[0].Odds?.Split('\n'));
                return;
            }

            BetChoice selected = options.FirstOrDefault(o => o.Selected);
            if (selectedBetSummaryLabel != null && selected != null)
            {
                string group = string.IsNullOrWhiteSpace(selected.Group) ? string.Empty : " / " + selected.Group;
                selectedBetSummaryLabel.text = "已选 · " + selected.Label + group;
            }

            var groups = options.Select(o => o.Group).Distinct().ToList();
            if (!displayedBetGroups.TryGetValue(page, out string activeGroup) || !groups.Contains(activeGroup))
                activeGroup = selected?.Group ?? groups[0];

            if (betGroupPicker != null)
            {
                betGroupPicker.SetEnabled(!controller.IsRevealing);
                betGroupPicker.SetValueWithoutNotify(activeGroup);
            }

            var shown = options.Where(o => o.Group == activeGroup).ToArray();
            if (mountedBetGroup != activeGroup && betOptionsListHost != null)
            {
                mountedBetGroup = activeGroup;
                betOptionsListHost.Clear();
                betOptionButtons.Clear();
                betScroll = null;

                var list = Box("bet-grid");
                bool layoutAsNumbers = shown.All(o => o.Number.HasValue);
                foreach (BetChoice opt in shown)
                {
                    Button btn = layoutAsNumbers ? NumberButton(opt) : BetButton(opt, out Label rateLabel);
                    Label rate = layoutAsNumbers ? null : btn.Q<Label>(className: "bet-rate");
                    betOptionButtons[opt.Key] = (btn, rate, layoutAsNumbers);
                    list.Add(btn);
                }

                if (shown.Length > 15)
                {
                    var scroller = new ScrollView(ScrollViewMode.Vertical);
                    scroller.AddToClassList("bet-scroll");
                    scroller.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                    scroller.verticalScrollerVisibility = ScrollerVisibility.Auto;
                    scroller.Add(list);
                    betOptionsListHost.Add(scroller);
                    betScroll = scroller;
                }
                else
                {
                    betOptionsListHost.Add(list);
                }
            }

            foreach (BetChoice opt in shown)
            {
                if (!betOptionButtons.TryGetValue(opt.Key, out var entry))
                    continue;
                entry.Btn.SetEnabled(!controller.IsRevealing);
                entry.Btn.tooltip = opt.Odds;
                entry.Btn.EnableInClassList("choice-recommended", IsRecommended(opt.Key));
                if (entry.IsNumber)
                    entry.Btn.EnableInClassList("number-selected", opt.Selected);
                else
                {
                    entry.Btn.EnableInClassList("choice-selected", opt.Selected);
                    if (entry.RateLabel != null)
                    {
                        bool showRate = controller.ShowOdds && !string.IsNullOrWhiteSpace(opt.Detail);
                        entry.RateLabel.style.display = showRate ? DisplayStyle.Flex : DisplayStyle.None;
                        if (showRate)
                            entry.RateLabel.text = opt.Detail;
                    }
                }
            }

            UpdateOddsBox(selected?.Odds != null ? (selected.Label + " · " + selected.Odds).Split('\n') : null);
        }

        private BetChoice BaccaratOption(BaccaratBet bet, string payout)
        {
            string key = bet.ToString();
            return new BetChoice(CardStrategy.BaccaratOptionLabel(bet), payout, string.Empty, key,
                controller.SelectedBet == key, () => controller.SelectBet(key),
                odds: controller.ShowOdds ? "按当前牌靴 · " + controller.GetBaccaratOdds(bet).Describe() : null);
        }

        private static string AdditionalOdds(CasinoPage page, TableOption option) => page switch
        {
            CasinoPage.Craps => TableOdds.ForCraps(option).Describe(),
            CasinoPage.FanTan => TableOdds.ForFanTan(option).Describe(),
            CasinoPage.CasinoWar when option.Id != "Tie" =>
                $"首轮同点 {BetOdds.Percent(TableOdds.WarFirstTie)}，可再战或退半注。以下为同点都再战的全局概率。\n" +
                TableOdds.WarBet(option.Id).Describe(),
            CasinoPage.CasinoWar => TableOdds.WarBet(option.Id).Describe(),
            CasinoPage.StudPoker => "庄家低于 A-K 时原注净赢 1 倍、退加注。合格时比牌，输亏 3 倍原注，平退注。获胜时原注净赔 1:1，加注净赔如下。\n" +
                StudHand.RaisePaytable,
            _ => null
        };

        private Button BetButton(BetChoice option, out Label rateLabel)
        {
            var button = Btn(string.Empty, option.Select, "bet-choice", "bet-" + option.Key.ToLowerInvariant());
            button.Add(Txt(option.Label, "bet-name"));
            rateLabel = Txt(option.Detail ?? string.Empty, "bet-rate");
            button.Add(rateLabel);
            return button;
        }

        private Button NumberButton(BetChoice option)
        {
            int number = option.Number.Value;
            var cell = Btn(option.Label, option.Select, "number", "roulette-number-" + number);
            cell.EnableInClassList("number-red", CasinoRules.IsRouletteRed(number));
            cell.EnableInClassList("number-zero", number == 0);
            return cell;
        }

        private sealed class BetChoice
        {
            public string Label { get; }
            public string Detail { get; }
            public string Group { get; }
            public string Key { get; }
            public bool Selected { get; }
            public Action Select { get; }
            public int? Number { get; }
            public string Odds { get; }

            public BetChoice(string label, string detail, string group, string key, bool selected, Action select, int? number = null,
                string odds = null)
            {
                Label = label;
                Detail = detail;
                Group = group;
                Key = key;
                Selected = selected;
                Select = select;
                Number = number;
                Odds = odds;
            }
        }

        private static VisualElement Heading(string title, string subtitle, string english)
        {
            var heading = Box("page-heading");
            heading.Add(Txt(english, "eyebrow"));
            heading.Add(Txt(title, "page-title"));
            heading.Add(Txt(subtitle, "page-subtitle"));
            return heading;
        }

        private static VisualElement Box(string classes)
        {
            var item = new VisualElement();
            Classes(item, classes);
            return item;
        }

        private static Label Txt(string text, string classes)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            Classes(label, classes);
            return label;
        }

        private static Button Btn(string text, Action action, string classes, string name = null)
        {
            var button = new Button(action) { text = text };
            if (name != null)
                button.name = name;
            Classes(button, classes);
            return button;
        }

        private static void Classes(VisualElement element, string classes)
        {
            foreach (string className in classes.Split(' '))
                if (!string.IsNullOrWhiteSpace(className))
                    element.AddToClassList(className);
        }

        private static TableInfo FindTable(CasinoPage page) =>
            Tables[Array.FindIndex(Tables, table => table.Page == page)];

        private static CasinoPage PageFor(GameKind game) => game switch
        {
            GameKind.Baccarat => CasinoPage.Baccarat,
            GameKind.Blackjack => CasinoPage.Blackjack,
            GameKind.SicBo => CasinoPage.SicBo,
            GameKind.Roulette => CasinoPage.Roulette,
            GameKind.Craps => CasinoPage.Craps,
            GameKind.StudPoker => CasinoPage.StudPoker,
            GameKind.FanTan => CasinoPage.FanTan,
            GameKind.CasinoWar => CasinoPage.CasinoWar,
            GameKind.Slots => CasinoPage.Slots,
            GameKind.Holdem => CasinoPage.Holdem,
            _ => throw new ArgumentOutOfRangeException(nameof(game))
        };

        private static GameKind GameFor(CasinoPage page) => page switch
        {
            CasinoPage.Craps => GameKind.Craps,
            CasinoPage.StudPoker => GameKind.StudPoker,
            CasinoPage.FanTan => GameKind.FanTan,
            CasinoPage.CasinoWar => GameKind.CasinoWar,
            _ => throw new ArgumentOutOfRangeException(nameof(page))
        };

        private static void ApplyStageThemeClass(VisualElement stage)
        {
            if (stage == null)
                return;
            string active = CasinoTableThemeStyle.ActiveThemeId;
            stage.EnableInClassList("theme-table-green-felt", active == "table-green-felt");
            stage.EnableInClassList("theme-table-jade-teahouse", active == "table-jade-teahouse");
            stage.EnableInClassList("theme-table-golden-banquet", active == "table-golden-banquet");
            stage.EnableInClassList("theme-table-glass-ocean", active == "table-glass-ocean");
            stage.EnableInClassList("theme-table-obsidian-vip", active == "table-obsidian-vip");
        }

        private static string CoinAmount(decimal amount) => Amount(amount) + " QM 币";
        private static string JincanAmount(long amount) => Amount(amount) + " 金灿";
        private static string Amount(decimal amount) => amount.ToString("#,0.##", CultureInfo.InvariantCulture);
        private static string Signed(decimal amount) => amount > 0 ? "+" + Amount(amount) : Amount(amount);
        private static string ProfitColor(decimal amount) => amount > 0 ? "positive" : amount < 0 ? "negative" : null;

        private static Texture2D MakeHeroShade()
        {
            const int width = 64;
            var texture = new Texture2D(width, 2, TextureFormat.RGBA32, false)
            {
                name = "Lobby photo shade",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * 2];
            for (int x = 0; x < width; x++)
            {
                float progress = Mathf.InverseLerp(13, 51, x);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Lerp(250, 20, Mathf.SmoothStep(0, 1, progress)));
                var shade = new Color32(5, 20, 17, alpha);
                pixels[x] = shade;
                pixels[x + width] = shade;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D MakeWheel()
        {
            const int size = 300;
            const float midpoint = (size - 1) * 0.5f;
            const float interval = Mathf.PI * 2 / 37;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "European roulette wheel",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            var gold = new Color32(206, 158, 81, 255);
            var darkGold = new Color32(95, 68, 35, 255);
            var dark = new Color32(20, 33, 30, 255);
            var red = new Color32(139, 37, 45, 255);
            var green = new Color32(48, 112, 68, 255);
            var clear = new Color32(0, 0, 0, 0);
            var pockets = new Color32[WheelOrder.Length];
            for (int i = 0; i < pockets.Length; i++)
                pockets[i] = i == 0 ? green : CasinoRules.IsRouletteRed(WheelOrder[i]) ? red : dark;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - midpoint) / midpoint;
                    float dy = (y - midpoint) / midpoint;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float turn = Mathf.Atan2(dx, dy) / interval + pockets.Length;
                    int nearest = Mathf.RoundToInt(turn);
                    float fromCenter = Mathf.Abs(turn - nearest);
                    var color = pockets[nearest % pockets.Length];
                    if (radius > 0.995f)
                        color = clear;
                    else if (radius > 0.965f || (radius > 0.865f && radius < 0.879f) || (radius < 0.635f && radius > 0.61f))
                        color = gold;
                    else if (radius > 0.88f || (radius < 0.61f && radius > 0.565f))
                        color = darkGold;
                    else if (radius < 0.565f)
                        color = dark;
                    else if (fromCenter > 0.46f)
                        color = darkGold;

                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
