using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Casino
{
    public sealed partial class CasinoController : IDisposable
    {
        public const int DefaultWindowWidth = 1440;
        public const int DefaultWindowHeight = 900;

        private readonly MonoBehaviour host;
        private readonly string saveDirectory;
        private readonly Session session;
        private Vector2Int lastWindowSize = new Vector2Int(DefaultWindowWidth, DefaultWindowHeight);
        private float ignoreScreenSyncUntil;
        private readonly Dictionary<CasinoPage, int> wagers = new Dictionary<CasinoPage, int>();
        private readonly Dictionary<CasinoPage, string> extraSelections = new Dictionary<CasinoPage, string>();
        private readonly Dictionary<CasinoPage, AdditionalRound> extraRounds = new Dictionary<CasinoPage, AdditionalRound>();
        private readonly Dictionary<GameKind, IReadOnlyList<HouseBet>> lastSharedBets = new Dictionary<GameKind, IReadOnlyList<HouseBet>>();
        private readonly Dictionary<CasinoPage, (int Wager, string ExtraId)> lastSoloBets = new Dictionary<CasinoPage, (int, string)>();
        private CasinoRules rules => SeatedTable.Rules;
        private BaccaratBet baccaratBet = BaccaratBet.Player;
        private AdditionalRound pendingExtra;
        private CasinoPage pendingExtraPage;
        private CasinoTable soloTable;
        private Action queuedDeal;
        private int queuedWager;
        private bool isQueuedReveal;
        private double soloAt;
        private BlackjackRound soloBlackjack;
        private IReadOnlyDictionary<BaccaratBet, BetOdds> baccaratOdds;
        private CardAdvice blackjackAdvice;
        private BlackjackOdds blackjackOdds;
        private CardAdvice advice;
        private bool soloPresentation = true;

        public event Action Changed;
        internal event Action<RoundResult> SoloRoundRecorded;
        internal event Action HonorToastChanged;
        internal event Action AnimationFrame;
        internal Action ExternalHonorsReset;

        public CasinoAudio Audio { get; }
        public AchievementTracker Achievements { get; }
        public DealSequencer Sequencer { get; }
        public AchievementDefinition ActiveHonorToast { get; private set; }
        public double HonorToastEndsAt { get; private set; }
        public CasinoPage ActivePage { get; private set; }
        public int GiftCodeAmount => Session.GiftChips;
        public decimal Balance => session.Balance - ReservedWager;
        public int MinimumWager => WagerLimits.Minimum(ActivePage);
        public int SelectedChip { get; private set; } = 100;
        public int SelectedWager => WagerLimits.Normalize(
            wagers.TryGetValue(ActivePage, out int wager) ? wager : Math.Max(MinimumWager, 50),
            MinimumWager, WagerLimits.AvailableChips(Balance));
        public bool CanPlay => SeatedTable != null && ActivePage != CasinoPage.Holdem && !IsRevealing && Balance >= SelectedWager &&
            (SeatedTable.IsCommunal ? SeatedTable.CanBet(FloorTime) && SeatedTable.PlayerBetRoom >= SelectedWager : soloTable == null);
        public string SelectedBet => baccaratBet.ToString();
        public TableBet<SicBoBet> SicBoSelection { get; private set; } = CasinoRules.SicBoOptions[0];
        public TableBet<RouletteBet> RouletteSelection { get; private set; } = CasinoRules.RouletteOptions[0];
        public string ExtraSelection => extraSelections.TryGetValue(ActivePage, out string selection)
            ? selection : AdditionalCasinoRules.Options(ExtraGame(ActivePage)).FirstOrDefault()?.Id;
        public string GiftFeedback { get; private set; } = string.Empty;
        public string TableFeedback { get; private set; } = string.Empty;
        public bool CompactAnimations => session.CompactAnimations;
        public int DefaultProfileSlot => session.DefaultProfileSlot;
        public bool ShowLanChatBubbles => session.ShowLanChatBubbles;
        public CasinoBgmStyle BgmStyle => Enum.IsDefined(typeof(CasinoBgmStyle), session.BgmStyle)
            ? (CasinoBgmStyle)session.BgmStyle
            : CasinoBgmStyle.LisboaLounge;
        public bool ShowTips => session.ShowTips;
        public float MasterVolume => session.MasterVolume;
        public float SfxVolume => session.SfxVolume;
        public float BgmVolume => session.BgmVolume;
        public float AmbienceVolume => session.BgmVolume;
        public bool Fullscreen => session.Fullscreen;
        public bool IsRevealing => (isQueuedReveal && soloTable != null && soloTable == SeatedTable) ||
            (slotSpin != null && soloTable != null && soloTable == SeatedTable) ||
            (Sequencer != null && Sequencer.IsSequencing && Sequencer.SequencingTable == SeatedTable);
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
            (Sequencer?.ReservedInFlight ?? 0m) +
            (soloBlackjack?.ReservedWager ?? slotSpin?.Result.Wager ?? pendingExtra?.ReservedWager ?? queuedWager);

        internal CasinoController(MonoBehaviour host, string saveDirectory, int? floorSeed = null)
        {
            this.host = host;
            this.saveDirectory = saveDirectory;
            Floor = new CasinoFloor(floorSeed);
            session = new Session(saveDirectory);
            foreach (CasinoTable table in Floor.Tables)
            {
                decimal winnings = session.UnclaimedAt(table.Id);
                if (winnings > 0)
                    table.KeepWinnings(winnings);
            }
            Achievements = new AchievementTracker(saveDirectory);
            InitializeAccount(saveDirectory);
            CasinoBgmStyle initialBgm = BgmStyleForTrackId(EquippedCosmetic(CosmeticCategory.BgmTrack));
            session.SetBgmStyle((int)initialBgm);
            Audio = new CasinoAudio(host, session.MasterVolume, session.SfxVolume, session.BgmVolume, initialBgm);
            Sequencer = new DealSequencer(Audio, NotifyVisualStep, () => AnimationFrame?.Invoke());
            ObservedTable = Floor.Tables[0];
        }

        public void Dispose()
        {
            StopFloor();
            Sequencer?.FlushCurrentAndSettle(notifyVisual: false);
            hintCancellation?.Cancel();
            Audio?.Dispose();
        }

        public void Navigate(CasinoPage page)
        {
            if (page == ActivePage || !Enum.IsDefined(typeof(CasinoPage), page))
                return;

            if (ActivePage == CasinoPage.Collection)
                StopBgmPreview(notify: false);
            if (ActivePage == CasinoPage.Store)
            {
                CheckoutPack = null;
                ReceiptId = string.Empty;
            }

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
                if (SeatedTable != null)
                    TableFeedback = GiftFeedback;
                Achievements.RecordGiftOrStore();
                Achievements.ObserveBalanceAndFloor(Balance, Floor);
                PumpHonorToast(FloorTime);
                RefreshAccountAssets();
            }
            Notify();
        }

        public void SelectWager(decimal wager)
        {
            if (wager <= 0 || MinimumWager == 0 || ActivePage == CasinoPage.Holdem || IsRevealing || HasPendingRound)
                return;

            int normalized = WagerLimits.Normalize(wager, MinimumWager, WagerLimits.AvailableChips(Balance));
            bool changed = !wagers.TryGetValue(ActivePage, out int prev) || prev != normalized;
            wagers[ActivePage] = normalized;
            if (changed)
                Notify();
        }

        public void SelectChip(int denomination)
        {
            if (!WagerLimits.ChipRack.Contains(denomination))
                return;

            SelectedChip = denomination;
            Audio.PlayChip(denomination, 0.55f);
            if (MinimumWager > 0 && ActivePage != CasinoPage.Holdem && !IsRevealing && !HasPendingRound)
                wagers[ActivePage] = WagerLimits.Normalize(denomination, MinimumWager, WagerLimits.AvailableChips(Balance));
            Notify();
        }

        public bool CanRepeatLastBet
        {
            get
            {
                if (SeatedTable == null || ActivePage == CasinoPage.Holdem || IsRevealing || HasPendingRound)
                    return false;
                if (SeatedTable.IsCommunal)
                {
                    return SeatedTable.CanBet(FloorTime) &&
                        lastSharedBets.TryGetValue(SeatedTable.Game, out IReadOnlyList<HouseBet> prev) &&
                        prev.Count > 0 &&
                        Math.Min(WagerLimits.AvailableChips(Balance), SeatedTable.PlayerBetRoom) >= prev.Sum(t => t.Amount);
                }
                return soloTable == null &&
                    lastSoloBets.TryGetValue(ActivePage, out var soloPrev) &&
                    WagerLimits.AvailableChips(Balance) >= Math.Max(MinimumWager, soloPrev.Wager);
            }
        }

        public bool CanDoubleWager
        {
            get
            {
                if (SeatedTable == null || ActivePage == CasinoPage.Holdem || IsRevealing || HasPendingRound)
                    return false;
                if (SeatedTable.IsCommunal && SeatedTable.PlayerTickets.Count > 0)
                    return SeatedTable.CanBet(FloorTime) &&
                        Math.Min(WagerLimits.AvailableChips(Balance), SeatedTable.PlayerBetRoom) >= SeatedTable.PlayerReserved;
                if (SeatedTable.IsCommunal && !SeatedTable.CanBet(FloorTime))
                    return false;
                return WagerLimits.AvailableChips(Balance) > SelectedWager && SelectedWager >= MinimumWager;
            }
        }

        public void RepeatLastBet()
        {
            if (!CanRepeatLastBet)
                return;

            if (SeatedTable.IsCommunal)
            {
                IReadOnlyList<HouseBet> prev = lastSharedBets[SeatedTable.Game];
                double now = FloorTime;
                int maxChip = 10;
                foreach (HouseBet ticket in prev)
                {
                    var clone = new HouseBet(ticket.Amount, ticket.Choice, ticket.Baccarat, ticket.SicBo, ticket.Roulette, ticket.Extra);
                    if (SeatedTable.PlacePlayerBet(clone, now))
                        maxChip = Math.Max(maxChip, ticket.Amount);
                }
                pendingShared.Add(SeatedTable);
                SeatedTable.SettleSharedPlayer = RecordSharedRound;
                SharedPlayerResult = null;
                TableFeedback = $"已重复上局押注 · 合共 {SeatedTable.PlayerReserved:N0} QM 币";
                Audio.PlayChip(maxChip);
                Notify();
                return;
            }

            var solo = lastSoloBets[ActivePage];
            wagers[ActivePage] = WagerLimits.Normalize(solo.Wager, MinimumWager, WagerLimits.AvailableChips(Balance));
            if (!string.IsNullOrEmpty(solo.ExtraId))
                extraSelections[ActivePage] = solo.ExtraId;
            TableFeedback = $"已恢复上局注额 {SelectedWager:N0} QM 币";
            Audio.PlayChip(SelectedWager, 0.75f);
            Notify();
        }

        public void DoubleWager()
        {
            if (!CanDoubleWager)
                return;

            if (SeatedTable.IsCommunal && SeatedTable.PlayerTickets.Count > 0)
            {
                HouseBet[] snapshot = SeatedTable.PlayerTickets.ToArray();
                double now = FloorTime;
                int maxAdded = 10;
                foreach (HouseBet ticket in snapshot)
                {
                    var extra = new HouseBet(ticket.Amount, ticket.Choice, ticket.Baccarat, ticket.SicBo, ticket.Roulette, ticket.Extra);
                    if (SeatedTable.PlacePlayerBet(extra, now))
                        maxAdded = Math.Max(maxAdded, ticket.Amount);
                }
                TableFeedback = $"本局押注已翻倍 · 合共 {SeatedTable.PlayerReserved:N0} QM 币";
                Audio.PlayChip(maxAdded);
                Notify();
                return;
            }

            int doubled = WagerLimits.Normalize((decimal)SelectedWager * 2, MinimumWager, WagerLimits.AvailableChips(Balance));
            wagers[ActivePage] = doubled;
            Audio.PlayChip(doubled, 0.75f);
            Notify();
        }

        public void PlaceBaccaratFelt(BaccaratBet bet)
        {
            if (ActivePage != CasinoPage.Baccarat || IsRevealing || HasPendingRound)
                return;
            baccaratBet = bet;
            TryPlaceCommunalFeltChip(bet.ToString(), () =>
                new HouseBet(0, CardStrategy.BaccaratOptionLabel(bet), bet, null, null, null));
            Notify();
        }

        public void RefundBaccaratFelt(BaccaratBet bet)
        {
            if (ActivePage != CasinoPage.Baccarat || IsRevealing)
                return;
            TryRefundCommunalFeltChip(bet.ToString());
        }

        public void PlaceRouletteFelt(TableBet<RouletteBet> option)
        {
            if (ActivePage != CasinoPage.Roulette || option == null || IsRevealing || HasPendingRound)
                return;
            RouletteSelection = option;
            TryPlaceCommunalFeltChip(BetKey(option), () =>
                new HouseBet(0, option.Label, default, null, option, null));
            Notify();
        }

        public void RefundRouletteFelt(TableBet<RouletteBet> option)
        {
            if (ActivePage != CasinoPage.Roulette || option == null || IsRevealing)
                return;
            TryRefundCommunalFeltChip(BetKey(option));
        }

        public void PlaceSicBoFelt(TableBet<SicBoBet> option)
        {
            if (ActivePage != CasinoPage.SicBo || option == null || IsRevealing || HasPendingRound)
                return;
            SicBoSelection = option;
            TryPlaceCommunalFeltChip(BetKey(option), () =>
                new HouseBet(0, option.Label, default, option, null, null));
            Notify();
        }

        public void RefundSicBoFelt(TableBet<SicBoBet> option)
        {
            if (ActivePage != CasinoPage.SicBo || option == null || IsRevealing)
                return;
            TryRefundCommunalFeltChip(BetKey(option));
        }

        public void PlaceExtraFelt(string optionId)
        {
            if (IsRevealing || HasPendingRound || string.IsNullOrEmpty(optionId))
                return;
            TableOption option = AdditionalCasinoRules.Options(ExtraGame(ActivePage)).FirstOrDefault(o => o.Id == optionId);
            if (option == null)
                return;

            bool alreadySelected = ExtraSelection == optionId;
            extraSelections[ActivePage] = optionId;
            if (SeatedTable?.IsCommunal == true)
            {
                TryPlaceCommunalFeltChip(option.Id, () =>
                    new HouseBet(0, option.Label, default, null, null, option));
            }
            else if (SeatedTable != null && soloTable == null)
            {
                if (alreadySelected)
                {
                    int next = WagerLimits.Normalize(SelectedWager + SelectedChip, MinimumWager, WagerLimits.AvailableChips(Balance));
                    wagers[ActivePage] = next;
                }
                Audio.PlayChip(SelectedChip, 0.7f);
            }
            Notify();
        }

        public void RefundExtraFelt(string optionId)
        {
            if (IsRevealing || HasPendingRound || string.IsNullOrEmpty(optionId))
                return;
            if (SeatedTable?.IsCommunal == true)
            {
                TryRefundCommunalFeltChip(optionId);
                return;
            }
            if (SeatedTable != null && soloTable == null && ExtraSelection == optionId && SelectedWager > MinimumWager)
            {
                wagers[ActivePage] = Math.Max(MinimumWager, SelectedWager - SelectedChip);
                Audio.Play(CasinoSoundCue.ChipRefund, 0.7f);
                Notify();
            }
        }

        private void TryPlaceCommunalFeltChip(string key, Func<HouseBet> factory)
        {
            if (SeatedTable == null || !SeatedTable.CanBet(FloorTime))
                return;
            int available = Math.Min(WagerLimits.AvailableChips(Balance), SeatedTable.PlayerBetRoom);
            int existing = SeatedTable.PlayerBetOn(key);
            int neededMin = existing == 0 ? MinimumWager : WagerLimits.ChipSize;
            if (available < neededMin)
                return;

            int desired = existing == 0 ? Math.Max(MinimumWager, SelectedChip) : SelectedChip;
            int amount = Math.Min(desired, available);
            if (existing == 0 && amount < MinimumWager)
                return;

            HouseBet ticket = factory().WithAmount(amount);
            if (!SeatedTable.PlacePlayerBet(ticket, FloorTime))
                return;

            pendingShared.Add(SeatedTable);
            SeatedTable.SettleSharedPlayer = RecordSharedRound;
            SharedPlayerResult = null;
            TableFeedback = $"本局已下注 {SeatedTable.PlayerReserved:N0} QM 币";
            Audio.PlayChip(Math.Max(SelectedChip, amount >= WagerLimits.PlaqueThreshold ? amount : SelectedChip));
        }

        private bool TryRefundCommunalFeltChip(string key, int? amount = null)
        {
            if (SeatedTable == null || !SeatedTable.CanBet(FloorTime))
                return false;
            int refunded = SeatedTable.RefundPlayerBet(key, amount ?? SelectedChip, FloorTime);
            if (refunded <= 0)
                return false;

            if (SeatedTable.PlayerReserved == 0)
            {
                pendingShared.Remove(SeatedTable);
                SeatedTable.SettleSharedPlayer = null;
                TableFeedback = "已撤回本局全部押注";
            }
            else
            {
                TableFeedback = $"本局已下注 {SeatedTable.PlayerReserved:N0} QM 币";
            }
            Audio.Play(CasinoSoundCue.ChipRefund);
            Notify();
            return true;
        }

        internal bool UndoCurrentChip()
        {
            if (SeatedTable == null || ActivePage == CasinoPage.Holdem || IsRevealing || HasPendingRound)
                return false;
            if (SeatedTable.IsCommunal)
                return SeatedTable.LastPlayerPlacement is HouseBet last && TryRefundCommunalFeltChip(last.Key, last.Amount);
            if (soloTable != null || SelectedWager <= MinimumWager)
                return false;

            wagers[ActivePage] = Math.Max(MinimumWager, SelectedWager - SelectedChip);
            TableFeedback = $"已撤下一枚筹码 · 当前注额 {SelectedWager:N0} QM 币";
            Audio.Play(CasinoSoundCue.ChipRefund);
            Notify();
            return true;
        }

        internal void QuickPlay()
        {
            if (SeatedTable == null)
                return;
            if (ActivePage == CasinoPage.Holdem)
            {
                StartNextHoldemHand();
                return;
            }
            if (SeatedTable.IsCommunal)
            {
                if (SeatedTable.PlayerTickets.Count == 0)
                {
                    if (CanRepeatLastBet)
                        RepeatLastBet();
                    else
                        Play();
                }
                return;
            }
            Play();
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
            lastSoloBets[page] = (wager, choice);
            Audio.PlayChip(wager);
            queuedDeal = page switch
            {
                CasinoPage.Blackjack => () => DealBlackjack(wager),
                CasinoPage.Slots => () => StartSlots(wager),
                _ => () => StartExtra(page, wager, choice)
            };
            soloTable = SeatedTable;
            queuedWager = wager;
            soloAt = CompactAnimations ? FloorTime : FloorTime + 0.12;
            soloTable.StartSoloPlayerRound();
            isQueuedReveal = true;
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
            CasinoTableThemeStyle.SetCompactAnimations(compact);
            if (compact)
            {
                Audio.CancelSlotSequence();
                if (slotSpin != null)
                    SettleSlots(slotSpin);
                Sequencer.FlushCurrentAndSettle();
                if (queuedDeal != null && soloTable != null)
                    RunQueuedDeal();
            }
            Notify();
        }

        public void SetShowTips(bool show)
        {
            session.SetShowTips(show);
            Notify();
        }

        public void SetMasterVolume(float volume)
        {
            session.SetMasterVolume(volume);
            Audio.SetVolumes(session.MasterVolume, session.SfxVolume, session.BgmVolume);
            Notify();
        }

        public void SetSfxVolume(float volume)
        {
            session.SetSfxVolume(volume);
            Audio.SetVolumes(session.MasterVolume, session.SfxVolume, session.BgmVolume);
            Notify();
        }

        public void SetBgmVolume(float volume)
        {
            session.SetBgmVolume(volume);
            Audio.SetVolumes(session.MasterVolume, session.SfxVolume, session.BgmVolume);
            Notify();
        }

        public void SetAmbienceVolume(float volume) => SetBgmVolume(volume);

        public void SetBgmStyle(CasinoBgmStyle style)
        {
            if (!Enum.IsDefined(typeof(CasinoBgmStyle), style))
                return;
            session.SetBgmStyle((int)style);
            Audio.SetBgmStyle(style);
            Notify();
        }

        public void SetDefaultProfileSlot(int slot)
        {
            session.SetDefaultProfileSlot(slot);
            Notify();
        }

        public void SetShowLanChatBubbles(bool enabled)
        {
            session.SetShowLanChatBubbles(enabled);
            Notify();
        }

        public void SetFullscreen(bool fullscreen)
        {
            if (fullscreen == Fullscreen)
                return;

            if (host != null && !Application.isBatchMode && !Application.isEditor &&
                fullscreen && !Screen.fullScreen && Screen.width >= 640 && Screen.height >= 480)
            {
                Vector2Int desktop = GetDesktopPixelSize();
                if (Screen.width < desktop.x && Screen.height < desktop.y)
                    lastWindowSize = new Vector2Int(Screen.width, Screen.height);
            }

            session.SetFullscreen(fullscreen);
            ApplyDisplayPreferences();
            Notify();
        }

        internal void ApplyDisplayPreferences()
        {
            if (host == null || Application.isBatchMode || Application.isEditor)
                return;

            if (Fullscreen)
            {
                Vector2Int desktop = GetDesktopPixelSize();
                Screen.SetResolution(desktop.x, desktop.y, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution(lastWindowSize.x, lastWindowSize.y, FullScreenMode.Windowed);
            }
            ignoreScreenSyncUntil = Time.unscaledTime + 0.5f;
        }

        internal void SyncFullscreenState()
        {
            if (host == null || Application.isBatchMode || Application.isEditor)
                return;

            Vector2Int desktop = GetDesktopPixelSize();
            if (!Screen.fullScreen && Time.unscaledTime >= ignoreScreenSyncUntil &&
                Screen.width >= 640 && Screen.height >= 480 &&
                Screen.width < desktop.x && Screen.height < desktop.y)
            {
                lastWindowSize = new Vector2Int(Screen.width, Screen.height);
            }

            if (Time.unscaledTime < ignoreScreenSyncUntil)
                return;

            bool actualFullscreen = Screen.fullScreen;
            if (actualFullscreen == Fullscreen)
                return;

            session.SetFullscreen(actualFullscreen);
            if (actualFullscreen)
            {
                if (Screen.fullScreenMode != FullScreenMode.FullScreenWindow ||
                    Screen.width != desktop.x || Screen.height != desktop.y)
                {
                    Screen.SetResolution(desktop.x, desktop.y, FullScreenMode.FullScreenWindow);
                    ignoreScreenSyncUntil = Time.unscaledTime + 0.5f;
                }
            }
            else if (Screen.width >= desktop.x && Screen.height >= desktop.y)
            {
                Screen.SetResolution(lastWindowSize.x, lastWindowSize.y, FullScreenMode.Windowed);
                ignoreScreenSyncUntil = Time.unscaledTime + 0.5f;
            }
            Notify();
        }

        private static Vector2Int GetDesktopPixelSize()
        {
            DisplayInfo info = Screen.mainWindowDisplayInfo;
            if (info.width > 0 && info.height > 0)
                return new Vector2Int(info.width, info.height);
            if (Display.main != null && Display.main.systemWidth > 0 && Display.main.systemHeight > 0)
                return new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
            Resolution current = Screen.currentResolution;
            return new Vector2Int(Math.Max(DefaultWindowWidth, current.width), Math.Max(DefaultWindowHeight, current.height));
        }

        private void StepSolo(double now)
        {
            if (soloTable == null || Sequencer.SequencingTable == soloTable || now < soloAt)
                return;
            if (queuedDeal != null)
            {
                RunQueuedDeal();
                return;
            }

            if (slotSpin != null)
            {
                SettleSlots(slotSpin);
            }
            else if (soloBlackjack != null)
            {
                soloBlackjack.Stand();
                SettleBlackjackIfFinished(animateDealer: !CompactAnimations && soloTable == SeatedTable);
            }
            else if (pendingExtra != null)
            {
                string action = pendingExtra.Game == GameKind.Craps ? "Roll" : pendingExtra.Actions.Last().Id;
                CompleteExtraAction(action);
            }
        }

        private void RunQueuedDeal()
        {
            Action deal = queuedDeal;
            queuedDeal = null;
            queuedWager = 0;
            isQueuedReveal = false;
            deal();
        }

        private void DealBlackjack(int wager)
        {
            soloBlackjack = soloTable.Rules.StartBlackjack(wager, Balance);
            soloTable.PublicRound = soloBlackjack;
            if (soloTable == SeatedTable)
                Blackjack = soloBlackjack;

            bool animateOnStage = !CompactAnimations && soloTable == SeatedTable;
            if (!animateOnStage)
            {
                Audio.Play(CasinoSoundCue.CardDeal);
                SettleBlackjackIfFinished(animateDealer: false);
                return;
            }

            CasinoTable targetTable = soloTable;
            BlackjackRound targetRound = soloBlackjack;
            Sequencer.StartBlackjackOpening(targetTable, targetRound, 0m, FloorTime, () =>
            {
                if (soloBlackjack != targetRound)
                    return;
                SettleBlackjackIfFinished(animateDealer: false);
            });
        }

        private void ActBlackjack(Action<BlackjackRound> action)
        {
            if (ActivePage != CasinoPage.Blackjack || !IsBlackjackActive || IsRevealing)
                return;

            decimal reservedBefore = soloBlackjack.ReservedWager;
            bool surrendered = false;
            action(soloBlackjack);
            if (soloBlackjack.IsFinished && soloBlackjack.Result.Profit == -reservedBefore / 2m && soloBlackjack.Hands.Count == 1 && soloBlackjack.Hands[0].Cards.Count == 2)
                surrendered = true;
            if (soloBlackjack.ReservedWager > reservedBefore)
                Audio.PlayChip((int)(soloBlackjack.ReservedWager - reservedBefore));
            Audio.Play(surrendered ? CasinoSoundCue.ChipRefund : CasinoSoundCue.CardFlip);
            SettleBlackjackIfFinished(animateDealer: !surrendered && !CompactAnimations && soloTable == SeatedTable);
            Notify();
        }

        private void SettleBlackjackIfFinished(bool animateDealer = false)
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
            var ctx = new AchievementRoundContext
            {
                Game = GameKind.Blackjack,
                Wager = round.Result.Wager,
                Profit = round.Result.Profit,
                Outcome = round.Result.Outcome,
                IsBlackjackNaturalWin = round.Result.Outcome == RoundOutcome.Win && round.PlayerNatural,
                IsBlackjackSplitOrDoubleWin = round.Result.Outcome == RoundOutcome.Win && round.UsedSplitOrDouble
            };

            if (animateDealer && soloTable == SeatedTable)
            {
                CasinoTable targetTable = soloTable;
                Sequencer.StartBlackjackDealerReveal(targetTable, round, FloorTime, () =>
                {
                    RecordSolo(round.Result, $"{round.Hands.Count} 手", $"玩家 {player} · 庄家 {dealer}", ctx);
                    Notify();
                });
                return;
            }

            RecordSolo(round.Result, $"{round.Hands.Count} 手", $"玩家 {player} · 庄家 {dealer}", ctx);
        }

        private void StartExtra(CasinoPage page, int wager, string choice)
        {
            pendingExtra = soloTable.ExtraRules.Start(ExtraGame(page), wager, choice);
            pendingExtraPage = page;
            soloTable.PublicRound = pendingExtra;
            if (soloTable == SeatedTable)
                extraRounds[page] = pendingExtra;

            bool animateOnStage = !CompactAnimations && soloTable == SeatedTable;
            if (!animateOnStage)
            {
                Audio.Play(page == CasinoPage.Craps ? CasinoSoundCue.DiceShake : CasinoSoundCue.CardDeal);
                SettleExtraIfFinished();
                return;
            }

            AdditionalRound targetRound = pendingExtra;
            CasinoTable targetTable = soloTable;
            if (page == CasinoPage.Craps)
            {
                decimal heldWager = targetRound.Result != null ? targetRound.ReservedWager : 0m;
                if (targetRound.Result != null)
                    pendingExtra = null;
                Sequencer.StartDiceRoll(targetTable, GameKind.Craps, heldWager, FloorTime, () =>
                {
                    if (targetRound.Result == null)
                    {
                        SettleExtraIfFinished();
                        Notify();
                    }
                    else
                    {
                        FinalizeSettledExtra(targetRound);
                        Notify();
                    }
                });
            }
            else
            {
                decimal heldWager = targetRound.Result != null ? targetRound.ReservedWager : 0m;
                if (targetRound.Result != null)
                    pendingExtra = null;
                Sequencer.StartExtraCardDeal(targetTable, targetRound, heldWager, isShowdownReveal: false, FloorTime, () =>
                {
                    if (targetRound.Result == null)
                    {
                        SettleExtraIfFinished();
                        Notify();
                    }
                    else
                    {
                        FinalizeSettledExtra(targetRound);
                        Notify();
                    }
                });
            }
        }

        private void CompleteExtraAction(string id)
        {
            decimal reservedBefore = pendingExtra.ReservedWager;
            GameKind kind = pendingExtra.Game;
            pendingExtra.Act(id);
            if (pendingExtra.ReservedWager > reservedBefore)
                Audio.PlayChip((int)(pendingExtra.ReservedWager - reservedBefore));

            bool animateOnStage = !CompactAnimations && soloTable == SeatedTable;
            if (!animateOnStage)
            {
                Audio.Play(kind == GameKind.Craps ? CasinoSoundCue.DiceShake : CasinoSoundCue.CardFlip);
                SettleExtraIfFinished();
                return;
            }

            AdditionalRound targetRound = pendingExtra;
            CasinoTable targetTable = soloTable;
            if (kind == GameKind.Craps)
            {
                if (id == "Odds")
                {
                    SettleExtraIfFinished();
                    return;
                }
                decimal heldWager = targetRound.Result != null ? targetRound.ReservedWager : 0m;
                if (targetRound.Result != null)
                    pendingExtra = null;
                Sequencer.StartDiceRoll(targetTable, GameKind.Craps, heldWager, FloorTime, () =>
                {
                    if (targetRound.Result == null)
                        SettleExtraIfFinished();
                    else
                        FinalizeSettledExtra(targetRound);
                    Notify();
                });
            }
            else if (targetRound.Result != null && id != "Fold" && id != "Surrender")
            {
                pendingExtra = null;
                Sequencer.StartExtraCardDeal(targetTable, targetRound, targetRound.ReservedWager, isShowdownReveal: true, FloorTime, () =>
                {
                    FinalizeSettledExtra(targetRound);
                    Notify();
                });
            }
            else
            {
                Audio.Play(id is "Fold" or "Surrender" ? CasinoSoundCue.ChipRefund : CasinoSoundCue.CardFlip);
                SettleExtraIfFinished();
            }
        }

        private void SettleExtraIfFinished()
        {
            if (pendingExtra == null)
                return;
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
            FinalizeSettledExtra(round);
        }

        private void FinalizeSettledExtra(AdditionalRound round)
        {
            string result = string.IsNullOrWhiteSpace(round.Description) ? round.Heading : round.Description;
            var ctx = new AchievementRoundContext
            {
                Game = round.Game,
                Wager = round.Result.Wager,
                Profit = round.Result.Profit,
                Outcome = round.Result.Outcome,
                IsWarChallengeWin = round.Game == GameKind.CasinoWar && round.Result.Outcome == RoundOutcome.Win && round.PlayerCards.Count >= 2,
                FiveCardCategory = round.PlayerHandCategory,
                CrapsEstablishedPoint = round.CrapsPoint
            };
            RecordSolo(round.Result, round.Choice.Label, result, ctx);
        }

        private void RecordSolo(RoundResult round, string choice, string result, AchievementRoundContext achievementCtx = null)
        {
            CasinoTable table = soloTable;
            soloTable = null;
            table.CompleteSoloPlayerRound(round, result, FloorTime);
            Floor.RecordHouseProfit(table.Game, round.Profit);
            Record(table, round, choice, result, achievementCtx);
        }

        private void Record(CasinoTable table, RoundResult round, string choice, string result,
            AchievementRoundContext achievementCtx = null, bool deferHoldemWinCue = false)
        {
            bool holdWinnings = table != SeatedTable && round.Profit > 0;
            session.Record(round, choice, result, holdWinnings ? table.Id : (int?)null);
            SoloRoundRecorded?.Invoke(round);
            if (holdWinnings)
                table.KeepWinnings(round.Profit);
            Floor.ReportWin("你", table, round.Profit, round.Wager, FloorTime);

            achievementCtx ??= new AchievementRoundContext
            {
                Game = round.Game,
                Wager = round.Wager,
                Profit = round.Profit,
                Outcome = round.Outcome
            };
            Achievements.RecordRound(achievementCtx);
            Achievements.ObserveBalanceAndFloor(Balance, Floor);
            PumpHonorToast(FloorTime);
            RefreshAccountAssets();

            if (table != SeatedTable)
                return;
            if (!deferHoldemWinCue)
            {
                if (round.Outcome == RoundOutcome.Win)
                    Audio.Play(CasinoSoundCue.WinChord);
                if (!CompactAnimations && round.Profit != 0m)
                    Sequencer.TriggerChipFlight(round.Profit, FloorTime);
            }
            TableFeedback = round.Outcome switch
            {
                RoundOutcome.Win => $"获胜 · +{round.Profit:0.##} QM 币",
                RoundOutcome.Loss => $"失利 · {round.Profit:0.##} QM 币",
                _ => "和局 · 退回本局押注"
            };
        }

        internal void SetSoloPresentation(bool visible)
        {
            soloPresentation = visible;
            Audio.SetSoloEffects(visible);
        }

        internal void PumpHonorToast(double now)
        {
            if (ActiveHonorToast != null && now >= HonorToastEndsAt)
            {
                ActiveHonorToast = null;
                HonorToastChanged?.Invoke();
            }
            if (soloPresentation && ActiveHonorToast == null && Achievements != null && Achievements.PendingToastCount > 0)
            {
                ActiveHonorToast = Achievements.DequeueNewlyUnlocked();
                HonorToastEndsAt = now + 3.6;
                RefreshAccountAssets();
                Audio?.Play(CasinoSoundCue.HonorUnlock, 0.90f);
                HonorToastChanged?.Invoke();
            }
        }

        private void NotifyVisualStep() => Changed?.Invoke();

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
