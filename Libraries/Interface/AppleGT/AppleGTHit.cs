/*
 * Vorx  Libraries/Interface/AppleGT/AppleGTHit.cs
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
using UnityEngine;
using UnityEngine.UI;

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>A manually hit-tested UI element. Works identically for the PC mouse and the VR hand ray.</summary>
    public sealed class AppleGTHit
    {
        public RectTransform Rect;
        public Image Background;
        public Color NormalColor;
        public Color HoverColor;
        public Color PressedColor;
        public bool TintBackground = true;
        public Action OnClick;
        public Action OnPress;
        public Action<Vector3> OnDrag;
        public Action<Vector3> OnRelease;
        public Action<bool> OnHoverChanged;
        public RectTransform ClipRect;
        public bool Interactable = true;
        public bool Hovered;
        public bool Pressed;
        public float HoverT;
    }

    public sealed class AppleGTHitRegistry
    {
        private readonly List<AppleGTHit> permanent = new List<AppleGTHit>();
        private readonly List<AppleGTHit> screen = new List<AppleGTHit>();
        private AppleGTHit pressed;

        public int ScreenCount => screen.Count;
        public AppleGTHit PressedHit => pressed;

        public void ClearAll()
        {
            permanent.Clear();
            screen.Clear();
            pressed = null;
        }

        public void ClearScreen()
        {
            if (pressed != null && screen.Contains(pressed))
            {
                try { pressed.OnRelease?.Invoke(Vector3.zero); }
                catch { }
                pressed.Pressed = false;
                pressed = null;
            }

            screen.Clear();
        }

        public void AddPermanent(AppleGTHit hit)
        {
            if (hit != null)
                permanent.Add(hit);
        }

        public void AddScreen(AppleGTHit hit)
        {
            if (hit != null)
                screen.Add(hit);
        }

        public void CancelPress()
        {
            if (pressed == null)
                return;

            pressed.Pressed = false;
            pressed = null;
        }

        public bool Contains(AppleGTHit hit) =>
            hit != null && (permanent.Contains(hit) || screen.Contains(hit));

        private static bool IsOver(AppleGTHit hit, Vector3 pointerWorld)
        {
            if (hit == null || !hit.Interactable || hit.Rect == null)
                return false;

            Vector3 local = hit.Rect.InverseTransformPoint(pointerWorld);
            if (!hit.Rect.rect.Contains(new Vector2(local.x, local.y)))
                return false;

            if (hit.ClipRect != null)
            {
                Vector3 clipLocal = hit.ClipRect.InverseTransformPoint(pointerWorld);
                if (!hit.ClipRect.rect.Contains(new Vector2(clipLocal.x, clipLocal.y)))
                    return false;
            }

            return true;
        }

        public bool TryGetTop(Vector3 pointerWorld, out AppleGTHit result)
        {
            for (int i = screen.Count - 1; i >= 0; i--)
            {
                if (IsOver(screen[i], pointerWorld))
                {
                    result = screen[i];
                    return true;
                }
            }

            for (int i = permanent.Count - 1; i >= 0; i--)
            {
                if (IsOver(permanent[i], pointerWorld))
                {
                    result = permanent[i];
                    return true;
                }
            }

            result = null;
            return false;
        }

        public void UpdateHover(Vector3 pointerWorld, bool pointerValid, float deltaTime)
        {
            UpdateList(screen, pointerWorld, pointerValid, deltaTime);
            UpdateList(permanent, pointerWorld, pointerValid, deltaTime);
        }

        private static void UpdateList(List<AppleGTHit> list, Vector3 pointerWorld, bool pointerValid, float deltaTime)
        {
            for (int i = 0; i < list.Count; i++)
            {
                AppleGTHit hit = list[i];
                bool over = pointerValid && IsOver(hit, pointerWorld);
                if (hit.Hovered != over)
                {
                    hit.Hovered = over;
                    try { hit.OnHoverChanged?.Invoke(over); }
                    catch { }
                }

                float target = over || hit.Pressed ? 1f : 0f;
                hit.HoverT = AnimationController.Damp(hit.HoverT, target, 20f, deltaTime);

                if (hit.TintBackground && hit.Background != null)
                {
                    Color baseColor = Color.Lerp(hit.NormalColor, hit.HoverColor, hit.HoverT);
                    if (hit.Pressed)
                        baseColor = Color.Lerp(baseColor, hit.PressedColor, 0.75f);

                    if (hit.Background.color != baseColor)
                        hit.Background.color = baseColor;
                }
            }
        }

        public void Press(Vector3 pointerWorld)
        {
            if (!TryGetTop(pointerWorld, out AppleGTHit hit) || !hit.Interactable)
                return;

            pressed = hit;
            if (hit.OnDrag != null)
            {
                hit.Pressed = true;
                try { hit.OnPress?.Invoke(); }
                catch { }
                try { hit.OnDrag(pointerWorld); }
                catch { }
                return;
            }

            hit.Pressed = true;
            try { hit.OnClick?.Invoke(); }
            catch { }
            hit.Pressed = false;
            pressed = null;
        }

        public void Drag(Vector3 pointerWorld)
        {
            if (pressed == null)
                return;

            if (!Contains(pressed))
            {
                pressed.Pressed = false;
                pressed = null;
                return;
            }

            try { pressed.OnDrag?.Invoke(pointerWorld); }
            catch { }
        }

        public void Release(Vector3 pointerWorld)
        {
            if (pressed == null)
                return;

            AppleGTHit hit = pressed;
            pressed = null;
            hit.Pressed = false;
            try { hit.OnRelease?.Invoke(pointerWorld); }
            catch { }
        }

        public void SetPressedFalse(AppleGTHit hit)
        {
            if (hit != null)
                hit.Pressed = false;
        }
    }
}
