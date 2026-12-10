using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.Serialization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed partial class CasinoMenu : IDisposable
    {
        private readonly VisualElement root;
        private readonly VisualElement soloRoot = new VisualElement();
        private readonly VisualElement menuRoot = new VisualElement();
        private readonly CasinoView solo;
        private readonly CasinoController controller;
        private readonly PartyProfileStore profiles;
        private readonly CasinoIdentityBridge identityBridge;
        private readonly Dictionary<int, Texture2D> customAvatarCache = new Dictionary<int, Texture2D>();
        private readonly Dictionary<string, Texture2D> remoteAvatarCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly bool backgroundByDefault;
        private PartyProfile profile;
        private AchievementTracker partyHonors;
        private int slot;
        private string profileBackText = "返回主菜单";
        private Action profileBackAction;
        private Label mainMenuJincanLabel;
        private Label pageTitleLabel;
        private double now;
        private VisualElement content;
        private Label status;
        private LanDiscovery discovery;
        private LanDiscovery beacon;
        private PartyHost host;
        private PartyClient client;
        private VisualElement roomList;
        private string endpoint = "127.0.0.1:" + LanSocketTransport.DefaultPort;
        private string localAddress;
        private string discoveryNotice;
        private string recordError;
        private readonly Queue<PartyHandRecord> pendingRecords = new Queue<PartyHandRecord>();
        private double nextRecordRetry;
        private readonly Queue<(int Slot, RoundResult Round)> pendingSoloRecords = new Queue<(int, RoundResult)>();
        private double nextSoloRecordRetry;
        private (string Address, int Port) connectedEndpoint;
        private (string Address, int Port, string PlayerId, string Token) lastReconnect;

        internal bool UsesLanLayout => menuRoot.name.StartsWith("lan-", StringComparison.Ordinal);

        internal CasinoMenu(VisualElement root, CasinoController controller, string savePath, string[] arguments)
        {
            this.root = root;
            this.controller = controller;
            backgroundByDefault = Application.runInBackground;
            profiles = new PartyProfileStore(Path.Combine(savePath, "Multiplayer"));
            slot = PartyProfileStore.TrySlotFromArguments(arguments, out int cliSlot)
                ? cliSlot
                : controller.DefaultProfileSlot;
            LoadProfile();

            identityBridge = new CasinoIdentityBridge
            {
                GetActiveSlot = () => slot,
                GetActiveProfile = EnsureActiveProfile,
                GetActiveAvatarTexture = () => GetAvatarTexture(slot, EnsureActiveProfile()),
                GetActiveTitle = () =>
                {
                    PartyProfile active = EnsureActiveProfile();
                    return active?.Title == null ? null : AchievementTracker.Catalog.FirstOrDefault(d => d.Id == active.Title)?.Title;
                },
                OpenProfileEditor = (onBack, backLabel) => OpenProfile(backLabel, onBack),
                SetDefaultSlot = SetDefaultProfileSlotFromSettings,
                SetPublicStats = SetPublicStatsFromSettings
            };
            controller.ExternalHonorsReset = ResetAllPartyHonors;
            controller.AccountChanged += RefreshMenuJincan;
            controller.AccountChanged += SyncLanCosmetics;
            controller.SoloRoundRecorded += RecordSoloRound;

            root.Add(soloRoot);
            root.Add(menuRoot);
            solo = new CasinoView(soloRoot, controller, ShowMenu, () => PartyHonors, identityBridge);
            menuRoot.styleSheets.Add(Resources.Load<StyleSheet>("Casino"));
            menuRoot.AddToClassList("casino");
            menuRoot.AddToClassList("party-shell");
            menuRoot.RegisterCallback<GeometryChangedEvent>(Resize);
            menuRoot.RegisterCallback<KeyDownEvent>(OnMenuKeyDown);
            ShowMenu();
        }

        private PartyProfile EnsureActiveProfile()
        {
            LoadProfile();
            return profile;
        }

        private void ResetAllPartyHonors()
        {
            profiles.ResetAllHonors();
            partyHonors?.ResetAll();
        }

        private Texture2D GetAvatarTexture(int targetSlot, PartyProfile targetProfile)
        {
            if (targetProfile == null || !targetProfile.CustomAvatar)
                return null;
            if (customAvatarCache.TryGetValue(targetSlot, out Texture2D cached) && cached != null)
                return cached;
            Texture2D loaded = CasinoAvatarImage.LoadMaskedAvatar(profiles.AvatarPathFor(targetSlot));
            if (loaded != null)
                customAvatarCache[targetSlot] = loaded;
            return loaded;
        }

        private void ReplaceAvatarTextureCache(int targetSlot, Texture2D next)
        {
            if (customAvatarCache.TryGetValue(targetSlot, out Texture2D previous) && previous != null && previous != next)
                CasinoAvatarImage.DestroyTexture(previous);
            if (next != null)
                customAvatarCache[targetSlot] = next;
            else
                customAvatarCache.Remove(targetSlot);
        }

        private bool SetDefaultProfileSlotFromSettings(int selected)
        {
            selected = Math.Clamp(selected, 1, 4);
            if (pendingRecords.Count > 0)
                return false;
            controller.SetDefaultProfileSlot(selected);
            if (slot != selected)
            {
                slot = selected;
                profile = null;
                partyHonors = null;
                LoadProfile();
            }
            identityBridge.NotifyChanged();
            return true;
        }

        private bool SetPublicStatsFromSettings(bool isPublic)
        {
            if (pendingRecords.Count > 0 || !LoadProfile())
                return false;
            if (profile.PublicStats == isPublic)
                return true;
            PartyProfile updated = profile.Copy();
            updated.PublicStats = isPublic;
            try
            {
                profiles.Save(slot, updated);
                profile = updated;
                identityBridge.NotifyChanged();
                return true;
            }
            catch (Exception error) when (IsSaveError(error))
            {
                return false;
            }
        }

        private void Resize(GeometryChangedEvent evt)
        {
            menuRoot.EnableInClassList("party-compact", evt.newRect.width < 1000);
            menuRoot.EnableInClassList("party-phone", evt.newRect.width < 575);
        }

        private void ShowMenu()
        {
            controller.SetSoloPresentation(false);
            if (controller.ActivePage != CasinoPage.Lobby)
                controller.Navigate(CasinoPage.Lobby);
            ShowShell("main-menu");
            var menu = Box("party-menu");
            var artwork = Resources.Load<Texture2D>("Art/Lobby");
            if (artwork != null)
            {
                var photo = Box("party-menu-photo");
                photo.style.backgroundImage = new StyleBackground(artwork);
                menu.Add(photo);
            }

            // Main menu top-right JinCan balance capsule
            var topBar = Box("party-menu-topbar");
            var jincanCapsule = Box("wallet currency-capsule currency-jincan");
            jincanCapsule.name = "main-jincan-capsule";
            jincanCapsule.Add(Label("✦", "wallet-icon currency-jincan-icon"));
            var jincanBody = Box("wallet-body");
            jincanBody.Add(Label("金灿", "wallet-caption"));
            mainMenuJincanLabel = Label(controller.JincanBalance.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture),
                "wallet-amount currency-jincan-amount");
            mainMenuJincanLabel.name = "main-jincan-balance";
            jincanBody.Add(mainMenuJincanLabel);
            jincanCapsule.Add(jincanBody);
            var jincanPlus = Button("+", () =>
            {
                controller.SelectStoreTab(StoreTab.Recharge);
                OpenPublicPage(CasinoPage.Store, "雅局商店", "返回主菜单", ShowMenu);
            }, "main-jincan-plus");
            jincanPlus.AddToClassList("currency-plus-btn");
            jincanPlus.AddToClassList("currency-plus-jincan");
            jincanPlus.tooltip = "前往商店充值金灿";
            jincanCapsule.Add(jincanPlus);
            topBar.Add(jincanCapsule);
            menu.Add(topBar);

            var face = Box("party-menu-face");
            face.Add(Label("MACAU TABLE CLUB", "party-kicker"));
            face.Add(Label("澳门雅局", "party-brand"));
            var play = Box("party-menu-play");
            play.Add(Button("单人畅玩", () => OpenSolo(CasinoPage.Lobby), "main-solo", primary: true));
            play.Add(Button("多人联机", OpenLobby, "main-multiplayer"));
            face.Add(play);
            var utilities = Box("party-menu-utilities party-row");
            utilities.Add(Button("收藏室", () => OpenPublicPage(CasinoPage.Collection, "收藏室", "返回主菜单", ShowMenu), "main-collection"));
            utilities.Add(Button("商店", () =>
            {
                controller.SelectStoreTab(StoreTab.Recharge);
                OpenPublicPage(CasinoPage.Store, "雅局商店", "返回主菜单", ShowMenu);
            }, "main-store"));
            utilities.Add(Button("个人名片", () => OpenProfile("返回主菜单", ShowMenu), "main-profile"));
            utilities.Add(Button("成就馆", () => OpenPublicPage(CasinoPage.Achievements, "成就馆", "返回主菜单", ShowMenu), "main-achievements"));
            utilities.Add(Button("设置", () => OpenPublicPage(CasinoPage.Settings, "设置", "返回主菜单", ShowMenu), "main-settings"));
            utilities.Add(Button("退出游戏", Exit, "main-quit"));
            face.Add(utilities);
            face.Add(Label("v" + CasinoController.Version, "party-muted party-menu-version"));
            menu.Add(face);
            menuRoot.Add(menu);
        }

        private void RefreshMenuJincan()
        {
            if (mainMenuJincanLabel != null)
                mainMenuJincanLabel.text = controller.JincanBalance.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        }

        internal void OpenPublicPage(CasinoPage page, string title, string backText, Action onBack)
        {
            controller.SetSoloPresentation(false);
            menuRoot.style.display = DisplayStyle.None;
            soloRoot.style.display = DisplayStyle.Flex;
            soloRoot.name = "public-" + page.ToString().ToLowerInvariant();
            solo.SetPublicMode(true, title, backText, onBack);
            controller.Navigate(page);
            solo.Render();
        }

        private void OpenSolo(CasinoPage page)
        {
            controller.SetSoloPresentation(true);
            menuRoot.style.display = DisplayStyle.None;
            soloRoot.style.display = DisplayStyle.Flex;
            soloRoot.name = "single-player";
            solo.SetPublicMode(false, null, null, null);
            controller.Navigate(page);
            solo.Render();
            if (page == CasinoPage.Lobby)
                Debug.Log($"Casino {CasinoController.Version} floor ready: {controller.Floor.Tables.Count} tables, {controller.Floor.Patrons.Count} guests.");
        }

        private void ShowShell(string name)
        {
            soloRoot.style.display = DisplayStyle.None;
            menuRoot.style.display = DisplayStyle.Flex;
            menuRoot.name = name;
            menuRoot.Clear();
        }

        private void ShowPage(string name, string title, string backText, Action back)
        {
            ShowShell(name);
            var scroll = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("party-scroll");
            content = Box("party-page");
            scroll.Add(content);
            menuRoot.Add(scroll);
            var header = Box("party-page-header");
            pageTitleLabel = Label(title, "party-page-title");
            header.Add(pageTitleLabel);
            header.Add(Button(backText, back, "party-back"));
            content.Add(header);
            status = Label(string.Empty, "party-message");
            status.style.display = DisplayStyle.None;
            content.Add(status);
        }

        private void SetStatus(string message)
        {
            if (status == null)
                return;
            status.text = message ?? string.Empty;
            status.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private bool LoadProfile()
        {
            if (profile != null)
                return true;
            try
            {
                profile = profiles.Load(slot);
                return true;
            }
            catch (Exception error) when (IsSaveError(error))
            {
                SetStatus("无法读取联机档案 · " + error.Message);
                return false;
            }
        }

        private static bool IsSaveError(Exception error) =>
            error is IOException || error is UnauthorizedAccessException || error is SerializationException;

        private AchievementTracker PartyHonors => partyHonors ??= profiles.Honors(slot);

        private void OpenLobby()
        {
            OpenLobby(null);
        }

        private void OpenLobby(string notice)
        {
            StopNetwork();
            controller.SetSoloPresentation(false);
            Application.runInBackground = true;
            ShowPage("lan-lobby", "局域网大厅", "返回主菜单", () => { StopNetwork(); ShowMenu(); });
            SetStatus(notice);
            bool available = LoadProfile();
            if (available)
            {
                try { discovery = new LanDiscovery(advertise: false); }
                catch (Exception error) when (error is SocketException || error is NotSupportedException)
                {
                    discoveryNotice = "自动搜索不可用，可以使用 IP:端口直连。";
                }
            }

            var bar = Box("party-panel party-row party-lan-actions");
            var identity = Box("party-row party-lan-identity");
            if (available)
            {
                identity.Add(Avatar(profile));
                identity.Add(Label(profile.Nickname, "party-name"));
            }
            bar.Add(identity);
            Button create = Button("创建德州房间", CreateRoom, "lan-host", primary: true);
            create.SetEnabled(available);
            bar.Add(create);
            content.Add(bar);

            var manual = Box("party-panel party-row party-lan-actions");
            var field = new TextField("手动直连") { name = "lan-endpoint", value = endpoint, maxLength = 32 };
            Classes(field, "party-field party-endpoint");
            field.RegisterValueChangedCallback(evt => endpoint = evt.newValue);
            manual.Add(field);
            Button connect = Button("加入房间", () =>
            {
                if (LanDiscovery.TryEndpoint(endpoint, out string address, out int port))
                    Connect(address, port);
                else
                    SetStatus("请输入 IPv4 地址和端口，例如 127.0.0.1:27777。");
            }, "lan-join");
            connect.SetEnabled(available);
            manual.Add(connect);
            content.Add(manual);
            content.Add(Label("附近的德州扑克房间", "party-section-title"));
            roomList = Box("party-room-list");
            content.Add(roomList);
            RefreshRooms();
        }

        private void RefreshRooms()
        {
            roomList.Clear();
            IReadOnlyList<LanDiscovery.Room> rooms = discovery?.Rooms;
            if (rooms == null || rooms.Count == 0)
            {
                roomList.Add(Label(discoveryNotice ?? "正在搜索同网段内的房间…", "party-empty"));
                return;
            }
            foreach (LanDiscovery.Room room in rooms)
            {
                LanRoomSummary summary = room.Summary;
                var row = Box("party-panel party-row party-list-item");
                row.Add(Avatar(summary.Avatar, summary.Frame));
                var description = Box("party-room-description");
                description.Add(Label(summary.Name + "的房间", "party-name"));
                description.Add(Label(SettingsLine(summary.Settings), "party-muted party-wrap"));
                row.Add(description);
                string state = summary.Phase switch
                {
                    PartyPhase.Waiting => "等待准备",
                    PartyPhase.Finished => "已结束",
                    _ => "牌局中"
                };
                row.Add(Label(summary.Players + "/8 · " + state, "party-muted"));
                Button join = Button("加入", () => Connect(room.Address, summary.Port), "lan-discovered-" + summary.Id);
                join.SetEnabled(summary.Phase == PartyPhase.Waiting
                    ? summary.Players < HoldemPartyServer.MaxPlayers
                    : summary.Spectators < HoldemPartyServer.MaxMembers - HoldemPartyServer.MaxPlayers);
                row.Add(join);
                roomList.Add(row);
            }
        }

        private void CreateRoom()
        {
            discovery?.Dispose();
            discovery = null;
            LanSocketTransport transport = new LanSocketTransport();
            var server = new HoldemPartyServer(hostOwnsCosmetic: controller.OwnsCosmetic);
            try
            {
                try { host = new PartyHost(transport, LanSocketTransport.DefaultPort, server); }
                catch (SocketException error) when (error.SocketErrorCode == SocketError.AddressAlreadyInUse ||
                    error.SocketErrorCode == SocketError.AccessDenied)
                {
                    transport.Dispose();
                    transport = new LanSocketTransport();
                    host = new PartyHost(transport, 0, server);
                }

                try
                {
                    beacon = new LanDiscovery(advertise: true);
                    localAddress = LanDiscovery.LocalAddresses();
                }
                catch (Exception error) when (error is SocketException || error is NotSupportedException ||
                    error is System.Net.NetworkInformation.NetworkInformationException)
                {
                    discoveryNotice = "无法广播房间，请使用手动直连。";
                }
                Connect("127.0.0.1", host.Port);
            }
            catch (SocketException error)
            {
                transport.Dispose();
                OpenLobby("无法创建房间 · " + error.Message);
            }
        }

        private void Connect(string address, int port)
        {
            discovery?.Dispose();
            discovery = null;
            roomList = null;
            controller.SetSoloPresentation(false);
            ClearRemoteAvatarCache();
            mutedEffectPlayers.Clear();
            ResetChatState();

            var equipped = new Dictionary<CosmeticCategory, string>
            {
                [CosmeticCategory.CardBack] = controller.EquippedCosmetic(CosmeticCategory.CardBack),
                [CosmeticCategory.TableTheme] = controller.EquippedCosmetic(CosmeticCategory.TableTheme),
                [CosmeticCategory.AvatarFrame] = controller.EquippedCosmetic(CosmeticCategory.AvatarFrame),
                [CosmeticCategory.PartyEffect] = controller.EquippedCosmetic(CosmeticCategory.PartyEffect)
            };
            byte[] avatarPng = profile.CustomAvatar
                ? CasinoAvatarImage.LoadNetworkAvatarPng(profiles.AvatarPathFor(slot))
                : null;

            connectedEndpoint = (address, port);
            string token = lastReconnect.Address == address && lastReconnect.Port == port &&
                lastReconnect.PlayerId == profile.PlayerId ? lastReconnect.Token : null;
            client = new PartyClient(new LanSocketTransport(), profile, host?.OwnerKey, equipped, avatarPng, token);
            client.Result += SaveRecord;
            client.Honor += PartyHonors.RecordPartyHonor;
            client.Social += EnqueueSocial;
            client.Chat += OnPartyChat;
            client.AvatarReceived += OnPartyAvatarReceived;
            nextSocialAt = 0;
            nextChatAt = 0;
            Application.runInBackground = true;
            BuildConnecting(address, port);
            client.Connect(address, port, now);
        }

        private void BuildConnecting(string address, int port)
        {
            ShowPage("lan-connecting", "正在连接", "取消", OpenLobby);
            SetStatus(address + ":" + port);
        }

        internal void Tick(double time)
        {
            now = time;
            if (pendingRecords.Count > 0 && now >= nextRecordRetry)
                SavePendingRecords();
            if (pendingSoloRecords.Count > 0 && now >= nextSoloRecordRetry)
                SavePendingSoloRecords();

            if (discovery != null && discovery.Poll(now) && roomList != null)
                RefreshRooms();

            if (client == null)
                return;

            host?.Pump(now);
            if (host != null)
                beacon?.Advertise(host.Summary, now);
            bool changed = client.Pump(now);
            if (client.Closed || host?.Error != null)
            {
                OpenLobby(host?.Error ?? client.Error);
                return;
            }

            if (changed)
            {
                if (client.Snapshot != null && displayed != client.Snapshot)
                {
                    bool first = displayed == null;
                    RenderRoom(client.Snapshot);
                    lastReconnect = (connectedEndpoint.Address, connectedEndpoint.Port, profile.PlayerId, client.Snapshot.ReconnectToken);
                    if (first)
                        foreach (PartyChatEvent chat in client.Snapshot.ChatHistory)
                            OnPartyChat(chat);
                    foreach (string hash in remoteAvatarCache.Keys.Where(hash => !client.HasAvatarSeat(hash)).ToArray())
                    {
                        CasinoAvatarImage.DestroyTexture(remoteAvatarCache[hash]);
                        remoteAvatarCache.Remove(hash);
                    }
                }
                SetStatus(recordError ?? client.Error);
            }
            UpdateClock();
            UpdatePartyEffects(launchSmokeFocused ?? Application.isFocused);
        }

        private void SaveRecord(PartyHandRecord record)
        {
            pendingRecords.Enqueue(record);
            SavePendingRecords();
        }

        private void SyncLanCosmetics()
        {
            PartySnapshot state = client?.Snapshot;
            if (state == null)
                return;
            var cosmetics = new PartyCosmetics
            {
                CardBackId = controller.EquippedCosmetic(CosmeticCategory.CardBack),
                TableThemeId = controller.EquippedCosmetic(CosmeticCategory.TableTheme),
                AvatarFrameId = controller.EquippedCosmetic(CosmeticCategory.AvatarFrame),
                PartyEffectId = controller.EquippedCosmetic(CosmeticCategory.PartyEffect)
            };
            PartyCard current = state.Seats[state.Me].Profile;
            if (cosmetics.CardBackId != current.CardBackId || cosmetics.TableThemeId != current.TableThemeId ||
                cosmetics.AvatarFrameId != current.AvatarFrameId || cosmetics.PartyEffectId != current.PartyEffectId)
                client.UpdateCosmetics(cosmetics);
        }

        private void RecordSoloRound(RoundResult round)
        {
            pendingSoloRecords.Enqueue((slot, round));
            if (now >= nextSoloRecordRetry)
                SavePendingSoloRecords();
        }

        private void SavePendingSoloRecords()
        {
            try
            {
                while (pendingSoloRecords.Count > 0)
                {
                    (int target, RoundResult round) = pendingSoloRecords.Peek();
                    PartyProfile saved = target == slot ? profile ??= profiles.Load(target) : profiles.Load(target);
                    profiles.RecordSolo(target, saved, round);
                    pendingSoloRecords.Dequeue();
                }
            }
            catch (Exception error) when (IsSaveError(error))
            {
                Debug.LogWarning("单机生涯保存失败 · " + error.Message);
                nextSoloRecordRetry = now + 3;
            }
        }

        private void SavePendingRecords()
        {
            try
            {
                while (pendingRecords.Count > 0)
                {
                    profiles.Record(slot, profile, pendingRecords.Peek());
                    pendingRecords.Dequeue();
                }
                recordError = null;
            }
            catch (Exception error) when (IsSaveError(error))
            {
                recordError = "战绩保存失败，正在重试 · " + error.Message;
                nextRecordRetry = now + 3;
            }
        }

        private void StopNetwork()
        {
            if (client != null)
                controller.Audio.StopEffects();
            client?.Dispose();
            host?.Dispose();
            beacon?.Dispose();
            discovery?.Dispose();
            client = null;
            host = null;
            beacon = null;
            discovery = null;
            discoveryNotice = null;
            localAddress = null;
            roomList = null;
            pendingSocial.Clear();
            mutedEffectPlayers.Clear();
            ClearRemoteAvatarCache();
            ResetChatState();
            ResetRoom();
            Application.runInBackground = backgroundByDefault;
        }

        private static void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void Dispose()
        {
            SavePendingSoloRecords();
            StopNetwork();
            controller.AccountChanged -= RefreshMenuJincan;
            controller.AccountChanged -= SyncLanCosmetics;
            controller.SoloRoundRecorded -= RecordSoloRound;
            controller.ExternalHonorsReset = null;
            solo.Dispose();
            foreach (Texture2D texture in customAvatarCache.Values)
                CasinoAvatarImage.DestroyTexture(texture);
            customAvatarCache.Clear();
            ClearRemoteAvatarCache();
            menuRoot.UnregisterCallback<GeometryChangedEvent>(Resize);
            menuRoot.UnregisterCallback<KeyDownEvent>(OnMenuKeyDown);
            root.Clear();
        }

        private static VisualElement Box(string classes)
        {
            var element = new VisualElement();
            Classes(element, classes);
            return element;
        }

        private static Label Label(string text, string classes)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            Classes(label, classes);
            return label;
        }

        private static Button Button(string text, Action press, string name = null, bool primary = false)
        {
            var button = new Button(press) { text = text, name = name };
            button.AddToClassList("party-button");
            if (primary)
                button.AddToClassList("party-primary");
            return button;
        }

        private static void Classes(VisualElement element, string classes)
        {
            foreach (string item in classes.Split(' '))
                element.AddToClassList(item);
        }

        private CasinoAvatar Avatar(PartyProfile target) =>
            new CasinoAvatar(target.Avatar, target.Frame,
                ReferenceEquals(target, profile) ? GetAvatarTexture(slot, target) : null,
                followGlobalFrame: ReferenceEquals(target, profile));

        private CasinoAvatar Avatar(PartyCard card)
        {
            bool isSelf = profile != null && !string.IsNullOrEmpty(card.PlayerId) && card.PlayerId == profile.PlayerId;
            Texture2D custom = isSelf ? GetAvatarTexture(slot, profile) : GetRemoteAvatarTexture(card.AvatarHash);
            string frameOverride = isSelf ? null : card.AvatarFrameId;
            var avatar = new CasinoAvatar(card.Avatar, card.Frame, custom,
                cosmeticFrameOverride: frameOverride,
                followGlobalFrame: isSelf);
            if (!isSelf && !string.IsNullOrEmpty(card.AvatarHash))
                avatar.userData = card.AvatarHash;
            return avatar;
        }

        private Texture2D GetRemoteAvatarTexture(string avatarHash)
        {
            if (string.IsNullOrEmpty(avatarHash))
                return null;
            if (remoteAvatarCache.TryGetValue(avatarHash, out Texture2D cached))
                return cached;
            if (client != null && client.TryGetAvatar(avatarHash, out byte[] png))
            {
                Texture2D decoded = CasinoAvatarImage.LoadMaskedAvatarFromBytes(png);
                remoteAvatarCache[avatarHash] = decoded;
                return decoded;
            }
            return null;
        }

        private void OnPartyAvatarReceived(string avatarHash, byte[] png)
        {
            if (string.IsNullOrEmpty(avatarHash))
                return;
            Texture2D decoded = CasinoAvatarImage.LoadMaskedAvatarFromBytes(png);
            if (remoteAvatarCache.TryGetValue(avatarHash, out Texture2D previous) && previous != null && previous != decoded)
                CasinoAvatarImage.DestroyTexture(previous);
            remoteAvatarCache[avatarHash] = decoded;

            if (decoded == null)
                return;
            foreach (CasinoAvatar widget in menuRoot.Query<CasinoAvatar>().ToList())
            {
                if (widget.userData is string hash && hash == avatarHash)
                    widget.SetCustomTexture(decoded);
            }
            if (inspectedSeat >= 0)
                RefreshDetails();
        }

        private void ClearRemoteAvatarCache()
        {
            foreach (Texture2D texture in remoteAvatarCache.Values)
                CasinoAvatarImage.DestroyTexture(texture);
            remoteAvatarCache.Clear();
        }

        private static CasinoAvatar Avatar(int emblem, int frame) => new CasinoAvatar(emblem, frame, followGlobalFrame: false);

        private static string NextHandLabel(int seconds) => seconds switch
        {
            0 => "手动下一手",
            8 => "8 秒下一手",
            _ => "5 秒下一手"
        };

        private static string SettingsLine(PartySettings settings) =>
            $"每人 {settings.StartingChips:N0} · {settings.Hands} 手 · 盲注 {settings.SmallBlind:N0}/{settings.BigBlind:N0} · " +
            (settings.BlindInterval == 0 ? "固定盲注" : $"每 {settings.BlindInterval} 手涨盲") +
            " · " + NextHandLabel(settings.NextHandSeconds);

        private static string Signed(long value) => value > 0 ? "+" + value.ToString("N0") : value.ToString("N0");

        private static string CardsText(int[] cards)
        {
            if (cards == null || cards.Length == 0)
                return "—";
            return string.Join("  ", cards.Select(code =>
            {
                Card card = HoldemPartyServer.Unpack(code);
                return card.RankText + card.SuitSymbol;
            }));
        }
    }
}
