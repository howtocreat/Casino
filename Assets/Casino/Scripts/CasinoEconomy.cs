using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Casino
{
    public enum CheckoutMethod { TestCard, TestWallet }
    public enum StoreTab { Recharge = 0, DirectSale = 1, Treasure = 2 }

    public sealed partial class CasinoController
    {
        public const string Version = "3.1.0";

        public static IReadOnlyList<JincanPack> Packs => JincanShop.Packs;

        public AccountLedger Account { get; private set; }
        public AccountAssets AccountAssets { get; private set; }
        public long JincanBalance => AccountAssets?.JincanBalance ?? 0L;
        public int TreasurePityCounter => AccountAssets?.PityCounter ?? 0;
        public int DrawsUntilLegendaryPity => Math.Max(1, TreasureEngine.LegendaryPityLimit - TreasurePityCounter);
        public string AccountWarning { get; private set; } = string.Empty;

        public StoreTab ActiveStoreTab { get; private set; } = StoreTab.Recharge;
        public JincanPack CheckoutPack { get; private set; }
        public CheckoutMethod PaymentMethod { get; private set; }
        public string ReceiptId { get; private set; } = string.Empty;
        public string StoreFeedback { get; private set; } = string.Empty;
        public string CollectionFeedback { get; private set; } = string.Empty;
        public string RecordsFeedback { get; private set; } = string.Empty;
        public TreasureDrawResult LastTreasureResult { get; private set; }
        public int TreasureDrawRevision { get; private set; }
        public int CosmeticsRevision { get; private set; }
        public string PreviewingBgmTrackId => bgmPreviewTrackId;

        public event Action AccountChanged;
        public event Action CosmeticsChanged;

        private bool resumedSession;
        private string bgmPreviewTrackId;

        public bool CanResumeSession => !resumedSession && RoundsPlayed == 0 && Balance == Session.StartingChips && session.HasSavedSession;

        // An overlay checkout may run while ActivePage still belongs to the solo table.
        internal bool StoreOverlayVisible { get; set; }
        private bool IsStorePresented => StoreOverlayVisible || ActivePage == CasinoPage.Store;
        internal bool CanDrawTreasure => IsStorePresented && ActiveStoreTab == StoreTab.Treasure;
        private bool AwaitingCheckout => IsStorePresented && ActiveStoreTab == StoreTab.Recharge &&
            CheckoutPack != null && ReceiptId.Length == 0;

        internal void InitializeAccount(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                return;
            Account = new AccountLedger(directory);
            RefreshAccountAssets(applyCosmetics: true);
        }

        public void RefreshAccountAssets(bool applyCosmetics = false)
        {
            if (Account == null)
                return;

            try
            {
                AccountAssets = Account.Read();
                AccountWarning = AccountAssets.LoadSource == AccountLoadSource.Corrupt
                    ? "账户存档与备份均已损坏，当前以默认外观展示；请修复或删除损坏的 account.json 后重试。"
                    : AccountAssets.LoadSource == AccountLoadSource.Backup
                        ? "已自动从备份恢复金灿与外观账本。"
                        : string.Empty;
            }
            catch (Exception ex) when (ex is NotSupportedException || ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Casino account read failed: {ex.Message}");
                AccountWarning = "无法读取金灿账户账本：" + ex.Message;
            }

            if (applyCosmetics)
                ApplyEquippedCosmetics();

            AccountChanged?.Invoke();
        }

        public bool OwnsCosmetic(string cosmeticId) =>
            !string.IsNullOrEmpty(cosmeticId) &&
            (AccountAssets?.OwnedCosmetics.Contains(cosmeticId) == true ||
             (CosmeticCatalog.TryGet(cosmeticId, out CosmeticItem item) && item.Acquisition == CosmeticAcquisition.Free));

        public string EquippedCosmetic(CosmeticCategory category)
        {
            if (AccountAssets?.Equipped != null && AccountAssets.Equipped.TryGetValue(category, out string equipped) &&
                !string.IsNullOrEmpty(equipped))
                return equipped;
            return CosmeticCatalog.GetDefault(category).Id;
        }

        public bool IsCosmeticEquipped(string cosmeticId) =>
            CosmeticCatalog.TryGet(cosmeticId, out CosmeticItem item) &&
            string.Equals(EquippedCosmetic(item.Category), item.Id, StringComparison.Ordinal);

        public static CasinoBgmStyle BgmStyleForTrackId(string trackId) => trackId switch
        {
            "bgm-cotai" => CasinoBgmStyle.MidnightVelvet,
            "bgm-nam-van" => CasinoBgmStyle.JadePavilion,
            _ => CasinoBgmStyle.LisboaLounge
        };

        public static string TrackIdForBgmStyle(CasinoBgmStyle style) => style switch
        {
            CasinoBgmStyle.MidnightVelvet => "bgm-cotai",
            CasinoBgmStyle.JadePavilion => "bgm-nam-van",
            _ => "bgm-lisboa"
        };

        private void ApplyEquippedCosmetics()
        {
            string cardBack = EquippedCosmetic(CosmeticCategory.CardBack);
            string cardFace = EquippedCosmetic(CosmeticCategory.CardFace);
            string tableTheme = EquippedCosmetic(CosmeticCategory.TableTheme);
            string chipStyle = EquippedCosmetic(CosmeticCategory.ChipStyle);
            string avatarFrame = EquippedCosmetic(CosmeticCategory.AvatarFrame);
            string partyEffect = EquippedCosmetic(CosmeticCategory.PartyEffect);
            string bgmTrack = EquippedCosmetic(CosmeticCategory.BgmTrack);

            VectorPlayingCard.SetSkins(cardBack, cardFace);
            CasinoChipGraphic.SetChipStyle(chipStyle);
            CasinoTableThemeStyle.SetTheme(tableTheme, CompactAnimations);
            CasinoAvatar.SetCosmeticFrame(avatarFrame);
            PartyMotion.SetEquippedEffect(partyEffect);

            if (Audio != null && string.IsNullOrEmpty(bgmPreviewTrackId))
            {
                CasinoBgmStyle targetBgm = BgmStyleForTrackId(bgmTrack);
                session.SetBgmStyle((int)targetBgm);
                Audio.SetBgmStyle(targetBgm);
            }

            CosmeticsRevision++;
            CosmeticsChanged?.Invoke();
        }

        public void ResumeSavedSession()
        {
            if (!CanResumeSession || !session.RestoreCheckpoint())
                return;
            resumedSession = true;
            foreach (CasinoTable table in Floor.Tables)
            {
                decimal winnings = session.UnclaimedAt(table.Id);
                if (winnings > 0)
                    table.KeepWinnings(winnings);
            }
            GiftFeedback = $"已恢复上次余额 {Balance:#,0.##} QM 币与 {RoundsPlayed} 局记录。";
            RefreshBalance();
            Notify();
        }

        public void SelectStoreTab(StoreTab tab, string feedback = null)
        {
            if (!Enum.IsDefined(typeof(StoreTab), tab))
                return;
            if (ActiveStoreTab != tab || CheckoutPack != null || !string.IsNullOrEmpty(ReceiptId))
            {
                ActiveStoreTab = tab;
                CheckoutPack = null;
                ReceiptId = string.Empty;
            }
            if (feedback != null)
                StoreFeedback = feedback;
            else if (ActiveStoreTab == tab && CheckoutPack == null)
                StoreFeedback = string.Empty;
            Notify();
        }

        public void OpenStoreTab(StoreTab tab, string feedback = null)
        {
            if (!Enum.IsDefined(typeof(StoreTab), tab))
                tab = StoreTab.Recharge;
            ActiveStoreTab = tab;
            CheckoutPack = null;
            ReceiptId = string.Empty;
            StoreFeedback = feedback ?? string.Empty;
            if (ActivePage != CasinoPage.Store)
                Navigate(CasinoPage.Store);
            else
                Notify();
        }

        public void SelectPack(string id, bool quickRecharge = false)
        {
            if (!IsStorePresented || ActiveStoreTab != StoreTab.Recharge || CheckoutPack != null)
                return;

            JincanPack pack = Packs.FirstOrDefault(item => item.Id == id);
            if (pack == null)
                return;

            CheckoutPack = pack;
            PaymentMethod = CheckoutMethod.TestCard;
            StoreFeedback = string.Empty;
            if (quickRecharge && Account != null)
                ConfirmCheckout();
            else
                Notify();
        }

        public void SelectPayment(CheckoutMethod method)
        {
            if (!AwaitingCheckout || PaymentMethod == method || !Enum.IsDefined(typeof(CheckoutMethod), method))
                return;

            PaymentMethod = method;
            Notify();
        }

        public void CancelCheckout()
        {
            if (!IsStorePresented || CheckoutPack == null)
                return;

            CheckoutPack = null;
            ReceiptId = string.Empty;
            StoreFeedback = string.Empty;
            Notify();
        }

        public void ConfirmCheckout()
        {
            if (!AwaitingCheckout || Account == null)
                return;

            AccountResultCode code;
            try
            {
                code = Account.SimulateRecharge(CheckoutPack.Id);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException || ex is IOException || ex is UnauthorizedAccessException)
            {
                StoreFeedback = "金灿账本写入失败：" + ex.Message;
                Notify();
                return;
            }

            if (code != AccountResultCode.Success)
            {
                StoreFeedback = DescribeAccountError(code);
                Notify();
                return;
            }

            ReceiptId = "JC-SIM-" + Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant();
            StoreFeedback = string.Empty;
            RefreshAccountAssets();
            Achievements.RecordGiftOrStore();
            Achievements.ObserveBalanceAndFloor(Balance, Floor);
            PumpHonorToast(FloorTime);
            RefreshAccountAssets();
            Audio?.Play(CasinoSoundCue.WinChord, 0.72f);
            Notify();
        }

        public JincanExchangeResult PreviewExchangeJincan(long jincanAmount) =>
            JincanExchange.Evaluate(JincanBalance, jincanAmount, Balance);

        public JincanExchangeResult ExchangeJincanToQm(long jincanAmount)
        {
            if (Account == null)
                return JincanExchange.Evaluate(0, jincanAmount, Balance);

            JincanExchangeResult result;
            try
            {
                result = Account.Exchange(jincanAmount, session.Balance);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException || ex is IOException || ex is UnauthorizedAccessException)
            {
                StoreFeedback = "兑换失败：" + ex.Message;
                Notify();
                return JincanExchange.Evaluate(0, -1, Balance);
            }

            if (result.Code == AccountResultCode.Success)
            {
                session.SetBalance(result.QmBalanceAfter);
                RefreshAccountAssets();
                RefreshBalance();
                Achievements.ObserveBalanceAndFloor(Balance, Floor);
                PumpHonorToast(FloorTime);
                RefreshAccountAssets();
                Audio?.Play(CasinoSoundCue.ChipClink, 0.85f);
                Notify();
            }
            else if (result.Code == AccountResultCode.InsufficientJincan)
            {
                RefreshAccountAssets();
            }

            return result;
        }

        public AccountResultCode BuyCosmetic(string cosmeticId)
        {
            if (Account == null || !CosmeticCatalog.TryGet(cosmeticId, out CosmeticItem item))
                return AccountResultCode.UnknownCosmetic;

            AccountResultCode code;
            try
            {
                code = Account.BuyCosmetic(cosmeticId);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException || ex is IOException || ex is UnauthorizedAccessException)
            {
                StoreFeedback = "购买失败：" + ex.Message;
                Notify();
                return AccountResultCode.InvalidAmount;
            }

            if (code == AccountResultCode.Success)
            {
                RefreshAccountAssets();
                StoreFeedback = $"已购入「{item.Name}」，点击即可立即穿戴。";
                Audio?.Play(CasinoSoundCue.WinChord, 0.75f);
                Notify();
                return code;
            }

            if (code == AccountResultCode.InsufficientJincan)
            {
                OpenRechargeForShortfall(
                    $"购入「{item.Name}」需要 {item.JincanPrice:N0} 金灿，当前余额不足，已为您跳转金灿充值。");
                return code;
            }

            StoreFeedback = DescribeAccountError(code);
            Notify();
            return code;
        }

        public AccountResultCode EquipCosmetic(string cosmeticId)
        {
            if (Account == null || !CosmeticCatalog.TryGet(cosmeticId, out CosmeticItem item))
                return AccountResultCode.UnknownCosmetic;

            AccountResultCode code;
            try
            {
                code = Account.EquipCosmetic(cosmeticId);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException || ex is IOException || ex is UnauthorizedAccessException)
            {
                CollectionFeedback = "穿戴失败：" + ex.Message;
                StoreFeedback = CollectionFeedback;
                Notify();
                return AccountResultCode.InvalidAmount;
            }

            if (code != AccountResultCode.Success)
            {
                CollectionFeedback = DescribeAccountError(code);
                StoreFeedback = CollectionFeedback;
                Notify();
                return code;
            }

            if (item.Category == CosmeticCategory.BgmTrack)
                bgmPreviewTrackId = null;

            RefreshAccountAssets(applyCosmetics: true);
            CollectionFeedback = $"已穿戴「{item.Name}」。";
            StoreFeedback = CollectionFeedback;
            Audio?.Play(CasinoSoundCue.ChipClink, 0.7f);
            Notify();
            return code;
        }

        public TreasureDrawResult DrawTreasure(int count, System.Random random = null)
        {
            if (Account == null)
                return null;

            TreasureDrawResult result;
            try
            {
                result = Account.DrawTreasure(count, random);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException || ex is IOException || ex is UnauthorizedAccessException)
            {
                StoreFeedback = "祈愿失败：" + ex.Message;
                Notify();
                return null;
            }

            if (result.Code == AccountResultCode.InsufficientJincan)
            {
                OpenRechargeForShortfall(
                    $"藏宝阁 {count} 次祈愿需要 {TreasureEngine.DrawCost(count)} 金灿，当前余额不足，已为您跳转金灿充值。");
                return result;
            }

            if (result.Code != AccountResultCode.Success)
            {
                StoreFeedback = DescribeAccountError(result.Code);
                Notify();
                return result;
            }

            LastTreasureResult = result;
            TreasureDrawRevision++;
            RefreshAccountAssets();

            bool hitLegendary = result.Prizes.Any(p => p.Kind == TreasurePrizeKind.LegendaryTableTheme);
            bool hitEpic = result.Prizes.Any(p => p.Kind == TreasurePrizeKind.EpicTableTheme);
            Audio?.Play(hitLegendary ? CasinoSoundCue.HonorUnlock : hitEpic ? CasinoSoundCue.WinChord : CasinoSoundCue.ChipClink, 0.85f);

            StoreFeedback = $"已完成 {result.Prizes.Count} 次祈愿 · 获得 {result.StarlightGranted:N0} 星辉";
            Notify();
            return result;
        }

        private void OpenRechargeForShortfall(string feedback)
        {
            if (StoreOverlayVisible)
                SelectStoreTab(StoreTab.Recharge, feedback);
            else
                OpenStoreTab(StoreTab.Recharge, feedback);
        }

        internal void SetTreasureWish(string cosmeticId)
        {
            UpdateTreasureLedger(account => account.SetWishTarget(cosmeticId),
                cosmeticId == null ? "心愿目标已清除。" : "心愿目标已更新。");
        }

        internal void RedeemTreasureCosmetic(CosmeticItem item)
        {
            UpdateTreasureLedger(account => account.RedeemStarlight(item.Id), $"已兑换「{item.Name}」。");
        }

        private void UpdateTreasureLedger(Func<AccountLedger, AccountResultCode> apply, string success)
        {
            if (!CanDrawTreasure || Account == null)
                return;
            try
            {
                AccountResultCode code = apply(Account);
                if (code == AccountResultCode.Success)
                {
                    TreasureDrawRevision++;
                    RefreshAccountAssets();
                }
                StoreFeedback = code == AccountResultCode.Success ? success : DescribeAccountError(code);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException || ex is IOException || ex is UnauthorizedAccessException)
            {
                StoreFeedback = "藏宝阁账本写入失败：" + ex.Message;
            }
            Notify();
        }

        public void PreviewBgmTrack(string trackId)
        {
            if (string.IsNullOrEmpty(trackId) || trackId == bgmPreviewTrackId)
                return;
            if (trackId == EquippedCosmetic(CosmeticCategory.BgmTrack))
            {
                StopBgmPreview();
                return;
            }

            bgmPreviewTrackId = trackId;
            Audio?.SetBgmStyle(BgmStyleForTrackId(trackId));
            Notify();
        }

        public void StopBgmPreview(bool notify = true)
        {
            if (string.IsNullOrEmpty(bgmPreviewTrackId))
                return;
            bgmPreviewTrackId = null;
            Audio?.SetBgmStyle(BgmStyleForTrackId(EquippedCosmetic(CosmeticCategory.BgmTrack)));
            if (notify)
                Notify();
        }

        public void ResetAchievements()
        {
            Achievements.ResetAll(Balance, Floor);
            if (ExternalHonorsReset != null)
                ExternalHonorsReset();
            else if (!string.IsNullOrWhiteSpace(saveDirectory))
                PartyProfileStore.ResetAllHonorsInDirectory(Path.Combine(saveDirectory, "Multiplayer"));
            ActiveHonorToast = null;
            HonorToastEndsAt = 0;
            HonorToastChanged?.Invoke();
            RefreshAccountAssets();
            Notify();
        }

        public void ExportRecords()
        {
            if (session.Rounds.Count == 0)
                return;

            try
            {
                RecordsFeedback = "已导出记录到 " + session.ExportRecords();
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Casino records export failed: {exception.Message}");
                RecordsFeedback = "记录导出失败，请检查文件夹权限和剩余空间。";
            }
            Notify();
        }

        public void ClearRecords()
        {
            if (session.Rounds.Count == 0)
                return;

            session.ClearRecords();
            RecordsFeedback = "已清空本次游戏的对局记录。";
            Notify();
        }

        private void RefreshBalance()
        {
            if (IsBlackjackActive)
                Blackjack.SetBankroll(Balance + Blackjack.ReservedWager);
            blackjackAdvice = null;
        }

        private static string DescribeAccountError(AccountResultCode code) => code switch
        {
            AccountResultCode.InsufficientJincan => "金灿余额不足。",
            AccountResultCode.InsufficientStarlight => "藏宝星辉余额不足。",
            AccountResultCode.InvalidAmount => "请输入大于 0 的有效数量。",
            AccountResultCode.BalanceOverflow => "余额已达上限，无法继续增加。",
            AccountResultCode.AlreadyOwned => "您已拥有该外观。",
            AccountResultCode.NotOwned => "尚未拥有该外观，无法穿戴。",
            AccountResultCode.NotDirectSale => "该外观仅可通过藏宝阁祈愿获得。",
            _ => "操作未能完成，请稍后重试。"
        };
    }
}
