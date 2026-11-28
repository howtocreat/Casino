using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Casino
{
    public sealed partial class CasinoController
    {
        private readonly MonoBehaviour host;
        private readonly Session session;
        private readonly Dictionary<CasinoPage, int> wagers = new Dictionary<CasinoPage, int>();
        private readonly Dictionary<CasinoPage, string> extraSelections = new Dictionary<CasinoPage, string>();
        private readonly Dictionary<CasinoPage, AdditionalRound> extraRounds = new Dictionary<CasinoPage, AdditionalRound>();
        private CasinoRules rules => SeatedTable.Rules;
        private BaccaratBet baccaratBet = BaccaratBet.Player;
        private AdditionalRound pendingExtra;
        private CasinoPage pendingExtraPage;
        private CasinoTable soloTable;
        private Action queuedDeal;
        private int queuedWager;
        private double soloAt;
        private BlackjackRound soloBlackjack;
        private IReadOnlyDictionary<BaccaratBet, BetOdds> baccaratOdds;
        private CardAdvice blackjackAdvice;
        private BlackjackOdds blackjackOdds;
        private CardAdvice advice;

        public event Action Changed;

        public CasinoPage ActivePage { get; private set; }
        public int GiftCodeAmount => Session.GiftChips;
        public decimal Balance => session.Balance - ReservedWager;
        public int MinimumWager => WagerLimits.Minimum(ActivePage);
        public int SelectedWager => WagerLimits.Normalize(
            wagers.TryGetValue(ActivePage, out int wager) ? wager : Math.Max(MinimumWager, 50),
            MinimumWager, WagerLimits.AvailableChips(Balance));
        public bool CanPlay => SeatedTable != null && ActivePage != CasinoPage.Holdem && Balance >= SelectedWager &&
            (SeatedTable.IsCommunal ? SeatedTable.CanBet(FloorTime) : soloTable == null);
        public string SelectedBet => baccaratBet.ToString();
        public TableBet<SicBoBet> SicBoSelection { get; private set; } = CasinoRules.SicBoOptions[0];
        public TableBet<RouletteBet> RouletteSelection { get; private set; } = CasinoRules.RouletteOptions[0];
        public string ExtraSelection => extraSelections.TryGetValue(ActivePage, out string selection)
            ? selection : AdditionalCasinoRules.Options(ExtraGame(ActivePage)).FirstOrDefault()?.Id;
        public string GiftFeedback { get; private set; } = string.Empty;
        public string TableFeedback { get; private set; } = string.Empty;
        public bool CompactAnimations => session.CompactAnimations;
        public bool ShowTips => session.ShowTips;
        public bool IsRevealing { get; private set; }
        public bool IsBlackjackActive => SeatedTable != null && SeatedTable == soloTable && soloBlackjack?.IsFinished == false;
        public bool HasPendingRound => IsBlackjackActive || SeatedTable != null && SeatedTable == soloTable && pendingExtra != null ||
            Poker?.InProgress == true;
        public CasinoPage PendingPage => IsBlackjackActive ? CasinoPage.Blackjack :
            Poker?.InProgress == true ? CasinoPage.Holdem : pendingExtraPage;
        public bool CanDoubleBlackjack => Blackjack?.CanDouble == true;
        public bool CanSplitBlackjack => Blackjack?.CanSplit == true;
        public bool CanSurrenderBlackjack => Blackjack?.CanSurrender == true;
        public BaccaratRound Baccarat { get; private set; }
        public BlackjackRound Blackjack { get; private set; }
        public SicBoRound SicBo { get; private set; }
        public RouletteRound Roulette { get; private set; }
        public AdditionalRound ExtraRound => extraRounds.TryGetValue(ActivePage, out AdditionalRound round) ? round : null;
        public string AdviceTitle => "AI 策略助手";
        public string AdviceText => advice?.Summary;
        public string AdviceDetails => advice?.Details;
        public string AdviceChoiceKey => advice?.Choice;
        public IReadOnlyList<RoundRecord> Records => session.Rounds;
        public int RoundsPlayed => session.Rounds.Count;
        public int Wins => session.Wins;
        public int Losses => session.Losses;
        public int Pushes => session.Pushes;
        public decimal NetProfit => session.NetProfit;
        public decimal TotalWagered => session.TotalWagered;

        // Only chips actually committed to the pot are deducted from the top-right QM balance during a hand.
        private decimal PokerReserved => playerPokerTable?.Poker.InProgress == true
            ? playerPokerTable.Poker.Round.Seats[0].TotalBet * (decimal)WagerLimits.ChipSize
            : 0m;
        private decimal ReservedWager => pendingShared.Sum(table => table.PlayerReserved) + PokerReserved +
            (soloBlackjack?.ReservedWager ?? slotSpin?.Result.Wager ?? pendingExtra?.ReservedWager ?? queuedWager);

        internal CasinoController(MonoBehaviour host, string saveDirectory, int? floorSeed = null)
        {
            this.host = host;
            Floor = new CasinoFloor(floorSeed);
            session = new Session(saveDirectory);
            ObservedTable = Floor.Tables[0];
        }

        public void Navigate(CasinoPage page)
        {
            if (page == ActivePage || !Enum.IsDefined(typeof(CasinoPage), page))
                return;

            CasinoTable table = Floor.Tables.Where(candidate => CasinoFloor.PageFor(candidate.Game) == page)
                .OrderByDescending(candidate => candidate.UnclaimedProfit > 0)
                .ThenByDescending(candidate => candidate.Stakes == null || candidate.Stakes.Admits(Balance + candidate.UnclaimedProfit))
                .ThenByDescending(candidate => candidate.Minimum).FirstOrDefault();
            if (table != null || page == CasinoPage.Floor)
            {
                ObserveTable(table ?? SeatedTable ?? ObservedTable);
                return;
            }
            LeaveSeat();
            CancelReservation();
            ActivePage = page;
            TableFeedback = string.Empty;
            Notify();
        }

        public void Redeem(string code)
        {
            if (!string.Equals(code?.Trim(), "777", StringComparison.Ordinal))
                GiftFeedback = "赠码无效，请检查后重试。";
            else
            {
                session.Credit(GiftCodeAmount);
                RefreshBalance();
                GiftFeedback = $"已到账 {GiftCodeAmount} QM 币。";
            }
            Notify();
        }

        public void SelectWager(decimal wager)
        {
            if (wager <= 0 || MinimumWager == 0 || ActivePage == CasinoPage.Holdem || IsRevealing || HasPendingRound)
                return;

            wagers[ActivePage] = WagerLimits.Normalize(wager, MinimumWager, WagerLimits.AvailableChips(Balance));
        }

        public void SelectBet(string choice)
        {
            if (ActivePage != CasinoPage.Baccarat || IsRevealing || HasPendingRound ||
                !Enum.TryParse(choice, true, out BaccaratBet bet) || bet == baccaratBet ||
                !string.Equals(bet.ToString(), choice, StringComparison.OrdinalIgnoreCase))
                return;

            baccaratBet = bet;
            Notify();
        }

        public void SelectSicBo(TableBet<SicBoBet> option)
        {
            if (ActivePage != CasinoPage.SicBo || IsRevealing || HasPendingRound ||
                ReferenceEquals(option, SicBoSelection) || !CasinoRules.SicBoOptions.Contains(option))
                return;

            SicBoSelection = option;
            Notify();
        }

        public void SelectRoulette(TableBet<RouletteBet> option)
        {
            if (ActivePage != CasinoPage.Roulette || IsRevealing || HasPendingRound ||
                ReferenceEquals(option, RouletteSelection) || !CasinoRules.RouletteOptions.Contains(option))
                return;

            RouletteSelection = option;
            Notify();
        }

        public void SelectExtra(string id)
        {
            if (IsRevealing || HasPendingRound || ExtraSelection == id ||
                !AdditionalCasinoRules.Options(ExtraGame(ActivePage)).Any(choice => choice.Id == id))
                return;

            extraSelections[ActivePage] = id;
            Notify();
        }

        public void Play()
        {
            if (!CanPlay)
                return;
            int wager = SelectedWager;
            if (SeatedTable.IsCommunal)
            {
                PlaceSharedBet(wager);
                return;
            }

            CasinoPage page = ActivePage;
            string choice = ExtraSelection;
            queuedDeal = page switch
            {
                CasinoPage.Blackjack => () => DealBlackjack(wager),
                CasinoPage.Slots => () => StartSlots(wager),
                _ => () => StartExtra(page, wager, choice)
            };
            soloTable = SeatedTable;
            queuedWager = wager;
            soloAt = Math.Max(FloorTime, soloTable.NextAt) + 0.6;
            soloTable.StartSoloPlayerRound();
            IsRevealing = true;
            TableFeedback = "已下注 · 等待开局";
            Notify();
        }

        public void Hit() => ActBlackjack(round => round.Hit());
        public void Stand() => ActBlackjack(round => round.Stand());

        public void DoubleBlackjack()
        {
            if (CanDoubleBlackjack)
                ActBlackjack(round => round.Double());
        }

        public void SplitBlackjack()
        {
            if (CanSplitBlackjack)
                ActBlackjack(round => round.Split());
        }

        public void SurrenderBlackjack()
        {
            if (CanSurrenderBlackjack)
                ActBlackjack(round => round.Surrender());
        }

        public void ActExtra(string id)
        {
            if (IsRevealing || pendingExtra == null || ActivePage != pendingExtraPage)
                return;

            TableOption action = pendingExtra.Actions.FirstOrDefault(item => item.Id == id);
            if (action == null || action.AdditionalWager > Balance)
                return;

            if (pendingExtra.Game == GameKind.Craps && id == "Roll")
                return;
            CompleteExtraAction(id);
            Notify();
        }

        public void SetAnimations(bool compact)
        {
            session.SetAnimations(compact);
            Notify();
        }

        public void SetShowTips(bool show)
        {
            session.SetShowTips(show);
            Notify();
        }

        private void StepSolo(double now)
        {
            if (soloTable == null || now < soloAt)
                return;
            if (queuedDeal != null)
            {
                Action deal = queuedDeal;
                queuedDeal = null;
                queuedWager = 0;
                IsRevealing = false;
                deal();
                return;
            }

            if (slotSpin != null)
            {
                SettleSlots(slotSpin);
            }
            else if (soloBlackjack != null)
            {
                soloBlackjack.Stand();
                SettleBlackjackIfFinished();
            }
            else if (pendingExtra != null)
            {
                string action = pendingExtra.Game == GameKind.Craps ? "Roll" : pendingExtra.Actions.Last().Id;
                CompleteExtraAction(action);
            }
        }

        private void DealBlackjack(int wager)
        {
            soloBlackjack = soloTable.Rules.StartBlackjack(wager, Balance);
            soloTable.PublicRound = soloBlackjack;
            if (soloTable == SeatedTable)
                Blackjack = soloBlackjack;
            SettleBlackjackIfFinished();
        }

        private void ActBlackjack(Action<BlackjackRound> action)
        {
            if (ActivePage != CasinoPage.Blackjack || !IsBlackjackActive || IsRevealing)
                return;

            action(soloBlackjack);
            SettleBlackjackIfFinished();
            Notify();
        }

        private void SettleBlackjackIfFinished()
        {
            blackjackAdvice = null;
            blackjackOdds = null;
            if (!soloBlackjack.IsFinished)
            {
                soloAt = FloorTime + (soloTable == SeatedTable ? 25 : 0.3);
                soloTable.RosterChanged();
                if (soloTable == SeatedTable)
                    TableFeedback = string.Empty;
                return;
            }

            BlackjackRound round = soloBlackjack;
            soloBlackjack = null;
            string player = round.PlayerNatural ? "自然 21" : string.Join(" / ", round.Hands.Select(hand => hand.Score));
            string dealer = round.DealerNatural ? "自然 21" : round.DealerScore.ToString();
            RecordSolo(round.Result, $"{round.Hands.Count} 手", $"玩家 {player} · 庄家 {dealer}");
        }

        private void StartExtra(CasinoPage page, int wager, string choice)
        {
            pendingExtra = soloTable.ExtraRules.Start(ExtraGame(page), wager, choice);
            pendingExtraPage = page;
            soloTable.PublicRound = pendingExtra;
            if (soloTable == SeatedTable)
                extraRounds[page] = pendingExtra;
            SettleExtraIfFinished();
        }

        private void CompleteExtraAction(string id)
        {
            pendingExtra.Act(id);
            SettleExtraIfFinished();
        }

        private void SettleExtraIfFinished()
        {
            if (pendingExtra.Result == null)
            {
                soloAt = FloorTime + (pendingExtra.Game == GameKind.Craps ? 4 : soloTable == SeatedTable ? 25 : 0.3);
                soloTable.RosterChanged();
                if (soloTable == SeatedTable)
                    TableFeedback = string.Empty;
                return;
            }

            AdditionalRound round = pendingExtra;
            pendingExtra = null;
            string result = string.IsNullOrWhiteSpace(round.Description) ? round.Heading : round.Description;
            RecordSolo(round.Result, round.Choice.Label, result);
        }

        private void RecordSolo(RoundResult round, string choice, string result)
        {
            CasinoTable table = soloTable;
            soloTable = null;
            table.CompleteSoloPlayerRound(round, result, FloorTime);
            Floor.RecordHouseProfit(table.Game, round.Profit);
            Record(table, round, choice, result);
        }

        private void Record(CasinoTable table, RoundResult round, string choice, string result)
        {
            bool holdWinnings = table != SeatedTable && round.Profit > 0;
            session.Record(round, choice, result, holdWinnings);
            if (holdWinnings)
                table.KeepWinnings(round.Profit);
            Floor.ReportWin("你", table, round.Profit, round.Wager, FloorTime);
            if (table != SeatedTable)
                return;
            TableFeedback = round.Outcome switch
            {
                RoundOutcome.Win => $"获胜 · +{round.Profit:0.##} QM 币",
                RoundOutcome.Loss => $"失利 · {round.Profit:0.##} QM 币",
                _ => "和局 · 退回本局押注"
            };
        }

        private CardAdvice ExtraAdvice()
        {
            AdditionalRound round = ExtraRound;
            if (round == null || round.Result != null || string.IsNullOrEmpty(round.RecommendedAction))
            {
                string details = ActivePage == CasinoPage.StudPoker
                    ? "比较加注比牌和弃牌，依据玩家五张牌与庄家明牌枚举。"
                    : "双方首牌同点时，比较挑战和退回半注的期望净值。";
                return new CardAdvice(null, "发牌后计算建议", details);
            }

            TableOption recommended = round.Actions.First(action => action.Id == round.RecommendedAction);
            if (recommended.AdditionalWager <= Balance)
                return new CardAdvice(recommended.Id, "期望值最高：" + recommended.Label, round.Advice);

            TableOption affordable = round.Actions.First(action => action.AdditionalWager <= Balance);
            return new CardAdvice(affordable.Id, "当前可选：" + affordable.Label, "QM 币余额不足以追加投注。\n" + round.Advice);
        }

        private void Notify()
        {
            RefreshHoldemHints();
            advice = IsRevealing || !ShowAdvisor ? null : GetAdvice();
            Changed?.Invoke();
        }

        private static string BaccaratName(BaccaratBet choice) => choice switch
        {
            BaccaratBet.Player => "闲",
            BaccaratBet.Banker => "庄",
            BaccaratBet.PlayerPair => "闲对子",
            BaccaratBet.BankerPair => "庄对子",
            _ => "和"
        };

        private static GameKind ExtraGame(CasinoPage page) => page switch
        {
            CasinoPage.Craps => GameKind.Craps,
            CasinoPage.StudPoker => GameKind.StudPoker,
            CasinoPage.FanTan => GameKind.FanTan,
            CasinoPage.CasinoWar => GameKind.CasinoWar,
            _ => GameKind.Baccarat
        };
    }
}
