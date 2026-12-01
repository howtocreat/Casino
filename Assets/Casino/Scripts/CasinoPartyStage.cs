using System;
using System.Collections.Generic;
using System.Linq;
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

        private readonly Queue<PartySocialEvent> pendingSocial = new Queue<PartySocialEvent>();
        private readonly List<Action> tableEffects = new List<Action>();
        private VisualElement partyEffects;
        private VisualElement honorBanner;
        private Label blink;
        private Label voteClock;
        private Label chipHint;
        private double blinkUntil;
        private double honorUntil;
        private double nextSocialAt;

        private static void Place(VisualElement element, Vector2 anchor)
        {
            element.style.left = Length.Percent(100 * anchor.x);
            element.style.top = Length.Percent(100 * anchor.y);
        }

        private void MountPartyOverlays()
        {
            playerDetails = Box("party-card-scrim");
            playerDetails.style.display = DisplayStyle.None;
            playerDetails.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == playerDetails)
                {
                    inspectedSeat = -1;
                    RefreshDetails();
                }
            });
            menuRoot.Add(playerDetails);
            partyEffects = Box("party-effects");
            partyEffects.pickingMode = PickingMode.Ignore;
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
            blinkUntil = honorUntil = 0;
            tableEffects.Clear();
        }

        private void RenderStandings(PartySnapshot state)
        {
            var scroll = Box("party-ledger");
            scroll.Add(Label("本场雅局荣耀结算榜", "party-section-title"));
            scroll.Add(Label($"已结算 {state.Hand:N0} 局", "party-muted"));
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
                identity.Add(Label(seat.Profile.Nickname, "party-name party-wrap"));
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

        private void SendInteraction(bool phrase, int value, int target)
        {
            if (now < nextSocialAt)
            {
                SetStatus("互动冷却中，稍等片刻。");
                return;
            }
            nextSocialAt = now + PartySocial.Cooldown;
            SetStatus(null);
            client.Send(new PartyMessage { Kind = phrase ? PartyMessageKind.Phrase : PartyMessageKind.Prop, Action = value, Seat = target });
            if (!phrase)
            {
                inspectedSeat = -1;
                RefreshDetails();
            }
        }

        private void QueueTableEffects(PartySnapshot previous, PartySnapshot state)
        {
            if (state.Phase == PartyPhase.Waiting)
                return;

            if (previous != null && (previous.Phase == PartyPhase.Finished) != (state.Phase == PartyPhase.Finished))
            {
                foreach (VisualElement effect in partyEffects.Query(className: "party-transient").ToList())
                    effect.RemoveFromHierarchy();
            }

            bool sameMatch = previous != null && previous.Match == state.Match;
            if (sameMatch && state.BlindLevel > previous.BlindLevel && (state.SmallBlind > previous.SmallBlind || state.BigBlind > previous.BigBlind))
            {
                blinkUntil = now + 3.4;
                controller.Audio.PlayParty(CasinoSoundCue.BlindsUp);
            }
            bool settled = state.Phase != PartyPhase.Playing &&
                (!sameMatch || previous.Phase == PartyPhase.Playing || state.Hand != previous.Hand);
            bool newAction = !sameMatch || previous.Hand != state.Hand || previous.Revision != state.Revision || settled;
            bool chipSound = false;
            foreach (PartySeatView seat in state.Seats)
            {
                if (seat.ChangedChips && newAction)
                {
                    chipSound = true;
                    tableEffects.Add(() => ShowChipEffect(seat.Seat, false, "自动换零"));
                }
                if (settled && seat.Award > 0)
                {
                    chipSound = true;
                    tableEffects.Add(() => ShowChipEffect(seat.Seat, true, "+" + seat.Award.ToString("N0")));
                }
            }
            if (chipSound)
                controller.Audio.PlayParty(CasinoSoundCue.ChipClink, .9f);
        }

        private void ShowChipEffect(int seat, bool payout, string message)
        {
            Vector2 anchor = Anchor(seat);
            var label = Label(message, "party-effect-bubble party-effect-chip");
            FloatLabel(label, anchor, 1.5f);
            if (!controller.CompactAnimations)
                LaunchEffect(new PartyMotion(payout ? Anchor(-1) : anchor, anchor, payout ? PartyMotionKind.Payout : PartyMotionKind.Change, .95f));
        }

        private void UpdatePartyEffects()
        {
            if (partyEffects == null)
                return;
            if (blink != null)
            {
                string text = now < blinkUntil ? $"涨盲 · {displayed.SmallBlind:N0} / {displayed.BigBlind:N0}" : string.Empty;
                if (blink.text != text)
                {
                    blink.EnableInClassList("party-blind-active", text.Length > 0);
                    blink.text = text;
                }
            }
            if (voteClock != null && voteClock.panel != null && displayed.VoteSeconds >= 0)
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

            VisualElement first = roomBody.Q(className: "party-seat");
            if (first == null || !(first.layout.width > 0))
                return;
            foreach (Action effect in tableEffects)
                effect();
            tableEffects.Clear();
            while (pendingSocial.Count > 0)
                ShowInteraction(pendingSocial.Dequeue());
        }

        private void ShowPartyMedal(AchievementDefinition definition)
        {
            honorBanner = Box("honor-toast-overlay party-honor-banner");
            honorBanner.name = "party-honor-unlock";
            honorBanner.pickingMode = PickingMode.Ignore;
            var medal = new AchievementMedalGraphic(definition.Tier, definition.Emblem, true, mini: true);
            medal.pickingMode = PickingMode.Ignore;
            honorBanner.Add(medal);
            var text = Box("honor-toast-copy");
            text.pickingMode = PickingMode.Ignore;
            text.Add(Label("联机雅局 · 成就解锁", "honor-toast-eyebrow"));
            text.Add(Label(definition.Title, "honor-toast-title"));
            honorBanner.Add(text);
            partyEffects.Add(honorBanner);
            honorUntil = now + 3.2;
            controller.Audio.PlayParty(CasinoSoundCue.HonorUnlock, .7f);
        }

        private void ShowInteraction(PartySocialEvent social)
        {
            PartySeatView sender = displayed.Seats[social.From];
            if (sender.Profile == null)
                return;
            if (social.Phrase)
            {
                FloatLabel(Label(PartySocial.Phrases[social.Value], "party-effect-bubble"), Anchor(social.From), 2.8f);
                return;
            }

            Vector2 from = Anchor(social.From);
            Vector2 target = Anchor(social.Target);
            bool blocked = controller.BlockPranks && social.Value >= (int)PartyProp.Egg;
            bool animate = !blocked && !controller.CompactAnimations;
            if (animate)
            {
                float duration = social.Value == (int)PartyProp.Egg ? 3.05f : 1.7f;
                LaunchEffect(new PartyMotion(from, target, (PartyMotionKind)social.Value, duration));
            }
            if (!blocked)
            {
                var cue = (CasinoSoundCue)((int)CasinoSoundCue.PartyFlowers + social.Value);
                if (animate)
                    partyEffects.schedule.Execute(() => controller.Audio.PlayParty(cue, .8f)).StartingIn(480);
                else
                    controller.Audio.PlayParty(cue, .8f);
            }
            FloatLabel(Label(sender.Profile.Nickname + " · " + PartySocial.Props[social.Value], "party-effect-bubble"), target, 2.5f);
        }

        private Vector2 Anchor(int seat)
        {
            VisualElement anchor = roomBody.Q(seat < 0 ? "party-pot-anchor" : "party-seat-" + seat);
            if (anchor == null || !(anchor.layout.width > 0))
                return new Vector2(partyEffects.layout.width / 2, 140);
            Vector2 position = partyEffects.WorldToLocal(anchor.worldBound.center);
            position.x = Mathf.Clamp(position.x, 34, Mathf.Max(34, partyEffects.layout.width - 34));
            position.y = Mathf.Clamp(position.y, 56, Mathf.Max(56, partyEffects.layout.height - 48));
            return position;
        }

        private void FloatLabel(Label label, Vector2 position, float seconds)
        {
            label.AddToClassList("party-transient");
            label.style.left = Mathf.Clamp(position.x, 106, Mathf.Max(106, partyEffects.layout.width - 106));
            label.style.top = Mathf.Clamp(position.y - 32, 14, Mathf.Max(14, partyEffects.layout.height - 36));
            partyEffects.Add(label);
            if (controller.CompactAnimations)
                label.schedule.Execute(label.RemoveFromHierarchy).StartingIn((long)(seconds * 1000));
            else
            {
                double start = now;
                label.style.opacity = 0;
                label.schedule.Execute(() =>
                {
                    float age = (float)(now - start);
                    if (age >= seconds)
                        label.RemoveFromHierarchy();
                    else
                        label.style.opacity = Mathf.Clamp01(Mathf.Min(age / .16f, (seconds - age) / .25f));
                }).Every(16);
            }
        }

        private void BindChipHint(VisualElement element, string description)
        {
            element.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (chipHint == null)
                    return;
                Vector2 point = partyEffects.WorldToLocal(element.worldBound.center);
                chipHint.style.left = Mathf.Clamp(point.x, 92, Mathf.Max(92, partyEffects.layout.width - 92));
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
            motion.Start();
        }
    }
}
