using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Casino
{
    public sealed partial class CasinoView
    {
        private readonly Dictionary<CasinoTable, Label> floorStatuses = new Dictionary<CasinoTable, Label>();
        private readonly Dictionary<CasinoPatron, Label> patronLocations = new Dictionary<CasinoPatron, Label>();
        private VisualElement floorScene;
        private Label floorSeatStatus;
        private Button floorJoin;
        private Button floorCancel;
        private int observedRevision;
        private VisualElement announcement;
        private Label announcementText;
        private Label tableClock;

        private void BuildFloor(VisualElement page)
        {
            CasinoTable selected = controller.ObservedTable;
            page.Add(Heading("赌场现场", $"{controller.Floor.Tables.Count} 张桌与机器 · {controller.Floor.Patrons.Count} 名赌客", "CASINO FLOOR"));

            var games = Box("floor-tabs");
            foreach (var group in controller.Floor.Tables.GroupBy(table => table.Game))
            {
                GameKind kind = group.Key;
                var filter = Btn(CasinoFloor.GameName(kind), () =>
                {
                    CasinoTable target = controller.Floor.Tables.Where(table => table.Game == kind)
                        .OrderByDescending(table => table.Stakes == null || table.Stakes.Admits(controller.Balance + table.UnclaimedProfit))
                        .ThenByDescending(table => table.IsBusy).ThenByDescending(table => table.Guests.Count).First();
                    controller.ObserveTable(target);
                }, "floor-tab", "floor-game-" + kind.ToString().ToLowerInvariant());
                filter.EnableInClassList("choice-selected", kind == selected.Game);
                games.Add(filter);
            }
            page.Add(games);

            var layout = Box("floor-layout");
            var rooms = Box("floor-rooms");
            rooms.Add(Txt(CasinoFloor.GameName(selected.Game), "play-title"));
            var roomList = new ScrollView(ScrollViewMode.Vertical);
            roomList.AddToClassList("floor-rooms-scroll");
            roomList.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            floorStatuses.Clear();
            foreach (CasinoTable table in controller.Floor.Tables.Where(table => table.Game == selected.Game))
            {
                var card = Btn(string.Empty, () => controller.ObserveTable(table), "floor-room", "floor-table-" + table.Id);
                card.EnableInClassList("choice-selected", table == selected);
                card.Add(Txt(table.Name, "floor-room-name"));
                if (table.Stakes != null)
                    card.Add(Txt($"入场余额 {table.Stakes.Range} QM · 盲注 {table.Stakes.SmallBlind:N0}/{table.Stakes.BigBlind:N0}", "floor-muted"));
                var status = Txt(string.Empty, "floor-muted");
                card.Add(status);
                floorStatuses.Add(table, status);
                roomList.Add(card);
            }
            rooms.Add(roomList);
            layout.Add(rooms);

            var watch = Box("floor-watch");
            var title = Box("floor-watch-top");
            title.Add(Txt(selected.Name, "play-title"));
            if (selected.Stakes != null)
            {
                title.Add(Txt($"入场余额 {selected.Stakes.Range} QM 币 · 以全部余额游玩", "floor-muted"));
            }
            else
            {
                title.Add(Txt($"最低 {selected.Minimum:N0} QM 币 · {selected.Capacity} 席", "floor-muted"));
            }
            floorSeatStatus = Txt(string.Empty, "floor-seat-status");
            title.Add(floorSeatStatus);
            var actions = Box("floor-actions");
            floorJoin = Btn("进入牌桌", controller.JoinObservedTable, "button-primary", "floor-join");
            actions.Add(floorJoin);
            floorCancel = Btn("取消预约", controller.CancelReservation, "button-secondary", "floor-cancel");
            actions.Add(floorCancel);
            title.Add(actions);
            watch.Add(title);
            floorScene = Box("floor-scene");
            watch.Add(floorScene);
            layout.Add(watch);
            page.Add(layout);

            page.Add(Txt("场内赌客", "section-title floor-guests-title"));
            var roster = Box("floor-guests");
            patronLocations.Clear();
            if (controller.Floor.Patrons.Count == 0)
            {
                roster.Add(Txt("当前场内无常驻赌客", "floor-muted"));
            }
            foreach (CasinoPatron guest in controller.Floor.Patrons)
            {
                var card = Box("floor-guest");
                card.Add(Avatar(guest.Number.ToString("00")));
                var copy = Box("floor-guest-copy");
                copy.Add(Txt(guest.Name, "floor-guest-name"));
                var location = Txt(string.Empty, "floor-muted");
                copy.Add(location);
                card.Add(copy);
                roster.Add(card);
                patronLocations.Add(guest, location);
            }
            page.Add(roster);
            observedRevision = -1;
            UpdateFloor();
        }

        private void UpdateFloor()
        {
            if (lastPage != CasinoPage.Floor || floorScene == null)
                return;
            CasinoTable table = controller.ObservedTable;
            foreach (var item in floorStatuses)
                item.Value.text = $"{item.Key.Status} · {item.Key.Guests.Count}/{item.Key.Capacity} 名赌客";
            foreach (var item in patronLocations)
                item.Value.text = PatronPlace(item.Key);

            bool booked = controller.RequestedTable == table;
            floorJoin.SetEnabled(!booked && controller.CanQueueSeat);
            floorCancel.style.display = controller.RequestedTable != null ? DisplayStyle.Flex : DisplayStyle.None;
            floorSeatStatus.text = booked ? "本局结束后自动进入" :
                table.UnclaimedProfit > 0 ? $"待领赢款 {CoinAmount(table.UnclaimedProfit)}" :
                !controller.CanQueueSeat ? (table.Stakes != null
                    ? $"请等上一手结算，或确认余额在 {table.Stakes.Range} QM 之间"
                    : "请等上一手结算") :
                table.Status + " · 可以旁观";

            if (observedRevision == table.Revision)
                return;
            observedRevision = table.Revision;
            floorScene.Clear();
            BuildTableScene(floorScene, table);
        }

        private void UpdateLive()
        {
            UpdateFloor();
            UpdateTableClock();
            if (lastPage == CasinoPage.Focus)
                UpdateFocus();
        }

        private void UpdateTableClock()
        {
            if (tableClock == null)
                return;
            CasinoTable table = controller.SeatedTable;
            double now = controller.FloorTime;
            string Seconds(double deadline) => $"{Math.Max(0, Math.Ceiling(deadline - now)):N0} 秒";
            if (table.IsCommunal)
            {
                tableClock.text = table.BettingOpen ? "下注截止还剩 " + Seconds(table.BettingClosesAt) :
                    table.IsBusy ? "已停止下注 · 等待本局结果" : "下一局下注即将开放";
            }
            else if (table.Poker != null)
            {
                tableClock.text = table.Poker.InProgress ?
                    table.Poker.Round.Turn == 0 ? "你的行动时间还剩 " + Seconds(table.Poker.PlayerDeadline) : "牌局进行中" :
                    controller.AwaitingNextPokerHand ? "本局已结算 · 请选择是否开始下一手" :
                    $"正在组桌 · {table.Guests.Count + 1}/5 人";
            }
            else
            {
                tableClock.text = controller.HasPendingRound ? "下一次掷骰还有 " + Seconds(controller.SoloActionAt) : string.Empty;
            }
        }

        private void BuildUnclaimed(VisualElement body)
        {
            CasinoTable[] winnings = controller.Floor.Tables.Where(table => table.UnclaimedProfit > 0).ToArray();
            if (winnings.Length == 0)
                return;
            var panel = Box("focus-summary");
            panel.Add(Txt($"待领赢款 · {CoinAmount(winnings.Sum(table => table.UnclaimedProfit))}", "play-title"));
            foreach (CasinoTable table in winnings)
                panel.Add(Btn($"{table.Name}  ·  {CoinAmount(table.UnclaimedProfit)}  ›",
                    () => controller.ObserveTable(table), "floor-tab"));
            body.Add(panel);
        }

        private static VisualElement Avatar(string text)
        {
            var avatar = Box("patron-avatar");
            avatar.Add(Txt(text, "patron-number"));
            return avatar;
        }

        private void BuildTableScene(VisualElement scene, CasinoTable table)
        {
            var seats = Box("floor-seats");
            HoldemRound poker = table.Poker?.Round;
            if (poker != null && (table.IsBusy || table.Guests.Count > 0))
            {
                for (int index = 0; index < poker.Seats.Count; index++)
                {
                    HoldemRound.Seat seat = poker.Seats[index];
                    CasinoPatron guest = table.Guests.FirstOrDefault(candidate => candidate.Name == seat.Name);
                    var tile = Box("floor-seat");
                    tile.EnableInClassList("choice-selected", poker.Turn == index);
                    tile.Add(Avatar(guest?.Number.ToString("00") ?? (seat.Name == "你" ? "你" : "–")));
                    tile.Add(Txt(seat.Name, "floor-guest-name"));
                    tile.Add(Txt(HoldemSeatStatus(poker, index), "floor-muted"));
                    tile.Add(Txt(PokerAmount(seat.Chips), "floor-muted"));
                    if (!seat.Folded)
                    {
                        var cards = Box("poker-cards floor-hand");
                        foreach (Card hole in seat.Hole)
                            cards.Add(poker.Showdown ? FaceCard(hole) : BackCard());
                        tile.Add(cards);
                    }
                    seats.Add(tile);
                }
            }
            else
            {
                foreach (CasinoPatron guest in table.Guests)
                {
                    var tile = Box("floor-seat");
                    tile.Add(Avatar(guest.Number.ToString("00")));
                    tile.Add(Txt(guest.Name, "floor-guest-name"));
                    tile.Add(Txt(table.Stakes == null ? "在座" : PokerAmount(guest.PokerChips), "floor-muted"));
                    seats.Add(tile);
                }
            }
            if (seats.childCount > 0)
                scene.Add(seats);

            if (poker != null)
            {
                scene.Add(Txt($"{HoldemTable.StreetName(poker.Street)} · 底池 {PokerAmount(poker.Pot)}", "floor-focus-text"));
                scene.Add(WatchCards(poker.Board, 5));
            }
            else
            {
                switch (table.PublicRound)
                {
                    case BaccaratRound baccarat:
                        var hands = Box("hands");
                        hands.Add(BuildHand("闲", baccarat.PlayerCards, baccarat.PlayerScore, 0, baccarat.Winner == BaccaratBet.Player));
                        hands.Add(BuildHand("庄", baccarat.BankerCards, baccarat.BankerScore, 0, baccarat.Winner == BaccaratBet.Banker));
                        scene.Add(hands);
                        break;
                    case BlackjackRound blackjack:
                        scene.Add(Txt(blackjack.IsFinished ? "庄家摊牌" : "庄家明牌", "floor-focus-text"));
                        scene.Add(WatchCards(blackjack.DealerCards, 2));
                        break;
                    case SicBoRound dice:
                        var group = Box("dice-row");
                        foreach (int face in dice.Dice)
                            group.Add(BuildDie(face));
                        scene.Add(group);
                        break;
                    case RouletteRound wheel:
                        scene.Add(Txt($"落点 {wheel.Number} · {(wheel.Number == 0 ? "绿" : wheel.IsRed ? "红" : "黑")}", "floor-focus-text"));
                        break;
                    case SlotRound slot:
                        ShowSlots(scene, slot, null);
                        break;
                    case AdditionalRound extra:
                        if (extra.PlayerCards.Count > 0)
                            scene.Add(WatchCards(extra.PlayerCards, extra.PlayerCards.Count));
                        else
                            scene.Add(Txt(extra.Heading, "floor-focus-text"));
                        break;
                    default:
                        scene.Add(Txt(table.Guests.Count == 0 ? "暂时空桌" : "等待掷骰、发牌或开机", "floor-focus-text"));
                        break;
                }
            }

            if (table.History.Count == 0)
                return;
            var log = Box("floor-feed");
            log.Add(Txt("桌上动态", "strategy-title"));
            foreach (string line in table.History.Reverse())
                log.Add(Txt(line, "floor-log-line"));
            scene.Add(log);
        }

        private static VisualElement WatchCards(IReadOnlyList<Card> visible, int places)
        {
            var cards = Box("poker-cards floor-board");
            for (int index = 0; index < places; index++)
                cards.Add(index < visible.Count ? FaceCard(visible[index]) : Box("playing-card poker-empty-card"));
            return cards;
        }

        private VisualElement BuildAnnouncementBar()
        {
            // Keep the bar permanently mounted below the header so win notices never shift page layout.
            announcement = Box("win-ticker");
            announcement.name = "win-ticker";
            announcement.pickingMode = PickingMode.Ignore;
            announcementText = Txt(string.Empty, "win-ticker-text");
            announcementText.name = "win-ticker-text";
            announcementText.pickingMode = PickingMode.Ignore;
            announcement.Add(announcementText);
            ShowAnnouncement();
            return announcement;
        }

        private void ShowAnnouncement()
        {
            if (announcementText == null)
                return;
            WinNotice notice = controller.Floor.Notice;
            announcementText.text = notice == null
                ? string.Empty
                : $"{notice.Winner}  ·  {notice.Table}  ·  净赢 {CoinAmount(notice.Profit)}";
            announcement?.EnableInClassList("win-ticker-active", notice != null);
        }

        private string PatronPlace(CasinoPatron patron)
        {
            int place = controller.Floor.QueuePosition(patron);
            if (place > 0)
                return $"排队 · {CasinoFloor.GameName(patron.QueuedFor.Value)} 第 {place} 位";
            return patron.Table?.Name ?? "休息区";
        }
    }
}
