using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal enum GlobalPage { Profile, Shop, Collection, Honors, Settings }

    internal sealed class CasinoTopBar
    {
        internal static readonly (GlobalPage Page, string Label, string Name)[] Pages =
        {
            (GlobalPage.Profile, "个人名片", "profile"),
            (GlobalPage.Shop, "商店", "store"),
            (GlobalPage.Collection, "收藏室", "collection"),
            (GlobalPage.Honors, "成就馆", "achievements"),
            (GlobalPage.Settings, "设置", "settings")
        };

        private readonly CasinoController controller;
        private readonly CasinoIdentityBridge identity;
        private readonly Label qm;
        private readonly Label jincan;
        private readonly Button avatarButton;
        private readonly CasinoAvatar avatar;
        private readonly CasinoAvatar previewAvatar;
        private readonly Label nickname;
        private readonly Label previewName;
        private readonly Label previewDetails;
        private readonly Button exitButton;

        internal VisualElement Element { get; }
        internal VisualElement Dropdown { get; }
        internal bool IsDropdownOpen => Dropdown.style.display.value == DisplayStyle.Flex;
        private bool DropdownOpen => IsDropdownOpen;

        internal CasinoTopBar(CasinoController controller, CasinoIdentityBridge identity, VisualElement navigation,
            Action<GlobalPage> openPage, Action recharge, Action exchange, Action exit, string exitLabel)
        {
            this.controller = controller;
            this.identity = identity;
            Element = View("shell-topbar");
            Element.name = "casino-topbar";
            var inner = View("shell-topbar-inner");
            Element.Add(inner);
            if (navigation != null)
                inner.Add(navigation);

            var right = View("shell-wallet");
            if (exchange != null)
                qm = AddWallet(right, "qm", "◈", "QM 币", "chip-balance", exchange);
            jincan = AddWallet(right, "jincan", "✦", "金灿", "jincan-balance", recharge);

            avatarButton = ActionButton(string.Empty, () => SetDropdown(!DropdownOpen), "shell-avatar-button", "nav-avatar-capsule");
            avatarButton.tooltip = "玩家菜单与更多功能";
            avatar = new CasinoAvatar(0, 0);
            avatar.AddToClassList("shell-avatar");
            avatarButton.Add(avatar);
            nickname = Text("雅局玩家", "shell-truncate");
            nickname.name = "nav-avatar-name";
            avatarButton.Add(nickname);
            avatarButton.Add(Text("▾", "shell-avatar-caret"));
            right.Add(avatarButton);
            inner.Add(right);

            Dropdown = View("casino shell-dropdown-overlay");
            Dropdown.name = "avatar-dropdown-overlay";
            Dropdown.style.display = DisplayStyle.None;
            Dropdown.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == Dropdown)
                    DismissDropdown();
            });
            var dropdown = View("shell-dropdown");
            dropdown.name = "avatar-dropdown-menu";
            Dropdown.Add(dropdown);

            void Open(GlobalPage page)
            {
                DismissDropdown(focusAvatar: false);
                openPage(page);
            }

            var preview = ActionButton(string.Empty, () => Open(GlobalPage.Profile), "shell-avatar-preview", "nav-profile-preview");
            preview.SetEnabled(identity != null);
            previewAvatar = new CasinoAvatar(0, 0);
            previewAvatar.AddToClassList("shell-preview-avatar");
            preview.Add(previewAvatar);
            var copy = View("shell-avatar-copy");
            previewName = Text(string.Empty, "shell-truncate shell-preview-name");
            previewDetails = Text(string.Empty, "shell-truncate shell-preview-details");
            copy.Add(previewName);
            copy.Add(previewDetails);
            preview.Add(copy);
            dropdown.Add(preview);
            dropdown.Add(View("shell-dropdown-line"));

            foreach (var page in Pages)
            {
                var item = ActionButton(page.Label, () => Open(page.Page), "shell-dropdown-item", "nav-" + page.Name);
                item.SetEnabled(page.Page != GlobalPage.Profile || identity != null);
                dropdown.Add(item);
            }

            if (exit != null)
            {
                dropdown.Add(View("shell-dropdown-line"));
                exitButton = ActionButton(exitLabel, () =>
                {
                    DismissDropdown(focusAvatar: false);
                    exit();
                }, "shell-dropdown-item shell-dropdown-exit", "nav-main-menu");
                dropdown.Add(exitButton);
            }

            RefreshBalances();
            RefreshIdentity();
        }

        internal void SetExitLabel(string value)
        {
            if (exitButton != null)
                exitButton.text = value;
        }

        internal void FocusAvatar() => avatarButton.Focus();

        internal bool DismissDropdown(bool focusAvatar = true)
        {
            if (!DropdownOpen)
                return false;
            SetDropdown(false);
            if (focusAvatar)
                FocusAvatar();
            return true;
        }

        private void SetDropdown(bool open)
        {
            if (open)
                Dropdown.BringToFront();
            Dropdown.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            avatarButton.EnableInClassList("shell-avatar-open", open);
        }

        internal void RefreshBalances()
        {
            if (qm != null)
                qm.text = controller.Balance.ToString("#,0.##", CultureInfo.InvariantCulture);
            jincan.text = controller.JincanBalance.ToString("#,0", CultureInfo.InvariantCulture);
        }

        internal void RefreshIdentity()
        {
            var (name, badge, frame, texture, slot, title) = ReadIdentity(controller, identity);
            avatar.SetArt(badge, frame, texture);
            previewAvatar.SetArt(badge, frame, texture);
            nickname.text = name;
            previewName.text = name;
            previewDetails.text = string.IsNullOrEmpty(title) ? $"档案 {slot}" : $"档案 {slot} · {title}";
        }

        internal static (string Nickname, int Emblem, int Frame, Texture2D CustomTex, int Slot, string Title)
            ReadIdentity(CasinoController controller, CasinoIdentityBridge identity)
        {
            PartyProfile profile = identity?.GetActiveProfile?.Invoke();
            int slot = identity?.GetActiveSlot?.Invoke() ?? controller.DefaultProfileSlot;
            string nickname = string.IsNullOrWhiteSpace(profile?.Nickname) ? "雅局玩家 " + slot : profile.Nickname;
            Texture2D texture = profile?.CustomAvatar == true ? identity?.GetActiveAvatarTexture?.Invoke() : null;
            return (nickname, profile?.Avatar ?? (slot - 1) % CasinoAvatar.Names.Length, profile?.Frame ?? 0,
                texture, slot, identity?.GetActiveTitle?.Invoke());
        }

        private static Label AddWallet(VisualElement row, string kind, string icon, string caption, string name, Action plus)
        {
            var capsule = View("shell-currency");
            capsule.name = kind + "-capsule";
            capsule.Add(Text(icon, "shell-currency-icon"));
            var copy = View("shell-currency-copy");
            copy.Add(Text(caption, "shell-currency-caption shell-truncate"));
            var balance = Text(string.Empty, "shell-currency-amount shell-truncate");
            balance.name = name;
            copy.Add(balance);
            capsule.Add(copy);
            var button = ActionButton("+", plus, "shell-currency-plus", kind + "-plus");
            button.tooltip = kind == "qm" ? "用金灿兑换 QM 币" : "前往商店充值金灿";
            capsule.Add(button);
            row.Add(capsule);
            return balance;
        }

        private static VisualElement View(string classes)
        {
            var element = new VisualElement();
            foreach (string name in classes.Split(' '))
                element.AddToClassList(name);
            return element;
        }

        private static Label Text(string value, string classes)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            foreach (string name in classes.Split(' '))
                label.AddToClassList(name);
            return label;
        }

        private static Button ActionButton(string value, Action action, string classes, string name)
        {
            var button = new Button(action) { text = value, name = name };
            foreach (string item in classes.Split(' '))
                button.AddToClassList(item);
            return button;
        }
    }
}
