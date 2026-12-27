/*
 * Vorx  Libraries/Interface/AppleGT/AppleGTInput.cs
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
    /// Hit-testing state shared by mouse and VR ray. Pointer/ray sampling lives in AppleGTMenu, while this
    /// class owns press, drag/release and hover animation so every component behaves the same way.
    /// </summary>
    public sealed class AppleGTInput
    {
        public bool HasPointer;
        public bool PointerOnMenu;
        public Vector3 PointerWorld;
        public bool PressedThisFrame;
        public bool Held;
        public bool ReleasedThisFrame;
        public float ScrollDelta;

        public void Process(AppleGTHitRegistry registry, float unscaledDeltaTime)
        {
            if (registry == null)
                return;

            registry.UpdateHover(PointerWorld, HasPointer && PointerOnMenu, unscaledDeltaTime);

            if (PressedThisFrame && HasPointer && PointerOnMenu)
            {
                registry.Press(PointerWorld);
                if (registry.PressedHit != null)
                    AppleGTAudio.PlayClick();
            }

            if (registry.PressedHit != null)
            {
                if (ReleasedThisFrame || !Held)
                    registry.Release(PointerWorld);
                else
                    registry.Drag(PointerWorld);
            }
        }
    }

    /// <summary>Guarded wrapper around Vorx's existing sound system.</summary>
    public static class AppleGTAudio
    {
        public static void PlayClick()
        {
            try
            {
                if (Vorx.Libraries.Audio.Sounds.DefaultSounds.TryGetValue("Button", out string sound))
                    Vorx.Libraries.Audio.Sounds.Play(sound, vibrate: false);
            }
            catch
            {
                // Audio feedback must never break the menu.
            }
        }

        public static void PlayBack()
        {
            try
            {
                if (Vorx.Libraries.Audio.Sounds.DefaultSounds.TryGetValue("Return", out string sound))
                    Vorx.Libraries.Audio.Sounds.Play(sound, vibrate: false);
            }
            catch
            {
            }
        }
    }
}
