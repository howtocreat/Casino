using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed partial class CasinoMenu
    {
        private readonly VisualElement overlayRoot = new VisualElement { name = "GlobalOverlayRoot" };
        private readonly VisualElement dropdownLayer = new VisualElement { name = "GlobalDropdownLayer", pickingMode = PickingMode.Ignore };
        private readonly Dictionary<GlobalPage, Button> overlayTabs = new Dictionary<GlobalPage, Button>();
        private CasinoTopBar menuTopBar;
        private CasinoView overlayView;
        private ScrollView overlayScroll;
        private VisualElement overlayPageHost;
        private VisualElement profileContent;
        private Label profileStatus;
        private Button overlayClose;
        private Button turnReminder;
        private VisualElement leaveConfirmation;
        private VisualElement profileDraftConfirmation;
        private VisualElement overlayReturnFocus;
        private VisualElement keyboardRoot;
        private GlobalPage? overlayPage;
        private Label loungeCareer;
        private Texture2D loungeScrim;

        private void MountGlobalOverlay()
        {
            Classes(overlayRoot, "casino party-shell global-overlay");
            overlayRoot.style.display = DisplayStyle.None;
            var panel = Box("global-overlay-panel");
            var header = Box("global-overlay-header");
            var tabs = Box("global-overlay-tabs");
            foreach (var item in CasinoTopBar.Pages)
            {
                var tab = Button(item.Label, () => OpenGlobalPage(item.Page), "overlay-tab-" + item.Name);
                tab.AddToClassList("global-overlay-tab");
                overlayTabs.Add(item.Page, tab);
                tabs.Add(tab);
            }
            header.Add(tabs);
            overlayClose = Button("✕ 关闭 (Esc)", CloseGlobalOverlay, "global-overlay-close");
            overlayClose.AddToClassList("global-overlay-close");
            header.Add(overlayClose);
            panel.Add(header);

            turnReminder = Button(string.Empty, CloseGlobalOverlay, "global-overlay-turn");
            turnReminder.AddToClassList("global-overlay-turn");
            turnReminder.style.display = DisplayStyle.None;
            panel.Add(turnReminder);

            overlayScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden
            };
            overlayScroll.AddToClassList("global-overlay-scroll");
            overlayPageHost = Box("global-overlay-page");
            overlayScroll.Add(overlayPageHost);
            panel.Add(overlayScroll);
            overlayRoot.Add(panel);
            root.Add(overlayRoot);
            Classes(dropdownLayer, "casino global-dropdown-layer");
            root.Add(dropdownLayer);
            overlayView = new CasinoView(overlayPageHost, controller, null, () => PartyHonors, identityBridge,
                OpenGlobalPage, OpenStoreOverlay, embedded: true, renderLobbyArt: false);

            overlayRoot.RegisterCallback<PointerDownEvent>(OnOverlayBackdrop);
            root.RegisterCallback<FocusInEvent>(KeepModalFocus);
            root.RegisterCallback<AttachToPanelEvent>(OnShellAttached);
            root.RegisterCallback<DetachFromPanelEvent>(OnShellDetached);
            BindKeyboard(root.panel);
        }

        private void OnShellAttached(AttachToPanelEvent evt)
        {
            if (evt.target == root)
                BindKeyboard(evt.destinationPanel);
        }

        private void OnShellDetached(DetachFromPanelEvent evt)
        {
            if (evt.target == root)
                BindKeyboard(null);
        }

        private void BindKeyboard(IPanel panel)
        {
            keyboardRoot?.UnregisterCallback<KeyDownEvent>(OnShellKeyDown, TrickleDown.TrickleDown);
            keyboardRoot = panel?.visualTree;
            keyboardRoot?.RegisterCallback<KeyDownEvent>(OnShellKeyDown, TrickleDown.TrickleDown);
        }

        private void OnOverlayBackdrop(PointerDownEvent evt)
        {
            if (evt.target == overlayRoot)
                CloseGlobalOverlay();
        }

        private void KeepModalFocus(FocusInEvent evt)
        {
            if (!(evt.target is VisualElement focused))
                return;
            if (profileDraftConfirmation != null && !profileDraftConfirmation.Contains(focused))
            {
                profileDraftConfirmation.Q<Button>("profile-draft-cancel")?.Focus();
                return;
            }
            if (leaveConfirmation != null)
            {
                if (focused != leaveConfirmation && !leaveConfirmation.Contains(focused))
                    leaveConfirmation.Q<Button>("party-cancel-leave")?.Focus();
                return;
            }
            if (overlayPage.HasValue && overlayView.KeepStoreDialogFocus(focused))
                return;
            if (overlayPage.HasValue && focused != overlayRoot && !overlayRoot.Contains(focused))
            {
                if (IsAllowedOverlayChromeFocus(focused))
                    return;
                overlayClose.Focus();
            }
        }

        private bool IsAllowedOverlayChromeFocus(VisualElement focused) =>
            dropdownLayer.Contains(focused) ||
            (menuTopBar?.Element != null && menuTopBar.Element.Contains(focused)) ||
            (solo?.TopBarElement != null && solo.TopBarElement.Contains(focused));

        private bool InterceptSoloTopBarNavigate(CasinoPage page)
        {
            if (!overlayPage.HasValue)
                return false;
            if (ConfirmProfileDraft(() =>
                {
                    HideGlobalOverlay();
                    solo.NavigateSoloPageDirect(page);
                }))
                return true;
            HideGlobalOverlay();
            solo.NavigateSoloPageDirect(page);
            return true;
        }

        private void OpenStoreOverlay(StoreTab tab, string feedback = null)
        {
            controller.SelectStoreTab(tab, feedback);
            OpenGlobalPage(GlobalPage.Shop);
            overlayScroll.scrollOffset = Vector2.zero;
        }

        private void OpenGlobalPage(GlobalPage page)
        {
            if (overlayPage == page)
                return;
            if (ConfirmProfileDraft(() => ShowGlobalPage(page)))
                return;
            ShowGlobalPage(page);
        }

        private void ShowGlobalPage(GlobalPage page)
        {
            if (!overlayPage.HasValue)
            {
                menuTopBar.DismissDropdown(focusAvatar: false);
                solo.DismissAvatarDropdown();
                solo.CloseExchangeModal();
                overlayReturnFocus = root.panel?.focusController?.focusedElement as VisualElement;
                overlayRoot.style.display = DisplayStyle.Flex;
                dropdownLayer.BringToFront();
            }

            ReleaseOverlayPage();
            overlayPage = page;
            foreach (var item in overlayTabs)
                item.Value.EnableInClassList("global-overlay-selected", item.Key == page);

            if (page == GlobalPage.Profile)
                BuildProfilePage();
            else
            {
                controller.StoreOverlayVisible = page == GlobalPage.Shop;
                overlayView.SetEmbeddedPage(CasinoView.ToCasinoPage(page));
            }

            overlayScroll.scrollOffset = Vector2.zero;
            UpdateOverlayTurn();
            overlayTabs[page].Focus();
        }

        private void ReleaseOverlayPage()
        {
            if (controller.StoreOverlayVisible)
            {
                controller.CancelCheckout();
                controller.StoreOverlayVisible = false;
            }
            overlayView.SetEmbeddedPage(null);
            ReleaseProfilePage();
        }

        private void CloseGlobalOverlay()
        {
            if (!ConfirmProfileDraft(HideGlobalOverlay))
                HideGlobalOverlay();
        }

        private void HideGlobalOverlay()
        {
            DismissProfileDraftConfirmation();
            if (!overlayPage.HasValue)
                return;
            overlayPage = null;
            ReleaseOverlayPage();
            overlayRoot.style.display = DisplayStyle.None;
            turnReminder.style.display = DisplayStyle.None;
            if (overlayReturnFocus?.panel != null && overlayReturnFocus.panel == root.panel)
                overlayReturnFocus.Focus();
            overlayReturnFocus = null;
        }

        private bool ConfirmProfileDraft(Action proceed)
        {
            if (profileHasDraft?.Invoke() != true)
                return false;
            if (profileDraftConfirmation != null)
                return true;
            profileDraftConfirmation = Box("casino global-overlay shell-confirmation");
            var panel = Box("shell-confirmation-panel");
            panel.Add(Label("昵称或称号还没保存，想先保存这次修改吗？", "shell-confirmation-message"));
            var actions = Box("shell-confirmation-actions phase-actions");
            var cancel = Button("继续编辑", () =>
            {
                DismissProfileDraftConfirmation();
                profileContent?.Q<TextField>("profile-nickname")?.Focus();
            }, "profile-draft-cancel");
            actions.Add(cancel);
            actions.Add(Button("放弃修改", () =>
            {
                DismissProfileDraftConfirmation();
                proceed();
            }, "profile-draft-discard"));
            actions.Add(Button("保存并继续", () =>
            {
                DismissProfileDraftConfirmation();
                if (saveProfileDraft?.Invoke() == true)
                    proceed();
                else
                    profileContent?.Q<TextField>("profile-nickname")?.Focus();
            }, "profile-draft-save", primary: true));
            panel.Add(actions);
            profileDraftConfirmation.Add(panel);
            root.Add(profileDraftConfirmation);
            cancel.Focus();
            return true;
        }

        private bool DismissProfileDraftConfirmation()
        {
            if (profileDraftConfirmation == null)
                return false;
            profileDraftConfirmation.RemoveFromHierarchy();
            profileDraftConfirmation = null;
            return true;
        }

        private void UpdateOverlayTurn()
        {
            PartySnapshot snapshot = client?.Snapshot;
            bool isMyTurn = overlayPage.HasValue && snapshot?.Phase == PartyPhase.Playing &&
                snapshot.Turn >= 0 && snapshot.Turn == snapshot.Me;
            DisplayStyle visibility = isMyTurn ? DisplayStyle.Flex : DisplayStyle.None;
            if (turnReminder.style.display.value != visibility)
                turnReminder.style.display = visibility;
            if (!isMyTurn)
                return;

            string time = snapshot.SecondsLeft < 0 ? "不限时" : $"剩余 {TurnSecondsRemaining(snapshot)}s";
            string message = $"轮到你行动 · {time} · 点击立即返回牌桌";
            if (turnReminder.text != message)
                turnReminder.text = message;
        }

        private int TurnSecondsRemaining(PartySnapshot state) =>
            (int)Math.Ceiling(Math.Clamp(state.SecondsLeft - (now - client.SnapshotAt), 0, state.Settings.TurnSeconds));

        internal static bool IsTextInputFocused(VisualElement root)
        {
            for (var element = root.panel?.focusController?.focusedElement as VisualElement;
                element != null; element = element.parent)
            {
                // Buttons derive from TextElement too, but submit actions instead of editing text.
                if (element is TextField || element is TextElement && !(element is Button))
                    return true;
                for (Type type = element.GetType(); type != null; type = type.BaseType)
                    if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(TextInputBaseField<>))
                        return true;
            }
            return false;
        }

        private void OnShellKeyDown(KeyDownEvent evt)
        {
            if (IsTextInputFocused(root))
            {
                if (evt.keyCode == KeyCode.Escape && root.panel?.focusController?.focusedElement is VisualElement input)
                {
                    input.Blur();
                    evt.StopImmediatePropagation();
                }
                return;
            }

            if (evt.altKey && !evt.ctrlKey && !evt.commandKey && !evt.shiftKey &&
                (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter))
            {
                controller.SetFullscreen(!controller.Fullscreen);
                evt.StopImmediatePropagation();
                return;
            }
            if (evt.keyCode == KeyCode.Escape && DismissTopLayer())
            {
                evt.StopImmediatePropagation();
                return;
            }

            if (overlayPage.HasValue || leaveConfirmation != null || evt.ctrlKey || evt.altKey || evt.commandKey || evt.shiftKey)
                return;
            if (soloRoot.style.display.value == DisplayStyle.Flex)
            {
                if (solo.TryTableShortcut(evt.keyCode))
                {
                    evt.StopImmediatePropagation();
                    root.panel?.focusController?.IgnoreEvent(evt);
                }
                return;
            }
            if (client == null || displayed == null)
                return;
            if (evt.keyCode == KeyCode.T && chatDrawerWrap != null)
            {
                SetChatDrawerOpen(!chatDrawerOpen);
                evt.StopImmediatePropagation();
            }
            else if (inspectedSeat < 0 && !replayOpen && HandlePartyShortcut(evt.keyCode))
            {
                evt.StopImmediatePropagation();
                root.panel?.focusController?.IgnoreEvent(evt);
            }
        }

        private bool DismissTopLayer()
        {
            if (DismissProfileDraftConfirmation())
            {
                profileContent?.Q<TextField>("profile-nickname")?.Focus();
                return true;
            }
            if (leaveConfirmation != null)
            {
                CloseLeaveConfirmation();
                return true;
            }
            bool inSolo = soloRoot.style.display.value == DisplayStyle.Flex;
            if (inSolo && solo.IsExchangeModalOpen)
            {
                solo.CloseExchangeModal();
                return true;
            }
            if (inSolo && solo.DismissAvatarDropdown())
                return true;
            if (!inSolo && menuTopBar.DismissDropdown())
                return true;
            if (overlayPage.HasValue)
            {
                if (!overlayView.DismissConfirmation())
                    CloseGlobalOverlay();
                return true;
            }
            if (inSolo)
                return solo.DismissConfirmation();
            if (CloseDetails())
                return true;
            if (chatDrawerOpen)
            {
                SetChatDrawerOpen(false);
                return true;
            }
            return false;
        }

        private void ShowLeaveConfirmation(string message)
        {
            if (leaveConfirmation != null)
                return;
            leaveConfirmation = Box("casino global-overlay shell-confirmation");
            var panel = Box("shell-confirmation-panel");
            panel.Add(Label(message, "shell-confirmation-message"));
            var actions = Box("shell-confirmation-actions");
            var cancel = Button("继续游戏", CloseLeaveConfirmation, "party-cancel-leave");
            cancel.AddToClassList("shell-outline-button");
            actions.Add(cancel);
            var confirm = Button(host == null ? "确认离开" : "确认关闭", ReturnFromLan, "party-confirm-leave");
            confirm.AddToClassList("shell-gold-button");
            actions.Add(confirm);
            panel.Add(actions);
            leaveConfirmation.Add(panel);
            root.Add(leaveConfirmation);
            cancel.Focus();
        }

        private void CloseLeaveConfirmation()
        {
            if (leaveConfirmation == null)
                return;
            leaveConfirmation.RemoveFromHierarchy();
            leaveConfirmation = null;
            menuTopBar.FocusAvatar();
        }

        private void ReturnFromLan()
        {
            CloseLeaveConfirmation();
            StopNetwork();
            ShowMenu();
        }

        private void ExitFromMenuTopBar()
        {
            void Proceed()
            {
                HideGlobalOverlay();
                if (menuRoot.name == "main-menu")
                    Exit();
                else
                    ConfirmLeave();
            }
            if (!ConfirmProfileDraft(Proceed))
                Proceed();
        }

        private void RefreshShellWallets()
        {
            menuTopBar.RefreshBalances();
            RefreshLoungeStatus();
        }

        private void RefreshShellIdentity()
        {
            menuTopBar.RefreshIdentity();
            RefreshLoungeStatus();
        }

        private void RefreshLoungeStatus()
        {
            if (loungeCareer == null)
                return;
            PartyProfile current = EnsureActiveProfile();
            string name = current?.Nickname ?? "雅局玩家";
            long lanHands = current?.Career?.Hands ?? 0;
            loungeCareer.text = $"档案 {slot} · {name} · ◈ {controller.Balance:#,0.##} QM · 联机 {lanHands:N0} 手";
            loungeCareer.tooltip = loungeCareer.text;
        }

        private void BuildLounge()
        {
            var lounge = Box("lounge");
            lounge.EnableInClassList("shell-compact-motion", controller.CompactAnimations);

            Texture2D lobbyArt = Resources.Load<Texture2D>("Art/Lobby");
            if (lobbyArt != null)
            {
                var photo = new Image { image = lobbyArt, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                photo.AddToClassList("lounge-photo");
                lounge.Add(photo);

                loungeScrim ??= LoungeAtmosphere.CreateScrimTexture();
                var scrim = new Image { image = loungeScrim, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                scrim.AddToClassList("lounge-scrim");
                lounge.Add(scrim);
            }

            lounge.Add(new LoungeAtmosphere(controller));
            var frame = Box("lounge-frame");
            frame.pickingMode = PickingMode.Ignore;
            lounge.Add(frame);

            var row = Box("lounge-layout");
            var brand = Box("lounge-brand");
            brand.Add(Box("lounge-rule"));
            brand.Add(Label("MACAU TABLE CLUB", "lounge-kicker"));
            brand.Add(Label("澳门雅局", "lounge-title shell-truncate"));
            var metaRow = Box("lounge-meta-row");
            metaRow.Add(Label("v" + CasinoController.Version, "lounge-version"));
            metaRow.Add(Label("翡翠暗金贵宾厅", "lounge-edition-tag"));
            brand.Add(metaRow);
            brand.Add(Label("澳门风情的经典娱乐场\n独自畅游八十六桌，或邀好友局域网同桌", "lounge-subtitle"));
            loungeCareer = Label(string.Empty, "lounge-career shell-truncate");
            brand.Add(loungeCareer);
            row.Add(brand);

            var entrances = Box("lounge-entrances");
            entrances.Add(BuildEntrance(true));
            entrances.Add(BuildEntrance(false));
            row.Add(entrances);
            lounge.Add(row);

            var quit = Button("退出游戏", Exit, "main-quit");
            quit.AddToClassList("lounge-quit");
            lounge.Add(quit);
            menuRoot.Add(lounge);
            menuRoot.Add(menuTopBar.Element);
            RefreshShellIdentity();
        }

        private VisualElement BuildEntrance(bool singlePlayer)
        {
            var card = Box(singlePlayer ? "lounge-entry lounge-entry-solo" : "lounge-entry lounge-entry-lan");
            var head = Box("lounge-entry-head");
            head.Add(new LoungeBadge(singlePlayer));
            var titleCol = Box("lounge-entry-titles");
            titleCol.Add(Label(singlePlayer ? "SOLO CASINO" : "LAN HOLD'EM", "lounge-entry-kicker shell-truncate"));
            titleCol.Add(Label(singlePlayer ? "单人畅玩" : "多人联机", "lounge-entry-title shell-truncate"));
            head.Add(titleCol);
            card.Add(head);

            card.Add(Label(singlePlayer ? "86 桌四区分厅 · 10 种经典玩法" : "2–8 人零抽水 · 局域网实时德州",
                "lounge-entry-lead"));
            card.Add(Label(singlePlayer ? "单机余额、未领赢款与战绩永久自动保存" : "局域网自动发现与 IP 直连，头像装扮同步",
                "lounge-entry-sub"));
            card.Add(Box("lounge-entry-divider"));

            var start = Button(singlePlayer ? "进入单人赌场" : "进入联机大厅", singlePlayer ? StartFromLounge : OpenLobby,
                singlePlayer ? "main-solo" : "main-multiplayer");
            Classes(start, singlePlayer ? "lounge-enter shell-gold-button" : "lounge-enter shell-jade-button");
            card.Add(start);
            return card;
        }

        private void StartFromLounge()
        {
            OpenSolo(CasinoPage.Lobby);
        }
    }
}
