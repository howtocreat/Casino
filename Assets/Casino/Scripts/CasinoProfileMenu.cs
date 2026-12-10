using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed class CasinoIdentityBridge
    {
        public Func<int> GetActiveSlot;
        public Func<PartyProfile> GetActiveProfile;
        public Func<Texture2D> GetActiveAvatarTexture;
        public Func<string> GetActiveTitle;
        public Func<int, bool> SetDefaultSlot;
        public Func<bool, bool> SetPublicStats;
        public event Action Changed;

        public void NotifyChanged() => Changed?.Invoke();
    }

    internal sealed partial class CasinoMenu
    {
        private void BuildProfilePage()
        {
            profileContent?.RemoveFromHierarchy();
            profileContent = Box("overlay-profile-content");
            overlayPageHost.Add(profileContent);
            profileStatus = Label(string.Empty, "party-message");
            profileStatus.style.display = DisplayStyle.None;
            profileContent.Add(profileStatus);
            var slots = Box("party-row party-tabs");
            for (int index = 1; index <= 4; index++)
            {
                int selected = index;
                Button tab = Button("档案 " + selected, () => SwitchSlot(selected), "profile-slot-" + selected, selected == slot);
                tab.SetEnabled(client == null);
                slots.Add(tab);
            }
            if (slot > 4)
                slots.Add(Label("命令行档案 " + slot, "party-muted"));
            profileContent.Add(slots);
            if (client != null)
                profileContent.Add(Label("当前房间使用加入时的档案。离开房间后可切换档案。", "party-muted party-wrap"));
            if (!LoadProfile())
                return;

            var panel = Box("party-panel party-profile-card");
            var identity = Box("party-row party-profile-top");
            var emblem = Avatar(profile);
            emblem.AddToClassList("party-profile-avatar");
            identity.Add(emblem);

            var fields = Box("party-profile-fields");
            var nickname = new TextField("昵称") { name = "profile-nickname", value = profile.Nickname, maxLength = 20 };
            nickname.AddToClassList("party-field");
            fields.Add(nickname);

            var titles = AchievementTracker.Catalog.Where(definition =>
                (definition.Category == AchievementCategory.LanParty ? PartyHonors : controller.Achievements)
                    .IsUnlocked(definition.Id)).ToList();
            var storedTitle = AchievementTracker.Catalog.FirstOrDefault(definition => definition.Id == profile.Title);
            if (storedTitle != null && !titles.Contains(storedTitle))
                titles.Add(storedTitle);
            List<string> titleChoices = new[] { "不佩戴称号" }.Concat(titles.Select(definition => definition.Title)).ToList();
            var titleField = new DropdownField("成就称号", titleChoices, Math.Max(0, titles.FindIndex(definition => definition.Id == profile.Title) + 1));
            titleField.AddToClassList("party-field");
            fields.Add(titleField);
            var frameField = new DropdownField("头像框", CasinoAvatar.Frames.ToList(), Math.Clamp(profile.Frame, 0, 3));
            frameField.AddToClassList("party-field");
            fields.Add(frameField);
            var privacy = new Toggle("公开战绩") { value = profile.PublicStats, name = "profile-public" };
            privacy.AddToClassList("party-field");
            fields.Add(privacy);
            fields.Add(Label("隐藏时，房间中的其他玩家只能看到你的名片。近期牌谱仅自己可查看。", "party-muted party-wrap"));
            fields.Add(Label("Player ID  " + profile.PlayerId, "party-muted party-wrap"));
            identity.Add(fields);
            panel.Add(identity);

            int avatarIndex = Math.Clamp(profile.Avatar, 0, CasinoAvatar.Names.Length - 1);
            int frameIndex = frameField.index;
            bool useCustomAvatar = profile.CustomAvatar && GetAvatarTexture(slot, profile) != null;

            // Custom local image avatar import & one-click switch back to vector emblem
            panel.Add(Label("自定义图片头像", "party-section-title"));
            var customRow = Box("party-row party-avatar-import-row");
            var avatarModeLabel = Label(string.Empty, "party-muted party-wrap");
            avatarModeLabel.name = "profile-avatar-mode";
            Button useVectorBtn = null;
            var avatarButtons = new Button[CasinoAvatar.Names.Length];

            void RefreshAvatarPreview()
            {
                Texture2D customTex = useCustomAvatar ? GetAvatarTexture(slot, profile) : null;
                if (useCustomAvatar && customTex == null)
                    useCustomAvatar = false;
                emblem.SetArt(avatarIndex, frameIndex, customTex);
                for (int i = 0; i < avatarButtons.Length; i++)
                    avatarButtons[i]?.EnableInClassList("party-picked", !useCustomAvatar && i == avatarIndex);
                avatarModeLabel.text = useCustomAvatar
                    ? "当前使用本地自定义图片（自动居中裁切为 128×128，已套用八角头像框）。"
                    : $"当前使用矢量徽章「{CasinoAvatar.Names[avatarIndex]}」。支持导入 PNG / JPG 本地图片。";
                useVectorBtn?.SetEnabled(useCustomAvatar);
            }

            customRow.Add(Button("导入本地图片…", () =>
            {
                if (pendingRecords.Count > 0)
                {
                    SetProfileStatus(recordError);
                    return;
                }
                string pickedPath = CasinoAvatarImage.PickImageFile();
                if (string.IsNullOrWhiteSpace(pickedPath))
                    return;
                if (!ImportCustomAvatarFromPath(pickedPath, out string error))
                {
                    SetProfileStatus(error);
                    return;
                }
                useCustomAvatar = true;
                RefreshAvatarPreview();
                SetProfileStatus("已导入自定义头像并保存至本地档案。");
            }, "profile-import-avatar"));

            useVectorBtn = Button("切回矢量徽章", () =>
            {
                if (!useCustomAvatar)
                    return;
                if (profile.CustomAvatar && !PersistCustomAvatarFlag(false, out string error))
                {
                    SetProfileStatus(error);
                    return;
                }
                useCustomAvatar = false;
                RefreshAvatarPreview();
                SetProfileStatus("已切回矢量徽章头像。");
            }, "profile-use-vector");
            customRow.Add(useVectorBtn);
            panel.Add(customRow);
            panel.Add(avatarModeLabel);

            panel.Add(Label("徽章头像（12 款）", "party-section-title"));
            var choices = Box("party-row party-avatar-options");
            for (int index = 0; index < avatarButtons.Length; index++)
            {
                int selected = index;
                var tile = Button(string.Empty, () =>
                {
                    avatarIndex = selected;
                    useCustomAvatar = false;
                    RefreshAvatarPreview();
                }, "profile-avatar-" + (index + 1));
                tile.AddToClassList("party-avatar-option");
                tile.EnableInClassList("party-picked", !useCustomAvatar && index == avatarIndex);
                tile.Add(Avatar(index, 0));
                tile.Add(Label(CasinoAvatar.Names[index], "party-avatar-name"));
                avatarButtons[index] = tile;
                choices.Add(tile);
            }
            frameField.RegisterValueChangedCallback(_ =>
            {
                frameIndex = frameField.index;
                RefreshAvatarPreview();
            });
            RefreshAvatarPreview();
            panel.Add(choices);

            var actions = Box("party-row party-profile-actions");
            actions.Add(Button("保存名片", () =>
            {
                if (pendingRecords.Count > 0)
                {
                    SetProfileStatus(recordError);
                    return;
                }
                string name = PartyCard.Clean(nickname.value, 20);
                if (name.Length == 0)
                {
                    SetProfileStatus("请输入昵称。");
                    return;
                }
                var updated = new PartyProfile
                {
                    PlayerId = profile.PlayerId,
                    Nickname = name,
                    Avatar = avatarIndex,
                    Frame = frameIndex,
                    CustomAvatar = useCustomAvatar,
                    Title = titleField.index <= 0 ? null : titles[titleField.index - 1].Id,
                    PublicStats = privacy.value,
                    Career = profile.Career,
                    Recent = profile.Recent
                };
                try
                {
                    profiles.Save(slot, updated);
                    profile = updated;
                    identityBridge.NotifyChanged();
                    SetProfileStatus("个人名片已保存。");
                }
                catch (Exception error) when (IsSaveError(error))
                {
                    SetProfileStatus("无法保存名片 · " + error.Message);
                }
            }, "profile-save", primary: true));
            panel.Add(actions);
            profileContent.Add(panel);

            var records = Box("party-panel");
            records.Add(Label("联机德州战绩", "party-section-title"));
            records.Add(Label(CareerLine(profile.Career), "party-wrap"));
            records.Add(Label("最近 30 手", "party-section-title"));
            if (profile.Recent.Length == 0)
                records.Add(Label("完成一手联机牌局后，这里会显示牌谱。", "party-muted party-wrap"));
            foreach (PartyHandRecord record in profile.Recent)
            {
                string time = DateTimeOffset.TryParse(record.TimeUtc, out DateTimeOffset date)
                    ? date.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : "—";
                var item = Box("party-record");
                item.Add(Label(time + "   " + Signed(record.Net), "party-name"));
                item.Add(Label("底牌 " + CardsText(record.Hole) + "    公共牌 " + CardsText(record.Board), "party-muted party-wrap"));
                records.Add(item);
            }
            profileContent.Add(records);
        }

        internal bool ImportCustomAvatarFromPath(string sourcePath, out string error)
        {
            error = null;
            if (!LoadProfile())
            {
                error = "无法读取当前档案。";
                return false;
            }
            string destination = profiles.AvatarPathFor(slot);
            if (!CasinoAvatarImage.ImportAndSave(sourcePath, destination, out Texture2D masked, out error))
                return false;
            ReplaceAvatarTextureCache(slot, masked);
            if (!profile.CustomAvatar)
                return PersistCustomAvatarFlag(true, out error);
            identityBridge.NotifyChanged();
            return true;
        }

        private bool PersistCustomAvatarFlag(bool enabled, out string error)
        {
            error = null;
            if (profile.CustomAvatar == enabled)
                return true;
            var updated = new PartyProfile
            {
                PlayerId = profile.PlayerId,
                Nickname = profile.Nickname,
                Title = profile.Title,
                Avatar = profile.Avatar,
                Frame = profile.Frame,
                CustomAvatar = enabled,
                PublicStats = profile.PublicStats,
                Career = profile.Career,
                Recent = profile.Recent
            };
            try
            {
                profiles.Save(slot, updated);
                profile = updated;
                identityBridge.NotifyChanged();
                return true;
            }
            catch (Exception exception) when (IsSaveError(exception))
            {
                error = "无法保存头像设置 · " + exception.Message;
                return false;
            }
        }

        private void SwitchSlot(int selected)
        {
            if (selected == slot || client != null)
                return;
            if (pendingRecords.Count > 0)
            {
                SetProfileStatus(recordError ?? "请等待当前档案的战绩保存完成。");
                return;
            }
            slot = selected;
            profile = null;
            partyHonors = null;
            LoadProfile();
            identityBridge.NotifyChanged();
            BuildProfilePage();
        }

        private void SetProfileStatus(string message)
        {
            if (profileStatus == null)
                return;
            profileStatus.text = message ?? string.Empty;
            profileStatus.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static string CareerLine(PartyCareer career) =>
            $"{career.Hands:N0} 手 · 获胜 {career.Wins:N0} 手 · 胜率 {career.WinRate:P1} · 入池率 {career.Vpip:P1}\n" +
            $"单手最大赢池 {career.LargestWin:N0} · 最佳成牌 {career.BestHand ?? "—"}";

        private static string TitleFor(PartyCard card) =>
            AchievementTracker.Catalog.FirstOrDefault(definition => definition.Id == card.Title)?.Title;
    }
}
