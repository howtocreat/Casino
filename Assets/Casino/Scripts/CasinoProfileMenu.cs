using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed partial class CasinoMenu
    {
        private void OpenProfile()
        {
            ShowPage("player-profile", "个人名片", "返回主菜单", ShowMenu);
            var slots = Box("party-row party-tabs");
            for (int index = 1; index <= 4; index++)
            {
                int selected = index;
                Button tab = Button("档案 " + selected, () => SwitchSlot(selected), "profile-slot-" + selected, selected == slot);
                slots.Add(tab);
            }
            if (slot > 4)
                slots.Add(Label("命令行档案 " + slot, "party-muted"));
            content.Add(slots);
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

            panel.Add(Label("徽章头像", "party-section-title"));
            var choices = Box("party-row party-avatar-options");
            var avatarButtons = new Button[CasinoAvatar.Names.Length];
            int avatarIndex = Math.Clamp(profile.Avatar, 0, CasinoAvatar.Names.Length - 1);
            int frameIndex = frameField.index;
            for (int index = 0; index < avatarButtons.Length; index++)
            {
                int selected = index;
                var tile = Button(string.Empty, () =>
                {
                    avatarButtons[avatarIndex].RemoveFromClassList("party-picked");
                    avatarIndex = selected;
                    avatarButtons[avatarIndex].AddToClassList("party-picked");
                    emblem.SetArt(avatarIndex, frameIndex);
                }, "profile-avatar-" + (index + 1));
                tile.AddToClassList("party-avatar-option");
                tile.EnableInClassList("party-picked", index == avatarIndex);
                tile.Add(Avatar(index, 0));
                tile.Add(Label(CasinoAvatar.Names[index], "party-avatar-name"));
                avatarButtons[index] = tile;
                choices.Add(tile);
            }
            frameField.RegisterValueChangedCallback(_ =>
            {
                frameIndex = frameField.index;
                emblem.SetArt(avatarIndex, frameIndex);
            });
            panel.Add(choices);
            var actions = Box("party-row party-profile-actions");
            actions.Add(Button("保存名片", () =>
            {
                if (pendingRecords.Count > 0)
                {
                    SetStatus(recordError);
                    return;
                }
                string name = PartyProfile.Clean(nickname.value, 20);
                if (name.Length == 0)
                {
                    SetStatus("请输入昵称。");
                    return;
                }
                var updated = new PartyProfile
                {
                    PlayerId = profile.PlayerId, Nickname = name, Avatar = avatarIndex, Frame = frameIndex,
                    Title = titleField.index <= 0 ? null : titles[titleField.index - 1].Id, PublicStats = privacy.value,
                    Career = profile.Career, Recent = profile.Recent
                };
                try
                {
                    profiles.Save(slot, updated);
                    profile = updated;
                    SetStatus("个人名片已保存。");
                }
                catch (Exception error) when (IsSaveError(error))
                {
                    SetStatus("无法保存名片 · " + error.Message);
                }
            }, "profile-save", primary: true));
            panel.Add(actions);
            content.Add(panel);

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
            content.Add(records);
        }

        private void SwitchSlot(int selected)
        {
            if (selected == slot)
                return;
            if (pendingRecords.Count > 0)
            {
                SetStatus(recordError ?? "请等待当前档案的战绩保存完成。");
                return;
            }
            slot = selected;
            profile = null;
            partyHonors = null;
            OpenProfile();
        }

        private static string CareerLine(PartyCareer career) =>
            $"{career.Hands:N0} 手 · 获胜 {career.Wins:N0} 手 · 胜率 {career.WinRate:P1} · 入池率 {career.Vpip:P1}\n" +
            $"单手最大赢池 {career.LargestWin:N0} · 最佳成牌 {career.BestHand ?? "—"}";

        private static string TitleFor(PartyProfile card) =>
            AchievementTracker.Catalog.FirstOrDefault(definition => definition.Id == card.Title)?.Title;
    }
}
