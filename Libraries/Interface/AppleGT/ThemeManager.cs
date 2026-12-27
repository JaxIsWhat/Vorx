/*
 * Vorx  Libraries/Interface/AppleGT/ThemeManager.cs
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

using System.Collections.Generic;
using UnityEngine;

namespace Vorx.Libraries.Interface.AppleGT
{
    public sealed class AppleTheme
    {
        public string Name;
        public bool Light;

        public Color Overlay;
        public Color Window;
        public Color WindowBorder;
        public Color Sidebar;
        public Color SidebarBorder;
        public Color HeaderGlass;
        public Color Card;
        public Color CardBorder;
        public Color CardHover;
        public Color Panel;
        public Color PanelBorder;
        public Color Track;
        public Color TrackFill;

        public Color TextPrimary;
        public Color TextSecondary;
        public Color TextTertiary;
        public Color Accent;
        public Color AccentHover;
        public Color AccentSoft;
        public Color AccentText;
        public Color Success;
        public Color Warning;
        public Color Danger;
        public Color ToggleOff;
        public Color Input;

        public Color BlobA;
        public Color BlobB;
        public Color BlobC;
        public Color HeroA;
        public Color HeroB;
    }

    /// <summary>Apple-inspired palettes shared by every Apple GT component.</summary>
    public static class ThemeManager
    {
        private static readonly List<AppleTheme> themes = new List<AppleTheme>();
        private static readonly Dictionary<string, int> themeIndexByName = new Dictionary<string, int>();

        static ThemeManager()
        {
            Add(new AppleTheme
            {
                Name = "Cupertino Dark",
                Overlay = Rgba(3, 6, 14, 0.34f),
                Window = Rgba(17, 22, 36, 0.88f),
                WindowBorder = Rgba(255, 255, 255, 0.14f),
                Sidebar = Rgba(255, 255, 255, 0.055f),
                SidebarBorder = Rgba(255, 255, 255, 0.09f),
                HeaderGlass = Rgba(255, 255, 255, 0.035f),
                Card = Rgba(255, 255, 255, 0.065f),
                CardBorder = Rgba(255, 255, 255, 0.11f),
                CardHover = Rgba(255, 255, 255, 0.105f),
                Panel = Rgba(255, 255, 255, 0.085f),
                PanelBorder = Rgba(255, 255, 255, 0.14f),
                Track = Rgba(255, 255, 255, 0.16f),
                TrackFill = Rgb(10, 132, 255),
                TextPrimary = Rgb(245, 246, 250),
                TextSecondary = Rgb(171, 180, 199),
                TextTertiary = Rgb(124, 133, 154),
                Accent = Rgb(10, 132, 255),
                AccentHover = Rgb(58, 154, 255),
                AccentSoft = Rgba(10, 132, 255, 0.20f),
                AccentText = Color.white,
                Success = Rgb(48, 209, 88),
                Warning = Rgb(255, 214, 10),
                Danger = Rgb(255, 69, 58),
                ToggleOff = Rgba(255, 255, 255, 0.22f),
                Input = Rgba(0, 0, 0, 0.24f),
                BlobA = Rgba(10, 132, 255, 0.34f),
                BlobB = Rgba(94, 92, 230, 0.30f),
                BlobC = Rgba(100, 210, 255, 0.18f),
                HeroA = Rgb(10, 132, 255),
                HeroB = Rgb(94, 92, 230)
            });

            Add(new AppleTheme
            {
                Name = "Cupertino Light",
                Light = true,
                Overlay = Rgba(24, 36, 58, 0.20f),
                Window = Rgba(249, 251, 255, 0.90f),
                WindowBorder = Rgba(255, 255, 255, 0.85f),
                Sidebar = Rgba(255, 255, 255, 0.50f),
                SidebarBorder = Rgba(0, 0, 0, 0.06f),
                HeaderGlass = Rgba(255, 255, 255, 0.36f),
                Card = Rgba(255, 255, 255, 0.66f),
                CardBorder = Rgba(0, 0, 0, 0.07f),
                CardHover = Rgba(255, 255, 255, 0.92f),
                Panel = Rgba(255, 255, 255, 0.72f),
                PanelBorder = Rgba(0, 0, 0, 0.07f),
                Track = Rgba(0, 0, 0, 0.11f),
                TrackFill = Rgb(0, 122, 255),
                TextPrimary = Rgb(28, 28, 32),
                TextSecondary = Rgb(87, 93, 108),
                TextTertiary = Rgb(134, 140, 152),
                Accent = Rgb(0, 122, 255),
                AccentHover = Rgb(44, 145, 255),
                AccentSoft = Rgba(0, 122, 255, 0.14f),
                AccentText = Color.white,
                Success = Rgb(52, 199, 89),
                Warning = Rgb(255, 159, 10),
                Danger = Rgb(255, 59, 48),
                ToggleOff = Rgba(60, 60, 67, 0.26f),
                Input = Rgba(0, 0, 0, 0.06f),
                BlobA = Rgba(90, 170, 255, 0.26f),
                BlobB = Rgba(255, 120, 160, 0.16f),
                BlobC = Rgba(130, 220, 255, 0.22f),
                HeroA = Rgb(0, 122, 255),
                HeroB = Rgb(120, 92, 255)
            });

            Add(new AppleTheme
            {
                Name = "Ocean Glass",
                Overlay = Rgba(2, 8, 14, 0.34f),
                Window = Rgba(8, 28, 38, 0.88f),
                WindowBorder = Rgba(120, 235, 235, 0.20f),
                Sidebar = Rgba(100, 220, 230, 0.065f),
                SidebarBorder = Rgba(120, 235, 235, 0.13f),
                HeaderGlass = Rgba(100, 220, 230, 0.05f),
                Card = Rgba(150, 240, 245, 0.075f),
                CardBorder = Rgba(150, 240, 245, 0.14f),
                CardHover = Rgba(150, 240, 245, 0.125f),
                Panel = Rgba(150, 240, 245, 0.10f),
                PanelBorder = Rgba(150, 240, 245, 0.18f),
                Track = Rgba(180, 250, 250, 0.17f),
                TrackFill = Rgb(50, 214, 197),
                TextPrimary = Rgb(238, 252, 252),
                TextSecondary = Rgb(157, 205, 212),
                TextTertiary = Rgb(113, 163, 172),
                Accent = Rgb(50, 214, 197),
                AccentHover = Rgb(90, 232, 216),
                AccentSoft = Rgba(50, 214, 197, 0.20f),
                AccentText = Rgb(4, 30, 34),
                Success = Rgb(84, 230, 142),
                Warning = Rgb(255, 216, 84),
                Danger = Rgb(255, 104, 104),
                ToggleOff = Rgba(180, 250, 250, 0.22f),
                Input = Rgba(0, 0, 0, 0.26f),
                BlobA = Rgba(50, 214, 197, 0.32f),
                BlobB = Rgba(40, 140, 255, 0.28f),
                BlobC = Rgba(130, 255, 220, 0.16f),
                HeroA = Rgb(16, 176, 190),
                HeroB = Rgb(40, 110, 230)
            });

            Add(new AppleTheme
            {
                Name = "Sunset Warmth",
                Overlay = Rgba(12, 5, 10, 0.34f),
                Window = Rgba(35, 20, 32, 0.89f),
                WindowBorder = Rgba(255, 210, 180, 0.18f),
                Sidebar = Rgba(255, 190, 140, 0.06f),
                SidebarBorder = Rgba(255, 200, 160, 0.11f),
                HeaderGlass = Rgba(255, 190, 140, 0.045f),
                Card = Rgba(255, 220, 200, 0.07f),
                CardBorder = Rgba(255, 215, 190, 0.13f),
                CardHover = Rgba(255, 220, 200, 0.115f),
                Panel = Rgba(255, 220, 200, 0.09f),
                PanelBorder = Rgba(255, 215, 190, 0.16f),
                Track = Rgba(255, 230, 210, 0.17f),
                TrackFill = Rgb(255, 159, 10),
                TextPrimary = Rgb(255, 246, 240),
                TextSecondary = Rgb(221, 185, 172),
                TextTertiary = Rgb(176, 140, 132),
                Accent = Rgb(255, 149, 10),
                AccentHover = Rgb(255, 176, 64),
                AccentSoft = Rgba(255, 149, 10, 0.20f),
                AccentText = Rgb(40, 18, 4),
                Success = Rgb(110, 224, 130),
                Warning = Rgb(255, 214, 10),
                Danger = Rgb(255, 88, 90),
                ToggleOff = Rgba(255, 230, 210, 0.22f),
                Input = Rgba(0, 0, 0, 0.28f),
                BlobA = Rgba(255, 120, 80, 0.34f),
                BlobB = Rgba(255, 55, 120, 0.26f),
                BlobC = Rgba(255, 190, 80, 0.18f),
                HeroA = Rgb(255, 110, 70),
                HeroB = Rgb(200, 70, 190)
            });

            Add(new AppleTheme
            {
                Name = "Midnight Purple",
                Overlay = Rgba(4, 2, 12, 0.38f),
                Window = Rgba(18, 14, 34, 0.91f),
                WindowBorder = Rgba(210, 180, 255, 0.18f),
                Sidebar = Rgba(190, 150, 255, 0.06f),
                SidebarBorder = Rgba(200, 170, 255, 0.11f),
                HeaderGlass = Rgba(190, 150, 255, 0.04f),
                Card = Rgba(200, 170, 255, 0.065f),
                CardBorder = Rgba(210, 180, 255, 0.12f),
                CardHover = Rgba(200, 170, 255, 0.11f),
                Panel = Rgba(200, 170, 255, 0.085f),
                PanelBorder = Rgba(210, 180, 255, 0.15f),
                Track = Rgba(220, 200, 255, 0.16f),
                TrackFill = Rgb(191, 90, 242),
                TextPrimary = Rgb(246, 242, 255),
                TextSecondary = Rgb(184, 172, 210),
                TextTertiary = Rgb(132, 122, 164),
                Accent = Rgb(191, 90, 242),
                AccentHover = Rgb(208, 124, 250),
                AccentSoft = Rgba(191, 90, 242, 0.20f),
                AccentText = Color.white,
                Success = Rgb(70, 220, 150),
                Warning = Rgb(255, 214, 10),
                Danger = Rgb(255, 80, 110),
                ToggleOff = Rgba(220, 200, 255, 0.22f),
                Input = Rgba(0, 0, 0, 0.30f),
                BlobA = Rgba(150, 90, 255, 0.34f),
                BlobB = Rgba(70, 110, 255, 0.26f),
                BlobC = Rgba(230, 100, 255, 0.18f),
                HeroA = Rgb(130, 80, 255),
                HeroB = Rgb(220, 70, 190)
            });

            Add(new AppleTheme
            {
                Name = "Graphite",
                Overlay = Rgba(0, 0, 0, 0.40f),
                Window = Rgba(24, 24, 27, 0.92f),
                WindowBorder = Rgba(255, 255, 255, 0.16f),
                Sidebar = Rgba(255, 255, 255, 0.05f),
                SidebarBorder = Rgba(255, 255, 255, 0.09f),
                HeaderGlass = Rgba(255, 255, 255, 0.03f),
                Card = Rgba(255, 255, 255, 0.06f),
                CardBorder = Rgba(255, 255, 255, 0.11f),
                CardHover = Rgba(255, 255, 255, 0.105f),
                Panel = Rgba(255, 255, 255, 0.085f),
                PanelBorder = Rgba(255, 255, 255, 0.14f),
                Track = Rgba(255, 255, 255, 0.16f),
                TrackFill = Rgb(242, 242, 247),
                TextPrimary = Rgb(245, 245, 247),
                TextSecondary = Rgb(174, 174, 182),
                TextTertiary = Rgb(124, 124, 132),
                Accent = Rgb(235, 235, 245),
                AccentHover = Color.white,
                AccentSoft = Rgba(235, 235, 245, 0.16f),
                AccentText = Rgb(24, 24, 27),
                Success = Rgb(48, 209, 88),
                Warning = Rgb(255, 214, 10),
                Danger = Rgb(255, 69, 58),
                ToggleOff = Rgba(255, 255, 255, 0.22f),
                Input = Rgba(0, 0, 0, 0.26f),
                BlobA = Rgba(210, 210, 220, 0.18f),
                BlobB = Rgba(130, 140, 160, 0.18f),
                BlobC = Rgba(255, 255, 255, 0.10f),
                HeroA = Rgb(92, 92, 100),
                HeroB = Rgb(42, 42, 48)
            });
        }

        public static int Count => themes.Count;
        public static IReadOnlyList<AppleTheme> All => themes;

        public static AppleTheme Current
        {
            get
            {
                int index = Mathf.Clamp(SettingsManager.ThemeIndex, 0, themes.Count - 1);
                return themes[index];
            }
        }

        public static string[] Names
        {
            get
            {
                string[] names = new string[themes.Count];
                for (int i = 0; i < themes.Count; i++)
                    names[i] = themes[i].Name;

                return names;
            }
        }

        public static AppleTheme Get(int index) => themes[Mathf.Clamp(index, 0, themes.Count - 1)];

        public static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));

        public static Color MultiplyAlpha(Color color, float factor) => new Color(color.r, color.g, color.b, Mathf.Clamp01(color.a * factor));

        public static Color Mix(Color a, Color b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color(Mathf.Lerp(a.r, b.r, t), Mathf.Lerp(a.g, b.g, t), Mathf.Lerp(a.b, b.b, t), Mathf.Lerp(a.a, b.a, t));
        }

        public static Color Brighten(Color color, float amount) => Mix(color, Color.white, amount);

        public static Color Darken(Color color, float amount) => new Color(color.r * (1f - amount), color.g * (1f - amount), color.b * (1f - amount), color.a);

        private static void Add(AppleTheme theme)
        {
            themeIndexByName[theme.Name] = themes.Count;
            themes.Add(theme);
        }

        public static int IndexOf(string name) =>
            name != null && themeIndexByName.TryGetValue(name, out int index) ? index : 0;

        private static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        private static Color Rgba(byte r, byte g, byte b, float alpha) => new Color32(r, g, b, (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255));
    }
}
