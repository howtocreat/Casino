using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml;

namespace Casino
{
    public enum AccountLoadSource { NewAccount, Primary, Backup, Corrupt }

    public sealed class AccountAssets
    {
        public long JincanBalance { get; }
        public IReadOnlyCollection<string> OwnedCosmetics { get; }
        public IReadOnlyDictionary<CosmeticCategory, string> Equipped { get; }
        public int PityCounter { get; }
        public int LegendaryPityCounter => PityCounter;
        public int EpicPityCounter { get; }
        public string WishTargetId { get; }
        public int WishFatePoints { get; }
        public long Starlight { get; }
        // The oldest retained pull is first, including the pull order within a batch.
        public IReadOnlyList<TreasurePrize> TreasureHistory { get; }
        public IReadOnlyCollection<string> OwnedProps { get; }
        public int SoloSettlements { get; }
        public int LanHandsCompleted { get; }
        public int LanChampionships { get; }
        public IReadOnlyCollection<string> ClaimedHonorRewards { get; }
        public AccountLoadSource LoadSource { get; }

        internal AccountAssets(AccountData data, AccountLoadSource loadSource)
        {
            JincanBalance = data.JincanBalance;
            OwnedCosmetics = Array.AsReadOnly(data.OwnedCosmetics.OrderBy(id => id, StringComparer.Ordinal).ToArray());
            Equipped = new ReadOnlyDictionary<CosmeticCategory, string>(CosmeticCatalog.Items
                .Where(item => item.Acquisition == CosmeticAcquisition.Free)
                .ToDictionary(item => item.Category, item => data.Equipped[item.Category.ToString()]));
            PityCounter = data.PityCounter;
            EpicPityCounter = data.EpicPityCounter;
            WishTargetId = data.WishTargetId;
            WishFatePoints = data.WishFatePoints;
            Starlight = data.Starlight;
            TreasureHistory = Array.AsReadOnly(data.TreasureHistory.ToArray());
            OwnedProps = Array.AsReadOnly(data.OwnedProps.OrderBy(id => id, StringComparer.Ordinal).ToArray());
            SoloSettlements = data.SoloSettlementReceipts.Count;
            LanHandsCompleted = data.LanHandReceipts.Count;
            LanChampionships = data.LanChampionReceipts.Count;
            ClaimedHonorRewards = Array.AsReadOnly(data.ClaimedHonorRewards.OrderBy(id => id, StringComparer.Ordinal).ToArray());
            LoadSource = loadSource;
        }
    }

    [DataContract]
    internal sealed class AccountData
    {
        internal const int CurrentSchema = 2;

        [DataMember(IsRequired = true)]
        public int SchemaVersion = CurrentSchema;
        [DataMember(IsRequired = true)]
        public long JincanBalance;
        [DataMember(IsRequired = true)]
        public HashSet<string> OwnedCosmetics = new HashSet<string>(StringComparer.Ordinal);
        [DataMember(IsRequired = true)]
        public Dictionary<string, string> Equipped = new Dictionary<string, string>(StringComparer.Ordinal);
        [DataMember(IsRequired = true)]
        public int PityCounter;
        [DataMember(IsRequired = true)]
        public HashSet<string> ClaimedHonorRewards = new HashSet<string>(StringComparer.Ordinal);

        [DataMember] public int EpicPityCounter;
        [DataMember] public string WishTargetId;
        [DataMember] public int WishFatePoints;
        [DataMember] public long Starlight;
        [DataMember] public List<TreasurePrize> TreasureHistory = new List<TreasurePrize>();
        [DataMember] public HashSet<string> OwnedProps = new HashSet<string>(StringComparer.Ordinal);
        [DataMember] public HashSet<string> SoloSettlementReceipts = new HashSet<string>(StringComparer.Ordinal);
        [DataMember] public HashSet<string> LanHandReceipts = new HashSet<string>(StringComparer.Ordinal);
        [DataMember] public HashSet<string> LanChampionReceipts = new HashSet<string>(StringComparer.Ordinal);

        internal bool Upgrade()
        {
            if (SchemaVersion != 1)
                return SchemaVersion == CurrentSchema;
            if (PityCounter < 0 || PityCounter >= 10)
                return false;

            EpicPityCounter = 0;
            WishTargetId = null;
            WishFatePoints = 0;
            Starlight = 0;
            TreasureHistory = new List<TreasurePrize>();
            OwnedProps = new HashSet<string>(StringComparer.Ordinal);
            SoloSettlementReceipts = new HashSet<string>(StringComparer.Ordinal);
            LanHandReceipts = new HashSet<string>(StringComparer.Ordinal);
            LanChampionReceipts = new HashSet<string>(StringComparer.Ordinal);
            SchemaVersion = CurrentSchema;
            return true;
        }

        internal bool IsValid() =>
            JincanBalance >= 0 && PityCounter >= 0 && PityCounter < TreasureEngine.LegendaryPityLimit &&
            EpicPityCounter >= 0 && EpicPityCounter < TreasureEngine.EpicPityLimit && EpicPityCounter <= PityCounter &&
            Starlight >= 0 && (WishTargetId == null ? WishFatePoints == 0 :
                TreasureEngine.IsWishTarget(WishTargetId) && (WishFatePoints == 0 || WishFatePoints == 1)) &&
            TreasureHistory != null && TreasureHistory.Count <= TreasureEngine.HistoryLimit && TreasureHistory.All(prize => prize.IsValid()) &&
            HasValidIds(OwnedCosmetics) && HasValidIds(ClaimedHonorRewards) && HasValidIds(OwnedProps) && Equipped != null &&
            HasValidIds(SoloSettlementReceipts) && HasValidIds(LanHandReceipts) && HasValidIds(LanChampionReceipts);

        private static bool HasValidIds(HashSet<string> ids) => ids != null && !ids.Any(string.IsNullOrWhiteSpace);

        internal void RestoreDefaults()
        {
            foreach (CosmeticItem item in CosmeticCatalog.Items.Where(item => item.Acquisition == CosmeticAcquisition.Free))
            {
                OwnedCosmetics.Add(item.Id);
                string slot = item.Category.ToString();
                if (!Equipped.TryGetValue(slot, out string id) || !OwnedCosmetics.Contains(id) ||
                    !CosmeticCatalog.TryGet(id, out CosmeticItem equipped) || equipped.Category != item.Category)
                    Equipped[slot] = item.Id;
            }
        }
    }

    internal sealed class AccountFile
    {
        private readonly string path;
        private readonly string backupPath;
        private readonly string mutexName;

        internal AccountFile(string path)
        {
            this.path = path;
            backupPath = path + ".bak";
            string lockPath = Path.DirectorySeparatorChar == '\\' ? path.ToUpperInvariant() : path;
            using var sha = SHA256.Create();
            mutexName = "Casino.Account." + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(lockPath)));
        }

        internal T WithLock<T>(Func<T> operation)
        {
            using var mutex = new Mutex(false, mutexName);
            try
            {
                if (!mutex.WaitOne(TimeSpan.FromSeconds(5)))
                    throw new IOException("Timed out waiting for the Casino account file.");
            }
            catch (AbandonedMutexException)
            {
                // This process now owns the mutex. The previous writer may have left an unused staging file.
            }
            try
            {
                return operation();
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }

        internal AccountData Load(out AccountLoadSource source)
        {
            AccountData data = Read(path, out bool primaryExists);
            source = AccountLoadSource.Primary;
            if (data == null)
            {
                data = Read(backupPath, out bool backupExists);
                source = data != null ? AccountLoadSource.Backup
                    : primaryExists || backupExists ? AccountLoadSource.Corrupt : AccountLoadSource.NewAccount;
            }
            data ??= new AccountData();
            data.RestoreDefaults();
            return data;
        }

        internal void Save(AccountData data, AccountLoadSource source)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    Serializer().WriteObject(stream, data);
                    stream.Flush(flushToDisk: true);
                }

                if (source == AccountLoadSource.Primary)
                    File.Replace(staging, path, backupPath);
                else if (File.Exists(path))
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

        private static AccountData Read(string filePath, out bool exists)
        {
            exists = true;
            try
            {
                byte[] json = File.ReadAllBytes(filePath);
                if (!HasSingleObject(json))
                    return null;
                using var reader = JsonReaderWriterFactory.CreateJsonReader(json, XmlDictionaryReaderQuotas.Max);
                var data = (AccountData)Serializer().ReadObject(reader);
                if (data != null && data.SchemaVersion > AccountData.CurrentSchema)
                    throw new NotSupportedException($"Unsupported Casino account schema {data.SchemaVersion}.");
                return data != null && data.Upgrade() && data.IsValid() ? data : null;
            }
            catch (Exception exception) when (exception is FileNotFoundException || exception is DirectoryNotFoundException)
            {
                exists = false;
                return null;
            }
            catch (Exception exception) when (exception is SerializationException || exception is XmlException ||
                                               exception is FormatException || exception is OverflowException)
            {
                return null;
            }
        }

        // The data contract reader accepts trailing content after a valid root object.
        private static bool HasSingleObject(byte[] json)
        {
            int index = json.Length >= 3 && json[0] == 0xef && json[1] == 0xbb && json[2] == 0xbf ? 3 : 0;
            while (index < json.Length && IsJsonWhitespace(json[index]))
                index++;
            if (index == json.Length || json[index] != '{')
                return false;

            int depth = 0;
            bool inString = false;
            for (; index < json.Length; index++)
            {
                byte next = json[index];
                if (inString && next == '\\')
                    index++;
                else if (next == '"')
                    inString = !inString;
                else if (!inString && next == '{')
                    depth++;
                else if (!inString && next == '}' && --depth == 0)
                {
                    while (++index < json.Length && IsJsonWhitespace(json[index])) { }
                    return index == json.Length;
                }
            }
            return false;
        }

        private static bool IsJsonWhitespace(byte value) =>
            value == ' ' || value == '\t' || value == '\r' || value == '\n';

        private static DataContractJsonSerializer Serializer() => new DataContractJsonSerializer(typeof(AccountData),
            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
    }
}
