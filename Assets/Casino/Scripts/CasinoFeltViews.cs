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
        private sealed class FeltBetSpot
        {
            public readonly string Key;
            public readonly VisualElement Element;
            public readonly VisualElement PlayerStack;
            public readonly Label PlayerBadge;
            public readonly VisualElement GuestStack;
            public readonly Label GuestBadge;
            private int lastPlayerAmount = -1;
            private int lastGuestAmount = -1;
            private int lastGuestCount = -1;

            public FeltBetSpot(string key, VisualElement element)
            {
                Key = key;
                Element = element;

                var chipsRow = Box("felt-spot-chips");
                chipsRow.pickingMode = PickingMode.Ignore;

                PlayerStack = Box("felt-chip-stack felt-chip-player");
                PlayerStack.pickingMode = PickingMode.Ignore;
                PlayerBadge = Txt(string.Empty, "felt-chip-badge felt-chip-badge-player");
                PlayerStack.style.display = DisplayStyle.None;

                GuestStack = Box("felt-chip-stack felt-chip-guest");
                GuestStack.pickingMode = PickingMode.Ignore;
                GuestBadge = Txt(string.Empty, "felt-chip-badge felt-chip-badge-guest");
                GuestStack.style.display = DisplayStyle.None;

                chipsRow.Add(PlayerStack);
                chipsRow.Add(GuestStack);
                element.Add(chipsRow);
            }

            public void RefreshChips(int playerAmount, int guestAmount, int guestCount)
            {
                if (lastPlayerAmount != playerAmount)
                {
                    lastPlayerAmount = playerAmount;
                    RebuildMiniStack(PlayerStack, PlayerBadge, playerAmount, playerAmount > 0 ? $"你 {CasinoChipGraphic.FormatChipFace(playerAmount)}" : string.Empty);
                }

                if (lastGuestAmount != guestAmount || lastGuestCount != guestCount)
                {
                    lastGuestAmount = guestAmount;
                    lastGuestCount = guestCount;
                    string text = guestAmount > 0
                        ? (guestCount > 1 ? $"客×{guestCount} {CasinoChipGraphic.FormatChipFace(guestAmount)}" : $"客 {CasinoChipGraphic.FormatChipFace(guestAmount)}")
                        : string.Empty;
                    RebuildMiniStack(GuestStack, GuestBadge, guestAmount, text);
                }
            }

            private static void RebuildMiniStack(VisualElement container, Label badge, int amount, string labelText)
            {
                if (amount <= 0)
                {
                    container.style.display = DisplayStyle.None;
                    return;
                }

                container.style.display = DisplayStyle.Flex;
                container.Clear();
                var tokens = Box("felt-chip-tokens");
                tokens.pickingMode = PickingMode.Ignore;
                IReadOnlyList<int> parts = WagerLimits.DecomposeChips(amount, 3);
                for (int i = 0; i < parts.Count; i++)
                {
                    var icon = new CasinoChipGraphic(parts[i], mini: true);
                    icon.style.marginTop = i == 0 ? 0 : -5;
                    tokens.Add(icon);
                }
                badge.text = labelText;
                container.Add(tokens);
                container.Add(badge);
            }
        }

        private static void BindFeltClicks(VisualElement cell, Action onLeftClick, Action onRightClick)
        {
            cell.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 0)
                {
                    evt.StopPropagation();
                    onLeftClick?.Invoke();
                }
                else if (evt.button == 1)
                {
                    evt.StopPropagation();
                    onRightClick?.Invoke();
                }
            });
        }

        private FeltBetSpot CreateFeltCell(string key, string title, string subtitle, string classes, Action onLeft, Action onRight, string elementName = null)
        {
            var cell = Box("felt-cell " + classes);
            if (!string.IsNullOrEmpty(elementName))
                cell.name = elementName;
            cell.Add(Txt(title, "felt-cell-title"));
            if (!string.IsNullOrEmpty(subtitle))
                cell.Add(Txt(subtitle, "felt-cell-rate"));
            BindFeltClicks(cell, onLeft, onRight);
            return new FeltBetSpot(key, cell);
        }

        /// <summary>
        /// Resolves a normalized (u, v) coordinate on the Single-Zero Roulette 0-36 grid
        /// into Straight, Split, Street, Trio (0-1-2 / 0-2-3), Corner, or SixLine bets.
        /// u in [0, 1] where [0, zeroRatio] is the 0 column and [zeroRatio, 1] is 12 columns of 1..36.
        /// v in [0, 1] from top row (3,6..36) to bottom row (1,4..34).
        /// </summary>
        public static TableBet<RouletteBet> ResolveRouletteGridPoint(float u, float v)
        {
            const float zeroWidth = 1f / 13f;
            u = Mathf.Clamp01(u);
            v = Mathf.Clamp01(v);

            float rowPos = v * 3f; // 0..1 -> top (3,6..), 1..2 -> mid (2,5..), 2..3 -> bottom (1,4..)
            int rowIdx = Mathf.Clamp(Mathf.FloorToInt(rowPos), 0, 2);
            int rowNumberOffset = 3 - rowIdx; // top=3, mid=2, bottom=1

            // Seam between 0 and column 1 (numbers 1, 2, 3)
            if (Mathf.Abs(u - zeroWidth) < 0.018f)
            {
                if (v > 0.86f)
                    return FindRoulette(RouletteBet.Corner, 0, 1, 2, 3);
                if (Mathf.Abs(rowPos - 1f) < 0.24f)
                    return FindRoulette(RouletteBet.Street, 0, 2, 3);
                if (Mathf.Abs(rowPos - 2f) < 0.24f)
                    return FindRoulette(RouletteBet.Street, 0, 1, 2);
                return FindRoulette(RouletteBet.Split, 0, rowNumberOffset);
            }

            if (u < zeroWidth)
                return FindRoulette(RouletteBet.Straight, 0);

            float colPos = (u - zeroWidth) / (1f - zeroWidth) * 12f; // 0..12
            int colIdx = Mathf.Clamp(Mathf.FloorToInt(colPos), 0, 11);
            int baseNum = colIdx * 3; // column contains baseNum+1 (bottom), baseNum+2 (mid), baseNum+3 (top)

            int nearestColSeam = Mathf.RoundToInt(colPos);
            float distColSeam = Mathf.Abs(colPos - nearestColSeam);
            int nearestRowSeam = Mathf.RoundToInt(rowPos);
            float distRowSeam = Mathf.Abs(rowPos - nearestRowSeam);

            // Bottom edge -> SixLine (at interior column seam) or Street (3 numbers in column)
            if (rowPos > 2.76f)
            {
                if (nearestColSeam >= 1 && nearestColSeam <= 11 && distColSeam < 0.25f)
                {
                    int first = (nearestColSeam - 1) * 3 + 1;
                    return FindRouletteByKindAndFirst(RouletteBet.SixLine, first, 6);
                }
                return FindRouletteByKindAndFirst(RouletteBet.Street, baseNum + 1, 3);
            }

            bool onInteriorColSeam = nearestColSeam >= 1 && nearestColSeam <= 11 && distColSeam < 0.22f;
            bool onInteriorRowSeam = nearestRowSeam >= 1 && nearestRowSeam <= 2 && distRowSeam < 0.24f;

            if (onInteriorColSeam && onInteriorRowSeam)
            {
                // 4-number Corner intersection
                int leftCol = nearestColSeam - 1;
                // nearestRowSeam == 1 separates top(3) and mid(2) -> numbers +2,+3; == 2 separates mid(2) and bottom(1) -> numbers +1,+2
                int lowOffset = nearestRowSeam == 1 ? 2 : 1;
                int a = leftCol * 3 + lowOffset;
                return FindRoulette(RouletteBet.Corner, a, a + 1, a + 3, a + 4);
            }

            if (onInteriorColSeam)
            {
                int leftNum = (nearestColSeam - 1) * 3 + rowNumberOffset;
                return FindRoulette(RouletteBet.Split, leftNum, leftNum + 3);
            }

            if (onInteriorRowSeam)
            {
                int lowOffset = nearestRowSeam == 1 ? 2 : 1;
                int lowNum = baseNum + lowOffset;
                return FindRoulette(RouletteBet.Split, lowNum, lowNum + 1);
            }

            return FindRoulette(RouletteBet.Straight, baseNum + rowNumberOffset);
        }

        private static TableBet<RouletteBet> FindRoulette(RouletteBet kind, params int[] numbers)
        {
            foreach (TableBet<RouletteBet> option in CasinoRules.RouletteOptions)
            {
                if (option.Kind != kind || option.Numbers.Count != numbers.Length)
                    continue;
                bool match = true;
                for (int i = 0; i < numbers.Length; i++)
                {
                    if (option.Numbers[i] != numbers[i])
                    {
                        match = false;
                        break;
                    }
                }
                if (match)
                    return option;
            }
            return CasinoRules.RouletteOptions[0];
        }

        private static TableBet<RouletteBet> FindRouletteByKindAndFirst(RouletteBet kind, int firstNumber, int length) =>
            CasinoRules.RouletteOptions.First(o => o.Kind == kind && o.Numbers.Count == length && o.Numbers[0] == firstNumber);

        private VisualElement BuildBaccaratFelt(List<FeltBetSpot> spots)
        {
            var felt = Box("interactive-felt baccarat-felt");
            felt.name = "baccarat-felt";
            felt.Add(Txt("点击绒布分格左键落码 · 右键退码", "felt-hint"));

            var pairsRow = Box("felt-row");
            pairsRow.Add(AddBaccaratSpot(spots, BaccaratBet.PlayerPair, "闲对", "11:1", "felt-pair-player", "felt-baccarat-playerpair"));
            pairsRow.Add(AddBaccaratSpot(spots, BaccaratBet.Tie, "和 TIE", "8:1", "felt-tie", "felt-baccarat-tie"));
            pairsRow.Add(AddBaccaratSpot(spots, BaccaratBet.BankerPair, "庄对", "11:1", "felt-pair-banker", "felt-baccarat-bankerpair"));
            felt.Add(pairsRow);

            var mainRow = Box("felt-row felt-row-tall");
            mainRow.Add(AddBaccaratSpot(spots, BaccaratBet.Player, "闲 PLAYER", "1:1", "felt-main-player", "felt-baccarat-player"));
            mainRow.Add(AddBaccaratSpot(spots, BaccaratBet.Banker, "庄 BANKER", "0.95:1 · 5%佣金", "felt-main-banker", "felt-baccarat-banker"));
            felt.Add(mainRow);
            return felt;
        }

        private VisualElement AddBaccaratSpot(List<FeltBetSpot> spots, BaccaratBet bet, string title, string rate, string cls, string id)
        {
            var spot = CreateFeltCell(bet.ToString(), title, rate, cls,
                () => controller.PlaceBaccaratFelt(bet),
                () => controller.RefundBaccaratFelt(bet),
                id);
            spots.Add(spot);
            return spot.Element;
        }

        private VisualElement BuildRouletteFelt(List<FeltBetSpot> spots, Dictionary<int, VisualElement> numberCells, out Label hoverCaption)
        {
            var felt = Box("interactive-felt roulette-felt");
            felt.name = "roulette-felt";
            var caption = Txt("移动鼠标至号码交界线可押分注/街注/角注/六线注 · 左键落码 · 右键退码", "felt-hint");
            caption.name = "roulette-hover-caption";
            hoverCaption = caption;
            felt.Add(caption);

            var topBoard = Box("roulette-board-top");
            var interactiveGrid = Box("roulette-number-matrix");
            interactiveGrid.name = "roulette-felt-grid";

            TableBet<RouletteBet> zeroOpt = FindRoulette(RouletteBet.Straight, 0);
            var zeroSpot = CreateFeltCell(CasinoController.BetKey(zeroOpt), "0", string.Empty, "roulette-zero-cell", null, null, "felt-roulette-0");
            zeroSpot.Element.pickingMode = PickingMode.Ignore;
            numberCells[0] = zeroSpot.Element;
            spots.Add(zeroSpot);
            interactiveGrid.Add(zeroSpot.Element);

            var twelveCols = Box("roulette-twelve-cols");
            twelveCols.pickingMode = PickingMode.Ignore;
            for (int col = 0; col < 12; col++)
            {
                var colBox = Box("roulette-col");
                colBox.pickingMode = PickingMode.Ignore;
                for (int r = 0; r < 3; r++)
                {
                    int num = col * 3 + (3 - r);
                    TableBet<RouletteBet> straight = FindRoulette(RouletteBet.Straight, num);
                    string colorCls = CasinoRules.IsRouletteRed(num) ? "roulette-cell-red" : "roulette-cell-black";
                    var numSpot = CreateFeltCell(CasinoController.BetKey(straight), num.ToString(CultureInfo.InvariantCulture),
                        string.Empty, "roulette-num-cell " + colorCls, null, null, "felt-roulette-" + num);
                    numSpot.Element.pickingMode = PickingMode.Ignore;
                    numberCells[num] = numSpot.Element;
                    spots.Add(numSpot);
                    colBox.Add(numSpot.Element);
                }
                twelveCols.Add(colBox);
            }
            interactiveGrid.Add(twelveCols);

            TableBet<RouletteBet> hoveredBet = null;
            void UpdateHoverFromLocal(Vector2 local)
            {
                Rect rect = interactiveGrid.contentRect;
                if (rect.width <= 1f || rect.height <= 1f)
                    return;
                hoveredBet = ResolveRouletteGridPoint(local.x / rect.width, local.y / rect.height);
                ApplyRouletteHighlight(numberCells, hoveredBet);
                caption.text = $"覆盖：{CasinoRules.RouletteCategory(hoveredBet.Kind)} {hoveredBet.Label}（净赔 {hoveredBet.Payout} · 含 {string.Join(", ", hoveredBet.Numbers)}）";
            }

            interactiveGrid.RegisterCallback<PointerMoveEvent>(evt => UpdateHoverFromLocal(evt.localPosition));
            interactiveGrid.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                hoveredBet = null;
                ApplyRouletteHighlight(numberCells, null);
                caption.text = "移动鼠标至号码交界线可押分注/街注/角注/六线注 · 左键落码 · 右键退码";
            });
            interactiveGrid.RegisterCallback<PointerDownEvent>(evt =>
            {
                UpdateHoverFromLocal(evt.localPosition);
                if (hoveredBet == null)
                    return;
                evt.StopPropagation();
                if (evt.button == 0)
                    controller.PlaceRouletteFelt(hoveredBet);
                else if (evt.button == 1)
                    controller.RefundRouletteFelt(hoveredBet);
            });

            topBoard.Add(interactiveGrid);

            var colBets = Box("roulette-columns-side");
            for (int row = 3; row >= 1; row--)
            {
                TableBet<RouletteBet> colOpt = CasinoRules.RouletteOptions.First(o => o.Kind == RouletteBet.Column && o.Label == $"{row} 列");
                var spot = CreateFeltCell(CasinoController.BetKey(colOpt), $"{row}列", "2:1", "roulette-side-cell",
                    () => controller.PlaceRouletteFelt(colOpt),
                    () => controller.RefundRouletteFelt(colOpt),
                    "felt-roulette-col-" + row);
                BindOutsideHover(spot.Element, colOpt, numberCells, caption);
                spots.Add(spot);
                colBets.Add(spot.Element);
            }
            topBoard.Add(colBets);
            felt.Add(topBoard);

            // Dozens row
            var dozensRow = Box("felt-row");
            foreach (TableBet<RouletteBet> dozen in CasinoRules.RouletteOptions.Where(o => o.Kind == RouletteBet.Dozen))
            {
                TableBet<RouletteBet> opt = dozen;
                var spot = CreateFeltCell(CasinoController.BetKey(opt), opt.Label, "2:1", "felt-dozen",
                    () => controller.PlaceRouletteFelt(opt),
                    () => controller.RefundRouletteFelt(opt));
                BindOutsideHover(spot.Element, opt, numberCells, caption);
                spots.Add(spot);
                dozensRow.Add(spot.Element);
            }
            felt.Add(dozensRow);

            // Even-money outside row
            var outsideRow = Box("felt-row");
            RouletteBet[] outsideOrder = { RouletteBet.Low, RouletteBet.Even, RouletteBet.Red, RouletteBet.Black, RouletteBet.Odd, RouletteBet.High };
            foreach (RouletteBet kind in outsideOrder)
            {
                TableBet<RouletteBet> opt = CasinoRules.RouletteOptions.First(o => o.Kind == kind);
                string extraCls = kind == RouletteBet.Red ? "roulette-outside-red" : kind == RouletteBet.Black ? "roulette-outside-black" : string.Empty;
                var spot = CreateFeltCell(CasinoController.BetKey(opt), opt.Label, "1:1", "felt-outside " + extraCls,
                    () => controller.PlaceRouletteFelt(opt),
                    () => controller.RefundRouletteFelt(opt),
                    "felt-roulette-" + kind.ToString().ToLowerInvariant());
                BindOutsideHover(spot.Element, opt, numberCells, caption);
                spots.Add(spot);
                outsideRow.Add(spot.Element);
            }
            felt.Add(outsideRow);

            // Hidden overlay anchor spots for inside split/street/corner/sixline bets so chips placed on intersections show up cleanly
            var multiBetBar = Box("roulette-inside-summary");
            multiBetBar.name = "roulette-inside-summary";
            foreach (TableBet<RouletteBet> inside in CasinoRules.RouletteOptions.Where(o =>
                o.Kind is RouletteBet.Split or RouletteBet.Street or RouletteBet.Corner or RouletteBet.SixLine))
            {
                TableBet<RouletteBet> opt = inside;
                var chipSlot = CreateFeltCell(CasinoController.BetKey(opt), $"{CasinoRules.RouletteCategory(opt.Kind)} {opt.Label}", opt.Payout,
                    "roulette-multi-chip", () => controller.PlaceRouletteFelt(opt), () => controller.RefundRouletteFelt(opt));
                chipSlot.Element.style.display = DisplayStyle.None;
                spots.Add(chipSlot);
                multiBetBar.Add(chipSlot.Element);
            }
            felt.Add(multiBetBar);

            return felt;
        }

        private static void BindOutsideHover(VisualElement el, TableBet<RouletteBet> opt, Dictionary<int, VisualElement> numberCells, Label caption)
        {
            el.RegisterCallback<PointerEnterEvent>(_ =>
            {
                ApplyRouletteHighlight(numberCells, opt);
                caption.text = $"覆盖：{opt.Label}（净赔 {opt.Payout} · 覆盖 {opt.Numbers.Count} 个号码）";
            });
            el.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                ApplyRouletteHighlight(numberCells, null);
                caption.text = "移动鼠标至号码交界线可押分注/街注/角注/六线注 · 左键落码 · 右键退码";
            });
        }

        internal static void ApplyRouletteHighlight(Dictionary<int, VisualElement> numberCells, TableBet<RouletteBet> option)
        {
            foreach (var kv in numberCells)
            {
                bool covered = option != null && option.Numbers.Contains(kv.Key);
                kv.Value.EnableInClassList("felt-covered", covered);
            }
        }

        private VisualElement BuildSicBoFelt(List<FeltBetSpot> spots)
        {
            var felt = Box("interactive-felt sicbo-felt");
            felt.name = "sicbo-felt";
            felt.Add(Txt("点击骰宝绒布分格左键落码 · 右键退码（完整 117 项组合亦可在右侧面板选择）", "felt-hint"));

            var topRow = Box("felt-row");
            AddSicBoSpot(topRow, spots, CasinoRules.SicBoOptions.First(o => o.Kind == SicBoBet.Small), "小 4–10", "1:1 · 围骰通吃", "felt-sicbo-wing", "felt-sicbo-small");
            AddSicBoSpot(topRow, spots, CasinoRules.SicBoOptions.First(o => o.Kind == SicBoBet.Odd), "单", "1:1", "felt-sicbo-parity", "felt-sicbo-odd");
            AddSicBoSpot(topRow, spots, CasinoRules.SicBoOptions.First(o => o.Kind == SicBoBet.AnyTriple), "任意全骰", "24:1", "felt-sicbo-triple", "felt-sicbo-anytriple");
            AddSicBoSpot(topRow, spots, CasinoRules.SicBoOptions.First(o => o.Kind == SicBoBet.Even), "双", "1:1", "felt-sicbo-parity", "felt-sicbo-even");
            AddSicBoSpot(topRow, spots, CasinoRules.SicBoOptions.First(o => o.Kind == SicBoBet.Big), "大 11–17", "1:1 · 围骰通吃", "felt-sicbo-wing", "felt-sicbo-big");
            felt.Add(topRow);

            var triplesRow = Box("felt-row");
            foreach (TableBet<SicBoBet> specTriple in CasinoRules.SicBoOptions.Where(o => o.Kind == SicBoBet.SpecificTriple))
                AddSicBoSpot(triplesRow, spots, specTriple, specTriple.Label, "150:1", "felt-sicbo-mini");
            felt.Add(triplesRow);

            var totalsRow1 = Box("felt-row");
            var totalsRow2 = Box("felt-row");
            var totals = CasinoRules.SicBoOptions.Where(o => o.Kind == SicBoBet.Total).ToArray();
            for (int i = 0; i < totals.Length; i++)
                AddSicBoSpot(i < 7 ? totalsRow1 : totalsRow2, spots, totals[i], totals[i].Label, totals[i].Payout, "felt-sicbo-total");
            felt.Add(totalsRow1);
            felt.Add(totalsRow2);

            var facesRow = Box("felt-row");
            foreach (TableBet<SicBoBet> face in CasinoRules.SicBoOptions.Where(o => o.Kind == SicBoBet.Face))
                AddSicBoSpot(facesRow, spots, face, $"三军 {face.Label}", "1/2/3:1", "felt-sicbo-face", "felt-sicbo-face-" + face.Numbers[0]);
            felt.Add(facesRow);

            return felt;
        }

        private void AddSicBoSpot(VisualElement parent, List<FeltBetSpot> spots, TableBet<SicBoBet> opt, string title, string rate, string cls, string id = null)
        {
            var spot = CreateFeltCell(CasinoController.BetKey(opt), title, rate, cls,
                () => controller.PlaceSicBoFelt(opt),
                () => controller.RefundSicBoFelt(opt),
                id);
            spots.Add(spot);
            parent.Add(spot.Element);
        }

        private VisualElement BuildCrapsFelt(List<FeltBetSpot> spots, Dictionary<int, VisualElement> pointBoxes, out Label puckBadge)
        {
            var felt = Box("interactive-felt craps-felt");
            felt.name = "craps-felt";

            var puckBar = Box("craps-puck-bar");
            var puck = Txt("OFF", "craps-puck");
            puck.name = "craps-puck";
            puckBadge = puck;
            puckBar.Add(puck);
            puckBar.Add(Txt("4 / 5 / SIX / EIGHT / 9 / 10 定点栏（开局建立目标点后圆盘翻为 ON 并落入对应点数格）", "felt-hint"));
            felt.Add(puckBar);

            var pointsRow = Box("felt-row craps-points-row");
            int[] points = { 4, 5, 6, 8, 9, 10 };
            string[] titles = { "4", "5", "SIX · 6", "EIGHT · 8", "9", "10" };
            string[] rates = { "9:5", "7:5", "7:6", "7:6", "7:5", "9:5" };
            for (int i = 0; i < points.Length; i++)
            {
                int pt = points[i];
                string optId = "Place" + pt;
                var spot = CreateFeltCell(optId, titles[i], rates[i], "craps-point-box",
                    () => controller.PlaceExtraFelt(optId),
                    () => controller.RefundExtraFelt(optId),
                    "craps-point-" + pt);
                pointBoxes[pt] = spot.Element;
                spots.Add(spot);
                pointsRow.Add(spot.Element);
            }
            felt.Add(pointsRow);

            var lineRow = Box("felt-row");
            AddExtraSpot(lineRow, spots, "Pass", "PASS LINE · 过线", "1:1", "craps-line-cell", "felt-craps-pass");
            AddExtraSpot(lineRow, spots, "DontPass", "DON'T PASS · 不过线", "1:1 · 12退注", "craps-line-cell", "felt-craps-dontpass");
            AddExtraSpot(lineRow, spots, "Field", "FIELD · 区域 (2·3·4·9·10·11·12)", "2赔2:1 · 12赔3:1", "craps-line-cell", "felt-craps-field");
            felt.Add(lineRow);

            return felt;
        }

        private VisualElement BuildFanTanFelt(List<FeltBetSpot> spots)
        {
            var felt = Box("interactive-felt fantan-felt");
            felt.name = "fantan-felt";
            felt.Add(Txt("番摊中堂 · 点击番或角左键落码 · 右键退码（稔 / 丫 / 三红亦可在右侧选择）", "felt-hint"));

            var topRow = Box("felt-row");
            AddExtraSpot(topRow, spots, "6:0", "1/2 角", "0.95:1", "fantan-corner-cell", "felt-fantan-corner-12");
            AddExtraSpot(topRow, spots, "2:0", "一 番 (1)", "2.85:1", "fantan-fan-cell", "felt-fantan-1");
            AddExtraSpot(topRow, spots, "18:0", "1/4 角", "0.95:1", "fantan-corner-cell", "felt-fantan-corner-14");
            felt.Add(topRow);

            var midRow = Box("felt-row");
            AddExtraSpot(midRow, spots, "4:0", "二 番 (2)", "2.85:1", "fantan-fan-cell", "felt-fantan-2");
            var centerSquare = Box("fantan-center-plaque");
            centerSquare.Add(Txt("番 摊", "fantan-center-title"));
            centerSquare.Add(Txt("扣 5% 佣金", "felt-cell-rate"));
            midRow.Add(centerSquare);
            AddExtraSpot(midRow, spots, "16:0", "四 番 (4)", "2.85:1", "fantan-fan-cell", "felt-fantan-4");
            felt.Add(midRow);

            var botRow = Box("felt-row");
            AddExtraSpot(botRow, spots, "12:0", "2/3 角", "0.95:1", "fantan-corner-cell", "felt-fantan-corner-23");
            AddExtraSpot(botRow, spots, "8:0", "三 番 (3)", "2.85:1", "fantan-fan-cell", "felt-fantan-3");
            AddExtraSpot(botRow, spots, "24:0", "3/4 角", "0.95:1", "fantan-corner-cell", "felt-fantan-corner-34");
            felt.Add(botRow);

            return felt;
        }

        private void AddExtraSpot(VisualElement parent, List<FeltBetSpot> spots, string optionId, string title, string rate, string cls, string id = null)
        {
            var spot = CreateFeltCell(optionId, title, rate, cls,
                () => controller.PlaceExtraFelt(optionId),
                () => controller.RefundExtraFelt(optionId),
                id);
            spots.Add(spot);
            parent.Add(spot.Element);
        }
    }
}
