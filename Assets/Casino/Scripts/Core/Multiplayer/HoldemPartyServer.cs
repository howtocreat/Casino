using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Casino
{
    internal sealed class HoldemPartyServer
    {
        internal const int MaxPlayers = 8;
        internal const int MaxMembers = 16;

        private sealed class Player
        {
            internal int Peer;
            internal PartyCard Profile;
            internal string PendingAvatarHash;
            internal bool Ready;
            internal bool NextReady;
            internal bool Connected = true;
            internal bool ChangedChips;
            internal long[] Chips;
            internal PartyVote Vote;
            internal bool WatchingOnly;
            internal bool Spectator;
            internal string ReconnectToken = Guid.NewGuid().ToString("N");
            internal readonly Dictionary<string, int> InteractionItems = new Dictionary<string, int>(StringComparer.Ordinal);
            internal double NextSocialAt;
            internal double NextChatAt;
            internal int Interactions;
            internal int Flowers;
            internal int Eggs;
            internal int BestStrength;
            internal bool WasShort;
        }

        private readonly Player[] players = new Player[MaxMembers];
        private readonly byte[] effectIdentityKey = Guid.NewGuid().ToByteArray();
        private readonly Dictionary<string, PartyAvatarBlob> avatars = new Dictionary<string, PartyAvatarBlob>();
        private readonly Random random;
        private readonly Func<DateTimeOffset> utcNow;
        private readonly Func<string, bool> hostOwnsCosmetic;
        private readonly Func<PartySocial.PropOption, int, bool> useHostAccount;
        private readonly List<ChipHistoryPoint> chipHistory = new List<ChipHistoryPoint>();
        private readonly Queue<PartySocialEvent> socialHistory = new Queue<PartySocialEvent>();
        private readonly Queue<PartyChatEvent> chatHistory = new Queue<PartyChatEvent>();
        private PartyHandReplay previousHand;
        private HoldemRound round;
        private int[] atTable = Array.Empty<int>();
        private long[] potChips;
        private int button = -1;
        private int hostPeer;
        private double deadline;
        private double nextHandDeadline;
        private double voteDeadline;
        private int voteRound;
        private bool voteExpired;
        private int match;
        private int plannedHands;
        private int entrants;
        private PartyStanding[] standings = Array.Empty<PartyStanding>();

        internal string RoomId { get; } = Guid.NewGuid().ToString("N");
        internal PartySettings Settings { get; private set; } = new PartySettings();
        internal PartyPhase Phase { get; private set; }
        internal int Hand { get; private set; }
        internal long TotalStartingChips { get; private set; }
        internal IEnumerable<int> ConnectedPeers => players.Where(player => player?.Connected == true).Select(player => player.Peer);
        internal IEnumerable<PartyAvatarBlob> Avatars => avatars.Values;
        internal event Action<int, PartyHandRecord> HandSettled;
        internal event Action<PartySocialEvent> Social;
        internal event Action<PartyChatEvent> Chat;
        internal event Action<int, PartyHonorProgress> Honor;

        internal HoldemPartyServer(Random random = null, Func<DateTimeOffset> utcNow = null, Func<string, bool> hostOwnsCosmetic = null,
            Func<PartySocial.PropOption, int, bool> useHostAccount = null)
        {
            this.random = random ?? new ShuffleRandom();
            this.utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
            this.hostOwnsCosmetic = hostOwnsCosmetic;
            this.useHostAccount = useHostAccount;
        }

        private sealed class ShuffleRandom : Random
        {
            public override int Next(int maxValue) => RandomNumberGenerator.GetInt32(maxValue);
        }

        internal bool Join(int peer, PartyCard supplied, bool host, string reconnectToken = null)
        {
            PartyCard profile = PartyCard.Sanitize(supplied);
            if (profile == null || peer <= 0 || players.Any(player => player?.Peer == peer))
                return false;

            Player returning = players.FirstOrDefault(player => player?.Profile.PlayerId == profile.PlayerId);
            if (returning != null)
            {
                if (returning.Connected || returning.ReconnectToken != reconnectToken)
                    return false;
                if (returning.Peer == hostPeer)
                    hostPeer = peer;
                returning.Peer = peer;
                returning.Connected = true;
                returning.PendingAvatarHash = profile.AvatarHash;
                returning.Profile.CardBackId = profile.CardBackId;
                returning.Profile.TableThemeId = profile.TableThemeId;
                returning.Profile.AvatarFrameId = profile.AvatarFrameId;
                returning.Profile.ChipStyleId = profile.ChipStyleId;
                returning.Profile.PartyEffectId = profile.PartyEffectId;
                returning.Profile.Career = profile.PublicStats ? returning.Profile.Career ?? profile.Career : null;
                returning.Profile.PublicStats = profile.PublicStats;
                returning.Profile.SoloCareer = profile.SoloCareer;
                returning.Profile.PublicSoloStats = profile.PublicSoloStats;
                return true;
            }

            if (host != (players[0] == null))
                return false;

            bool spectator = Phase != PartyPhase.Waiting;
            int seat = spectator
                ? Array.FindIndex(players, MaxPlayers, MaxMembers - MaxPlayers, player => player == null)
                : Array.FindIndex(players, 0, MaxPlayers, player => player == null);
            if (seat < 0)
                return false;

            // Keep the persistent profile ID private while allowing clients to recognize the same player in this room.
            using (var hmac = new HMACSHA256(effectIdentityKey))
            {
                byte[] hash = hmac.ComputeHash(Encoding.ASCII.GetBytes(profile.PlayerId));
                profile.EffectIdentity = new Guid(hash.AsSpan(0, 16)).ToString("N");
            }
            players[seat] = new Player { Peer = peer, Profile = profile, PendingAvatarHash = profile.AvatarHash, Spectator = spectator };
            profile.AvatarHash = null;
            if (host)
                hostPeer = peer;
            return true;
        }

        internal bool SetReady(int peer, bool ready)
        {
            int seat = SeatFor(peer);
            if (Phase != PartyPhase.Waiting || seat < 0 || players[seat].Spectator)
                return false;
            players[seat].Ready = ready;
            return true;
        }

        internal bool Configure(int peer, PartySettings settings)
        {
            if (peer != hostPeer || Phase != PartyPhase.Waiting || settings?.IsValid != true)
                return false;
            Settings = settings.Copy();
            foreach (Player player in players)
                if (player != null)
                    player.Ready = false;
            return true;
        }

        internal int Kick(int peer, int seat)
        {
            if (peer != hostPeer || Phase != PartyPhase.Waiting || seat <= 0 || seat >= MaxMembers || players[seat] == null)
                return 0;
            int removed = players[seat].Peer;
            RemoveAvatar(players[seat]);
            players[seat] = null;
            socialHistory.Clear();
            PromoteSpectators();
            return removed;
        }

        internal bool Disconnect(int peer, double now)
        {
            int seat = SeatFor(peer);
            if (seat < 0)
                return false;
            RemoveAvatar(players[seat]);
            if (Phase == PartyPhase.Waiting || players[seat].Spectator)
            {
                players[seat] = null;
                socialHistory.Clear();
                if (Phase == PartyPhase.Waiting)
                    PromoteSpectators();
            }
            else
            {
                players[seat].Connected = false;
                players[seat].NextReady = false;
                ClearChanges();
                int index = Array.IndexOf(atTable, seat);
                if (Phase == PartyPhase.Playing && index >= 0)
                {
                    int oldTurn = round.Turn;
                    HoldemStreet oldStreet = round.Street;
                    if (round.FoldAway(index) && (round.Result != null || oldTurn != round.Turn || oldStreet != round.Street))
                        Advance(now);
                }
                else if (Phase == PartyPhase.BetweenHands)
                {
                    if (EligibleCount() < 2)
                        Finish();
                    else
                        TryDealNextHand(now);
                }
                else if (Phase == PartyPhase.Finished && voteDeadline > now)
                    ResolveVote(now);
            }
            return true;
        }

        internal bool Start(int peer, double now)
        {
            if (peer != hostPeer || Phase != PartyPhase.Waiting)
                return false;
            Player[] seated = players.Where(player => player != null && !player.Spectator).ToArray();
            if (seated.Length < 2 || seated.Any(player => !player.Ready))
                return false;

            TotalStartingChips = (long)seated.Length * Settings.StartingChips;
            match++;
            entrants = seated.Length;
            plannedHands = Settings.Hands;
            foreach (Player player in seated)
            {
                player.Chips = ChipStackAllocator.Allocate(Settings.StartingChips, Settings.SmallBlind, Settings.BigBlind);
                player.Interactions = player.Flowers = player.Eggs = player.BestStrength = 0;
                player.WasShort = player.WatchingOnly = false;
            }
            CaptureHistory();
            Deal(now);
            return true;
        }

        internal bool NextHand(int peer, int currentMatch, int hand, double now)
        {
            int seat = SeatFor(peer);
            if (seat < 0 || Phase != PartyPhase.BetweenHands || currentMatch != match || hand != Hand ||
                players[seat].NextReady || players[seat].Spectator)
                return false;
            players[seat].NextReady = true;
            TryDealNextHand(now);
            return true;
        }

        private bool TryDealNextHand(double now)
        {
            if (Phase != PartyPhase.BetweenHands ||
                ((Settings.NextHandSeconds == 0 || now < nextHandDeadline) &&
                    players.Any(player => player?.Connected == true && !player.Spectator && !player.NextReady)))
                return false;
            Deal(now);
            return true;
        }

        private void ClearNextHand()
        {
            nextHandDeadline = 0;
            foreach (Player player in players)
                if (player != null)
                    player.NextReady = false;
        }

        internal bool Act(int peer, int currentMatch, int hand, int revision, HoldemAction action, long raiseTo, double now)
        {
            int seat = SeatFor(peer);
            if (seat < 0 || players[seat].Spectator || Phase != PartyPhase.Playing || currentMatch != match || hand != Hand ||
                revision != round.Revision || atTable[round.Turn] != seat || now >= deadline)
                return false;

            // Keep prior change markers on a rejected action.
            if ((action == HoldemAction.Check && round.ToCall != 0) ||
                (action == HoldemAction.Call && round.ToCall == 0) ||
                (action == HoldemAction.Raise && (!round.CanRaise || raiseTo < round.MinimumRaiseTo || raiseTo > round.MaximumRaiseTo)) ||
                !Enum.IsDefined(typeof(HoldemAction), action))
                return false;

            ClearChanges();
            Apply(action, raiseTo, now);
            return true;
        }

        internal bool Tick(double now)
        {
            if (ExpireVote(now) || TryDealNextHand(now))
                return true;
            if (Phase != PartyPhase.Playing || now < deadline)
                return false;

            ClearChanges();
            Apply(round.ToCall == 0 ? HoldemAction.Check : HoldemAction.Fold, 0, now);
            return true;
        }

        internal bool Interact(int peer, bool phrase, int value, int target, double now, int count = 1, string itemId = null)
        {
            int seat = SeatFor(peer);
            var social = new PartySocialEvent
                { Phrase = phrase, Value = value, From = seat, Target = phrase ? -1 : target, Count = count, ItemId = itemId };
            if (!social.IsValid || (phrase ? Phase == PartyPhase.Waiting : players[target]?.Connected != true))
                return false;

            Player sender = players[seat];
            if (now < sender.NextSocialAt || !SpendInteractionItem(sender, itemId, count))
                return false;
            sender.NextSocialAt = now + PartySocial.Cooldown;
            if (Phase != PartyPhase.Waiting)
            {
                if (sender.Interactions < int.MaxValue)
                    sender.Interactions++;
                if (!phrase && value == (int)PartyProp.Flowers && players[target].Flowers < 10)
                    Grant(players[target], PartyHonor.Flowers, players[target].Flowers = Math.Min(10, players[target].Flowers + count));
                if (!phrase && value == (int)PartyProp.Egg && players[target].Eggs < 10)
                    Grant(players[target], PartyHonor.Eggs, players[target].Eggs = Math.Min(10, players[target].Eggs + count));
            }
            Remember(socialHistory, social);
            Social?.Invoke(social);
            return true;
        }

        // Only trusted host-side code can grant items. Cards and wire messages carry no inventory.
        internal bool GrantInteractionItem(int peer, string itemId, int units = 1)
        {
            int seat = SeatFor(peer);
            bool permanent = PartySocial.IsPermanent(itemId);
            if (seat < 0 || units <= 0 || (permanent ? units != 1 : !PartySocial.IsConsumable(itemId)))
                return false;
            Dictionary<string, int> inventory = players[seat].InteractionItems;
            inventory.TryGetValue(itemId, out int owned);
            if (!permanent && units > int.MaxValue - owned)
                return false;
            inventory[itemId] = permanent ? 1 : owned + units;
            return true;
        }

        internal bool GrantCatalogProp(int target, PartySocial.PropOption prop, int count,
            Func<PartySocial.PropOption, int, bool> buyGrant)
        {
            if (target <= 0 || target >= MaxMembers || players[target]?.Connected != true ||
                prop?.Id == null || (count != 1 && count != 10))
                return false;
            Player recipient = players[target];
            recipient.InteractionItems.TryGetValue(prop.Id, out int owned);
            int units = prop.SingleUse ? count : 1;
            if (!prop.SingleUse && owned > 0)
                return true;
            if (units > int.MaxValue - owned || !buyGrant(prop, units))
                return false;
            return GrantInteractionItem(recipient.Peer, prop.Id, units);
        }

        private bool SpendInteractionItem(Player sender, string itemId, int count)
        {
            if (itemId == null)
                return true;
            if (sender.Peer == hostPeer && PartySocial.PaidOption(itemId) is PartySocial.PropOption prop)
                return useHostAccount?.Invoke(prop, count) == true;
            sender.InteractionItems.TryGetValue(itemId, out int owned);
            if (PartySocial.IsPermanent(itemId))
                return owned > 0 || (sender.Peer == hostPeer && hostOwnsCosmetic?.Invoke(itemId) == true);
            if (owned < count)
                return false;
            if (owned == count)
                sender.InteractionItems.Remove(itemId);
            else
                sender.InteractionItems[itemId] = owned - count;
            return true;
        }

        internal int UpdateCosmetics(int peer, PartyCosmetics cosmetics)
        {
            int seat = SeatFor(peer);
            if (seat < 0 || cosmetics?.IsValid != true)
                return -1;
            cosmetics.Apply(players[seat].Profile);
            return seat;
        }

        internal bool UpdateProfilePrivacy(int peer, PartyCard supplied)
        {
            int seat = SeatFor(peer);
            if (seat < 0)
                return false;
            PartyCard current = players[seat].Profile;
            PartyCard updated = PartyCard.Sanitize(supplied);
            if (updated == null || updated.PlayerId != current.PlayerId)
                return false;
            if (current.PublicStats != updated.PublicStats)
                current.Career = updated.Career;
            current.PublicStats = updated.PublicStats;
            current.PublicSoloStats = updated.PublicSoloStats;
            current.SoloCareer = updated.SoloCareer;
            return true;
        }

        private static void Remember<T>(Queue<T> feed, T entry)
        {
            if (feed.Count == PartySocial.FeedLimit)
                feed.Dequeue();
            feed.Enqueue(entry);
        }

        internal bool SendChat(int peer, string text, double now)
        {
            int seat = SeatFor(peer);
            if (seat < 0 || now < players[seat].NextChatAt)
                return false;

            string cleaned = PartyCard.Clean(text, PartyChatEvent.MaxCharacters);
            if (cleaned.Length == 0)
                return false;

            Player sender = players[seat];
            var chat = new PartyChatEvent
            {
                From = seat, Nickname = sender.Profile.Nickname, Text = cleaned, TimeUtc = utcNow().ToUniversalTime().ToString("O")
            };
            if (!chat.IsValid)
                return false;
            sender.NextChatAt = now + PartyChatEvent.Cooldown;
            Remember(chatHistory, chat);
            Chat?.Invoke(chat);
            return true;
        }

        internal bool UploadAvatar(int peer, PartyAvatarBlob blob)
        {
            int seat = SeatFor(peer);
            if (seat < 0 || players[seat].PendingAvatarHash == null)
                return false;

            Player player = players[seat];
            string expected = player.PendingAvatarHash;
            player.PendingAvatarHash = null;
            if (blob?.AvatarHash != expected || !PartyAvatar.TryRead(blob, out _))
                return false;

            avatars.TryAdd(expected, blob);
            player.Profile.AvatarHash = expected;
            player.Profile.CustomAvatar = true;
            return true;
        }

        private void RemoveAvatar(Player player)
        {
            string hash = player.Profile.AvatarHash;
            player.Profile.AvatarHash = null;
            player.Profile.CustomAvatar = false;
            if (hash != null && !players.Any(other => other?.Profile.AvatarHash == hash))
                avatars.Remove(hash);
        }

        internal bool Vote(int peer, int currentMatch, int hand, int currentVote, bool yes, double now)
        {
            ExpireVote(now);
            int seat = SeatFor(peer);
            if (!IsSettlement(currentMatch, hand) || currentVote != voteRound || seat < 0 || !Eligible(players[seat]) ||
                EligibleCount() < 2 || plannedHands > int.MaxValue - 3)
                return false;
            if (voteDeadline == 0)
            {
                if (!yes)
                    return false;
                ClearVotes();
                voteDeadline = now + 15;
            }
            players[seat].Vote = yes ? PartyVote.Yes : PartyVote.No;
            ResolveVote(now);
            return true;
        }

        internal bool StepAway(int peer, int currentMatch, int hand, int currentVote, double now)
        {
            int seat = SeatFor(peer);
            if (!IsSettlement(currentMatch, hand) || currentVote != voteRound || seat < 0 || voteDeadline <= now ||
                !Eligible(players[seat]) || players[seat].Vote != PartyVote.No)
                return false;
            players[seat].WatchingOnly = true;
            ResolveVote(now);
            return true;
        }

        internal bool ReturnToRoom(int peer, int currentMatch, int hand)
        {
            int requester = SeatFor(peer);
            if (requester < 0 || players[requester].Spectator || !IsSettlement(currentMatch, hand))
                return false;

            for (int seat = 0; seat < players.Length; seat++)
            {
                Player player = players[seat];
                if (player?.Connected != true)
                    players[seat] = null;
                else
                {
                    player.Ready = false;
                    player.Chips = null;
                    player.WatchingOnly = false;
                }
            }
            ClearVotes();
            ClearChanges();
            PromoteSpectators();
            chipHistory.Clear();
            socialHistory.Clear();
            previousHand = null;
            standings = Array.Empty<PartyStanding>();
            round = null;
            atTable = Array.Empty<int>();
            button = -1;
            Hand = plannedHands = 0;
            TotalStartingChips = 0;
            Phase = PartyPhase.Waiting;
            return true;
        }

        private void PromoteSpectators()
        {
            for (int from = MaxPlayers; from < players.Length; from++)
            {
                if (players[from] == null)
                    continue;
                int seat = Array.FindIndex(players, 1, MaxPlayers - 1, player => player == null);
                if (seat < 0)
                    return;
                players[seat] = players[from];
                players[seat].Spectator = false;
                players[from] = null;
            }
        }

        private bool IsSettlement(int currentMatch, int hand) =>
            Phase == PartyPhase.Finished && currentMatch == match && hand == Hand;

        private void ResolveVote(double now)
        {
            Player[] eligible = players.Where(Eligible).ToArray();
            if (eligible.Length < 2)
            {
                ClearVotes();
                return;
            }
            if (eligible.Any(player => player.Vote != PartyVote.Yes))
                return;

            foreach (Player player in eligible)
                Grant(player, PartyHonor.Extension);
            plannedHands = Hand + 3;
            ClearVotes();
            standings = Array.Empty<PartyStanding>();
            Deal(now);
        }

        private void ClearVotes()
        {
            voteRound++;
            voteDeadline = 0;
            voteExpired = false;
            foreach (Player player in players)
                if (player != null)
                    player.Vote = PartyVote.Pending;
        }

        private bool ExpireVote(double now)
        {
            if (Phase != PartyPhase.Finished || voteDeadline == 0 || now < voteDeadline)
                return false;
            ClearVotes();
            voteExpired = true;
            return true;
        }

        private static bool Eligible(Player player) => player?.Connected == true && !player.WatchingOnly &&
            player.Chips != null && ChipStackAllocator.Value(player.Chips) > 0;

        private int EligibleCount() => players.Count(Eligible);

        private void Grant(Player player, PartyHonor honor, int value = 1)
        {
            if (player.Connected)
                Honor?.Invoke(player.Peer, new PartyHonorProgress { Honor = honor, Value = value });
        }

        internal int HistoryCount => chipHistory.Count;
        internal int Match => match;

        internal ChipHistoryPoint[] HistoryPage(int from, int count) => chipHistory.GetRange(from, count).ToArray();

        internal PartySnapshot Snapshot(int peer, double now, bool includeChipHistory = true)
        {
            int viewer = SeatFor(peer);
            bool live = Phase == PartyPhase.Playing;
            bool acting = live && atTable[round.Turn] == viewer;
            (int small, int big) = Settings.Blinds(Math.Max(1, Hand));
            int handsToBlind = Settings.BlindInterval == 0 || Hand == 0 ? 0 :
                Settings.BlindInterval - (Hand - 1) % Settings.BlindInterval;
            (int nextSmall, int nextBig) = Settings.Blinds((int)Math.Min(int.MaxValue, (long)Hand + handsToBlind));
            int viewerIndex = Array.IndexOf(atTable, viewer);
            return new PartySnapshot
            {
                RoomId = RoomId,
                Settings = Settings.Copy(), Phase = Phase, Me = viewer, Hand = Hand, Match = match, PlannedHands = plannedHands,
                BlindLevel = Settings.BlindLevel(Hand), HandsToBlind = handsToBlind,
                NextSmallBlind = nextSmall, NextBigBlind = nextBig,
                Revision = round?.Revision ?? 0, Button = button,
                Turn = live ? atTable[round.Turn] : -1, SmallBlindSeat = round == null ? -1 : atTable[round.SmallBlindSeat],
                BigBlindSeat = round == null ? -1 : atTable[round.BigBlindSeat], SmallBlind = small, BigBlind = big,
                Street = (int)(round?.Street ?? HoldemStreet.Preflop),
                Board = round == null ? Array.Empty<int>() : Pack(round.Board), Showdown = round?.Showdown == true,
                Seats = Enumerable.Range(0, MaxMembers).Select(seat => SeatView(seat, viewer)).ToArray(),
                Pots = round == null ? Array.Empty<PartyPotView>() : round.Pots
                    .Select(pot => new PartyPotView { Amount = pot.Amount, Winners = pot.WinningSeats.Select(index => atTable[index]).ToArray() }).ToArray(),
                Pot = round?.Pot ?? 0, ToCall = acting ? round.ToCall : 0, MayRaise = acting && round.CanRaise,
                MinimumRaiseTo = acting ? round.MinimumRaiseTo : 0, MaximumRaiseTo = acting ? round.MaximumRaiseTo : 0,
                SecondsLeft = live && Settings.TurnSeconds > 0 ? Math.Max(0, deadline - now) : -1,
                NextHandCountdown = Phase == PartyPhase.BetweenHands && Settings.NextHandSeconds > 0
                    ? Math.Clamp(nextHandDeadline - now, 0, Settings.NextHandSeconds) : -1,
                VoteSeconds = voteDeadline > now ? voteDeadline - now : -1, VoteExpired = voteExpired, VoteRound = voteRound,
                Standings = standings, ReconnectToken = viewer < 0 ? null : players[viewer].ReconnectToken,
                PropGrants = viewer < 0 ? null : players[viewer].InteractionItems
                    .Where(item => PartySocial.PaidOption(item.Key) != null).ToDictionary(item => item.Key, item => item.Value),
                CurrentBestHandName = live && viewerIndex >= 0 && round.Board.Count >= 3
                    ? HoldemRound.BestHand(round.Seats[viewerIndex].Hole, round.Board).Name : null,
                HistoryCount = chipHistory.Count, ChipHistory = includeChipHistory ? chipHistory.ToArray() : null,
                PreviousHand = previousHand, ChatHistory = chatHistory.ToArray(), SocialHistory = socialHistory.ToArray()
            };
        }

        internal LanRoomSummary Summary(int port)
        {
            Player host = players[0];
            if (host == null)
                return null;
            return new LanRoomSummary
            {
                Protocol = PartyWire.Version, Id = RoomId, Port = port, Name = host.Profile.Nickname,
                Avatar = host.Profile.Avatar, Frame = host.Profile.Frame, Phase = Phase,
                Players = players.Count(player => player != null && !player.Spectator), Settings = Settings.Copy(),
                Spectators = players.Count(player => player?.Spectator == true)
            };
        }

        internal static Card Unpack(int card) => new Card(card % 13 + 1, (Suit)(card / 13));

        private static int[] Pack(IEnumerable<Card> cards) => cards.Select(card => 13 * (int)card.Suit + card.Rank - 1).ToArray();

        private int SeatFor(int peer) => Array.FindIndex(players, player => player?.Connected == true && player.Peer == peer);

        private PartySeatView SeatView(int seat, int viewer)
        {
            Player player = players[seat];
            if (player == null)
                return new PartySeatView { Seat = seat };

            int index = Array.IndexOf(atTable, seat);
            HoldemRound.Seat current = index < 0 ? null : round.Seats[index];
            bool revealed = current != null && (seat == viewer || (round.Showdown && !current.Folded));
            long stack = player.Spectator ? 0 : player.Chips == null ? Settings.StartingChips : ChipStackAllocator.Value(player.Chips);
            int[] bestFive = null;
            if (round?.Showdown == true && current != null && !current.Folded)
            {
                bestFive = new int[5];
                HoldemRound.BestHand(current.Hole, round.Board, bestFive);
            }
            return new PartySeatView
            {
                Seat = seat, Profile = player.Profile.ForViewer(seat == viewer), Ready = player.Ready, Connected = player.Connected,
                NextReady = player.NextReady,
                Host = player.Peer == hostPeer, Chips = player.Chips == null ? null : (long[])player.Chips.Clone(),
                Stack = stack, StreetBet = current?.StreetBet ?? 0, Paid = current?.TotalBet ?? 0,
                Folded = current?.Folded == true, AllIn = current?.Status.StartsWith("全押 ", StringComparison.Ordinal) == true && !current.Folded,
                Spectator = player.Spectator,
                Watching = Phase != PartyPhase.Playing ? stack == 0 || player.WatchingOnly : current == null,
                ChangedChips = player.ChangedChips, Vote = player.Vote, CanExtend = Eligible(player),
                Status = current?.Status, Hole = revealed ? Pack(current.Hole) : null,
                HandName = bestFive != null ? current.HandName : null, BestFiveIndices = bestFive, Award = current?.Award ?? 0,
                Net = round?.Result == null || current == null ? 0 : current.Payout - current.TotalBet
            };
        }

        private void Deal(double now)
        {
            ClearChanges();
            ClearNextHand();
            Hand++;
            Phase = PartyPhase.Playing;
            atTable = Enumerable.Range(0, MaxPlayers).Where(seat => Eligible(players[seat])).ToArray();
            int index = Array.FindIndex(atTable, seat => seat > button);
            if (index < 0)
                index = 0;
            button = atTable[index];
            potChips = new long[ChipStackAllocator.Denominations.Count];
            (int small, int big) = Settings.Blinds(Hand);
            var entrants = atTable.Select(seat => (players[seat].Profile.Nickname, ChipStackAllocator.Value(players[seat].Chips))).ToArray();
            round = new HoldemRound(random, entrants, index, small, big, collectChips: Collect);
            Advance(now);
        }

        private void Collect(int index, long amount)
        {
            Player player = players[atTable[index]];
            long[] paid = AutoChangeMaker.Pay(player.Chips, amount, out bool changed);
            player.ChangedChips |= changed;
            ChipStackAllocator.Add(potChips, paid);
        }

        private void CaptureHistory()
        {
            var stacks = new long?[MaxPlayers];
            for (int seat = 0; seat < stacks.Length; seat++)
                if (players[seat]?.Chips != null)
                    stacks[seat] = ChipStackAllocator.Value(players[seat].Chips);
            chipHistory.Add(new ChipHistoryPoint { HandIndex = Hand, Stacks = stacks });
        }

        private PartyHandReplay CaptureReplay(int[] board) => new PartyHandReplay
        {
            HandIndex = Hand, Pot = round.Pot, Board = board,
            Actions = round.Moves.Where(move => move.Action != HoldemAction.Check).TakeLast(PartyHandReplay.MaxActions)
                .Select(move => new PartyReplayAction
                {
                    Seat = atTable[move.Seat], Street = (int)move.Street, Action = (int)move.Action, Amount = move.Amount
                }).ToArray(),
            Winners = Enumerable.Range(0, atTable.Length).Where(index => round.Seats[index].Award > 0)
                .Select(index => new PartyReplayWinner
                {
                    Seat = atTable[index], Award = round.Seats[index].Award,
                    Net = round.Seats[index].Payout - round.Seats[index].TotalBet
                }).ToArray()
        };

        private void Apply(HoldemAction action, long raiseTo, double now)
        {
            if (!round.Act(round.Turn, action, raiseTo))
                throw new InvalidOperationException("The authoritative action was rejected after validation.");
            Advance(now);
        }

        private void ClearChanges()
        {
            foreach (Player player in players)
                if (player != null)
                    player.ChangedChips = false;
        }

        private void Advance(double now)
        {
            if (round.Result == null)
            {
                deadline = Settings.TurnSeconds > 0 ? now + Settings.TurnSeconds : double.PositiveInfinity;
                return;
            }

            string time = utcNow().ToString("O");
            int[] board = Pack(round.Board);
            for (int index = 0; index < atTable.Length; index++)
            {
                Player player = players[atTable[index]];
                HoldemRound.Seat seat = round.Seats[index];
                ChipStackAllocator.Add(player.Chips, AutoChangeMaker.Pay(potChips, seat.Payout, out bool madeChange));
                player.ChangedChips |= madeChange;
                StudHand hand = board.Length < 3 ? default : HoldemRound.BestHand(seat.Hole, round.Board);
                int playerIndex = index;
                var record = new PartyHandRecord
                {
                    Id = RoomId + "-" + match + "-" + Hand, TimeUtc = time, Hole = Pack(seat.Hole), Board = board,
                    Net = seat.Payout - seat.TotalBet, Won = seat.Award, Strength = hand.Strength,
                    HandName = board.Length < 3 ? null : hand.Name,
                    Voluntary = round.Moves.Any(move => move.Seat == playerIndex && move.Street == HoldemStreet.Preflop &&
                        (move.Action == HoldemAction.Call || move.Action == HoldemAction.Raise))
                };
                player.Profile.Career?.Apply(record);
                player.WasShort |= ChipStackAllocator.Value(player.Chips) * 5 < Settings.StartingChips;
                if (round.Showdown && !seat.Folded)
                    player.BestStrength = Math.Max(player.BestStrength, record.Strength);
                if (record.Won > 0)
                    Grant(player, PartyHonor.FirstPot);
                if (player.Connected)
                    HandSettled?.Invoke(player.Peer, record);
            }

            CaptureHistory();
            previousHand = CaptureReplay(board);
            if (Hand >= plannedHands || EligibleCount() < 2)
                Finish();
            else
            {
                Phase = PartyPhase.BetweenHands;
                nextHandDeadline = now + Settings.NextHandSeconds;
            }
        }

        private void Finish()
        {
            ClearNextHand();
            Phase = PartyPhase.Finished;
            var sorted = Enumerable.Range(0, MaxPlayers).Where(seat => players[seat]?.Chips != null)
                .Select(seat => new PartyStanding
                {
                    Seat = seat, Stack = ChipStackAllocator.Value(players[seat].Chips)
                })
                .OrderByDescending(row => row.Stack).ToArray();
            int bestHand = sorted.Max(row => players[row.Seat].BestStrength);
            int social = sorted.Max(row => players[row.Seat].Interactions);
            for (int index = 0; index < sorted.Length; index++)
            {
                PartyStanding row = sorted[index];
                Player player = players[row.Seat];
                row.Rank = index > 0 && sorted[index - 1].Stack == row.Stack ? sorted[index - 1].Rank : index + 1;
                row.Net = row.Stack - Settings.StartingChips;
                var honors = new List<string>();
                if (row.Rank == 1) honors.Add("MVP 大赢家");
                if (bestHand > 0 && player.BestStrength == bestHand) honors.Add("天选好牌王");
                if (row.Net < 0 && row.Stack == sorted[sorted.Length - 1].Stack) honors.Add("慈善散财童子");
                if (social > 0 && player.Interactions == social) honors.Add("全场焦点 · 互动王");
                row.Honors = honors.ToArray();

                // A room emptied by departures still has a ledger, but awards require a completed match.
                bool sweep = row.Stack == TotalStartingChips;
                if (Hand < plannedHands && sorted[0].Stack != TotalStartingChips)
                    continue;
                Grant(player, PartyHonor.FirstMatch);
                if (row.Rank != 1 || !Eligible(player))
                    continue;
                if (entrants == MaxPlayers) Grant(player, PartyHonor.FullTableChampion);
                if (player.WasShort) Grant(player, PartyHonor.Comeback);
                if (sweep) Grant(player, PartyHonor.Sweep);
                if (Settings.BlindInterval > 0) Grant(player, PartyHonor.TournamentChampion);
            }
            standings = sorted;
        }
    }
}
