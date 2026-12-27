/*
 * Vorx  Libraries/Interface/AppleGT/ButtonComponent.cs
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
using Vorx.Extensions;

namespace Vorx.Libraries.Interface.AppleGT
{
    public enum AppleButtonStyle
    {
        Primary,
        Secondary,
        Ghost,
        Danger
    }

    /// <summary>Rounded glass button with icon support and automatic hover/pressed colors.</summary>
    public sealed class ButtonComponent
    {
        public RectTransform Root { get; }
        public Image Background { get; }
        public TextMeshProUGUI Label { get; }
        public AppleGTHit Hit { get; }

        public ButtonComponent(Transform parent, AppleGTMenu menu, string text, float x, float y, float width, float height,
            Action onClick, AppleButtonStyle style = AppleButtonStyle.Secondary, string icon = null, bool interactable = true,
            AppleGTHitRegistry registry = null, bool transient = true, RectTransform clip = null)
        {
            AppleTheme theme = menu.Theme;
            Root = AppleGTUI.TopLeftRect("Button_" + AppleGTModules.CleanText(text ?? "Action"), parent, x, y, width, height);

            int radius = Mathf.Clamp(Mathf.RoundToInt(height * 0.5f), 8, 16);
            Background = Root.gameObject.AddComponent<Image>();
            Background.sprite = AppleGTGraphics.Rounded(radius);
            Background.type = Image.Type.Sliced;
            Background.raycastTarget = false;

            Color normal, hover, pressed, textColor;
            switch (style)
            {
                case AppleButtonStyle.Primary:
                    normal = theme.Accent;
                    hover = theme.AccentHover;
                    pressed = ThemeManager.Brighten(theme.AccentHover, 0.12f);
                    textColor = theme.AccentText;
                    break;
                case AppleButtonStyle.Ghost:
                    normal = ThemeManager.WithAlpha(theme.Card, 0f);
                    hover = theme.Card;
                    pressed = theme.Panel;
                    textColor = theme.Accent;
                    break;
                case AppleButtonStyle.Danger:
                    normal = ThemeManager.WithAlpha(theme.Danger, 0.90f);
                    hover = theme.Danger;
                    pressed = ThemeManager.Brighten(theme.Danger, 0.12f);
                    textColor = Color.white;
                    break;
                default:
                    normal = theme.Card;
                    hover = theme.CardHover;
                    pressed = theme.Panel;
                    textColor = theme.TextPrimary;
                    break;
            }

            Color normalColor = normal;
            Color hoverColor = hover;
            Color pressedColor = pressed;
            Color labelColor = textColor;
            if (!interactable)
            {
                normalColor = ThemeManager.WithAlpha(normalColor, normalColor.a * 0.45f + (style == AppleButtonStyle.Ghost ? 0f : 0.15f));
                hoverColor = normalColor;
                pressedColor = normalColor;
                labelColor = ThemeManager.WithAlpha(labelColor, 0.45f);
            }

            Background.color = normalColor;

            float iconSize = Mathf.Min(20f, height - 16f);
            TextMeshProUGUI label;
            if (!string.IsNullOrEmpty(icon))
            {
                Image iconImage = AppleGTUI.CenterRect("Icon", Root, 14f + iconSize / 2f, height / 2f, iconSize, iconSize).gameObject.AddComponent<Image>();
                iconImage.sprite = AppleGTGraphics.Icon(icon);
                iconImage.color = labelColor;
                iconImage.raycastTarget = false;

                float left = 14f + iconSize + 8f;
                label = AppleGTUI.TopLabel(Root, text ?? "", left, 0f, Mathf.Max(10f, width - left - 10f), height, 14f, labelColor,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            }
            else
            {
                label = AppleGTUI.TopLabel(Root, text ?? "", 8f, 0f, Mathf.Max(10f, width - 16f), height, 14f, labelColor,
                    TextAlignmentOptions.Center, FontStyles.Bold, false);
                label.alignment = TextAlignmentOptions.Midline;
            }

            Label = label;

            Hit = new AppleGTHit
            {
                Rect = Root,
                Background = Background,
                TintBackground = true,
                NormalColor = normalColor,
                HoverColor = hoverColor,
                PressedColor = pressedColor,
                Interactable = interactable,
                OnClick = onClick,
                ClipRect = clip
            };

            if (registry != null)
            {
                if (transient)
                    registry.AddScreen(Hit);
                else
                    registry.AddPermanent(Hit);
            }
            else
            {
                Hit.ClipRect = clip ?? menu.Main?.ScrollClip;
                if (transient)
                    menu.Hits.AddScreen(Hit);
                else
                    menu.Hits.AddPermanent(Hit);
            }
        }

        public void SetInteractable(bool value)
        {
            Hit.Interactable = value;
        }
    }
}
