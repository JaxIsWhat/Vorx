/*
 * Vorx  Libraries/Interface/AppleGT/NavigationManager.cs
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

namespace Vorx.Libraries.Interface.AppleGT
{
    public enum AppleGTScreen
    {
        Home,
        Movement,
        Visuals,
        Fun,
        Player,
        Settings,
        Credits
    }

    /// <summary>Owns the active Apple GT tab and exposes the labels/icons used by the sidebar and header.</summary>
    public sealed class NavigationManager
    {
        public static readonly AppleGTScreen[] Screens =
        {
            AppleGTScreen.Home,
            AppleGTScreen.Movement,
            AppleGTScreen.Visuals,
            AppleGTScreen.Fun,
            AppleGTScreen.Player,
            AppleGTScreen.Settings,
            AppleGTScreen.Credits
        };

        public AppleGTScreen Current { get; private set; } = AppleGTScreen.Home;

        public event Action<AppleGTScreen, AppleGTScreen> OnChanged;

        public bool Navigate(AppleGTScreen screen)
        {
            if (Current == screen)
                return false;

            AppleGTScreen previous = Current;
            Current = screen;
            try { OnChanged?.Invoke(previous, screen); }
            catch { }
            return true;
        }

        public void Reset()
        {
            Current = AppleGTScreen.Home;
        }

        public static string Title(AppleGTScreen screen)
        {
            switch (screen)
            {
                case AppleGTScreen.Home: return "Home";
                case AppleGTScreen.Movement: return "Movement";
                case AppleGTScreen.Visuals: return "Visuals";
                case AppleGTScreen.Fun: return "Fun";
                case AppleGTScreen.Player: return "Player";
                case AppleGTScreen.Settings: return "Settings";
                case AppleGTScreen.Credits: return "Credits";
                default: return "Home";
            }
        }

        public static string Subtitle(AppleGTScreen screen)
        {
            switch (screen)
            {
                case AppleGTScreen.Home: return "Welcome to Apple GT";
                case AppleGTScreen.Movement: return "Speed, jumps and private-lobby movement labs";
                case AppleGTScreen.Visuals: return "Colors, cosmetics and interface themes";
                case AppleGTScreen.Fun: return "Animations, particles, sounds and emotes";
                case AppleGTScreen.Player: return "Identity, color and avatar customization";
                case AppleGTScreen.Settings: return "Tune Apple GT to your liking";
                case AppleGTScreen.Credits: return "The people behind Vorx";
                default: return string.Empty;
            }
        }

        public static string Icon(AppleGTScreen screen)
        {
            switch (screen)
            {
                case AppleGTScreen.Home: return "home";
                case AppleGTScreen.Movement: return "movement";
                case AppleGTScreen.Visuals: return "visuals";
                case AppleGTScreen.Fun: return "fun";
                case AppleGTScreen.Player: return "player";
                case AppleGTScreen.Settings: return "settings";
                case AppleGTScreen.Credits: return "credits";
                default: return "home";
            }
        }
    }
}
