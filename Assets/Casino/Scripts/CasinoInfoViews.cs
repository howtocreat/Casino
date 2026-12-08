using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    // Rules guide, session history and preferences pages with incremental in-place updates.
    public sealed partial class CasinoView
    {
        private enum SettingsTab
        {
            General = 0,
            Solo = 1,
            Lan = 2
        }

        private VisualElement recordsContentHost;
        private SettingsTab activeSettingsTab = SettingsTab.General;
        private Button settingsTabGeneralBtn;
        private Button settingsTabSoloBtn;
        private Button settingsTabLanBtn;
        private VisualElement settingsPaneGeneral;
        private VisualElement settingsPaneSolo;
        private VisualElement settingsPaneLan;

        // Top Player Name Card Banner in Settings
        private CasinoAvatar settingsBannerAvatar;
        private Label settingsBannerName;
        private Label settingsBannerSlot;
        private Label settingsBannerTitle;

        // General settings controls
        private Slider masterVolumeSlider;
        private Label masterVolumeLabel;
        private Slider bgmVolumeSlider;
        private Label bgmVolumeLabel;
        private Slider sfxVolumeSlider;
        private Label sfxVolumeLabel;
        private Button toggleFullscreenBtn;
        private Button toggleAnimationsBtn;
        private Button toggleFourColorBtn;

        // Solo settings controls
        private Button toggleTipsBtn;
        private Button toggleAdvisorBtn;
        private Button toggleOddsBtn;

        // LAN settings controls
        private readonly Button[] defaultSlotButtons = new Button[4];
        private Button togglePublicStatsBtn;
        private Button toggleLanChatBubblesBtn;

        private void ResetInfoReferences()
        {
            recordsContentHost = null;
            settingsTabGeneralBtn = null;
            settingsTabSoloBtn = null;
            settingsTabLanBtn = null;
            settingsPaneGeneral = null;
            settingsPaneSolo = null;
            settingsPaneLan = null;
            settingsBannerAvatar = null;
            settingsBannerName = null;
            settingsBannerSlot = null;
            settingsBannerTitle = null;
            masterVolumeSlider = null;
            masterVolumeLabel = null;
            bgmVolumeSlider = null;
            bgmVolumeLabel = null;
            sfxVolumeSlider = null;
            sfxVolumeLabel = null;
            toggleFullscreenBtn = null;
            toggleAnimationsBtn = null;
            toggleFourColorBtn = null;
            toggleTipsBtn = null;
            toggleAdvisorBtn = null;
            toggleOddsBtn = null;
            Array.Clear(defaultSlotButtons, 0, defaultSlotButtons.Length);
            togglePublicStatsBtn = null;
            toggleLanChatBubblesBtn = null;
        }

        private void BuildRules(VisualElement body)
        {
            body.Add(Heading("玩法规则", "点数、下注条件和净赔付。", "TABLE GUIDE"));
            var grid = Box("rules-grid");
            grid.Add(RuleCard(Tables[0],
                "J、Q、K 和 10 为 0 点，A 为 1 点。两手各发两张，各自合计只取个位。",
                "任一方先取得 8 或 9 点即停牌。闲家 0–5 点补牌，6–7 点停牌，庄家按自身点数及闲家第三张牌决定是否补牌。",
                "押闲赢赔 1:1，押庄赢赔 0.95:1，押和赢赔 8:1。开出和局时，押闲或押庄退回原注。",
                "闲对和庄对看对应一方起手两张是否同点数，命中赔 11:1。支持中央绒布落码及珠盘路、大路实时追踪。"));
            grid.Add(RuleCard(Tables[1],
                "2–10 按牌面计点，人头牌为 10 点。A 可算 1 或 11 点，尽量取较高且不超过 21 的总点数。",
                "玩家超过 21 立即落败。本桌采用 H17。庄家 16 点及以下补牌，硬 17 或 18 至 21 点停牌。软 17 中有一张 A 按 11 点计，例如 A＋6，庄家仍须补牌。若补到 10 点牌，A 改按 1 点计，牌面总点数为硬 17，庄家停牌。",
                "使用六副牌。庄家明牌为 A 或 10 点时检查黑杰克。天然二十一点胜出赔 3:2，普通胜出赔 1:1，牌力相同退回原注。",
                "同点数的起手牌可分成最多四手。分 A 后每手仅补一张。可加倍的两张牌加倍后只补一张。原手牌起手、庄家明牌非 A 时可投降，退回一半下注。"));
            grid.Add(RuleCard(Tables[2],
                "掷三枚六面骰。总点数 4–10 为小，11–17 为大，三个相同点数为全骰。",
                "开出全骰时，押大和押小均落败，单双按三骰总点数判断。押全骰可命中任意三同点，押围骰要猜对具体点数。",
                "大、小和单双赔 1:1，全骰赔 24:1。支持直接点击中央绒布分格落码，并提供近 20 局走势条与冷热骰面统计。"));
            grid.Add(RuleCard(Tables[3],
                "单零轮盘共有 37 个号码，0 为绿色，1–36 各有 18 个红色和黑色号码。",
                "外圈可押红黑、单双和高低，开出 0 时这六种选择落败。0–36 网格支持鼠标移至号码交界线直接高亮并押分注、街注、角注与六线注。",
                "红黑、单双和高低命中赔 1:1，单号命中赔 35:1。桌面下方实时展示近 20 局落点走势与冷热号码。"));
            grid.Add(RuleCard(Tables[4],
                "花旗骰使用两枚骰子。首掷的 7、11 或 2、3、12 可能直接决定基本注，掷出 4、5、6、8、9、10 可建立点数，桌面圆盘由 OFF 翻为 ON 并落入对应点数格。",
                "定点后，过线要先再次掷到定点，不过线要先掷到 7，不过线首掷 12 退注。两种线注定点后都可追加赔率注。",
                "区域、险点、四门和点数对 7 只看一次掷骰。点数对 7 开出其它点数退注。双骰可能需要多次掷骰。"));
            grid.Add(RuleCard(Tables[5],
                "玩家和庄家各有五张牌，庄家亮一张。玩家选跟注时加押底注的两倍，选弃牌则损失底注。",
                "庄家有一对或更高牌型、或 A、K 高牌才合格。不合格时底注赔 1:1，跟注退回。合格则按五张牌型比大小，跟注赔付随玩家牌型而变。"));
            grid.Add(RuleCard(Tables[6],
                "银盅盖住一堆白玉筹粒后，开盅每组拨走四粒，最后剩 1、2、3 或 4 粒。",
                "整除时按 4 番。可点击中堂番、角分格直接落码，亦可在右侧选择稔、丫及三红，并查看珠盘路与大路。"));
            grid.Add(RuleCard(Tables[7],
                "玩家和庄家各发一张牌。A 最高，花色不影响大小。玩家牌高则赢，牌低则输。",
                "平手时可补一倍原注再战，或退让取回半注。再战同点净赢两倍原注。单独押首轮同点，命中赔 10:1。"));
            grid.Add(RuleCard(FindTable(CasinoPage.Slots),
                "每转动一次，三条各有 20 个停位的转轴独立抽取停位。只看中央横线，以派彩表中倍率最高的匹配项结算。",
                "派彩倍率包含原注。单颗左起樱桃退回原注。三枚红 7 的总派彩为 500 倍原注。"));
            grid.Add(RuleCard(FindTable(CasinoPage.Holdem),
                "赌场有五档德州场次，每档两桌，按总体 QM 币余额匹配入场区间，默认携带全部资金入局，盲注与下注直接从右上角 QM 币实时扣除。每手组满五人后发牌，赢家净利润收取 3%，每人每手最多两个大盲。",
                "全押后按实际投入分别结算主池和边池，同牌型和踢脚同点时平分。每手结束后会一直保留展示牌面与结果，由玩家自行点击「开始下一手」继续。"));
            body.Add(grid);
        }

        private VisualElement RuleCard(TableInfo info, params string[] paragraphs)
        {
            var card = Box("rule-card");
            card.Add(Txt(info.English, "eyebrow"));
            card.Add(Txt(info.Title, "rule-title"));
            card.Add(Txt(MinimumText(info.Page), "game-minimum"));
            foreach (string paragraph in paragraphs)
                card.Add(Txt(paragraph, "rule-paragraph"));
            card.Add(Btn("进入游戏  ›", () => controller.Navigate(info.Page), "button-secondary rule-link"));
            return card;
        }

        private void BuildRecords(VisualElement body)
        {
            body.Add(Heading("对局记录", "当前这次游戏的已结算对局。关闭游戏后自动清空。", "SESSION HISTORY"));
            recordsContentHost = Box("records-content-host");
            body.Add(recordsContentHost);
            RefreshRecords();
        }

        private void RefreshRecords()
        {
            if (recordsContentHost == null)
                return;

            recordsContentHost.Clear();
            var summary = Box("record-summary");
            summary.Add(Stat("对局数", controller.RoundsPlayed.ToString(CultureInfo.InvariantCulture)));
            summary.Add(Stat("总下注", CoinAmount(controller.TotalWagered)));
            summary.Add(Stat("玩家净额", Signed(controller.NetProfit) + " QM 币", ProfitColor(controller.NetProfit)));
            string rate = controller.TotalWagered > 0
                ? (controller.NetProfit / controller.TotalWagered).ToString("0.00%", CultureInfo.InvariantCulture) : "—";
            summary.Add(Stat("净回报率", rate));
            recordsContentHost.Add(summary);

            var history = Box("history");
            var top = Box("history-top");
            var info = Box("history-info");
            info.Add(Txt("已结算对局", "history-title"));
            info.Add(Txt("胜 " + controller.Wins + "   负 " + controller.Losses + "   和 " + controller.Pushes, "history-counts"));
            top.Add(info);
            if (!confirmClearRecords)
            {
                var tools = Box("record-tools");
                var export = Btn("导出 JSON", controller.ExportRecords, "button-secondary", "export-records");
                export.SetEnabled(controller.Records.Count > 0);
                tools.Add(export);
                var clear = Btn("清空记录", () =>
                {
                    confirmClearRecords = true;
                    RefreshRecords();
                }, "button-secondary", "clear-records");
                clear.SetEnabled(controller.Records.Count > 0);
                tools.Add(clear);
                top.Add(tools);
            }
            history.Add(top);

            if (confirmClearRecords)
                history.Add(BuildClearRecordsConfirmation());
            if (!string.IsNullOrWhiteSpace(controller.RecordsFeedback))
            {
                var feedback = Txt(controller.RecordsFeedback, "records-feedback");
                feedback.name = "records-feedback";
                feedback.pickingMode = PickingMode.Position;
                feedback.selection.isSelectable = true;
                history.Add(feedback);
            }

            if (controller.Records.Count == 0)
            {
                var empty = Box("history-empty");
                empty.Add(Txt("还没有对局", "empty-title"));
                empty.Add(Txt("完成一局游戏后，会在这里看到结算。", "empty-description"));
                empty.Add(Btn("返回大厅", () => controller.Navigate(CasinoPage.Lobby), "button-secondary empty-button"));
                history.Add(empty);
            }
            else
            {
                history.Add(RecordLine("时间", "游戏", "选择", "结果", "下注 (QM)", "净额 (QM)", "history-columns", null));
                foreach (var record in controller.Records)
                    history.Add(RecordLine(record.PlayedAt, FindTable(PageFor(record.Game)).Title, record.Choice,
                        record.Result, Amount(record.Wager), Signed(record.Profit), "history-row", ProfitColor(record.Profit)));
            }
            recordsContentHost.Add(history);
        }

        private VisualElement BuildClearRecordsConfirmation()
        {
            var confirm = Box("records-confirm");
            confirm.Add(Txt("清空本次游戏的 " + Amount(controller.RoundsPlayed) + " 局记录？", "records-confirm-title"));
            confirm.Add(Txt("清空后，对局统计会从下一局重新计算。", "records-confirm-copy"));

            var actions = Box("record-tools");
            actions.Add(Btn("取消", () =>
            {
                confirmClearRecords = false;
                RefreshRecords();
            }, "button-secondary", "cancel-clear-records"));
            actions.Add(Btn("确认清空记录", () =>
            {
                confirmClearRecords = false;
                controller.ClearRecords();
            }, "button-danger", "confirm-clear-records"));
            confirm.Add(actions);
            return confirm;
        }

        private static VisualElement Stat(string title, string value, string color = null)
        {
            var item = Box("stat");
            item.Add(Txt(title, "stat-label"));
            item.Add(Txt(value, color == null ? "stat-value" : "stat-value " + color));
            return item;
        }

        private static VisualElement RecordLine(string time, string game, string choice, string result,
            string wager, string net, string classes, string color)
        {
            var row = Box(classes);
            row.Add(Txt(time, "record-time"));
            row.Add(Txt(game, "record-game"));
            row.Add(Txt(choice, "record-choice"));
            row.Add(Txt(result, "record-result"));
            row.Add(Txt(wager, "record-wager"));
            row.Add(Txt(net, color == null ? "record-net" : "record-net " + color));
            return row;
        }

        private void BuildSettings(VisualElement body)
        {
            if (!publicMode)
            {
                var links = Box("floor-table-links");
                CasinoPage target = soloReturnPage == CasinoPage.Settings ? CasinoPage.Lobby : soloReturnPage;
                links.Add(Btn("‹  返回" + SoloPageLabel(target), () => controller.Navigate(target), "back-button", "settings-return-solo"));
                body.Add(links);
            }

            body.Add(Heading("设置", "管理通用音画、单机桌台辅助与联机档案偏好（自动保存至 preferences.json）。", "PREFERENCES"));

            // Top Player Name Card Banner
            var banner = Btn(string.Empty, OpenProfileFromCurrentContext, "settings-profile-banner", "settings-profile-banner");
            banner.tooltip = "点击编辑个人名片、称号与自定义八角头像";
            var bannerLeft = Box("settings-banner-left");
            bannerLeft.pickingMode = PickingMode.Ignore;
            settingsBannerAvatar = new CasinoAvatar(0, 0);
            settingsBannerAvatar.AddToClassList("settings-banner-avatar");
            bannerLeft.Add(settingsBannerAvatar);
            var bannerCopy = Box("settings-banner-copy");
            bannerCopy.pickingMode = PickingMode.Ignore;
            var bannerTitleRow = Box("settings-banner-name-row");
            bannerTitleRow.pickingMode = PickingMode.Ignore;
            settingsBannerName = Txt("雅局玩家", "settings-banner-name");
            settingsBannerName.name = "settings-banner-name";
            settingsBannerSlot = Txt("档案 1", "settings-banner-slot");
            settingsBannerSlot.name = "settings-banner-slot";
            bannerTitleRow.Add(settingsBannerName);
            bannerTitleRow.Add(settingsBannerSlot);
            bannerCopy.Add(bannerTitleRow);
            settingsBannerTitle = Txt("暂未佩戴成就称号", "settings-banner-subtitle");
            settingsBannerTitle.name = "settings-banner-title";
            bannerCopy.Add(settingsBannerTitle);
            bannerLeft.Add(bannerCopy);
            banner.Add(bannerLeft);
            banner.Add(Txt("编辑名片与头像  ›", "settings-banner-cta"));
            if (identity?.OpenProfileEditor == null)
                banner.SetEnabled(false);
            body.Add(banner);

            // 3-Tab Switcher
            var tabs = Box("settings-tabs");
            settingsTabGeneralBtn = Btn("通用设置", () => SelectSettingsTab(SettingsTab.General), "floor-tab settings-tab", "settings-tab-general");
            settingsTabSoloBtn = Btn("单机设置", () => SelectSettingsTab(SettingsTab.Solo), "floor-tab settings-tab", "settings-tab-solo");
            settingsTabLanBtn = Btn("联机设置", () => SelectSettingsTab(SettingsTab.Lan), "floor-tab settings-tab", "settings-tab-lan");
            tabs.Add(settingsTabGeneralBtn);
            tabs.Add(settingsTabSoloBtn);
            tabs.Add(settingsTabLanBtn);
            body.Add(tabs);

            var settings = Box("settings-panel");

            // Pane 1: General Settings
            settingsPaneGeneral = Box("settings-pane");
            settingsPaneGeneral.name = "settings-pane-general";
            settingsPaneGeneral.Add(VolumeSetting("主音量", "全局控制背景音乐与牌桌音效总输出。",
                controller.MasterVolume, controller.SetMasterVolume, "slider-master-volume", out masterVolumeSlider, out masterVolumeLabel));
            settingsPaneGeneral.Add(VolumeSetting("背景音乐（BGM）",
                $"澳门经典酒廊爵士原创配乐（当前曲目：{CasinoAudio.BgmStyleName(controller.BgmStyle)}），调至 0% 可静音。",
                controller.BgmVolume, controller.SetBgmVolume, "slider-bgm-volume", out bgmVolumeSlider, out bgmVolumeLabel));
            settingsPaneGeneral.Add(VolumeSetting("牌桌音效（SFX）", "陶瓷筹码碰撞、贵宾方牌落桌、发牌翻牌、骰盅、轮盘滚珠与转轴音效。",
                controller.SfxVolume, controller.SetSfxVolume, "slider-sfx-volume", out sfxVolumeSlider, out sfxVolumeLabel));
            settingsPaneGeneral.Add(ToggleSetting("全屏显示", "切换窗口模式与桌面原生无边框全屏（也可按 Alt + Enter 切换，无需切换显示分辨率）。",
                () => controller.SetFullscreen(!controller.Fullscreen), "toggle-fullscreen", out toggleFullscreenBtn));
            settingsPaneGeneral.Add(ToggleSetting("精简动画", "立即揭晓牌面、骰子、轮盘和转轴结果。",
                () => controller.SetAnimations(!controller.CompactAnimations), "toggle-animations", out toggleAnimationsBtn));
            var fourColor = ToggleSetting("专业四色扑克牌面", "黑桃黑、红桃红、方块蓝、梅花绿，提升多花色牌局辨识度。",
                () => controller.SetFourColorDeck(!controller.FourColorDeck), "toggle-four-color", out toggleFourColorBtn);
            fourColor.AddToClassList("setting-last");
            settingsPaneGeneral.Add(fourColor);
            settings.Add(settingsPaneGeneral);

            // Pane 2: Solo Settings
            settingsPaneSolo = Box("settings-pane");
            settingsPaneSolo.name = "settings-pane-solo";
            settingsPaneSolo.Add(ToggleSetting("显示规则提示", "在单人游戏桌下方显示简要规则和玩法入口。",
                () => controller.SetShowTips(!controller.ShowTips), "toggle-tips", out toggleTipsBtn));
            settingsPaneSolo.Add(ToggleSetting("AI 策略助手", "显示选注或当前行动的期望收益与建议。",
                () => controller.SetShowAdvisor(!controller.ShowAdvisor), "toggle-advisor", out toggleAdvisorBtn));
            var odds = ToggleSetting("赔率与概率", "显示本桌派彩、命中概率和动态结算说明。",
                () => controller.SetShowOdds(!controller.ShowOdds), "toggle-odds", out toggleOddsBtn);
            odds.AddToClassList("setting-last");
            settingsPaneSolo.Add(odds);
            settings.Add(settingsPaneSolo);

            // Pane 3: LAN Settings
            settingsPaneLan = Box("settings-pane");
            settingsPaneLan.name = "settings-pane-lan";
            var slotRow = SettingRow("默认联机档案槽", "选择启动游戏与单机/联机默认使用的名片档案（命令行 -profile 参数优先）。");
            var slotChoices = Box("settings-slot-group");
            for (int i = 0; i < 4; i++)
            {
                int slotNumber = i + 1;
                var slotBtn = Btn("档案 " + slotNumber, () =>
                {
                    if (identity?.SetDefaultSlot != null)
                        identity.SetDefaultSlot(slotNumber);
                    else
                        controller.SetDefaultProfileSlot(slotNumber);
                    RefreshSettings();
                }, "floor-tab settings-slot-btn", "settings-default-slot-" + slotNumber);
                defaultSlotButtons[i] = slotBtn;
                slotChoices.Add(slotBtn);
            }
            slotRow.Add(slotChoices);
            settingsPaneLan.Add(slotRow);

            var publicStatsRow = ToggleSetting("公开战绩", "快捷切换当前名片档案在联机房间中的战绩公开状态；隐藏时他人仅可见你的名片与头像。",
                () =>
                {
                    PartyProfile active = identity?.GetActiveProfile?.Invoke();
                    bool next = !(active?.PublicStats ?? false);
                    identity?.SetPublicStats?.Invoke(next);
                    RefreshSettings();
                }, "toggle-public-stats", out togglePublicStatsBtn);
            if (identity?.SetPublicStats == null)
                togglePublicStatsBtn.SetEnabled(false);
            settingsPaneLan.Add(publicStatsRow);

            var chatBubblesRow = ToggleSetting("牌桌聊天座位气泡", "联机牌桌收到玩家自由发言时，在对应座位旁弹出简短气泡；关闭后仅在右侧聊天抽屉中查看。",
                () => controller.SetShowLanChatBubbles(!controller.ShowLanChatBubbles),
                "toggle-lan-chat-bubbles", out toggleLanChatBubblesBtn);
            chatBubblesRow.AddToClassList("setting-last");
            settingsPaneLan.Add(chatBubblesRow);
            settings.Add(settingsPaneLan);

            body.Add(settings);

            var about = Box("about-panel");
            about.Add(Txt("澳门雅局 · v" + CasinoController.Version, "history-title"));
            about.Add(Txt("每次启动单机从 10,000 QM 币和空白记录开始；金灿、外观珍藏与藏宝阁保底永久保存于 account.json。商店以模拟美元定价，实际扣款 USD 0.00。", "rule-paragraph"));
            body.Add(about);

            RefreshSettings();
        }

        private void SelectSettingsTab(SettingsTab tab)
        {
            activeSettingsTab = tab;
            RefreshSettings();
        }

        private static VisualElement VolumeSetting(string title, string description, float initial, Action<float> apply,
            string sliderName, out Slider slider, out Label valueLabel)
        {
            var row = SettingRow(title, description);

            var right = Box("setting-slider-wrap");
            var s = new Slider(0f, 1f)
            {
                name = sliderName,
                value = initial
            };
            s.AddToClassList("setting-slider");
            var pct = Txt(FormatPercent(initial), "setting-slider-value");
            pct.name = sliderName + "-value";
            s.RegisterValueChangedCallback(evt =>
            {
                pct.text = FormatPercent(evt.newValue);
                apply(evt.newValue);
            });
            right.Add(s);
            right.Add(pct);
            row.Add(right);

            slider = s;
            valueLabel = pct;
            return row;
        }

        private static VisualElement ToggleSetting(string title, string description, Action toggle, string name, out Button button)
        {
            var row = SettingRow(title, description);
            button = Btn(string.Empty, toggle, "setting-toggle", name);
            button.tooltip = title;
            row.Add(button);
            return row;
        }

        private static VisualElement SettingRow(string title, string description)
        {
            var row = Box("setting-row");
            var copy = Box("setting-copy");
            copy.Add(Txt(title, "setting-title"));
            copy.Add(Txt(description, "setting-description"));
            row.Add(copy);
            return row;
        }

        private void RefreshSettings()
        {
            // Refresh Top Player Name Card Banner
            (string nickname, int emblem, int frame, Texture2D customTex, int slotNum, string title) = GetActiveIdentity();
            settingsBannerAvatar?.SetArt(emblem, frame, customTex);
            if (settingsBannerName != null)
                settingsBannerName.text = nickname;
            if (settingsBannerSlot != null)
                settingsBannerSlot.text = $"档案 {slotNum}";
            if (settingsBannerTitle != null)
                settingsBannerTitle.text = string.IsNullOrEmpty(title)
                    ? $"头像框：{CasinoAvatar.Frames[Math.Clamp(frame, 0, CasinoAvatar.Frames.Length - 1)]} · 暂未佩戴成就称号"
                    : $"佩戴称号：{title} · 头像框：{CasinoAvatar.Frames[Math.Clamp(frame, 0, CasinoAvatar.Frames.Length - 1)]}";

            // Refresh 3-tab active states & pane visibility
            settingsTabGeneralBtn?.EnableInClassList("choice-selected", activeSettingsTab == SettingsTab.General);
            settingsTabSoloBtn?.EnableInClassList("choice-selected", activeSettingsTab == SettingsTab.Solo);
            settingsTabLanBtn?.EnableInClassList("choice-selected", activeSettingsTab == SettingsTab.Lan);
            if (settingsPaneGeneral != null)
                settingsPaneGeneral.style.display = activeSettingsTab == SettingsTab.General ? DisplayStyle.Flex : DisplayStyle.None;
            if (settingsPaneSolo != null)
                settingsPaneSolo.style.display = activeSettingsTab == SettingsTab.Solo ? DisplayStyle.Flex : DisplayStyle.None;
            if (settingsPaneLan != null)
                settingsPaneLan.style.display = activeSettingsTab == SettingsTab.Lan ? DisplayStyle.Flex : DisplayStyle.None;

            // Refresh General toggles & sliders
            UpdateToggleBtn(toggleFullscreenBtn, controller.Fullscreen);
            UpdateToggleBtn(toggleAnimationsBtn, controller.CompactAnimations);
            UpdateToggleBtn(toggleFourColorBtn, controller.FourColorDeck);
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.SetValueWithoutNotify(controller.MasterVolume);
                masterVolumeLabel.text = FormatPercent(controller.MasterVolume);
            }
            if (bgmVolumeSlider != null)
            {
                bgmVolumeSlider.SetValueWithoutNotify(controller.BgmVolume);
                bgmVolumeLabel.text = FormatPercent(controller.BgmVolume);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.SetValueWithoutNotify(controller.SfxVolume);
                sfxVolumeLabel.text = FormatPercent(controller.SfxVolume);
            }

            // Refresh Solo toggles
            UpdateToggleBtn(toggleTipsBtn, controller.ShowTips);
            UpdateToggleBtn(toggleAdvisorBtn, controller.ShowAdvisor);
            UpdateToggleBtn(toggleOddsBtn, controller.ShowOdds);

            // Refresh LAN controls
            int defaultSlot = controller.DefaultProfileSlot;
            for (int i = 0; i < defaultSlotButtons.Length; i++)
                defaultSlotButtons[i]?.EnableInClassList("choice-selected", i + 1 == defaultSlot);
            PartyProfile activeProfile = identity?.GetActiveProfile?.Invoke();
            UpdateToggleBtn(togglePublicStatsBtn, activeProfile?.PublicStats ?? false);
            UpdateToggleBtn(toggleLanChatBubblesBtn, controller.ShowLanChatBubbles);
        }

        private static void UpdateToggleBtn(Button btn, bool enabled)
        {
            if (btn == null)
                return;
            btn.text = enabled ? "已开启" : "已关闭";
            btn.EnableInClassList("choice-selected", enabled);
        }

        private static string FormatPercent(float v) => Mathf.RoundToInt(Mathf.Clamp01(v) * 100f) + "%";
    }
}
