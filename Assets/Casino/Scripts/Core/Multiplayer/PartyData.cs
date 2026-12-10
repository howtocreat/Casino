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

    public sealed class SoloCareer
    {
        public long TotalHands;
        public long Wins;
        public long Losses;
        public long Pushes;
        public decimal TotalWagered;
        public decimal NetProfitLoss;
        public decimal BiggestSingleWin;

        internal SoloCareer Copy() => (SoloCareer)MemberwiseClone();

        internal void Record(RoundResult round)
        {
            TotalWagered += round.Wager;
            NetProfitLoss += round.Profit;
            BiggestSingleWin = Math.Max(BiggestSingleWin, round.Profit);
            if (TotalHands == long.MaxValue)
                return;
            TotalHands++;
            switch (round.Outcome)
            {
                case RoundOutcome.Win: Wins++; break;
                case RoundOutcome.Loss: Losses++; break;
                case RoundOutcome.Push: Pushes++; break;
            }
        }

        internal static SoloCareer Sanitize(SoloCareer supplied)
        {
            if (supplied == null)
                return new SoloCareer();
            var summary = supplied.Copy();
            summary.TotalHands = Math.Max(0, summary.TotalHands);
            summary.Wins = Math.Clamp(summary.Wins, 0, summary.TotalHands);
            summary.Losses = Math.Clamp(summary.Losses, 0, summary.TotalHands - summary.Wins);
            summary.Pushes = Math.Clamp(summary.Pushes, 0, summary.TotalHands - summary.Wins - summary.Losses);
            summary.TotalWagered = Math.Max(0m, summary.TotalWagered);
            summary.BiggestSingleWin = Math.Max(0m, summary.BiggestSingleWin);
            return summary;
        }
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
        public bool PublicSoloStats;
        public PartyCareer Career;
        public SoloCareer SoloCareer = new SoloCareer();
        public PartyHandRecord[] Recent;

        [OnDeserialized]
        private void InitializeCareers(StreamingContext context)
        {
            Career ??= new PartyCareer();
            SoloCareer ??= new SoloCareer();
            Recent ??= Array.Empty<PartyHandRecord>();
        }

        internal PartyProfile Copy() => (PartyProfile)MemberwiseClone();

        internal PartyCard Card(IReadOnlyDictionary<CosmeticCategory, string> equipped = null) => new PartyCard
        {
            PlayerId = PlayerId, Nickname = Nickname, Title = Title, Avatar = Avatar, Frame = Frame,
            PublicStats = PublicStats, Career = PublicStats ? Career?.Copy() : null,
            PublicSoloStats = PublicSoloStats, SoloCareer = PublicSoloStats ? SoloCareer?.Copy() : null,
            CardBackId = PartyCosmetics.Equipped(equipped, CosmeticCategory.CardBack),
            TableThemeId = PartyCosmetics.Equipped(equipped, CosmeticCategory.TableTheme),
            AvatarFrameId = PartyCosmetics.Equipped(equipped, CosmeticCategory.AvatarFrame),
            ChipStyleId = PartyCosmetics.Equipped(equipped, CosmeticCategory.ChipStyle),
            PartyEffectId = PartyCosmetics.Equipped(equipped, CosmeticCategory.PartyEffect)
        };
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
        public bool PublicSoloStats;
        public PartyCareer Career;
        public SoloCareer SoloCareer;
        public string AvatarHash;
        public string CardBackId;
        public string TableThemeId;
        public string AvatarFrameId;
        public string ChipStyleId;
        public string PartyEffectId;

        internal PartyCard ForViewer(bool owner)
        {
            var card = (PartyCard)MemberwiseClone();
            if (!owner)
                card.PlayerId = null;
            card.Career = PublicStats ? Career?.Copy() : null;
            card.SoloCareer = PublicSoloStats ? SoloCareer?.Copy() : null;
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
                PublicSoloStats = supplied.PublicSoloStats,
                SoloCareer = supplied.PublicSoloStats ? SoloCareer.Sanitize(supplied.SoloCareer) : null,
                AvatarHash = PartyAvatar.IsHash(supplied.AvatarHash) ? supplied.AvatarHash : null,
                CardBackId = PartyCosmetics.ValidId(supplied.CardBackId, CosmeticCategory.CardBack) ? supplied.CardBackId : null,
                TableThemeId = PartyCosmetics.ValidId(supplied.TableThemeId, CosmeticCategory.TableTheme) ? supplied.TableThemeId : null,
                AvatarFrameId = PartyCosmetics.ValidId(supplied.AvatarFrameId, CosmeticCategory.AvatarFrame) ? supplied.AvatarFrameId : null,
                ChipStyleId = PartyCosmetics.ValidId(supplied.ChipStyleId, CosmeticCategory.ChipStyle) ? supplied.ChipStyleId : null,
                PartyEffectId = PartyCosmetics.ValidId(supplied.PartyEffectId, CosmeticCategory.PartyEffect) ? supplied.PartyEffectId : null
            };
        }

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
            PartyProfile updated = profile.Copy();
            updated.Career = career;
            updated.Recent = recent;
            Save(slot, updated);
            profile.Career = career;
            profile.Recent = recent;
        }

        internal void RecordSolo(int slot, PartyProfile profile, RoundResult round)
        {
            PartyProfile updated = profile.Copy();
            updated.SoloCareer = (profile.SoloCareer ?? new SoloCareer()).Copy();
            updated.SoloCareer.Record(round);
            Save(slot, updated);
            profile.SoloCareer = updated.SoloCareer;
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

    public enum PartyProp
    {
        Flowers, Coffee, Champagne, Egg, IceWater, Fan,
        FoldingFan, ChampagneToast, JadeThumb, GoldenIngot, ChampagneTower, Fireworks, DragonSalute, MacauFireworks
    }
    public enum PartyVote { Pending, Yes, No }

    public sealed class PartyCosmetics
    {
        public string CardBackId;
        public string TableThemeId;
        public string AvatarFrameId;
        public string ChipStyleId;
        public string PartyEffectId;

        internal bool IsValid => ValidId(CardBackId, CosmeticCategory.CardBack) &&
            ValidId(TableThemeId, CosmeticCategory.TableTheme) && ValidId(AvatarFrameId, CosmeticCategory.AvatarFrame) &&
            ValidId(ChipStyleId, CosmeticCategory.ChipStyle) && ValidId(PartyEffectId, CosmeticCategory.PartyEffect);

        internal static bool ValidId(string id, CosmeticCategory category) =>
            id == null || (CosmeticCatalog.TryGet(id, out CosmeticItem item) && item.Category == category);

        internal static string Equipped(IReadOnlyDictionary<CosmeticCategory, string> equipped, CosmeticCategory category) =>
            equipped != null && equipped.TryGetValue(category, out string id) ? id : null;

        internal void Apply(PartyCard card)
        {
            card.CardBackId = CardBackId;
            card.TableThemeId = TableThemeId;
            card.AvatarFrameId = AvatarFrameId;
            card.ChipStyleId = ChipStyleId;
            card.PartyEffectId = PartyEffectId;
        }
    }

    public sealed class PartySocialEvent
    {
        public bool Phrase;
        public int Value;
        public int From;
        public int Target;
        public int Count = 1;
        public string ItemId;

        [OnDeserializing]
        private void RequireCountOnWire(StreamingContext context) => Count = 0;

        internal bool IsValid => From >= 0 && From < HoldemPartyServer.MaxMembers &&
            (Phrase
                ? Count == 1 && ItemId == null && Target == -1 && Value >= 0 && Value < PartySocial.Phrases.Length
                : Target >= 0 && Target < HoldemPartyServer.MaxMembers && Target != From &&
                    PartySocial.ValidProp(Value, Count, ItemId));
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
            (IsSystem ? From == -1 : From >= 0 && From < HoldemPartyServer.MaxMembers) &&
            !string.IsNullOrEmpty(Nickname) && Nickname == PartyCard.Clean(Nickname, 20) &&
            DateTimeOffset.TryParseExact(TimeUtc, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) &&
            time.Offset == TimeSpan.Zero && !string.IsNullOrEmpty(Text) &&
            Encoding.UTF8.GetByteCount(Text) <= MaxUtf8Bytes && Text == PartyCard.Clean(Text, MaxCharacters);
    }

    internal static class PartySocial
    {
        internal sealed class PropOption
        {
            internal readonly PartyProp Value;
            internal readonly string Id;
            internal readonly string Name;
            internal readonly CosmeticRarity Rarity;
            internal readonly int Price;
            internal readonly bool SingleUse;

            internal PropOption(PartyProp value, string name, CosmeticRarity rarity = CosmeticRarity.Common,
                string id = null, int price = 0, bool singleUse = false)
            {
                Value = value;
                Id = id;
                Name = name;
                Rarity = rarity;
                Price = price;
                SingleUse = singleUse;
            }

            internal PropOption(PartyProp value, InteractionProp prop) : this(value, prop.Name, prop.Rarity, prop.Id, prop.JincanPrice) { }
        }

        internal const int FeedLimit = 12;
        internal const double Cooldown = 2;
        internal static readonly IReadOnlyList<PropOption> Options = Array.AsReadOnly(new[]
        {
            new PropOption(PartyProp.Flowers, "送鲜花"),
            new PropOption(PartyProp.Coffee, "热咖啡"),
            new PropOption(PartyProp.Egg, "扔鸡蛋"),
            new PropOption(PartyProp.IceWater, "泼冰水桶"),
            new PropOption(PartyProp.FoldingFan, CosmeticCatalog.Props[0]),
            new PropOption(PartyProp.ChampagneToast, CosmeticCatalog.Props[1]),
            new PropOption(PartyProp.JadeThumb, CosmeticCatalog.Props[2]),
            new PropOption(PartyProp.GoldenIngot, CosmeticCatalog.Props[3]),
            new PropOption(PartyProp.ChampagneTower, "璀璨香槟塔", CosmeticRarity.Epic, "prop-champagne-tower", 5, true),
            new PropOption(PartyProp.Fireworks, "满堂烟花", CosmeticRarity.Epic, "prop-fireworks", 10, true),
            new PropOption(PartyProp.DragonSalute, "金龙贺岁礼炮", CosmeticRarity.Legendary, "prop-dragon-salute", 20, true),
            new PropOption(PartyProp.MacauFireworks, "澳门夜空烟火秀", CosmeticRarity.Legendary, "prop-macau-fireworks", 30, true)
        });
        private static readonly Dictionary<int, PropOption> OptionsByValue = Options.ToDictionary(option => (int)option.Value);
        private static readonly Dictionary<string, PropOption> PaidOptionsById =
            Options.Where(option => option.Id != null).ToDictionary(option => option.Id, StringComparer.Ordinal);
        private static readonly string[] LegacyProps = { "送鲜花", "热咖啡", "敬香槟", "扔鸡蛋", "泼冰水桶", "折扇拍打" };
        private static readonly string[] Consumables =
            { "prop-flowers-single", "prop-coffee-single", "prop-champagne-single", "prop-egg-single", "prop-ice-water-single", "prop-fan-single" };
        internal static readonly string[] Phrases =
        {
            "快点吧，花儿都谢了", "全押！生死看淡", "好牌，佩服佩服", "承让承让",
            "这手我想想", "险些中了你的计", "好久不见，牌桌见", "再来三手！"
        };

        internal static bool IsPermanent(string id) =>
            CosmeticCatalog.TryGetProp(id, out _) || IsLegacyEffect(id);

        private static bool IsLegacyEffect(string id) => CosmeticCatalog.TryGet(id, out CosmeticItem item) &&
            item.Category == CosmeticCategory.PartyEffect && item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale);

        internal static bool IsConsumable(string id) => Array.IndexOf(Consumables, id) >= 0 ||
            PaidOption(id)?.SingleUse == true;

        internal static PropOption PaidOption(string id) =>
            id != null && PaidOptionsById.TryGetValue(id, out PropOption option) ? option : null;

        internal static PropOption LocalPaidProp(int value) =>
            value >= LegacyProps.Length && OptionsByValue.TryGetValue(value, out PropOption option) ? option : null;

        internal static bool IsLocalPaidProp(int value, string id) => LocalPaidProp(value) is PropOption option && id == option.Id;

        internal static string PropName(int value) =>
            OptionsByValue.TryGetValue(value, out PropOption option) ? option.Name : LegacyProps[value];

        internal static bool ValidProp(int value, int count, string id) =>
            (count == 1 || count == 10) && (value >= 0 && value < LegacyProps.Length
                ? id == null || id == Consumables[value] || IsLegacyEffect(id)
                : IsLocalPaidProp(value, id));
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
        public bool Spectator;
        public bool ChangedChips;
        public long[] Chips;
        public long Stack;
        public long StreetBet;
        public long Paid;
        public string Status;
        public int[] Hole;
        public string HandName;
        public int[] BestFiveIndices;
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

    public sealed class ChipHistoryPoint
    {
        public int HandIndex;
        // Indexed by seat. A null entry is a seat without a match buy-in.
        public long?[] Stacks;

        internal bool IsValid => HandIndex >= 0 && Stacks?.Length == HoldemPartyServer.MaxPlayers &&
            Stacks.All(stack => stack.GetValueOrDefault() >= 0) && Stacks.Count(stack => stack.HasValue) >= 2;
    }

    public sealed class PartyReplayAction
    {
        public int Seat;
        public int Street;
        public int Action;
        public long Amount;
    }

    public sealed class PartyReplayWinner
    {
        public int Seat;
        public long Award;
        public long Net;
    }

    public sealed class PartyHandReplay
    {
        internal const int MaxActions = 32;
        public int HandIndex;
        public long Pot;
        public int[] Board;
        public PartyReplayAction[] Actions;
        public PartyReplayWinner[] Winners;

        internal bool IsValid => HandIndex > 0 && Pot >= 0 && PartyWire.ValidCards(Board, 0, 5) &&
            Actions != null && Actions.Length <= MaxActions && Actions.All(action => action != null &&
                action.Seat >= 0 && action.Seat < HoldemPartyServer.MaxPlayers &&
                action.Street >= (int)HoldemStreet.Preflop && action.Street <= (int)HoldemStreet.River &&
                Enum.IsDefined(typeof(HoldemAction), action.Action) && action.Amount >= 0) &&
            Winners != null && Winners.Length <= HoldemPartyServer.MaxPlayers && Winners.All(winner => winner != null &&
                winner.Seat >= 0 && winner.Seat < HoldemPartyServer.MaxPlayers && winner.Award > 0);
    }

    public sealed class PartySnapshot
    {
        public string RoomId;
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
        public string ReconnectToken;
        public string CurrentBestHandName;
        public int HistoryCount;
        // PartyWire transfers points separately to stay within the TCP frame limit.
        [IgnoreDataMember]
        public IReadOnlyList<ChipHistoryPoint> ChipHistory;
        public PartyHandReplay PreviousHand;
        public PartyChatEvent[] ChatHistory;
        public PartySocialEvent[] SocialHistory;
        public Dictionary<string, int> PropGrants;

        internal bool IsValidFor(string playerId)
        {
            if (Settings?.IsValid != true || !Enum.IsDefined(typeof(PartyPhase), Phase) ||
                (RoomId != null && !Guid.TryParseExact(RoomId, "N", out _)) ||
                Street < (int)HoldemStreet.Preflop || Street > (int)HoldemStreet.River ||
                !PartyWire.ValidCards(Board, 0, 5) || Seats?.Length != HoldemPartyServer.MaxMembers ||
                !Guid.TryParseExact(ReconnectToken, "N", out _) ||
                HistoryCount != (Phase == PartyPhase.Waiting ? 0L : (long)Hand + (Phase == PartyPhase.Playing ? 0 : 1)) ||
                (PreviousHand != null && (!PreviousHand.IsValid || PreviousHand.HandIndex != HistoryCount - 1)) ||
                (HistoryCount > 1 && PreviousHand == null) ||
                ChatHistory == null || ChatHistory.Length > PartySocial.FeedLimit || ChatHistory.Any(chat => chat?.IsValid != true) ||
                SocialHistory == null || SocialHistory.Length > PartySocial.FeedLimit || SocialHistory.Any(social => social?.IsValid != true) ||
                (PropGrants != null && (PropGrants.Count > PartySocial.Options.Count || PropGrants.Any(grant =>
                    PartySocial.PaidOption(grant.Key) is not PartySocial.PropOption prop || grant.Value <= 0 ||
                    (!prop.SingleUse && grant.Value != 1)))) ||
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
                    (seat.Profile?.PublicStats == false && seat.Profile.Career != null) ||
                    (seat.Profile?.PublicSoloStats == false && seat.Profile.SoloCareer != null) ||
                    (index != Me && seat.Profile?.PlayerId != null) ||
                    (seat.Spectator && (!seat.Watching || seat.Ready || seat.NextReady || seat.CanExtend || seat.Chips != null ||
                        seat.Stack != 0 || seat.Hole != null)) ||
                    (seat.BestFiveIndices != null && (!Showdown || seat.Folded || seat.Hole == null ||
                        seat.BestFiveIndices.Length != 5 || seat.BestFiveIndices.Distinct().Count() != 5 ||
                        seat.BestFiveIndices.Any(card => card < 0 || card >= 2 + Board.Length))))
                    return false;
            }

            return IsOccupied(Me) && Guid.TryParse(Seats[Me].Profile.PlayerId, out Guid actual) &&
                Guid.TryParse(playerId, out Guid expected) && actual == expected &&
                (CurrentBestHandName == null || (Phase == PartyPhase.Playing && Board.Length >= 3 && Seats[Me].Hole != null)) &&
                (!Seats[Me].Spectator || (!MayRaise && ToCall == 0 && MinimumRaiseTo == 0 && MaximumRaiseTo == 0)) &&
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
        public int Spectators;
        public int Port;
        public PartySettings Settings;
        public PartyPhase Phase;
    }
}
