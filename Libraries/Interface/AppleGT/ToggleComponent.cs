/*
 * Vorx  Libraries/Interface/AppleGT/ToggleComponent.cs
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
using UnityEngine;
using UnityEngine.UI;
using Vorx.Modules;

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>Apple-style pill switch, backed either by a real Vorx module or by a custom getter/setter.</summary>
    public sealed class ToggleComponent
    {
        public const float RootWidth = 60f;
        public const float RootHeight = 40f;

        private const float TrackWidth = 48f;
        private const float TrackHeight = 28f;
        private const float ThumbSize = 22f;

        private readonly AppleGTMenu menu;
        private readonly Module module;
        private readonly Func<bool> getter;
        private readonly Action<bool> setter;
        private readonly Action onChanged;
        private readonly Image track;
        private readonly Image thumb;
        private bool interactable;
        private float thumbT;
        private bool lastOn;

        public RectTransform Root { get; }
        public AppleGTHit Hit { get; }

        public ToggleComponent(Transform parent, AppleGTMenu menu, Module module, float x, float y, bool registerHit = true,
            bool interactable = true, Action onChanged = null, Func<bool> canToggle = null, string lockedReason = null)
            : this(parent, menu, x, y, () => module != null && module.enabled, null, registerHit, interactable, onChanged)
        {
            this.module = module;
            if (canToggle != null)
                gate = canToggle;

            if (lockedReason != null)
                this.lockedReason = lockedReason;
        }

        private Func<bool> gate;
        private string lockedReason;

        public ToggleComponent(Transform parent, AppleGTMenu menu, float x, float y, Func<bool> getter, Action<bool> setter,
            bool registerHit = true, bool interactable = true, Action onChanged = null)
        {
            this.menu = menu;
            this.getter = getter;
            this.setter = setter;
            this.onChanged = onChanged;
            this.interactable = interactable;
            lastOn = getter != null && getter();

            AppleTheme theme = menu.Theme;
            Root = AppleGTUI.TopLeftRect("Toggle", parent, x, y, RootWidth, RootHeight);

            RectTransform trackRect = AppleGTUI.CenterRect("Track", Root, RootWidth / 2f, RootHeight / 2f, TrackWidth, TrackHeight);
            track = trackRect.gameObject.AddComponent<Image>();
            track.sprite = AppleGTGraphics.Rounded(14);
            track.type = Image.Type.Sliced;
            track.raycastTarget = false;
            track.color = lastOn ? theme.Accent : theme.ToggleOff;

            thumb = AppleGTUI.CenterRect("Thumb", trackRect, 0f, 0f, ThumbSize, ThumbSize).gameObject.AddComponent<Image>();
            thumb.sprite = AppleGTGraphics.Circle;
            thumb.raycastTarget = false;
            thumb.color = Color.white;
            thumbT = lastOn ? 1f : 0f;
            thumb.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-12f, 12f, thumbT), 0f);

            if (registerHit)
            {
                Hit = new AppleGTHit
                {
                    Rect = Root,
                    TintBackground = false,
                    Interactable = interactable,
                    ClipRect = menu.Main?.ScrollClip,
                    OnClick = Toggle
                };
                menu.Hits.AddScreen(Hit);
            }

            ApplyLockedVisual();
        }

        public void SetInteractable(bool value)
        {
            interactable = value;
            if (Hit != null)
                Hit.Interactable = value;
            ApplyLockedVisual();
        }

        private bool IsEnabled()
        {
            if (module != null)
                return module.enabled;

            return getter != null && getter();
        }

        private void ApplyLockedVisual()
        {
            float alpha = interactable ? 1f : 0.42f;
            thumb.color = new Color(1f, 1f, 1f, alpha);
            RefreshColor(true);
        }

        public void Toggle()
        {
            if (!interactable)
                return;

            if (gate != null)
            {
                bool allowed = false;
                try { allowed = gate(); }
                catch { allowed = false; }

                if (!allowed)
                    return;
            }

            if (module != null)
            {
                if (module.label || !module.isTogglable)
                    return;

                menu.Main?.ToggleModule(module, onChanged: onChanged);
                return;
            }

            if (getter == null || setter == null)
                return;

            bool next = !getter();
            try { setter(next); }
            catch { return; }

            lastOn = next;
            try { onChanged?.Invoke(); }
            catch { }
        }

        public void Tick(float unscaledDeltaTime)
        {
            bool on = IsEnabled();
            if (on != lastOn)
                lastOn = on;

            float target = lastOn ? 1f : 0f;
            thumbT = AnimationController.Damp(thumbT, target, 22f, unscaledDeltaTime);
            if (Mathf.Abs(thumbT - target) < 0.001f)
                thumbT = target;

            RefreshColor(false);
            Vector2 position = thumb.rectTransform.anchoredPosition;
            position.x = Mathf.Lerp(-12f, 12f, thumbT);
            thumb.rectTransform.anchoredPosition = position;
        }

        private void RefreshColor(bool force)
        {
            AppleTheme theme = menu.Theme;
            Color off = theme.ToggleOff;
            Color on = theme.Accent;
            if (!interactable)
            {
                off = ThemeManager.WithAlpha(off, off.a * 0.5f);
                on = ThemeManager.WithAlpha(on, on.a * 0.45f);
            }

            Color target = Color.Lerp(off, on, thumbT);
            if (force || track.color != target)
                track.color = target;
        }
    }
}
