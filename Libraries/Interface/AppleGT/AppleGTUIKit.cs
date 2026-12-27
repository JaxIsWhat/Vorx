/*
 * Vorx  Libraries/Interface/AppleGT/AppleGTUIKit.cs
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

using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Vorx.Extensions;

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>Small, allocation-free helpers for building Apple GT's UGUI hierarchy.</summary>
    public static class AppleGTUI
    {
        public static TMP_FontAsset Font =>
            Vorx.Frontend.Resources.Fonts.LiberationSans ?? Vorx.Frontend.Resources.Fonts.activeFont;

        public static RectTransform CenterRect(string name, Transform parent, float x, float y, float width, float height)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform TopLeftRect(string name, Transform parent, float x, float y, float width, float height)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform TopCenterRect(string name, Transform parent, float x, float y, float width, float height)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform StretchRect(string name, Transform parent)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            return rect;
        }

        public static Image ImageOn(RectTransform rect, Color color, int radius, bool raycast = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = raycast;
            image.color = color;

            if (radius > 0)
            {
                image.sprite = AppleGTGraphics.Rounded(radius);
                image.type = Image.Type.Sliced;
            }

            return image;
        }

        public static Image Panel(Transform parent, string name, float x, float y, float width, float height, Color color, int radius)
        {
            RectTransform rect = CenterRect(name, parent, x, y, width, height);
            return ImageOn(rect, color, radius);
        }

        public static Image TopPanel(Transform parent, string name, float x, float y, float width, float height, Color color, int radius)
        {
            RectTransform rect = TopLeftRect(name, parent, x, y, width, height);
            return ImageOn(rect, color, radius);
        }

        public static Image Circle(Transform parent, string name, float x, float y, float diameter, Color color)
        {
            RectTransform rect = CenterRect(name, parent, x, y, diameter, diameter);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = AppleGTGraphics.Circle;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image TopCircle(Transform parent, string name, float x, float y, float diameter, Color color)
        {
            RectTransform rect = TopLeftRect(name, parent, x, y, diameter, diameter);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = AppleGTGraphics.Circle;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image Glow(Transform parent, string name, float x, float y, float size, Color color)
        {
            RectTransform rect = CenterRect(name, parent, x, y, size, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = AppleGTGraphics.Glow;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image Gradient(Transform parent, string name, float x, float y, float width, float height, Color from, Color to, int radius, bool horizontal = true, bool centered = true)
        {
            RectTransform rect = centered ? CenterRect(name, parent, x, y, width, height) : TopLeftRect(name, parent, x, y, width, height);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = AppleGTGraphics.Gradient(from, to, width, height, radius, horizontal);
            image.type = Image.Type.Simple;
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        public static Image Icon(Transform parent, string icon, float x, float y, float size, Color color)
        {
            RectTransform rect = CenterRect("Icon_" + icon, parent, x, y, size, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = AppleGTGraphics.Icon(icon);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image TopIcon(Transform parent, string icon, float x, float y, float size, Color color)
        {
            RectTransform rect = TopLeftRect("Icon_" + icon, parent, x, y, size, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = AppleGTGraphics.Icon(icon);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float x, float y, float width, float height, float fontSize, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal, bool wrap = false, bool centered = true)
        {
            RectTransform rect = centered ? CenterRect("Text", parent, x, y, width, height) : TopLeftRect("Text", parent, x, y, width, height);
            return LabelOn(rect, text, fontSize, color, alignment, style, wrap);
        }

        public static TextMeshProUGUI TopLabel(Transform parent, string text, float x, float y, float width, float height, float fontSize, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft, FontStyles style = FontStyles.Normal, bool wrap = false)
        {
            return Label(parent, text, x, y, width, height, fontSize, color, alignment, style, wrap, false);
        }

        public static TextMeshProUGUI LabelOn(RectTransform rect, string text, float fontSize, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal, bool wrap = false)
        {
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.SafeSetFont(Font);
            label.text = text ?? "";
            label.fontSize = fontSize;
            label.color = color;
            label.fontStyle = style;
            label.alignment = alignment;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.richText = true;
            label.margin = Vector4.zero;
            return label;
        }

        public static CanvasGroup AddCanvasGroup(GameObject target)
        {
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            if (group == null)
                group = target.AddComponent<CanvasGroup>();
            return group;
        }
    }
}
