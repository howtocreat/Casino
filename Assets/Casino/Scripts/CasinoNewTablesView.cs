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
        private const int ReelSymbolHeight = 56;
        private static IReadOnlyDictionary<int, double> slotPayouts;
        private HoldemRound raiseDraftHand;
        private int raiseDraftRevision;
        private string raiseDraft;

        // Slots incremental stage references
        private VisualElement slotsStageHost;
        private SlotRound mountedSpinningSlot;
        private SlotRound mountedSettledSlot;
        private bool mountedSlotShowOdds;

        // Hold'em incremental stage & control references
        private VisualElement holdemStageHost;
        private Button pokerCheckCallBtn;
        private Label pokerRaiseLabel;
        private TextField pokerRaiseField;
        private Button pokerRaiseBtn;
        private Button pokerAllInBtn;
        private Button pokerFoldBtn;
        private Label pokerStatusControlLabel;

        private void ResetSlotsAndPokerReferences()
        {
            slotsStageHost = null;
            mountedSpinningSlot = null;
            mountedSettledSlot = null;
            mountedSlotShowOdds = false;

            holdemStageHost = null;
            pokerCheckCallBtn = null;
            pokerRaiseLabel = null;
            pokerRaiseField = null;
            pokerRaiseBtn = null;
            pokerAllInBtn = null;
            pokerFoldBtn = null;
            pokerStatusControlLabel = null;
        }

        private static string MinimumText(CasinoPage page) => page == CasinoPage.Holdem
            ? "五档场次 · 盲注依桌而定"
            : "最低 " + CoinAmount(WagerLimits.Minimum(page));

        private static TextField PositiveIntegerField(string name, long amount, string label = "自定义")
        {
            var input = new TextField(label)
            {
                name = name,
                maxLength = 18,
                value = amount.ToString(CultureInfo.InvariantCulture),
                tooltip = "输入正整数，确认后修正到最接近的有效注额"
            };
            input.AddToClassList("wager-input");
            input.RegisterValueChangedCallback(evt =>
            {
                string next = evt.newValue;
                if (!string.IsNullOrEmpty(next) && (next[0] == '0' || next.Any(ch => ch < '0' || ch > '9')))
                    input.SetValueWithoutNotify(evt.previousValue);
            });
            return input;
        }

        private static void BindAmountCommit(TextField input, Action commit)
        {
            input.RegisterCallback<FocusOutEvent>(evt =>
            {
                if (evt.relatedTarget is not VisualElement next || !input.Contains(next))
                    commit();
            });
            input.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopPropagation();
                    commit();
                }
            }, TrickleDown.TrickleDown);
        }

        private void MountSlotsStage(VisualElement stage)
        {
            slotsStageHost = Box("slots-stage-host");
            stage.Add(slotsStageHost);
            mountedSpinningSlot = null;
            mountedSettledSlot = null;
            mountedSlotShowOdds = !controller.ShowOdds;
            RefreshSlotsStage();
        }

        private void RefreshSlotsStage()
        {
            if (slotsStageHost == null)
                return;

            SlotRound settled = controller.Slots;
            SlotRound spinning = controller.SpinningSlots;
            if (ReferenceEquals(mountedSpinningSlot, spinning) &&
                ReferenceEquals(mountedSettledSlot, settled) &&
                mountedSlotShowOdds == controller.ShowOdds &&
                slotsStageHost.childCount > 0)
            {
                return;
            }

            mountedSpinningSlot = spinning;
            mountedSettledSlot = settled;
            mountedSlotShowOdds = controller.ShowOdds;
            slotsStageHost.Clear();
            ShowSlots(slotsStageHost, settled, spinning);
        }

        private void ShowSlots(VisualElement stage, SlotRound settled, SlotRound spinning)
        {
            var cabinet = Box("slot-cabinet");
            var reels = Box("slot-reels");
            for (int index = 0; index < SlotRound.ReelCount; index++)
            {
                int reel = index;
                var window = Box("slot-window");
                var strip = Box("slot-strip");
                var symbols = new VisualElement[5];
                for (int row = 0; row < symbols.Length; row++)
                {
                    symbols[row] = SlotTile();
                    strip.Add(symbols[row]);
                }
                window.Add(strip);
                window.Add(Box("slot-window-shade slot-shade-top"));
                window.Add(Box("slot-window-shade slot-shade-bottom"));
                reels.Add(window);

                int start = settled?.Stops[reel] ?? reel;
                if (spinning == null)
                    SetReelPosition(reel, start, strip, symbols);
                else
                {
                    int length = SlotRound.StripLength(reel);
                    int travel = length + reel * 6;
                    travel += (spinning.Stops[reel] - start - travel % length + 2 * length) % length;
                    float duration = CasinoController.SlotStopTime(reel);
                    float started = controller.SlotSpinStartedAt;
                    SetReelPosition(reel, start, strip, symbols);
                    IVisualElementScheduledItem update = null;
                    update = window.schedule.Execute(() =>
                    {
                        float elapsed = Time.unscaledTime - started;
                        float fraction = Mathf.Clamp01(elapsed / duration);
                        SetReelPosition(reel, start + travel * ReelProgress(fraction), strip, symbols);
                        if (elapsed >= duration)
                            update.Pause();
                    }).Every(16);
                }
            }
            var payline = Box("slot-payline");
            payline.EnableInClassList("slot-hit", spinning == null && settled?.PayoutMultiplier > 0);
            reels.Add(payline);
            cabinet.Add(reels);
            if (spinning == null && settled != null)
                cabinet.Add(Txt(settled.Line + "  ·  派彩 " + CoinAmount(settled.Result.Wager * settled.PayoutMultiplier), "slot-line-text"));
            else
                cabinet.Add(Txt("中央线", "slot-line-text"));
            stage.Add(cabinet);

            if (!controller.ShowOdds)
                return;

            slotPayouts ??= TableOdds.SlotPayouts();
            var paytable = Box("slot-paytable");
            paytable.name = "table-odds-help";
            paytable.Add(Txt("中央线派彩 · 含原注", "control-label"));
            var entries = Box("slot-paytable-entries");
            foreach (var entry in SlotRound.Paytable)
            {
                var row = Box("slot-paytable-row");
                row.Add(Txt(entry.Label, "slot-paytable-symbols"));
                row.Add(Txt($"×{entry.Return} · {BetOdds.Percent(slotPayouts[entry.Return])}", "slot-paytable-multiplier"));
                entries.Add(row);
            }
            paytable.Add(entries);
            paytable.Add(Txt($"未派彩 {BetOdds.Percent(slotPayouts[0])} · 理论返还 {BetOdds.Percent(slotPayouts.Sum(entry => entry.Key * entry.Value))}",
                "slot-line-odds"));
            stage.Add(paytable);
        }

        private static float ReelProgress(float t)
        {
            const float accelerate = 0.12f;
            const float brake = 0.28f;
            const float distance = 1f - (accelerate + brake) / 2f;
            if (t < accelerate)
                return t * t / (2f * accelerate * distance);
            if (t > 1f - brake)
                return 1f - (1f - t) * (1f - t) / (2f * brake * distance);
            return (t - accelerate / 2f) / distance;
        }

        private static VisualElement SlotTile()
        {
            var tile = Box("slot-symbol");
            tile.Add(Txt("7", "slot-seven"));
            tile.Add(Txt("BAR", "slot-bar"));
            var cherries = Box("slot-cherries");
            cherries.Add(Box("slot-stem-left"));
            cherries.Add(Box("slot-stem-right"));
            cherries.Add(Box("slot-cherry-left"));
            cherries.Add(Box("slot-cherry-right"));
            tile.Add(cherries);
            var bell = Box("slot-bell");
            bell.Add(Box("slot-bell-top"));
            bell.Add(Box("slot-bell-bowl"));
            bell.Add(Box("slot-bell-lip"));
            bell.Add(Box("slot-bell-clapper"));
            tile.Add(bell);
            return tile;
        }

        private static void SetReelPosition(int reel, float position, VisualElement strip, VisualElement[] tiles)
        {
            int center = Mathf.FloorToInt(position);
            strip.style.top = (position - center - 1) * ReelSymbolHeight;
            for (int row = 0; row < tiles.Length; row++)
            {
                char symbol = SlotRound.SymbolAt(reel, center + 2 - row);
                var tile = tiles[row];
                if (tile.userData is char previous && previous == symbol)
                    continue;
                tile.userData = symbol;
                tile.EnableInClassList("show-seven", symbol == 'S');
                tile.EnableInClassList("show-bar", symbol == 'B');
                tile.EnableInClassList("show-cherry", symbol == 'C');
                tile.EnableInClassList("show-bell", symbol == 'L');
            }
        }

        private void MountHoldemStage(VisualElement stage)
        {
            holdemStageHost = Box("holdem-stage-host");
            stage.Add(holdemStageHost);
        }

        private void RefreshHoldemStage()
        {
            if (holdemStageHost == null)
                return;
            holdemStageHost.Clear();
            ShowHoldem(holdemStageHost);
        }

        private void ShowHoldem(VisualElement stage)
        {
            HoldemRound round = controller.PlayerPokerRound;
            bool compact = controller.CompactAnimations;
            int visibleBoard = controller.Sequencer.GetHoldemVisibleBoardCount(round, compact);
            int visibleHole = controller.Sequencer.GetHoldemVisibleHoleCount(round, compact);
            bool showdownOpen = controller.Sequencer.IsHoldemShowdownRevealed(round, compact);
            bool boardAnimating = controller.Sequencer.IsHoldemRunoutAnimating(round, compact);

            var opponents = Box("poker-opponents");
            if (round == null)
            {
                foreach (var opponent in controller.Poker.Opponents)
                    opponents.Add(HoldemSeat(opponent.Name, opponent.Chips, null, null));
            }
            else
            {
                for (int index = 1; index < round.Seats.Count; index++)
                {
                    HoldemRound.Seat seat = round.Seats[index];
                    string status = (round.Result != null && !showdownOpen && !seat.Folded) ? "等待公共牌揭晓" : HoldemSeatStatus(round, index);
                    bool reveal = showdownOpen && !seat.Folded;
                    var panel = HoldemSeat(seat.Name, seat.Chips, status, reveal ? seat.Hole : null);
                    panel.EnableInClassList("poker-folded", seat.Folded);
                    opponents.Add(panel);
                }
            }
            stage.Add(opponents);

            var board = Box("poker-board");
            string street = round == null ? "公共牌" :
                visibleBoard == 0 ? "翻牌前" :
                visibleBoard < 3 ? $"翻牌揭晓中 ({visibleBoard}/3)" :
                visibleBoard == 3 ? "翻牌" :
                visibleBoard == 4 ? "转牌" :
                showdownOpen ? "摊牌" : "河牌";
            board.Add(Txt(street + "  ·  底池 " + PokerAmount(round?.Pot ?? 0), "poker-board-title"));
            var cards = Box("poker-cards");
            for (int index = 0; index < 5; index++)
            {
                if (round != null && index < visibleBoard)
                {
                    var fc = FaceCard(round.Board[index]);
                    if (boardAnimating && index == visibleBoard - 1)
                        fc.AddToClassList("card-just-dealt");
                    cards.Add(fc);
                }
                else
                {
                    var empty = new VectorPlayingCard();
                    empty.SetEmptySlot();
                    cards.Add(empty);
                }
            }
            board.Add(cards);
            stage.Add(board);

            var player = Box("poker-player");
            var playerCards = Box("poker-cards");
            if (round != null)
            {
                for (int i = 0; i < round.Seats[0].Hole.Length; i++)
                {
                    playerCards.Add(i < visibleHole ? FaceCard(round.Seats[0].Hole[i]) : BackCard());
                }
            }
            player.Add(playerCards);
            (string playerNickname, int playerEmblem, int playerFrame, Texture2D playerAvatarTex, _, _) = GetActiveIdentity();
            var playerIdentity = Box("poker-player-identity");
            var playerAvatar = new CasinoAvatar(playerEmblem, playerFrame, playerAvatarTex);
            playerAvatar.AddToClassList("poker-player-avatar");
            playerIdentity.Add(playerAvatar);
            var playerCopy = Box("poker-player-copy");
            var playerNameLabel = Txt(playerNickname, "poker-player-name");
            playerNameLabel.name = "poker-player-name";
            playerCopy.Add(playerNameLabel);
            string playerStatus = round == null ? PokerAmount(controller.PokerHolding) :
                PokerAmount(round.Seats[0].Chips) + "  ·  " + HoldemSeatStatus(round, 0);
            playerCopy.Add(Txt("筹码 · " + playerStatus, "poker-seat-title"));
            playerIdentity.Add(playerCopy);
            player.Add(playerIdentity);
            if (round?.Result != null && (!boardAnimating || showdownOpen))
                player.Add(Txt(round.ResultDetail, "poker-seat-status"));
            stage.Add(player);
        }

        private VisualElement HoldemSeat(string name, long chips, string status, Card[] hole)
        {
            var seat = Box("poker-seat");
            CasinoPatron guest = controller.SeatedTable.Guests.FirstOrDefault(candidate => candidate.Name == name) ??
                controller.Floor.Patrons.FirstOrDefault(candidate => candidate.Name == name);
            if (guest != null)
                seat.Add(Avatar(guest.Number.ToString("00")));
            seat.Add(Txt(name, "poker-seat-title"));
            if (guest != null)
            {
                var personaTag = Txt(guest.PersonaLabel, "patron-persona-tag");
                personaTag.tooltip = guest.PersonaSummary;
                seat.Add(personaTag);
            }
            seat.Add(Txt(PokerAmount(chips), "poker-seat-chips"));
            var cards = Box("poker-cards");
            cards.Add(hole == null ? BackCard() : FaceCard(hole[0]));
            cards.Add(hole == null ? BackCard() : FaceCard(hole[1]));
            seat.Add(cards);
            seat.Add(Txt(status ?? string.Empty, "poker-seat-status"));
            return seat;
        }

        private static string HoldemSeatStatus(HoldemRound round, int index)
        {
            HoldemRound.Seat seat = round.Seats[index];
            if (round.Result != null)
            {
                if (seat.Folded)
                    return "已弃牌";
                string hand = seat.HandName.Length > 0 ? seat.HandName : "胜出";
                if (seat.Chips == 0)
                    return hand + (seat.Name == "你" ? " · 筹码用完" : " · 出局换座");
                return hand;
            }
            string position = index == round.Button ? "按钮" :
                index == round.BigBlindSeat ? "大盲" : index == round.SmallBlindSeat ? "小盲" : string.Empty;
            if (index == round.Turn)
                return position.Length > 0 ? position + " · 行动中" : "行动中";
            if (position.Length > 0 && seat.Status.StartsWith(position + " ", StringComparison.Ordinal))
                return seat.Status;
            return position.Length > 0 && seat.Status.Length > 0 ? position + " · " + seat.Status : position + seat.Status;
        }

        private void MountHoldemControls(VisualElement panel, PlayPanelMode mode)
        {
            pokerCheckCallBtn = null;
            pokerRaiseLabel = null;
            pokerRaiseField = null;
            pokerRaiseBtn = null;
            pokerAllInBtn = null;
            pokerFoldBtn = null;
            pokerStatusControlLabel = null;

            MountAdviceBox(panel);
            PokerStakes stakes = controller.SeatedTable.Stakes;
            panel.Add(Txt($"盲注 {stakes.SmallBlind:N0} / {stakes.BigBlind:N0} QM 币", "control-label"));

            switch (mode)
            {
                case PlayPanelMode.HoldemBroke:
                    panel.Add(Txt($"余额低于本桌最低 {stakes.Minimum:N0} QM 币，无法开始下一手。", "table-feedback"));
                    panel.Add(Btn("离开牌桌", controller.ReturnToFloor, "button-secondary table-action", "poker-leave-table"));
                    return;

                case PlayPanelMode.HoldemAwaitingNext:
                    pokerStatusControlLabel = Txt(string.Empty, "control-label");
                    panel.Add(pokerStatusControlLabel);
                    panel.Add(Btn("开始下一手", controller.StartNextHoldemHand, "button-primary table-action", "poker-next-hand"));
                    panel.Add(Btn("离开牌桌", controller.ReturnToFloor, "button-secondary table-action", "poker-leave-table"));
                    return;

                case PlayPanelMode.HoldemRecruiting:
                case PlayPanelMode.HoldemOtherTurn:
                    pokerStatusControlLabel = Txt(string.Empty, "control-label");
                    panel.Add(pokerStatusControlLabel);
                    return;

                case PlayPanelMode.HoldemPlayerTurn:
                    pokerCheckCallBtn = Btn(string.Empty, () =>
                    {
                        HoldemRound r = controller.PlayerPokerRound;
                        if (r != null)
                            controller.ActHoldem(r.ToCall == 0 ? HoldemAction.Check : HoldemAction.Call);
                    }, "button-primary table-action", "poker-check-call");
                    panel.Add(pokerCheckCallBtn);

                    pokerRaiseLabel = Txt(string.Empty, "control-label");
                    pokerRaiseField = PositiveIntegerField("poker-raise-amount", stakes.BigBlind, "下注 / 加至");
                    pokerRaiseField.RegisterValueChangedCallback(_ => raiseDraft = pokerRaiseField.value);
                    long CommittedAmount()
                    {
                        HoldemRound r = controller.PlayerPokerRound;
                        if (r == null || !r.CanRaise)
                            return 0;
                        long min = r.MinimumRaiseTo * WagerLimits.ChipSize;
                        long max = r.MaximumRaiseTo * WagerLimits.ChipSize;
                        long requested = long.TryParse(pokerRaiseField.value, NumberStyles.None, CultureInfo.InvariantCulture, out long parsed)
                            ? parsed : min;
                        long legal = (long)Math.Max(min, WagerLimits.NearestChip(Math.Min(requested, max)));
                        string text = legal.ToString(CultureInfo.InvariantCulture);
                        if (raiseDraft != null)
                            raiseDraft = text;
                        pokerRaiseField.SetValueWithoutNotify(text);
                        return legal / WagerLimits.ChipSize;
                    }

                    BindAmountCommit(pokerRaiseField, () =>
                    {
                        HoldemRound r = controller.PlayerPokerRound;
                        if (r == null || !r.CanRaise)
                            return;
                        int rev = r.Revision;
                        long chips = CommittedAmount();
                        if (raiseDraft != null)
                            controller.PreviewHoldemRaise(r, rev, chips);
                    });

                    pokerRaiseBtn = Btn("确认下注 / 加注", () =>
                    {
                        HoldemRound r = controller.PlayerPokerRound;
                        if (r != null && r.CanRaise)
                            controller.ActHoldem(HoldemAction.Raise, CommittedAmount());
                    }, "button-secondary table-action", "poker-raise");

                    pokerAllInBtn = Btn(string.Empty, () =>
                    {
                        HoldemRound r = controller.PlayerPokerRound;
                        if (r != null && r.CanRaise)
                            controller.ActHoldem(HoldemAction.Raise, r.MaximumRaiseTo);
                    }, "button-secondary table-action", "poker-all-in");

                    panel.Add(pokerRaiseLabel);
                    panel.Add(pokerRaiseField);
                    panel.Add(pokerRaiseBtn);
                    panel.Add(pokerAllInBtn);

                    pokerFoldBtn = Btn("弃牌", () => controller.ActHoldem(HoldemAction.Fold), "button-danger table-action", "poker-fold");
                    panel.Add(pokerFoldBtn);
                    MountOddsBox(panel);
                    return;
            }
        }

        private void UpdateHoldemControls(PlayPanelMode mode)
        {
            UpdateAdviceBox();
            HoldemRound round = controller.PlayerPokerRound;

            switch (mode)
            {
                case PlayPanelMode.HoldemAwaitingNext:
                    if (pokerStatusControlLabel != null)
                        pokerStatusControlLabel.text = $"可用筹码 · {PokerAmount(controller.PokerHolding)}";
                    return;

                case PlayPanelMode.HoldemRecruiting:
                    if (pokerStatusControlLabel != null)
                        pokerStatusControlLabel.text = $"携带全部资金 · {PokerAmount(controller.PokerHolding)}（盲注与下注直接从右上角扣除）";
                    return;

                case PlayPanelMode.HoldemOtherTurn:
                    if (pokerStatusControlLabel != null && round != null)
                        pokerStatusControlLabel.text = round.Turn < 0 || round.Turn == 0
                            ? "等待牌面揭晓…"
                            : $"等 {round.Seats[round.Turn].Name} 行动";
                    return;

                case PlayPanelMode.HoldemPlayerTurn:
                    if (round == null)
                        return;
                    string actionKey = round.ToCall == 0 ? HoldemAction.Check.ToString() : HoldemAction.Call.ToString();
                    pokerCheckCallBtn.text = round.ToCall == 0 ? "过牌" : "跟注 · " + PokerAmount(round.ToCall);
                    pokerCheckCallBtn.EnableInClassList("poker-advised", IsRecommended(actionKey));

                    bool canRaise = round.CanRaise;
                    pokerRaiseLabel.style.display = canRaise ? DisplayStyle.Flex : DisplayStyle.None;
                    pokerRaiseField.style.display = canRaise ? DisplayStyle.Flex : DisplayStyle.None;
                    pokerRaiseBtn.style.display = canRaise ? DisplayStyle.Flex : DisplayStyle.None;
                    pokerAllInBtn.style.display = canRaise ? DisplayStyle.Flex : DisplayStyle.None;

                    if (canRaise)
                    {
                        long minimum = round.MinimumRaiseTo * WagerLimits.ChipSize;
                        long maximum = round.MaximumRaiseTo * WagerLimits.ChipSize;
                        if (raiseDraftHand != round || raiseDraftRevision != round.Revision)
                        {
                            raiseDraftHand = round;
                            raiseDraftRevision = round.Revision;
                            raiseDraft = null;
                        }
                        pokerRaiseLabel.text = "本轮总注额 · 最低 " + CoinAmount(minimum);
                        if (raiseDraft == null && pokerRaiseField.focusController?.focusedElement != pokerRaiseField)
                        {
                            long suggested = IsRecommended("Raise") ? controller.HoldemSuggestedRaise * WagerLimits.ChipSize : minimum;
                            pokerRaiseField.SetValueWithoutNotify(Math.Max(minimum, suggested).ToString(CultureInfo.InvariantCulture));
                        }
                        pokerRaiseBtn.EnableInClassList("poker-advised", IsRecommended("Raise"));
                        pokerAllInBtn.text = "全押 · " + CoinAmount(maximum);
                        pokerAllInBtn.EnableInClassList("poker-advised", IsRecommended("AllIn"));
                    }

                    pokerFoldBtn.EnableInClassList("poker-advised", IsRecommended("Fold"));
                    UpdateOddsBox(controller.HoldemOdds);
                    return;
            }
        }

        private static string PokerAmount(long chips) => CoinAmount(chips * (decimal)WagerLimits.ChipSize);
    }
}
