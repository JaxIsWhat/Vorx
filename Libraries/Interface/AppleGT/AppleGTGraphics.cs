/*
 * Vorx  Libraries/Interface/AppleGT/AppleGTGraphics.cs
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

namespace Vorx.Libraries.Interface.AppleGT
{
    /// <summary>
    /// Runtime generated rounded shapes, gradients and SF-Symbol-like icons. Everything is cached so
    /// rebuilding the interface never leaks textures.
    /// </summary>
    public static class AppleGTGraphics
    {
        public const int SmallRadius = 10;
        public const int MediumRadius = 16;
        public const int LargeRadius = 24;
        public const int WindowRadius = 34;

        private static readonly Dictionary<int, Sprite> roundedCache = new Dictionary<int, Sprite>();
        private static readonly Dictionary<string, Sprite> gradientCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();
        private static Sprite circle;
        private static Sprite glow;

        public static Sprite Circle
        {
            get
            {
                if (circle != null)
                    return circle;

                const int size = 64;
                Texture2D texture = NewTexture(size, size);
                Color[] pixels = new Color[size * size];
                float center = size / 2f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - center;
                    float dy = y + 0.5f - center;
                    float alpha = Mathf.Clamp01(center - 1f - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }

                texture.SetPixels(pixels);
                texture.Apply();
                return circle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            }
        }

        public static Sprite Glow
        {
            get
            {
                if (glow != null)
                    return glow;

                const int size = 128;
                Texture2D texture = NewTexture(size, size);
                Color[] pixels = new Color[size * size];
                float center = size / 2f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - center) / center;
                    float dy = (y + 0.5f - center) / center;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }

                texture.SetPixels(pixels);
                texture.Apply();
                return glow = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            }
        }

        public static Sprite Rounded(int radius)
        {
            radius = Mathf.Clamp(radius, 1, 80);
            if (roundedCache.TryGetValue(radius, out Sprite cached))
                return cached;

            int size = radius * 2 + 4;
            int border = radius + 1;
            Texture2D texture = NewTexture(size, size);
            Color[] pixels = new Color[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = RoundedBoxSdf(x + 0.5f, y + 0.5f, half, half, half, half, radius);
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - distance));
            }

            texture.SetPixels(pixels);
            texture.Apply();

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            roundedCache[radius] = sprite;
            return sprite;
        }

        public static Sprite Gradient(Color from, Color to, float width, float height, int radius, bool horizontal)
        {
            int keyW = Mathf.Max(4, Mathf.RoundToInt(width));
            int keyH = Mathf.Max(4, Mathf.RoundToInt(height));
            string key = $"{ColorKey(from)}|{ColorKey(to)}|{keyW}x{keyH}|{radius}|{(horizontal ? 1 : 0)}";
            if (gradientCache.TryGetValue(key, out Sprite cached))
                return cached;

            float scale = Mathf.Min(1f, 512f / Mathf.Max(width, height));
            int texW = Mathf.Max(4, Mathf.RoundToInt(width * scale));
            int texH = Mathf.Max(4, Mathf.RoundToInt(height * scale));
            Texture2D texture = NewTexture(texW, texH);
            Color[] pixels = new Color[texW * texH];
            float halfW = texW / 2f;
            float halfH = texH / 2f;
            float scaledRadius = radius * scale;

            for (int y = 0; y < texH; y++)
            for (int x = 0; x < texW; x++)
            {
                float t = horizontal ? (x + 0.5f) / texW : (y + 0.5f) / texH;
                Color color = Color.Lerp(from, to, t);
                if (radius > 0)
                {
                    float distance = RoundedBoxSdf(x + 0.5f, y + 0.5f, halfW, halfH, halfW, halfH, scaledRadius);
                    color.a *= Mathf.Clamp01(0.5f - distance);
                }

                pixels[y * texW + x] = color;
            }

            texture.SetPixels(pixels);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texW, texH), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            gradientCache[key] = sprite;
            return sprite;
        }

        public static Sprite Icon(string name)
        {
            if (string.IsNullOrEmpty(name))
                name = "info";

            if (iconCache.TryGetValue(name, out Sprite cached))
                return cached;

            Func<float, float, float> sdf = BuildIcon(name);
            const int size = 64;
            Texture2D texture = NewTexture(size, size);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = sdf(x + 0.5f, y + 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }

            texture.SetPixels(pixels);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            iconCache[name] = sprite;
            return sprite;
        }

        private static Func<float, float, float> BuildIcon(string name)
        {
            switch (name)
            {
                case "home":
                    return (x, y) =>
                    {
                        float roofLeft = Capsule(x, y, 32f, 55f, 12f, 34f, 3.6f);
                        float roofRight = Capsule(x, y, 32f, 55f, 52f, 34f, 3.6f);
                        float body = RoundedBox(x, y, 32f, 23f, 16f, 12.5f, 4f);
                        float door = RoundedBox(x, y, 32f, 13f, 4.5f, 8f, 2f);
                        body = Mathf.Max(body, -door);
                        return Mathf.Min(Mathf.Min(roofLeft, roofRight), body);
                    };

                case "movement":
                    return (x, y) =>
                    {
                        float shaft = Capsule(x, y, 16f, 16f, 45f, 45f, 3.8f);
                        float headA = Capsule(x, y, 45f, 45f, 30f, 45f, 3.8f);
                        float headB = Capsule(x, y, 45f, 45f, 45f, 30f, 3.8f);
                        float lineA = Capsule(x, y, 12f, 26f, 24f, 26f, 2.4f);
                        float lineB = Capsule(x, y, 16f, 37f, 28f, 37f, 2.4f);
                        return Mathf.Min(Mathf.Min(shaft, headA), Mathf.Min(headB, Mathf.Min(lineA, lineB)));
                    };

                case "visuals":
                    return (x, y) =>
                    {
                        float dx = (x - 32f) / 28f;
                        float dy = (y - 32f) / 17f;
                        float ellipse = (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * 17f;
                        float rim = Mathf.Abs(ellipse) - 2.8f;
                        float pupil = CircleSdf(x, y, 32f, 32f, 7.5f);
                        return Mathf.Min(rim, pupil);
                    };

                case "fun":
                    return (x, y) =>
                    {
                        float dx = Mathf.Abs(x - 32f);
                        float dy = Mathf.Abs(y - 32f);
                        float sparkle = (dx + dy - 22f) * 0.7071f;
                        float big = CircleSdf(x, y, 14f, 49f, 3.4f);
                        float small = CircleSdf(x, y, 51f, 14f, 2.6f);
                        return Mathf.Min(sparkle, Mathf.Min(big, small));
                    };

                case "player":
                    return (x, y) =>
                    {
                        float head = CircleSdf(x, y, 32f, 42f, 10.5f);
                        float shoulders = RoundedBox(x, y, 32f, 16f, 19f, 12f, 10f);
                        return Mathf.Min(head, shoulders);
                    };

                case "settings":
                    return (x, y) =>
                    {
                        float lineA = Capsule(x, y, 10f, 47f, 54f, 47f, 2.6f);
                        float lineB = Capsule(x, y, 10f, 32f, 54f, 32f, 2.6f);
                        float lineC = Capsule(x, y, 10f, 17f, 54f, 17f, 2.6f);
                        float knobA = Mathf.Abs(CircleSdf(x, y, 23f, 47f, 7f)) - 2.8f;
                        float knobB = Mathf.Abs(CircleSdf(x, y, 43f, 32f, 7f)) - 2.8f;
                        float knobC = Mathf.Abs(CircleSdf(x, y, 31f, 17f, 7f)) - 2.8f;
                        float lines = Mathf.Min(lineA, Mathf.Min(lineB, lineC));
                        float knobs = Mathf.Min(knobA, Mathf.Min(knobB, knobC));
                        return Mathf.Min(lines, knobs);
                    };

                case "credits":
                case "heart":
                    return (x, y) =>
                    {
                        float left = CircleSdf(x, y, 23f, 39f, 10.5f);
                        float right = CircleSdf(x, y, 41f, 39f, 10.5f);
                        float tip = Convex(x, y, HeartTriangle);
                        return Mathf.Min(Mathf.Min(left, right), tip);
                    };

                case "search":
                    return (x, y) =>
                    {
                        float ring = Mathf.Abs(CircleSdf(x, y, 27f, 38f, 13f)) - 3f;
                        float handle = Capsule(x, y, 37f, 28f, 52f, 13f, 3.6f);
                        return Mathf.Min(ring, handle);
                    };

                case "close":
                    return (x, y) => Mathf.Min(
                        Capsule(x, y, 18f, 18f, 46f, 46f, 3.6f),
                        Capsule(x, y, 46f, 18f, 18f, 46f, 3.6f));

                case "check":
                    return (x, y) => Mathf.Min(
                        Capsule(x, y, 14f, 32f, 26f, 19f, 3.8f),
                        Capsule(x, y, 26f, 19f, 51f, 45f, 3.8f));

                case "chevron":
                    return (x, y) => Mathf.Min(
                        Capsule(x, y, 24f, 14f, 42f, 32f, 3.6f),
                        Capsule(x, y, 42f, 32f, 24f, 50f, 3.6f));

                case "reset":
                    return (x, y) =>
                    {
                        float dx = x - 32f, dy = y - 32f;
                        float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                        if (angle < 0f) angle += 360f;
                        float ring = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 18f) - 3.2f;
                        if (angle > 8f && angle < 62f)
                            ring = 999f;
                        float arrow = Convex(x, y, ResetArrow);
                        return Mathf.Min(ring, arrow);
                    };

                case "lock":
                    return (x, y) =>
                    {
                        float body = RoundedBox(x, y, 32f, 25f, 15f, 12f, 4f);
                        float shackle = Mathf.Abs(CircleSdf(x, y, 32f, 39f, 9f)) - 2.8f;
                        if (y < 34f) shackle = 999f;
                        return Mathf.Min(body, shackle);
                    };

                case "info":
                    return (x, y) =>
                    {
                        float ring = Mathf.Abs(CircleSdf(x, y, 32f, 32f, 24f)) - 3f;
                        float dot = CircleSdf(x, y, 32f, 44f, 3.3f);
                        float stem = Capsule(x, y, 32f, 32f, 32f, 19f, 3.2f);
                        return Mathf.Min(ring, Mathf.Min(dot, stem));
                    };

                case "copy":
                    return (x, y) =>
                    {
                        float back = Mathf.Abs(RoundedBox(x, y, 26f, 27f, 12f, 12f, 4f)) - 2.4f;
                        float front = Mathf.Abs(RoundedBox(x, y, 40f, 39f, 12f, 12f, 4f)) - 2.4f;
                        return Mathf.Min(back, front);
                    };

                case "sparkle":
                    return (x, y) =>
                    {
                        float dx = Mathf.Abs(x - 32f), dy = Mathf.Abs(y - 32f);
                        return Mathf.Min((dx + dy - 26f) * 0.7071f, CircleSdf(x, y, 16f, 49f, 2.8f));
                    };

                default:
                    return (x, y) => Mathf.Min(
                        Mathf.Abs(CircleSdf(x, y, 32f, 32f, 23f)) - 3f,
                        Mathf.Min(CircleSdf(x, y, 32f, 26f, 3f), Capsule(x, y, 32f, 34f, 32f, 44f, 3f)));
            }
        }

        private static readonly Vector2[] HeartTriangle =
        {
            new Vector2(14f, 37f), new Vector2(32f, 10f), new Vector2(50f, 37f)
        };

        private static readonly Vector2[] ResetArrow =
        {
            new Vector2(38f, 57f), new Vector2(55f, 49f), new Vector2(44f, 37f)
        };

        private static Texture2D NewTexture(int width, int height) =>
            new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

        private static string ColorKey(Color c) =>
            $"{Mathf.RoundToInt(c.r * 255f):X2}{Mathf.RoundToInt(c.g * 255f):X2}{Mathf.RoundToInt(c.b * 255f):X2}";

        private static float CircleSdf(float x, float y, float cx, float cy, float r)
        {
            float dx = x - cx, dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        private static float RoundedBox(float x, float y, float cx, float cy, float halfW, float halfH, float radius) =>
            RoundedBoxSdf(x, y, cx, cy, halfW, halfH, radius);

        private static float RoundedBoxSdf(float x, float y, float cx, float cy, float halfW, float halfH, float radius)
        {
            float dx = Mathf.Abs(x - cx) - (halfW - radius);
            float dy = Mathf.Abs(y - cy) - (halfH - radius);
            float ax = Mathf.Max(dx, 0f);
            float ay = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
        }

        private static float Capsule(float x, float y, float ax, float ay, float bx, float by, float radius)
        {
            float pax = x - ax, pay = y - ay;
            float bax = bx - ax, bay = by - ay;
            float lengthSq = bax * bax + bay * bay;
            float h = lengthSq > 0.0001f ? Mathf.Clamp01((pax * bax + pay * bay) / lengthSq) : 0f;
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }

        private static float Convex(float x, float y, Vector2[] points)
        {
            float farthest = float.NegativeInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Length];
                float ex = b.x - a.x;
                float ey = b.y - a.y;
                float length = Mathf.Sqrt(ex * ex + ey * ey);
                if (length < 0.0001f)
                    continue;

                float nx = ey / length;
                float ny = -ex / length;
                float distance = (x - a.x) * nx + (y - a.y) * ny;
                if (distance > farthest)
                    farthest = distance;
            }

            return farthest;
        }
    }
}
