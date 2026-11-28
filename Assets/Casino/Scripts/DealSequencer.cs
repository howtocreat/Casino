using System;
using System.Collections.Generic;
using UnityEngine;

namespace Casino
{
    public readonly struct ChipFlightState
    {
        public int Id { get; }
        public decimal Amount { get; }
        public bool ToPlayer { get; }
        public double StartedAt { get; }
        public double Duration { get; }

        public bool IsActive(double now) => Id > 0 && now >= StartedAt && now < StartedAt + Duration;

        public float Progress(double now) => Duration <= 0.001
            ? 1f
            : Mathf.Clamp01((float)((now - StartedAt) / Duration));

        public ChipFlightState(int id, decimal amount, bool toPlayer, double startedAt, double duration = 0.86)
        {
            Id = id;
            Amount = Math.Abs(amount);
            ToPlayer = toPlayer;
            StartedAt = startedAt;
            Duration = duration;
        }
    }

    /// <summary>
    /// Coordinates multi-step card dealing, roulette ball deceleration, Fan-Tan 4-by-4 jade bead sweeps,
    /// dice tumbles, Hold'em street reveals, and winner chip slides.
    /// Guarantees idempotent single-execution settlement and immediate safe cleanup when switching pages,
    /// leaving a table, or toggling Compact Animations.
    /// </summary>
    public sealed class DealSequencer
    {
        private sealed class ScheduledCue
        {
            public double At;
            public Action Callback;
            public bool Fired;
        }

        private sealed class ActiveSequence
        {
            public int Id;
            public GameKind Game;
            public CasinoTable Table;
            public double StartedAt;
            public double EndsAt;
            public decimal ReservedAmount;
            public string StatusCaption = string.Empty;
            public readonly List<ScheduledCue> Cues = new List<ScheduledCue>();
            public Action OnCompleteOnce;
            public bool Settled;

            // Baccarat progressive state
            public BaccaratRound Baccarat;
            public int BaccaratPlayerVisible;
            public int BaccaratBankerVisible;

            // Blackjack progressive state
            public BlackjackRound Blackjack;
            public bool BlackjackOpening;
            public int BlackjackPlayerVisible;
            public int BlackjackDealerFaceUp;
            public bool BlackjackShowHoleBack;

            // Stud / War progressive state
            public AdditionalRound Extra;
            public int ExtraPlayerVisible;
            public int ExtraDealerVisible;
            public int ExtraDealerHiddenBacks;

            // Roulette deceleration state
            public RouletteRound Roulette;
            public bool RoulettePocketLanded;
            public int RouletteStartSlot;

            // Fan-Tan 4-bead sweep state
            public AdditionalRound FanTan;
            public bool FanTanCupLifted;
            public int FanTanSweptGroups;
            public int FanTanTotalGroups;
            public bool FanTanRemainderReady;

            // Dice tumble state (SicBo / Craps)
            public bool DiceTumbling;
            public int DiceCount;
            public int DiceSeed;

            public void ExecuteSettlementOnce()
            {
                if (Settled)
                    return;
                Settled = true;
                Action cb = OnCompleteOnce;
                OnCompleteOnce = null;
                cb?.Invoke();
            }
        }

        private readonly CasinoAudio audio;
        private readonly Action onVisualStepChanged;
        private readonly Action onAnimationFrame;
        private ActiveSequence current;
        private int nextSequenceId = 1;
        private int nextFlightId = 1;

        // Hold'em non-blocking street & showdown choreography
        private HoldemRound trackedHoldem;
        private int holdemHoleVisible = 2;
        private int holdemBoardVisible;
        private int holdemBoardScheduled;
        private double holdemLastScheduledTime;
        private bool holdemShowdownRevealed;
        private bool holdemShowdownScheduled;
        private bool holdemPendingWinSound;
        private decimal holdemPendingSlideProfit;
        private readonly List<ScheduledCue> holdemCues = new List<ScheduledCue>();

        public bool IsSequencing => current != null;
        public GameKind? SequencingGame => current?.Game;
        internal CasinoTable SequencingTable => current?.Table;
        public decimal ReservedInFlight => current != null && !current.Settled ? current.ReservedAmount : 0m;
        public string StatusCaption => current?.StatusCaption ?? string.Empty;
        public ChipFlightState LastChipFlight { get; private set; }
        public int VisualRevision { get; private set; }

        public bool HasActiveRealtimeVisuals =>
            current != null || holdemCues.Count > 0 || LastChipFlight.Id != 0;

        internal bool HasContinuousStageMotion => current != null && (current.Roulette != null || current.DiceTumbling);

        internal DealSequencer(CasinoAudio audio, Action onVisualStepChanged, Action onAnimationFrame)
        {
            this.audio = audio;
            this.onVisualStepChanged = onVisualStepChanged;
            this.onAnimationFrame = onAnimationFrame;
        }

        // === Queries for Progressive Stage Rendering ===

        public bool TryGetBaccaratState(out BaccaratRound round, out int playerVisible, out int bankerVisible, out string caption)
        {
            if (current?.Baccarat != null)
            {
                round = current.Baccarat;
                playerVisible = current.BaccaratPlayerVisible;
                bankerVisible = current.BaccaratBankerVisible;
                caption = current.StatusCaption;
                return true;
            }
            round = null;
            playerVisible = bankerVisible = 0;
            caption = string.Empty;
            return false;
        }

        public bool TryGetBlackjackState(out BlackjackRound round, out int playerVisible, out int dealerFaceUp, out bool showHoleBack, out string caption)
        {
            if (current?.Blackjack != null)
            {
                round = current.Blackjack;
                playerVisible = current.BlackjackPlayerVisible;
                dealerFaceUp = current.BlackjackDealerFaceUp;
                showHoleBack = current.BlackjackShowHoleBack;
                caption = current.StatusCaption;
                return true;
            }
            round = null;
            playerVisible = dealerFaceUp = 0;
            showHoleBack = false;
            caption = string.Empty;
            return false;
        }

        public bool TryGetExtraCardState(out AdditionalRound round, out int playerVisible, out int dealerVisible, out int dealerHiddenBacks)
        {
            if (current?.Extra != null)
            {
                round = current.Extra;
                playerVisible = current.ExtraPlayerVisible;
                dealerVisible = current.ExtraDealerVisible;
                dealerHiddenBacks = current.ExtraDealerHiddenBacks;
                return true;
            }
            round = null;
            playerVisible = dealerVisible = dealerHiddenBacks = 0;
            return false;
        }

        public bool TryGetRouletteSpin(double now, out RouletteRound round, out float wheelDeg, out float ballAngleRad,
            out float ballRadiusPct, out bool pocketLanded)
        {
            if (current?.Roulette != null)
            {
                round = current.Roulette;
                pocketLanded = current.RoulettePocketLanded;
                double span = Math.Max(0.25, (current.EndsAt - 0.25) - current.StartedAt);
                float t = Mathf.Clamp01((float)((now - current.StartedAt) / span));
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);

                wheelDeg = easeOut * 540f;
                int targetIdx = CasinoView.WheelSlotIndex(round.Number);
                float targetAngle = targetIdx * Mathf.PI * 2f / 37f;
                float startAngle = (current.RouletteStartSlot * Mathf.PI * 2f / 37f) - Mathf.PI * 6f;
                ballAngleRad = Mathf.Lerp(startAngle, targetAngle, easeOut);
                ballRadiusPct = Mathf.Lerp(44.5f, 37.0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.12f)));
                return true;
            }
            round = null;
            wheelDeg = ballAngleRad = ballRadiusPct = 0f;
            pocketLanded = false;
            return false;
        }

        public bool TryGetFanTanSweep(out int totalBeads, out int remainder, out bool cupLifted,
            out int sweptGroups, out int remainingPile, out bool remainderReady)
        {
            if (current?.FanTan != null)
            {
                totalBeads = current.FanTan.FanTanTotalBeads;
                remainder = current.FanTan.FanTanRemainder;
                cupLifted = current.FanTanCupLifted;
                sweptGroups = current.FanTanSweptGroups;
                remainingPile = Math.Max(remainder, totalBeads - sweptGroups * 4);
                remainderReady = current.FanTanRemainderReady;
                return true;
            }
            totalBeads = remainder = sweptGroups = remainingPile = 0;
            cupLifted = remainderReady = false;
            return false;
        }

        public bool TryGetDiceTumble(double now, int dieIndex, out int face)
        {
            if (current != null && current.DiceTumbling)
            {
                int tick = Mathf.Max(0, Mathf.FloorToInt((float)((now - current.StartedAt) * 13.0)));
                int hash = unchecked((current.DiceSeed + 31 * dieIndex + 17 * tick) & 0x7FFFFFFF);
                face = (hash % 6) + 1;
                return true;
            }
            face = 0;
            return false;
        }

        internal int GetHoldemVisibleBoardCount(HoldemRound round, bool compact)
        {
            if (round == null)
                return 0;
            if (compact || trackedHoldem != round)
                return round.Board.Count;
            return Math.Min(round.Board.Count, holdemBoardVisible);
        }

        internal int GetHoldemVisibleHoleCount(HoldemRound round, bool compact)
        {
            if (round == null)
                return 0;
            if (compact || trackedHoldem != round)
                return 2;
            return holdemHoleVisible;
        }

        internal bool IsHoldemShowdownRevealed(HoldemRound round, bool compact)
        {
            if (round == null || !round.Showdown)
                return false;
            if (compact || trackedHoldem != round)
                return true;
            return holdemShowdownRevealed && holdemBoardVisible >= round.Board.Count;
        }

        internal bool IsHoldemRunoutAnimating(HoldemRound round, bool compact) =>
            !compact && round != null && trackedHoldem == round && holdemCues.Count > 0;

        // === Sequence Starters ===

        internal void StartBaccarat(CasinoTable table, BaccaratRound round, decimal reservedWager, double now, Action settleOnce)
        {
            FlushCurrentAndSettle();
            var seq = CreateSequence(GameKind.Baccarat, table, now, reservedWager, settleOnce);
            seq.Baccarat = round;
            seq.StatusCaption = "发牌中 · 闲庄首两张牌";

            AddCue(seq, now + 0.04, () =>
            {
                seq.BaccaratPlayerVisible = 1;
                audio?.Play(CasinoSoundCue.CardDeal, 0.9f);
            });
            AddCue(seq, now + 0.34, () =>
            {
                seq.BaccaratBankerVisible = 1;
                audio?.Play(CasinoSoundCue.CardFlip, 0.88f);
            });
            AddCue(seq, now + 0.64, () =>
            {
                seq.BaccaratPlayerVisible = 2;
                audio?.Play(CasinoSoundCue.CardFlip, 0.90f);
            });
            AddCue(seq, now + 0.94, () =>
            {
                seq.BaccaratBankerVisible = 2;
                audio?.Play(CasinoSoundCue.CardFlip, 0.92f);
                bool natural = round.PlayerCards.Count == 2 && round.BankerCards.Count == 2 &&
                               (round.PlayerScore >= 8 || round.BankerScore >= 8);
                seq.StatusCaption = natural ? "例牌定胜负！" : "核对庄闲两张点数…";
            });

            double cursor = now + 1.28;
            if (round.PlayerCards.Count > 2)
            {
                AddCue(seq, cursor, () => seq.StatusCaption = "闲家补第三张牌…");
                cursor += 0.28;
                AddCue(seq, cursor, () =>
                {
                    seq.BaccaratPlayerVisible = 3;
                    audio?.Play(CasinoSoundCue.CardDeal, 0.95f);
                    audio?.Play(CasinoSoundCue.CardFlip, 0.85f);
                });
                cursor += 0.36;
            }

            if (round.BankerCards.Count > 2)
            {
                AddCue(seq, cursor, () => seq.StatusCaption = "庄家补第三张牌…");
                cursor += 0.28;
                AddCue(seq, cursor, () =>
                {
                    seq.BaccaratBankerVisible = 3;
                    audio?.Play(CasinoSoundCue.CardDeal, 0.95f);
                    audio?.Play(CasinoSoundCue.CardFlip, 0.85f);
                });
                cursor += 0.36;
            }

            seq.EndsAt = cursor + 0.14;
            current = seq;
            BumpVisual();
        }

        internal void StartBlackjackOpening(CasinoTable table, BlackjackRound round, decimal reservedWager, double now, Action onReadyOrSettled)
        {
            FlushCurrentAndSettle();
            var seq = CreateSequence(GameKind.Blackjack, table, now, reservedWager, onReadyOrSettled);
            seq.Blackjack = round;
            seq.BlackjackOpening = true;
            seq.StatusCaption = "正在派发二十一点起手牌…";

            AddCue(seq, now + 0.04, () =>
            {
                seq.BlackjackPlayerVisible = 1;
                audio?.Play(CasinoSoundCue.CardDeal, 0.90f);
            });
            AddCue(seq, now + 0.26, () =>
            {
                seq.BlackjackDealerFaceUp = 1;
                audio?.Play(CasinoSoundCue.CardDeal, 0.86f);
            });
            AddCue(seq, now + 0.48, () =>
            {
                seq.BlackjackPlayerVisible = 2;
                audio?.Play(CasinoSoundCue.CardFlip, 0.92f);
            });
            AddCue(seq, now + 0.68, () =>
            {
                seq.BlackjackShowHoleBack = true;
                audio?.Play(CasinoSoundCue.CardDeal, 0.84f);
            });

            double end = now + 0.76;
            if (round.IsFinished)
            {
                AddCue(seq, now + 0.98, () =>
                {
                    seq.BlackjackShowHoleBack = false;
                    seq.BlackjackDealerFaceUp = round.DealerCards.Count;
                    seq.StatusCaption = round.PlayerNatural ? "黑杰克自然 21 点！" : "庄家自然 21 点！";
                    audio?.Play(CasinoSoundCue.CardFlip, 0.95f);
                });
                end = now + 1.28;
            }

            seq.EndsAt = end;
            current = seq;
            BumpVisual();
        }

        internal void StartBlackjackDealerReveal(CasinoTable table, BlackjackRound round, double now, Action settleOnce)
        {
            FlushCurrentAndSettle();
            var seq = CreateSequence(GameKind.Blackjack, table, now, round.ReservedWager, settleOnce);
            seq.Blackjack = round;
            seq.BlackjackOpening = false;
            seq.BlackjackPlayerVisible = 99;
            seq.BlackjackDealerFaceUp = 1;
            seq.BlackjackShowHoleBack = true;
            seq.StatusCaption = "庄家翻开暗牌…";

            double cursor = now + 0.16;
            AddCue(seq, cursor, () =>
            {
                seq.BlackjackShowHoleBack = false;
                seq.BlackjackDealerFaceUp = Math.Min(2, round.DealerCards.Count);
                audio?.Play(CasinoSoundCue.CardFlip, 0.92f);
            });
            cursor += 0.36;

            for (int idx = 2; idx < round.DealerCards.Count; idx++)
            {
                int visibleCount = idx + 1;
                AddCue(seq, cursor, () =>
                {
                    seq.StatusCaption = $"庄家补第 {visibleCount - 2} 张牌…";
                    seq.BlackjackDealerFaceUp = visibleCount;
                    audio?.Play(CasinoSoundCue.CardDeal, 0.88f);
                    audio?.Play(CasinoSoundCue.CardFlip, 0.85f);
                });
                cursor += 0.42;
            }

            seq.EndsAt = cursor + 0.12;
            current = seq;
            BumpVisual();
        }

        internal void StartRoulette(CasinoTable table, RouletteRound round, decimal reservedWager, double now, Action settleOnce)
        {
            FlushCurrentAndSettle();
            var seq = CreateSequence(GameKind.Roulette, table, now, reservedWager, settleOnce);
            seq.Roulette = round;
            seq.RouletteStartSlot = (round.Number * 7 + table.Rounds * 11) % 37;
            seq.StatusCaption = "象牙滚珠减速落袋中…";

            audio?.Play(CasinoSoundCue.RouletteSpin, 0.92f);
            AddCue(seq, now + 1.10, () => audio?.Play(CasinoSoundCue.ChipClink, 0.16f, 1.30f));
            AddCue(seq, now + 1.42, () => audio?.Play(CasinoSoundCue.ChipClink, 0.18f, 1.22f));
            AddCue(seq, now + 1.68, () =>
            {
                seq.RoulettePocketLanded = true;
                seq.StatusCaption = $"滚珠落定 · {round.Number} 号！";
                audio?.Play(CasinoSoundCue.ChipClink, 0.28f, 1.12f);
            });

            seq.EndsAt = now + 2.02;
            current = seq;
            BumpVisual();
        }

        internal void StartFanTan(CasinoTable table, AdditionalRound round, decimal reservedWager, double now, Action settleOnce)
        {
            FlushCurrentAndSettle();
            int totalBeads = round.FanTanTotalBeads;
            int rem = round.FanTanRemainder;
            int groups = Math.Max(1, (totalBeads - rem) / 4);

            var seq = CreateSequence(GameKind.FanTan, table, now, reservedWager, settleOnce);
            seq.FanTan = round;
            seq.FanTanTotalGroups = groups;
            seq.StatusCaption = "银盅揭启 · 准备四粒一拨…";

            AddCue(seq, now + 0.08, () =>
            {
                seq.FanTanCupLifted = true;
                seq.StatusCaption = $"银盅揭开（共 {totalBeads} 粒）· 竹拨点算中…";
                audio?.Play(CasinoSoundCue.CardFlip, 0.80f);
            });

            double stepInterval = Math.Clamp(1.45 / groups, 0.075, 0.22);
            double cursor = now + 0.30;
            for (int g = 1; g <= groups; g++)
            {
                int swept = g;
                int left = totalBeads - swept * 4;
                bool playClick = g == 1 || g == groups || g % 2 == 1;
                AddCue(seq, cursor, () =>
                {
                    seq.FanTanSweptGroups = swept;
                    seq.StatusCaption = $"竹拨四粒一组 · 已拨 {swept} 组（余 {left} 粒）";
                    if (playClick)
                        audio?.Play(CasinoSoundCue.ChipClink, 0.20f, 1.25f);
                });
                cursor += stepInterval;
            }

            AddCue(seq, cursor + 0.06, () =>
            {
                seq.FanTanRemainderReady = true;
                seq.StatusCaption = $"点算完毕 · 余 {rem} 番！";
                audio?.Play(CasinoSoundCue.ChipClink, 0.35f, 1.05f);
            });

            seq.EndsAt = cursor + 0.32;
            current = seq;
            BumpVisual();
        }

        internal void StartDiceRoll(CasinoTable table, GameKind game, decimal reservedWager, double now, Action settleOrReadyOnce)
        {
            FlushCurrentAndSettle();
            var seq = CreateSequence(game, table, now, reservedWager, settleOrReadyOnce);
            seq.DiceTumbling = true;
            seq.DiceCount = game == GameKind.SicBo ? 3 : 2;
            seq.DiceSeed = table.Id * 97 + table.Rounds * 31 + nextSequenceId;
            seq.StatusCaption = game == GameKind.SicBo ? "金盅摇骰中…" : "射手掷骰中…";

            audio?.Play(CasinoSoundCue.DiceShake, 0.92f);
            seq.EndsAt = now + 0.74;
            current = seq;
            BumpVisual();
        }

        internal void StartExtraCardDeal(CasinoTable table, AdditionalRound round, decimal reservedWager, bool isShowdownReveal, double now, Action settleOrReadyOnce)
        {
            FlushCurrentAndSettle();
            var seq = CreateSequence(round.Game, table, now, reservedWager, settleOrReadyOnce);
            seq.Extra = round;

            if (!isShowdownReveal)
            {
                int pTotal = round.PlayerCards.Count;
                int dVisible = round.DealerCards.Count;
                seq.ExtraDealerHiddenBacks = round.HiddenDealerCards;
                seq.StatusCaption = "正在派牌…";
                double cursor = now + 0.04;
                for (int i = 1; i <= pTotal; i++)
                {
                    int vis = i;
                    AddCue(seq, cursor, () =>
                    {
                        seq.ExtraPlayerVisible = vis;
                        audio?.Play(vis == pTotal ? CasinoSoundCue.CardFlip : CasinoSoundCue.CardDeal, 0.85f);
                    });
                    cursor += round.Game == GameKind.StudPoker ? 0.11 : 0.22;
                }
                if (dVisible > 0)
                {
                    AddCue(seq, cursor, () =>
                    {
                        seq.ExtraDealerVisible = dVisible;
                        audio?.Play(CasinoSoundCue.CardFlip, 0.90f);
                    });
                    cursor += 0.24;
                }
                seq.EndsAt = cursor + 0.08;
            }
            else
            {
                seq.ExtraPlayerVisible = round.PlayerCards.Count;
                seq.ExtraDealerVisible = 1;
                seq.ExtraDealerHiddenBacks = Math.Max(0, round.DealerCards.Count - 1);
                seq.StatusCaption = round.Game == GameKind.StudPoker ? "庄家逐张亮出底牌…" : "加注再战 · 亮牌比点…";
                double cursor = now + 0.12;
                for (int i = 2; i <= round.DealerCards.Count; i++)
                {
                    int vis = i;
                    int remHidden = Math.Max(0, round.DealerCards.Count - vis);
                    AddCue(seq, cursor, () =>
                    {
                        seq.ExtraDealerVisible = vis;
                        seq.ExtraDealerHiddenBacks = remHidden;
                        audio?.Play(CasinoSoundCue.CardFlip, 0.88f);
                    });
                    cursor += 0.18;
                }
                seq.EndsAt = cursor + 0.16;
            }

            current = seq;
            BumpVisual();
        }

        // === Hold'em Street & Showdown Tracking ===

        internal void BeginHoldemHand(HoldemRound round, double now, bool compact)
        {
            EndHoldemPresentation();
            trackedHoldem = round;
            if (round == null)
                return;

            if (compact)
            {
                holdemHoleVisible = 2;
                holdemBoardVisible = holdemBoardScheduled = round.Board.Count;
                holdemShowdownRevealed = round.Showdown;
                return;
            }

            holdemHoleVisible = 1;
            holdemBoardVisible = holdemBoardScheduled = 0;
            holdemShowdownRevealed = false;
            holdemLastScheduledTime = now + 0.22;
            holdemCues.Add(new ScheduledCue
            {
                At = now + 0.20,
                Callback = () =>
                {
                    holdemHoleVisible = 2;
                    audio?.Play(CasinoSoundCue.CardFlip, 0.78f);
                }
            });
            SyncHoldemProgress(round, now, compact: false);
            BumpVisual();
        }

        internal void EndHoldemPresentation()
        {
            holdemCues.Clear();
            trackedHoldem = null;
            holdemShowdownScheduled = false;
            holdemPendingWinSound = false;
            holdemPendingSlideProfit = 0m;
        }

        internal void SyncHoldemProgress(HoldemRound round, double now, bool compact, decimal? settledProfit = null)
        {
            if (round == null)
                return;

            if (trackedHoldem != round)
                BeginHoldemHand(round, now, compact);

            if (compact)
            {
                holdemCues.Clear();
                holdemHoleVisible = 2;
                holdemBoardVisible = holdemBoardScheduled = round.Board.Count;
                holdemShowdownRevealed = round.Showdown;
                return;
            }

            // If player acted, fast-forward any previous street's cards before scheduling the new street
            int targetTotal = round.Board.Count;
            double cursor = Math.Max(now, holdemLastScheduledTime);
            while (holdemBoardScheduled < targetTotal)
            {
                int nextCount = holdemBoardScheduled + 1;
                // Flop: 3 cards spaced 0.24s apart; Turn & River: suspense pause 0.36s before flip
                double delay = nextCount == 1 ? 0.14 : (nextCount <= 3 ? 0.25 : 0.38);
                cursor += delay;
                holdemCues.Add(new ScheduledCue
                {
                    At = cursor,
                    Callback = () =>
                    {
                        holdemBoardVisible = Math.Max(holdemBoardVisible, nextCount);
                        audio?.Play(CasinoSoundCue.CardFlip, 0.88f);
                    }
                });
                holdemBoardScheduled = nextCount;
            }
            holdemLastScheduledTime = cursor;

            if (settledProfit.HasValue)
            {
                holdemPendingSlideProfit = settledProfit.Value;
                holdemPendingWinSound = settledProfit.Value > 0m;
            }

            if (round.Result != null && !holdemShowdownRevealed && !holdemShowdownScheduled)
            {
                if (holdemBoardVisible >= round.Board.Count && holdemCues.Count == 0)
                {
                    FinishHoldemShowdownVisuals(now);
                }
                else
                {
                    double finishAt = Math.Max(now + 0.12, holdemLastScheduledTime + 0.24);
                    holdemShowdownScheduled = true;
                    holdemLastScheduledTime = finishAt;
                    holdemCues.Add(new ScheduledCue
                    {
                        At = finishAt,
                        Callback = () => FinishHoldemShowdownVisuals(finishAt)
                    });
                }
            }
        }

        private void FinishHoldemShowdownVisuals(double now)
        {
            holdemShowdownRevealed = true;
            if (trackedHoldem != null)
                holdemBoardVisible = trackedHoldem.Board.Count;
            if (holdemPendingWinSound)
            {
                holdemPendingWinSound = false;
                audio?.Play(CasinoSoundCue.WinChord);
            }
            if (holdemPendingSlideProfit != 0m)
            {
                decimal amt = holdemPendingSlideProfit;
                holdemPendingSlideProfit = 0m;
                TriggerChipFlight(amt, now);
            }
        }

        // === Tick, Flush & Safe Interruption ===

        public void TriggerChipFlight(decimal signedProfit, double now)
        {
            if (signedProfit == 0m)
                return;
            LastChipFlight = new ChipFlightState(nextFlightId++, Math.Abs(signedProfit), signedProfit > 0m, now);
            BumpVisual();
        }

        public void Tick(double now)
        {
            bool changed = false;

            if (holdemCues.Count > 0)
            {
                for (int i = 0; i < holdemCues.Count; i++)
                {
                    ScheduledCue cue = holdemCues[i];
                    if (!cue.Fired && now >= cue.At)
                    {
                        cue.Fired = true;
                        cue.Callback?.Invoke();
                        changed = true;
                    }
                }
                holdemCues.RemoveAll(c => c.Fired);
            }

            if (current != null)
            {
                ActiveSequence seq = current;
                for (int i = 0; i < seq.Cues.Count; i++)
                {
                    ScheduledCue cue = seq.Cues[i];
                    if (!cue.Fired && now >= cue.At)
                    {
                        cue.Fired = true;
                        cue.Callback?.Invoke();
                        changed = true;
                    }
                }

                if (now >= seq.EndsAt)
                {
                    current = null;
                    seq.ExecuteSettlementOnce();
                    changed = true;
                }
            }

            if (changed)
                BumpVisual();
            else if (HasContinuousStageMotion || LastChipFlight.Id != 0)
            {
                if (!LastChipFlight.IsActive(now))
                    LastChipFlight = default;
                onAnimationFrame?.Invoke();
            }
        }

        /// <summary>
        /// Immediately skips remaining suspense waits and executes any pending settlement at most once.
        /// Safe to call when toggling Compact Animations, changing pages, leaving a seat, or disposing.
        /// </summary>
        public void FlushCurrentAndSettle(bool notifyVisual = true)
        {
            if (holdemCues.Count > 0)
            {
                holdemCues.Clear();
                if (trackedHoldem != null)
                {
                    holdemHoleVisible = 2;
                    holdemBoardVisible = holdemBoardScheduled = trackedHoldem.Board.Count;
                    if (trackedHoldem.Result != null)
                        holdemShowdownRevealed = true;
                }
                holdemPendingWinSound = false;
                holdemPendingSlideProfit = 0m;
                holdemShowdownScheduled = false;
            }

            LastChipFlight = default;

            if (current == null)
            {
                if (notifyVisual)
                    BumpVisual();
                else
                    VisualRevision++;
                return;
            }

            ActiveSequence seq = current;
            current = null;
            seq.Cues.Clear();
            seq.ExecuteSettlementOnce();
            if (notifyVisual)
                BumpVisual();
            else
                VisualRevision++;
        }

        private ActiveSequence CreateSequence(GameKind game, CasinoTable table, double now, decimal reservedWager, Action onCompleteOnce)
        {
            return new ActiveSequence
            {
                Id = nextSequenceId++,
                Game = game,
                Table = table,
                StartedAt = now,
                EndsAt = now + 0.5,
                ReservedAmount = Math.Max(0m, reservedWager),
                OnCompleteOnce = onCompleteOnce
            };
        }

        private static void AddCue(ActiveSequence seq, double at, Action callback) =>
            seq.Cues.Add(new ScheduledCue { At = at, Callback = callback });

        private void BumpVisual()
        {
            VisualRevision++;
            onVisualStepChanged?.Invoke();
        }
    }
}
