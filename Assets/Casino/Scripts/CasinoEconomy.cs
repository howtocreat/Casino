using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Casino
{
    public enum CheckoutMethod { TestCard, TestWallet }

    public sealed class QmPack
    {
        public string Id { get; }
        public int BaseCoins { get; }
        public int BonusCoins { get; }
        public int Coins => BaseCoins + BonusCoins;
        public decimal Usd { get; }

        internal QmPack(int baseCoins, int bonusCoins, decimal usd)
        {
            Id = "qm-" + baseCoins;
            BaseCoins = baseCoins;
            BonusCoins = bonusCoins;
            Usd = usd;
        }
    }

    public sealed partial class CasinoController
    {
        public const string Version = "2.0.1";

        public static IReadOnlyList<QmPack> Packs { get; } = Array.AsReadOnly(new[]
        {
            new QmPack(100, 0, 0.99m),
            new QmPack(300, 10, 2.99m),
            new QmPack(500, 25, 4.99m),
            new QmPack(1000, 100, 9.99m),
            new QmPack(2000, 250, 19.99m),
            new QmPack(3500, 600, 34.99m),
            new QmPack(5000, 1100, 49.99m),
            new QmPack(10000, 10000, 99.99m)
        });

        public QmPack CheckoutPack { get; private set; }
        public CheckoutMethod PaymentMethod { get; private set; }
        public string ReceiptId { get; private set; } = string.Empty;
        public string StoreFeedback { get; private set; } = string.Empty;
        public string RecordsFeedback { get; private set; } = string.Empty;
        private bool resumedSession;
        public bool CanResumeSession => !resumedSession && RoundsPlayed == 0 && Balance == Session.StartingChips && session.HasSavedSession;
        private bool AwaitingCheckout => ActivePage == CasinoPage.Store && CheckoutPack != null && ReceiptId.Length == 0;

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

        public void SelectPack(string id)
        {
            if (ActivePage != CasinoPage.Store || CheckoutPack != null)
                return;

            QmPack pack = Packs.FirstOrDefault(item => item.Id == id);
            if (pack == null)
                return;

            CheckoutPack = pack;
            PaymentMethod = CheckoutMethod.TestCard;
            StoreFeedback = string.Empty;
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
            if (ActivePage != CasinoPage.Store || CheckoutPack == null)
                return;

            CheckoutPack = null;
            ReceiptId = string.Empty;
            StoreFeedback = string.Empty;
            Notify();
        }

        public void ConfirmCheckout()
        {
            if (!AwaitingCheckout)
                return;

            session.Credit(CheckoutPack.Coins);
            ReceiptId = "QM-SIM-" + Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant();
            StoreFeedback = string.Empty;
            RefreshBalance();
            Achievements.RecordGiftOrStore();
            Achievements.ObserveBalanceAndFloor(Balance, Floor);
            PumpHonorToast(FloorTime);
            Notify();
        }

        public void ResetAchievements()
        {
            Achievements.ResetAll(Balance, Floor);
            ActiveHonorToast = null;
            HonorToastEndsAt = 0;
            HonorToastChanged?.Invoke();
            Notify();
        }

        public void ExportRecords()
        {
            if (ActivePage != CasinoPage.Records || session.Rounds.Count == 0)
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
            if (ActivePage != CasinoPage.Records || session.Rounds.Count == 0)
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
    }
}
