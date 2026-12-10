using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed partial class CasinoMenu
    {
        private static readonly Vector2[] RingSeats =
        {
            new Vector2(.50f, .85f), new Vector2(.23f, .78f), new Vector2(.110f, .50f), new Vector2(.23f, .22f),
            new Vector2(.50f, .13f), new Vector2(.77f, .22f), new Vector2(.89f, .50f), new Vector2(.77f, .78f)
        };

        private sealed class ActiveBubble
        {
            internal Label Element;
            internal double StartAt;
            internal float Duration;
            internal bool Compact;
        }

        private sealed class CardFlipSpec
        {
            internal double StartAt;
            internal double Duration;
            internal int CardCode;
            internal bool SoundPlayed;
        }

        private sealed class ActiveCardFlip
        {
            internal string Key;
            internal VectorPlayingCard Tile;
        }

        private enum ChatEntryKind { Player, Phrase, System, Interaction }

        private sealed class ChatFeedEntry
        {
            internal ChatEntryKind Kind;
            internal string TimeLabel;
            internal string Sender;
            internal string Text;
            internal bool IsSelf;
        }

        private readonly Queue<PartySocialEvent> pendingSocial = new Queue<PartySocialEvent>();
        private (PartySocialEvent Event, string Identity, double VisibleUntil)? backgroundProp;
        private readonly Queue<(int Seat, string Text)> pendingChatBubbles = new Queue<(int, string)>();
        private readonly List<Action> tableEffects = new List<Action>();
        private readonly List<PartyMotion> activeMotions = new List<PartyMotion>();
        private readonly List<ActiveBubble> activeBubbles = new List<ActiveBubble>();
        private readonly Dictionary<int, Vector2> cachedSeatAnchors = new Dictionary<int, Vector2>();
        private readonly HashSet<string> mutedEffectPlayers = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, CardFlipSpec> cardFlipSpecs = new Dictionary<string, CardFlipSpec>(StringComparer.Ordinal);
        private readonly List<ActiveCardFlip> activeCardFlips = new List<ActiveCardFlip>();
        private readonly List<ChatFeedEntry> chatHistory = new List<ChatFeedEntry>();

        private VisualElement partyEffects;
        private VisualElement honorBanner;
        private Label blink;
        private Label voteClock;
        private Label chipHint;
        private Vector2 cachedPotAnchor;
        private bool hasCachedPotAnchor;
        private double socialGraceUntil;
        private double blinkUntil;
        private double honorUntil;
        private double nextSocialAt;
        private double nextChatAt;
        private int trackedFlipMatch = -1;
        private int trackedFlipHand = -1;
        private int revealedBoardCount;
        private readonly bool[] revealedHoleSeats = new bool[HoldemPartyServer.MaxPlayers];

        // Right-side collapsible chat drawer
        private VisualElement chatDrawerWrap;
        private Button chatHandleBtn;
        private Label chatUnreadBadge;
        private ScrollView chatScroll;
        private IVisualElementScheduledItem chatScrollToBottom;
        private VisualElement chatFeed;
        private TextField chatInput;
        private Button chatSendBtn;
        private Label chatHintLabel;
        private bool chatDrawerOpen;
        private int unreadChatCount;
        private const int MaxChatHistory = 120;

        private static void Place(VisualElement element, Vector2 anchor)
        {
            element.style.left = Length.Percent(100 * anchor.x);
            element.style.top = Length.Percent(100 * anchor.y);
        }

        private void EnqueueSocial(PartySocialEvent social)
        {
            if (social == null)
                return;
            if (social.From == client?.Snapshot?.Me)
                nextSocialAt = Math.Max(nextSocialAt, now + PartySocial.Cooldown);
            if (pendingSocial.Count == 0)
                socialGraceUntil = now + 0.12;
            pendingSocial.Enqueue(social);
        }

        private void MountPartyOverlays()
        {
            playerDetails = Box("party-card-scrim");
            playerDetails.style.display = DisplayStyle.None;
            playerDetails.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == playerDetails)
                    CloseDetails();
            });
            menuRoot.Add(playerDetails);

            MountChatDrawer();

            partyEffects = Box("party-effects");
            partyEffects.pickingMode = PickingMode.Ignore;
            partyEffects.RegisterCallback<DetachFromPanelEvent>(_ => ClearPartyCombos());
            menuRoot.Add(partyEffects);
            chipHint = Label(string.Empty, "party-effect-bubble party-chip-hint");
            chipHint.style.display = DisplayStyle.None;
            partyEffects.Add(chipHint);
        }

        private void ResetPartyEffects()
        {
            partyEffects = null;
            honorBanner = null;
            voteClock = null;
            blink = null;
            chipHint = null;
            blinkUntil = honorUntil = socialGraceUntil = 0;
            hasCachedPotAnchor = false;
            cachedSeatAnchors.Clear();
            tableEffects.Clear();
            activeMotions.Clear();
            activeBubbles.Clear();
            ClearPartyCombos();
            backgroundProp = null;
            pendingChatBubbles.Clear();
        }

        private void ResetCardFlips()
        {
            trackedFlipMatch = -1;
            trackedFlipHand = -1;
            revealedBoardCount = 0;
            Array.Clear(revealedHoleSeats, 0, revealedHoleSeats.Length);
            cardFlipSpecs.Clear();
            activeCardFlips.Clear();
        }

        private void ResetChatState()
        {
            chatHistory.Clear();
            pendingChatBubbles.Clear();
            unreadChatCount = 0;
            chatDrawerOpen = false;
            nextChatAt = 0;
        }

        private void UnmountChatDrawer()
        {
            CancelChatScroll();
            menuRoot.RemoveFromClassList("party-chat-docked");
            chatDrawerWrap?.RemoveFromHierarchy();
            chatDrawerWrap = null;
            chatHandleBtn = null;
            chatUnreadBadge = null;
            chatScroll = null;
            chatFeed = null;
            chatInput = null;
            chatSendBtn = null;
            chatHintLabel = null;
        }

        private void MountChatDrawer()
        {
            UnmountChatDrawer();

            chatDrawerWrap = Box("party-chat-wrap");
            chatDrawerWrap.name = "party-chat-drawer";
            chatDrawerWrap.EnableInClassList("party-chat-open", chatDrawerOpen);
            menuRoot.EnableInClassList("party-chat-docked", chatDrawerOpen);
            chatDrawerWrap.EnableInClassList("party-chat-instant", controller.CompactAnimations);
            chatDrawerWrap.pickingMode = PickingMode.Ignore;
            chatDrawerWrap.RegisterCallback<DetachFromPanelEvent>(_ => CancelChatScroll());

            chatHandleBtn = Button(string.Empty, () => SetChatDrawerOpen(!chatDrawerOpen), "party-chat-handle");
            chatHandleBtn.RemoveFromClassList("party-button");
            chatHandleBtn.AddToClassList("party-chat-handle");
            chatHandleBtn.tooltip = "打开或收起牌桌聊天（快捷键 T）";
            var handleGlyph = Label("‹", "party-chat-handle-glyph");
            handleGlyph.name = "party-chat-handle-glyph";
            chatHandleBtn.Add(handleGlyph);
            chatHandleBtn.Add(Label("聊\n天", "party-chat-handle-label"));
            chatUnreadBadge = Label(string.Empty, "party-chat-unread");
            chatUnreadBadge.name = "party-chat-unread";
            chatUnreadBadge.style.display = DisplayStyle.None;
            chatHandleBtn.Add(chatUnreadBadge);
            chatDrawerWrap.Add(chatHandleBtn);

            var panel = Box("party-chat-panel");
            var header = Box("party-row party-chat-header");
            header.Add(Label("牌桌聊天", "party-chat-title"));
            header.Add(Label("T 键开关", "party-chat-shortcut"));
            Button closeBtn = Button("收起", () => SetChatDrawerOpen(false), "party-chat-close");
            closeBtn.AddToClassList("party-chat-close");
            header.Add(closeBtn);
            panel.Add(header);

            chatScroll = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden, name = "party-chat-scroll" };
            chatScroll.AddToClassList("party-chat-scroll");
            chatFeed = Box("party-chat-feed");
            chatFeed.name = "party-chat-feed";
            chatScroll.Add(chatFeed);
            panel.Add(chatScroll);

            var footer = Box("party-chat-footer");
            var inputRow = Box("party-row party-chat-input-row");
            chatInput = new TextField { name = "party-chat-input", maxLength = PartyChatEvent.MaxCharacters * 2 };
            chatInput.textEdition.placeholder = "输入消息，Enter 发送…";
            chatInput.textEdition.hidePlaceholderOnFocus = false;
            chatInput.AddToClassList("party-field");
            chatInput.AddToClassList("party-chat-input");
            chatInput.RegisterValueChangedCallback(_ => UpdateChatHint());
            chatInput.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    TrySendChat();
                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);
            inputRow.Add(chatInput);

            chatSendBtn = Button("发送", TrySendChat, "party-chat-send", primary: true);
            chatSendBtn.AddToClassList("party-chat-send");
            inputRow.Add(chatSendBtn);
            footer.Add(inputRow);

            chatHintLabel = Label("0/80 · 回车发送", "party-chat-hint");
            chatHintLabel.name = "party-chat-hint";
            footer.Add(chatHintLabel);
            panel.Add(footer);

            chatDrawerWrap.Add(panel);
            menuRoot.Add(chatDrawerWrap);

            RebuildChatFeed();
            RefreshChatChrome();
        }

        private void SetChatDrawerOpen(bool open)
        {
            chatDrawerOpen = open;
            menuRoot.EnableInClassList("party-chat-docked", open);
            if (open)
                unreadChatCount = 0;
            if (chatDrawerWrap != null)
            {
                chatDrawerWrap.EnableInClassList("party-chat-instant", controller.CompactAnimations);
                chatDrawerWrap.EnableInClassList("party-chat-open", open);
            }
            RefreshChatChrome();
            if (open)
            {
                ScrollChatToBottom();
                chatInput?.Focus();
            }
            else if (menuRoot.panel?.focusController?.focusedElement is VisualElement focused &&
                     chatDrawerWrap?.Contains(focused) == true)
            {
                focused.Blur();
                chatHandleBtn?.Focus();
            }
        }

        private void TrySendChat()
        {
            if (client == null || chatInput == null)
                return;
            string cleaned = PartyCard.Clean(chatInput.value, PartyChatEvent.MaxCharacters);
            if (cleaned.Length == 0)
            {
                UpdateChatHint("请输入聊天内容。");
                return;
            }
            if (now < nextChatAt)
            {
                UpdateChatHint();
                return;
            }
            if (Encoding.UTF8.GetByteCount(cleaned) > PartyChatEvent.MaxUtf8Bytes)
            {
                UpdateChatHint("消息字节过长，请精简后再发。");
                return;
            }
            nextChatAt = now + PartyChatEvent.Cooldown;
            client.SendChat(cleaned);
            chatInput.SetValueWithoutNotify(string.Empty);
            UpdateChatHint();
        }

        private void OnPartyChat(PartyChatEvent evt) => AddPartyChat(evt, client.Snapshot?.Me ?? -1, live: true);

        private void RestoreRoomFeed(PartySnapshot snapshot)
        {
            foreach (PartyChatEvent chat in snapshot.ChatHistory)
                AddPartyChat(chat, snapshot.Me, live: false);
            foreach (PartySocialEvent social in snapshot.SocialHistory)
            {
                PartySeatView sender = snapshot.Seats[social.From];
                if (sender.Profile == null)
                    continue;
                if (social.Phrase)
                    AppendChatEntry(new ChatFeedEntry
                    {
                        Kind = ChatEntryKind.Phrase,
                        Sender = sender.Profile.Nickname,
                        Text = PartySocial.Phrases[social.Value],
                        IsSelf = social.From == snapshot.Me
                    }, countUnread: false);
                else
                    AddPropAnnouncement(snapshot, social, sender, live: false);
            }
        }

        private void AddPropAnnouncement(PartySnapshot snapshot, PartySocialEvent social, PartySeatView sender, bool live)
        {
            string target = snapshot.Seats[social.Target].Profile?.Nickname ?? $"座位 {social.Target + 1}";
            AppendChatEntry(new ChatFeedEntry
            {
                Kind = ChatEntryKind.Interaction,
                Text = $"{sender.Profile.Nickname} → {target} · {PartySocial.PropName(social.Value)} ×{social.Count}"
            }, countUnread: live && sender.Seat != snapshot.Me);
        }

        private void AddPartyChat(PartyChatEvent evt, int viewer, bool live)
        {
            if (evt == null)
                return;
            string timeLabel = FormatChatTime(evt.TimeUtc);
            if (evt.IsSystem)
            {
                AppendChatEntry(new ChatFeedEntry
                {
                    Kind = ChatEntryKind.System,
                    TimeLabel = timeLabel,
                    Sender = evt.Nickname,
                    Text = evt.Text
                }, countUnread: live);
                return;
            }

            bool isSelf = evt.From == viewer;
            AppendChatEntry(new ChatFeedEntry
            {
                Kind = ChatEntryKind.Player,
                TimeLabel = timeLabel,
                Sender = evt.Nickname,
                Text = evt.Text,
                IsSelf = isSelf
            }, countUnread: live && !isSelf);

            if (live && controller.ShowLanChatBubbles && evt.From >= 0 && evt.From < HoldemPartyServer.MaxPlayers)
            {
                string preview = PartyCard.Clean(evt.Text, 35);
                string bubble = preview.Length < evt.Text.Length ? preview + "…" : evt.Text;
                if (pendingChatBubbles.Count == 0 && pendingSocial.Count == 0)
                    socialGraceUntil = now + 0.12;
                pendingChatBubbles.Enqueue((evt.From, bubble));
            }
        }

        private void AppendSystemChat(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;
            AppendChatEntry(new ChatFeedEntry
            {
                Kind = ChatEntryKind.System,
                TimeLabel = DateTimeOffset.Now.ToString("HH:mm", CultureInfo.InvariantCulture),
                Sender = "系统",
                Text = text
            }, countUnread: false);
        }

        private void AppendChatEntry(ChatFeedEntry entry, bool countUnread)
        {
            chatHistory.Add(entry);
            while (chatHistory.Count > MaxChatHistory)
            {
                chatHistory.RemoveAt(0);
                if (chatFeed != null && chatFeed.childCount > 0)
                    chatFeed.RemoveAt(0);
            }
            if (chatFeed != null)
            {
                if (chatFeed.childCount == 1 && chatFeed[0].ClassListContains("party-chat-empty"))
                    chatFeed.Clear();
                chatFeed.Add(BuildChatEntryElement(entry));
                if (chatDrawerOpen)
                    ScrollChatToBottom();
            }
            if (countUnread && !chatDrawerOpen)
            {
                unreadChatCount = Math.Min(99, unreadChatCount + 1);
                RefreshChatChrome();
            }
        }

        private void RebuildChatFeed()
        {
            if (chatFeed == null)
                return;
            chatFeed.Clear();
            if (chatHistory.Count == 0)
            {
                chatFeed.Add(Label("暂无聊天记录。按 T 或点击右侧拉手可随时交流。", "party-chat-empty"));
                return;
            }
            foreach (ChatFeedEntry entry in chatHistory)
                chatFeed.Add(BuildChatEntryElement(entry));
            ScrollChatToBottom();
        }

        private VisualElement BuildChatEntryElement(ChatFeedEntry entry)
        {
            var row = Box("party-chat-item");
            if (entry.Kind == ChatEntryKind.Interaction)
            {
                row.AddToClassList("party-chat-item-interaction");
                var announcement = Label(entry.Text, "party-chat-interaction-line party-ellipsis");
                announcement.tooltip = entry.Text;
                row.Add(announcement);
                return row;
            }
            row.EnableInClassList("party-chat-item-system", entry.Kind == ChatEntryKind.System);
            row.EnableInClassList("party-chat-item-phrase", entry.Kind == ChatEntryKind.Phrase);
            row.EnableInClassList("party-chat-item-self", entry.IsSelf);

            var meta = Box("party-row party-chat-item-meta");
            string prefix = entry.Kind switch
            {
                ChatEntryKind.System => "[系统]",
                ChatEntryKind.Phrase => "[短语]",
                _ => string.Empty
            };
            string senderText = string.IsNullOrEmpty(prefix)
                ? entry.Sender
                : (entry.Kind == ChatEntryKind.System ? prefix : prefix + " " + entry.Sender);
            meta.Add(Label(senderText, "party-chat-sender"));
            if (!string.IsNullOrEmpty(entry.TimeLabel))
                meta.Add(Label(entry.TimeLabel, "party-chat-time"));
            row.Add(meta);

            var body = Label(entry.Text, "party-chat-body party-wrap");
            body.enableRichText = false;
            row.Add(body);
            return row;
        }

        private void RefreshChatChrome()
        {
            if (chatHandleBtn != null)
            {
                Label glyph = chatHandleBtn.Q<Label>("party-chat-handle-glyph");
                if (glyph != null)
                    glyph.text = chatDrawerOpen ? "›" : "‹";
            }
            if (chatUnreadBadge != null)
            {
                bool showBadge = !chatDrawerOpen && unreadChatCount > 0;
                chatUnreadBadge.style.display = showBadge ? DisplayStyle.Flex : DisplayStyle.None;
                if (showBadge)
                    chatUnreadBadge.text = unreadChatCount >= 99 ? "99+" : unreadChatCount.ToString(CultureInfo.InvariantCulture);
            }
            UpdateChatHint();
        }

        private void UpdateChatHint(string overrideNotice = null)
        {
            if (chatHintLabel == null)
                return;
            if (!string.IsNullOrEmpty(overrideNotice))
            {
                chatHintLabel.text = overrideNotice;
                return;
            }
            string cleaned = PartyCard.Clean(chatInput?.value, PartyChatEvent.MaxCharacters);
            int length = cleaned.Count(c => !char.IsLowSurrogate(c));
            double remaining = nextChatAt - now;
            if (remaining > 0.05)
            {
                chatHintLabel.text = $"发言冷却中 · {remaining:0.0} 秒";
                chatSendBtn?.SetEnabled(false);
            }
            else
            {
                chatHintLabel.text = length >= PartyChatEvent.MaxCharacters
                    ? $"{length}/{PartyChatEvent.MaxCharacters} · 已达字数上限"
                    : $"{length}/{PartyChatEvent.MaxCharacters} · 回车发送";
                chatSendBtn?.SetEnabled(true);
            }
        }

        private void ScrollChatToBottom()
        {
            if (chatScroll == null || chatScrollToBottom != null)
                return;
            ScrollView current = chatScroll;
            chatScrollToBottom = current.schedule.Execute(() =>
            {
                chatScrollToBottom = null;
                current.scrollOffset = new Vector2(0, current.verticalScroller.highValue);
            }).StartingIn(16);
        }

        private void CancelChatScroll()
        {
            chatScrollToBottom?.Pause();
            chatScrollToBottom = null;
        }

        private static string FormatChatTime(string timeUtc)
        {
            if (!string.IsNullOrEmpty(timeUtc) &&
                DateTimeOffset.TryParse(timeUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset parsed))
                return parsed.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
            return DateTimeOffset.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        private static string MuteKeyFor(PartySeatView seat)
        {
            if (seat?.Profile == null)
                return null;
            if (!string.IsNullOrEmpty(seat.Profile.EffectIdentity))
                return "room:" + seat.Profile.EffectIdentity;
            if (!string.IsNullOrEmpty(seat.Profile.PlayerId))
                return "id:" + seat.Profile.PlayerId;
            return $"seat:{seat.Seat}:{seat.Profile.Nickname}:{seat.Profile.Avatar}:{seat.Profile.Frame}";
        }

        internal bool IsPlayerEffectsMuted(PartySeatView seat)
        {
            string key = MuteKeyFor(seat);
            return key != null && mutedEffectPlayers.Contains(key);
        }

        internal void SetPlayerEffectsMuted(PartySeatView seat, bool muted)
        {
            string key = MuteKeyFor(seat);
            if (key == null)
                return;
            if (muted)
            {
                mutedEffectPlayers.Add(key);
                CancelPartyCombo(key);
            }
            else
                mutedEffectPlayers.Remove(key);
        }

        private void PruneMutedPlayers(PartySnapshot state)
        {
            if (state == null || state.Phase != PartyPhase.Waiting || mutedEffectPlayers.Count == 0)
                return;
            var activeKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (PartySeatView seat in state.Seats)
            {
                string key = MuteKeyFor(seat);
                if (key != null)
                    activeKeys.Add(key);
            }
            mutedEffectPlayers.RemoveWhere(key => !key.StartsWith("room:", StringComparison.Ordinal) && !activeKeys.Contains(key));
        }

        private void SyncCardFlipSchedule(PartySnapshot previous, PartySnapshot state)
        {
            if (state == null || state.Phase == PartyPhase.Waiting)
            {
                ResetCardFlips();
                return;
            }

            if (state.Match != trackedFlipMatch || state.Hand != trackedFlipHand)
            {
                trackedFlipMatch = state.Match;
                trackedFlipHand = state.Hand;
                revealedBoardCount = 0;
                Array.Clear(revealedHoleSeats, 0, revealedHoleSeats.Length);
                cardFlipSpecs.Clear();
            }

            bool compact = controller.CompactAnimations;

            // Schedule newly revealed community board cards
            if (state.Board != null && state.Board.Length > revealedBoardCount)
            {
                int prevCount = revealedBoardCount;
                for (int i = prevCount; i < state.Board.Length; i++)
                {
                    string key = "board-" + i;
                    double delay;
                    double duration;
                    if (compact)
                    {
                        delay = -1;
                        duration = 0;
                    }
                    else if (i < 3)
                    {
                        // Flop: 3 cards staggered left-to-right
                        delay = 0.04 + i * 0.13;
                        duration = 0.26;
                    }
                    else if (i == 3)
                    {
                        // Turn: brief suspense pause
                        delay = prevCount == 3 ? 0.26 : 0.62;
                        duration = 0.30;
                    }
                    else
                    {
                        // River: slightly deeper suspense pause
                        delay = prevCount == 4 ? 0.34 : (prevCount == 3 ? 0.72 : 1.06);
                        duration = 0.32;
                    }

                    cardFlipSpecs[key] = new CardFlipSpec
                    {
                        StartAt = now + delay,
                        Duration = duration,
                        CardCode = state.Board[i],
                        SoundPlayed = compact
                    };
                }
                revealedBoardCount = state.Board.Length;
            }

            // Schedule newly revealed hole / showdown cards
            int showdownOrder = 0;
            for (int seatIndex = 0; seatIndex < revealedHoleSeats.Length; seatIndex++)
            {
                PartySeatView seat = state.Seats[seatIndex];
                if (seat.Hole == null || seat.Hole.Length == 0 || revealedHoleSeats[seatIndex])
                    continue;
                revealedHoleSeats[seatIndex] = true;
                bool isSelf = seatIndex == state.Me;
                int order = isSelf ? 0 : showdownOrder++;
                for (int c = 0; c < seat.Hole.Length; c++)
                {
                    string key = $"hole-{seatIndex}-{c}";
                    double delay = compact ? -1 : (isSelf ? 0.03 + c * 0.12 : 0.06 + order * 0.09 + c * 0.09);
                    double duration = compact ? 0 : (isSelf ? 0.24 : 0.26);
                    cardFlipSpecs[key] = new CardFlipSpec
                    {
                        StartAt = now + delay,
                        Duration = duration,
                        CardCode = seat.Hole[c],
                        SoundPlayed = compact
                    };
                }
            }
        }

        private VectorPlayingCard CardTileWithFlip(int code, bool mini, string backSkinId, string flipKey)
        {
            var tile = new VectorPlayingCard(overrideBackId: backSkinId);
            tile.AddToClassList("party-card");
            if (mini)
                tile.AddToClassList("party-card-small");

            if (!controller.CompactAnimations && !string.IsNullOrEmpty(flipKey) &&
                cardFlipSpecs.TryGetValue(flipKey, out CardFlipSpec spec) && spec.Duration > 0 &&
                now < spec.StartAt + spec.Duration)
            {
                tile.style.transformOrigin = new StyleTransformOrigin(new TransformOrigin(Length.Percent(50), Length.Percent(50)));
                ApplyCardFlipFrame(tile, spec);
                activeCardFlips.Add(new ActiveCardFlip { Key = flipKey, Tile = tile });
                return tile;
            }

            tile.SetFace(HoldemPartyServer.Unpack(code));
            return tile;
        }

        private bool ApplyCardFlipFrame(VectorPlayingCard tile, CardFlipSpec spec)
        {
            if (controller.CompactAnimations || spec.Duration <= 0)
            {
                tile.SetFace(HoldemPartyServer.Unpack(spec.CardCode));
                tile.SetFlipHighlight(false);
                tile.style.scale = new StyleScale(new Scale(Vector3.one));
                return true;
            }

            double elapsed = now - spec.StartAt;
            if (elapsed < 0)
            {
                tile.SetBack();
                tile.SetFlipHighlight(false);
                tile.style.scale = new StyleScale(new Scale(Vector3.one));
                return false;
            }

            if (elapsed >= spec.Duration)
            {
                if (!spec.SoundPlayed)
                {
                    spec.SoundPlayed = true;
                    controller.Audio.PlayParty(CasinoSoundCue.CardFlip, 0.72f);
                }
                tile.SetFace(HoldemPartyServer.Unpack(spec.CardCode));
                tile.SetFlipHighlight(false);
                tile.style.scale = new StyleScale(new Scale(Vector3.one));
                return true;
            }

            float t = (float)(elapsed / spec.Duration);
            tile.SetFlipHighlight(true);
            if (t < 0.5f)
            {
                tile.SetBack();
                float u = t * 2f;
                float sx = Mathf.Lerp(1f, 0.04f, u * u);
                tile.style.scale = new StyleScale(new Scale(new Vector3(sx, 1f, 1f)));
            }
            else
            {
                if (!spec.SoundPlayed)
                {
                    spec.SoundPlayed = true;
                    controller.Audio.PlayParty(CasinoSoundCue.CardFlip, 0.72f);
                }
                tile.SetFace(HoldemPartyServer.Unpack(spec.CardCode));
                float u = (t - 0.5f) * 2f;
                float eased = 1f - (1f - u) * (1f - u);
                float sx = Mathf.Lerp(0.04f, 1f, eased);
                tile.style.scale = new StyleScale(new Scale(new Vector3(sx, 1f, 1f)));
            }
            return false;
        }

        private void UpdateCardFlips()
        {
            for (int i = activeCardFlips.Count - 1; i >= 0; i--)
            {
                ActiveCardFlip entry = activeCardFlips[i];
                if (entry.Tile == null || entry.Tile.panel == null || !cardFlipSpecs.TryGetValue(entry.Key, out CardFlipSpec spec))
                {
                    activeCardFlips.RemoveAt(i);
                    continue;
                }
                if (ApplyCardFlipFrame(entry.Tile, spec))
                    activeCardFlips.RemoveAt(i);
            }
        }

        private void RenderStandings(PartySnapshot state)
        {
            var scroll = Box("party-ledger");
            scroll.Add(Label("本场雅局荣耀结算榜", "party-section-title"));
            scroll.Add(Label($"已结算 {state.Hand:N0} 局", "party-muted"));
            if (state.ChipHistory?.Count > 0)
            {
                if (standingsMatch != state.Match)
                {
                    standingsMatch = state.Match;
                    selectedHistoryHand = -1;
                }
                scroll.Add(new PartyStandingsGraph(state, selectedHistoryHand, hand => selectedHistoryHand = hand));
            }
            var columns = Box("party-row party-ledger-row party-ledger-columns");
            columns.Add(Label("名次", "party-ledger-rank"));
            columns.Add(Label("玩家", "party-ledger-name"));
            columns.Add(Label("最终筹码", "party-ledger-total"));
            columns.Add(Label("净盈亏", "party-ledger-net"));
            columns.Add(Label("本场头衔", "party-ledger-honors"));
            scroll.Add(columns);
            foreach (PartyStanding result in state.Standings)
            {
                PartySeatView seat = state.Seats[result.Seat];
                var line = Box("party-row party-ledger-row");
                if (result.Rank <= 3)
                    line.AddToClassList("party-rank-" + result.Rank);
                string rank = result.Rank switch { 1 => "冠军", 2 => "亚军", 3 => "季军", _ => $"第 {result.Rank} 名" };
                line.Add(Label(rank, "party-ledger-rank"));
                var identity = Box("party-row party-ledger-name");
                identity.Add(Avatar(seat.Profile));
                identity.Add(Label(seat.Profile.Nickname, "party-name party-ellipsis"));
                line.Add(identity);
                line.Add(Label(result.Stack.ToString("N0"), "party-ledger-total"));
                var net = Label(Signed(result.Net), "party-ledger-net");
                net.EnableInClassList("party-net-up", result.Net > 0);
                net.EnableInClassList("party-net-down", result.Net < 0);
                line.Add(net);
                if (result.Honors.Length > 0)
                    line.Add(Label(string.Join("  /  ", result.Honors), "party-ledger-honors party-wrap"));
                scroll.Add(line);
            }
            var choices = Box("party-row party-vote-choices");
            PartySeatView me = state.Seats[state.Me];
            int eligible = state.Seats.Count(seat => seat.CanExtend);
            if (eligible >= 2 && state.PlannedHands <= int.MaxValue - 3)
            {
                bool voting = state.VoteSeconds >= 0;
                voteClock = Label(voting ? string.Empty : state.VoteExpired ? "投票已结束，可重新发起。" : "有筹码的在场玩家全员同意即可加赛。",
                    "party-vote-clock party-wrap");
                scroll.Add(voteClock);
                if (voting)
                {
                    var votes = Box("party-row party-voter-list");
                    foreach (PartySeatView seat in state.Seats.Where(seat => seat.Profile != null && seat.Connected))
                    {
                        string vote = !seat.CanExtend ? "观战" : seat.Vote switch
                        {
                            PartyVote.Yes => "同意",
                            PartyVote.No => "拒绝",
                            _ => "待投票"
                        };
                        var badge = Label(seat.Profile.Nickname + " · " + vote, "party-voter");
                        badge.EnableInClassList("party-voter-yes", seat.CanExtend && seat.Vote == PartyVote.Yes);
                        votes.Add(badge);
                    }
                    scroll.Add(votes);
                }
                if (me.CanExtend)
                {
                    Button yes = Button(voting ? "同意加赛 +3 局" : "发起加赛 +3 局", () => SendSettlement(PartyMessageKind.Vote, true),
                        "party-vote-yes", primary: true);
                    yes.SetEnabled(!voting || me.Vote != PartyVote.Yes);
                    choices.Add(yes);
                    if (voting)
                    {
                        Button no = Button("拒绝加赛", () => SendSettlement(PartyMessageKind.Vote), "party-vote-no");
                        no.SetEnabled(me.Vote != PartyVote.No);
                        choices.Add(no);
                        if (me.Vote == PartyVote.No)
                            choices.Add(Button("离座观战", () => SendSettlement(PartyMessageKind.StepAway), "party-step-away"));
                    }
                }
            }
            else
                scroll.Add(Label("本场可以开新场。", "party-muted"));

            if (!me.Spectator)
                choices.Add(Button("返回房间准备厅", () =>
                {
                    if (choices.Q<Button>("party-confirm-return") == null)
                        choices.Add(Button("确认全员返回", () => SendSettlement(PartyMessageKind.ReturnToRoom), "party-confirm-return"));
                }, "party-return-room"));
            scroll.Add(choices);
            roomBody.Add(scroll);

            void SendSettlement(PartyMessageKind kind, bool ready = false) =>
                client.Send(new PartyMessage
                {
                    Kind = kind, Match = state.Match, Hand = state.Hand, VoteRound = state.VoteRound, Ready = ready
                });
        }

        private void SendPhrase(int value)
        {
            if (now < nextSocialAt)
            {
                SetStatus("互动冷却中，稍等片刻。");
                return;
            }
            nextSocialAt = now + PartySocial.Cooldown;
            SetStatus(null);
            client.Send(new PartyMessage { Kind = PartyMessageKind.Phrase, Action = value, Seat = -1 });
        }

        private void QueueTableEffects(PartySnapshot previous, PartySnapshot state)
        {
            if (state.Phase == PartyPhase.Waiting)
                return;

            // Keep active interactive prop animations & bubbles alive across phase transitions (including Finished).
            bool sameMatch = previous != null && previous.Match == state.Match;
            if (sameMatch && state.BlindLevel > previous.BlindLevel && (state.SmallBlind > previous.SmallBlind || state.BigBlind > previous.BigBlind))
            {
                blinkUntil = now + 3.4;
                controller.Audio.PlayParty(CasinoSoundCue.BlindsUp);
                AppendSystemChat($"盲注升至第 {state.BlindLevel:N0} 档 · {state.SmallBlind:N0} / {state.BigBlind:N0}");
            }
            bool settled = state.Phase != PartyPhase.Playing &&
                (!sameMatch || previous.Phase == PartyPhase.Playing || state.Hand != previous.Hand);
            bool newAction = !sameMatch || previous.Hand != state.Hand || previous.Revision != state.Revision || settled;
            bool chipSound = false;
            foreach (PartySeatView seat in state.Seats)
            {
                if (seat.AllIn && sameMatch &&
                    (previous.Hand != state.Hand || !previous.Seats[seat.Seat].AllIn))
                {
                    int target = seat.Seat;
                    tableEffects.Add(() => PulseAllIn(target));
                }
                if (seat.ChangedChips && newAction)
                {
                    chipSound = true;
                    int targetSeat = seat.Seat;
                    tableEffects.Add(() => ShowChipEffect(targetSeat, false, "自动换零", null));
                }
                if (settled && seat.Award > 0)
                {
                    chipSound = true;
                    int targetSeat = seat.Seat;
                    long award = seat.Award;
                    string effectId = PartyMotion.NormalizeEffect(IsPlayerEffectsMuted(seat) ? null : seat.Profile?.PartyEffectId);
                    tableEffects.Add(() => ShowChipEffect(targetSeat, true, "+" + award.ToString("N0"), effectId));
                }
            }
            if (settled && state.Pots != null && state.Pots.Length > 0)
            {
                string summary = string.Join("；", state.Pots.Select((pot, idx) =>
                {
                    string winners = string.Join("、", pot.Winners
                        .Where(s => s >= 0 && s < state.Seats.Length && state.Seats[s].Profile != null)
                        .Select(s => state.Seats[s].Profile.Nickname));
                    return $"{(idx == 0 ? "主池" : "边池 " + idx)} {pot.Amount:N0} → {winners}";
                }));
                AppendSystemChat($"第 {state.Hand:N0} 局{(state.Showdown ? "摊牌" : "弃牌")}结算：{summary}");
            }
            if (chipSound)
                controller.Audio.PlayParty(CasinoSoundCue.ChipClink, .9f);
        }

        private void ShowChipEffect(int seat, bool payout, string message, string effectId)
        {
            Vector2 anchor = Anchor(seat);
            var label = Label(message, "party-effect-bubble party-effect-chip");
            FloatLabel(label, anchor, 1.5f);
            if (!controller.CompactAnimations)
                LaunchEffect(new PartyMotion(payout ? Anchor(-1) : anchor, anchor,
                    payout ? PartyMotionKind.Payout : PartyMotionKind.Change, .95f, effectId));
        }

        private void CaptureLiveAnchors()
        {
            if (roomBody == null || partyEffects == null || !(partyEffects.layout.width > 0) || !(partyEffects.layout.height > 0))
                return;

            VisualElement pot = roomBody.Q("party-pot-anchor");
            if (pot != null && pot.layout.width > 0)
            {
                cachedPotAnchor = ClampToOverlay(partyEffects.WorldToLocal(pot.worldBound.center));
                hasCachedPotAnchor = true;
            }

            for (int seat = 0; seat < HoldemPartyServer.MaxPlayers; seat++)
            {
                VisualElement el = roomBody.Q("party-seat-" + seat) ?? roomBody.Q("party-seat-anchor-" + seat);
                if (el != null && el.layout.width > 0)
                    cachedSeatAnchors[seat] = ClampToOverlay(partyEffects.WorldToLocal(el.worldBound.center));
            }
        }

        private Vector2 ClampToOverlay(Vector2 position)
        {
            float width = partyEffects != null && partyEffects.layout.width > 0 ? partyEffects.layout.width : 1440f;
            float height = partyEffects != null && partyEffects.layout.height > 0 ? partyEffects.layout.height : 900f;
            position.x = Mathf.Clamp(position.x, 34f, Mathf.Max(34f, width - 34f));
            position.y = Mathf.Clamp(position.y, 56f, Mathf.Max(56f, height - 48f));
            return position;
        }

        private void UpdatePartyEffects(bool focused)
        {
            if (partyEffects == null)
                return;

            chatDrawerWrap?.EnableInClassList("party-chat-instant", controller.CompactAnimations);
            CaptureLiveAnchors();
            UpdateCardFlips();
            UpdatePartyCombos();

            // Advance active flying prop / chip motions deterministically (immune to background tab stalls)
            for (int i = activeMotions.Count - 1; i >= 0; i--)
            {
                PartyMotion motion = activeMotions[i];
                if (controller.CompactAnimations)
                    motion?.RemoveFromHierarchy();
                if (controller.CompactAnimations || motion == null || motion.IsFinished || motion.Advance(now))
                    activeMotions.RemoveAt(i);
            }

            // Advance active floating text bubbles
            for (int i = activeBubbles.Count - 1; i >= 0; i--)
            {
                ActiveBubble bubble = activeBubbles[i];
                if (bubble.Element == null || bubble.Element.panel == null)
                {
                    activeBubbles.RemoveAt(i);
                    continue;
                }
                float age = (float)(now - bubble.StartAt);
                if (age >= bubble.Duration)
                {
                    bubble.Element.RemoveFromHierarchy();
                    activeBubbles.RemoveAt(i);
                }
                else if (controller.CompactAnimations)
                    bubble.Element.style.opacity = 1;
                else if (!bubble.Compact)
                {
                    bubble.Element.style.opacity = Mathf.Clamp01(Mathf.Min(age / .16f, (bubble.Duration - age) / .25f));
                }
            }


            if (chatDrawerOpen && chatSendBtn?.enabledSelf == false)
                UpdateChatHint();

            if (blink != null && displayed != null)
            {
                string text = now < blinkUntil ? $"涨盲 · {displayed.SmallBlind:N0} / {displayed.BigBlind:N0}" : string.Empty;
                if (blink.text != text)
                {
                    blink.EnableInClassList("party-blind-active", text.Length > 0);
                    blink.text = text;
                }
            }
            if (voteClock != null && voteClock.panel != null && displayed != null && displayed.VoteSeconds >= 0)
            {
                int seconds = (int)Math.Ceiling(Math.Max(0, displayed.VoteSeconds - (now - client.SnapshotAt)));
                string text = $"加赛投票 · {seconds} 秒";
                if (voteClock.text != text)
                    voteClock.text = text;
            }
            if (honorBanner != null && now >= honorUntil)
            {
                honorBanner.RemoveFromHierarchy();
                honorBanner = null;
            }
            if (honorBanner == null && PartyHonors.DequeueNewlyUnlocked() is AchievementDefinition medal)
                ShowPartyMedal(medal);

            if (displayed == null)
                return;

            // Never stall pendingSocial or tableEffects when layout.width == 0 during Waiting/Finished/rebuild/background frames!
            bool hasLiveSeat = roomBody?.Q(className: "party-seat") is VisualElement first && first.layout.width > 0;
            bool overlaySized = partyEffects.layout.width > 0;
            bool canFlush = (overlaySized && (hasLiveSeat || cachedSeatAnchors.Count > 0)) || now >= socialGraceUntil;
            if (!canFlush)
                return;

            if (focused && backgroundProp is { } missed)
            {
                backgroundProp = null;
                if (now >= missed.VisibleUntil &&
                    missed.Identity == MuteKeyFor(displayed.Seats[missed.Event.From]) &&
                    !mutedEffectPlayers.Contains(missed.Identity))
                    ShowInteraction(missed.Event, focused);
            }

            if (tableEffects.Count > 0)
            {
                var batch = tableEffects.ToArray();
                tableEffects.Clear();
                foreach (Action effect in batch)
                    effect();
            }
            while (pendingSocial.Count > 0)
                ShowInteraction(pendingSocial.Dequeue(), focused);
            while (pendingChatBubbles.Count > 0)
            {
                (int seat, string bubbleText) = pendingChatBubbles.Dequeue();
                if (controller.ShowLanChatBubbles)
                    FloatLabel(Label(bubbleText, "party-effect-bubble party-chat-bubble"), Anchor(seat), 3.0f);
            }
        }

        private void ShowPartyMedal(AchievementDefinition definition)
        {
            controller.RefreshAccountAssets();
            int reward = HonorJincanRewards.AmountFor(definition.Tier);
            honorBanner = Box("honor-toast-overlay party-honor-banner");
            honorBanner.name = "party-honor-unlock";
            honorBanner.pickingMode = PickingMode.Ignore;
            var medal = new AchievementMedalGraphic(definition.Tier, definition.Emblem, true, mini: true);
            medal.pickingMode = PickingMode.Ignore;
            honorBanner.Add(medal);
            var text = Box("honor-toast-copy");
            text.pickingMode = PickingMode.Ignore;
            text.Add(Label($"联机雅局 · 成就解锁 · ✦ +{reward} 金灿", "honor-toast-eyebrow"));
            text.Add(Label(definition.Title, "honor-toast-title"));
            honorBanner.Add(text);
            partyEffects.Add(honorBanner);
            honorUntil = now + 3.2;
            controller.Audio.PlayParty(CasinoSoundCue.HonorUnlock, .7f);
        }

        private void ShowInteraction(PartySocialEvent social, bool focused)
        {
            if (displayed == null || social.From < 0 || social.From >= displayed.Seats.Length)
                return;
            PartySeatView sender = displayed.Seats[social.From];
            if (sender.Profile == null)
                return;
            if (social.Phrase)
            {
                string phraseText = PartySocial.Phrases[social.Value];
                FloatLabel(Label(phraseText, "party-effect-bubble"), Anchor(social.From), 2.8f);
                AppendChatEntry(new ChatFeedEntry
                {
                    Kind = ChatEntryKind.Phrase,
                    TimeLabel = DateTimeOffset.Now.ToString("HH:mm", CultureInfo.InvariantCulture),
                    Sender = sender.Profile.Nickname,
                    Text = phraseText,
                    IsSelf = social.From == displayed.Me
                }, countUnread: social.From != displayed.Me);
                return;
            }

            if (IsPlayerEffectsMuted(sender))
                return;
            StartPartyCombo(social, sender, focused);
        }

        private Vector2 Anchor(int seat)
        {
            bool overlayValid = partyEffects != null && partyEffects.layout.width > 0 && partyEffects.layout.height > 0;
            if (roomBody != null && overlayValid)
            {
                VisualElement anchor = seat < 0
                    ? roomBody.Q("party-pot-anchor")
                    : (roomBody.Q("party-seat-" + seat) ?? roomBody.Q("party-seat-anchor-" + seat));
                if (anchor != null && anchor.layout.width > 0)
                {
                    Vector2 position = ClampToOverlay(partyEffects.WorldToLocal(anchor.worldBound.center));
                    if (seat < 0)
                    {
                        cachedPotAnchor = position;
                        hasCachedPotAnchor = true;
                    }
                    else
                        cachedSeatAnchors[seat] = position;
                    return position;
                }
            }

            if (seat < 0 && hasCachedPotAnchor)
                return cachedPotAnchor;
            if (seat >= 0 && cachedSeatAnchors.TryGetValue(seat, out Vector2 cached))
                return cached;

            return FallbackAnchor(seat);
        }

        private Vector2 FallbackAnchor(int seat)
        {
            float width = partyEffects != null && partyEffects.layout.width > 0 ? partyEffects.layout.width : 1440f;
            float height = partyEffects != null && partyEffects.layout.height > 0 ? partyEffects.layout.height : 900f;
            if (seat < 0)
                return ClampToOverlay(new Vector2(width * 0.5f, height * 0.46f));

            if (displayed != null && displayed.Phase == PartyPhase.Waiting)
            {
                int col = seat % 4;
                int row = seat / 4;
                float x = width * (0.18f + col * 0.21f);
                float y = height * (row == 0 ? 0.42f : 0.62f);
                return ClampToOverlay(new Vector2(x, y));
            }

            int me = displayed != null && !displayed.Seats[displayed.Me].Spectator ? displayed.Me : 0;
            Vector2 normalized = RingSeats[(seat - me + HoldemPartyServer.MaxPlayers) % HoldemPartyServer.MaxPlayers];
            float ringTop = height * 0.14f;
            float ringHeight = Mathf.Min(570f, height * 0.68f);
            float ringLeft = width * 0.06f;
            float ringWidth = width * 0.88f;
            return ClampToOverlay(new Vector2(ringLeft + normalized.x * ringWidth, ringTop + normalized.y * ringHeight));
        }

        private void FloatLabel(Label label, Vector2 position, float seconds)
        {
            float width = partyEffects.layout.width > 0 ? partyEffects.layout.width : 1440f;
            float height = partyEffects.layout.height > 0 ? partyEffects.layout.height : 900f;
            label.AddToClassList("party-transient");
            label.style.left = Mathf.Clamp(position.x, 106, Mathf.Max(106, width - 106));
            label.style.top = Mathf.Clamp(position.y - 32, 14, Mathf.Max(14, height - 36));
            partyEffects.Add(label);
            bool compact = controller.CompactAnimations;
            if (!compact)
                label.style.opacity = 0;
            activeBubbles.Add(new ActiveBubble
            {
                Element = label,
                StartAt = now,
                Duration = seconds,
                Compact = compact
            });
        }

        private void BindChipHint(VisualElement element, string description)
        {
            element.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (chipHint == null || partyEffects == null)
                    return;
                Vector2 point = partyEffects.WorldToLocal(element.worldBound.center);
                float width = partyEffects.layout.width > 0 ? partyEffects.layout.width : 1440f;
                chipHint.style.left = Mathf.Clamp(point.x, 92, Mathf.Max(92, width - 92));
                chipHint.style.top = Mathf.Max(16, point.y - 23);
                chipHint.text = description;
                chipHint.style.display = DisplayStyle.Flex;
                chipHint.BringToFront();
            });
            element.RegisterCallback<PointerLeaveEvent>(_ => HideChipHint());
            element.RegisterCallback<DetachFromPanelEvent>(_ => HideChipHint());
        }

        private void HideChipHint()
        {
            if (chipHint != null)
                chipHint.style.display = DisplayStyle.None;
        }

        private void LaunchEffect(PartyMotion motion)
        {
            motion.AddToClassList("party-transient");
            partyEffects.Add(motion);
            motion.Start(now);
            activeMotions.Add(motion);
        }
    }
}
