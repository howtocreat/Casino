using System;
using System.Linq;

namespace Casino
{
    public enum PatronPersona
    {
        BalancedScholar,
        HighRollerGambler,
        TightAggressive,
        DeceptiveTrickster,
        SteadyConservative,
        GenerousAction,
        VipSpectator,
        TemporaryGuest
    }

    internal sealed class CasinoPatron
    {
        internal readonly int Number;
        internal readonly PokerStyle Poker;
        internal readonly double Thrill;
        internal readonly double Patience;
        internal readonly double SpectatorChance;
        internal readonly double[] Interests;
        internal readonly GameKind Favorite;
        internal readonly string Name;
        internal readonly bool Temporary;
        internal readonly decimal StartingFunds;
        private readonly int[] rounds = new int[Enum.GetValues(typeof(GameKind)).Length];
        internal decimal Wallet { get; set; }
        internal long PokerChips { get; set; }
        internal PokerRead Read;
        internal CasinoTable Table { get; set; }
        internal int RoundsHere { get; set; }
        internal double ReadyAt { get; set; }
        internal int Visits { get; set; }
        internal GameKind? QueuedFor { get; set; }
        internal double QueuedAt { get; set; }
        internal int ReliefClaims { get; private set; }
        internal decimal Profit { get; private set; }
        internal decimal Funds => Wallet + PokerChips * (decimal)WagerLimits.ChipSize;
        internal decimal Return => Profit / (StartingFunds + ReliefClaims * (decimal)CasinoFloor.ReliefAmount);
        internal bool LowOnFunds => Funds < CasinoFloor.ReliefAmount / 2m;
        internal GameKind? MostPlayed => rounds.Sum() == 0 ? null : (GameKind)Array.IndexOf(rounds, rounds.Max());
        internal int MostPlayedRounds => rounds.Max();

        internal PatronPersona Persona
        {
            get
            {
                if (Temporary)
                    return PatronPersona.TemporaryGuest;
                if (SpectatorChance >= 1.0)
                    return PatronPersona.VipSpectator;
                if (Thrill >= 0.72 || (Poker.Loose >= 0.65 && Poker.Aggression >= 0.65))
                    return PatronPersona.HighRollerGambler;
                if (Poker.Loose <= 0.32 && Poker.Aggression >= 0.65)
                    return PatronPersona.TightAggressive;
                if (Poker.Deception >= 0.72 && Thrill >= 0.35)
                    return PatronPersona.DeceptiveTrickster;
                if (Thrill <= 0.38 || Poker.Risk <= 0.42)
                    return PatronPersona.SteadyConservative;
                if (Poker.Loose >= 0.58)
                    return PatronPersona.GenerousAction;
                return PatronPersona.BalancedScholar;
            }
        }

        internal string PersonaLabel => PersonaTitle(Persona);
        internal string PersonaSummary => PersonaDescription(Persona);

        internal static string PersonaTitle(PatronPersona persona) => persona switch
        {
            PatronPersona.HighRollerGambler => "搏杀派",
            PatronPersona.TightAggressive => "紧凶派",
            PatronPersona.DeceptiveTrickster => "诡道客",
            PatronPersona.SteadyConservative => "稳健客",
            PatronPersona.GenerousAction => "豪爽客",
            PatronPersona.VipSpectator => "观望名流",
            PatronPersona.TemporaryGuest => "临席客",
            _ => "博雅客"
        };

        internal static string PersonaDescription(PatronPersona persona) => persona switch
        {
            PatronPersona.HighRollerGambler => "偏爱高赔率险注与重码施压，敢于孤注一掷",
            PatronPersona.TightAggressive => "起手严选、出手凌厉，善抓位置与底池赔率",
            PatronPersona.DeceptiveTrickster => "虚实难测，惯用半诈唬与奇兵注码扰乱判断",
            PatronPersona.SteadyConservative => "严守期望值与注码纪律，钟情低抽水稳健正门",
            PatronPersona.GenerousAction => "入池率高、乐于跟注捧场，喜爱热闹同桌博弈",
            PatronPersona.VipSpectator => "流连各厅品鉴牌路与筹码风云，极少亲自下场",
            PatronPersona.TemporaryGuest => "德州扑克临时补席牌手，当手结算后即离桌",
            _ => "攻守兼备、进退有度，广泛涉猎馆内十种桌游"
        };

        internal CasinoPatron(int number, Random random)
        {
            Number = number;
            Name = "赌客 " + Number.ToString("00");
            Poker = PokerStyle.For(random.Next(10000));
            Thrill = random.NextDouble();
            Patience = random.NextDouble();
            SpectatorChance = number % 11 == 0 ? 1 : 0.1 + random.NextDouble() * 0.45;
            double bankrollBand = random.NextDouble();
            StartingFunds = Wallet = number <= 3 ? random.Next(105000, 230001) :
                bankrollBand < 0.53 ? random.Next(600, 16001) :
                bankrollBand < 0.90 ? random.Next(13000, 55001) : random.Next(48000, 99001);
            Interests = Enumerable.Range(0, rounds.Length).Select(_ => random.NextDouble()).ToArray();
            Favorite = (GameKind)Array.IndexOf(Interests, Interests.Max());
        }

        internal CasinoPatron(string name, long chips, Random random) : this(0, random)
        {
            Name = name;
            Temporary = true;
            StartingFunds = Wallet = chips * (decimal)WagerLimits.ChipSize;
        }

        internal void Record(GameKind game, decimal profit)
        {
            Profit += profit;
            rounds[(int)game]++;
            RoundsHere++;
        }

        internal bool ClaimRelief()
        {
            if (Temporary || Table != null || Funds >= WagerLimits.Minimum(CasinoPage.Slots))
                return false;
            Wallet += CasinoFloor.ReliefAmount;
            ReliefClaims++;
            return true;
        }
    }
}
