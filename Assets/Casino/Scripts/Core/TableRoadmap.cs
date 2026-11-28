using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Casino
{
    public enum RoadmapSide
    {
        None = 0,
        Banker = 1,
        Player = 2,
        Tie = 3,
        Fan1 = 4,
        Fan2 = 5,
        Fan3 = 6,
        Fan4 = 7
    }

    public readonly struct BeadPlateCell
    {
        public RoadmapSide Side { get; }
        public string Label { get; }
        public int Score { get; }
        public bool BankerPair { get; }
        public bool PlayerPair { get; }
        public bool IsNatural { get; }
        public bool IsEmpty => Side == RoadmapSide.None;

        public BeadPlateCell(RoadmapSide side, string label, int score = 0, bool bankerPair = false, bool playerPair = false, bool isNatural = false)
        {
            Side = side;
            Label = label ?? string.Empty;
            Score = score;
            BankerPair = bankerPair;
            PlayerPair = playerPair;
            IsNatural = isNatural;
        }
    }

    public readonly struct BigRoadCell
    {
        public RoadmapSide Side { get; }
        public string Label { get; }
        public int TieCount { get; }
        public bool BankerPair { get; }
        public bool PlayerPair { get; }
        public bool IsEmpty => Side == RoadmapSide.None;

        public BigRoadCell(RoadmapSide side, string label, int tieCount = 0, bool bankerPair = false, bool playerPair = false)
        {
            Side = side;
            Label = label ?? string.Empty;
            TieCount = tieCount;
            BankerPair = bankerPair;
            PlayerPair = playerPair;
        }

        internal BigRoadCell WithAdditionalTie(BeadPlateCell tie) =>
            new BigRoadCell(Side, Label, TieCount + 1, BankerPair || tie.BankerPair, PlayerPair || tie.PlayerPair);
    }

    public readonly struct RouletteHistoryItem
    {
        public int Number { get; }
        public bool IsZero => Number == 0;
        public bool IsRed => Number > 0 && CasinoRules.IsRouletteRed(Number);

        public RouletteHistoryItem(int number)
        {
            Number = number;
        }
    }

    public readonly struct SicBoHistoryItem
    {
        public int Die1 { get; }
        public int Die2 { get; }
        public int Die3 { get; }
        public int Total { get; }
        public bool IsTriple { get; }
        public bool IsBig => !IsTriple && Total >= 11 && Total <= 17;
        public bool IsSmall => !IsTriple && Total >= 4 && Total <= 10;
        public string Badge => IsTriple ? "围" : IsBig ? "大" : "小";

        public SicBoHistoryItem(int d1, int d2, int d3)
        {
            Die1 = d1;
            Die2 = d2;
            Die3 = d3;
            Total = d1 + d2 + d3;
            IsTriple = d1 == d2 && d2 == d3;
        }
    }

    public readonly struct FrequencyStat
    {
        public int Key { get; }
        public string Label { get; }
        public int Count { get; }

        public FrequencyStat(int key, string label, int count)
        {
            Key = key;
            Label = label;
            Count = count;
        }
    }

    /// <summary>
    /// Engine-free Macau roadmap and trend tracker for Baccarat, Fan-Tan, Roulette, and Sic Bo.
    /// Supports standard 6-row Bead Plate (珠盘路), 6-row Big Road (大路) with tie slashes and Dragon Tail L-turns,
    /// plus 20-round trend strips and hot/cold statistics.
    /// </summary>
    public sealed class TableRoadmap
    {
        public const int DefaultRows = 6;
        public const int MaxStoredRounds = 180;
        public const int TrendStripLength = 20;

        private readonly List<BeadPlateCell> beadHistory = new List<BeadPlateCell>();
        private readonly List<RouletteHistoryItem> rouletteHistory = new List<RouletteHistoryItem>();
        private readonly List<SicBoHistoryItem> sicBoHistory = new List<SicBoHistoryItem>();
        private readonly int[] rouletteCounts = new int[37];
        private readonly int[] sicBoFaceCounts = new int[7];
        private readonly int[] sicBoTotalCounts = new int[19];

        public GameKind Game { get; }
        public int TotalRecorded { get; private set; }
        public int BankerWins { get; private set; }
        public int PlayerWins { get; private set; }
        public int Ties { get; private set; }
        public int BankerPairs { get; private set; }
        public int PlayerPairs { get; private set; }
        public int Fan1Count { get; private set; }
        public int Fan2Count { get; private set; }
        public int Fan3Count { get; private set; }
        public int Fan4Count { get; private set; }
        public int RouletteRedCount { get; private set; }
        public int RouletteBlackCount { get; private set; }
        public int RouletteZeroCount { get; private set; }
        public int SicBoBigCount { get; private set; }
        public int SicBoSmallCount { get; private set; }
        public int SicBoTripleCount { get; private set; }

        public bool HasRoadmap => Game is GameKind.Baccarat or GameKind.FanTan or GameKind.Roulette or GameKind.SicBo;

        public TableRoadmap(GameKind game)
        {
            Game = game;
        }

        public void RecordBaccarat(BaccaratRound round)
        {
            if (round == null)
                throw new ArgumentNullException(nameof(round));

            bool bankerPair = round.BankerCards.Count >= 2 && round.BankerCards[0].Rank == round.BankerCards[1].Rank;
            bool playerPair = round.PlayerCards.Count >= 2 && round.PlayerCards[0].Rank == round.PlayerCards[1].Rank;
            bool natural = round.PlayerCards.Count == 2 && round.BankerCards.Count == 2 &&
                (round.PlayerScore >= 8 || round.BankerScore >= 8);
            RecordBaccarat(round.Winner, round.Winner == BaccaratBet.Player ? round.PlayerScore : round.BankerScore,
                bankerPair, playerPair, natural);
        }

        public void RecordBaccarat(BaccaratBet winner, int winningScore = 0, bool bankerPair = false, bool playerPair = false, bool natural = false)
        {
            TotalRecorded++;
            if (bankerPair) BankerPairs++;
            if (playerPair) PlayerPairs++;

            RoadmapSide side;
            string label;
            switch (winner)
            {
                case BaccaratBet.Banker:
                    BankerWins++;
                    side = RoadmapSide.Banker;
                    label = "庄";
                    break;
                case BaccaratBet.Player:
                    PlayerWins++;
                    side = RoadmapSide.Player;
                    label = "闲";
                    break;
                default:
                    Ties++;
                    side = RoadmapSide.Tie;
                    label = "和";
                    break;
            }

            AppendBead(new BeadPlateCell(side, label, winningScore, bankerPair, playerPair, natural));
        }

        public void RecordFanTan(int remainder)
        {
            if (remainder < 1 || remainder > 4)
                throw new ArgumentOutOfRangeException(nameof(remainder), "Fan-Tan remainder must be 1..4.");

            TotalRecorded++;
            RoadmapSide side = remainder switch
            {
                1 => RoadmapSide.Fan1,
                2 => RoadmapSide.Fan2,
                3 => RoadmapSide.Fan3,
                _ => RoadmapSide.Fan4
            };
            switch (remainder)
            {
                case 1: Fan1Count++; break;
                case 2: Fan2Count++; break;
                case 3: Fan3Count++; break;
                default: Fan4Count++; break;
            }

            AppendBead(new BeadPlateCell(side, remainder.ToString(CultureInfo.InvariantCulture), remainder));
        }

        public void RecordRoulette(int number)
        {
            if (number < 0 || number > 36)
                throw new ArgumentOutOfRangeException(nameof(number), "Single-zero roulette number must be 0..36.");

            TotalRecorded++;
            rouletteCounts[number]++;
            if (number == 0)
                RouletteZeroCount++;
            else if (CasinoRules.IsRouletteRed(number))
                RouletteRedCount++;
            else
                RouletteBlackCount++;

            rouletteHistory.Add(new RouletteHistoryItem(number));
            if (rouletteHistory.Count > MaxStoredRounds)
                rouletteHistory.RemoveAt(0);
        }

        public void RecordSicBo(IReadOnlyList<int> dice)
        {
            if (dice == null || dice.Count != 3)
                throw new ArgumentException("Sic Bo requires exactly 3 dice.", nameof(dice));
            RecordSicBo(dice[0], dice[1], dice[2]);
        }

        public void RecordSicBo(int d1, int d2, int d3)
        {
            if (d1 < 1 || d1 > 6 || d2 < 1 || d2 > 6 || d3 < 1 || d3 > 6)
                throw new ArgumentOutOfRangeException(nameof(d1), "Die face must be 1..6.");

            TotalRecorded++;
            var item = new SicBoHistoryItem(d1, d2, d3);
            sicBoFaceCounts[d1]++;
            sicBoFaceCounts[d2]++;
            sicBoFaceCounts[d3]++;
            sicBoTotalCounts[item.Total]++;
            if (item.IsTriple)
                SicBoTripleCount++;
            else if (item.IsBig)
                SicBoBigCount++;
            else
                SicBoSmallCount++;

            sicBoHistory.Add(item);
            if (sicBoHistory.Count > MaxStoredRounds)
                sicBoHistory.RemoveAt(0);
        }

        private void AppendBead(BeadPlateCell cell)
        {
            beadHistory.Add(cell);
            if (beadHistory.Count > MaxStoredRounds)
            {
                // Trim in multiples of DefaultRows so Bead Plate columns stay aligned cleanly.
                beadHistory.RemoveRange(0, DefaultRows);
            }
        }

        /// <summary>
        /// Builds a [columns, rows] Bead Plate (珠盘路), filled top-to-bottom then left-to-right.
        /// When history exceeds columns * rows, scrolls by full columns to keep column parity intact.
        /// </summary>
        public BeadPlateCell[,] BuildBeadPlate(int columns = 10, int rows = DefaultRows)
        {
            if (columns <= 0) throw new ArgumentOutOfRangeException(nameof(columns));
            if (rows <= 0) throw new ArgumentOutOfRangeException(nameof(rows));

            var grid = new BeadPlateCell[columns, rows];
            int capacity = columns * rows;
            int startIndex = 0;
            if (beadHistory.Count > capacity)
            {
                int overflow = beadHistory.Count - capacity;
                int skippedColumns = (overflow + rows - 1) / rows;
                startIndex = skippedColumns * rows;
            }

            int count = beadHistory.Count - startIndex;
            for (int i = 0; i < count; i++)
            {
                int col = i / rows;
                int row = i % rows;
                if (col < columns)
                    grid[col, row] = beadHistory[startIndex + i];
            }
            return grid;
        }

        /// <summary>
        /// Builds a [columns, rows] Macau Big Road (大路) with tie slash accumulation and Dragon Tail (长龙转弯) L-turns.
        /// </summary>
        public BigRoadCell[,] BuildBigRoad(int columns = 16, int rows = DefaultRows)
        {
            if (columns <= 0) throw new ArgumentOutOfRangeException(nameof(columns));
            if (rows <= 0) throw new ArgumentOutOfRangeException(nameof(rows));

            int maxLogicalCols = Math.Max(columns, beadHistory.Count + 4);
            var board = new BigRoadCell[maxLogicalCols, rows];
            RoadmapSide currentSide = RoadmapSide.None;
            int streakStartCol = -1;
            int curCol = -1;
            int curRow = -1;
            int pendingOpeningTies = 0;
            bool openingBankerPair = false;
            bool openingPlayerPair = false;
            bool followingTail = false;
            int maxUsedCol = -1;

            foreach (BeadPlateCell entry in beadHistory)
            {
                if (entry.Side == RoadmapSide.Tie)
                {
                    if (curCol >= 0 && curRow >= 0)
                        board[curCol, curRow] = board[curCol, curRow].WithAdditionalTie(entry);
                    else
                    {
                        pendingOpeningTies++;
                        openingBankerPair |= entry.BankerPair;
                        openingPlayerPair |= entry.PlayerPair;
                    }
                    continue;
                }

                if (entry.Side == currentSide)
                {
                    int nextRow = curRow + 1;
                    if (!followingTail && nextRow < rows && board[curCol, nextRow].IsEmpty)
                    {
                        curRow = nextRow;
                    }
                    else
                    {
                        // Dragon tail turns right along the current row when hitting the bottom or a previous tail.
                        followingTail = true;
                        curCol++;
                        while (curCol < maxLogicalCols - 1 && !board[curCol, curRow].IsEmpty)
                            curCol++;
                    }
                }
                else
                {
                    currentSide = entry.Side;
                    streakStartCol++;
                    while (streakStartCol < maxLogicalCols - 1 && !board[streakStartCol, 0].IsEmpty)
                        streakStartCol++;
                    curCol = streakStartCol;
                    curRow = 0;
                    followingTail = false;
                }

                board[curCol, curRow] = new BigRoadCell(entry.Side, entry.Label, pendingOpeningTies,
                    entry.BankerPair || openingBankerPair, entry.PlayerPair || openingPlayerPair);
                pendingOpeningTies = 0;
                openingBankerPair = openingPlayerPair = false;
                if (curCol > maxUsedCol)
                    maxUsedCol = curCol;
            }

            if (maxUsedCol < 0 && pendingOpeningTies > 0)
            {
                board[0, 0] = new BigRoadCell(RoadmapSide.Tie, "和", pendingOpeningTies, openingBankerPair, openingPlayerPair);
                maxUsedCol = 0;
            }

            var viewport = new BigRoadCell[columns, rows];
            int colOffset = Math.Max(0, maxUsedCol - columns + 1);
            for (int c = 0; c < columns; c++)
            {
                int srcCol = c + colOffset;
                if (srcCol >= maxLogicalCols)
                    break;
                for (int r = 0; r < rows; r++)
                    viewport[c, r] = board[srcCol, r];
            }
            return viewport;
        }

        public IReadOnlyList<RouletteHistoryItem> GetRecentRoulette(int maxCount = TrendStripLength)
        {
            if (maxCount <= 0 || rouletteHistory.Count == 0)
                return Array.Empty<RouletteHistoryItem>();
            int skip = Math.Max(0, rouletteHistory.Count - maxCount);
            return rouletteHistory.Skip(skip).ToArray();
        }

        public IReadOnlyList<SicBoHistoryItem> GetRecentSicBo(int maxCount = TrendStripLength)
        {
            if (maxCount <= 0 || sicBoHistory.Count == 0)
                return Array.Empty<SicBoHistoryItem>();
            int skip = Math.Max(0, sicBoHistory.Count - maxCount);
            return sicBoHistory.Skip(skip).ToArray();
        }

        public IReadOnlyList<FrequencyStat> GetRouletteHotNumbers(int count = 4) =>
            Enumerable.Range(0, 37)
                .OrderByDescending(n => rouletteCounts[n])
                .ThenBy(n => n)
                .Take(Math.Max(1, count))
                .Select(n => new FrequencyStat(n, n.ToString(CultureInfo.InvariantCulture), rouletteCounts[n]))
                .ToArray();

        public IReadOnlyList<FrequencyStat> GetRouletteColdNumbers(int count = 4) =>
            Enumerable.Range(0, 37)
                .OrderBy(n => rouletteCounts[n])
                .ThenBy(n => n)
                .Take(Math.Max(1, count))
                .Select(n => new FrequencyStat(n, n.ToString(CultureInfo.InvariantCulture), rouletteCounts[n]))
                .ToArray();

        public IReadOnlyList<FrequencyStat> GetSicBoHotFaces(int count = 3) =>
            Enumerable.Range(1, 6)
                .OrderByDescending(f => sicBoFaceCounts[f])
                .ThenBy(f => f)
                .Take(Math.Max(1, count))
                .Select(f => new FrequencyStat(f, f + "点", sicBoFaceCounts[f]))
                .ToArray();

        public IReadOnlyList<FrequencyStat> GetSicBoColdFaces(int count = 3) =>
            Enumerable.Range(1, 6)
                .OrderBy(f => sicBoFaceCounts[f])
                .ThenBy(f => f)
                .Take(Math.Max(1, count))
                .Select(f => new FrequencyStat(f, f + "点", sicBoFaceCounts[f]))
                .ToArray();

        public IReadOnlyList<FrequencyStat> GetSicBoHotTotals(int count = 3) =>
            Enumerable.Range(4, 14)
                .OrderByDescending(t => sicBoTotalCounts[t])
                .ThenBy(t => Math.Abs(t - 10))
                .Take(Math.Max(1, count))
                .Select(t => new FrequencyStat(t, t + "点", sicBoTotalCounts[t]))
                .ToArray();
    }
}
