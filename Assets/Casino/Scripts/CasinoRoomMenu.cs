using System;
using System.Globalization;
using System.Linq;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed partial class CasinoMenu
    {
        private VisualElement roomBody;
        private Label roomInfo;
        private Label clock;
        private Label playerDetails;
        private int inspectedSeat = -1;
        private VisualElement roomOptions;
        private PartySnapshot displayed;
        private Button start;
        private bool optionsDirty;

        private void ResetRoom()
        {
            roomBody = null;
            roomOptions = null;
            roomInfo = null;
            displayed = null;
            playerDetails = null;
            inspectedSeat = -1;
            clock = null;
            start = null;
            optionsDirty = false;
        }

        private void RenderRoom(PartySnapshot state)
        {
            if (roomBody == null || (displayed.Phase == PartyPhase.Waiting) != (state.Phase == PartyPhase.Waiting))
            {
                ResetRoom();
                ShowPage("lan-room", state.Phase == PartyPhase.Waiting ? "德州扑克 · 房间准备" : "德州扑克 · 局域网牌桌",
                    host == null ? "离开房间" : "关闭房间", ConfirmLeave);
                roomInfo = Label(string.Empty, "party-muted party-wrap");
                content.Add(roomInfo);
                if (state.Phase == PartyPhase.Waiting && state.Seats[state.Me].Host)
                {
                    roomOptions = Box("party-panel party-options");
                    content.Add(roomOptions);
                }
                roomBody = Box("party-room-body");
                content.Add(roomBody);
            }

            if (roomOptions != null && (displayed == null || !SameSettings(displayed.Settings, state.Settings)))
                BuildOptions(state.Settings);
            displayed = state;
            roomInfo.text = SettingsLine(state.Settings) + (state.Settings.TurnSeconds == 0
                ? " · 不限时" : $" · 每次行动 {state.Settings.TurnSeconds} 秒");
            if (host != null && state.Phase == PartyPhase.Waiting)
                roomInfo.text += "\n直连端口 " + host.Port +
                    (string.IsNullOrWhiteSpace(localAddress) ? "" : " · 本机 " + localAddress) +
                    (discoveryNotice == null ? "" : "\n" + discoveryNotice);
            roomBody.Clear();
            clock = null;
            start = null;
            playerDetails = null;

            if (state.Phase == PartyPhase.Waiting)
                RenderWaiting(state);
            else
                RenderTable(state);
        }

        private void ConfirmLeave()
        {
            if (displayed == null || displayed.Phase == PartyPhase.Waiting || displayed.Phase == PartyPhase.Finished)
            {
                OpenLobby();
                return;
            }

            var confirm = Box("party-row party-leave-confirm");
            confirm.Add(Label(host == null ? "离开后，本场将自动托管弃牌。" : "关闭房间将结束所有玩家的本场对局。", "party-wrap"));
            confirm.Add(Button("确认离开", OpenLobby, "party-confirm-leave"));
            confirm.Add(Button("继续游戏", confirm.RemoveFromHierarchy));
            if (content.Q(className: "party-leave-confirm") == null)
                content.Insert(1, confirm);
        }

        private void RenderWaiting(PartySnapshot state)
        {
            var seats = Box("party-row party-seat-row");
            foreach (PartySeatView member in state.Seats)
                seats.Add(Seat(member, state, false));
            roomBody.Add(seats);
            MountDetails();

            var ready = Box("party-row party-ready-row");
            PartySeatView me = state.Seats[state.Me];
            ready.Add(Button(me.Ready ? "取消准备" : "我已准备", () => client.Send(new PartyMessage
            {
                Kind = PartyMessageKind.Ready, Ready = !me.Ready
            }), "party-ready", primary: !me.Host));
            int readyCount = state.Seats.Count(seat => seat.Ready);
            int playerCount = state.Seats.Count(seat => seat.Profile != null);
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
            var small = NumberField("小盲", settings.SmallBlind);
            var big = NumberField("大盲", settings.BigBlind);
            var hands = NumberField("计划局数", settings.Hands);
            hands.name = "party-planned-hands";
            string[] intervalLabels = { "关闭", "每 2 手", "每 3 手", "每 5 手" };
            int[] intervals = { 0, 2, 3, 5 };
            string[] timerLabels = { "15 秒", "25 秒", "不限时" };
            int[] timers = { 15, 25, 0 };
            var interval = new DropdownField("自动涨盲", intervalLabels.ToList(), Array.IndexOf(intervals, settings.BlindInterval));
            var timer = new DropdownField("行动倒计时", timerLabels.ToList(), Array.IndexOf(timers, settings.TurnSeconds));
            interval.AddToClassList("party-field");
            timer.AddToClassList("party-field");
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
                    BlindInterval = intervals[interval.index], TurnSeconds = timers[timer.index]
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
                    int seated = displayed.Seats.Count(seat => seat.Profile != null);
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
            var input = new TextField(title) { value = value.ToString(CultureInfo.InvariantCulture), maxLength = 10 };
            input.AddToClassList("party-field");
            return input;
        }

        private static bool TryNumber(TextField field, out int value) =>
            int.TryParse(field.value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;

        private static VisualElement Presets(TextField target, params int[] values)
        {
            var row = Box("party-row party-presets");
            foreach (int value in values)
                row.Add(Button(value.ToString("N0"), () => target.value = value.ToString(CultureInfo.InvariantCulture)));
            return row;
        }

        private static bool SameSettings(PartySettings a, PartySettings b) =>
            a.StartingChips == b.StartingChips && a.SmallBlind == b.SmallBlind && a.BigBlind == b.BigBlind &&
            a.Hands == b.Hands && a.BlindInterval == b.BlindInterval && a.TurnSeconds == b.TurnSeconds;

        private void RenderTable(PartySnapshot state)
        {
            if (state.Phase == PartyPhase.Finished)
            {
                var finish = Box("party-panel party-finish");
                finish.Add(Label($"本场结束 · 共 {state.Hand} 手", "party-section-title"));
                foreach (PartySeatView player in state.Seats.Where(seat => seat.Profile != null).OrderByDescending(seat => seat.Stack))
                    finish.Add(Label($"{player.Profile.Nickname}   {player.Stack:N0}   ({Signed(player.Stack - state.Settings.StartingChips)})", "party-wrap"));
                roomBody.Add(finish);
            }

            var felt = Box("party-felt");
            var top = Box("party-row party-seat-row");
            var bottom = Box("party-row party-seat-row");
            for (int seat = 0; seat < state.Seats.Length; seat++)
                (seat < 4 ? top : bottom).Add(Seat(state.Seats[seat], state, true));
            felt.Add(top);
            var table = Box("party-board");
            string street = new[] { "翻牌前", "翻牌", "转牌", "河牌" }[state.Street];
            table.Add(Label($"第 {state.Hand}/{state.Settings.Hands} 手 · {street} · 盲注 {state.SmallBlind:N0}/{state.BigBlind:N0}", "party-board-heading"));
            var cards = Box("party-row party-board-cards");
            for (int index = 0; index < 5; index++)
                cards.Add(index < state.Board.Length ? CardTile(state.Board[index], false) : Label("·", "party-card party-card-empty"));
            table.Add(cards);
            table.Add(Label($"底池 {state.Pot:N0} · 零抽水", "party-pot"));
            for (int index = 0; index < state.Pots.Length; index++)
            {
                PartyPotView pot = state.Pots[index];
                string winners = string.Join("、", pot.Winners.Select(seat => state.Seats[seat].Profile.Nickname));
                table.Add(Label((index == 0 ? "主池" : "边池 " + index) + $" {pot.Amount:N0} → " + winners, "party-muted party-wrap"));
            }
            felt.Add(table);
            felt.Add(bottom);
            roomBody.Add(felt);

            PartySeatView me = state.Seats[state.Me];
            var rail = Box("party-panel party-rail");
            var mine = Box("party-row party-stack");
            mine.Add(Label("你的筹码", "party-name"));
            FillRack(mine, me.Chips, false);
            rail.Add(mine);
            var actions = Box("party-row party-action-row");
            if (state.Phase == PartyPhase.Playing)
            {
                string description = state.Turn == state.Me ? "轮到你行动" :
                    "轮到 " + state.Seats[state.Turn].Profile.Nickname;
                clock = Label(description, "party-name");
                actions.Add(clock);
                if (state.Turn == state.Me)
                    AddActions(actions, state);
                else if (me.Watching)
                    actions.Add(Label("筹码已用完 · 观战中", "party-muted"));
            }
            else
            {
                string result = state.Showdown ? "摊牌结算" : "弃牌结算";
                actions.Add(Label(result + " · 你本手 " + Signed(me.Net), "party-name"));
                if (state.Phase == PartyPhase.BetweenHands && me.Host)
                    actions.Add(Button("发下一手", () => client.Send(new PartyMessage { Kind = PartyMessageKind.Next, Hand = state.Hand }),
                        "party-next", primary: true));
                if (state.Phase == PartyPhase.BetweenHands && !me.Host)
                    actions.Add(Label("等待房主发牌", "party-muted"));
            }
            rail.Add(actions);
            roomBody.Add(rail);
            MountDetails();
        }

        private void AddActions(VisualElement row, PartySnapshot state)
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
                name = "party-raise-amount", value = state.MinimumRaiseTo.ToString(CultureInfo.InvariantCulture), maxLength = 12
            };
            amount.AddToClassList("party-bet-amount");
            amount.tooltip = $"本轮总下注范围 {state.MinimumRaiseTo:N0}–{state.MaximumRaiseTo:N0}";
            row.Add(amount);
            row.Add(Button("加注到", () =>
            {
                if (!long.TryParse(amount.value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long total) ||
                    total < state.MinimumRaiseTo || total > state.MaximumRaiseTo)
                {
                    SetStatus($"本轮总下注须为 {state.MinimumRaiseTo:N0}–{state.MaximumRaiseTo:N0}。");
                    return;
                }
                client.Act(HoldemAction.Raise, total);
            }, "party-raise"));
            row.Add(Button("全押", () => client.Act(HoldemAction.Raise, state.MaximumRaiseTo), "party-all-in"));
        }

        private void UpdateClock()
        {
            if (clock == null || client.Snapshot.SecondsLeft < 0)
                return;
            PartySnapshot state = client.Snapshot;
            string name = state.Turn == state.Me ? "轮到你行动" : "轮到 " + state.Seats[state.Turn].Profile.Nickname;
            int remaining = (int)Math.Ceiling(Math.Clamp(state.SecondsLeft - (now - client.SnapshotAt), 0, state.Settings.TurnSeconds));
            string updated = name + " · " + remaining + " 秒";
            if (clock.text != updated)
                clock.text = updated;
        }

        private VisualElement Seat(PartySeatView seat, PartySnapshot state, bool playing)
        {
            var slotElement = Box("party-seat");
            if (seat.Profile == null)
            {
                slotElement.Add(Label($"{seat.Seat + 1}  空座", "party-muted"));
                return slotElement;
            }

            slotElement.EnableInClassList("party-turn", state.Turn == seat.Seat);
            Button card = Button(string.Empty, () =>
            {
                inspectedSeat = seat.Seat;
                RefreshDetails();
            }, "party-seat-" + seat.Seat);
            card.AddToClassList("party-seat-profile");
            card.Add(Avatar(seat.Profile));
            var identity = Box("party-seat-identity");
            identity.Add(Label(seat.Profile.Nickname + (state.Me == seat.Seat ? " · 你" : ""), "party-name party-wrap"));
            string title = TitleFor(seat.Profile);
            if (title != null)
                identity.Add(Label(title, "party-muted party-wrap"));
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
            if (state.Button == seat.Seat) roles.Add("按钮");
            if (state.SmallBlindSeat == seat.Seat) roles.Add("小盲");
            if (state.BigBlindSeat == seat.Seat) roles.Add("大盲");
            if (!seat.Connected) roles.Add("断线");
            if (seat.Watching) roles.Add("观战");
            else if (seat.Folded) roles.Add("弃牌");
            else if (seat.AllIn) roles.Add("全押");
            string role = string.Join(" · ", roles);
            if (role.Length > 0) slotElement.Add(Label(role, "party-muted party-wrap"));
            slotElement.Add(Label($"筹码 {seat.Stack:N0}" + (state.Phase == PartyPhase.Playing && seat.Paid > 0 ? $" · 已下 {seat.Paid:N0}" : ""), "party-wrap"));
            if (seat.ChangedChips)
                slotElement.Add(Label("自动换零", "party-changed"));
            if (!seat.Watching || seat.Hole != null)
            {
                var cards = Box("party-row party-seat-cards");
                if (seat.Hole != null)
                    foreach (int code in seat.Hole) cards.Add(CardTile(code, true));
                else if (!seat.Folded)
                    for (int count = 0; count < 2; count++) cards.Add(Label("◇", "party-card party-card-back party-card-small"));
                slotElement.Add(cards);
            }
            if (!string.IsNullOrEmpty(seat.HandName))
                slotElement.Add(Label(seat.HandName, "party-muted"));
            if (seat.Award > 0)
                slotElement.Add(Label("赢池 " + seat.Award.ToString("N0"), "party-changed"));
            return slotElement;
        }

        private void MountDetails()
        {
            playerDetails = Label(string.Empty, "party-panel party-wrap party-details");
            roomBody.Add(playerDetails);
            RefreshDetails();
        }

        private void RefreshDetails()
        {
            PartySeatView seat = inspectedSeat < 0 ? null : displayed?.Seats[inspectedSeat];
            playerDetails.style.display = seat?.Profile == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (seat?.Profile == null)
                return;
            PartyCareer career = seat.Seat == displayed.Me ? profile.Career : seat.Profile.Career;
            playerDetails.text = seat.Profile.Nickname + "\n" + (career == null ? "此玩家隐藏了战绩。" : CareerLine(career));
        }

        private static Label CardTile(int code, bool mini)
        {
            Card card = HoldemPartyServer.Unpack(code);
            var label = Label(card.RankText + card.SuitSymbol, mini ? "party-card party-card-small" : "party-card");
            label.EnableInClassList("party-card-red", card.IsRed);
            return label;
        }

        private static void FillRack(VisualElement row, long[] counts, bool all)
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
                var chip = Label($"{face:N0} × {counts[index]:N0}", face >= 5000 ? "party-chip party-plaque" : "party-chip");
                row.Add(chip);
            }
            if (!all && counts.All(count => count == 0))
                row.Add(Label("0 · 观战", "party-muted"));
        }
    }
}
