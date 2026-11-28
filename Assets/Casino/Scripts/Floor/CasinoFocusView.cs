using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Casino
{
    // 「专注」 page: casino profit breakdown, per-game queue overview, sortable patron roster and floor population control.
    public sealed partial class CasinoView
    {
        internal static readonly string[] FocusSortLabels = { "利润率", "净盈亏", "资金", "救济次数" };
        private Label focusProfit;
        private Label focusBreakdown;
        private Label focusQueueHeader;
        private Label focusCount;
        private Label focusEmpty;
        private VisualElement focusRoster;
        private int focusSort;
        private bool focusAscending;
        private readonly Dictionary<GameKind, (VisualElement Card, Label Seats, Label Queue)> focusQueueCards =
            new Dictionary<GameKind, (VisualElement, Label, Label)>();
        private readonly Dictionary<CasinoPatron, (VisualElement Row, Label Status, Label Funds, Label Performance, Label Activity)> focusRows =
            new Dictionary<CasinoPatron, (VisualElement, Label, Label, Label, Label)>();

        private void ResetFocusReferences()
        {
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
            var summary = Box("focus-summary");
            focusProfit = Txt(string.Empty, "focus-profit");
            focusBreakdown = Txt(string.Empty, "floor-muted");
            summary.Add(focusProfit);
            summary.Add(focusBreakdown);
            page.Add(summary);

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

        private static (VisualElement Row, Label Status, Label Funds, Label Performance, Label Activity) FocusRow(CasinoPatron patron)
        {
            var row = Box("focus-row");
            var identity = Box("focus-cell");
            var status = Txt(string.Empty, "floor-muted");
            var funds = Txt(string.Empty, "focus-cell");
            var performance = Txt(string.Empty, "focus-cell");
            var activity = Txt(string.Empty, "focus-cell");
            identity.Add(Txt(patron.Name, "floor-guest-name"));
            identity.Add(status);
            row.Add(identity);
            row.Add(funds);
            row.Add(performance);
            row.Add(activity);
            return (row, status, funds, performance, activity);
        }
    }
}
