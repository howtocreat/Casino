using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed partial class CasinoMenu
    {
        private VisualElement roomBody;
        private Label roomInfo;
        private Label clock;
        private VisualElement playerDetails;
        private int inspectedSeat = -1;
        private VisualElement roomOptions;
        private PartySnapshot displayed;
        private Button start;
        private Button nextHandButton;
        private TextField raiseInput;
        private Button copyEndpoint;
        private int standingsMatch;
        private int selectedHistoryHand = -1;
        private bool optionsDirty;

        private void ResetRoom()
        {
            roomBody = null;
            roomOptions = null;
            roomInfo = null;
            displayed = null;
            playerDetails = null;
            inspectedSeat = -1;
            replayOpen = false;
            propCount = 1;
            propNotice = null;
            giftingProps = false;
            standingsMatch = 0;
            selectedHistoryHand = -1;
            clock = null;
            start = null;
            nextHandButton = null;
            raiseInput = null;
            copyEndpoint = null;
            optionsDirty = false;
            ResetPartyEffects();
            ResetCardFlips();
            UnmountChatDrawer();
        }

        private void RenderRoom(PartySnapshot state)
        {
            bool phaseSwitched = displayed != null && (displayed.Phase == PartyPhase.Waiting) != (state.Phase == PartyPhase.Waiting);
            if (roomBody == null)
            {
                ResetRoom();
                ShowPage("lan-room", state.Phase == PartyPhase.Waiting ? "德州扑克 · 房间准备" : "德州扑克 · 局域网牌桌",
                    null, null);
                copyEndpoint = Button("一键复制直连地址", CopyDirectEndpoint, "party-copy-endpoint");
                pageTitleLabel.parent.AddToClassList("party-room-heading");
                pageTitleLabel.AddToClassList("party-ellipsis");
                copyEndpoint.AddToClassList("party-copy-endpoint");
                pageTitleLabel.parent.Add(copyEndpoint);
                content.EnableInClassList("party-game-page", state.Phase != PartyPhase.Waiting);
                roomInfo = Label(string.Empty, "party-muted party-wrap");
                content.Add(roomInfo);
                if (state.Phase == PartyPhase.Waiting && state.Seats[state.Me].Host)
                {
                    roomOptions = Box("party-panel party-options");
                    content.Add(roomOptions);
                }
                roomBody = Box("party-room-body");
                content.Add(roomBody);
                MountPartyOverlays();
            }
            else if (phaseSwitched)
            {
                if (pageTitleLabel != null)
                    pageTitleLabel.text = state.Phase == PartyPhase.Waiting ? "德州扑克 · 房间准备" : "德州扑克 · 局域网牌桌";
                content.EnableInClassList("party-game-page", state.Phase != PartyPhase.Waiting);
                bool showOptions = state.Phase == PartyPhase.Waiting && state.Seats[state.Me].Host;
                if (showOptions)
                {
                    if (roomOptions == null)
                    {
                        roomOptions = Box("party-panel party-options");
                        int bodyIndex = content.IndexOf(roomBody);
                        if (bodyIndex >= 0)
                            content.Insert(bodyIndex, roomOptions);
                        else
                            content.Add(roomOptions);
                    }
                    roomOptions.style.display = DisplayStyle.Flex;
                    BuildOptions(state.Settings);
                }
                else if (roomOptions != null)
                {
                    roomOptions.style.display = DisplayStyle.None;
                    optionsDirty = false;
                }
                if (state.Phase == PartyPhase.Waiting)
                    ResetCardFlips();
            }

            if (roomOptions != null && state.Phase == PartyPhase.Waiting &&
                (displayed == null || !SameSettings(displayed.Settings, state.Settings)))
                BuildOptions(state.Settings);

            CaptureLiveAnchors();
            PartySnapshot previous = displayed;
            displayed = state;
            bool keepRaise = raiseInput != null && previous?.Match == state.Match &&
                previous.Hand == state.Hand && previous.Revision == state.Revision && previous.Turn == state.Turn;
            string raiseDraft = keepRaise ? raiseInput.value : null;
            bool raiseFocused = keepRaise && root.panel?.focusController?.focusedElement is VisualElement focused &&
                (focused == raiseInput || raiseInput.Contains(focused));
            PruneMutedPlayers(state);
            SyncCardFlipSchedule(previous, state);

            roomInfo.style.display = state.Phase == PartyPhase.Waiting ? DisplayStyle.Flex : DisplayStyle.None;
            copyEndpoint.style.display = roomInfo.style.display;
            copyEndpoint.tooltip = DirectEndpoint();
            copyEndpoint.SetEnabled(copyEndpoint.tooltip != null);
            if (pageTitleLabel != null && state.Phase == PartyPhase.Waiting)
                pageTitleLabel.text = state.RoomId == null ? "德州扑克 · 房间准备" : "德州扑克 · 房间 " + state.RoomId.Substring(0, 8);
            roomInfo.text = SettingsLine(state.Settings) + (state.Settings.TurnSeconds == 0
                ? " · 不限时" : $" · 每次行动 {state.Settings.TurnSeconds} 秒");
            if (host != null && state.Phase == PartyPhase.Waiting)
                roomInfo.text += "\n直连端口 " + host.Port +
                    (string.IsNullOrWhiteSpace(localAddress) ? "" : " · 本机 " + localAddress) +
                    (discoveryNotice == null ? "" : "\n" + discoveryNotice);

            roomBody.Clear();
            activeCardFlips.Clear();
            clock = null;
            nextHandButton = null;
            raiseInput = null;
            voteClock = null;
            start = null;

            if (state.Phase == PartyPhase.Waiting)
                RenderWaiting(state);
            else
                RenderTable(state);
            if (raiseInput != null && raiseDraft != null)
            {
                raiseInput.value = raiseDraft;
                if (raiseFocused)
                    raiseInput.Q(className: "unity-text-field__input")?.Focus();
            }
            RefreshDetails();
            QueueTableEffects(previous, state);
            partyEffects?.BringToFront();
            menuTopBar.Dropdown.BringToFront();
        }

        private void ConfirmLeave()
        {
            if (displayed == null || displayed.Phase == PartyPhase.Waiting || displayed.Phase == PartyPhase.Finished)
            {
                ReturnFromLan();
                return;
            }

            ShowLeaveConfirmation(host == null
                ? "离开后，本场将自动托管弃牌。"
                : "关闭房间将结束所有玩家的本场对局。");
        }

        private void RenderWaiting(PartySnapshot state)
        {
            var seats = Box("party-row party-seat-row");
            foreach (PartySeatView member in state.Seats.Where(member => member.Seat < HoldemPartyServer.MaxPlayers || member.Profile != null))
                seats.Add(Seat(member, state, false));
            roomBody.Add(seats);

            var ready = Box("party-row party-ready-row");
            PartySeatView me = state.Seats[state.Me];
            if (!me.Spectator)
                ready.Add(Button(me.Ready ? "取消准备" : "我已准备", () => client.Send(new PartyMessage
                {
                    Kind = PartyMessageKind.Ready, Ready = !me.Ready
                }), "party-ready", primary: !me.Host));
            int readyCount = state.Seats.Count(seat => seat.Ready);
            int playerCount = state.Seats.Count(seat => seat.Profile != null && !seat.Spectator);
            ready.Add(Label($"{readyCount}/{playerCount} 人已准备", "party-muted"));
            if (me.Host)
            {
                start = Button("开始第一手", () => client.Send(new PartyMessage { Kind = PartyMessageKind.Start }), "party-start", primary: true);
                start.SetEnabled(playerCount >= 2 && playerCount == readyCount && !optionsDirty);
                ready.Add(start);
            }
            roomBody.Add(ready);
        }

        private void BuildOptions(PartySettings settings)
        {
            roomOptions.Clear();
            optionsDirty = false;
            roomOptions.Add(Label("房主设置", "party-section-title"));
            var fields = Box("party-row party-option-fields");
            var chips = NumberField("每人初始筹码", settings.StartingChips);
            chips.name = "party-starting-chips";
            var small = NumberField("小盲", settings.SmallBlind);
            var big = NumberField("大盲", settings.BigBlind);
            var hands = NumberField("计划局数", settings.Hands);
            hands.name = "party-planned-hands";
            string[] intervalLabels = { "关闭", "每 2 手", "每 3 手", "每 5 手" };
            int[] intervals = { 0, 2, 3, 5 };
            string[] timerLabels = { "15 秒", "25 秒", "不限时" };
            int[] timers = { 15, 25, 0 };
            string[] nextHandLabels = { "5 秒（默认）", "8 秒", "手动" };
            int[] nextHandValues = { 5, 8, 0 };
            var interval = new DropdownField("自动涨盲（锦标赛）", intervalLabels.ToList(), Math.Max(0, Array.IndexOf(intervals, settings.BlindInterval)))
            {
                name = "party-blind-interval"
            };
            var timer = new DropdownField("行动倒计时", timerLabels.ToList(), Math.Max(0, Array.IndexOf(timers, settings.TurnSeconds)))
            {
                name = "party-turn-seconds"
            };
            var nextHand = new DropdownField("下一手发牌节奏", nextHandLabels.ToList(), Math.Max(0, Array.IndexOf(nextHandValues, settings.NextHandSeconds)))
            {
                name = "party-next-hand-seconds"
            };
            interval.AddToClassList("party-field");
            timer.AddToClassList("party-field");
            nextHand.AddToClassList("party-field");
            var left = Box("party-option-group");
            left.Add(chips);
            left.Add(Presets(chips, 2000, 5000, 10000, 50000));
            var recommended = Label(string.Empty, "party-muted party-wrap");
            left.Add(recommended);
            var blindRow = Box("party-row party-blind-inputs");
            blindRow.Add(small);
            blindRow.Add(big);
            left.Add(blindRow);
            fields.Add(left);
            var right = Box("party-option-group");
            right.Add(hands);
            right.Add(Presets(hands, 5, 10, 15, 20));
            var rhythm = Box("party-row party-blind-inputs");
            rhythm.Add(interval);
            rhythm.Add(timer);
            right.Add(rhythm);
            var dealRhythm = Box("party-row party-blind-inputs");
            dealRhythm.Add(nextHand);
            right.Add(dealRhythm);
            fields.Add(right);
            roomOptions.Add(fields);

            var counts = Box("party-row party-stack");
            roomOptions.Add(counts);
            var footer = Box("party-row party-config-actions");
            var apply = Button("应用房间设置", () =>
            {
                if (Read(out PartySettings draft))
                    client.Send(new PartyMessage { Kind = PartyMessageKind.Configure, Settings = draft });
            }, "party-configure");
            footer.Add(apply);
            footer.Add(Label("应用设置后，所有人需重新确认准备。", "party-muted party-wrap"));
            roomOptions.Add(footer);

            chips.RegisterValueChangedCallback(_ =>
            {
                if (TryNumber(chips, out int amount))
                {
                    (int low, int high) = PartySettings.RecommendBlinds(amount);
                    small.SetValueWithoutNotify(low.ToString(CultureInfo.InvariantCulture));
                    big.SetValueWithoutNotify(high.ToString(CultureInfo.InvariantCulture));
                }
                Refresh();
            });
            small.RegisterValueChangedCallback(_ => Refresh());
            big.RegisterValueChangedCallback(_ => Refresh());
            hands.RegisterValueChangedCallback(_ => Refresh());
            interval.RegisterValueChangedCallback(_ => Refresh());
            timer.RegisterValueChangedCallback(_ => Refresh());
            nextHand.RegisterValueChangedCallback(_ => Refresh());
            Refresh();

            bool Read(out PartySettings draft)
            {
                bool startingOk = TryNumber(chips, out int buyIn);
                bool smallOk = TryNumber(small, out int little);
                bool bigOk = TryNumber(big, out int large);
                bool handsOk = TryNumber(hands, out int count);
                draft = new PartySettings
                {
                    StartingChips = buyIn, SmallBlind = little, BigBlind = large, Hands = count,
                    BlindInterval = intervals[Math.Clamp(interval.index, 0, intervals.Length - 1)],
                    TurnSeconds = timers[Math.Clamp(timer.index, 0, timers.Length - 1)],
                    NextHandSeconds = nextHandValues[Math.Clamp(nextHand.index, 0, nextHandValues.Length - 1)]
                };
                return startingOk && smallOk && bigOk && handsOk && draft.IsValid;
            }

            void Refresh()
            {
                bool valid = Read(out PartySettings draft);
                optionsDirty = !valid || !SameSettings(settings, draft);
                apply.SetEnabled(valid && optionsDirty);
                if (start != null && displayed != null)
                {
                    int seated = displayed.Seats.Count(seat => seat.Profile != null && !seat.Spectator);
                    start.SetEnabled(!optionsDirty && seated >= 2 && displayed.Seats.Count(seat => seat.Ready) == seated);
                }

                if (TryNumber(chips, out int amount))
                {
                    (int low, int high) = PartySettings.RecommendBlinds(amount);
                    recommended.text = $"推荐盲注 {low:N0}/{high:N0}，可自定义";
                }
                else
                    recommended.text = "请输入正整数筹码金额。";
                counts.Clear();
                if (TryNumber(chips, out int total) && TryNumber(small, out int sb) && TryNumber(big, out int bb) && bb > sb)
                    FillRack(counts, ChipStackAllocator.Allocate(total, sb, bb), true);
                else
                    counts.Add(Label("预览需要有效的筹码金额与小于大盲的小盲。", "party-muted party-wrap"));
            }
        }

        private static TextField NumberField(string title, int value)
        {
            var input = new TextField(title) { value = value.ToString(CultureInfo.InvariantCulture), maxLength = 13 };
            input.AddToClassList("party-field");
            return input;
        }

        private static bool TryNumber(TextField field, out int value)
        {
            bool valid = PartySettings.TryReadAmount(field.value, out long amount) && amount <= int.MaxValue;
            value = valid ? (int)amount : 0;
            return valid;
        }

        private static VisualElement Presets(TextField target, params int[] values)
        {
            var row = Box("party-row party-presets");
            foreach (int value in values)
                row.Add(Button(value.ToString("N0"), () => target.value = value.ToString(CultureInfo.InvariantCulture)));
            return row;
        }

        private static bool SameSettings(PartySettings a, PartySettings b) =>
            a.StartingChips == b.StartingChips && a.SmallBlind == b.SmallBlind && a.BigBlind == b.BigBlind &&
            a.Hands == b.Hands && a.BlindInterval == b.BlindInterval && a.TurnSeconds == b.TurnSeconds &&
            a.NextHandSeconds == b.NextHandSeconds;

        private static string ResolveTableTheme(PartySnapshot state)
        {
            string hostTheme = state?.Seats != null && state.Seats.Length > 0 ? state.Seats[0].Profile?.TableThemeId : null;
            if (!string.IsNullOrEmpty(hostTheme) && hostTheme != "table-green-felt")
                return hostTheme;
            return null;
        }

        private static string ResolveTableCardBack(PartySnapshot state)
        {
            string hostBack = state?.Seats != null && state.Seats.Length > 0 ? state.Seats[0].Profile?.CardBackId : null;
            if (!string.IsNullOrEmpty(hostBack) && hostBack != "card-back-crimson")
                return hostBack;
            return null;
        }

        private void RenderTable(PartySnapshot state)
        {
            PartySeatView me = state.Seats[state.Me];
            if (me.Spectator)
                roomBody.Add(Label("观战中 · 下一场可入座", "party-spectator-banner party-ellipsis"));

            var heading = Box("party-table-heading");
            var title = Box("party-row party-table-title");
            title.Add(Label($"第 {state.Hand:N0} / {state.PlannedHands:N0} 局 · 第 {state.BlindLevel:N0} 档 · {state.SmallBlind:N0} / {state.BigBlind:N0}", "party-board-heading party-ellipsis"));
            var replay = Button("上一手", () =>
            {
                inspectedSeat = -1;
                replayOpen = true;
                RefreshDetails();
            }, "party-previous-hand");
            replay.SetEnabled(state.PreviousHand != null);
            title.Add(replay);
            heading.Add(title);
            heading.Add(Label(state.Settings.BlindInterval == 0 ? "固定盲注" :
                $"距下次涨盲还剩 {state.HandsToBlind} 局   /   下级 {state.NextSmallBlind:N0} / {state.NextBigBlind:N0}", "party-muted party-ellipsis"));
            blink = Label(string.Empty, "party-blind-banner");
            heading.Add(blink);
            roomBody.Add(heading);

            if (state.Phase == PartyPhase.Finished)
                RenderStandings(state);

            var felt = Box("party-ring");
            felt.Add(new PartyFelt(ResolveTableTheme(state)));
            int perspective = me.Spectator ? 0 : state.Me;
            for (int seat = 0; seat < HoldemPartyServer.MaxPlayers; seat++)
            {
                VisualElement seated = Seat(state.Seats[seat], state, true);
                Vector2 anchor = RingSeats[(seat - perspective + HoldemPartyServer.MaxPlayers) % HoldemPartyServer.MaxPlayers];
                seated.AddToClassList("party-ring-seat");
                seated.EnableInClassList("party-ring-self", seat == state.Me);
                seated.EnableInClassList("party-ring-empty", state.Seats[seat].Profile == null);
                Place(seated, anchor);
                felt.Add(seated);
            }
            var table = Box("party-board party-ring-board");
            table.name = "party-pot-anchor";
            string street = new[] { "翻牌前", "翻牌", "转牌", "河牌" }[state.Street];
            table.Add(Label(street, "party-table-street"));
            var cards = Box("party-row party-board-cards");
            string tableBack = ResolveTableCardBack(state);
            for (int index = 0; index < 5; index++)
            {
                VisualElement tile = index < state.Board.Length
                    ? CardTileWithFlip(state.Board[index], false, tableBack, "board-" + index)
                    : Label("·", "party-card party-card-empty");
                tile.name = "party-board-card-" + index;
                cards.Add(tile);
            }
            table.Add(cards);
            table.Add(Label($"底池 {state.Pot:N0} · 零抽水", "party-pot"));
            felt.Add(table);
            roomBody.Add(felt);
            RefreshShowdownCards(state);

            var rail = Box("party-panel party-rail");
            var actions = Box("party-row party-action-row");
            if (state.Phase == PartyPhase.Playing)
            {
                string description = state.Turn == state.Me ? "轮到你行动" :
                    "轮到 " + state.Seats[state.Turn].Profile.Nickname;
                clock = Label(description, "party-name party-ellipsis");
                actions.Add(clock);
                if (!me.Spectator && state.Turn == state.Me)
                    AddActions(actions, rail, state);
            }
            else
            {
                string result = state.Showdown ? "摊牌结算" : "弃牌结算";
                actions.Add(Label(me.Spectator ? result : result + " · 你本手 " + Signed(me.Net), "party-name party-ellipsis"));
                if (state.Phase == PartyPhase.BetweenHands && me.Connected && !me.Spectator)
                {
                    nextHandButton = Button(FormatNextHandButtonText(state, me), ConfirmNextHand, "party-next", primary: !me.NextReady);
                    nextHandButton.EnableInClassList("party-next-confirmed", me.NextReady);
                    nextHandButton.SetEnabled(!me.NextReady);
                    actions.Add(nextHandButton);
                }
            }
            rail.Insert(0, actions);
            if (state.Pots.Length > 0)
            {
                var pots = Box("party-row party-pot-ledger");
                for (int index = 0; index < state.Pots.Length; index++)
                {
                    PartyPotView pot = state.Pots[index];
                    string winners = string.Join("、", pot.Winners.Select(seat => state.Seats[seat].Profile.Nickname));
                    pots.Add(Label((index == 0 ? "主池" : "边池 " + index) + $" {pot.Amount:N0} → " + winners, "party-muted party-wrap"));
                }
                rail.Add(pots);
            }
            var phrases = Box("party-row party-phrases");
            phrases.Add(Label("快捷短语", "party-name"));
            for (int index = 0; index < PartySocial.Phrases.Length; index++)
            {
                int value = index;
                phrases.Add(Button(PartySocial.Phrases[value], () => SendPhrase(value), "party-phrase-" + value));
            }
            rail.Add(phrases);
            var spectators = Box("party-row party-spectator-list");
            foreach (PartySeatView viewer in state.Seats.Where(seat => seat.Spectator && seat.Connected))
            {
                if (spectators.childCount == 0)
                    spectators.Add(Label("观战席", "party-muted party-ellipsis"));
                var spectator = Button(viewer.Profile.Nickname, () => InspectSeat(viewer.Seat), "party-seat-" + viewer.Seat);
                spectator.AddToClassList("party-ellipsis");
                spectators.Add(spectator);
            }
            if (spectators.childCount > 0)
                rail.Add(spectators);
            roomBody.Add(rail);
        }

        private void AddActions(VisualElement row, VisualElement rail, PartySnapshot state)
        {
            row.Add(Button("弃牌", () => client.Act(HoldemAction.Fold), "party-fold"));
            row.Add(state.ToCall == 0
                ? Button("过牌", () => client.Act(HoldemAction.Check), "party-check", primary: !state.MayRaise)
                : Button((state.ToCall == state.Seats[state.Me].Stack ? "跟注全押 " : "跟注 ") + state.ToCall.ToString("N0"),
                    () => client.Act(HoldemAction.Call), "party-call", primary: true));
            if (!state.MayRaise)
                return;

            var amount = new TextField
            {
                name = "party-raise-amount", value = state.MinimumRaiseTo.ToString(CultureInfo.InvariantCulture), maxLength = 14
            };
            amount.AddToClassList("party-bet-amount");
            raiseInput = amount;
            amount.tooltip = $"本轮总下注范围 {state.MinimumRaiseTo:N0}–{state.MaximumRaiseTo:N0}";
            row.Add(amount);
            row.Add(Button("加注到", () =>
            {
                if (!PartySettings.TryReadAmount(amount.value, out long total) ||
                    total < state.MinimumRaiseTo || total > state.MaximumRaiseTo)
                {
                    SetStatus($"本轮总下注须为 {state.MinimumRaiseTo:N0}–{state.MaximumRaiseTo:N0}。");
                    return;
                }
                client.Act(HoldemAction.Raise, total);
            }, "party-raise"));
            var bet = Box("party-row party-bet-controls");
            var slider = new Slider(0, 1) { name = "party-raise-slider" };
            slider.tooltip = amount.tooltip;
            slider.AddToClassList("party-raise-slider");
            long minimum = state.MinimumRaiseTo;
            long maximum = state.MaximumRaiseTo;
            long streetBet = state.Seats[state.Me].StreetBet;
            slider.SetEnabled(maximum > minimum);
            slider.RegisterValueChangedCallback(evt => SetAmount(minimum + (long)Math.Round(evt.newValue * (double)(maximum - minimum))));
            amount.RegisterValueChangedCallback(_ => SyncSlider());
            bet.Add(slider);
            AddRatio("1/2 池", 1, 2);
            AddRatio("2/3 池", 2, 3);
            AddRatio("满池", 1, 1);
            bet.Add(Button("全押", () => SetAmount(maximum), "party-all-in"));
            rail.Add(bet);

            var rack = Box("party-row party-bet-rack");
            rack.Add(Label("点筹码叠注", "party-muted"));
            FillRack(rack, state.Seats[state.Me].Chips, false, face =>
                SetAmount((PartySettings.TryReadAmount(amount.value, out long selected) ? Math.Clamp(selected, minimum, maximum) : minimum) + face),
                CosmeticCatalog.NormalizeId(CosmeticCategory.ChipStyle, state.Seats[state.Me].Profile.ChipStyleId));
            rail.Add(rack);

            void SetAmount(long selected)
            {
                amount.SetValueWithoutNotify(Math.Clamp(selected, minimum, maximum).ToString(CultureInfo.InvariantCulture));
                SyncSlider();
            }

            void SyncSlider()
            {
                if (maximum > minimum && PartySettings.TryReadAmount(amount.value, out long selected))
                    slider.SetValueWithoutNotify(Mathf.Clamp01((float)((selected - (double)minimum) / (maximum - minimum))));
            }

            void AddRatio(string name, int numerator, int denominator)
            {
                long afterCall = state.Pot + state.ToCall;
                long target = streetBet + state.ToCall + (afterCall * numerator + denominator - 1) / denominator;
                bet.Add(Button(name, () => SetAmount(target)));
            }
        }

        private string FormatNextHandButtonText(PartySnapshot state, PartySeatView me)
        {
            int online = state.Seats.Count(seat => seat.Profile != null && seat.Connected && !seat.Spectator);
            int confirmed = state.Seats.Count(seat => seat.Profile != null && seat.Connected && seat.NextReady);
            string detail;
            if (state.Settings.NextHandSeconds > 0 && state.NextHandCountdown >= 0)
            {
                int remaining = (int)Math.Ceiling(Math.Clamp(state.NextHandCountdown - (now - client.SnapshotAt), 0, state.Settings.NextHandSeconds));
                detail = $"({confirmed}/{online} · {remaining} 秒)";
            }
            else
                detail = $"({confirmed}/{online} · 手动)";
            return (me.NextReady ? "已确认下一手 " : "下一手 ") + detail;
        }

        private void UpdateClock()
        {
            if (client?.Snapshot == null)
                return;
            if (copyEndpoint?.ClassListContains("party-copy-checked") == true && now >= copyCheckedUntil)
            {
                copyEndpoint.text = "一键复制直连地址";
                copyEndpoint.RemoveFromClassList("party-copy-checked");
            }
            PartySnapshot state = client.Snapshot;
            if (clock != null && state.SecondsLeft >= 0 && state.Phase == PartyPhase.Playing && state.Turn >= 0 && state.Seats[state.Turn].Profile != null)
            {
                string name = state.Turn == state.Me ? "轮到你行动" : "轮到 " + state.Seats[state.Turn].Profile.Nickname;
                int remaining = TurnSecondsRemaining(state);
                string updated = name + " · " + remaining + " 秒";
                if (clock.text != updated)
                    clock.text = updated;
            }
            if (nextHandButton != null && nextHandButton.panel != null && state.Phase == PartyPhase.BetweenHands)
            {
                PartySeatView me = state.Seats[state.Me];
                string nextText = FormatNextHandButtonText(state, me);
                if (nextHandButton.text != nextText)
                    nextHandButton.text = nextText;
            }
        }

        private VisualElement Seat(PartySeatView seat, PartySnapshot state, bool playing)
        {
            var slotElement = Box("party-seat");
            slotElement.name = "party-seat-anchor-" + seat.Seat;
            if (seat.Profile == null)
            {
                slotElement.Add(Label("空座", "party-muted"));
                return slotElement;
            }

            slotElement.EnableInClassList("party-turn", state.Turn == seat.Seat);
            Button card = Button(string.Empty, () => InspectSeat(seat.Seat), "party-seat-" + seat.Seat);
            card.AddToClassList("party-seat-profile");
            card.Add(Avatar(seat.Profile));
            var identity = Box("party-seat-identity");
            identity.Add(Label(seat.Profile.Nickname + (state.Me == seat.Seat ? " · 你" : ""), "party-name party-ellipsis"));
            string title = TitleFor(seat.Profile);
            if (title != null && !playing)
                identity.Add(Label(title, "party-muted party-ellipsis"));
            card.Add(identity);
            slotElement.Add(card);

            if (!playing)
            {
                slotElement.Add(Label((seat.Host ? "房主 · " : "") + (seat.Ready ? "已准备" : "未准备"), "party-muted"));
                if (!seat.Host && state.Seats[state.Me].Host)
                    slotElement.Add(Button("移出房间", () => client.Send(new PartyMessage { Kind = PartyMessageKind.Kick, Seat = seat.Seat })));
                return slotElement;
            }

            var roles = new System.Collections.Generic.List<string>();
            if (state.Button == seat.Seat) roles.Add("庄家");
            if (state.SmallBlindSeat == seat.Seat) roles.Add("小盲");
            if (state.BigBlindSeat == seat.Seat) roles.Add("大盲");
            if (!seat.Connected) roles.Add("断线");
            if (seat.Watching) roles.Add("观战");
            else if (seat.Folded) roles.Add("弃牌");
            else if (seat.AllIn) roles.Add("全押");
            string role = string.Join(" · ", roles);
            if (role.Length > 0) slotElement.Add(Label(role, "party-muted party-ellipsis"));
            slotElement.Add(Label($"{seat.Stack:N0}" + (state.Phase == PartyPhase.Playing && seat.Paid > 0 ? $" · 已下 {seat.Paid:N0}" : ""), "party-amount party-ellipsis"));
            var stack = Box("party-row party-seat-stack");
            FillRack(stack, seat.Chips, false, chipStyle: CosmeticCatalog.NormalizeId(CosmeticCategory.ChipStyle, seat.Profile.ChipStyleId));
            slotElement.Add(stack);
            if (!seat.Watching || seat.Hole != null)
            {
                var cards = Box("party-row party-seat-cards");
                string seatBack = seat.Profile.CardBackId;
                if (seat.Hole != null)
                {
                    for (int i = 0; i < seat.Hole.Length; i++)
                    {
                        var tile = CardTileWithFlip(seat.Hole[i], true, seatBack, $"hole-{seat.Seat}-{i}");
                        tile.name = $"party-hole-card-{seat.Seat}-{i}";
                        cards.Add(tile);
                    }
                }
                else if (!seat.Folded)
                    for (int count = 0; count < 2; count++) cards.Add(BackCardTile(true, seatBack));
                string hand = state.Me == seat.Seat ? state.CurrentBestHandName ?? seat.HandName : null;
                if (seat.Seat == state.Me && seat.Hole != null)
                    cards.Add(Label(hand ?? "待成牌", "party-best-hand party-ellipsis"));
                slotElement.Add(cards);
            }
            if (seat.Seat != state.Me && !string.IsNullOrEmpty(seat.HandName))
                slotElement.Add(Label(seat.HandName, "party-muted party-ellipsis"));
            if (seat.BestFiveIndices != null)
            {
                slotElement.RegisterCallback<PointerEnterEvent>(_ => RefreshShowdownCards(state, seat));
                slotElement.RegisterCallback<PointerLeaveEvent>(_ => RefreshShowdownCards(state));
            }
            if (seat.Award > 0)
                slotElement.Add(Label("赢池 " + seat.Award.ToString("N0"), "party-changed"));
            if (state.Phase == PartyPhase.BetweenHands && seat.Connected && seat.NextReady)
            {
                slotElement.AddToClassList("party-seat-next-ready");
                slotElement.Add(Label("✓ 已确认下一手", "party-next-badge"));
            }
            return slotElement;
        }

        private void RefreshDetails()
        {
            if (playerDetails == null)
                return;
            if (replayOpen && displayed?.PreviousHand is PartyHandReplay replay)
            {
                playerDetails.style.display = DisplayStyle.Flex;
                ReplaceDetails(BuildReplay(displayed, replay));
                return;
            }
            PartySeatView seat = inspectedSeat < 0 ? null : displayed?.Seats[inspectedSeat];
            playerDetails.style.display = seat?.Profile == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (seat?.Profile == null)
            {
                playerDetails.Clear();
                return;
            }
            var card = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            card.AddToClassList("party-name-card");
            card.AddToClassList("phase-room-profile");
            var header = Box("party-row party-card-heading");
            header.Add(Label("雅客名片卡", "party-section-title"));
            header.Add(Button("关闭", () => CloseDetails(), "party-card-close"));
            card.Add(header);
            var identity = Box("party-row party-name-card-identity");
            identity.Add(Avatar(seat.Profile));
            var copy = Box("party-name-card-copy");
            copy.Add(Label(seat.Profile.Nickname, "party-name party-ellipsis"));
            string title = TitleFor(seat.Profile);
            if (title != null)
                copy.Add(Label(title, "party-changed party-ellipsis"));
            identity.Add(copy);
            card.Add(identity);
            BuildRoomCareerTabs(card, seat);
            if ((seat.Seat == displayed.Me || seat.Profile.PublicStats) && seat.Profile.Title != null)
            {
                AchievementDefinition honor = AchievementTracker.Catalog.FirstOrDefault(definition => definition.Id == seat.Profile.Title);
                if (honor != null)
                    card.Add(new AchievementMedalGraphic(honor.Tier, honor.Emblem, true, mini: true));
            }
            if (seat.Seat != displayed.Me)
            {
                bool isMuted = IsPlayerEffectsMuted(seat);
                var muteRow = Box("party-row party-card-mute-row");
                Button muteBtn = Button(isMuted ? "屏蔽此玩家动效：已开启" : "屏蔽此玩家动效：已关闭", () =>
                {
                    SetPlayerEffectsMuted(seat, !isMuted);
                    RefreshDetails();
                }, "party-mute-player-effects");
                muteBtn.EnableInClassList("party-mute-active", isMuted);
                muteRow.Add(muteBtn);
                card.Add(muteRow);
            }
            if (seat.Connected && seat.Seat != displayed.Me)
                card.Add(BuildPropPicker(seat));
            ReplaceDetails(card);
        }

        private void ReplaceDetails(ScrollView card)
        {
            ScrollView previous = playerDetails.Q<ScrollView>();
            VisualElement restoreFocus = null;
            if (previous != null && previous.ClassListContains("party-replay-card") == card.ClassListContains("party-replay-card"))
            {
                Vector2 offset = previous.scrollOffset;
                var focused = root.panel?.focusController?.focusedElement as VisualElement;
                if (offset.y > 0)
                    card.contentContainer.RegisterCallback<GeometryChangedEvent>(RestoreOffset);
                if (!string.IsNullOrEmpty(focused?.name) && previous.Contains(focused))
                    restoreFocus = card.Q(focused.name);

                void RestoreOffset(GeometryChangedEvent evt)
                {
                    card.contentContainer.UnregisterCallback<GeometryChangedEvent>(RestoreOffset);
                    card.scrollOffset = offset;
                }
            }
            playerDetails.Clear();
            playerDetails.Add(card);
            restoreFocus?.Focus();
        }

        private bool CloseDetails()
        {
            if ((!replayOpen && inspectedSeat < 0) || playerDetails == null || playerDetails.style.display.value == DisplayStyle.None)
                return false;
            replayOpen = false;
            inspectedSeat = -1;
            propNotice = null;
            giftingProps = false;
            playerDetails.Clear();
            playerDetails.style.display = DisplayStyle.None;
            return true;
        }

        private static VectorPlayingCard CardTile(int code, bool mini, string backSkinId = null)
        {
            Card card = HoldemPartyServer.Unpack(code);
            var tile = new VectorPlayingCard(overrideBackId: backSkinId);
            tile.AddToClassList("party-card");
            if (mini)
                tile.AddToClassList("party-card-small");
            tile.SetFace(card);
            return tile;
        }

        private static VectorPlayingCard BackCardTile(bool mini, string backSkinId = null)
        {
            var tile = new VectorPlayingCard(overrideBackId: backSkinId);
            tile.AddToClassList("party-card");
            if (mini)
                tile.AddToClassList("party-card-small");
            tile.SetBack();
            return tile;
        }

        private void FillRack(VisualElement row, long[] counts, bool all, Action<int> add = null, string chipStyle = null)
        {
            if (counts == null)
                return;
            if (all)
                row.Add(Label("每人配码", "party-muted"));
            for (int index = 0; index < counts.Length; index++)
            {
                if (!all && counts[index] == 0)
                    continue;
                int face = ChipStackAllocator.Denominations[index];
                var stack = new PartyChipColumn(index, counts[index], chipStyle);
                if (add == null)
                {
                    row.Add(stack);
                    BindChipHint(stack, stack.tooltip);
                }
                else
                {
                    Button chip = Button(string.Empty, () => add(face), "party-bet-chip-" + face);
                    chip.AddToClassList("party-bet-chip");
                    stack.pickingMode = PickingMode.Ignore;
                    chip.Add(stack);
                    chip.Add(Label(face.ToString("N0"), "party-bet-chip-face"));
                    chip.tooltip = stack.tooltip;
                    row.Add(chip);
                    BindChipHint(chip, stack.tooltip);
                }
            }
        }
    }
}
