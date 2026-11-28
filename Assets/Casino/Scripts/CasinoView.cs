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
        private sealed class TableInfo
        {
            public readonly CasinoPage Page;
            public readonly string Title;
            public readonly string English;
            public readonly string Description;
            public readonly string Tip;
            public readonly string Symbol;

            public TableInfo(CasinoPage page, string title, string english, string description, string tip, string symbol = "♠")
            {
                Page = page;
                Title = title;
                English = english;
                Description = description;
                Tip = tip;
                Symbol = symbol;
            }
        }

        private static readonly TableInfo[] Tables =
        {
            new TableInfo(CasinoPage.Baccarat, "百家乐", "BACCARAT", "比较庄闲两手牌的点数", "两手点数各自只取个位，最接近 9 的一方获胜。"),
            new TableInfo(CasinoPage.Blackjack, "二十一点", "BLACKJACK", "在不爆牌的前提下接近 21", "庄家 16 点及以下补牌，硬 17 或 18 至 21 点停牌。A＋6 是软 17，庄家仍须补牌。"),
            new TableInfo(CasinoPage.SicBo, "骰宝", "SIC BO", "猜三枚骰子的点数或全骰", "三个相同点数称为全骰。开出全骰时，押大和押小都输。"),
            new TableInfo(CasinoPage.Roulette, "单零轮盘", "EUROPEAN ROULETTE", "预测轮盘颜色、单双或号码", "轮盘有 37 个号码。红黑、单双等外注开出 0 时落败。", "◎"),
            new TableInfo(CasinoPage.Craps, "花旗骰", "CRAPS", "跟随射手掷骰，判断定点前后的结果", "首掷可能直接结算，也可能建立点数。之后掷到该点数或 7 可结束本轮。", "7"),
            new TableInfo(CasinoPage.StudPoker, "加勒比扑克", "CARIBBEAN STUD", "看手牌和庄家明牌，决定跟注或弃牌", "庄家至少要有 A、K 高牌才合格。继续比牌需额外押注。", "♣"),
            new TableInfo(CasinoPage.FanTan, "番摊", "FAN-TAN", "猜筹粒以四为组后剩几个", "每次移走四枚筹粒。最后剩下的 1、2、3 或 4 枚即是结果。", "四"),
            new TableInfo(CasinoPage.CasinoWar, "娱乐场之战", "CASINO WAR", "比一张牌，平手时选择续战或退让", "A 最高。押比牌遇平手时，需要在追加 QM 币与退让之间选择。", "A"),
            new TableInfo(CasinoPage.Slots, "经典老虎机", "THREE-REEL SLOTS", "三条机械转轴，中央单线派彩", "只凭中央一线结算，樱桃小奖从最左轴起算。", "7 · BAR · 7"),
            new TableInfo(CasinoPage.Holdem, "德州扑克", "TEXAS HOLD’EM", "五人无限注，自动组桌", "从两张底牌和五张公共牌中拼出最强五张牌组合。", "A ♠ K")
        };

        private static readonly int[] Wagers = { 50, 100, 250, 500 };
        private static readonly int[] WheelOrder =
        {
            0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8,
            23, 10, 5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26
        };
        private static readonly int[][] DiePips =
        {
            new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 },
            new[] { 0, 2, 6, 8 }, new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 }
        };

        private readonly VisualElement root;
        private readonly CasinoController controller;
        private readonly Texture2D heroArt;
        private readonly Texture2D covers;
        private readonly Texture2D heroShade;
        private Texture2D wheelArt;
        private ScrollView scroll;
        private CasinoPage lastPage;
        private string giftDraft = string.Empty;
        private bool confirmClearRecords;
        private readonly Dictionary<CasinoPage, string> displayedBetGroups = new Dictionary<CasinoPage, string>();
        private ScrollView betScroll;

        public CasinoView(VisualElement root, CasinoController controller)
        {
            this.root = root;
            this.controller = controller;
            heroArt = Resources.Load<Texture2D>("Art/Lobby");
            covers = Resources.Load<Texture2D>("Art/TableCovers");
            if (heroArt != null)
                heroShade = MakeHeroShade();

            var styles = Resources.Load<StyleSheet>("Casino");
            if (styles != null)
                root.styleSheets.Add(styles);
            root.AddToClassList("casino");
            controller.FloorChanged += UpdateLive;
            controller.AnnouncementChanged += ShowAnnouncement;
            root.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                root.EnableInClassList("narrow", evt.newRect.width < 1050);
                root.EnableInClassList("small", evt.newRect.width < 760);
            });
        }

        public void Render()
        {
            bool samePage = lastPage == controller.ActivePage;
            Vector2 offset = scroll != null && samePage ? scroll.scrollOffset : Vector2.zero;
            if (!samePage)
                confirmClearRecords = false;
            Vector2 betOffset = betScroll != null && samePage ? betScroll.scrollOffset : Vector2.zero;
            betScroll = null;
            tableClock = null;
            lastPage = controller.ActivePage;

            root.Clear();
            root.Add(BuildHeader());
            root.Add(BuildAnnouncementBar());
            scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("main-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            root.Add(scroll);

            var body = Box("page");
            scroll.Add(body);
            switch (lastPage)
            {
                case CasinoPage.Lobby:
                    BuildLobby(body);
                    break;
                case CasinoPage.Floor:
                    BuildFloor(body);
                    break;
                case CasinoPage.Focus:
                    BuildFocus(body);
                    break;
                case CasinoPage.Rules:
                    BuildRules(body);
                    break;
                case CasinoPage.Records:
                    BuildRecords(body);
                    break;
                case CasinoPage.Settings:
                    BuildSettings(body);
                    break;
                case CasinoPage.Store:
                    BuildStore(body);
                    break;
                default:
                    BuildTable(body, FindTable(lastPage));
                    break;
            }

            var footer = Box("footer");
            footer.Add(Txt("澳门雅局", "footer-brand"));
            footer.Add(Txt("QM 币 · 游戏内虚拟币", "footer-note"));
            body.Add(footer);
            if (offset != Vector2.zero)
            {
                var current = scroll;
                current.schedule.Execute(() => current.scrollOffset = offset);
            }

            if (betScroll != null && betOffset != Vector2.zero)
            {
                var currentBets = betScroll;
                currentBets.schedule.Execute(() => currentBets.scrollOffset = betOffset);
            }
        }

        private VisualElement BuildHeader()
        {
            var header = Box("header");
            var inner = Box("header-inner");
            header.Add(inner);

            var brand = Btn(string.Empty, () => controller.Navigate(CasinoPage.Lobby), "brand");
            brand.tooltip = "返回大厅";
            var seal = Box("brand-seal");
            seal.Add(Txt("M", "brand-mark"));
            var wordmark = Box("brand-wordmark");
            wordmark.Add(Txt("澳门雅局", "brand-name"));
            wordmark.Add(Txt("MACAU TABLE CLUB", "brand-caption"));
            brand.Add(seal);
            brand.Add(wordmark);
            inner.Add(brand);

            var nav = Box("main-nav");
            nav.Add(NavButton("大厅", CasinoPage.Lobby, "nav-lobby", Array.Exists(Tables, table => table.Page == lastPage)));
            nav.Add(NavButton("赌场", CasinoPage.Floor, "nav-floor"));
            nav.Add(NavButton("专注", CasinoPage.Focus, "nav-focus"));
            nav.Add(NavButton("玩法", CasinoPage.Rules, "nav-rules"));
            nav.Add(NavButton("商店", CasinoPage.Store, "nav-store"));
            nav.Add(NavButton("记录", CasinoPage.Records, "nav-records"));
            nav.Add(NavButton("设置", CasinoPage.Settings, "nav-settings"));
            inner.Add(nav);

            var wallet = Box("wallet");
            wallet.Add(Txt("◈", "wallet-icon"));
            var walletBody = Box("wallet-body");
            walletBody.Add(Txt("QM 币", "wallet-caption"));
            var amount = Txt(Amount(controller.Balance), "wallet-amount");
            amount.name = "chip-balance";
            walletBody.Add(amount);
            wallet.Add(walletBody);
            inner.Add(wallet);
            return header;
        }

        private Button NavButton(string text, CasinoPage page, string name, bool tableActive = false)
        {
            var button = Btn(text, () => controller.Navigate(page), "nav-button", name);
            button.EnableInClassList("selected", lastPage == page || tableActive);
            return button;
        }

        private void BuildLobby(VisualElement body)
        {
            var hero = Box("hero");
            if (heroArt != null)
            {
                hero.Add(Photo(heroArt, "hero-photo", ScaleMode.ScaleAndCrop));
                hero.Add(Photo(heroShade, "hero-photo", ScaleMode.StretchToFill));
            }

            hero.Add(Box("hero-frame"));
            var copy = Box("hero-content");
            var kicker = Box("hero-kicker");
            kicker.Add(Box("gold-line"));
            kicker.Add(Txt("MACAU TABLE CLUB", "eyebrow"));
            copy.Add(kicker);
            copy.Add(Txt("澳门桌游馆", "hero-title"));
            copy.Add(Txt("选择牌桌开始练习。每次启动获得 10,000 QM 币。", "hero-subtitle"));
            var actions = Box("floor-actions");
            actions.Add(Btn("进入赌场  ›", () => controller.Navigate(CasinoPage.Floor), "button-primary hero-button"));
            if (controller.CanResumeSession)
                actions.Add(Btn("继续上次记录", controller.ResumeSavedSession, "button-secondary hero-button", "resume-session"));
            copy.Add(actions);
            hero.Add(copy);
            body.Add(hero);
            BuildUnclaimed(body);
            body.Add(BuildGift());

            var section = Box("section-heading");
            section.Add(Txt("选择游戏", "section-title"));
            body.Add(section);

            var grid = Box("game-grid");
            for (int i = 0; i < Tables.Length; i++)
                grid.Add(BuildLobbyCard(Tables[i], i));
            body.Add(grid);
        }

        private Button BuildLobbyCard(TableInfo info, int index)
        {
            var card = Btn(string.Empty, () => controller.Navigate(info.Page), "game-card", "open-" + info.Page.ToString().ToLowerInvariant());
            card.EnableInClassList("grid-edge", index % 4 == 3);
            card.EnableInClassList("grid-edge-small", index % 2 == 1);
            var art = Box("game-art game-art-" + index % 4);
            art.pickingMode = PickingMode.Ignore;
            if (covers != null && index < 4)
            {
                var image = Photo(covers, "cover-photo", ScaleMode.ScaleAndCrop);
                image.uv = new Rect(index % 2 * 0.5f, (1 - index / 2) * 0.5f, 0.5f, 0.5f);
                art.Add(image);
            }
            else
            {
                var frame = Box("cover-frame");
                frame.EnableInClassList("cover-wide", info.Page == CasinoPage.Slots || info.Page == CasinoPage.Holdem);
                frame.pickingMode = PickingMode.Ignore;
                frame.Add(Txt(info.Symbol, "cover-symbol"));
                art.Add(frame);
            }
            card.Add(art);

            var content = Box("game-card-content");
            content.pickingMode = PickingMode.Ignore;
            var line = Box("game-card-title-row");
            line.pickingMode = PickingMode.Ignore;
            line.Add(Txt(info.Title, "game-card-title"));
            line.Add(Txt("›", "game-arrow"));
            content.Add(line);
            content.Add(Txt(info.English, "game-english"));
            content.Add(Txt(info.Description, "game-description"));
            content.Add(Txt(MinimumText(info.Page), "game-minimum"));
            card.Add(content);
            return card;
        }

        private VisualElement BuildGift()
        {
            var gift = Box("gift");
            var icon = Box("gift-icon");
            icon.Add(Txt("礼", "gift-icon-letter"));
            gift.Add(icon);

            var contents = Box("gift-copy");
            contents.Add(Txt("礼券兑换", "gift-title"));
            contents.Add(Txt("赠码 777 可重复兑换，每次领取 " + CoinAmount(controller.GiftCodeAmount) + "。", "gift-description"));
            if (!string.IsNullOrEmpty(controller.GiftFeedback))
            {
                var feedback = Txt(controller.GiftFeedback, "gift-feedback");
                feedback.name = "gift-code-feedback";
                contents.Add(feedback);
            }
            gift.Add(contents);

            var form = Box("gift-form");
            var input = new TextField { value = giftDraft, maxLength = 24 };
            input.name = "gift-code-input";
            input.tooltip = "输入赠码";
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
            body.Add(Heading(info.Title, controller.SeatedTable.Name + " · " + info.Description, info.English));
            if (controller.SeatedTable.IsCommunal || info.Page is CasinoPage.Holdem or CasinoPage.Craps)
            {
                tableClock = Txt(string.Empty, "table-clock");
                body.Add(tableClock);
                UpdateTableClock();
            }

            var layout = Box("table-layout");
            var stage = Box("table-stage");
            var stamp = Box("table-stage-top");
            stamp.Add(Txt("◈", "table-mark"));
            stamp.Add(Txt(info.English, "table-stamp"));
            stage.Add(stamp);

            switch (info.Page)
            {
                case CasinoPage.Baccarat:
                    ShowBaccarat(stage);
                    break;
                case CasinoPage.Blackjack:
                    ShowBlackjack(stage);
                    break;
                case CasinoPage.SicBo:
                    ShowSicBo(stage);
                    break;
                case CasinoPage.Roulette:
                    ShowRoulette(stage);
                    break;
                case CasinoPage.Slots:
                    ShowSlots(stage);
                    break;
                case CasinoPage.Holdem:
                    ShowHoldem(stage);
                    break;
                default:
                    ShowAdditional(stage, info.Page);
                    break;
            }

            stage.Add(BuildResult(info.Page));
            if (controller.ShowTips)
            {
                var hint = Box("table-tip");
                hint.Add(Txt(info.Tip, "table-tip-text"));
                hint.Add(Btn("完整玩法  ›", () => controller.Navigate(CasinoPage.Rules), "table-tip-link"));
                stage.Add(hint);
            }

            layout.Add(stage);
            layout.Add(BuildPlayPanel(info.Page));
            body.Add(layout);
        }

        private void ShowBaccarat(VisualElement stage)
        {
            var round = controller.SeatedTable.PublicRound as BaccaratRound;
            bool show = round != null && !controller.IsRevealing;
            var hands = Box("hands");
            hands.Add(BuildHand("闲家", show ? round.PlayerCards : null, show ? round.PlayerScore : (int?)null,
                0, show && round.Winner == BaccaratBet.Player));
            hands.Add(BuildHand("庄家", show ? round.BankerCards : null, show ? round.BankerScore : (int?)null,
                0, show && round.Winner == BaccaratBet.Banker));
            AnimateReveal(hands);
            stage.Add(hands);
        }

        private void ShowBlackjack(VisualElement stage)
        {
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

            AnimateReveal(hands);
            stage.Add(hands);
        }

        private void ShowAdditional(VisualElement stage, CasinoPage page)
        {
            var round = page == CasinoPage.FanTan ? controller.SeatedTable.PublicRound as AdditionalRound : controller.ExtraRound;
            bool show = round != null && !controller.IsRevealing;
            if (page == CasinoPage.StudPoker || page == CasinoPage.CasinoWar)
            {
                int openingCards = page == CasinoPage.StudPoker ? 5 : 1;
                var hands = Box("hands");
                hands.Add(BuildHand("玩家", show ? round.PlayerCards : Array.Empty<Card>(), null,
                    show ? 0 : openingCards, show && round.Result == null));
                hands.Add(BuildHand("庄家", show ? round.DealerCards : Array.Empty<Card>(), null,
                    show ? round.HiddenDealerCards : openingCards, false));
                AnimateReveal(hands);
                stage.Add(hands);
            }
            else if (page == CasinoPage.Craps)
            {
                var area = Box("dice-area");
                var dice = Box("dice-row");
                bool hasDice = show && round.LastDice.Count == 2;
                dice.Add(BuildDie(hasDice ? round.LastDice[0] : 0));
                dice.Add(BuildDie(hasDice ? round.LastDice[1] : 0));
                AnimateReveal(dice);
                area.Add(dice);
                stage.Add(area);
            }
            else
            {
                var area = Box("fantan-stage");
                var beads = Box("fantan-beads");
                int remainder = show ? round.FanTanRemainder : 0;
                for (int index = 0; index < 4; index++)
                {
                    var bead = Box("fantan-bead");
                    bead.EnableInClassList("active", index < remainder);
                    beads.Add(bead);
                }
                AnimateReveal(beads);
                area.Add(beads);
                area.Add(Txt(show ? "剩余筹粒" : "四枚一组", "dice-total"));
                stage.Add(area);
            }

            if (show)
            {
                var status = Box("additional-status");
                status.Add(Txt(round.Heading, "additional-heading"));
                status.Add(Txt(round.Description, "additional-description"));
                stage.Add(status);
            }
        }

        private VisualElement BuildHand(string name, IReadOnlyList<Card> cards, int? score, int hidden, bool highlight, string meta = null)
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
                foreach (var card in cards)
                    row.Add(FaceCard(card));
                for (int i = 0; i < hidden; i++)
                    row.Add(BackCard());
            }
            hand.Add(row);
            if (!string.IsNullOrEmpty(meta))
                hand.Add(Txt(meta, "hand-meta"));
            return hand;
        }

        private static VisualElement BackCard()
        {
            var card = Box("playing-card card-back");
            card.Add(Txt("M", "card-monogram"));
            return card;
        }

        private static VisualElement FaceCard(Card value)
        {
            var card = Box("playing-card card-front");
            card.EnableInClassList("card-red", value.IsRed);
            card.Add(Txt(value.RankText, "card-rank"));
            card.Add(Txt(value.SuitSymbol.ToString(), "card-suit"));
            return card;
        }

        private void ShowSicBo(VisualElement stage)
        {
            var round = controller.SeatedTable.PublicRound as SicBoRound;
            bool show = round != null && !controller.IsRevealing;
            var area = Box("dice-area");
            var row = Box("dice-row");
            for (int i = 0; i < 3; i++)
                row.Add(BuildDie(show ? round.Dice[i] : 0));

            AnimateReveal(row);
            area.Add(row);
            string total = "等待掷骰";
            if (show)
            {
                string size = round.IsTriple ? "全骰" : round.Total <= 10 ? "小" : "大";
                string parity = round.Total % 2 == 0 ? "双" : "单";
                total = round.Total + " 点 · " + size + " · " + parity;
            }
            area.Add(Txt(total, "dice-total"));
            stage.Add(area);
        }

        private static VisualElement BuildDie(int face)
        {
            var die = Box("die");
            die.EnableInClassList("die-placeholder", face == 0);
            for (int row = 0; row < 3; row++)
            {
                var dots = Box("pip-row");
                for (int col = 0; col < 3; col++)
                {
                    var pip = Box("pip");
                    pip.EnableInClassList("pip-visible", face > 0 && Array.IndexOf(DiePips[face - 1], row * 3 + col) >= 0);
                    dots.Add(pip);
                }
                die.Add(dots);
            }
            return die;
        }

        private void ShowRoulette(VisualElement stage)
        {
            var round = controller.SeatedTable.PublicRound as RouletteRound;
            bool show = round != null && !controller.IsRevealing;
            var area = Box("wheel-area");
            var wheel = Box("roulette-wheel");
            if (wheelArt == null)
                wheelArt = MakeWheel();
            var wheelImage = Photo(wheelArt, "wheel-art", ScaleMode.ScaleToFit);
            AnimateReveal(wheelImage, spin: true);
            wheel.Add(wheelImage);

            if (show)
            {
                float angle = Array.IndexOf(WheelOrder, round.Number) * Mathf.PI * 2f / WheelOrder.Length;
                var marker = Box("wheel-marker");
                marker.style.left = Length.Percent(50 + Mathf.Sin(angle) * 37);
                marker.style.top = Length.Percent(50 - Mathf.Cos(angle) * 37);
                wheel.Add(marker);
            }

            var center = Txt(show ? round.Number.ToString(CultureInfo.InvariantCulture) : "—", "wheel-center");
            center.EnableInClassList("wheel-zero", show && round.Number == 0);
            center.EnableInClassList("wheel-red", show && round.IsRed);
            wheel.Add(center);
            area.Add(wheel);

            string description = "0–36 · 单零";
            if (show)
                description = round.Number == 0 ? "绿色 · 零" : (round.IsRed ? "红色" : "黑色") +
                    " · " + (round.Number % 2 == 0 ? "双数" : "单数");

            area.Add(Txt(description, "wheel-caption"));
            stage.Add(area);
        }

        private void AnimateReveal(VisualElement element, bool spin = false)
        {
            if (!controller.IsRevealing)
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

        private VisualElement BuildResult(CasinoPage page)
        {
            var box = Box("round-result");
            RoundResult result = CurrentResult(page);
            if (controller.IsRevealing)
            {
                box.AddToClassList("round-pending");
                string text = string.IsNullOrEmpty(controller.TableFeedback) ? "正在揭晓结果…" : controller.TableFeedback;
                box.Add(Txt(text, "result-main"));
            }
            else if (result != null)
            {
                box.EnableInClassList("round-win", result.Outcome == RoundOutcome.Win);
                box.EnableInClassList("round-loss", result.Outcome == RoundOutcome.Loss);
                string outcome = page == CasinoPage.Holdem && controller.Poker.Round.Seats[0].Folded ? "本局弃牌" :
                    result.Outcome == RoundOutcome.Win ? "本局获胜" :
                    result.Outcome == RoundOutcome.Loss ? "本局落败" : "本局和局";
                box.Add(Txt(outcome, "result-main"));
                box.Add(Txt(Signed(result.Profit) + " QM 币", "result-net"));
            }
            else
            {
                bool choosing = controller.HasPendingRound && controller.PendingPage == page;
                box.Add(Txt(choosing ? "请选择下一步" :
                    page == CasinoPage.Holdem ? "等候五人组桌" : "请选择下注金额和玩法", "result-main"));
            }
            return box;
        }

        private RoundResult CurrentResult(CasinoPage page)
        {
            if (controller.SeatedTable.IsCommunal)
                return controller.SharedPlayerResult;
            switch (page)
            {
                case CasinoPage.Blackjack:
                    return controller.Blackjack?.Result;
                case CasinoPage.Slots:
                    return controller.Slots?.Result;
                case CasinoPage.Holdem:
                    return controller.PlayerPokerRound?.Result;
                default:
                    return controller.ExtraRound?.Result;
            }
        }

        private VisualElement BuildPlayPanel(CasinoPage page)
        {
            var panel = Box("play-panel");
            panel.Add(Txt("本局操作", "play-title"));

            if (!string.IsNullOrEmpty(controller.TableFeedback) && !controller.IsRevealing)
                panel.Add(Txt(controller.TableFeedback, "table-feedback"));

            if (page == CasinoPage.Holdem)
            {
                BuildHoldemControls(panel);
                return panel;
            }

            if (controller.HasPendingRound)
            {
                AddAdvice(panel);
                if (page == CasinoPage.Blackjack)
                {
                    AddBlackjackActions(panel);
                    if (controller.ShowOdds && !controller.IsRevealing)
                        AddOddsPanel(panel, controller.BlackjackOddsText());
                }
                else
                {
                    AddExtraActions(panel);
                    if (controller.ShowOdds && !controller.IsRevealing)
                    {
                        var round = controller.ExtraRound;
                        AddOddsPanel(panel, round.Actions.Select(action => action.Label + " · " + round.ActionOdds(action.Id)));
                    }
                }
                return panel;
            }

            int minimum = controller.MinimumWager;
            panel.Add(Txt("下注金额 · " + MinimumText(page), "control-label"));
            var chips = Box("chip-grid");
            panel.Add(chips);

            const string action = "确认下注";
            TextField amount = PositiveIntegerField("wager-custom", controller.SelectedWager);
            amount.SetEnabled(controller.CanPlay);
            var play = Btn(string.Empty, null, "button-primary table-action", "table-play");
            var presets = new Dictionary<int, Button>();
            foreach (int wager in new[] { minimum }.Concat(Wagers.Where(value => value > minimum)))
            {
                var chip = Btn(wager.ToString(CultureInfo.InvariantCulture), () =>
                {
                    controller.SelectWager(wager);
                    RefreshWager();
                }, "chip", "wager-" + wager);
                chip.SetEnabled(controller.CanPlay && wager <= controller.Balance);
                presets.Add(wager, chip);
                chips.Add(chip);
            }

            void RefreshWager()
            {
                int wager = controller.SelectedWager;
                amount.SetValueWithoutNotify(wager.ToString(CultureInfo.InvariantCulture));
                play.text = action + "  ·  " + CoinAmount(wager);
                play.SetEnabled(controller.CanPlay);
                foreach (var preset in presets)
                    preset.Value.EnableInClassList("choice-selected", preset.Key == wager);
            }

            void CommitWager()
            {
                if (controller.ActivePage != page || !controller.CanPlay)
                    return;
                if (decimal.TryParse(amount.value, NumberStyles.None, CultureInfo.InvariantCulture, out decimal requested))
                    controller.SelectWager(requested);
                RefreshWager();
            }

            RefreshWager();
            play.clicked += () =>
            {
                CommitWager();
                controller.Play();
            };
            BindAmountCommit(amount, CommitWager);
            panel.Add(amount);
            AddAdvice(panel);
            AddBets(panel, page);
            panel.Add(play);

            if (!controller.IsRevealing && controller.Balance < minimum)
                panel.Add(Txt("余额低于本桌最低注额，可在大厅兑换赠码。", "table-feedback"));

            if (controller.ShowOdds && page == CasinoPage.Blackjack && !controller.IsRevealing)
                AddOddsPanel(panel, controller.BlackjackOddsText());
            return panel;
        }

        private void AddAdvice(VisualElement panel)
        {
            if (controller.IsRevealing || string.IsNullOrWhiteSpace(controller.AdviceText))
                return;

            var box = Box("strategy");
            box.name = "table-advice";
            box.Add(Txt(controller.AdviceTitle, "strategy-title"));
            box.Add(Txt(controller.AdviceText, "strategy-choice"));
            string details = controller.AdviceDetails;
            if (!string.IsNullOrWhiteSpace(details))
            {
                foreach (string line in details.Split('\n'))
                    if (!string.IsNullOrWhiteSpace(line))
                        box.Add(Txt(line.Trim(), "strategy-detail"));
            }
            panel.Add(box);
        }

        private static void AddOddsPanel(VisualElement panel, IEnumerable<string> lines)
        {
            var box = Box("odds-panel");
            box.name = "table-odds-help";
            box.Add(Txt("赔率与概率", "strategy-title"));
            foreach (string line in lines)
                box.Add(Txt(line, "odds-line"));
            panel.Add(box);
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

        private bool IsRecommended(string key)
        {
            return string.Equals(controller.AdviceChoiceKey, key, StringComparison.OrdinalIgnoreCase);
        }

        private void AddBets(VisualElement panel, CasinoPage page)
        {
            switch (page)
            {
                case CasinoPage.Blackjack:
                case CasinoPage.Slots:
                    return;
                case CasinoPage.Baccarat:
                    AddGroupedBets(panel, page, new[]
                    {
                        BaccaratOption(BaccaratBet.Player, "1:1"),
                        BaccaratOption(BaccaratBet.Banker, "0.95:1"),
                        BaccaratOption(BaccaratBet.Tie, "8:1"),
                        BaccaratOption(BaccaratBet.PlayerPair, "11:1"),
                        BaccaratOption(BaccaratBet.BankerPair, "11:1")
                    });
                    break;
                case CasinoPage.SicBo:
                    AddGroupedBets(panel, page, CasinoRules.SicBoOptions.Select(option =>
                        new BetChoice(option.Label, option.Payout, CasinoRules.SicBoCategory(option.Kind), CasinoController.BetKey(option),
                            ReferenceEquals(option, controller.SicBoSelection), () => controller.SelectSicBo(option),
                            odds: controller.ShowOdds ? TableOdds.SicBoBetOdds(option).Describe() : null)).ToArray());
                    break;
                case CasinoPage.Roulette:
                    AddGroupedBets(panel, page, CasinoRules.RouletteOptions.Select(option =>
                        new BetChoice(option.Label, option.Payout, CasinoRules.RouletteCategory(option.Kind), CasinoController.BetKey(option),
                            ReferenceEquals(option, controller.RouletteSelection), () => controller.SelectRoulette(option),
                            option.Kind == RouletteBet.Straight ? option.Numbers[0] : (int?)null,
                            controller.ShowOdds ? TableOdds.RouletteBetOdds(option).Describe() : null)).ToArray());
                    break;
                default:
                    AddGroupedBets(panel, page, AdditionalCasinoRules.Options(GameFor(page)).Select(option =>
                        new BetChoice(option.Label, option.Detail, option.Group, option.Id,
                            option.Id == controller.ExtraSelection, () => controller.SelectExtra(option.Id),
                            odds: controller.ShowOdds ? AdditionalOdds(page, option) : null)).ToArray());
                    break;
            }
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

        private void AddGroupedBets(VisualElement panel, CasinoPage page, IReadOnlyList<BetChoice> options)
        {
            if (options.Count == 0)
                return;

            if (options.Count == 1)
            {
                panel.Add(Txt(options[0].Detail, "selected-bet"));
                if (controller.ShowOdds && options[0].Odds != null)
                    AddOddsPanel(panel, options[0].Odds.Split('\n'));
                return;
            }

            panel.Add(Txt("下注选项", "control-label"));
            var selected = options.FirstOrDefault(option => option.Selected);
            if (selected != null)
            {
                string group = string.IsNullOrWhiteSpace(selected.Group) ? string.Empty : " / " + selected.Group;
                panel.Add(Txt("已选 · " + selected.Label + group, "selected-bet"));
            }

            var groups = options.Select(option => option.Group).Distinct().ToList();
            if (!displayedBetGroups.TryGetValue(page, out string activeGroup) || !groups.Contains(activeGroup))
                activeGroup = selected?.Group ?? groups[0];

            if (groups.Count > 1)
            {
                var picker = new DropdownField(groups, groups.IndexOf(activeGroup));
                picker.name = "bet-group";
                picker.AddToClassList("bet-group");
                picker.tooltip = "展开并切换投注类别";
                picker.SetEnabled(!controller.IsRevealing);
                picker.RegisterValueChangedCallback(evt =>
                {
                    displayedBetGroups[page] = evt.newValue;
                    betScroll = null;
                    Render();
                });
                panel.Add(picker);
            }

            var shown = options.Where(option => option.Group == activeGroup).ToArray();
            var list = Box("bet-grid");
            bool layoutAsNumbers = shown.All(option => option.Number.HasValue);
            foreach (var option in shown)
                list.Add(layoutAsNumbers ? NumberButton(option) : BetButton(option));

            if (shown.Length > 15)
            {
                var scroller = new ScrollView(ScrollViewMode.Vertical);
                scroller.AddToClassList("bet-scroll");
                scroller.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                scroller.verticalScrollerVisibility = ScrollerVisibility.Auto;
                scroller.Add(list);
                panel.Add(scroller);
                betScroll = scroller;
            }
            else
            {
                panel.Add(list);
            }
            if (controller.ShowOdds && selected?.Odds != null)
                AddOddsPanel(panel, (selected.Label + " · " + selected.Odds).Split('\n'));
        }

        private Button BetButton(BetChoice option)
        {
            var button = Btn(string.Empty, option.Select, "bet-choice", "bet-" + option.Key.ToLowerInvariant());
            button.EnableInClassList("choice-selected", option.Selected);
            button.EnableInClassList("choice-recommended", IsRecommended(option.Key));
            button.SetEnabled(!controller.IsRevealing);
            button.Add(Txt(option.Label, "bet-name"));
            if (controller.ShowOdds && !string.IsNullOrWhiteSpace(option.Detail))
                button.Add(Txt(option.Detail, "bet-rate"));
            button.tooltip = option.Odds;
            return button;
        }

        private Button NumberButton(BetChoice option)
        {
            int number = option.Number.Value;
            var cell = Btn(option.Label, option.Select, "number", "roulette-number-" + number);
            cell.EnableInClassList("number-red", CasinoRules.IsRouletteRed(number));
            cell.EnableInClassList("number-zero", number == 0);
            cell.EnableInClassList("number-selected", option.Selected);
            cell.EnableInClassList("choice-recommended", IsRecommended(option.Key));
            cell.tooltip = option.Odds;
            cell.SetEnabled(!controller.IsRevealing);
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
                element.AddToClassList(className);
        }

        private static TableInfo FindTable(CasinoPage page)
        {
            return Tables[Array.FindIndex(Tables, table => table.Page == page)];
        }

        private static CasinoPage PageFor(GameKind game)
        {
            return game switch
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
        }

        private static GameKind GameFor(CasinoPage page)
        {
            return page switch
            {
                CasinoPage.Craps => GameKind.Craps,
                CasinoPage.StudPoker => GameKind.StudPoker,
                CasinoPage.FanTan => GameKind.FanTan,
                CasinoPage.CasinoWar => GameKind.CasinoWar,
                _ => throw new ArgumentOutOfRangeException(nameof(page))
            };
        }

        private static string CoinAmount(decimal amount)
        {
            return Amount(amount) + " QM 币";
        }

        private static string Amount(decimal amount)
        {
            return amount.ToString("#,0.##", CultureInfo.InvariantCulture);
        }

        private static string Signed(decimal amount)
        {
            return amount > 0 ? "+" + Amount(amount) : Amount(amount);
        }

        private static string ProfitColor(decimal amount)
        {
            return amount > 0 ? "positive" : amount < 0 ? "negative" : null;
        }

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















