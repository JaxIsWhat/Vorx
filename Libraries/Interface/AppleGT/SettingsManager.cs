/*
 * Vorx  Libraries/Interface/AppleGT/SettingsManager.cs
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
using Vorx.Backend;
using Vorx.Core;
using Vorx.Modules;

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>
    /// Persisted configuration for the Apple GT interface. Values are stored inside the existing
    /// Vorx preferences file (misc section) so they survive restarts and backups without a second file.
    /// </summary>
    public static class SettingsManager
    {
        public const string KeyPrefix = "appleGT_";

        public const int MinOffsetX = -300, MaxOffsetX = 300;
        public const int MinOffsetY = -200, MaxOffsetY = 200;
        public const float MinScale = 0.65f, MaxScale = 1.15f;
        public const float MinOpacity = 0.45f, MaxOpacity = 1f;
        public const float MinAnimationSpeed = 0.5f, MaxAnimationSpeed = 2f;
        public const int MaxRecentModules = 6;

        public static int ThemeIndex = 0;
        public static float MenuOffsetX = 0f;
        public static float MenuOffsetY = 0f;
        public static float MenuScale = 1f;
        public static float UiOpacity = 0.94f;
        public static bool AnimationsEnabled = true;
        public static float AnimationSpeed = 1f;
        public static readonly List<string> RecentModules = new List<string>();

        public static int Version { get; private set; }

        public static void SetThemeIndex(int index, bool save = true)
        {
            int clamped = Mathf.Clamp(index, 0, Mathf.Max(0, ThemeManager.Count - 1));
            if (ThemeIndex == clamped)
                return;

            ThemeIndex = clamped;
            Version++;
            if (save) Save();
        }

        public static void SetMenuOffset(float x, float y, bool save = true)
        {
            float clampedX = Mathf.Clamp(x, MinOffsetX, MaxOffsetX);
            float clampedY = Mathf.Clamp(y, MinOffsetY, MaxOffsetY);
            if (Mathf.Approximately(MenuOffsetX, clampedX) && Mathf.Approximately(MenuOffsetY, clampedY))
                return;

            MenuOffsetX = clampedX;
            MenuOffsetY = clampedY;
            Version++;
            if (save) Save();
        }

        public static void SetMenuScale(float scale, bool save = true)
        {
            float clamped = Mathf.Clamp(scale, MinScale, MaxScale);
            if (Mathf.Approximately(MenuScale, clamped))
                return;

            MenuScale = clamped;
            Version++;
            if (save) Save();
        }

        public static void SetUiOpacity(float opacity, bool save = true)
        {
            float clamped = Mathf.Clamp(opacity, MinOpacity, MaxOpacity);
            if (Mathf.Approximately(UiOpacity, clamped))
                return;

            UiOpacity = clamped;
            Version++;
            if (save) Save();
        }

        public static void SetAnimationsEnabled(bool enabled, bool save = true)
        {
            if (AnimationsEnabled == enabled)
                return;

            AnimationsEnabled = enabled;
            Version++;
            if (save) Save();
        }

        public static void SetAnimationSpeed(float speed, bool save = true)
        {
            float clamped = Mathf.Clamp(speed, MinAnimationSpeed, MaxAnimationSpeed);
            if (Mathf.Approximately(AnimationSpeed, clamped))
                return;

            AnimationSpeed = clamped;
            Version++;
            if (save) Save();
        }

        public static void RememberEnabledModule(Module module)
        {
            if (module == null)
                return;

            string name = module.name;
            if (string.IsNullOrEmpty(name))
                return;

            int existing = RecentModules.IndexOf(name);
            if (existing == 0)
                return;

            if (existing > 0)
                RecentModules.RemoveAt(existing);

            RecentModules.Insert(0, name);
            while (RecentModules.Count > MaxRecentModules)
                RecentModules.RemoveAt(RecentModules.Count - 1);

            Version++;
            Save();
        }

        public static void ClearRecentModules(bool save = true)
        {
            if (RecentModules.Count == 0)
                return;

            RecentModules.Clear();
            Version++;
            if (save) Save();
        }

        public static void ResetToDefaults(bool save = true)
        {
            ThemeIndex = 0;
            MenuOffsetX = 0f;
            MenuOffsetY = 0f;
            MenuScale = 1f;
            UiOpacity = 0.94f;
            AnimationsEnabled = true;
            AnimationSpeed = 1f;
            RecentModules.Clear();
            Version++;
            if (save) Save();
        }

        public static void Save()
        {
            try
            {
                Preferences.Save();
            }
            catch (Exception swallowed)
            {
                Logs.Debug(swallowed);
            }
        }

        public static void ExportToMisc(Dictionary<string, object> misc)
        {
            if (misc == null)
                return;

            misc[KeyPrefix + "theme"] = ThemeIndex;
            misc[KeyPrefix + "offsetX"] = Mathf.Round(MenuOffsetX * 10f) / 10f;
            misc[KeyPrefix + "offsetY"] = Mathf.Round(MenuOffsetY * 10f) / 10f;
            misc[KeyPrefix + "scale"] = Mathf.Round(MenuScale * 100f) / 100f;
            misc[KeyPrefix + "opacity"] = Mathf.Round(UiOpacity * 100f) / 100f;
            misc[KeyPrefix + "animations"] = AnimationsEnabled;
            misc[KeyPrefix + "animationSpeed"] = Mathf.Round(AnimationSpeed * 100f) / 100f;
            misc[KeyPrefix + "recent"] = string.Join("\n", RecentModules);
        }

        public static void ImportFromMisc(IDictionary<string, object> misc)
        {
            if (misc == null)
                return;

            ThemeIndex = Mathf.Clamp(ReadInt(misc, KeyPrefix + "theme", ThemeIndex), 0, Mathf.Max(0, ThemeManager.Count - 1));
            MenuOffsetX = Mathf.Clamp(ReadFloat(misc, KeyPrefix + "offsetX", MenuOffsetX), MinOffsetX, MaxOffsetX);
            MenuOffsetY = Mathf.Clamp(ReadFloat(misc, KeyPrefix + "offsetY", MenuOffsetY), MinOffsetY, MaxOffsetY);
            MenuScale = Mathf.Clamp(ReadFloat(misc, KeyPrefix + "scale", MenuScale), MinScale, MaxScale);
            UiOpacity = Mathf.Clamp(ReadFloat(misc, KeyPrefix + "opacity", UiOpacity), MinOpacity, MaxOpacity);
            AnimationsEnabled = ReadBool(misc, KeyPrefix + "animations", AnimationsEnabled);
            AnimationSpeed = Mathf.Clamp(ReadFloat(misc, KeyPrefix + "animationSpeed", AnimationSpeed), MinAnimationSpeed, MaxAnimationSpeed);

            RecentModules.Clear();
            string recent = ReadString(misc, KeyPrefix + "recent", "");
            if (!string.IsNullOrEmpty(recent))
            {
                foreach (string entry in recent.Split('\n'))
                {
                    string name = entry.Trim();
                    if (name.Length == 0 || RecentModules.Contains(name))
                        continue;

                    RecentModules.Add(name);
                    if (RecentModules.Count >= MaxRecentModules)
                        break;
                }
            }

            Version++;
        }

        private static int ReadInt(IDictionary<string, object> misc, string key, int fallback)
        {
            if (!misc.TryGetValue(key, out object value) || value == null)
                return fallback;

            try { return Convert.ToInt32(value); }
            catch { return fallback; }
        }

        private static float ReadFloat(IDictionary<string, object> misc, string key, float fallback)
        {
            if (!misc.TryGetValue(key, out object value) || value == null)
                return fallback;

            try { return Convert.ToSingle(value); }
            catch { return fallback; }
        }

        private static bool ReadBool(IDictionary<string, object> misc, string key, bool fallback)
        {
            if (!misc.TryGetValue(key, out object value) || value == null)
                return fallback;

            try { return Convert.ToBoolean(value); }
            catch { return fallback; }
        }

        private static string ReadString(IDictionary<string, object> misc, string key, string fallback)
        {
            if (!misc.TryGetValue(key, out object value) || value == null)
                return fallback;

            return value as string ?? fallback;
        }
    }
}
