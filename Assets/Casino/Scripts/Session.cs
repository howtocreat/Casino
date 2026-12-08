using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Casino
{
    [Serializable]
    public sealed class RoundRecord
    {
        [SerializeField] private GameKind game;
        [SerializeField] private long wagerCents;
        [SerializeField] private long profitCents;
        [SerializeField] private RoundOutcome outcome;
        [SerializeField] private string choice;
        [SerializeField] private string result;
        [SerializeField] private string playedAtUtc;

        public GameKind Game => game;
        public decimal Wager => wagerCents / 100m;
        public decimal Profit => profitCents / 100m;
        public RoundOutcome Outcome => outcome;
        public string Choice => choice;
        public string Result => result;
        public string PlayedAt => DateTimeOffset.Parse(playedAtUtc, CultureInfo.InvariantCulture)
            .ToLocalTime().ToString("MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        internal RoundRecord(RoundResult round, string choice, string result)
        {
            game = round.Game;
            wagerCents = Session.ToCents(round.Wager);
            profitCents = Session.ToCents(round.Profit);
            outcome = round.Outcome;
            this.choice = choice;
            this.result = result;
            playedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        }
    }

    internal sealed class Session
    {
        internal const int StartingChips = 10000;
        internal const int GiftChips = 777;

        [Serializable]
        private sealed class Preferences
        {
            public bool compactAnimations;
            public bool showTips = true;
            public bool showAdvisor = true;
            public bool showOdds = true;
            public float masterVolume = 0.80f;
            public float sfxVolume = 0.85f;
            public float bgmVolume = 0.45f;
            public bool fullscreen;
            public bool fourColorDeck;
            public int defaultProfileSlot = 1;
            public int bgmStyle;
            public bool showLanChatBubbles = true;
        }

        [Serializable]
        private sealed class LegacyAudioPreferences
        {
            public float ambienceVolume = -1f;
        }

        [Serializable]
        private sealed class RecordsExport
        {
            public string appVersion;
            public string exportedAtUtc;
            public string currency = "QM";
            public int minorUnitsPerCoin = 100;
            public List<RoundRecord> rounds;
        }

        [Serializable]
        private sealed class SavedSession
        {
            public int schemaVersion = 1;
            public string appVersion;
            public string savedAtUtc;
            public long balanceCents;
            public List<RoundRecord> rounds;
            public long[] unclaimedCents;
        }

        private readonly string directory;
        private readonly string preferencesPath;
        private readonly string checkpointPath;
        private readonly Preferences preferences;
        private readonly List<RoundRecord> rounds = new List<RoundRecord>();
        private long[] unclaimedCents = Array.Empty<long>();

        internal decimal Balance { get; private set; } = StartingChips;
        internal bool HasSavedSession => ReadCheckpoint() != null;
        internal bool CompactAnimations => preferences.compactAnimations;
        internal bool ShowTips => preferences.showTips;
        internal bool ShowAdvisor => preferences.showAdvisor;
        internal bool ShowOdds => preferences.showOdds;
        internal float MasterVolume => Mathf.Clamp01(preferences.masterVolume);
        internal float SfxVolume => Mathf.Clamp01(preferences.sfxVolume);
        internal float BgmVolume => Mathf.Clamp01(preferences.bgmVolume);
        internal bool Fullscreen => preferences.fullscreen;
        internal bool FourColorDeck => preferences.fourColorDeck;
        internal int DefaultProfileSlot => Mathf.Clamp(preferences.defaultProfileSlot, 1, 4);
        internal int BgmStyle => preferences.bgmStyle;
        internal bool ShowLanChatBubbles => preferences.showLanChatBubbles;
        internal IReadOnlyList<RoundRecord> Rounds => rounds;
        internal decimal NetProfit { get; private set; }
        internal decimal TotalWagered { get; private set; }
        internal int Wins { get; private set; }
        internal int Losses { get; private set; }
        internal int Pushes { get; private set; }

        internal Session(string directory)
        {
            this.directory = directory;
            preferencesPath = Path.Combine(directory, "preferences.json");
            checkpointPath = Path.Combine(directory, "checkpoint.json");
            preferences = ReadPreferences(preferencesPath) ??
                ReadPreferences(Path.Combine(directory, "session.json")) ??
                ReadPreferences(Path.Combine(directory, "session.json.bak")) ?? new Preferences();
            preferences.masterVolume = Mathf.Clamp01(preferences.masterVolume);
            preferences.sfxVolume = Mathf.Clamp01(preferences.sfxVolume);
            preferences.bgmVolume = Mathf.Clamp01(preferences.bgmVolume);
            preferences.defaultProfileSlot = Mathf.Clamp(preferences.defaultProfileSlot, 1, 4);
        }

        internal void Credit(decimal coins)
        {
            Balance += coins;
            SaveCheckpoint();
        }

        internal void SetBalance(decimal balance)
        {
            Balance = Math.Max(0m, balance);
            SaveCheckpoint();
        }

        internal decimal UnclaimedAt(int tableId) =>
            tableId < unclaimedCents.Length ? unclaimedCents[tableId] / 100m : 0m;

        internal void ClaimWinnings(int tableId, decimal amount)
        {
            if (tableId < unclaimedCents.Length)
                unclaimedCents[tableId] = 0;
            Credit(amount);
        }

        internal void SetAnimations(bool compact)
        {
            preferences.compactAnimations = compact;
            SavePreferences();
        }

        internal void SetFourColorDeck(bool enabled)
        {
            preferences.fourColorDeck = enabled;
            SavePreferences();
        }

        internal void SetDefaultProfileSlot(int slot)
        {
            preferences.defaultProfileSlot = Mathf.Clamp(slot, 1, 4);
            SavePreferences();
        }

        internal void SetBgmStyle(int style)
        {
            preferences.bgmStyle = style;
            SavePreferences();
        }

        internal void SetShowLanChatBubbles(bool enabled)
        {
            preferences.showLanChatBubbles = enabled;
            SavePreferences();
        }

        internal void SetShowTips(bool show)
        {
            preferences.showTips = show;
            SavePreferences();
        }

        internal void SetShowAdvisor(bool show)
        {
            preferences.showAdvisor = show;
            SavePreferences();
        }

        internal void SetShowOdds(bool show)
        {
            preferences.showOdds = show;
            SavePreferences();
        }

        internal void SetMasterVolume(float volume)
        {
            preferences.masterVolume = Mathf.Clamp01(volume);
            SavePreferences();
        }

        internal void SetSfxVolume(float volume)
        {
            preferences.sfxVolume = Mathf.Clamp01(volume);
            SavePreferences();
        }

        internal void SetBgmVolume(float volume)
        {
            preferences.bgmVolume = Mathf.Clamp01(volume);
            SavePreferences();
        }

        internal bool SetFullscreen(bool fullscreen)
        {
            if (fullscreen == Fullscreen)
                return false;
            preferences.fullscreen = fullscreen;
            SavePreferences();
            return true;
        }

        internal void Record(RoundResult round, string choice, string result, int? heldTableId = null)
        {
            var entry = new RoundRecord(round, choice, result);
            if (heldTableId is int tableId)
            {
                if (tableId >= unclaimedCents.Length)
                    Array.Resize(ref unclaimedCents, tableId + 1);
                unclaimedCents[tableId] += ToCents(entry.Profit);
            }
            else
                Balance += entry.Profit;
            rounds.Insert(0, entry);
            TotalWagered += entry.Wager;
            NetProfit += entry.Profit;
            switch (entry.Outcome)
            {
                case RoundOutcome.Win: Wins++; break;
                case RoundOutcome.Loss: Losses++; break;
                case RoundOutcome.Push: Pushes++; break;
            }
            SaveCheckpoint();
        }

        internal bool RestoreCheckpoint()
        {
            SavedSession saved = ReadCheckpoint();
            if (saved == null)
                return false;
            Balance = Math.Max(0m, saved.balanceCents / 100m);
            unclaimedCents = saved.unclaimedCents ?? Array.Empty<long>();
            rounds.Clear();
            NetProfit = TotalWagered = 0;
            Wins = Losses = Pushes = 0;
            if (saved.rounds != null)
            {
                foreach (RoundRecord entry in saved.rounds)
                {
                    rounds.Add(entry);
                    TotalWagered += entry.Wager;
                    NetProfit += entry.Profit;
                    switch (entry.Outcome)
                    {
                        case RoundOutcome.Win: Wins++; break;
                        case RoundOutcome.Loss: Losses++; break;
                        case RoundOutcome.Push: Pushes++; break;
                    }
                }
            }
            return true;
        }

        internal void SaveCheckpoint()
        {
            try
            {
                Directory.CreateDirectory(directory);
                var snapshot = new SavedSession
                {
                    appVersion = CasinoController.Version,
                    savedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                    balanceCents = ToCents(Balance),
                    rounds = rounds,
                    unclaimedCents = unclaimedCents
                };
                string temporary = checkpointPath + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(snapshot), new UTF8Encoding(false));
                if (File.Exists(checkpointPath))
                    File.Replace(temporary, checkpointPath, null);
                else
                    File.Move(temporary, checkpointPath);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Casino checkpoint could not be saved: {exception.Message}");
            }
        }

        private SavedSession ReadCheckpoint()
        {
            try
            {
                if (!File.Exists(checkpointPath))
                    return null;
                var saved = new SavedSession();
                JsonUtility.FromJsonOverwrite(File.ReadAllText(checkpointPath), saved);
                return saved.schemaVersion == 1 && (saved.balanceCents != ToCents(StartingChips) || saved.rounds?.Count > 0 ||
                    Array.Exists(saved.unclaimedCents ?? Array.Empty<long>(), amount => amount > 0))
                    ? saved : null;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                              exception is ArgumentException)
            {
                Debug.LogWarning($"Casino checkpoint could not be read: {exception.Message}");
                return null;
            }
        }

        internal void ClearRecords()
        {
            rounds.Clear();
            NetProfit = TotalWagered = 0;
            Wins = Losses = Pushes = 0;
            SaveCheckpoint();
        }

        internal string ExportRecords()
        {
            var snapshot = new RecordsExport
            {
                appVersion = CasinoController.Version,
                exportedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                rounds = rounds
            };

            string exports = Path.Combine(directory, "Exports");
            Directory.CreateDirectory(exports);
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            string path = Path.Combine(exports, $"casino-records-{timestamp}-{Guid.NewGuid():N}.json");
            string temporary = path + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(snapshot, true), new UTF8Encoding(false));
                File.Move(temporary, path);
                return path;
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        internal static long ToCents(decimal amount) => checked((long)(amount * 100m));

        private static Preferences ReadPreferences(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                string raw = File.ReadAllText(path);
                var saved = new Preferences { bgmVolume = -1f };
                JsonUtility.FromJsonOverwrite(raw, saved);
                if (saved.bgmVolume < 0f)
                {
                    var legacy = new LegacyAudioPreferences();
                    JsonUtility.FromJsonOverwrite(raw, legacy);
                    saved.bgmVolume = legacy.ambienceVolume >= 0f ? legacy.ambienceVolume : 0.45f;
                }
                saved.defaultProfileSlot = Mathf.Clamp(saved.defaultProfileSlot, 1, 4);
                return saved;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                              exception is ArgumentException)
            {
                Debug.LogWarning($"Casino preferences could not be read: {exception.Message}");
                return null;
            }
        }

        private void SavePreferences()
        {
            try
            {
                Directory.CreateDirectory(directory);
                string temporary = preferencesPath + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(preferences), new UTF8Encoding(false));
                if (File.Exists(preferencesPath))
                    File.Replace(temporary, preferencesPath, null);
                else
                    File.Move(temporary, preferencesPath);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Casino preferences could not be saved: {exception.Message}");
            }
        }
    }
}

