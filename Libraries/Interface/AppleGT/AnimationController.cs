/*
 * Vorx  Libraries/Interface/AppleGT/AnimationController.cs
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

using UnityEngine;

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>
    /// Small unscaled-time easing helper used for the window intro, hover feedback and screen transitions.
    /// When animations are disabled in Apple GT settings every transition snaps to its target.
    /// </summary>
    public sealed class AnimationController
    {
        private readonly float duration;
        private float value;
        private float target;

        public AnimationController(float duration = 0.24f, float initial = 0f)
        {
            this.duration = Mathf.Max(0.01f, duration);
            value = initial;
            target = initial;
        }

        public float Value => value;
        public float Eased => EaseOutCubic(value);
        public float Target => target;
        public bool IsAnimating => !Mathf.Approximately(value, target);

        public void SetTarget(float newTarget, bool instant = false)
        {
            target = newTarget;
            if (instant || !SettingsManager.AnimationsEnabled)
                value = target;
        }

        public void Show(bool instant = false) => SetTarget(1f, instant);

        public void Hide(bool instant = false) => SetTarget(0f, instant);

        public bool Update(float unscaledDeltaTime)
        {
            if (!SettingsManager.AnimationsEnabled)
            {
                if (Mathf.Approximately(value, target))
                    return false;

                value = target;
                return true;
            }

            if (Mathf.Approximately(value, target))
                return false;

            float speed = Mathf.Max(0.05f, SettingsManager.AnimationSpeed);
            float step = unscaledDeltaTime * speed / duration;
            value = Mathf.MoveTowards(value, target, Mathf.Max(0f, step));
            return true;
        }

        public static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float inverse = 1f - t;
            return 1f - inverse * inverse * inverse;
        }

        public static float EaseInOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        public static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float inverse = t - 1f;
            return 1f + c3 * inverse * inverse * inverse + c1 * inverse * inverse;
        }

        public static float Damp(float current, float targetValue, float lambda, float deltaTime)
        {
            if (!SettingsManager.AnimationsEnabled)
                return targetValue;

            float speed = Mathf.Max(0.05f, SettingsManager.AnimationSpeed);
            return Mathf.Lerp(current, targetValue, 1f - Mathf.Exp(-Mathf.Max(0f, lambda) * speed * Mathf.Max(0f, deltaTime)));
        }
    }
}
