using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed partial class CasinoMenu
    {
        private bool replayOpen;
        private double copyCheckedUntil;
        private int propCount = 1;
        private string propNotice;
        private int rechargeCost;
        private int nextPropRequestId;
        private readonly Dictionary<int, (PartyProp Prop, int Count)> pendingPropCharges =
            new Dictionary<int, (PartyProp, int)>();

        private string DirectEndpoint()
        {
            if (host == null)
                return connectedEndpoint.Port > 0 ? $"{connectedEndpoint.Address}:{connectedEndpoint.Port}" : null;
            string address = localAddress?.Split(new[] { " / " }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            return $"{address ?? "127.0.0.1"}:{host.Port}";
        }

        private void CopyDirectEndpoint()
        {
            string endpoint = DirectEndpoint();
            if (endpoint == null)
                return;
            GUIUtility.systemCopyBuffer = endpoint;
            copyCheckedUntil = now + 2;
            copyEndpoint.text = "✓ 已复制";
            copyEndpoint.AddToClassList("party-copy-checked");
        }

        private void ConfirmNextHand()
        {
            PartySnapshot state = displayed;
            if (state == null || state.Phase != PartyPhase.BetweenHands ||
                nextHandButton?.enabledInHierarchy != true)
                return;
            nextHandButton.SetEnabled(false);
            client.Send(new PartyMessage { Kind = PartyMessageKind.Next, Match = state.Match, Hand = state.Hand });
        }

        private bool HandlePartyShortcut(KeyCode key)
        {
            if (key == KeyCode.Space && nextHandButton?.enabledInHierarchy == true)
            {
                ConfirmNextHand();
                return true;
            }
            if (displayed.Phase != PartyPhase.Playing || displayed.Turn != displayed.Me || displayed.Seats[displayed.Me].Spectator)
                return false;
            switch (key)
            {
                case KeyCode.F:
                    client.Act(HoldemAction.Fold);
                    return true;
                case KeyCode.C:
                    client.Act(displayed.ToCall == 0 ? HoldemAction.Check : HoldemAction.Call);
                    return true;
                case KeyCode.R when displayed.MayRaise && raiseInput?.enabledInHierarchy == true:
                    raiseInput.Focus();
                    raiseInput.Q(className: "unity-text-field__input")?.Focus();
                    return true;
                default:
                    return false;
            }
        }

        private void InspectSeat(int seat)
        {
            if (inspectedSeat != seat)
            {
                propNotice = null;
                rechargeCost = 0;
                playerDetails?.Clear();
            }
            replayOpen = false;
            inspectedSeat = seat;
            RefreshDetails();
        }

        private void RefreshSeatCosmetics(int index, PartyCosmetics cosmetics)
        {
            if (displayed?.Seats[index].Profile is not PartyCard card || roomBody == null)
                return;
            cosmetics.Apply(card);
            PartySeatView seat = displayed.Seats[index];
            VisualElement old = roomBody.Q("party-seat-anchor-" + index);
            if (old?.parent != null)
            {
                VisualElement parent = old.parent;
                bool playing = displayed.Phase != PartyPhase.Waiting;
                VisualElement refreshed = Seat(seat, displayed, playing);
                if (playing)
                {
                    refreshed.AddToClassList("party-ring-seat");
                    refreshed.EnableInClassList("party-ring-self", index == displayed.Me);
                    refreshed.style.left = old.style.left;
                    refreshed.style.top = old.style.top;
                }
                parent.Insert(parent.IndexOf(old), refreshed);
                old.RemoveFromHierarchy();
                RefreshShowdownCards(displayed);
            }
            if (inspectedSeat == index || index == displayed.Me && inspectedSeat >= 0)
                RefreshDetails();
        }

        private void RefreshShowdownCards(PartySnapshot state, PartySeatView selected = null)
        {
            if (!state.Showdown)
                return;
            PartySeatView best = selected ?? (state.Seats[state.Me].BestFiveIndices != null
                ? state.Seats[state.Me]
                : state.Seats.Where(seat => seat.BestFiveIndices != null).OrderByDescending(seat => seat.Award).FirstOrDefault());
            for (int i = 0; i < state.Board.Length; i++)
                roomBody.Q("party-board-card-" + i)?.EnableInClassList("party-best-card", best?.BestFiveIndices.Contains(i + 2) == true);
            foreach (PartySeatView seat in state.Seats.Where(seat => seat.BestFiveIndices != null))
                for (int i = 0; i < 2; i++)
                    roomBody.Q($"party-hole-card-{seat.Seat}-{i}")?.EnableInClassList("party-best-card",
                        seat == best && seat.BestFiveIndices.Contains(i));
        }

        private ScrollView BuildReplay(PartySnapshot state, PartyHandReplay replay)
        {
            var card = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            card.AddToClassList("party-name-card");
            card.AddToClassList("party-replay-card");
            var title = Box("party-row party-card-heading");
            title.Add(Label($"上一手 · 第 {replay.HandIndex:N0} 局", "party-section-title party-ellipsis"));
            title.Add(Button("关闭", () => CloseDetails(), "party-replay-close"));
            card.Add(title);
            card.Add(Label($"底池 {replay.Pot:N0}", "party-best-hand party-ellipsis"));
            var board = Box("party-row party-board-cards");
            foreach (int code in replay.Board)
                board.Add(CardTile(code, false));
            if (replay.Board.Length == 0)
                board.Add(Label("翻牌前结算", "party-muted party-ellipsis"));
            card.Add(board);
            foreach (PartyReplayWinner winner in replay.Winners)
                card.Add(Label($"{SeatName(winner.Seat)} · 赢池 {winner.Award:N0} · 净额 {Signed(winner.Net)}", "party-replay-winner party-ellipsis"));
            string[] streets = { "翻牌前", "翻牌", "转牌", "河牌" };
            foreach (PartyReplayAction action in replay.Actions)
            {
                string verb = (HoldemAction)action.Action switch
                {
                    HoldemAction.Fold => "弃牌",
                    HoldemAction.Check => "过牌",
                    HoldemAction.Call => "跟注",
                    _ => "下注 / 加注"
                };
                string amount = action.Amount > 0 ? $" {action.Amount:N0}" : string.Empty;
                card.Add(Label($"{streets[action.Street]} · {SeatName(action.Seat)} · {verb}{amount}", "party-replay-action party-ellipsis"));
            }
            return card;

            string SeatName(int seat) => state.Seats[seat].Profile?.Nickname ?? $"座位 {seat + 1}";
        }

        private VisualElement BuildPropPicker(PartySeatView target)
        {
            var picker = Box("party-prop-picker");
            var header = Box("party-row party-prop-header");
            var segment = Box("party-row party-prop-segment");
            foreach (int count in new[] { 1, 10 })
            {
                Button mode = Button(count == 1 ? "单发 ×1" : "10 连发 ×10", () =>
                {
                    propCount = count;
                    propNotice = null;
                    rechargeCost = 0;
                    RefreshDetails();
                }, "party-prop-count-" + count);
                mode.EnableInClassList("party-prop-selected", propCount == count);
                segment.Add(mode);
            }
            header.Add(segment);
            string effect = controller.EquippedCosmetic(CosmeticCategory.PartyEffect);
            if (CosmeticCatalog.TryGet(effect, out CosmeticItem skin))
            {
                var trail = Label("拖尾 · " + skin.Name, "party-prop-trail party-ellipsis");
                trail.tooltip = skin.Name;
                header.Add(trail);
            }
            picker.Add(header);

            string[] groups = { "免费基础", "买断永久", "尊享单次消耗" };
            for (int group = 0; group < groups.Length; group++)
            {
                picker.Add(Label(groups[group], "party-prop-group party-ellipsis"));
                var row = Box("party-prop-grid");
                foreach (PartySocial.PropOption prop in PartySocial.Options.Skip(group * 4).Take(4))
                {
                    bool owned = !prop.SingleUse && OwnsRoomProp(prop);
                    bool locked = prop.Price > 0 && !prop.SingleUse && !owned;
                    int cost = prop.SingleUse ? prop.Price * propCount : prop.Price;
                    string price = prop.Price == 0 ? "免费" :
                        prop.SingleUse ? $"✦{cost:N0}" :
                        owned ? "已拥有" : $"买断 ✦{cost:N0}";
                    var tile = new Button(() => UseProp(prop, target.Seat))
                    {
                        name = "party-prop-" + (int)prop.Value,
                        tooltip = $"{prop.Name} · {price}" + (locked ? " · 点击消耗金灿永久买断"
                            : prop.SingleUse ? " · 点击消耗金灿直接发送" : " · 点击免费发送")
                    };
                    tile.AddToClassList("party-prop-tile");
                    string rarity = prop.Rarity switch
                    {
                        CosmeticRarity.Rare => "稀有",
                        CosmeticRarity.Epic => "史诗",
                        CosmeticRarity.Legendary => "传说",
                        _ => "普通"
                    };
                    var badge = Label(rarity, "party-prop-rarity party-ellipsis");
                    badge.AddToClassList("party-prop-" + prop.Rarity.ToString().ToLowerInvariant());
                    tile.Add(badge);
                    var iconWrap = Box("party-prop-icon-wrap");
                    iconWrap.pickingMode = PickingMode.Ignore;
                    iconWrap.Add(new PartyPropGraphic(prop.Value));
                    tile.Add(iconWrap);
                    if (locked)
                        tile.Add(new PartyPropGraphic(prop.Value, locked: true));
                    tile.Add(Label(prop.Name, "party-prop-title party-ellipsis"));
                    tile.Add(Label(price, "party-prop-price party-ellipsis"));
                    row.Add(tile);
                }
                picker.Add(row);
            }
            if (propNotice != null)
            {
                var footer = Box("party-row party-prop-notice");
                footer.Add(Label(propNotice, "party-prop-trail party-ellipsis"));
                if (rechargeCost > 0)
                    footer.Add(Button("充值金灿", () => OpenStoreOverlay(StoreTab.Recharge, $"本次互动需要 {rechargeCost:N0} 金灿。"),
                        "party-prop-recharge"));
                picker.Add(footer);
            }
            return picker;
        }

        private bool OwnsRoomProp(PartySocial.PropOption prop) =>
            prop?.Id != null && controller.AccountAssets?.OwnedProps.Contains(prop.Id) == true;

        private void UseProp(PartySocial.PropOption prop, int target)
        {
            if (client?.Closed != false || displayed?.Seats[target].Connected != true || target == displayed.Me)
                return;
            bool purchase = prop.Price > 0 && !prop.SingleUse && !OwnsRoomProp(prop);
            int cost = prop.SingleUse ? prop.Price * propCount : prop.Price;
            rechargeCost = 0;
            if (!purchase && now < nextSocialAt)
            {
                propNotice = "互动冷却中，稍等片刻。";
                RefreshDetails();
                return;
            }
            try
            {
                AccountResultCode code;
                int requestId = 0;
                if (purchase)
                    code = controller.Account.BuyProp(prop.Id);
                else if (prop.SingleUse && prop.Price > 0)
                    code = controller.Account.PayForPartyProp(prop.Value, propCount);
                else
                    code = AccountResultCode.Success;

                if (code == AccountResultCode.InsufficientJincan)
                {
                    rechargeCost = cost;
                    propNotice = purchase
                        ? $"金灿不足 · 买断需要 ✦{cost:N0}"
                        : $"金灿不足 · 发送需要 ✦{cost:N0}";
                }
                else if (purchase && (code == AccountResultCode.Success || code == AccountResultCode.AlreadyOwned))
                {
                    controller.RefreshAccountAssets();
                    propNotice = $"已永久解锁「{prop.Name}」，再次点击即可免费发送。";
                }
                else if (code == AccountResultCode.Success)
                {
                    if (prop.SingleUse && prop.Price > 0)
                    {
                        controller.RefreshAccountAssets();
                        requestId = ++nextPropRequestId;
                        pendingPropCharges[requestId] = (prop.Value, propCount);
                    }
                    nextSocialAt = now + PartySocial.Cooldown;
                    client.Send(new PartyMessage
                    {
                        Kind = PartyMessageKind.Prop, Action = (int)prop.Value, Seat = target, Count = propCount,
                        ItemId = prop.Id, PropRequestId = requestId
                    });
                    CloseDetails();
                    return;
                }
                else
                    propNotice = "道具操作失败，请重试。";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is NotSupportedException)
            {
                propNotice = "无法写入本地金灿账本，请重试。";
            }
            RefreshDetails();
        }

        private void OnPropReceipt(int requestId, string error)
        {
            if (!pendingPropCharges.Remove(requestId, out var charge) || string.IsNullOrEmpty(error))
                return;
            try
            {
                controller.Account?.PayForPartyProp(charge.Prop, charge.Count, refund: true);
                controller.RefreshAccountAssets();
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException || failure is NotSupportedException)
            {
                Debug.LogWarning("互动道具退款失败 · " + failure.Message);
            }
        }
    }
}
