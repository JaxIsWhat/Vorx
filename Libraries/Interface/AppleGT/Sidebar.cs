/*
 * Vorx  Libraries/Interface/AppleGT/Sidebar.cs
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
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using Vorx.Extensions;
using Vorx.Frontend.Resources;

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>Frosted glass sidebar with the seven Apple GT destinations and window controls.</summary>
    public sealed class Sidebar
    {
        public const float Width = 236f;
        public const float Height = 736f;
        public const float Inset = 12f;

        private sealed class NavEntry
        {
            public AppleGTScreen Screen;
            public AppleGTHit Hit;
            public Image Indicator;
            public Image Icon;
            public TextMeshProUGUI Label;
        }

        private readonly AppleGTMenu menu;
        private readonly NavigationManager navigation;
        private readonly AppleTheme theme;
        private readonly List<NavEntry> entries = new List<NavEntry>();
        private readonly Color transparent;

        public RectTransform Root { get; }

        public Sidebar(Transform window, AppleGTMenu menu, NavigationManager navigation)
        {
            this.menu = menu;
            this.navigation = navigation;
            theme = menu.Theme;
            transparent = new Color(theme.Card.r, theme.Card.g, theme.Card.b, 0f);

            Root = AppleGTUI.TopLeftRect("Sidebar", window, Inset, Inset, Width, Height);
            Image background = Root.gameObject.AddComponent<Image>();
            background.sprite = AppleGTGraphics.Rounded(AppleGTGraphics.LargeRadius);
            background.type = Image.Type.Sliced;
            background.color = theme.Sidebar;
            background.raycastTarget = false;

            Build();
        }

        private void Build()
        {
            // Brand mark
            RectTransform logoRect = AppleGTUI.TopLeftRect("BrandMark", Root, 18f, 18f, 40f, 40f);
            Image logo = logoRect.gameObject.AddComponent<Image>();
            logo.sprite = AppleGTGraphics.Gradient(theme.HeroA, theme.HeroB, 40f, 40f, 13, false);
            logo.raycastTarget = false;
            Image logoIcon = AppleGTUI.CenterRect("Icon", logoRect, 20f, 20f, 21f, 21f).gameObject.AddComponent<Image>();
            logoIcon.sprite = AppleGTGraphics.Icon("sparkle");
            logoIcon.color = Color.white;
            logoIcon.raycastTarget = false;

            AppleGTUI.Label(Root, "Apple GT", 68f, 32f, 122f, 26f, 19.5f, theme.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold, false, false)
                .alignment = TextAlignmentOptions.MidlineLeft;
            AppleGTUI.Label(Root, "for Gorilla Tag", 68f, 54f, 122f, 18f, 11.5f, theme.TextTertiary, TextAlignmentOptions.Left, FontStyles.Normal, false, false)
                .alignment = TextAlignmentOptions.MidlineLeft;

            // Close button
            RectTransform closeRect = AppleGTUI.TopLeftRect("CloseMenu", Root, 190f, 22f, 30f, 30f);
            Image closeBackground = closeRect.gameObject.AddComponent<Image>();
            closeBackground.sprite = AppleGTGraphics.Rounded(15);
            closeBackground.type = Image.Type.Sliced;
            closeBackground.color = transparent;
            closeBackground.raycastTarget = false;

            Image closeIcon = AppleGTUI.CenterRect("Icon", closeRect, 15f, 15f, 14f, 14f).gameObject.AddComponent<Image>();
            closeIcon.sprite = AppleGTGraphics.Icon("close");
            closeIcon.color = theme.TextSecondary;
            closeIcon.raycastTarget = false;

            AppleGTHit closeHit = new AppleGTHit
            {
                Rect = closeRect,
                Background = closeBackground,
                NormalColor = transparent,
                HoverColor = ThemeManager.WithAlpha(theme.Danger, 0.85f),
                PressedColor = theme.Danger,
                OnClick = () =>
                {
                    try { Vorx.Frontend.Core.CloseMenu(); }
                    catch (Exception swallowed) { Vorx.Core.Logs.Debug(swallowed); }
                },
                OnHoverChanged = over => closeIcon.color = over ? Color.white : theme.TextSecondary
            };
            menu.Hits.AddPermanent(closeHit);

            AppleGTUI.TopPanel(Root, "Divider", 18f, 76f, Width - 36f, 1f, theme.SidebarBorder, 0);

            AppleGTUI.Label(Root, "NAVIGATION", 24f, 98f, 180f, 16f, 10.5f, theme.TextTertiary, TextAlignmentOptions.Left, FontStyles.Bold, false, false)
                .alignment = TextAlignmentOptions.MidlineLeft;

            float y = 122f;
            for (int i = 0; i < NavigationManager.Screens.Length; i++)
            {
                AppleGTScreen screen = NavigationManager.Screens[i];
                entries.Add(BuildNavItem(screen, y));
                y += 50f;
            }

            // Sidebar status card
            float cardY = Height - 130f;
            RectTransform cardRect = AppleGTUI.TopLeftRect("AboutCard", Root, 14f, cardY, Width - 28f, 88f);
            Image card = cardRect.gameObject.AddComponent<Image>();
            card.sprite = AppleGTGraphics.Rounded(16);
            card.type = Image.Type.Sliced;
            card.color = theme.Card;
            card.raycastTarget = false;

            AppleGTUI.Label(cardRect, "APPLE GT", 14f, 28f, 150f, 16f, 10.5f, theme.TextTertiary, TextAlignmentOptions.Left, FontStyles.Bold, false, false)
                .alignment = TextAlignmentOptions.MidlineLeft;
            AppleGTUI.Label(cardRect, "v" + PluginInfo.Version + "  -  " + (XRSettings.isDeviceActive ? "VR" : "PC"), 14f, 48f, 180f, 20f, 13f, theme.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold, false, false)
                .alignment = TextAlignmentOptions.MidlineLeft;
            AppleGTUI.Label(cardRect, "Theme: " + theme.Name, 14f, 68f, 180f, 16f, 10.5f, theme.TextTertiary, TextAlignmentOptions.Left, FontStyles.Normal, false, false)
                .alignment = TextAlignmentOptions.MidlineLeft;

            AppleGTUI.Label(Root, "Mouse or hand ray  -  Esc to close", 10f, Height - 34f, Width - 20f, 18f, 10f, theme.TextTertiary, TextAlignmentOptions.Center, FontStyles.Normal, false, false)
                .alignment = TextAlignmentOptions.Midline;

            RefreshSelection();
        }

        private NavEntry BuildNavItem(AppleGTScreen screen, float y)
        {
            RectTransform itemRect = AppleGTUI.TopLeftRect("Nav_" + NavigationManager.Title(screen), Root, 14f, y, Width - 28f, 44f);
            Image background = itemRect.gameObject.AddComponent<Image>();
            background.sprite = AppleGTGraphics.Rounded(12);
            background.type = Image.Type.Sliced;
            background.color = transparent;
            background.raycastTarget = false;

            RectTransform indicatorRect = AppleGTUI.TopLeftRect("Indicator", itemRect, 5f, 12f, 3.5f, 20f);
            Image indicator = indicatorRect.gameObject.AddComponent<Image>();
            indicator.sprite = AppleGTGraphics.Rounded(2);
            indicator.type = Image.Type.Sliced;
            indicator.color = theme.Accent;
            indicator.raycastTarget = false;

            RectTransform iconRect = AppleGTUI.TopLeftRect("Icon", itemRect, 15f, 12f, 20f, 20f);
            Image icon = iconRect.gameObject.AddComponent<Image>();
            icon.sprite = AppleGTGraphics.Icon(NavigationManager.Icon(screen));
            icon.color = theme.TextSecondary;
            icon.raycastTarget = false;

            TextMeshProUGUI label = AppleGTUI.Label(itemRect, NavigationManager.Title(screen), 46f, 44f, Width - 28f - 54f, 22f, 14.5f,
                theme.TextSecondary, TextAlignmentOptions.Left, FontStyles.Normal, false, false);
            label.alignment = TextAlignmentOptions.MidlineLeft;

            NavEntry entry = new NavEntry
            {
                Screen = screen,
                Indicator = indicator,
                Icon = icon,
                Label = label
            };

            entry.Hit = new AppleGTHit
            {
                Rect = itemRect,
                Background = background,
                NormalColor = transparent,
                HoverColor = theme.CardHover,
                PressedColor = theme.Panel,
                OnClick = () =>
                {
                    AppleGTAudio.PlayClick();
                    navigation.Navigate(screen);
                }
            };
            menu.Hits.AddPermanent(entry.Hit);
            return entry;
        }

        public void RefreshSelection()
        {
            AppleGTScreen current = navigation.Current;
            for (int i = 0; i < entries.Count; i++)
            {
                NavEntry entry = entries[i];
                bool active = entry.Screen == current;

                entry.Indicator.enabled = active;
                entry.Icon.color = active ? theme.Accent : theme.TextSecondary;
                entry.Label.color = active ? theme.TextPrimary : theme.TextSecondary;
                entry.Label.SafeSetFontStyle(active ? FontStyles.Bold : FontStyles.Normal);

                entry.Hit.NormalColor = active ? theme.AccentSoft : transparent;
                entry.Hit.HoverColor = active
                    ? ThemeManager.Mix(theme.AccentSoft, theme.CardHover, 0.45f)
                    : theme.CardHover;
                entry.Hit.PressedColor = theme.Panel;

                if (entry.Hit.Background != null && !entry.Hit.Hovered && !entry.Hit.Pressed)
                    entry.Hit.Background.color = entry.Hit.NormalColor;
            }
        }
    }
}
