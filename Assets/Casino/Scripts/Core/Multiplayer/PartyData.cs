using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Casino
{
    public sealed class PartySettings
    {
        public int StartingChips = 5000;
        public int SmallBlind = 25;
        public int BigBlind = 50;
        public int BlindInterval;
        public int Hands = 10;
        public int TurnSeconds = 25;
        public int NextHandSeconds = 5;

        private static readonly int[] Levels =
            { 2, 3, 4, 5, 6, 8, 10, 12, 16, 20, 24, 30, 40, 50, 60, 80, 100 };

        [OnDeserializing]
        private void DefaultNextHandSeconds(StreamingContext context) => NextHandSeconds = 5;

        internal bool IsValid => StartingChips > 0 && SmallBlind > 0 && BigBlind > SmallBlind &&
            Hands > 0 && (TurnSeconds == 0 || TurnSeconds == 15 || TurnSeconds == 25) &&
            (NextHandSeconds == 0 || NextHandSeconds == 5 || NextHandSeconds == 8) &&
            (BlindInterval == 0 || BlindInterval == 2 || BlindInterval == 3 || BlindInterval == 5);

        internal PartySettings Copy() => (PartySettings)MemberwiseClone();

        internal static bool TryReadAmount(string input, out long value)
        {
            string text = input?.Trim() ?? string.Empty;
            CultureInfo culture = CultureInfo.InvariantCulture;
            return long.TryParse(text, NumberStyles.AllowThousands, culture, out value) && value > 0 &&
                (!text.Contains(",") || text == value.ToString("N0", culture));
        }

        internal int BlindLevel(int hand) => BlindInterval == 0 ? 1 : (Math.Max(1, hand) - 1) / BlindInterval + 1;

        internal static (int Small, int Big) RecommendBlinds(int startingChips)
        {
            int limit = startingChips / 200;
            int scale = 1;
            while (limit / scale >= 10)
                scale *= 10;
            int digit = limit / scale;
            int small = (digit >= 5 ? 5 : digit >= 2 ? 2 : 1) * scale;
            if (digit >= 2 && digit < 5 && startingChips / 200.0 >= 2.5 * scale)
                small = Math.Max(small, 5 * scale / 2);
            return (small, small * 2);
        }

        internal (int Small, int Big) Blinds(int hand)
        {
            int index = BlindLevel(hand) - 1;
            long factor = Levels[index % Levels.Length];
            int cycle = index / Levels.Length;
            for (int i = 0; i < cycle && factor < int.MaxValue * 2L; i++)
                factor *= 60;
            int small = ScaleBlind(SmallBlind, factor, int.MaxValue - 1);
            int big = ScaleBlind(BigBlind, factor, int.MaxValue);
            return (small, big);
        }

        private static int ScaleBlind(int blind, long factor, int maximum) =>
            factor >= 2L * maximum / blind + 1 ? maximum :
                (int)Math.Min(maximum, (blind * factor + 1) / 2);
    }

    public sealed class PartyCareer
    {
        public long Hands;
        public long Wins;
        public long Voluntary;
        public long LargestWin;
        public int BestStrength;
        public string BestHand;

        internal double WinRate => Hands == 0 ? 0 : (double)Wins / Hands;
        internal double Vpip => Hands == 0 ? 0 : (double)Voluntary / Hands;

        internal PartyCareer Copy() => (PartyCareer)MemberwiseClone();

        internal void Apply(PartyHandRecord record)
        {
            if (Hands < long.MaxValue)
                Hands++;
            if (record.Won > 0 && Wins < Hands)
                Wins++;
            if (record.Voluntary && Voluntary < Hands)
                Voluntary++;
            LargestWin = Math.Max(LargestWin, record.Won);
            if (record.Strength > BestStrength)
            {
                BestStrength = record.Strength;
                BestHand = record.HandName;
            }
        }
    }

    public sealed class PartyHandRecord
    {
        public string Id;
        public string TimeUtc;
        public int[] Hole;
        public int[] Board;
        public long Net;
        public long Won;
        public bool Voluntary;
        public int Strength;
        public string HandName;
    }

    public sealed class PartyProfile
    {
        public string PlayerId;
        public string Nickname;
        public string Title;
        public int Avatar;
        public int Frame;
        public bool CustomAvatar;
        public bool PublicStats;
        public PartyCareer Career;
        public PartyHandRecord[] Recent;

        internal PartyCard Card(IReadOnlyDictionary<CosmeticCategory, string> equipped = null) => new PartyCard
        {
            PlayerId = PlayerId, Nickname = Nickname, Title = Title, Avatar = Avatar, Frame = Frame,
            PublicStats = PublicStats, Career = PublicStats ? Career?.Copy() : null,
            CardBackId = Equipped(equipped, CosmeticCategory.CardBack),
            TableThemeId = Equipped(equipped, CosmeticCategory.TableTheme),
            AvatarFrameId = Equipped(equipped, CosmeticCategory.AvatarFrame),
            PartyEffectId = Equipped(equipped, CosmeticCategory.PartyEffect)
        };

        private static string Equipped(IReadOnlyDictionary<CosmeticCategory, string> equipped, CosmeticCategory category) =>
            equipped != null && equipped.TryGetValue(category, out string id) ? id : null;
    }

    public sealed class PartyCard
    {
        public string PlayerId;
        public string EffectIdentity;
        public string Nickname;
        public string Title;
        public int Avatar;
        public int Frame;
        public bool CustomAvatar;
        public bool PublicStats;
        public PartyCareer Career;
        public string AvatarHash;
        public string CardBackId;
        public string TableThemeId;
        public string AvatarFrameId;
        public string PartyEffectId;

        internal PartyCard ForViewer(bool owner)
        {
            var card = (PartyCard)MemberwiseClone();
            if (!owner)
                card.PlayerId = null;
            card.Career = PublicStats ? Career?.Copy() : null;
            return card;
        }

        internal static PartyCard Sanitize(PartyCard supplied)
        {
            if (supplied == null || !Guid.TryParse(supplied.PlayerId, out Guid id) || id == Guid.Empty)
                return null;

            string nickname = Clean(supplied.Nickname, 20);
            PartyCareer stats = supplied.Career;
            long hands = Math.Max(0, stats?.Hands ?? 0);
            var career = supplied.PublicStats ? new PartyCareer
            {
                Hands = hands, Wins = Math.Clamp(stats?.Wins ?? 0, 0, hands),
                Voluntary = Math.Clamp(stats?.Voluntary ?? 0, 0, hands),
                LargestWin = Math.Clamp(stats?.LargestWin ?? 0, 0, 8L * int.MaxValue),
                BestStrength = Math.Clamp(stats?.BestStrength ?? 0, 0, 10 << 24),
                BestHand = Clean(stats?.BestHand, 18)
            } : null;
            string title = AchievementTracker.Catalog.FirstOrDefault(definition => definition.Id == supplied.Title)?.Id;
            return new PartyCard
            {
                PlayerId = id.ToString("N"), Nickname = nickname.Length == 0 ? "雅局玩家" : nickname,
                Title = title, Avatar = Math.Clamp(supplied.Avatar, 0, 11),
                Frame = Math.Clamp(supplied.Frame, 0, 3), PublicStats = supplied.PublicStats, Career = career,
                AvatarHash = PartyAvatar.IsHash(supplied.AvatarHash) ? supplied.AvatarHash : null,
                CardBackId = CosmeticId(supplied.CardBackId, CosmeticCategory.CardBack),
                TableThemeId = CosmeticId(supplied.TableThemeId, CosmeticCategory.TableTheme),
                AvatarFrameId = CosmeticId(supplied.AvatarFrameId, CosmeticCategory.AvatarFrame),
                PartyEffectId = CosmeticId(supplied.PartyEffectId, CosmeticCategory.PartyEffect)
            };
        }

        private static string CosmeticId(string id, CosmeticCategory category) =>
            CosmeticCatalog.TryGet(id, out CosmeticItem item) && item.Category == category ? item.Id : null;

        internal static string Clean(string value, int maximum)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;
            var clean = new StringBuilder();
            int characters = 0;
            for (int index = 0; index < value.Length && characters < maximum;)
            {
                int length = char.IsSurrogatePair(value, index) ? 2 : 1;
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(value, index);
                if (category != UnicodeCategory.Control && category != UnicodeCategory.Format &&
                    category != UnicodeCategory.Surrogate && category != UnicodeCategory.LineSeparator &&
                    category != UnicodeCategory.ParagraphSeparator && (characters != 0 || !char.IsWhiteSpace(value, index)))
                {
                    clean.Append(value, index, length);
                    characters++;
                }
                index += length;
            }
            return clean.ToString().TrimEnd();
        }
    }

    internal sealed class PartyProfileStore
    {
        private readonly string directory;

        internal PartyProfileStore(string directory) => this.directory = directory;

        internal AchievementTracker Honors(int slot) =>
            new AchievementTracker(Path.Combine(directory, "honors-" + slot), new AccountLedger(Path.Combine(directory, "..")));

        internal void ResetAllHonors() => ResetAllHonorsInDirectory(directory);

        internal static void ResetAllHonorsInDirectory(string multiplayerDirectory)
        {
            if (string.IsNullOrWhiteSpace(multiplayerDirectory) || !Directory.Exists(multiplayerDirectory))
                return;
            for (int slot = 1; slot <= 8; slot++)
            {
                string dir = Path.Combine(multiplayerDirectory, "honors-" + slot);
                if (Directory.Exists(dir))
                    new AchievementTracker(dir, null).ResetAll();
            }
        }

        internal string AvatarPathFor(int slot)
        {
            if (slot < 1 || slot > 8)
                throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(directory, "avatars", "profile-" + slot + ".png");
        }

        internal static bool TrySlotFromArguments(string[] args, out int slot)
        {
            slot = 1;
            if (args == null)
                return false;
            int index = Array.IndexOf(args, "-profile");
            if (index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out int parsed) &&
                parsed >= 1 && parsed <= 8)
            {
                slot = parsed;
                return true;
            }
            return false;
        }

        internal static int SlotFromArguments(string[] args) =>
            TrySlotFromArguments(args, out int slot) ? slot : 1;

        internal PartyProfile Load(int slot)
        {
            string path = PathFor(slot);
            if (File.Exists(path))
            {
                PartyProfile profile = PartyJson.Decode<PartyProfile>(File.ReadAllBytes(path));
                if (!Guid.TryParse(profile?.PlayerId, out Guid id) || id == Guid.Empty)
                    throw new IOException("联机档案的玩家 ID 无效。");
                profile.Career ??= new PartyCareer();
                profile.Recent ??= Array.Empty<PartyHandRecord>();
                return profile;
            }
            var created = new PartyProfile
            {
                PlayerId = Guid.NewGuid().ToString("N"), Nickname = "雅局玩家 " + slot, Avatar = (slot - 1) % 12,
                Career = new PartyCareer(), Recent = Array.Empty<PartyHandRecord>()
            };
            Save(slot, created);
            return created;
        }

        internal void Save(int slot, PartyProfile profile)
        {
            string path = PathFor(slot);
            Directory.CreateDirectory(directory);
            string staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(staging, PartyJson.Encode(profile));
                if (File.Exists(path))
                    File.Replace(staging, path, null);
                else
                    File.Move(staging, path);
            }
            finally
            {
                if (File.Exists(staging))
                    File.Delete(staging);
            }
        }

        internal void Record(int slot, PartyProfile profile, PartyHandRecord record)
        {
            if (profile.Recent.Any(hand => hand.Id == record.Id))
                return;

            var career = profile.Career.Copy();
            career.Apply(record);
            PartyHandRecord[] recent = new[] { record }.Concat(profile.Recent).Take(30).ToArray();
            var updated = new PartyProfile
            {
                PlayerId = profile.PlayerId, Nickname = profile.Nickname, Title = profile.Title, Avatar = profile.Avatar,
                Frame = profile.Frame, CustomAvatar = profile.CustomAvatar, PublicStats = profile.PublicStats,
                Career = career, Recent = recent
            };
            Save(slot, updated);
            profile.Career = career;
            profile.Recent = recent;
        }

        private string PathFor(int slot)
        {
            if (slot < 1 || slot > 8)
                throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(directory, "profile-" + slot + ".json");
        }
    }

    internal static class PartyJson
    {
        internal static byte[] Encode<T>(T value)
        {
            using var stream = new MemoryStream();
            new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
            return stream.ToArray();
        }

        internal static T Decode<T>(byte[] data)
        {
            using var stream = new MemoryStream(data, false);
            return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
        }
    }

    public enum PartyPhase { Waiting, Playing, BetweenHands, Finished }

    public enum PartyProp { Flowers, Coffee, Champagne, Egg, IceWater, Fan }
    public enum PartyVote { Pending, Yes, No }

    public sealed class PartySocialEvent
    {
        public bool Phrase;
        public int Value;
        public int From;
        public int Target;
    }

    public sealed class PartyChatEvent
    {
        public int From;
        public string Nickname;
        public string TimeUtc;
        public string Text;
        public bool IsSystem;

        internal const double Cooldown = 1.2;
        internal const int MaxCharacters = 80;
        internal const int MaxUtf8Bytes = 320;

        internal bool IsValid =>
            (IsSystem ? From == -1 : From >= 0 && From < HoldemPartyServer.MaxPlayers) &&
            !string.IsNullOrEmpty(Nickname) && Nickname == PartyCard.Clean(Nickname, 20) &&
            DateTimeOffset.TryParseExact(TimeUtc, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) &&
            time.Offset == TimeSpan.Zero && !string.IsNullOrEmpty(Text) &&
            Encoding.UTF8.GetByteCount(Text) <= MaxUtf8Bytes && Text == PartyCard.Clean(Text, MaxCharacters);
    }

    internal static class PartySocial
    {
        internal const double Cooldown = 2;
        internal static readonly string[] Props = { "送鲜花", "送热咖啡", "敬香槟", "扔鸡蛋", "泼冰水桶", "折扇拍打" };
        internal static readonly string[] Phrases =
        {
            "快点吧，花儿都谢了", "全押！生死看淡", "好牌，佩服佩服", "承让承让",
            "这手我想想", "险些中了你的计", "好久不见，牌桌见", "再来三手！"
        };
    }

    public sealed class PartyStanding
    {
        public int Seat;
        public int Rank;
        public long Stack;
        public long Net;
        public string[] Honors;
    }

    public enum PartyHonor
    {
        FirstMatch, FullTableChampion, Comeback, Sweep, TournamentChampion, Extension, Flowers, Eggs, FirstPot
    }

    public sealed class PartyHonorProgress
    {
        public PartyHonor Honor;
        public int Value;
    }

    public sealed class PartySeatView
    {
        public int Seat;
        public PartyCard Profile;
        public bool Ready;
        public bool Connected;
        public bool NextReady;
        public bool Host;
        public bool Folded;
        public bool AllIn;
        public bool Watching;
        public bool ChangedChips;
        public long[] Chips;
        public long Stack;
        public long StreetBet;
        public long Paid;
        public string Status;
        public int[] Hole;
        public string HandName;
        public long Award;
        public long Net;
        public PartyVote Vote;
        public bool CanExtend;
    }

    public sealed class PartyPotView
    {
        public long Amount;
        public int[] Winners;
    }

    public sealed class PartySnapshot
    {
        public PartySettings Settings;
        public PartyPhase Phase;
        public int Me;
        public int Hand;
        public int Match;
        public int PlannedHands;
        public int BlindLevel;
        public int HandsToBlind;
        public int NextSmallBlind;
        public int NextBigBlind;
        public int Revision;
        public int Button;
        public int Turn;
        public int SmallBlindSeat;
        public int BigBlindSeat;
        public int SmallBlind;
        public int BigBlind;
        public int Street;
        public int[] Board;
        public PartySeatView[] Seats;
        public PartyPotView[] Pots;
        public long Pot;
        public bool Showdown;
        public long ToCall;
        public long MinimumRaiseTo;
        public long MaximumRaiseTo;
        public bool MayRaise;
        public double SecondsLeft;
        public double NextHandCountdown;
        public double VoteSeconds;
        public bool VoteExpired;
        public int VoteRound;
        public PartyStanding[] Standings;

        internal bool IsValidFor(string playerId)
        {
            if (Settings?.IsValid != true || !Enum.IsDefined(typeof(PartyPhase), Phase) ||
                Street < (int)HoldemStreet.Preflop || Street > (int)HoldemStreet.River ||
                !PartyWire.ValidCards(Board, 0, 5) || Seats?.Length != HoldemPartyServer.MaxPlayers ||
                Pots == null || Pots.Length >= HoldemPartyServer.MaxPlayers ||
                Standings == null || Standings.Length > HoldemPartyServer.MaxPlayers ||
                !PartyWire.Finite(SecondsLeft) || !PartyWire.Finite(VoteSeconds) ||
                (Phase == PartyPhase.BetweenHands && Settings.NextHandSeconds > 0
                    ? !PartyWire.Finite(NextHandCountdown) || NextHandCountdown < 0 || NextHandCountdown > Settings.NextHandSeconds
                    : NextHandCountdown != -1))
                return false;

            for (int index = 0; index < Seats.Length; index++)
            {
                PartySeatView seat = Seats[index];
                if (seat == null || seat.Seat != index || seat.Stack < 0 ||
                    (seat.Profile != null && string.IsNullOrEmpty(seat.Profile.Nickname)) ||
                    (seat.Profile?.EffectIdentity != null && !Guid.TryParseExact(seat.Profile.EffectIdentity, "N", out _)) ||
                    (seat.NextReady && (Phase != PartyPhase.BetweenHands || !seat.Connected || seat.Profile == null)) ||
                    (seat.Profile?.AvatarHash != null && (!seat.Connected || !PartyAvatar.IsHash(seat.Profile.AvatarHash))) ||
                    (seat.Hole != null && (!PartyWire.ValidCards(seat.Hole, 2, 2) ||
                        (index != Me && (!Showdown || seat.Folded)))) ||
                    (seat.Chips != null && (seat.Chips.Length != ChipStackAllocator.Denominations.Count ||
                        seat.Chips.Any(count => count < 0))) ||
                    (seat.Profile?.PublicStats == false && seat.Profile.Career != null))
                    return false;
            }

            return IsOccupied(Me) && Guid.TryParse(Seats[Me].Profile.PlayerId, out Guid actual) &&
                Guid.TryParse(playerId, out Guid expected) && actual == expected &&
                (Phase != PartyPhase.Playing || (IsOccupied(Turn) && IsOccupied(Button) &&
                    IsOccupied(SmallBlindSeat) && IsOccupied(BigBlindSeat))) &&
                Pots.All(pot => pot != null && pot.Amount > 0 && pot.Winners != null &&
                    pot.Winners.Length > 0 && pot.Winners.Length <= Seats.Length && pot.Winners.All(IsOccupied)) &&
                Standings.All(row => row?.Honors != null && IsOccupied(row.Seat));

            bool IsOccupied(int seat) => seat >= 0 && seat < Seats.Length && Seats[seat].Profile != null;
        }
    }

    public sealed class LanRoomSummary
    {
        public int Protocol;
        public string Id;
        public string Name;
        public int Avatar;
        public int Frame;
        public int Players;
        public int Port;
        public PartySettings Settings;
        public PartyPhase Phase;
    }
}
