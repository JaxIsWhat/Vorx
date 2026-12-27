/*
 * Vorx  Libraries/Interface/AppleGT/SliderComponent.cs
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
using Vorx.Backend;
using Vorx.Modules;
using Vorx.Extensions;

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>Slider with an iOS-style filled track and a draggable thumb. Updates live and commits on release.</summary>
    public sealed class SliderComponent
    {
        private const float ThumbSize = 18f;
        private const float TrackHeight = 8f;

        private readonly AppleGTMenu menu;
        private readonly Func<(int min, int max, int value)> getRange;
        private readonly Func<int, string> format;
        private readonly Action<int> onChanged;
        private readonly Action<int> onCommit;
        private readonly float width;
        private readonly Image fill;
        private readonly Image thumb;
        private readonly TextMeshProUGUI valueLabel;
        private readonly AppleGTHit hit;
        private int currentValue;
        private float normalized;
        private bool dragging;

        public RectTransform Root { get; }

        public SliderComponent(Transform parent, AppleGTMenu menu, float x, float y, float width,
            Func<(int min, int max, int value)> getRange, Action<int> onChanged, Action<int> onCommit,
            string title, Func<int, string> format = null, float height = 62f, bool interactable = true)
        {
            this.menu = menu;
            this.width = Mathf.Max(80f, width);
            this.getRange = getRange;
            this.onChanged = onChanged;
            this.onCommit = onCommit;
            this.format = format;

            AppleTheme theme = menu.Theme;
            Root = AppleGTUI.TopLeftRect("Slider_" + (title ?? "Value"), parent, x, y, this.width, height);

            if (!string.IsNullOrEmpty(title))
            {
                TextMeshProUGUI titleLabel = AppleGTUI.Label(Root, title, 0f, 14f, this.width - 92f, 22f, 14f, theme.TextPrimary,
                    TextAlignmentOptions.Left, FontStyles.Bold, centered: false);
                titleLabel.alignment = TextAlignmentOptions.MidlineLeft;
            }

            valueLabel = AppleGTUI.Label(Root, "", this.width - 140f, 14f, 140f, 22f, 13.5f, theme.Accent,
                TextAlignmentOptions.Right, FontStyles.Bold, centered: false);
            valueLabel.alignment = TextAlignmentOptions.MidlineRight;

            RectTransform trackRect = AppleGTUI.TopLeftRect("Track", Root, 0f, 39f, this.width, TrackHeight);
            Image trackImage = trackRect.gameObject.AddComponent<Image>();
            trackImage.sprite = AppleGTGraphics.Rounded(4);
            trackImage.type = Image.Type.Sliced;
            trackImage.color = theme.Track;
            trackImage.raycastTarget = false;

            RectTransform fillRect = AppleGTUI.TopLeftRect("Fill", trackRect, 0f, 0f, 0f, TrackHeight);
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.anchoredPosition = Vector2.zero;
            fillRect.sizeDelta = new Vector2(0f, 0f);
            fill = fillRect.gameObject.AddComponent<Image>();
            fill.sprite = AppleGTGraphics.Rounded(4);
            fill.type = Image.Type.Sliced;
            fill.color = theme.Accent;
            fill.raycastTarget = false;

            RectTransform thumbRect = AppleGTUI.TopLeftRect("Thumb", trackRect, 0f, 0f, ThumbSize, ThumbSize);
            thumbRect.anchorMin = thumbRect.anchorMax = new Vector2(0f, 0.5f);
            thumbRect.pivot = new Vector2(0.5f, 0.5f);
            thumbRect.anchoredPosition = new Vector2(0f, 0f);
            thumbRect.sizeDelta = new Vector2(ThumbSize, ThumbSize);
            thumb = thumbRect.gameObject.AddComponent<Image>();
            thumb.sprite = AppleGTGraphics.Circle;
            thumb.color = Color.white;
            thumb.raycastTarget = false;

            RectTransform hitRect = AppleGTUI.TopLeftRect("Hit", Root, 0f, 26f, this.width, 34f);
            hit = new AppleGTHit
            {
                Rect = hitRect,
                TintBackground = false,
                Interactable = interactable,
                ClipRect = menu.Main?.ScrollClip,
                OnDrag = HandleDrag,
                OnRelease = HandleRelease
            };
            menu.Hits.AddScreen(hit);

            ReadRange();
            UpdateVisual();
        }

        public static SliderComponent ForModule(Transform parent, AppleGTMenu menu, Module module, float x, float y, float width, string title = null)
        {
            if (module == null || module.getSlider == null || module.setSlider == null)
                return null;

            string label = title ?? AppleGTModules.CleanTitle(module);
            return new SliderComponent(parent, menu, x, y, width,
                () =>
                {
                    try { return module.getSlider(); }
                    catch { return (0, 0, 0); }
                },
                value =>
                {
                    try { module.setSlider?.Invoke(value); }
                    catch { }
                },
                _ =>
                {
                    try { Preferences.SaveButton(module); }
                    catch { }
                },
                label,
                _ => AppleGTModules.DisplayValue(module));
        }

        private void ReadRange()
        {
            var range = getRange != null ? getRange() : (0, 0, 0);
            currentValue = Mathf.Clamp(range.value, range.min, range.max);
            normalized = range.max > range.min ? Mathf.InverseLerp(range.min, range.max, currentValue) : 0f;
        }

        private void HandleDrag(Vector3 pointerWorld)
        {
            if (getRange == null)
                return;

            dragging = true;
            RectTransform rect = hit.Rect;
            Vector3 local = rect.InverseTransformPoint(pointerWorld);
            float t = Mathf.Clamp01(local.x / width);
            var range = getRange();

            if (range.max <= range.min)
                return;

            int next = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(range.min, range.max, t)), range.min, range.max);
            normalized = t;
            if (next != currentValue)
            {
                currentValue = next;
                try { onChanged?.Invoke(currentValue); }
                catch { }
                UpdateVisual();
            }
            else
                UpdateThumb();
        }

        private void HandleRelease(Vector3 pointerWorld)
        {
            if (!dragging && hit.Rect != null)
                HandleDrag(pointerWorld);
            dragging = false;

            try { onCommit?.Invoke(currentValue); }
            catch { }
        }

        private void UpdateVisual()
        {
            AppleTheme theme = menu.Theme;
            float pixels = Mathf.Max(0f, width * Mathf.Clamp01(normalized));
            fill.rectTransform.sizeDelta = new Vector2(pixels, 0f);
            fill.color = theme.Accent;
            thumb.color = Color.white;
            UpdateThumb();

            if (valueLabel != null)
            {
                string text = format != null ? format(currentValue) : currentValue.ToString();
                valueLabel.SafeSetText(text);
            }
        }

        private void UpdateThumb()
        {
            if (thumb == null)
                return;

            float x = Mathf.Clamp(normalized * width, ThumbSize / 2f, Mathf.Max(ThumbSize / 2f, width - ThumbSize / 2f));
            thumb.rectTransform.anchoredPosition = new Vector2(x, 0f);
        }
    }
}
