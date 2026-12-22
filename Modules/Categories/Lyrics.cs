/*
 * Vorx  Modules/Categories/Lyrics.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Vorx
 * https://github.com/JaxIsWhat/Vorx
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json;
using Vorx.Backend;
using Vorx.Core;
using Vorx.Extensions;
using Vorx.Libraries.Core;
using static Vorx.Frontend.Resources.Fonts;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace Vorx.Modules.Categories
{
    public static class Lyrics
    {
        private const string LrclibSearchEndpoint = "https://lrclib.net/api/search";
        private const int MaxCacheEntries = 24;

        // Word-by-word floating lyrics, modelled after Lyrics in the Sky's "around you" mode.
        private const float DefaultMsPerChar = 70f;
        private const float Preroll = 0.08f;
        private const float LateLimit = 0.9f;
        private const float FadeInTime = 0.24f;
        private const float DefaultHoldTime = 2.15f;
        private const float FadeOutTime = 0.52f;
        private const float TitleHoldTime = 4.2f;
        private const float TitleOnlyBefore = 10f;
        public const int DefaultMaxWordsSetting = 5;
        private const float DefaultMaxYawOffset = 42f;
        private const float MinDistance = 3.0f;
        private const float MaxDistance = 5.6f;
        private const float TitleDistance = 4.4f;
        private const float DefaultWordFontSize = 0.85f;
        private const float DefaultWordOpacity = 0.94f;
        private const float DefaultTitleOpacity = 0.9f;
        private const float RiseBlocks = 0.16f;
        private const float DriftBlocks = 0.03f;
        private const float MaxYawHalfWidth = 30f;

        public const int DefaultColorIndex = 0;
        public const int DefaultSizePercent = 100;
        public const int DefaultOpacityPercent = 94;
        public const int DefaultHoldUnits = 43;
        public const int DefaultDistancePercent = 100;
        public const int DefaultSpreadDegrees = 42;
        public const int DefaultCasingIndex = 0;
        public const int DefaultFontIndex = 0;
        public const int DefaultFontStyleIndex = 0;
        public const int DefaultOutlineWidthUnits = 20;
        public const int DefaultOutlineColorIndex = 0;
        public const int DefaultSyncOffsetMs = 0;
        public const int DefaultFadeSpeedPercent = 100;
        public const int DefaultMotionAmountPercent = 100;
        public const int DefaultTitleHoldUnits = 42;

        public static readonly string[] WordColorNames =
        {
            "Mint", "White", "Cyan", "Sky Blue", "Purple", "Pink", "Red", "Orange", "Yellow"
        };

        public static readonly string[] CasingNames =
        {
            "Normal", "UPPERCASE", "lowercase", "Title Case"
        };

        public static readonly string[] FontNames =
        {
            "Menu Font", "Agency FB", "FreeSans", "DejaVu Sans", "Utopium", "Comic Sans",
            "Cascadia Mono", "Candara", "MS Gothic", "Anton", "SimSun", "Minecraft",
            "Terminal", "OpenDyslexic", "Taiko", "Liberation Sans", "JetBrains Mono Medium",
            "JetBrains Mono ExtraBold", "JetBrains Mono Light", "Oriental Chicken", "DiloWorld",
            "BartKey", "Comfortaa"
        };

        public static readonly string[] FontStyleNames =
        {
            "Menu Font Style", "Normal", "Bold", "Italic", "Bold Italic"
        };

        public static readonly string[] OutlineColorNames =
        {
            "Black", "White", "Mint", "Cyan", "Sky Blue", "Purple", "Pink", "Red", "Orange", "Yellow"
        };

        private static readonly Color[] WordColorPalette =
        {
            new Color(0.6f, 0.98f, 0.72f, 1f),
            new Color(0.96f, 0.98f, 1f, 1f),
            new Color(0.45f, 0.93f, 1f, 1f),
            new Color(0.52f, 0.74f, 1f, 1f),
            new Color(0.8f, 0.62f, 1f, 1f),
            new Color(1f, 0.62f, 0.86f, 1f),
            new Color(1f, 0.56f, 0.56f, 1f),
            new Color(1f, 0.75f, 0.45f, 1f),
            new Color(1f, 0.95f, 0.5f, 1f),
        };

        private static readonly Color[] OutlineColorPalette =
        {
            new Color(0f, 0f, 0f, 0.9f),
            new Color(1f, 1f, 1f, 0.9f),
            new Color(0.6f, 0.98f, 0.72f, 0.9f),
            new Color(0.45f, 0.93f, 1f, 0.9f),
            new Color(0.52f, 0.74f, 1f, 0.9f),
            new Color(0.8f, 0.62f, 1f, 0.9f),
            new Color(1f, 0.62f, 0.86f, 0.9f),
            new Color(1f, 0.56f, 0.56f, 0.9f),
            new Color(1f, 0.75f, 0.45f, 0.9f),
            new Color(1f, 0.95f, 0.5f, 0.9f),
        };

        private static readonly Color TitleColor = new Color(0.96f, 0.98f, 1f, 1f);

        private static Color wordColor = WordColorPalette[DefaultColorIndex];
        private static float wordFontSize = DefaultWordFontSize;
        private static float lyricSizeScale = 1f;
        private static float wordOpacity = DefaultWordOpacity;
        private static float titleOpacity = DefaultTitleOpacity;
        private static float holdTime = DefaultHoldTime;
        private static float lyricDistanceScale = 1f;
        private static int maxWords = DefaultMaxWordsSetting;
        private static float maxYawOffset = DefaultMaxYawOffset;
        private static bool showTitleCard = true;
        private static bool motionEnabled = true;
        private static int casingIndex = DefaultCasingIndex;
        private static int lyricFontIndex = DefaultFontIndex;
        private static int lyricFontStyleIndex = DefaultFontStyleIndex;
        private static float lyricOutlineWidth = DefaultOutlineWidthUnits * 0.01f;
        private static Color lyricOutlineColor = OutlineColorPalette[DefaultOutlineColorIndex];
        private static int syncOffsetMs = DefaultSyncOffsetMs;
        private static float fadeSpeedScale = 1f;
        private static float motionAmount = 1f;
        private static float titleHoldTime = TitleHoldTime;
        private static readonly Regex TimestampRegex = new Regex(@"\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
        private static readonly Regex WordTimestampRegex = new Regex(@"<(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?>", RegexOptions.Compiled);
        private static readonly Regex VoiceTagRegex = new Regex(@"\{[^}]*\}", RegexOptions.Compiled);
        private static readonly Regex OffsetRegex = new Regex(@"^\[offset:\s*([+-]?\d+)\s*\]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex WhitespaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        private sealed class LyricLine
        {
            public float time;
            public float endTime;
            public string text;
            public string[] words;
            public float[] exactWordStarts;
            public float[] wordTimes;
        }

        private sealed class LyricTrack
        {
            public List<LyricLine> lines;
            public float msPerChar;

            public void Prepare(float durationMs)
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    LyricLine line = lines[i];
                    float startMs = line.time * 1000f;
                    float cap = startMs + Mathf.Max(5000f, line.text.Length * 140f + 2500f);
                    float next = i + 1 < lines.Count
                        ? lines[i + 1].time * 1000f
                        : Mathf.Max(startMs + 4000f, durationMs);
                    float endMs = Mathf.Min(next, cap);
                    line.endTime = endMs / 1000f;

                    if (line.words == null || line.words.Length == 0)
                    {
                        line.wordTimes = new float[0];
                        continue;
                    }

                    float[] times = new float[line.words.Length];
                    float sungMs = Mathf.Min((endMs - startMs) * 0.92f, Mathf.Max(400f, line.text.Length * msPerChar));
                    int totalWeight = 0;
                    for (int w = 0; w < line.words.Length; w++)
                        totalWeight += line.words[w].Length + 1;

                    int weight = 0;
                    for (int w = 0; w < line.words.Length; w++)
                    {
                        times[w] = (startMs + sungMs * weight / Mathf.Max(1, totalWeight)) / 1000f;
                        weight += line.words[w].Length + 1;
                    }

                    if (line.exactWordStarts != null)
                    {
                        int count = Mathf.Min(line.exactWordStarts.Length, times.Length);
                        for (int w = 0; w < count; w++)
                        {
                            if (line.exactWordStarts[w] >= 0f)
                                times[w] = line.exactWordStarts[w];
                        }
                    }

                    line.wordTimes = times;
                }
            }
        }

        public sealed class LrclibTrack
        {
            [JsonProperty("trackName")] public string trackName;
            [JsonProperty("artistName")] public string artistName;
            [JsonProperty("duration")] public float duration;
            [JsonProperty("instrumental")] public bool instrumental;
            [JsonProperty("syncedLyrics")] public string syncedLyrics;
        }

        private sealed class SearchOutcome
        {
            public List<LrclibTrack> tracks;
            public bool failed;
        }

        private struct LyricSpot
        {
            public float yawOffset;
            public float distance;
            public float height;
            public float twist;
            public float roll;
        }

        private struct SeenWord
        {
            public float yaw;
            public float elevation;
            public float halfWidth;
            public float halfHeight;
        }

        private sealed class Floater
        {
            public GameObject Go;
            public TextMeshPro Text;
            public Renderer Renderer;
            public Vector3 WorldPosition;
            public Quaternion WorldRotation;
            public float WorldScale;
            public float WidthWorld;
            public float HeightWorld;
            public float BornTime;
            public float HoldTime;
            public float LeaveTime = -1f;
            public float YawOffset;
            public float Opacity;
            public float LastAlpha = -1f;
            public Color BaseColor;
            public bool Active;
            public bool IsTitle;
            public float BaseFontSize = DefaultWordFontSize;
            public int FallbackChars;
            public int FallbackLines = 1;
            public string BaseText = "";
        }

        private static readonly List<Floater> floaters = new List<Floater>();
        private static readonly HashSet<string> spawnedWords = new HashSet<string>();
        private static readonly List<Floater> visibleScratch = new List<Floater>();
        private static readonly List<SeenWord> seenScratch = new List<SeenWord>();
        private static readonly Dictionary<string, LyricTrack> cache = new Dictionary<string, LyricTrack>();
        private static readonly Queue<string> cacheOrder = new Queue<string>();

        private static GameObject root;
        private static TextMeshPro statusText;
        private static string statusMessage = "Waiting for a song to play...";

        private static bool active;
        private static bool loading;
        private static string currentTrackKey = "";
        private static string terminalKey = "";
        private static LyricTrack currentTrack;
        private static int requestVersion;
        private static float nextRetryTime;
        private static Coroutine fetchCoroutine;
        private static UnityWebRequest activeRequest;
        private static System.Random placementRandom = new System.Random();
        private static float lastSongPosition;
        private static bool hasLastSongPosition;
        private static bool titleSpawned;

        public static void Enable()
        {
            active = true;
            requestVersion++;
            currentTrackKey = "";
            terminalKey = "";
            currentTrack = null;
            loading = false;
            nextRetryTime = 0f;
            statusMessage = "Waiting for a song to play...";

            CancelFetch();
            ResetSpawnState("");
            floaters.Clear();
            DestroyRoot();

            Module mediaIntegration = Manager.GetIndex("Media Integration");
            if (mediaIntegration != null && !mediaIntegration.enabled)
            {
                mediaIntegration.enabled = true;
                try { mediaIntegration.enableMethod?.Invoke(); }
                catch (Exception exception) { Logs.Debug(exception); }

                if (!mediaIntegration.excludeFromSave)
                    Preferences.SaveButton(mediaIntegration);
            }
        }

        public static void Disable()
        {
            active = false;
            requestVersion++;
            CancelFetch();
            currentTrackKey = "";
            terminalKey = "";
            currentTrack = null;
            ResetSpawnState("");
            floaters.Clear();
            DestroyRoot();
        }

        public static void ApplyLyricColor(int index)
        {
            index = Mathf.Clamp(index, 0, WordColorPalette.Length - 1);
            wordColor = WordColorPalette[index];

            foreach (Floater floater in floaters)
            {
                if (!floater.Active || floater.IsTitle)
                    continue;
                floater.BaseColor = wordColor;
                floater.LastAlpha = -1f;
            }
        }

        public static void ApplyLyricSize(int percent)
        {
            lyricSizeScale = Mathf.Clamp(percent, 50, 150) / 100f;
            wordFontSize = DefaultWordFontSize * lyricSizeScale;

            foreach (Floater floater in floaters)
            {
                if (!floater.Active || floater.Text == null)
                    continue;

                RefreshFloaterLayout(floater);
            }
        }

        public static void ApplyLyricOpacity(int percent)
        {
            float opacity = Mathf.Clamp(percent, 10, 100) / 100f;
            wordOpacity = opacity;
            titleOpacity = opacity * (DefaultTitleOpacity / DefaultWordOpacity);

            foreach (Floater floater in floaters)
            {
                if (!floater.Active)
                    continue;
                floater.Opacity = floater.IsTitle ? titleOpacity : wordOpacity;
                floater.LastAlpha = -1f;
            }
        }

        public static void ApplyLyricHoldTime(int units) =>
            holdTime = Mathf.Clamp(units, 5, 80) * 0.05f;

        public static void ApplyLyricDistance(int percent) =>
            lyricDistanceScale = Mathf.Clamp(percent, 50, 150) / 100f;

        public static void ApplyMaxFloatingWords(int count)
        {
            maxWords = Mathf.Clamp(count, 1, 10);
            EnforceWordLimit(Time.time);
        }

        public static void ApplyLyricSpread(int degrees) =>
            maxYawOffset = Mathf.Clamp(degrees, 10, 80);

        public static void ApplyLyricCasing(int index)
        {
            casingIndex = Mathf.Clamp(index, 0, CasingNames.Length - 1);
            foreach (Floater floater in floaters)
            {
                if (!floater.Active || floater.Text == null)
                    continue;

                floater.Text.SafeSetText(ApplyCasing(floater.BaseText ?? ""));
                RefreshFloaterLayout(floater);
            }
        }

        public static void ApplyLyricFont(int index)
        {
            lyricFontIndex = Mathf.Clamp(index, 0, FontNames.Length - 1);
            foreach (Floater floater in floaters)
            {
                if (!floater.Active || floater.Text == null)
                    continue;

                floater.Text.SafeSetFont(GetLyricFont());
                RefreshFloaterLayout(floater);
            }

            if (statusText != null)
                statusText.SafeSetFont(GetLyricFont());
        }

        public static void ApplyLyricFontStyle(int index)
        {
            lyricFontStyleIndex = Mathf.Clamp(index, 0, FontStyleNames.Length - 1);
            foreach (Floater floater in floaters)
            {
                if (!floater.Active || floater.Text == null)
                    continue;

                floater.Text.SafeSetFontStyle(GetLyricFontStyle());
                RefreshFloaterLayout(floater);
            }

            if (statusText != null)
                statusText.SafeSetFontStyle(GetLyricFontStyle());
        }

        public static void ApplyLyricOutlineWidth(int units)
        {
            lyricOutlineWidth = Mathf.Clamp(units, 0, 100) * 0.01f;
            ApplyOutlineToAll();
        }

        public static void ApplyLyricOutlineColor(int index)
        {
            lyricOutlineColor = OutlineColorPalette[Mathf.Clamp(index, 0, OutlineColorPalette.Length - 1)];
            ApplyOutlineToAll();
        }

        public static void ApplyLyricSyncOffset(int milliseconds) =>
            syncOffsetMs = Mathf.Clamp(milliseconds, -500, 500);

        public static void ApplyLyricFadeSpeed(int percent) =>
            fadeSpeedScale = Mathf.Clamp(percent, 50, 200) / 100f;

        public static void ApplyLyricMotionAmount(int percent) =>
            motionAmount = Mathf.Clamp(percent, 0, 200) / 100f;

        public static void ApplyTitleCardHoldTime(int units)
        {
            titleHoldTime = Mathf.Clamp(units, 0, 100) * 0.1f;
            foreach (Floater floater in floaters)
            {
                if (floater.Active && floater.IsTitle && floater.LeaveTime < 0f)
                    floater.HoldTime = titleHoldTime;
            }
        }

        private static TMP_FontAsset GetLyricFont()
        {
            if (lyricFontIndex > 0)
            {
                TMP_FontAsset font = GetFont(lyricFontIndex - 1);
                if (font != null)
                    return font;
            }

            return activeFont != null ? activeFont : LiberationSans;
        }

        private static FontStyles GetLyricFontStyle() =>
            lyricFontStyleIndex > 0 ? GetFontStyle(lyricFontStyleIndex - 1) : activeFontStyle;

        private static string ApplyCasing(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";

            switch (casingIndex)
            {
                case 1: return text.ToUpperInvariant();
                case 2: return text.ToLowerInvariant();
                case 3: return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant());
                default: return text;
            }
        }

        private static void ApplyOutline(TextMeshPro text)
        {
            if (text == null)
                return;

            if (Mathf.Abs(text.outlineWidth - lyricOutlineWidth) < 0.00001f && text.outlineColor == lyricOutlineColor)
                return;

            text.outlineWidth = lyricOutlineWidth;
            text.outlineColor = lyricOutlineColor;
            text.UpdateMeshPadding();
            text.SetAllDirty();
        }

        private static void ApplyOutlineToAll()
        {
            foreach (Floater floater in floaters)
            {
                if (floater.Active && floater.Text != null)
                    ApplyOutline(floater.Text);
            }

            if (statusText != null)
                ApplyOutline(statusText);
        }

        private static void RefreshFloaterLayout(Floater floater)
        {
            if (floater == null || floater.Text == null)
                return;

            float fontSize = floater.IsTitle ? floater.BaseFontSize * lyricSizeScale : wordFontSize;
            floater.Text.SafeSetFontSize(fontSize);
            int fallbackChars = floater.FallbackChars > 0 ? floater.FallbackChars : Mathf.Max(1, floater.Text.text.Length);
            int fallbackLines = floater.FallbackLines > 0 ? floater.FallbackLines : 1;
            Vector2 preferred = PreferredSize(floater.Text, floater.Text.text, fontSize, fallbackChars, fallbackLines);
            floater.WidthWorld = Mathf.Max(0.1f, preferred.x * floater.WorldScale);
            floater.HeightWorld = Mathf.Max(0.1f, preferred.y * floater.WorldScale);
        }

        public static void SetTitleCardEnabled(bool enabled)
        {
            showTitleCard = enabled;
            if (enabled)
                return;

            float now = Time.time;
            foreach (Floater floater in floaters)
            {
                if (floater.Active && floater.IsTitle && floater.LeaveTime < 0f)
                    floater.LeaveTime = now;
            }
        }

        public static void SetMotionEnabled(bool enabled) =>
            motionEnabled = enabled;

        private static void DestroyRoot()
        {
            if (root != null)
            {
                root.SetActive(false);
                Object.Destroy(root);
            }

            root = null;
            statusText = null;
        }

        private static void ResetSpawnState(string key)
        {
            spawnedWords.Clear();
            titleSpawned = false;
            hasLastSongPosition = false;
            lastSongPosition = 0f;
            int seed = string.IsNullOrEmpty(key) ? 0 : key.GetHashCode() & 0x7fffffff;
            placementRandom = new System.Random(seed);
        }

        private static void LeaveAllFloaters(float now)
        {
            foreach (Floater floater in floaters)
            {
                if (floater.Active && floater.LeaveTime < 0f)
                    floater.LeaveTime = now;
            }
        }

        private static void UseTrack(LyricTrack track)
        {
            if (track == null)
            {
                currentTrack = null;
                return;
            }

            float durationMs = Mathf.Max(0f, Important.EndTime - Important.StartTime) * 1000f;
            track.Prepare(durationMs);
            currentTrack = track;
        }

        public static void Update()
        {
            if (!active)
                return;

            Camera camera = References.MainCamera;
            if (camera == null)
                return;

            float now = Time.time;
            Module mediaIntegration = Manager.GetIndex("Media Integration");
            bool mediaOff = mediaIntegration == null || !mediaIntegration.enabled;
            bool waitingForMedia = mediaOff || !Important.ValidData
                || string.IsNullOrEmpty(Important.Title) || Important.Title == "Unknown"
                || string.IsNullOrEmpty(Important.Artist) || Important.Artist == "Unknown";

            if (waitingForMedia)
            {
                string waitingMessage = mediaOff ? "Enable Media Integration for lyrics" : "Waiting for a song to play...";
                if (currentTrackKey != "__waiting__" || statusMessage != waitingMessage)
                {
                    if (currentTrackKey != "__waiting__")
                    {
                        currentTrackKey = "__waiting__";
                        requestVersion++;
                        CancelFetch();
                        currentTrack = null;
                        ResetSpawnState("");
                        LeaveAllFloaters(now);
                    }
                    statusMessage = waitingMessage;
                }

                UpdateFloaters(now);
                UpdateStatus(camera, now);
                return;
            }

            string key = Important.Title + "\u001f" + Important.Artist;
            if (key != currentTrackKey)
                OnTrackChanged(key);

            if (currentTrack == null || currentTrack.lines.Count == 0)
            {
                if (!loading && key != terminalKey && now >= nextRetryTime)
                    StartFetch(key);

                UpdateFloaters(now);
                UpdateStatus(camera, now);
                return;
            }

            float song = Important.ElapsedTime + syncOffsetMs / 1000f;
            if (hasLastSongPosition && song < lastSongPosition - 1.5f)
                spawnedWords.Clear();
            lastSongPosition = song;
            hasLastSongPosition = true;

            HideStatus();

            if (!Important.Paused)
                SpawnDueWords(camera, now, song);

            UpdateFloaters(now);
        }

        private static void OnTrackChanged(string key)
        {
            currentTrackKey = key;
            terminalKey = "";
            nextRetryTime = 0f;
            requestVersion++;
            CancelFetch();
            currentTrack = null;
            ResetSpawnState(key);
            LeaveAllFloaters(Time.time);

            if (cache.TryGetValue(key, out LyricTrack cached) && cached != null && cached.lines.Count > 0)
            {
                UseTrack(cached);
                return;
            }

            StartFetch(key);
        }

        private static void StartFetch(string key)
        {
            CancelFetch();
            if (Coroutines.instance == null)
                return;

            loading = true;
            statusMessage = "Finding lyrics...";
            requestVersion++;
            int version = requestVersion;
            float duration = Mathf.Max(0f, Important.EndTime - Important.StartTime);
            fetchCoroutine = Coroutines.instance.StartCoroutine(ResolveLyrics(key, Important.Title, Important.Artist, duration, version));
        }

        private static void CancelFetch()
        {
            if (activeRequest != null)
            {
                try { activeRequest.Abort(); }
                catch (Exception exception) { Logs.Debug(exception); }
                activeRequest = null;
            }

            if (fetchCoroutine != null && Coroutines.instance != null)
                Coroutines.instance.StopCoroutine(fetchCoroutine);
            fetchCoroutine = null;
            loading = false;
        }

        private static IEnumerator ResolveLyrics(string key, string title, string artist, float duration, int version)
        {
            string cleanTitle = title.Trim();
            string cleanArtist = artist.Trim();

            string url = LrclibSearchEndpoint + "?track_name=" + Uri.EscapeDataString(cleanTitle);
            if (cleanArtist.Length > 0)
                url += "&artist_name=" + Uri.EscapeDataString(cleanArtist);

            SearchOutcome first = new SearchOutcome();
            yield return Search(url, version, first);
            if (version != requestVersion) yield break;

            LyricTrack parsed = PickLyrics(first.tracks, duration);
            bool failed = first.failed;

            if ((parsed == null || parsed.lines.Count == 0) && !first.failed)
            {
                SearchOutcome second = new SearchOutcome();
                string query = (cleanTitle + " " + cleanArtist).Trim();
                yield return Search(LrclibSearchEndpoint + "?q=" + Uri.EscapeDataString(query), version, second);
                if (version != requestVersion) yield break;

                parsed = PickLyrics(second.tracks, duration);
                if (second.failed && (first.tracks == null || first.tracks.Count == 0))
                    failed = true;
            }

            if (version != requestVersion) yield break;

            fetchCoroutine = null;
            loading = false;

            if (parsed != null && parsed.lines.Count > 0)
            {
                if (key == currentTrackKey)
                {
                    UseTrack(parsed);
                    ResetSpawnState(key);
                    statusMessage = "";
                }
                Remember(key, parsed);
            }
            else if (failed)
            {
                nextRetryTime = Time.time + 20f;
                statusMessage = "Couldn't load lyrics";
            }
            else
            {
                terminalKey = key;
                nextRetryTime = float.MaxValue;
                statusMessage = "No synced lyrics found";
            }
        }

        private static IEnumerator Search(string url, int version, SearchOutcome outcome)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                activeRequest = request;
                request.timeout = 12;
                request.SetRequestHeader("User-Agent", $"Vorx/{PluginInfo.Version} ({PluginInfo.GitMaster})");
                yield return request.SendWebRequest();

                if (activeRequest == request)
                    activeRequest = null;

                if (version != requestVersion)
                    yield break;

                if (request.result != UnityWebRequest.Result.Success)
                {
                    outcome.failed = true;
                    Logs.LogDebug($"Lyrics search failed: {request.error}");
                    yield break;
                }

                try { outcome.tracks = JsonConvert.DeserializeObject<List<LrclibTrack>>(request.downloadHandler.text); }
                catch (Exception exception)
                {
                    outcome.failed = true;
                    Logs.Debug(exception);
                }
            }
        }

        private static LyricTrack PickLyrics(List<LrclibTrack> tracks, float expectedDuration)
        {
            if (tracks == null || tracks.Count == 0)
                return null;

            LyricTrack bestTrack = null;
            float bestScore = float.MaxValue;

            foreach (LrclibTrack track in tracks)
            {
                if (track == null || string.IsNullOrWhiteSpace(track.syncedLyrics))
                    continue;

                LyricTrack parsed = ParseLrc(track.syncedLyrics);
                if (parsed.lines.Count == 0)
                    continue;

                float score = track.instrumental ? 1000f : 0f;
                if (expectedDuration > 5f && track.duration > 5f)
                    score += Mathf.Abs(track.duration - expectedDuration);

                if (score >= bestScore)
                    continue;

                bestScore = score;
                bestTrack = parsed;
            }

            return bestTrack;
        }

        private static float ParseTimestamp(Match match)
        {
            int minutes = int.Parse(match.Groups[1].Value);
            int seconds = int.Parse(match.Groups[2].Value);
            float fraction = 0f;
            if (match.Groups[3].Success)
            {
                string digits = match.Groups[3].Value;
                fraction = int.Parse(digits) / Mathf.Pow(10f, digits.Length);
            }
            return minutes * 60f + seconds + fraction;
        }

        private static LyricTrack ParseLrc(string lrc)
        {
            List<LyricLine> result = new List<LyricLine>();
            LyricTrack track = new LyricTrack { lines = result, msPerChar = DefaultMsPerChar };
            if (string.IsNullOrEmpty(lrc))
                return track;

            string cleaned = VoiceTagRegex.Replace(lrc.Replace("\r", ""), "");
            string[] rows = cleaned.Split('\n');

            float offset = 0f;
            foreach (string row in rows)
            {
                Match offsetMatch = OffsetRegex.Match(row.Trim());
                if (offsetMatch.Success && int.TryParse(offsetMatch.Groups[1].Value, out int offsetMs))
                {
                    offset = offsetMs / 1000f;
                    break;
                }
            }

            foreach (string row in rows)
            {
                string line = row.Trim();
                if (line.Length == 0 || line[0] != '[')
                    continue;

                List<float> times = new List<float>();
                int index = 0;
                while (index < line.Length && line[index] == '[')
                {
                    Match match = TimestampRegex.Match(line, index);
                    if (!match.Success || match.Index != index)
                        break;

                    times.Add(ParseTimestamp(match));
                    index += match.Length;
                }

                if (times.Count == 0)
                    continue;

                string body = line.Substring(index);
                string text = NormalizeLyricText(body);
                string[] words = text.Length == 0 ? new string[0] : text.Split(' ');
                float[] rawWordStarts = ParseWordStarts(body, text);

                foreach (float rawTime in times)
                {
                    LyricLine parsedLine = new LyricLine
                    {
                        time = Mathf.Max(0f, rawTime - offset),
                        text = text,
                        words = words,
                    };

                    if (rawWordStarts != null)
                    {
                        float[] shifted = new float[rawWordStarts.Length];
                        for (int w = 0; w < rawWordStarts.Length; w++)
                            shifted[w] = rawWordStarts[w] < 0f ? -1f : Mathf.Max(0f, rawWordStarts[w] - offset);
                        parsedLine.exactWordStarts = shifted;
                    }

                    result.Add(parsedLine);
                }
            }

            result.Sort((a, b) => a.time.CompareTo(b.time));
            track.msPerChar = MeasurePace(result);
            return track;
        }

        private static string NormalizeLyricText(string body)
        {
            if (string.IsNullOrEmpty(body))
                return "";

            string text = WordTimestampRegex.Replace(body, "");
            return WhitespaceRegex.Replace(text, " ").Trim();
        }

        private static float[] ParseWordStarts(string body, string text)
        {
            if (string.IsNullOrEmpty(text) || !WordTimestampRegex.IsMatch(body))
                return null;

            string[] words = text.Split(' ');
            float[] starts = new float[words.Length];
            for (int i = 0; i < starts.Length; i++)
                starts[i] = -1f;

            int wordIndex = 0;
            float pending = -1f;
            bool inWord = false;
            int position = 0;

            while (position < body.Length && wordIndex < words.Length)
            {
                Match match = WordTimestampRegex.Match(body, position);
                if (match.Success && match.Index == position)
                {
                    pending = ParseTimestamp(match);
                    position += match.Length;
                    continue;
                }

                char c = body[position];
                if (char.IsWhiteSpace(c))
                {
                    if (inWord)
                    {
                        wordIndex++;
                        inWord = false;
                    }
                }
                else if (!inWord)
                {
                    inWord = true;
                    if (pending >= 0f)
                    {
                        if (wordIndex < starts.Length)
                            starts[wordIndex] = pending;
                        pending = -1f;
                    }
                }

                position++;
            }

            return starts;
        }

        private static float MeasurePace(List<LyricLine> lines)
        {
            List<float> perChar = new List<float>();
            for (int i = 0; i + 1 < lines.Count; i++)
            {
                int chars = lines[i].text.Length;
                float gap = (lines[i + 1].time - lines[i].time) * 1000f;
                if (chars >= 8 && gap > 0f)
                    perChar.Add(gap / chars);
            }

            if (perChar.Count < 4)
                return DefaultMsPerChar;

            perChar.Sort();
            return Mathf.Clamp(perChar[perChar.Count / 4], 40f, 140f);
        }

        private static int FindLineIndex(LyricTrack track, float target)
        {
            int low = 0;
            int high = track.lines.Count - 1;
            int result = -1;

            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (track.lines[middle].time <= target)
                {
                    result = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return result;
        }

        private static void Remember(string key, LyricTrack track)
        {
            if (!cache.ContainsKey(key))
            {
                cacheOrder.Enqueue(key);
                while (cacheOrder.Count > MaxCacheEntries)
                {
                    string oldest = cacheOrder.Dequeue();
                    cache.Remove(oldest);
                }
            }

            cache[key] = track;
        }

        private static void SpawnDueWords(Camera camera, float now, float song)
        {
            LyricTrack track = currentTrack;
            if (track == null || track.lines == null || track.lines.Count == 0)
                return;

            if (!titleSpawned && song < TitleOnlyBefore)
            {
                titleSpawned = true;
                if (showTitleCard)
                    SpawnTitleCard(camera, now);
            }

            int current = FindLineIndex(track, song + Preroll);
            if (current >= 0)
            {
                int start = Mathf.Max(0, current - 1);
                for (int lineIndex = start; lineIndex <= current; lineIndex++)
                {
                    LyricLine line = track.lines[lineIndex];
                    if (line.words == null || line.wordTimes == null)
                        continue;

                    int count = Mathf.Min(line.words.Length, line.wordTimes.Length);
                    for (int w = 0; w < count; w++)
                    {
                        float due = line.wordTimes[w];
                        if (due > song + Preroll)
                            break;

                        string wordKey = lineIndex + "/" + w;
                        if (!spawnedWords.Add(wordKey))
                            continue;

                        if (song - due > LateLimit)
                            continue;

                        SpawnWord(camera, now, line.words[w]);
                    }
                }
            }

            EnforceWordLimit(now);
        }

        private static void EnforceWordLimit(float now)
        {
            visibleScratch.Clear();
            foreach (Floater floater in floaters)
            {
                if (floater.Active && floater.LeaveTime < 0f)
                    visibleScratch.Add(floater);
            }

            if (visibleScratch.Count <= maxWords)
                return;

            visibleScratch.Sort(CompareByBirth);
            int alive = visibleScratch.Count;
            for (int i = 0; i < visibleScratch.Count && alive > maxWords; i++)
            {
                visibleScratch[i].LeaveTime = now;
                alive--;
            }
        }

        private static int CompareByBirth(Floater a, Floater b)
        {
            return a.BornTime.CompareTo(b.BornTime);
        }

        private static void SpawnTitleCard(Camera camera, float now)
        {
            if (camera == null)
                return;

            float playerScale = GetPlayerScale();
            string title = Important.Title ?? "";
            string artist = Important.Artist ?? "";
            string text = "NOW PLAYING\n" + title + "\n" + artist;
            int longest = Mathf.Max(10, Mathf.Max(title.Length, artist.Length));
            float fontSize = Mathf.Clamp(5.6f / longest, 0.22f, 0.5f);

            Floater floater = GetFreeFloater();
            ConfigureText(floater, text, fontSize, TitleColor, titleOpacity);
            floater.IsTitle = true;
            floater.BaseFontSize = fontSize;
            floater.FallbackChars = longest;
            floater.FallbackLines = 3;
            Vector2 preferred = PreferredSize(floater.Text, floater.Text.text, fontSize, longest, 3);
            float worldWidth = preferred.x * playerScale;
            float worldHeight = preferred.y * playerScale;

            float distance = TitleDistance * playerScale * lyricDistanceScale;
            float maxHalfWidthRad = MaxYawHalfWidth * Mathf.Deg2Rad;
            float minDistanceForWidth = worldWidth * 0.5f / Mathf.Max(0.05f, Mathf.Tan(maxHalfWidthRad));
            if (distance < minDistanceForWidth)
                distance = minDistanceForWidth;

            float cameraPitch = Mathf.Clamp(GetCameraPitch(camera), -30f, 30f);
            float elevation = Mathf.Clamp(cameraPitch * 0.8f + 6f, -35f, 45f);
            float height = Mathf.Tan(elevation * Mathf.Deg2Rad) * distance;

            Vector3 cameraPosition = camera.transform.position;
            Vector3 position = cameraPosition
                + Quaternion.Euler(0f, GetCameraYaw(camera), 0f) * Vector3.forward * distance
                + Vector3.up * height;
            Vector3 toCamera = cameraPosition - position;

            floater.WorldPosition = position;
            floater.WorldRotation = toCamera.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(-toCamera, Vector3.up)
                : Quaternion.identity;
            floater.WorldScale = playerScale;
            floater.WidthWorld = worldWidth;
            floater.HeightWorld = worldHeight;
            floater.BornTime = now;
            floater.HoldTime = titleHoldTime;
            floater.LeaveTime = -1f;
            floater.YawOffset = 0f;
            floater.Active = true;
        }

        private static void SpawnWord(Camera camera, float now, string word)
        {
            if (camera == null || string.IsNullOrEmpty(word))
                return;

            float playerScale = GetPlayerScale();
            Floater floater = GetFreeFloater();
            ConfigureText(floater, word, wordFontSize, wordColor, wordOpacity);
            floater.IsTitle = false;
            floater.BaseFontSize = wordFontSize;
            floater.FallbackChars = word.Length;
            floater.FallbackLines = 1;

            int letters = CountLetters(word);
            float wordScale = letters >= 6 ? 1.18f : letters <= 2 ? 0.82f : 1f;
            if (word.Length > 12)
                wordScale *= Mathf.Clamp(12f / word.Length, 0.65f, 1f);

            float worldScale = playerScale * wordScale;
            Vector2 preferred = PreferredSize(floater.Text, floater.Text.text, wordFontSize, word.Length, 1);
            float worldWidth = Mathf.Max(0.1f, preferred.x * worldScale);
            float worldHeight = Mathf.Max(0.1f, preferred.y * worldScale);

            LyricSpot spot = PickSpot(camera, worldWidth, worldHeight, playerScale, now);
            Vector3 cameraPosition = camera.transform.position;
            float yaw = GetCameraYaw(camera) + spot.yawOffset;
            Vector3 position = cameraPosition
                + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * spot.distance
                + Vector3.up * spot.height;
            Vector3 toCamera = cameraPosition - position;
            Quaternion face = toCamera.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(-toCamera, Vector3.up)
                : Quaternion.identity;

            floater.WorldPosition = position;
            floater.WorldRotation = face
                * Quaternion.AngleAxis(spot.twist, Vector3.up)
                * Quaternion.AngleAxis(spot.roll, Vector3.forward);
            floater.WorldScale = worldScale;
            floater.WidthWorld = worldWidth;
            floater.HeightWorld = worldHeight;
            floater.BornTime = now;
            floater.HoldTime = holdTime;
            floater.LeaveTime = -1f;
            floater.YawOffset = spot.yawOffset;
            floater.Active = true;
        }

        private static Vector2 PreferredSize(TextMeshPro text, string value, float fontSize, int fallbackChars, int fallbackLines)
        {
            Vector2 preferred = text.GetPreferredValues(value);
            float fallbackWidth = Mathf.Max(1, fallbackChars) * fontSize * 0.55f;
            float fallbackHeight = Mathf.Max(1, fallbackLines) * fontSize * 1.2f;
            float width = preferred.x > 0.01f ? preferred.x : fallbackWidth;
            float height = preferred.y > 0.01f ? preferred.y : fallbackHeight;
            return new Vector2(width, height);
        }

        private static LyricSpot PickSpot(Camera camera, float widthWorld, float heightWorld, float playerScale, float now)
        {
            Vector3 cameraPosition = camera.transform.position;
            float cameraYaw = GetCameraYaw(camera);
            float cameraPitch = Mathf.Clamp(GetCameraPitch(camera), -30f, 30f);
            BuildSeen(cameraPosition, cameraYaw, now);

            LyricSpot best = default(LyricSpot);
            float bestScore = float.NegativeInfinity;

            for (int attempt = 0; attempt < 32; attempt++)
            {
                float yawOffset = (NextFloat() * 2f - 1f) * maxYawOffset;
                float baseDistance = MinDistance + Mathf.Sqrt(NextFloat()) * (MaxDistance - MinDistance);
                float baseHeight = (NextFloat() * 2.2f - 0.8f) * 0.55f
                    + baseDistance * Mathf.Tan(cameraPitch * 0.7f * Mathf.Deg2Rad);
                baseHeight = Mathf.Clamp(baseHeight, -0.42f, 3.0f);
                float distance = baseDistance * playerScale * lyricDistanceScale;
                float height = baseHeight * playerScale * lyricDistanceScale;

                SeenWord candidate = SeenFromAngles(yawOffset, distance, height, widthWorld, heightWorld);
                float score = 30f;
                int seenCount = seenScratch.Count;
                for (int i = 0; i < seenCount; i++)
                {
                    float weight = 1f + 0.3f * i / Mathf.Max(1, seenCount - 1);
                    score = Mathf.Min(score, Gap(candidate, seenScratch[i]) * weight);
                }

                score -= Mathf.Abs(yawOffset) * 0.05f;
                if (score <= bestScore)
                    continue;

                bestScore = score;
                float twist = (yawOffset < 0f ? 1f : -1f) * (8f + NextFloat() * 22f);
                float roll = (NextFloat() * 2f - 1f) * 7f;
                best = new LyricSpot
                {
                    yawOffset = yawOffset,
                    distance = distance,
                    height = height,
                    twist = twist,
                    roll = roll,
                };
            }

            return best;
        }

        private static SeenWord SeenFromAngles(float yaw, float distance, float height, float widthWorld, float heightWorld)
        {
            return new SeenWord
            {
                yaw = yaw,
                elevation = Mathf.Atan2(height, distance) * Mathf.Rad2Deg,
                halfWidth = Mathf.Atan2(widthWorld * 0.5f, distance) * Mathf.Rad2Deg,
                halfHeight = Mathf.Atan2(heightWorld * 0.5f, distance) * Mathf.Rad2Deg,
            };
        }

        private static void BuildSeen(Vector3 cameraPosition, float cameraYaw, float now)
        {
            seenScratch.Clear();
            visibleScratch.Clear();
            foreach (Floater floater in floaters)
            {
                if (!floater.Active)
                    continue;
                if (floater.LeaveTime >= 0f && now - floater.LeaveTime > (FadeOutTime / Mathf.Max(0.01f, fadeSpeedScale)) * 0.6f)
                    continue;
                visibleScratch.Add(floater);
            }

            visibleScratch.Sort(CompareByBirth);
            foreach (Floater floater in visibleScratch)
            {
                Vector3 delta = floater.WorldPosition - cameraPosition;
                float horizontal = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);
                float distance = Mathf.Max(0.05f, horizontal);
                float worldYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                seenScratch.Add(new SeenWord
                {
                    yaw = Mathf.DeltaAngle(cameraYaw, worldYaw),
                    elevation = Mathf.Atan2(delta.y, distance) * Mathf.Rad2Deg,
                    halfWidth = Mathf.Atan2(floater.WidthWorld * 0.5f, distance) * Mathf.Rad2Deg,
                    halfHeight = Mathf.Atan2(floater.HeightWorld * 0.5f, distance) * Mathf.Rad2Deg,
                });
            }
        }

        private static float Gap(SeenWord a, SeenWord b)
        {
            float sideways = Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) - a.halfWidth - b.halfWidth;
            float upwards = Mathf.Abs(a.elevation - b.elevation) - a.halfHeight - b.halfHeight;
            return Mathf.Max(sideways, upwards);
        }

        private static float NextFloat()
        {
            return (float)placementRandom.NextDouble();
        }

        private static float GetPlayerScale()
        {
            float scale = 1f;
            if (References.LocalRig != null)
                scale = References.LocalRig.scaleFactor;

            return scale > 0.05f ? scale : 1f;
        }

        private static float GetCameraYaw(Camera camera)
        {
            Vector3 forward = camera.transform.forward;
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        private static float GetCameraPitch(Camera camera)
        {
            Vector3 forward = camera.transform.forward;
            return Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private static int CountLetters(string word)
        {
            int count = 0;
            for (int i = 0; i < word.Length; i++)
            {
                if (char.IsLetterOrDigit(word[i]))
                    count++;
            }
            return count;
        }

        private static float OutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        private static float OutQuint(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            float inv2 = inv * inv;
            return 1f - inv2 * inv2 * inv;
        }

        private static float InOutSine(float t)
        {
            return -(Mathf.Cos(Mathf.PI * Mathf.Clamp01(t)) - 1f) * 0.5f;
        }

        private static void UpdateFloaters(float now)
        {
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                Floater floater = floaters[i];
                if (!floater.Active)
                    continue;

                float fadeInTime = FadeInTime / Mathf.Max(0.01f, fadeSpeedScale);
                float fadeOutTime = FadeOutTime / Mathf.Max(0.01f, fadeSpeedScale);
                float age = now - floater.BornTime;
                if (floater.LeaveTime < 0f && age > fadeInTime + floater.HoldTime)
                    floater.LeaveTime = now;

                float outT = floater.LeaveTime < 0f
                    ? 0f
                    : Mathf.Clamp01((now - floater.LeaveTime) / fadeOutTime);
                if (outT >= 1f)
                {
                    DeactivateFloater(floater);
                    continue;
                }

                float inT = Mathf.Clamp01(age / fadeInTime);
                float inEase = OutCubic(inT);
                float fadeOut = InOutSine(outT);
                float alpha = floater.Opacity * inEase * (1f - fadeOut);

                if (alpha < 0.01f)
                {
                    if (floater.Renderer != null && floater.Renderer.enabled)
                        floater.Renderer.enabled = false;
                    continue;
                }

                float motion = motionEnabled ? motionAmount : 0f;
                float lift = motion > 0f
                    ? motion * (-(1f - OutQuint(inT)) * RiseBlocks
                        + fadeOut * RiseBlocks
                        + Mathf.Sin(age * 1.2f + floater.YawOffset) * DriftBlocks) * floater.WorldScale
                    : 0f;

                Transform transform = floater.Go.transform;
                transform.position = floater.WorldPosition + Vector3.up * lift;
                transform.rotation = floater.WorldRotation;

                float scale = floater.WorldScale * (0.9f + 0.1f * inEase) * (1f + 0.05f * motion * fadeOut);
                transform.localScale = new Vector3(scale, scale, scale);

                if (floater.Renderer != null && !floater.Renderer.enabled)
                    floater.Renderer.enabled = true;

                if (floater.LastAlpha < 0f || Mathf.Abs(floater.LastAlpha - alpha) > 0.003f)
                {
                    Color color = floater.BaseColor;
                    color.a = Mathf.Clamp01(alpha);
                    floater.Text.color = color;
                    floater.LastAlpha = alpha;
                }

                floater.Text.SafeSetFont(GetLyricFont());
                floater.Text.SafeSetFontStyle(GetLyricFontStyle());
            }
        }

        private static void ConfigureText(Floater floater, string text, float fontSize, Color color, float opacity)
        {
            floater.BaseText = text;
            floater.Text.SafeSetFont(GetLyricFont());
            floater.Text.SafeSetFontStyle(GetLyricFontStyle());
            floater.Text.SafeSetFontSize(fontSize);
            floater.Text.richText = false;
            ApplyOutline(floater.Text);
            floater.Text.SafeSetText(ApplyCasing(text));
            floater.Text.color = new Color(color.r, color.g, color.b, 0f);
            floater.LastAlpha = 0f;
            floater.Opacity = opacity;
            floater.BaseColor = color;

            if (floater.Go != null && !floater.Go.activeSelf)
                floater.Go.SetActive(true);
            if (floater.Renderer != null)
                floater.Renderer.enabled = false;
        }

        private static void UpdateStatus(Camera camera, float now)
        {
            EnsureStatusText();
            if (!statusText.gameObject.activeSelf)
                statusText.gameObject.SetActive(true);

            float scale = GetPlayerScale();
            Vector3 forward = camera.transform.forward;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;

            Transform transform = statusText.transform;
            transform.position = camera.transform.position + forward * (2.2f * scale);
            transform.localScale = Vector3.one * scale;
            transform.rotation = Quaternion.LookRotation(forward, camera.transform.up);

            statusText.SafeSetFont(GetLyricFont());
            statusText.SafeSetFontStyle(GetLyricFontStyle());
            ApplyOutline(statusText);
            statusText.SafeSetText(statusMessage);

            Color color = new Color(1f, 1f, 1f, 0.72f);
            if (statusText.color != color)
                statusText.color = color;
        }

        private static void HideStatus()
        {
            if (statusText != null && statusText.gameObject.activeSelf)
                statusText.gameObject.SetActive(false);
        }

        private static void EnsureRoot()
        {
            if (root != null)
                return;

            root = new GameObject("Vorx_SpotifyLyrics");
            Object.DontDestroyOnLoad(root);
        }

        private static void EnsureStatusText()
        {
            if (statusText != null)
                return;

            EnsureRoot();
            GameObject go = new GameObject("Vorx_LyricStatus");
            go.transform.SetParent(root.transform, false);

            TextMeshPro text = go.AddComponent<TextMeshPro>();
            text.richText = false;
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 0.75f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = new Color(1f, 1f, 1f, 0.72f);
            text.SafeSetFont(GetLyricFont());
            text.SafeSetFontStyle(GetLyricFontStyle());
            ApplyOutline(text);
            text.text = statusMessage;

            statusText = text;
        }

        private static Floater GetFreeFloater()
        {
            foreach (Floater floater in floaters)
            {
                if (!floater.Active)
                    return floater;
            }

            EnsureRoot();
            GameObject go = new GameObject("Vorx_LyricWord");
            go.transform.SetParent(root.transform, false);

            TextMeshPro text = go.AddComponent<TextMeshPro>();
            text.richText = false;
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = wordFontSize;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = new Color(1f, 1f, 1f, 0f);
            text.SafeSetFont(GetLyricFont());
            text.SafeSetFontStyle(GetLyricFontStyle());
            ApplyOutline(text);
            text.text = "";
            go.SetActive(false);

            Floater created = new Floater
            {
                Go = go,
                Text = text,
                Renderer = text.GetComponent<Renderer>(),
            };
            floaters.Add(created);
            return created;
        }

        private static void DeactivateFloater(Floater floater)
        {
            floater.Active = false;
            floater.LeaveTime = -1f;
            floater.LastAlpha = -1f;
            if (floater.Go != null)
                floater.Go.SetActive(false);
        }
    }
}
