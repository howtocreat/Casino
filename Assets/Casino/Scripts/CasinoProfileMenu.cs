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
        public Func<bool, bool, bool> SetPublicStats;
        public Func<bool> CanSwitchSlot;
        public event Action Changed;

        public void NotifyChanged() => Changed?.Invoke();
    }

    internal sealed partial class CasinoMenu
    {
        private bool profileSoloSelected;
        private VisualElement profileCareerHost;
        private VisualElement profileCareerPane;
        private VisualElement profileSoloRecordsHost;
        private bool profileSoloRecordsSubscribed;
        private bool? profileSwitchAllowed;
        private Func<bool> profileHasDraft;
        private Func<bool> saveProfileDraft;
        private string inspectedCareerPlayer;
        private bool inspectedSoloCareer;

        private void BuildProfilePage()
        {
            ReleaseProfilePage();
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
                slots.Add(tab);
            }
            if (slot > 4)
                slots.Add(Label("命令行档案 " + slot, "party-muted"));
            profileContent.Add(slots);
            var slotLock = Label("离开房间后可切换档案", "party-muted party-wrap");
            slotLock.name = "profile-slot-lock";
            profileContent.Add(slotLock);
            RefreshProfileSlotLock();
            if (!LoadProfile())
                return;

            var panel = Box("party-panel party-profile-card");
            var identity = Box("party-row party-profile-top");
            var preview = Box("profile-live-preview");
            var emblem = Avatar(profile);
            emblem.AddToClassList("party-profile-avatar");
            preview.Add(emblem);
            var previewName = Label(profile.Nickname, "party-name shell-truncate");
            var previewTitle = Label(string.Empty, "party-muted shell-truncate");
            preview.Add(previewName);
            preview.Add(previewTitle);
            identity.Add(preview);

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
            var frameField = new DropdownField("基础边框风格", CasinoAvatar.Frames.ToList(), Math.Clamp(profile.Frame, 0, 3));
            frameField.AddToClassList("party-field");
            fields.Add(frameField);
            var ownedFrames = CosmeticCatalog.Items.Where(item => item.Category == CosmeticCategory.AvatarFrame &&
                controller.OwnsCosmetic(item.Id)).ToList();
            var shimmerField = new DropdownField("收藏室流光框", ownedFrames.Select(item => item.Name).ToList(),
                ownedFrames.FindIndex(item => controller.IsCosmeticEquipped(item.Id)));
            shimmerField.AddToClassList("party-field");
            shimmerField.RegisterValueChangedCallback(_ =>
            {
                if (shimmerField.index < 0)
                    return;
                var result = controller.EquipCosmetic(ownedFrames[shimmerField.index].Id);
                if (result != AccountResultCode.Success)
                {
                    shimmerField.SetValueWithoutNotify(ownedFrames.Find(item => controller.IsCosmeticEquipped(item.Id))?.Name);
                    SetProfileStatus(controller.CollectionFeedback);
                }
            });
            fields.Add(shimmerField);
            var privacy = Box("phase-actions");
            privacy.Add(BuildPrivacyToggle(false));
            privacy.Add(BuildPrivacyToggle(true));
            fields.Add(privacy);
            fields.Add(Label("房间玩家可查看你公开的生涯统计。近期牌谱仅自己可查看。", "party-muted party-wrap"));
            identity.Add(fields);
            panel.Add(identity);

            int avatarIndex = Math.Clamp(profile.Avatar, 0, CasinoAvatar.Names.Length - 1);
            int frameIndex = frameField.index;
            bool useCustomAvatar = profile.CustomAvatar && GetAvatarTexture(slot, profile) != null;
            string SelectedTitle() => titleField.index <= 0 ? null : titles[titleField.index - 1].Id;
            void UpdatePreviewCopy()
            {
                previewName.text = PartyCard.Clean(nickname.value, 20);
                previewTitle.text = titleField.index <= 0 ? string.Empty : titles[titleField.index - 1].Title;
            }
            nickname.RegisterValueChangedCallback(_ => UpdatePreviewCopy());
            titleField.RegisterValueChangedCallback(_ => UpdatePreviewCopy());
            UpdatePreviewCopy();
            profileHasDraft = () => nickname.value != profile.Nickname || SelectedTitle() != profile.Title;

            var avatarEditor = new Foldout { text = "更换图片或徽章", value = false };
            avatarEditor.AddToClassList("profile-avatar-editor");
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
            avatarEditor.Add(customRow);
            avatarEditor.Add(avatarModeLabel);

            avatarEditor.Add(Label("徽章头像（12 款）", "party-section-title"));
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
            avatarEditor.Add(choices);
            panel.Add(avatarEditor);

            var actions = Box("party-row party-profile-actions");
            bool Save()
            {
                if (pendingRecords.Count > 0)
                {
                    SetProfileStatus(recordError);
                    return false;
                }
                string name = PartyCard.Clean(nickname.value, 20);
                if (name.Length == 0)
                {
                    SetProfileStatus("请输入昵称。");
                    return false;
                }
                PartyProfile updated = profile.Copy();
                updated.Nickname = name;
                updated.Avatar = avatarIndex;
                updated.Frame = frameIndex;
                updated.CustomAvatar = useCustomAvatar;
                updated.Title = SelectedTitle();
                try
                {
                    profiles.Save(slot, updated);
                    profile = updated;
                    nickname.SetValueWithoutNotify(name);
                    identityBridge.NotifyChanged();
                    SetProfileStatus("个人名片已保存。");
                    return true;
                }
                catch (Exception error) when (IsSaveError(error))
                {
                    SetProfileStatus("无法保存名片 · " + error.Message);
                    return false;
                }
            }
            saveProfileDraft = Save;
            actions.Add(Button("保存名片", () => Save(), "profile-save", primary: true));
            panel.Add(actions);
            profileContent.Add(panel);

            var tabs = Box("party-row party-tabs phase-actions");
            Button lanTab = null;
            Button soloTab = null;
            lanTab = Button("联机德州战绩", () => SelectCareer(false), "profile-career-lan");
            soloTab = Button("单机战绩", () => SelectCareer(true), "profile-career-solo");
            tabs.Add(lanTab);
            tabs.Add(soloTab);
            profileContent.Add(tabs);
            profileCareerPane = Box("profile-career-pane");
            profileContent.Add(profileCareerPane);
            void SelectCareer(bool soloCareer)
            {
                profileSoloSelected = soloCareer;
                lanTab.EnableInClassList("party-primary", !soloCareer);
                soloTab.EnableInClassList("party-primary", soloCareer);
                BuildLocalCareerPane();
            }
            SelectCareer(profileSoloSelected);
        }

        private Toggle BuildPrivacyToggle(bool soloCareer)
        {
            var toggle = new Toggle(soloCareer ? "公开单机战绩" : "公开联机战绩")
            {
                name = soloCareer ? "profile-public-solo" : "profile-public",
                value = soloCareer ? profile.PublicSoloStats : profile.PublicStats
            };
            toggle.AddToClassList("party-field");
            toggle.RegisterValueChangedCallback(evt =>
            {
                if (SetCareerPrivacy(soloCareer, evt.newValue))
                    SetProfileStatus("战绩隐私已保存。");
                else
                {
                    toggle.SetValueWithoutNotify(evt.previousValue);
                    SetProfileStatus(recordError ?? "暂时无法保存隐私设置，请稍后重试。");
                }
            });
            return toggle;
        }

        private void BuildLocalCareerPane()
        {
            UnsubscribeProfileSoloRecords();
            profileSoloRecordsHost = null;
            profileCareerPane.Clear();
            profileCareerHost = Box("party-panel profile-career-summary");
            profileCareerPane.Add(profileCareerHost);
            RefreshLocalCareer();
            if (!profileSoloSelected)
                return;

            profileCareerPane.Add(new CasinoNetWorthChart(controller));
            profileSoloRecordsHost = Box("profile-session-records");
            profileCareerPane.Add(profileSoloRecordsHost);
            RefreshProfileSoloRecords();
            controller.Changed += RefreshProfileSoloRecords;
            profileSoloRecordsSubscribed = true;
        }

        private void RefreshProfileSoloRecords()
        {
            if (profileSoloRecordsHost != null)
                CasinoView.PopulateRecordsPanel(profileSoloRecordsHost, controller);
        }

        private void UnsubscribeProfileSoloRecords()
        {
            if (!profileSoloRecordsSubscribed)
                return;
            controller.Changed -= RefreshProfileSoloRecords;
            profileSoloRecordsSubscribed = false;
        }

        private void RefreshLocalCareer()
        {
            if (profileCareerHost == null || profile == null)
                return;
            var records = profileCareerHost;
            records.Clear();
            if (profileSoloSelected)
            {
                records.Add(Label("永久单机生涯 · 当前档案", "party-section-title"));
                records.Add(SoloCareerSummary(profile.SoloCareer));
                return;
            }
            records.Add(Label(CareerLine(profile.Career), "party-wrap"));
            records.Add(Label("最近 30 手联机牌谱", "party-section-title"));
            if (profile.Recent.Length == 0)
                records.Add(Label("完成一手联机牌局后，这里会显示牌谱。", "party-muted party-wrap"));
            foreach (PartyHandRecord record in profile.Recent)
            {
                string time = DateTimeOffset.TryParse(record.TimeUtc, out DateTimeOffset date)
                    ? date.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : "—";
                var item = Box("party-record");
                var topRow = Box("party-record-top");
                topRow.Add(Label(time, "party-record-time"));
                string netClass = record.Net > 0 ? "party-record-net phase-positive"
                    : record.Net < 0 ? "party-record-net phase-negative"
                    : "party-record-net party-muted";
                topRow.Add(Label(Signed(record.Net) + " 筹码", netClass));
                item.Add(topRow);
                var cardsRow = Box("party-record-cards");
                cardsRow.Add(Label("底牌  " + CardsText(record.Hole), "party-record-pill"));
                cardsRow.Add(Label("公共牌  " + CardsText(record.Board), "party-record-pill"));
                item.Add(cardsRow);
                records.Add(item);
            }
        }

        private void ReleaseProfilePage()
        {
            UnsubscribeProfileSoloRecords();
            profileSoloRecordsHost = null;
            profileCareerHost = null;
            profileCareerPane = null;
            profileHasDraft = null;
            saveProfileDraft = null;
            profileContent?.RemoveFromHierarchy();
            profileContent = null;
            profileStatus = null;
            profileSwitchAllowed = null;
        }

        private void RefreshProfileSlotLock()
        {
            bool canSwitch = client == null;
            if (profileContent == null || profileSwitchAllowed == canSwitch)
                return;
            profileSwitchAllowed = canSwitch;
            profileContent.Q<Label>("profile-slot-lock").style.display = canSwitch ? DisplayStyle.None : DisplayStyle.Flex;
            for (int index = 1; index <= 4; index++)
            {
                Button button = profileContent.Q<Button>("profile-slot-" + index);
                button.SetEnabled(canSwitch);
                button.tooltip = canSwitch ? null : "离开房间后可切换档案";
            }
        }

        private static VisualElement SoloCareerSummary(SoloCareer career)
        {
            career ??= new SoloCareer();
            var metrics = Box("profile-career-metrics");
            metrics.tooltip = $"总下注 {career.TotalWagered:N2} QM · 胜 {career.Wins:N0} · 负 {career.Losses:N0} · 和 {career.Pushes:N0}";
            void Add(string title, string value, string color = null)
            {
                var cell = Box("profile-career-metric");
                cell.Add(Label(title, "party-muted shell-truncate"));
                var figure = Label(value, "party-name shell-truncate");
                figure.tooltip = value;
                if (color != null)
                    figure.AddToClassList(color);
                cell.Add(figure);
                metrics.Add(cell);
            }
            Add("生涯局数", career.TotalHands.ToString("N0"));
            Add("胜率", career.TotalHands == 0 ? "—" : ((decimal)career.Wins / career.TotalHands).ToString("P1"));
            Add("净盈亏 (QM)", CareerQm(career.NetProfitLoss), career.NetProfitLoss >= 0 ? "phase-positive" : "phase-negative");
            Add("单局最高盈利 (QM)", CareerQm(career.BiggestSingleWin));
            metrics[metrics.childCount - 1].AddToClassList("profile-career-final");
            return metrics;
        }

        private void BuildRoomCareerTabs(VisualElement card, PartySeatView seat)
        {
            string player = MuteKeyFor(seat);
            if (inspectedCareerPlayer != player)
            {
                inspectedCareerPlayer = player;
                inspectedSoloCareer = false;
            }
            bool ownCard = seat.Seat == displayed.Me;
            var tabs = Box("party-row phase-actions");
            var body = Box("party-card-stats");
            Button lan = null;
            Button soloStats = null;
            lan = Button("联机德州战绩", () => Select(false), "room-career-lan");
            soloStats = Button("单机战绩", () => Select(true), "room-career-solo");
            tabs.Add(lan);
            tabs.Add(soloStats);
            if (ownCard)
                tabs.Add(Button("编辑我的名片", () => OpenGlobalPage(GlobalPage.Profile), "room-career-open-profile"));
            card.Add(tabs);
            card.Add(body);
            void Select(bool soloCareer)
            {
                inspectedSoloCareer = soloCareer;
                lan.EnableInClassList("party-primary", !soloCareer);
                soloStats.EnableInClassList("party-primary", soloCareer);
                body.Clear();
                if (soloCareer && (ownCard || seat.Profile.PublicSoloStats && seat.Profile.SoloCareer != null))
                    body.Add(SoloCareerSummary(ownCard ? profile?.SoloCareer : seat.Profile.SoloCareer));
                else if (!soloCareer && (ownCard || seat.Profile.PublicStats && seat.Profile.Career != null))
                    body.Add(Label(CareerLine((ownCard ? profile?.Career : seat.Profile.Career) ?? new PartyCareer()), "party-wrap"));
                else
                {
                    var locked = Box("party-row phase-privacy-lock");
                    locked.Add(new CasinoPrivacyLock());
                    locked.Add(Label(soloCareer ? "此玩家已隐藏单机战绩。" : "此玩家已隐藏联机德州战绩。", "party-wrap"));
                    body.Add(locked);
                }
            }
            Select(inspectedSoloCareer);
        }

        private static string CareerQm(decimal value) => value.ToString("+#,0.##;-#,0.##;0");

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
            PartyProfile updated = profile.Copy();
            updated.CustomAvatar = enabled;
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
            if (ConfirmProfileDraft(() => ApplyProfileSlot(selected)))
                return;
            ApplyProfileSlot(selected);
        }

        private void ApplyProfileSlot(int selected)
        {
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

    internal sealed class CasinoPrivacyLock : VisualElement
    {
        internal CasinoPrivacyLock()
        {
            AddToClassList("privacy-lock-icon");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect bounds = contentRect;
            Vector2 P(float x, float y) => new Vector2(bounds.x + bounds.width * x, bounds.y + bounds.height * y);
            Painter2D pen = context.painter2D;
            Color32 brass = new Color32(216, 178, 92, 173);
            pen.BeginPath();
            pen.MoveTo(P(.29f, .49f));
            pen.LineTo(P(.29f, .36f));
            pen.BezierCurveTo(P(.29f, .06f), P(.71f, .06f), P(.71f, .36f));
            pen.LineTo(P(.71f, .49f));
            pen.strokeColor = brass;
            pen.lineWidth = 1.5f;
            pen.Stroke();
            PartyInk.Shape(pen, brass, Color.clear, 0, P(.17f, .46f), P(.83f, .46f), P(.83f, .87f), P(.17f, .87f));
            PartyInk.Oval(pen, P(.5f, .65f), bounds.width * .06f, bounds.height * .075f,
                new Color32(8, 18, 14, 255), Color.clear, 0);
        }
    }
}
