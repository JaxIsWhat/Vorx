/*
 * Vorx  Libraries/Interface/AppleGT/ModCard.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Vorx
 * https://github.com/JaxIsWhat/Vorx
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 */

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Vorx.Modules;

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>Glass card representing one real Vorx module, with a clickable row and animated switch.</summary>
    public sealed class ModCard
    {
        public RectTransform Root { get; }
        public Module Module { get; }
        public ToggleComponent Toggle { get; }
        public AppleGTHit Hit { get; }
        public Image Background { get; }

        private ModCard(Transform parent, AppleGTMenu menu, Module module, float x, float y, float width, float height,
            bool locked, string lockedReason, string icon, Action onChanged)
        {
            Module = module;
            AppleTheme theme = menu.Theme;
            Root = AppleGTUI.TopLeftRect("ModCard_" + AppleGTModules.CleanTitle(module), parent, x, y, width, height);

            Background = Root.gameObject.AddComponent<Image>();
            Background.sprite = AppleGTGraphics.Rounded(16);
            Background.type = Image.Type.Sliced;
            Background.raycastTarget = false;
            Background.color = theme.Card;

            Color normal = theme.Card;
            Color hover = theme.CardHover;
            Color pressed = theme.Panel;
            if (locked)
            {
                normal = ThemeManager.MultiplyAlpha(theme.Card, 0.55f);
                hover = normal;
                pressed = normal;
                Background.color = normal;
            }

            bool actionable = !locked && !module.label && (module.isTogglable || module.method != null || module.name == "Fortnite Emotes [btn]");
            Hit = new AppleGTHit
            {
                Rect = Root,
                Background = Background,
                TintBackground = true,
                NormalColor = normal,
                HoverColor = hover,
                PressedColor = pressed,
                Interactable = actionable,
                ClipRect = menu.Main?.ScrollClip,
                OnClick = () => Activate(menu, module, locked, onChanged)
            };
            menu.Hits.AddScreen(Hit);

            Color iconBackground = locked ? ThemeManager.WithAlpha(theme.Card, 0.8f) : theme.AccentSoft;
            Color iconColor = locked ? theme.TextTertiary : theme.Accent;
            RectTransform iconRect = AppleGTUI.TopLeftRect("IconTile", Root, 14f, (height - 38f) / 2f, 38f, 38f);
            Image iconTile = iconRect.gameObject.AddComponent<Image>();
            iconTile.sprite = AppleGTGraphics.Rounded(12);
            iconTile.type = Image.Type.Sliced;
            iconTile.color = iconBackground;
            iconTile.raycastTarget = false;

            Image iconImage = AppleGTUI.CenterRect("Icon", iconRect, 19f, 19f, 20f, 20f).gameObject.AddComponent<Image>();
            iconImage.sprite = AppleGTGraphics.Icon(string.IsNullOrEmpty(icon) ? "sparkle" : icon);
            iconImage.color = iconColor;
            iconImage.raycastTarget = false;

            float titleX = 64f;
            float rightReserve = locked || !module.isTogglable ? 54f : 74f;
            float textWidth = Mathf.Max(80f, width - titleX - rightReserve);

            TextMeshProUGUI title = AppleGTUI.Label(Root, AppleGTModules.CleanTitle(module), titleX, 22f, textWidth, 24f, 15.5f,
                locked ? theme.TextSecondary : theme.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold, false, false);
            title.alignment = TextAlignmentOptions.MidlineLeft;

            string subtitleText = locked && !string.IsNullOrEmpty(lockedReason)
                ? lockedReason
                : AppleGTModules.ShortTooltip(module);
            TextMeshProUGUI subtitle = AppleGTUI.Label(Root, subtitleText, titleX, 44f, textWidth, 18f, 11.5f,
                locked ? theme.Warning : theme.TextTertiary, TextAlignmentOptions.Left, FontStyles.Normal, false, false);
            subtitle.alignment = TextAlignmentOptions.MidlineLeft;

            if (locked)
            {
                Image lockIcon = AppleGTUI.TopIcon(Root, "lock", width - 40f, (height - 20f) / 2f, 20f, theme.Warning);
                lockIcon.name = "Locked";
            }
            else if (module.isTogglable)
            {
                Toggle = new ToggleComponent(Root, menu, module, width - 68f, (height - ToggleComponent.RootHeight) / 2f,
                    registerHit: false, interactable: true, onChanged: onChanged);
            }
            else
            {
                AppleGTUI.TopIcon(Root, "chevron", width - 42f, (height - 16f) / 2f, 16f, theme.TextTertiary);
            }
        }

        public static ModCard Create(Transform parent, AppleGTMenu menu, Module module, float x, float y, float width, float height,
            bool locked = false, string lockedReason = null, string icon = null, Action onChanged = null)
        {
            if (module == null)
                return null;

            return new ModCard(parent, menu, module, x, y, width, height, locked, lockedReason, icon, onChanged);
        }

        private static void Activate(AppleGTMenu menu, Module module, bool locked, Action onChanged)
        {
            if (locked || module == null || module.label)
                return;

            if (module.isTogglable)
            {
                menu.Main?.ToggleModule(module, onChanged: onChanged);
                return;
            }

            try
            {
                Manager.Toggle(module.name, true, true);
                onChanged?.Invoke();
            }
            catch (Exception swallowed)
            {
                Vorx.Core.Logs.Debug(swallowed);
            }
        }
    }
}
