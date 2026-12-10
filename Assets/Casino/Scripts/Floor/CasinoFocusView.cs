using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Casino
{
    // 「专注」 page: real-time player wealth standing, casino profit breakdown, per-game queues, and patron roster with personality tags.
    public sealed partial class CasinoView
    {
        internal static readonly string[] FocusSortLabels = { "利润率", "净盈亏", "资金", "救济次数" };
        private VisualElement focusWealthCard;
        private Label focusWealthRankBadge;
        private Label focusWealthTitle;
        private Label focusWealthDetail;
        private Label focusProfit;
        private Label focusBreakdown;
        private Label focusQueueHeader;
        private Label focusCount;
        private Label focusEmpty;
        private VisualElement focusRoster;
        private VisualElement focusPatronCard;
        private CasinoPatron inspectedPatron;
        private Label patronCardStatus;
        private Button patronJump;
        private VisualElement patronFocusReturn;
        private readonly CasinoPatron[] wealthPatrons = new CasinoPatron[5];
        private readonly Button[] wealthButtons = new Button[5];
        private int focusSort;
        private bool focusAscending;
        private readonly Dictionary<GameKind, (VisualElement Card, Label Seats, Label Queue)> focusQueueCards =
            new Dictionary<GameKind, (VisualElement, Label, Label)>();
        private readonly Dictionary<CasinoPatron, (VisualElement Row, Label Status, Label Funds, Label Performance, Label Activity)> focusRows =
            new Dictionary<CasinoPatron, (VisualElement, Label, Label, Label, Label)>();

        private void ResetFocusReferences()
        {
            ClosePatronCard(restoreFocus: false);
            Array.Clear(wealthPatrons, 0, wealthPatrons.Length);
            Array.Clear(wealthButtons, 0, wealthButtons.Length);
            focusWealthCard = null;
            focusWealthRankBadge = null;
            focusWealthTitle = null;
            focusWealthDetail = null;
            focusProfit = null;
            focusBreakdown = null;
            focusQueueHeader = null;
            focusCount = null;
            focusEmpty = null;
            focusRoster = null;
            focusQueueCards.Clear();
            focusRows.Clear();
        }

        private void BuildFocus(VisualElement page)
        {
            CasinoFloor floor = controller.Floor;
            page.Add(Heading("专注", $"{floor.Tables.Count} 张桌与机器 · 赌场容量 {floor.SeatCapacity} 席 · 在场赌客 {CasinoFloor.MinimumPatrons}–{floor.MaximumPatrons} 人可调", "CASINO FLOOR"));

            var topCards = Box("focus-top-cards");

            focusWealthCard = Box("focus-wealth-banner");
            focusWealthCard.name = "focus-wealth-rank";
            focusWealthRankBadge = Txt(string.Empty, "focus-wealth-badge");
            focusWealthRankBadge.name = "focus-wealth-badge";
            var wealthBody = Box("focus-wealth-body");
            wealthBody.Add(Txt("全场实时富豪榜 · 你的席位", "eyebrow"));
            focusWealthTitle = Txt(string.Empty, "focus-profit");
            focusWealthTitle.name = "focus-wealth-title";
            focusWealthDetail = Txt(string.Empty, "floor-muted");
            focusWealthDetail.name = "focus-wealth-detail";
            wealthBody.Add(focusWealthTitle);
            wealthBody.Add(focusWealthDetail);
            focusWealthCard.Add(focusWealthRankBadge);
            focusWealthCard.Add(wealthBody);
            var leaders = Box("focus-wealth-leaders");
            for (int i = 0; i < wealthButtons.Length; i++)
            {
                int index = i;
                Button entry = null;
                entry = Btn(string.Empty, () => OpenPatronCard(wealthPatrons[index], entry),
                    "button-secondary shell-truncate", "focus-wealth-patron-" + index);
                wealthButtons[i] = entry;
                leaders.Add(entry);
            }
            wealthBody.Add(leaders);
            topCards.Add(focusWealthCard);

            var summary = Box("focus-summary focus-house-card");
            summary.Add(Txt("俱乐部经营账本", "eyebrow"));
            focusProfit = Txt(string.Empty, "focus-profit");
            focusBreakdown = Txt(string.Empty, "floor-muted");
            summary.Add(focusProfit);
            summary.Add(focusBreakdown);
            topCards.Add(summary);

            page.Add(topCards);
            page.Add(new CasinoNetWorthChart(controller));

            var queueSection = Box("focus-queues");
            focusQueueHeader = Txt(string.Empty, "play-title");
            focusQueueHeader.name = "focus-queue-header";
            queueSection.Add(focusQueueHeader);
            var queueGrid = Box("focus-queue-grid");
            focusQueueCards.Clear();
            foreach (GameKind kind in Enum.GetValues(typeof(GameKind)))
            {
                var card = Box("focus-queue-card");
                card.name = "focus-queue-" + kind.ToString().ToLowerInvariant();
                string unit = kind == GameKind.Slots ? "台" : "桌";
                card.Add(Txt($"{CasinoFloor.GameName(kind)} · {floor.GameTableCount(kind)} {unit}", "floor-room-name"));
                var seats = Txt(string.Empty, "floor-muted");
                var waiting = Txt(string.Empty, "focus-queue-count");
                card.Add(seats);
                card.Add(waiting);
                queueGrid.Add(card);
                focusQueueCards.Add(kind, (card, seats, waiting));
            }
            queueSection.Add(queueGrid);
            page.Add(queueSection);

            var population = Box("floor-tabs focus-population");
            population.Add(Txt("在场赌客", "control-label"));
            population.Add(Btn("清空 0", () => SetPatronsTo(0), "floor-tab", "focus-patrons-zero"));
            foreach (int step in new[] { -50, -10, -1 })
                population.Add(Btn(step.ToString("+0;-0"), () => ChangePatrons(step), "floor-tab", "focus-patrons" + step.ToString("+0;-0")));
            focusCount = Txt(string.Empty, "focus-profit");
            focusCount.name = "focus-patron-count";
            population.Add(focusCount);
            foreach (int step in new[] { 1, 10, 50 })
                population.Add(Btn(step.ToString("+0;-0"), () => ChangePatrons(step), "floor-tab", "focus-patrons" + step.ToString("+0;-0")));
            population.Add(Btn("默认 " + CasinoFloor.DefaultPatrons, () => SetPatronsTo(CasinoFloor.DefaultPatrons), "floor-tab", "focus-patrons-default"));
            population.Add(Btn("上限 " + floor.MaximumPatrons, () => SetPatronsTo(floor.MaximumPatrons), "floor-tab", "focus-patrons-max"));
            page.Add(population);

            var sorts = Box("floor-tabs");
            sorts.Add(Txt("排序", "control-label"));
            var sortButtons = new List<Button>();
            foreach (string label in FocusSortLabels)
            {
                int sort = sortButtons.Count;
                var button = Btn(label, () =>
                {
                    focusSort = sort;
                    for (int index = 0; index < sortButtons.Count; index++)
                        sortButtons[index].EnableInClassList("choice-selected", index == sort);
                    UpdateFocus();
                }, "floor-tab", "focus-sort-" + sort);
                button.EnableInClassList("choice-selected", sort == focusSort);
                sortButtons.Add(button);
                sorts.Add(button);
            }
            Button descending = null;
            Button ascending = null;
            void Direction(bool up)
            {
                focusAscending = up;
                descending.EnableInClassList("choice-selected", !up);
                ascending.EnableInClassList("choice-selected", up);
                UpdateFocus();
            }
            descending = Btn("降序", () => Direction(false), "floor-tab", "focus-descending");
            ascending = Btn("升序", () => Direction(true), "floor-tab", "focus-ascending");
            descending.EnableInClassList("choice-selected", !focusAscending);
            ascending.EnableInClassList("choice-selected", focusAscending);
            sorts.Add(descending);
            sorts.Add(ascending);
            page.Add(sorts);

            page.Add(Txt("赌客名录", "play-title"));
            focusEmpty = Txt("当前场内无常驻赌客，可在上方调高在场人数。", "floor-muted");
            focusEmpty.name = "focus-empty";
            page.Add(focusEmpty);

            focusRoster = Box("focus-roster");
            focusRows.Clear();
            page.Add(focusRoster);
            UpdateFocus();
        }

        private void ChangePatrons(int step) => SetPatronsTo(controller.Floor.Patrons.Count + step);

        private void SetPatronsTo(int target)
        {
            controller.SetPatronCount(target);
            UpdateFocus();
        }

        internal static IEnumerable<CasinoPatron> SortPatrons(IEnumerable<CasinoPatron> patrons, int sort, bool ascending)
        {
            Func<CasinoPatron, decimal> key = sort switch
            {
                1 => patron => patron.Profit,
                2 => patron => patron.Funds,
                3 => patron => patron.ReliefClaims,
                _ => patron => patron.Return
            };
            var ordered = ascending ? patrons.OrderBy(key) : patrons.OrderByDescending(key);
            return ordered.ThenBy(patron => patron.Number);
        }

        private void UpdateFocus()
        {
            if (focusRoster == null)
                return;
            CasinoFloor floor = controller.Floor;
            WealthStanding standing = floor.ComputeWealthStanding(controller.Balance);
            var leaders = SortPatrons(floor.Patrons, 2, false).Take(wealthPatrons.Length).ToArray();
            for (int i = 0; i < wealthPatrons.Length; i++)
            {
                CasinoPatron patron = i < leaders.Length ? leaders[i] : null;
                wealthPatrons[i] = patron;
                wealthButtons[i].style.display = patron == null ? DisplayStyle.None : DisplayStyle.Flex;
                if (patron != null)
                    wealthButtons[i].text = $"{patron.Name} · {CoinAmount(patron.Funds)}";
            }
            RefreshPatronCard();

            if (focusWealthCard != null)
            {
                focusWealthCard.EnableInClassList("focus-wealth-crown", standing.IsFirstOverall);
                focusWealthRankBadge.text = $"#{standing.Rank}";
                string title = standing.SharesFirstPlace ? "并列榜首" : "全场首富";
                focusWealthTitle.text = standing.IsFirstOverall && standing.PatronCount > 0
                    ? $"第 {standing.Rank} 名 / 共 {standing.TotalParticipants} 人 · {title}  ·  余额 {CoinAmount(standing.PlayerFunds)}"
                    : $"第 {standing.Rank} 名 / 共 {standing.TotalParticipants} 人  ·  余额 {CoinAmount(standing.PlayerFunds)}";

                if (standing.PatronCount == 0)
                {
                    focusWealthDetail.text = "当前场内暂无常驻赌客，你独自位列榜首；可在下方调高在场人数同场竞逐。";
                }
                else if (standing.SharesFirstPlace)
                {
                    focusWealthDetail.text = $"与 {standing.TopPatron.Name} 并列第 1 名，已超越 {standing.SurpassedPatrons}/{standing.PatronCount} 名赌客。";
                }
                else if (standing.IsFirstOverall)
                {
                    focusWealthDetail.text = $"已超越全场全部 {standing.PatronCount} 名赌客！次席：{standing.TopPatron.Name}（{standing.TopPatron.PersonaLabel} · {CoinAmount(standing.TopPatron.Funds)}）";
                }
                else
                {
                    focusWealthDetail.text = $"已超越 {standing.SurpassedPatrons}/{standing.PatronCount} 名赌客  ·  距前一名 {standing.NextAheadPatron.Name}（{standing.NextAheadPatron.PersonaLabel}）差 {CoinAmount(standing.DeficitToNext)}\n" +
                                             $"当前全场首富：{standing.TopPatron.Name}（{standing.TopPatron.PersonaLabel} · {CoinAmount(standing.TopPatron.Funds)}）";
                }
            }

            focusProfit.text = $"赌场净利润 {Signed(floor.Profit)} QM 币";
            string games = string.Join("  ·  ", Enum.GetValues(typeof(GameKind)).Cast<GameKind>()
                .Where(game => game != GameKind.Holdem && floor.HouseProfit(game) != 0)
                .Select(game => $"{CasinoFloor.GameName(game)} {Signed(floor.HouseProfit(game))}"));
            focusBreakdown.text = $"庄家玩法 {Signed(floor.HouseGamesProfit)}  ·  德州抽水 {CoinAmount(floor.PokerRake)}\n" +
                (games.Length > 0 ? "庄家分项：" + games + "\n" : string.Empty) +
                $"救济金由系统另行发放，不计入赌场利润（已发 {CoinAmount(floor.ReliefIssued)}）";

            int totalQueued = 0;
            foreach (var entry in focusQueueCards)
            {
                GameKind kind = entry.Key;
                IReadOnlyList<CasinoPatron> queue = floor.QueueFor(kind);
                int count = queue.Count;
                totalQueued += count;
                entry.Value.Seats.text = $"在座 {floor.GameSeatedCount(kind)}/{floor.GameSeatCapacity(kind)} 席";
                entry.Value.Queue.text = count == 0
                    ? "排队 0 人"
                    : $"排队 {count} 人 · 队首 {queue[0].Name}";
                entry.Value.Card.EnableInClassList("focus-queue-active", count > 0);
            }
            if (focusQueueHeader != null)
                focusQueueHeader.text = $"各玩法排队情况 · 当前共 {totalQueued:N0} 人排队";

            focusCount.text = $"{floor.Patrons.Count} 人";
            if (focusEmpty != null)
                focusEmpty.style.display = floor.Patrons.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;

            foreach (CasinoPatron gone in focusRows.Keys.Where(patron => !floor.Patrons.Contains(patron)).ToArray())
            {
                focusRows[gone].Row.RemoveFromHierarchy();
                focusRows.Remove(gone);
            }
            int index = 0;
            foreach (CasinoPatron patron in SortPatrons(floor.Patrons, focusSort, focusAscending))
            {
                if (!focusRows.TryGetValue(patron, out var row))
                    focusRows[patron] = row = FocusRow(patron);
                if (index >= focusRoster.childCount || focusRoster[index] != row.Row)
                    focusRoster.Insert(index, row.Row);
                index++;
                bool playing = patron.Table?.IsPlaying(patron) == true;
                row.Status.text = floor.QueuePosition(patron) > 0 ? PatronPlace(patron) :
                    (playing ? "游戏中 · " : "观望 · ") + (patron.Table?.Name ?? "大厅");
                row.Funds.text = $"资金 {CoinAmount(patron.Funds)}";
                row.Performance.text = $"净盈亏 {Signed(patron.Profit)}\n利润率 {patron.Return:+0.0%;-0.0%;0.0%}";
                string favorite = patron.MostPlayed is GameKind kind
                    ? $"{CasinoFloor.GameName(kind)}（{patron.MostPlayedRounds:N0} 局）"
                    : "—";
                row.Activity.text = $"救济 {patron.ReliefClaims:N0} 次\n最常玩 {favorite}";
            }
        }

        private (VisualElement Row, Label Status, Label Funds, Label Performance, Label Activity) FocusRow(CasinoPatron patron)
        {
            Button row = null;
            row = Btn(string.Empty, () => OpenPatronCard(patron, row), "focus-row focus-patron-action", "focus-patron-" + patron.Number);
            var identity = Box("focus-cell");
            var nameLine = Box("patron-name-row");
            nameLine.Add(Txt(patron.Name, "floor-guest-name"));
            var personaBadge = Txt(patron.PersonaLabel, "patron-persona-tag");
            personaBadge.tooltip = patron.PersonaSummary;
            nameLine.Add(personaBadge);

            var status = Txt(string.Empty, "floor-muted");
            var funds = Txt(string.Empty, "focus-cell");
            var performance = Txt(string.Empty, "focus-cell");
            var activity = Txt(string.Empty, "focus-cell");
            identity.Add(nameLine);
            identity.Add(status);
            row.Add(identity);
            row.Add(funds);
            row.Add(performance);
            row.Add(activity);
            return (row, status, funds, performance, activity);
        }

        private void OpenPatronCard(CasinoPatron patron, VisualElement source)
        {
            if (patron == null || !controller.Floor.Patrons.Contains(patron))
                return;
            ClosePatronCard(restoreFocus: false);
            inspectedPatron = patron;
            patronFocusReturn = source;
            focusPatronCard = Box("casino global-overlay shell-confirmation");
            focusPatronCard.name = "focus-patron-status";
            var card = Box("shell-confirmation-panel");
            card.Add(Txt(patron.Name + " · " + patron.PersonaLabel, "play-title shell-truncate"));
            card.Add(Txt(patron.PersonaSummary, "party-wrap"));
            patronCardStatus = Txt(string.Empty, "party-wrap phase-modal-copy");
            card.Add(patronCardStatus);
            var actions = Box("shell-confirmation-actions phase-actions");
            var close = Btn("关闭", () => ClosePatronCard(), "button-secondary", "focus-patron-close");
            actions.Add(close);
            patronJump = Btn(string.Empty, JumpToPatron, "button-primary", "focus-patron-jump");
            actions.Add(patronJump);
            card.Add(actions);
            focusPatronCard.Add(card);
            focusPatronCard.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == focusPatronCard)
                    ClosePatronCard();
            });
            root.Add(focusPatronCard);
            RefreshPatronCard();
            close.Focus();
        }

        private void RefreshPatronCard()
        {
            if (inspectedPatron == null)
                return;
            bool present = controller.Floor.Patrons.Contains(inspectedPatron);
            CasinoTable table = present ? inspectedPatron.Table : null;
            patronCardStatus.text = present
                ? $"{PatronPlace(inspectedPatron)}\n净盈亏 {Signed(inspectedPatron.Profit)} · 利润率 {inspectedPatron.Return:+0.0%;-0.0%;0.0%}"
                : "这位赌客已离场。";
            patronJump.text = table == null ? "暂未入座" : CanJoinPatron(table) ? "一键前往同桌" : "一键前往围观";
            patronJump.SetEnabled(table != null);
        }

        private bool CanJoinPatron(CasinoTable table) => table.CanSeatPlayer && table.Guests.Count < table.Capacity &&
            (table.Stakes == null || table.Stakes.Admits(controller.Balance + table.UnclaimedProfit));

        private void JumpToPatron()
        {
            if (inspectedPatron?.Table is not CasinoTable table || !controller.Floor.Patrons.Contains(inspectedPatron))
                return;
            ClosePatronCard(restoreFocus: false);
            if (CanJoinPatron(table))
                controller.QuickSeatTable(table);
            else
                controller.ObserveTable(table, inspectBlueprint: true);
        }

        private bool ClosePatronCard(bool restoreFocus = true)
        {
            if (focusPatronCard == null)
                return false;
            focusPatronCard.RemoveFromHierarchy();
            focusPatronCard = null;
            inspectedPatron = null;
            patronCardStatus = null;
            patronJump = null;
            if (restoreFocus && patronFocusReturn?.panel != null)
                patronFocusReturn.Focus();
            patronFocusReturn = null;
            return true;
        }
    }
}
