using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed partial class CasinoMenu
    {
        private sealed class PartyCombo
        {
            internal PartySocialEvent Social;
            internal string Identity;
            internal string Trail;
            internal string Name;
            internal int Fired;
            internal int Landed;
            internal double NextLaunch;
            internal readonly Queue<double> Impacts = new Queue<double>();
        }

        private sealed class SeatImpact
        {
            internal int Seat;
            internal string Identity;
            internal Label Badge;
            internal VisualElement Ring;
            internal VisualElement Shaken;
            internal double At;
            internal bool Shake;
        }

        private readonly List<PartyCombo> combos = new List<PartyCombo>();
        private readonly List<SeatImpact> seatImpacts = new List<SeatImpact>();
        private bool partyWasCompact;

        private void StartPartyCombo(PartySocialEvent social, PartySeatView sender, bool focused)
        {
            string identity = MuteKeyFor(sender);
            string name = PartySocial.PropName(social.Value);
            if (social.Count > 1 || PartySocial.LocalPaidProp(social.Value) != null)
            {
                string target = displayed.Seats[social.Target].Profile?.Nickname ?? $"座位 {social.Target + 1}";
                AppendChatEntry(new ChatFeedEntry
                {
                    Kind = ChatEntryKind.Interaction,
                    Text = $"{sender.Profile.Nickname} → {target} · {name} ×{social.Count}"
                }, countUnread: sender.Seat != displayed.Me);
            }
            if (controller.CompactAnimations)
            {
                ShowPartyImpact(social.Target, identity, name + $" ×{social.Count}", Color.clear);
                return;
            }
            if (!focused && social.Count == 1 && social.Target == displayed.Me && PartySocial.LocalPaidProp(social.Value) == null)
                backgroundProp = (social, identity, now + 2.5);
            combos.Add(new PartyCombo
            {
                Social = social,
                Identity = identity,
                Name = name,
                Trail = PartyMotion.NormalizeEffect(sender.Profile.PartyEffectId),
                NextLaunch = now
            });
        }

        private void UpdatePartyCombos()
        {
            bool compact = controller.CompactAnimations;
            if (compact && !partyWasCompact)
            {
                controller.Audio.StopPartyImpacts();
                for (int i = seatImpacts.Count - 1; i >= 0; i--)
                    RemoveSeatImpact(i);
            }
            partyWasCompact = compact;
            for (int i = combos.Count - 1; i >= 0; i--)
            {
                PartyCombo combo = combos[i];
                PartySocialEvent social = combo.Social;
                if (combo.Identity != MuteKeyFor(displayed?.Seats[social.From]) || mutedEffectPlayers.Contains(combo.Identity) ||
                    displayed.Seats[social.Target].Profile == null)
                {
                    combos.RemoveAt(i);
                    continue;
                }
                if (compact)
                {
                    ShowPartyImpact(social.Target, combo.Identity, combo.Name + $" ×{social.Count}", Color.clear);
                    combos.RemoveAt(i);
                    continue;
                }
                PartyProp prop = (PartyProp)social.Value;
                if (combo.Fired < social.Count && now >= combo.NextLaunch)
                {
                    Vector2 from = Anchor(social.From);
                    Vector2 target = Anchor(social.Target);
                    LaunchEffect(new PartyMotion(from, target, PartyMotionKind.Flowers, .84f, combo.Trail, prop, combo.Identity,
                        UnityEngine.Random.Range(28f, 53f), UnityEngine.Random.Range(-12f, 12f)));
                    if (now - combo.NextLaunch >= .070)
                        combo.NextLaunch = now;
                    combo.NextLaunch += .070;
                    combo.Impacts.Enqueue(now + .55);
                    combo.Fired++;
                }
                if (combo.Impacts.Count > 0 && now >= combo.Impacts.Peek())
                {
                    combo.Impacts.Dequeue();
                    combo.Landed++;
                    ShowPartyImpact(social.Target, combo.Identity, combo.Name + $" ×{combo.Landed}",
                        PartyPropGraphic.ImpactColor(prop), prop is PartyProp.Egg or PartyProp.FoldingFan or PartyProp.Fan);
                    controller.Audio.PlayPartyImpact(PropCue(prop), 1 + Mathf.Min(.36f, (combo.Landed - 1) * .04f), combo.Identity, now);
                }
                if (combo.Landed == social.Count)
                    combos.RemoveAt(i);
            }
            for (int i = seatImpacts.Count - 1; i >= 0; i--)
            {
                SeatImpact impact = seatImpacts[i];
                float age = (float)(now - impact.At);
                if (age >= 1.6f)
                {
                    RemoveSeatImpact(i);
                    continue;
                }
                VisualElement slot = roomBody?.Q("party-seat-anchor-" + impact.Seat);
                Vector2 point = Anchor(impact.Seat);
                if (slot?.layout.width > 0 && slot.layout.height > 0)
                {
                    Rect bounds = slot.worldBound;
                    Vector2 top = partyEffects.WorldToLocal(bounds.min);
                    Vector2 bottom = partyEffects.WorldToLocal(bounds.max);
                    if (impact.Ring != null)
                    {
                        impact.Ring.style.left = top.x - 2;
                        impact.Ring.style.top = top.y - 2;
                        impact.Ring.style.width = bottom.x - top.x + 4;
                        impact.Ring.style.height = bottom.y - top.y + 4;
                        impact.Ring.style.opacity = Mathf.Clamp01(1 - age * 4);
                    }
                    point = ClampToOverlay(new Vector2(bottom.x - 30, top.y + 11));
                }
                impact.Badge.style.left = point.x;
                impact.Badge.style.top = point.y;
                if (impact.Shake)
                {
                    VisualElement avatar = slot?.Q<CasinoAvatar>();
                    if (avatar != impact.Shaken && impact.Shaken != null)
                        impact.Shaken.style.translate = StyleKeyword.Null;
                    impact.Shaken = avatar;
                    if (avatar != null)
                        avatar.style.translate = new Translate(Mathf.Sin(age * 76) * 4 * Mathf.Clamp01(1 - age * 5), 0);
                }
            }
        }

        private static CasinoSoundCue PropCue(PartyProp prop) => prop switch
        {
            PartyProp.Flowers or PartyProp.JadeThumb => CasinoSoundCue.PartyFlowers,
            PartyProp.Coffee => CasinoSoundCue.PartyCoffee,
            PartyProp.Egg => CasinoSoundCue.PartyEgg,
            PartyProp.IceWater => CasinoSoundCue.PartyIce,
            PartyProp.FoldingFan or PartyProp.Fan => CasinoSoundCue.PartyFan,
            PartyProp.GoldenIngot or PartyProp.DragonSalute => CasinoSoundCue.PlaqueThud,
            PartyProp.Fireworks or PartyProp.MacauFireworks => CasinoSoundCue.HonorUnlock,
            _ => CasinoSoundCue.PartyChampagne
        };

        private void ShowPartyImpact(int seat, string identity, string badge, Color color, bool shake = false, bool allIn = false)
        {
            for (int i = seatImpacts.Count - 1; i >= 0; i--)
                if (seatImpacts[i].Seat == seat && seatImpacts[i].Identity == identity)
                    RemoveSeatImpact(i);
            Label label = Label(badge, "party-impact-badge party-ellipsis party-transient");
            Vector2 anchor = Anchor(seat);
            label.style.left = anchor.x;
            label.style.top = anchor.y;
            VisualElement ring = null;
            if (color.a > 0)
            {
                ring = Box("party-impact-ring party-transient");
                ring.pickingMode = PickingMode.Ignore;
                ring.style.borderTopColor = ring.style.borderLeftColor = ring.style.borderRightColor = ring.style.borderBottomColor = color;
                if (allIn)
                {
                    var glow = new Color32(217, 75, 75, 60);
                    ring.style.backgroundColor = new StyleColor(glow);
                }
                partyEffects.Add(ring);
            }
            partyEffects.Add(label);
            seatImpacts.Add(new SeatImpact { Seat = seat, Identity = identity, Badge = label, Ring = ring, At = now, Shake = shake });
        }

        private void PulseAllIn(int seat)
        {
            bool compact = controller.CompactAnimations;
            ShowPartyImpact(seat, null, "全押", compact ? Color.clear : new Color32(245, 215, 138, 255), allIn: true);
            if (!compact)
                controller.Audio.PlayParty(CasinoSoundCue.PlaqueThud, .9f, .76f);
        }

        private void CancelPartyCombo(string identity)
        {
            combos.RemoveAll(combo => combo.Identity == identity);
            for (int i = activeMotions.Count - 1; i >= 0; i--)
                if (activeMotions[i].SourceIdentity == identity)
                {
                    activeMotions[i].RemoveFromHierarchy();
                    activeMotions.RemoveAt(i);
                }
            for (int i = seatImpacts.Count - 1; i >= 0; i--)
                if (seatImpacts[i].Identity == identity)
                    RemoveSeatImpact(i);
            if (backgroundProp?.Identity == identity)
                backgroundProp = null;
            controller.Audio.StopPartyImpacts(identity);
        }

        private void RemoveSeatImpact(int index)
        {
            SeatImpact impact = seatImpacts[index];
            impact.Badge.RemoveFromHierarchy();
            impact.Ring?.RemoveFromHierarchy();
            if (impact.Shaken != null)
                impact.Shaken.style.translate = StyleKeyword.Null;
            seatImpacts.RemoveAt(index);
        }

        private void ClearPartyCombos()
        {
            combos.Clear();
            for (int i = seatImpacts.Count - 1; i >= 0; i--)
                RemoveSeatImpact(i);
            controller.Audio.StopPartyImpacts();
        }
    }
}
