/*
 * Vorx  Libraries/Interface/AppleGT/AppleGTModules.cs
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
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Photon.Pun;
using Vorx.Modules;

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>Safe module resolution and text helpers that bridge Apple GT to the existing Vorx registry.</summary>
    public static class AppleGTModules
    {
        private static readonly Regex RichText = new Regex("<.*?>", RegexOptions.Compiled);
        private static readonly Dictionary<string, Module> cache = new Dictionary<string, Module>(StringComparer.OrdinalIgnoreCase);

        public static readonly string[] ExperimentNames =
        {
            "Platforms", "Spider Man", "Grappling Hooks", "Grip Noclip", "Constant Noclip",
            "Instant Teleport", "Velocity Fly", "Reverse Gravity", "Zero Gravity", "High Gravity", "Size Changer"
        };

        public static string CleanText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            string cleaned = RichText.Replace(text, string.Empty);
            cleaned = cleaned.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            return cleaned.Trim();
        }

        public static string CleanTitle(Module module)
        {
            if (module == null)
                return string.Empty;

            string name = CleanText(module.RenderName);
            return StripTrailingBrackets(name);
        }

        private static string StripTrailingBrackets(string name)
        {
            if (string.IsNullOrEmpty(name))
                return string.Empty;

            while (name.Length > 0 && name[name.Length - 1] == ']')
            {
                int open = name.LastIndexOf('[');
                if (open <= 0)
                    break;

                name = name.Substring(0, open).TrimEnd();
            }

            return name.Length == 0 ? CleanText(name) : name;
        }

        public static string DisplayValue(Module module)
        {
            if (module == null)
                return string.Empty;

            string clean = CleanText(module.RenderName);
            if (clean.Length > 0 && clean[clean.Length - 1] == ']')
            {
                int open = clean.LastIndexOf('[');
                if (open >= 0 && open < clean.Length - 1)
                    return clean.Substring(open + 1, clean.Length - open - 2).Trim();
            }

            if (module.getSlider != null)
            {
                try { return module.getSlider().value.ToString(); }
                catch { }
            }

            return module.isSetting && module.value != null ? CleanText(module.value.ToString()) : string.Empty;
        }

        public static string ShortTooltip(Module module)
        {
            if (module == null)
                return string.Empty;

            string tip = CleanText(module.toolTip);
            if (string.IsNullOrEmpty(tip) || tip.StartsWith("This button doesn't have", StringComparison.OrdinalIgnoreCase))
                return module.isTogglable ? "Tap to enable or disable" : "Tap to open";

            const int max = 92;
            if (tip.Length > max)
                tip = tip.Substring(0, max - 3).TrimEnd() + "...";

            return tip;
        }

        private static bool Matches(Module module, string name)
        {
            if (module == null)
                return false;

            if (string.Equals(module.name, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(module.displayName, name, StringComparison.OrdinalIgnoreCase))
                return true;

            string cleanName = CleanText(module.RenderName);
            if (string.Equals(cleanName, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(CleanText(module.name), name, StringComparison.OrdinalIgnoreCase))
                return true;

            if (module.aliases != null)
            {
                for (int i = 0; i < module.aliases.Length; i++)
                {
                    if (string.Equals(module.aliases[i], name, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            // Dynamic module names such as "Auto Dance <color=green>A</color>" clean to "Auto Dance A".
            if (cleanName.Length > name.Length + 1
                && cleanName.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase))
            {
                string suffix = cleanName.Substring(name.Length + 1).Trim();
                if (suffix.Length <= 5 && suffix.IndexOf(' ') < 0)
                    return true;
            }

            return false;
        }

        public static Module Resolve(string name)
        {
            if (string.IsNullOrEmpty(name) || Manager.modules == null)
                return null;

            if (cache.TryGetValue(name, out Module cached) && cached != null)
                return cached;

            Module found = null;
            foreach (KeyValuePair<string, Module[]> category in Manager.modules)
            {
                Module[] list = category.Value;
                if (list == null)
                    continue;

                for (int i = 0; i < list.Length; i++)
                {
                    Module module = list[i];
                    if (Matches(module, name))
                    {
                        found = module;
                        break;
                    }
                }

                if (found != null)
                    break;
            }

            if (found != null)
                cache[name] = found;

            return found;
        }

        public static Module ResolveFirst(params string[] names)
        {
            if (names == null)
                return null;

            for (int i = 0; i < names.Length; i++)
            {
                Module module = Resolve(names[i]);
                if (module != null)
                    return module;
            }

            return null;
        }

        public static bool IsExperiment(Module module)
        {
            if (module == null)
                return false;

            for (int i = 0; i < ExperimentNames.Length; i++)
            {
                Module experiment = Resolve(ExperimentNames[i]);
                if (experiment != null && ReferenceEquals(experiment, module))
                    return true;
            }

            return false;
        }
    }

    public static class AppleGTEnvironment
    {
        public static bool CanUseExperiments(out string reason)
        {
            try
            {
                if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
                {
                    reason = "Offline - private testing allowed";
                    return true;
                }

                var room = PhotonNetwork.CurrentRoom;
                if (!room.IsVisible)
                {
                    reason = "Private room - experiments unlocked";
                    return true;
                }

                IDictionary properties = room.CustomProperties as IDictionary;
                if (properties != null)
                {
                    foreach (DictionaryEntry entry in properties)
                    {
                        string key = entry.Key?.ToString()?.ToLowerInvariant() ?? string.Empty;
                        bool flagged = entry.Value is bool flag && flag;
                        if (!flagged || key.Length == 0)
                            continue;

                        if (key.Contains("mod") || key.Contains("custom") || key.Contains("vorx") || key.Contains("apple"))
                        {
                            reason = "Modded room - experiments unlocked";
                            return true;
                        }
                    }
                }

                reason = "Public rooms keep experiments locked";
                return false;
            }
            catch
            {
                reason = "Offline - private testing allowed";
                return true;
            }
        }

        public static string ExperimentStatus(out bool allowed)
        {
            allowed = CanUseExperiments(out string reason);
            return reason;
        }

        public static int DisableActiveExperiments()
        {
            int disabled = 0;
            for (int i = 0; i < AppleGTModules.ExperimentNames.Length; i++)
            {
                Module module = AppleGTModules.Resolve(AppleGTModules.ExperimentNames[i]);
                if (module == null || !module.enabled || !module.isTogglable)
                    continue;

                try
                {
                    Manager.Toggle(module.name, false, true);
                    disabled++;
                }
                catch (Exception swallowed)
                {
                    Vorx.Core.Logs.Debug(swallowed);
                }
            }

            return disabled;
        }
    }
}
