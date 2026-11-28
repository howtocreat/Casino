using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Casino
{
    public sealed partial class CasinoController
    {
        private HoldemRound analyzedHand;
        private int analyzedRevision;
        private long analyzedRaise;
        private HoldemRound customRaiseHand;
        private int customRaiseRevision;
        private long customRaise;
        private HoldemHints holdemHints;
        private CancellationTokenSource hintCancellation;
        private bool holdemAnalysisFailed;

        public bool ShowAdvisor => session.ShowAdvisor;
        public bool ShowOdds => session.ShowOdds;
        internal long HoldemSuggestedRaise => ShowAdvisor ? holdemHints?.SuggestedRaiseTo ?? 0 : 0;
        internal IReadOnlyList<string> HoldemOdds => holdemHints?.Odds ?? new[]
        {
            holdemAnalysisFailed ? "本轮无法计算模拟概率。" : "正在模拟本轮可用操作…"
        };

        public void SetShowAdvisor(bool show)
        {
            session.SetShowAdvisor(show);
            Notify();
        }

        public void SetShowOdds(bool show)
        {
            session.SetShowOdds(show);
            Notify();
        }

        internal void PreviewHoldemRaise(HoldemRound hand, int revision, long amount)
        {
            if (ActivePage != CasinoPage.Holdem || !Poker.InProgress || hand != Poker.Round || hand.Revision != revision)
                return;

            customRaiseHand = hand;
            customRaiseRevision = revision;
            customRaise = amount;
            RefreshHoldemHints();
        }

        private IReadOnlyDictionary<BaccaratBet, BetOdds> BaccaratOdds =>
            baccaratOdds ??= CardStrategy.BaccaratOdds(rules);

        private BlackjackOdds GetBlackjackOdds() => !IsBlackjackActive ? null :
            blackjackOdds ??= new BlackjackOdds(Blackjack.DealerCards[0].Rank, Blackjack.CopyPublicRankCounts());

        internal BetOdds GetBaccaratOdds(BaccaratBet bet) => BaccaratOdds[bet];

        internal static string BetKey<T>(TableBet<T> bet) where T : Enum => bet.Kind + "-" + bet.Label;

        private CardAdvice GetAdvice() => ActivePage switch
        {
            CasinoPage.Baccarat => TableOdds.Compare(BaccaratOdds.Select(option =>
                (option.Key.ToString(), CardStrategy.BaccaratOptionLabel(option.Key), option.Value)), SelectedBet),
            CasinoPage.Blackjack => blackjackAdvice ??= CardStrategy.Blackjack(Blackjack, GetBlackjackOdds()),
            CasinoPage.SicBo => TableOdds.Compare(CasinoRules.SicBoOptions.Select(bet =>
                (BetKey(bet), bet.Label, TableOdds.SicBoBetOdds(bet))), BetKey(SicBoSelection)),
            CasinoPage.Roulette => TableOdds.Compare(CasinoRules.RouletteOptions.Select(bet =>
                (BetKey(bet), bet.Label, TableOdds.RouletteBetOdds(bet))), BetKey(RouletteSelection)),
            CasinoPage.FanTan => AdditionalBetAdvice(GameKind.FanTan, TableOdds.ForFanTan),
            CasinoPage.Craps => CrapsAdvice(),
            CasinoPage.CasinoWar => pendingExtraPage == ActivePage && pendingExtra != null
                ? ExtraAdvice() : new CardAdvice("Main", "出注时优先：比牌", "首轮同点时，筹码足够可比较再战和退半注。两种后续选择的期望都高于单押同点。"),
            CasinoPage.StudPoker => ExtraAdvice(),
            CasinoPage.Holdem => Poker.InProgress && Poker.Round.Turn == 0
                ? holdemHints?.Advice ?? new CardAdvice(null, holdemAnalysisFailed ? "本轮无法生成建议" : "正在比较可用操作…", null)
                : new CardAdvice(null, Poker.InProgress ? "等待其他座位行动" :
                    AwaitingNextPokerHand ? "本手已结算" : "发牌后给出建议",
                    AwaitingNextPokerHand ? "查看桌面牌型与结算结果后，点击「开始下一手」继续。" : "轮到你时，用可见牌和当前筹码模拟可用操作。"),
            _ => null
        };

        private CardAdvice AdditionalBetAdvice(GameKind game, Func<TableOption, BetOdds> calculate) =>
            TableOdds.Compare(AdditionalCasinoRules.Options(game).Select(bet => (bet.Id, bet.Label, calculate(bet))), ExtraSelection);

        private CardAdvice CrapsAdvice()
        {
            if (pendingExtraPage != CasinoPage.Craps || pendingExtra == null)
                return AdditionalBetAdvice(GameKind.Craps, TableOdds.ForCraps);
            string note = pendingExtra.Actions.Any(action => action.Id == "Odds" && action.AdditionalWager <= Balance)
                ? "追加赔率注的期望接近 0。只继续掷骰可减少本局输赢波动。"
                : "赌桌会继续自动掷骰，直到本注达到结算条件。";
            return new CardAdvice(null, "等待桌台自动掷骰", note);
        }

        internal IReadOnlyList<string> BlackjackOddsText()
        {
            BlackjackOdds odds = GetBlackjackOdds();
            if (odds == null)
            {
                int[] ranks = rules.GetBlackjackUnseenRankCounts();
                int total = ranks.Sum();
                double natural = 2.0 * ranks[0] * ranks.Skip(9).Sum() / (total * (total - 1));
                return new[]
                {
                    $"按当前牌靴，玩家首两张为自然 21 的概率 {BetOdds.Percent(natural)}。",
                    "自然 21 胜净赔 3:2，普通胜净赔 1:1，同点退注。发牌后显示各行动的概率。"
                };
            }

            BlackjackPoints points = Blackjack.CurrentHand.Points;
            var lines = new List<string>
            {
                $"未见牌 {odds.UnseenCount} 张，含暗牌。庄家爆牌 {BetOdds.Percent(odds.DealerBust())}，要一张即爆 {BetOdds.Percent(odds.NextCardBust(points))}。",
                "停牌 · " + odds.Stand(points).Describe(),
                "要牌（后续按期望择要牌或停牌） · " + odds.Hit(points).Describe()
            };
            if (Blackjack.CanDouble)
                lines.Add("加倍 · " + odds.Double(points).Describe(2));
            if (Blackjack.CanSplit)
                lines.Add("分牌 · 追加一倍，两手分别结算。各手胜净赢 1 倍、同点退注、负亏 1 倍；整局结果随续牌和后续操作而变。");
            if (Blackjack.CanSurrender)
                lines.Add("投降 · 固定退回半注，净亏 0.5 倍。");
            if (Blackjack.Hands.Count > 1)
                lines.Add("以上为当前分手的单手估计。其余手继续抽牌会改变牌靴。");
            return lines;
        }

        private void RefreshHoldemHints()
        {
            if (IsRevealing || ActivePage != CasinoPage.Holdem || !Poker.InProgress || Poker.Round.Turn != 0 || !(ShowAdvisor || ShowOdds))
            {
                hintCancellation?.Cancel();
                hintCancellation = null;
                analyzedHand = null;
                holdemHints = null;
                return;
            }

            HoldemRound live = Poker.Round;
            long measureRaise = live == customRaiseHand && live.Revision == customRaiseRevision ? customRaise : 0;
            if (live == analyzedHand && analyzedRevision == live.Revision && analyzedRaise == measureRaise)
                return;
            hintCancellation?.Cancel();
            holdemHints = null;
            holdemAnalysisFailed = false;
            analyzedHand = live;
            analyzedRevision = live.Revision;
            analyzedRaise = measureRaise;
            HoldemRound snapshot = live.AdviceSnapshot();
            if (host == null)
            {
                holdemHints = HoldemAdvisor.Analyze(snapshot, CancellationToken.None, measureRaise);
                return;
            }
            var cancellation = new CancellationTokenSource();
            hintCancellation = cancellation;
            host.StartCoroutine(CompleteHoldemAnalysis(snapshot, measureRaise, cancellation));
        }

        private IEnumerator CompleteHoldemAnalysis(HoldemRound snapshot, long raiseTo, CancellationTokenSource cancellation)
        {
            Task<HoldemHints> task = Task.Run(() => HoldemAdvisor.Analyze(snapshot, cancellation.Token, raiseTo), cancellation.Token);
            while (!task.IsCompleted)
                yield return null;

            if (hintCancellation == cancellation)
            {
                hintCancellation = null;
                holdemAnalysisFailed = task.IsFaulted;
                if (task.Status == TaskStatus.RanToCompletion)
                    holdemHints = task.Result;
                if (task.IsFaulted)
                    Debug.LogWarning("Hold'em analysis failed: " + task.Exception.GetBaseException().Message);
                Notify();
            }
            else if (task.IsFaulted)
            {
                Debug.LogWarning("Superseded Hold'em analysis failed: " + task.Exception.GetBaseException().Message);
            }
            cancellation.Dispose();
        }
    }
}
