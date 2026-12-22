/*
 * Vorx  Modules/Categories/Phone.cs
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
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;
using Valve.Newtonsoft.Json.Linq;
using Vorx.Backend;
using Vorx.Core;
using Vorx.Extensions;
using Vorx.Libraries.Controls;
using Vorx.Libraries.Core;
using Vorx.Libraries.Interface;
using static Vorx.Frontend.Resources.Fonts;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace Vorx.Modules.Categories
{
    public static class Phone
    {
        private const string DesktopUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
        private const string ForYouUrl = "https://www.tiktok.com/foryou";
        private const string EmbedTagBase = "https://www.tiktok.com/embed/tag/";

        private const int RenderWidth = 720;
        private const int RenderHeight = 1280;
        private const float ScreenWidthUnits = 0.28f;
        private const float ScreenHeightUnits = ScreenWidthUnits * RenderHeight / RenderWidth;
        private const int MaxCacheFiles = 60;
        private const long MaxCacheBytes = 350L * 1024L * 1024L;
        private const long MinVideoBytes = 1024L;

        public const int DefaultHandIndex = 0;
        public const int DefaultVolumePercent = 70;
        public const bool DefaultAutoAdvance = true;
        public const int DefaultBrightnessPercent = 100;
        public const int DefaultScalePercent = 100;
        public const int DefaultFeedIndex = 0;

        public static readonly string[] HandNames = { "Right Hand", "Left Hand" };

        public static readonly string[] FeedNames =
        {
            "For You", "fyp", "foryou", "foryoupage", "memes", "funny", "gorillatag", "cats", "satisfying"
        };

        private static readonly string[] FeedTags =
        {
            "fyp", "fyp", "foryou", "foryoupage", "memes", "funny", "gorillatag", "cats", "satisfying"
        };

        private static readonly Regex FrontityScriptRegex = new Regex(
            "<script[^>]*id\\s*=\\s*[\"']__FRONTITY_CONNECT_STATE__[\"'][^>]*>([\\s\\S]*?)</script>",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex UniversalScriptRegex = new Regex(
            "<script[^>]*id\\s*=\\s*\"__UNIVERSAL_DATA_FOR_REHYDRATION__\"[^>]*>([\\s\\S]*?)</script>",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private sealed class TikTokVideo
        {
            public string id;
            public string playUrl;
            public string desc;
            public string author;
            public string coverUrl;
        }

        private static readonly List<TikTokVideo> feed = new List<TikTokVideo>();
        private static readonly List<TikTokVideo> customVideos = new List<TikTokVideo>();

        private static bool active;
        private static bool useLeftHand;
        private static float volumeScale = DefaultVolumePercent / 100f;
        private static bool autoAdvance = DefaultAutoAdvance;
        private static bool loopVideo;
        private static float brightnessScale = DefaultBrightnessPercent / 100f;
        private static float phoneScale = DefaultScalePercent / 100f;
        private static int feedIndex = DefaultFeedIndex;

        private static GameObject sceneRoot;
        private static GameObject screenGo;
        private static RenderTexture renderTexture;
        private static Material screenMaterial;
        private static Material frameMaterial;
        private static VideoPlayer videoPlayer;
        private static AudioSource audioSource;
        private static TextMeshPro statusText;
        private static TextMeshPro descText;
        private static TMP_FontAsset appliedFont;
        private static FontStyles appliedFontStyle;

        private static string statusMessage = "";
        private static string lastShownStatus = null;
        private static string lastShownDesc = null;

        private static bool loadingFeed;
        private static Coroutine feedCoroutine;
        private static UnityWebRequest feedRequest;
        private static int feedVersion;

        private static Coroutine downloadCoroutine;
        private static UnityWebRequest downloadRequest;
        private static string downloadPartPath;
        private static int playVersion;

        private static TikTokVideo currentVideo;
        private static int currentIndex = -1;
        private static bool loadingVideo;
        private static bool isVideoPrepared;
        private static bool pausedByUser;
        private static bool transitioning;
        private static int consecutiveFailures;
        private static float pendingAutoSkipTime = -1f;

        private static bool lastRightPrimary;
        private static bool lastRightSecondary;
        private static bool lastLeftPrimary;
        private static bool lastLeftSecondary;
        private static bool joystickLatched;

        public static bool IsActive => active;
        public static int FeedCount => feed.Count;
        public static string CachePath => CacheDirectory;

        public static string CacheDirectory =>
            Path.GetFullPath(Path.Combine(PluginInfo.BaseDirectory, "PhoneCache"));

        public static void Enable()
        {
            if (active)
                return;

            active = true;
            consecutiveFailures = 0;
            pendingAutoSkipTime = -1f;
            pausedByUser = false;
            isVideoPrepared = false;
            loadingVideo = false;
            transitioning = false;
            currentVideo = null;
            currentIndex = -1;
            lastShownStatus = null;
            lastShownDesc = null;
            appliedFont = null;
            appliedFontStyle = activeFontStyle;

            StopFeedScrape();
            StopDownload();
            CleanupPartFiles();

            try
            {
                SetupScene();
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                active = false;
                DestroyScene();
                Notifications.SendFormat("red", "PHONE", "Could not create the in-game phone.");
                return;
            }

            lastRightPrimary = Controllers.rightPrimary;
            lastRightSecondary = Controllers.rightSecondary;
            lastLeftPrimary = Controllers.leftPrimary;
            lastLeftSecondary = Controllers.leftSecondary;
            joystickLatched = Mathf.Abs(Controllers.rightJoystick.y) > 0.3f;

            statusMessage = feed.Count > 0 ? "" : "Loading feed...";
            UpdatePhoneTextContent();
            UpdateTransform();

            if (feed.Count == 0)
                StartFeedScrape();
            else
                PlayVideoAt(Mathf.Clamp(currentIndex, 0, feed.Count - 1));
        }

        public static void Disable()
        {
            active = false;
            StopFeedScrape();
            StopDownload();
            pendingAutoSkipTime = -1f;
            loadingVideo = false;
            isVideoPrepared = false;
            pausedByUser = false;
            transitioning = false;
            currentVideo = null;
            currentIndex = -1;
            statusMessage = "";
            lastShownStatus = null;
            lastShownDesc = null;
            feed.Clear();
            customVideos.Clear();
            lastRightPrimary = false;
            lastRightSecondary = false;
            lastLeftPrimary = false;
            lastLeftSecondary = false;
            joystickLatched = false;
            DestroyScene();
        }

        public static void ApplyHand(int index) =>
            useLeftHand = Mathf.Clamp(index, 0, HandNames.Length - 1) == 1;

        public static void ApplyVolume(int percent)
        {
            volumeScale = Mathf.Clamp(percent, 0, 100) / 100f;
            if (audioSource != null)
                audioSource.volume = volumeScale;
        }

        public static void SetAutoAdvance(bool enabled) =>
            autoAdvance = enabled;

        public static void SetLoop(bool enabled)
        {
            loopVideo = enabled;
            if (videoPlayer != null)
                videoPlayer.isLooping = loopVideo;
            if (audioSource != null)
                audioSource.loop = loopVideo;
        }

        public static void ApplyBrightness(int percent)
        {
            brightnessScale = Mathf.Clamp(percent, 10, 100) / 100f;
            ApplyScreenBrightness();
        }

        public static void ApplyScale(int percent) =>
            phoneScale = Mathf.Clamp(percent, 50, 150) / 100f;

        public static void ApplyFeed(int index)
        {
            index = Mathf.Clamp(index, 0, FeedNames.Length - 1);
            if (feedIndex == index)
                return;

            feedIndex = index;
            if (active)
                StartFeedScrape();
        }

        public static void Next()
        {
            if (!active)
                return;

            if (feed.Count == 0)
            {
                if (!loadingFeed)
                    StartFeedScrape();
                return;
            }

            PlayVideoAt(currentIndex + 1);
        }

        public static void Previous()
        {
            if (!active)
                return;

            if (feed.Count == 0)
            {
                if (!loadingFeed)
                    StartFeedScrape();
                return;
            }

            PlayVideoAt(currentIndex - 1);
        }

        public static void TogglePause()
        {
            if (!active || videoPlayer == null || currentVideo == null || !isVideoPrepared)
                return;

            try
            {
                if (videoPlayer.isPlaying)
                {
                    videoPlayer.Pause();
                    if (audioSource != null)
                        audioSource.Pause();
                    pausedByUser = true;
                    statusMessage = "Paused";
                }
                else
                {
                    videoPlayer.Play();
                    if (audioSource != null)
                        audioSource.UnPause();
                    pausedByUser = false;
                    statusMessage = "";
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }

            UpdatePhoneTextContent();
        }

        public static void Refresh()
        {
            if (!active)
            {
                Notifications.SendFormat("yellow", "PHONE", "Enable In-Game Phone first.");
                return;
            }

            StartFeedScrape();
        }

        public static void PromptCustomLink() =>
            Vorx.Frontend.Prompts.PromptText(
                "Paste a TikTok video link to play on the phone. Example: https://www.tiktok.com/@user/video/1234567890123456789",
                () => HandleCustomLink(Vorx.Frontend.Keyboard.keyboardInput), null, "Play", "Cancel");

        private static void HandleCustomLink(string input)
        {
            string url = (input ?? "").Trim();
            if (url.Length == 0)
            {
                Notifications.SendFormat("yellow", "PHONE", "No TikTok link entered.");
                return;
            }

            if (!url.Contains("://"))
                url = "https://" + url;

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || !IsTikTokHost(uri.Host))
            {
                Notifications.SendFormat("red", "PHONE", "Enter a valid TikTok link.");
                return;
            }

            EnsureActive();
            StopFeedScrape();

            if (Coroutines.instance == null)
            {
                Notifications.SendFormat("red", "PHONE", "Could not load that TikTok link.");
                return;
            }

            loadingFeed = true;
            statusMessage = "Loading TikTok link...";
            UpdatePhoneTextContent();
            int version = feedVersion;
            feedCoroutine = Coroutines.instance.StartCoroutine(CustomLinkRoutine(uri.AbsoluteUri, version));
        }

        private static bool IsTikTokHost(string host)
        {
            if (string.IsNullOrEmpty(host))
                return false;

            host = host.ToLowerInvariant();
            return host == "tiktok.com" || host.EndsWith(".tiktok.com");
        }

        private static void EnsureActive()
        {
            if (active)
                return;

            Module phoneModule = Manager.GetIndex("In-Game Phone");
            if (phoneModule != null)
            {
                if (!phoneModule.enabled)
                {
                    phoneModule.enabled = true;
                    try { phoneModule.enableMethod?.Invoke(); }
                    catch (Exception exception) { Logs.Debug(exception); }

                    if (!phoneModule.excludeFromSave)
                        Preferences.SaveButton(phoneModule);
                }
            }
            else
            {
                Enable();
            }
        }

        public static void GetCacheStats(out int files, out long bytes)
        {
            files = 0;
            bytes = 0;
            try
            {
                string directory = CacheDirectory;
                if (!Directory.Exists(directory))
                    return;

                foreach (FileInfo info in new DirectoryInfo(directory).GetFiles("*.mp4"))
                {
                    if (!info.Exists)
                        continue;
                    files++;
                    bytes += info.Length;
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static int ClearCache()
        {
            StopDownload();
            int deleted = 0;
            try
            {
                string directory = CacheDirectory;
                if (!Directory.Exists(directory))
                    return 0;

                foreach (string file in Directory.GetFiles(directory))
                {
                    try
                    {
                        File.Delete(file);
                        deleted++;
                    }
                    catch (Exception exception)
                    {
                        Logs.Debug(exception);
                    }
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }

            return deleted;
        }

        public static string GetStatusSummary()
        {
            if (!active)
                return "Phone is off.";

            string state = loadingFeed ? "Loading feed" : currentVideo == null ? "Idle" : loadingVideo ? "Loading video" : pausedByUser ? "Paused" : "Playing";
            string video = currentVideo == null ? "none" : string.IsNullOrEmpty(currentVideo.author) ? currentVideo.id : "@" + currentVideo.author;
            return $"{state}, feed: {feed.Count} video(s), current: {video}";
        }

        private static void StartFeedScrape()
        {
            StopFeedScrape();
            if (!active)
                return;

            if (Coroutines.instance == null)
            {
                statusMessage = "Could not load TikTok feed.";
                UpdatePhoneTextContent();
                return;
            }

            loadingFeed = true;
            statusMessage = "Loading feed...";
            UpdatePhoneTextContent();
            int version = feedVersion;
            feedCoroutine = Coroutines.instance.StartCoroutine(FeedRoutine(version));
        }

        private static void StopFeedScrape()
        {
            if (feedRequest != null)
            {
                try { feedRequest.Abort(); }
                catch (Exception exception) { Logs.Debug(exception); }
                feedRequest = null;
            }

            if (feedCoroutine != null && Coroutines.instance != null)
                Coroutines.instance.StopCoroutine(feedCoroutine);

            feedCoroutine = null;
            loadingFeed = false;
            feedVersion++;
        }

        private static void StopDownload()
        {
            if (downloadRequest != null)
            {
                try { downloadRequest.Abort(); }
                catch (Exception exception) { Logs.Debug(exception); }
                downloadRequest = null;
            }

            if (downloadCoroutine != null && Coroutines.instance != null)
                Coroutines.instance.StopCoroutine(downloadCoroutine);

            downloadCoroutine = null;
            if (!string.IsNullOrEmpty(downloadPartPath))
            {
                TryDeleteFile(downloadPartPath);
                downloadPartPath = null;
            }
            playVersion++;
        }

        private static List<string> BuildScrapeUrls()
        {
            List<string> urls = new List<string> { ForYouUrl };
            int index = Mathf.Clamp(feedIndex, 0, FeedTags.Length - 1);
            if (index == 0)
            {
                urls.Add(EmbedTagBase + "fyp");
                urls.Add(EmbedTagBase + "foryoupage");
            }
            else
            {
                urls.Add(EmbedTagBase + Uri.EscapeDataString(FeedTags[index]));
            }

            return urls;
        }

        private static IEnumerator FeedRoutine(int version)
        {
            List<TikTokVideo> collected = new List<TikTokVideo>();
            HashSet<string> seen = new HashSet<string>();
            int succeeded = 0;

            foreach (string url in BuildScrapeUrls())
            {
                if (version != feedVersion)
                    yield break;

                using (UnityWebRequest request = UnityWebRequest.Get(url))
                {
                    feedRequest = request;
                    request.timeout = 15;
                    request.SetRequestHeader("User-Agent", DesktopUserAgent);
                    request.SetRequestHeader("Accept-Language", "en-US,en;q=0.9");
                    yield return request.SendWebRequest();

                    if (feedRequest == request)
                        feedRequest = null;

                    if (version != feedVersion)
                        yield break;

                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Logs.LogDebug($"TikTok feed request failed: {request.error}");
                        continue;
                    }

                    succeeded++;
                    AddUniqueVideos(collected, seen, ParseTikTokHtml(request.downloadHandler.text));
                }
            }

            if (version != feedVersion || !active)
                yield break;

            ShuffleVideos(collected);

            List<TikTokVideo> refreshed = new List<TikTokVideo>();
            HashSet<string> finalSeen = new HashSet<string>();
            AddUniqueVideos(refreshed, finalSeen, customVideos);
            AddUniqueVideos(refreshed, finalSeen, collected);

            feedCoroutine = null;
            loadingFeed = false;

            if (refreshed.Count == 0)
            {
                if (feed.Count > 0)
                {
                    Notifications.SendFormat("yellow", "PHONE", succeeded == 0 ? "Could not refresh the TikTok feed." : "No videos found in that feed.");
                    if (statusMessage == "Loading feed...")
                        statusMessage = "";
                    UpdatePhoneTextContent();
                    yield break;
                }

                currentVideo = null;
                currentIndex = -1;
                StopDownload();
                StopVideo();
                statusMessage = succeeded == 0 ? "Could not load TikTok feed. Press refresh." : "No videos found. Press refresh.";
                UpdatePhoneTextContent();
                yield break;
            }

            feed.Clear();
            feed.AddRange(refreshed);

            consecutiveFailures = 0;
            PlayVideoAt(0);
        }

        private static IEnumerator CustomLinkRoutine(string url, int version)
        {
            TikTokVideo resolved = null;

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                feedRequest = request;
                request.timeout = 15;
                request.SetRequestHeader("User-Agent", DesktopUserAgent);
                request.SetRequestHeader("Accept-Language", "en-US,en;q=0.9");
                yield return request.SendWebRequest();

                if (feedRequest == request)
                    feedRequest = null;

                if (version != feedVersion)
                    yield break;

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Logs.LogDebug($"TikTok link request failed: {request.error}");
                }
                else
                {
                    List<TikTokVideo> parsed = ParseTikTokHtml(request.downloadHandler.text);
                    if (parsed.Count > 0)
                        resolved = parsed[0];
                }
            }

            if (version != feedVersion || !active)
                yield break;

            feedCoroutine = null;
            loadingFeed = false;

            if (resolved == null)
            {
                statusMessage = "Could not load that TikTok link.";
                UpdatePhoneTextContent();
                Notifications.SendFormat("red", "PHONE", "Could not read a video from that TikTok link.");
                yield break;
            }

            customVideos.RemoveAll(video => video.id == resolved.id);
            customVideos.Insert(0, resolved);
            feed.RemoveAll(video => video.id == resolved.id);
            feed.Insert(0, resolved);
            currentIndex = 0;
            consecutiveFailures = 0;
            PlayVideoAt(0);
        }

        private static List<TikTokVideo> ParseTikTokHtml(string html)
        {
            List<TikTokVideo> result = new List<TikTokVideo>();
            if (string.IsNullOrEmpty(html))
                return result;

            TryParseScript(html, UniversalScriptRegex, result);
            TryParseScript(html, FrontityScriptRegex, result);
            return result;
        }

        private static void TryParseScript(string html, Regex regex, List<TikTokVideo> result)
        {
            Match match = regex.Match(html);
            if (!match.Success)
                return;

            try
            {
                JObject root = JObject.Parse(match.Groups[1].Value);
                CollectVideos(root, result, 0);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void CollectVideos(JToken token, List<TikTokVideo> output, int depth)
        {
            if (token == null || depth > 24)
                return;

            if (token is JObject obj)
            {
                TryExtractVideo(obj, output);
                foreach (JProperty property in obj.Properties())
                    CollectVideos(property.Value, output, depth + 1);
            }
            else if (token is JArray array)
            {
                foreach (JToken item in array)
                    CollectVideos(item, output, depth + 1);
            }
        }

        private static void TryExtractVideo(JObject obj, List<TikTokVideo> output)
        {
            if (obj == null)
                return;

            JToken idToken = obj["id"];
            if (idToken == null || (idToken.Type != JTokenType.String && idToken.Type != JTokenType.Integer))
                return;

            // The bare video object inside an item also has an id and playAddr, so only accept
            // objects that look like a video item with a description or author attached.
            if (obj["desc"] == null && obj["author"] == null && obj["authorUniqueId"] == null)
                return;

            if (obj["privateItem"] != null && obj["privateItem"].Type == JTokenType.Boolean && (bool)obj["privateItem"])
                return;

            string playUrl = ExtractUrl(obj["playAddr"]);
            string cover = ExtractUrl(obj["coverUrl"]);
            if (string.IsNullOrEmpty(cover))
                cover = ExtractUrl(obj["originCoverUrl"]);
            if (string.IsNullOrEmpty(cover))
                cover = ExtractUrl(obj["dynamicCoverUrl"]);

            if (obj["video"] is JObject videoObj)
            {
                if (string.IsNullOrEmpty(playUrl))
                    playUrl = ExtractUrl(videoObj["playAddr"]);
                if (string.IsNullOrEmpty(playUrl))
                    playUrl = ExtractUrl(videoObj["downloadAddr"]);
                if (string.IsNullOrEmpty(cover))
                    cover = ExtractUrl(videoObj["cover"]);
                if (string.IsNullOrEmpty(cover))
                    cover = ExtractUrl(videoObj["originCover"]);
            }

            if (string.IsNullOrEmpty(playUrl) || !IsHttpUrl(playUrl))
                return;

            string author = null;
            if (obj["authorUniqueId"] != null)
                author = obj["authorUniqueId"].ToString();
            if (string.IsNullOrEmpty(author) && obj["author"] is JObject authorObj)
            {
                author = authorObj["uniqueId"]?.ToString();
                if (string.IsNullOrEmpty(author))
                    author = authorObj["nickname"]?.ToString();
            }

            string id = idToken.ToString();
            if (string.IsNullOrEmpty(id))
                return;

            output.Add(new TikTokVideo
            {
                id = id,
                playUrl = playUrl,
                desc = obj["desc"]?.ToString() ?? "",
                author = author ?? "",
                coverUrl = cover ?? "",
            });
        }

        private static string ExtractUrl(JToken token)
        {
            if (token == null)
                return null;

            if (token.Type == JTokenType.String)
            {
                string value = token.ToString().Trim();
                if (value.StartsWith("//"))
                    value = "https:" + value;
                return value;
            }

            if (token is JObject obj)
            {
                if (obj["urlList"] is JArray list)
                {
                    foreach (JToken item in list)
                    {
                        string url = ExtractUrl(item);
                        if (!string.IsNullOrEmpty(url))
                            return url;
                    }
                }

                if (obj["url"] != null)
                    return ExtractUrl(obj["url"]);
            }
            else if (token is JArray array)
            {
                foreach (JToken item in array)
                {
                    string url = ExtractUrl(item);
                    if (!string.IsNullOrEmpty(url))
                        return url;
                }
            }

            return null;
        }

        private static bool IsHttpUrl(string value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && Uri.TryCreate(value, UriKind.Absolute, out Uri uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        private static void AddUniqueVideos(List<TikTokVideo> target, HashSet<string> seen, IEnumerable<TikTokVideo> incoming)
        {
            if (incoming == null)
                return;

            foreach (TikTokVideo video in incoming)
            {
                if (video == null || string.IsNullOrEmpty(video.id) || string.IsNullOrEmpty(video.playUrl))
                    continue;
                if (!seen.Add(video.id))
                    continue;
                target.Add(video);
            }
        }

        private static void ShuffleVideos(List<TikTokVideo> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                TikTokVideo temp = list[i];
                list[i] = list[j];
                list[j] = temp;
            }
        }

        private static void PlayVideoAt(int index)
        {
            if (!active)
                return;

            if (feed.Count == 0)
            {
                statusMessage = "No videos found. Press refresh.";
                UpdatePhoneTextContent();
                return;
            }

            int count = feed.Count;
            index %= count;
            if (index < 0)
                index += count;

            currentIndex = index;
            currentVideo = feed[index];
            pendingAutoSkipTime = -1f;
            pausedByUser = false;
            loadingVideo = false;
            isVideoPrepared = false;
            statusMessage = "";
            lastShownStatus = null;
            lastShownDesc = null;

            StopDownload();
            StopVideo();

            if (!active)
                return;

            if (TryGetCachedPath(currentVideo, out string cachedPath))
            {
                BeginPlayback(currentVideo, cachedPath);
                return;
            }

            if (Coroutines.instance == null)
            {
                HandlePlaybackFailure("Cannot load videos.");
                return;
            }

            loadingVideo = true;
            statusMessage = "Downloading video...";
            UpdatePhoneTextContent();
            int version = playVersion;
            string targetPath = CachePathFor(currentVideo);
            downloadCoroutine = Coroutines.instance.StartCoroutine(DownloadRoutine(currentVideo, version, targetPath));
        }

        private static IEnumerator DownloadRoutine(TikTokVideo video, int version, string targetPath)
        {
            string partPath = targetPath + ".part";
            string directory = CacheDirectory;
            downloadPartPath = partPath;

            try
            {
                Directory.CreateDirectory(directory);
                if (File.Exists(partPath))
                    File.Delete(partPath);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                downloadCoroutine = null;
                downloadPartPath = null;
                if (version == playVersion)
                    HandlePlaybackFailure("Could not save video.");
                yield break;
            }

            using (UnityWebRequest request = UnityWebRequest.Get(video.playUrl))
            {
                downloadRequest = request;
                request.timeout = 40;
                request.SetRequestHeader("User-Agent", DesktopUserAgent);
                request.SetRequestHeader("Referer", "https://www.tiktok.com/");

                bool streamToDisk = true;
                try
                {
                    request.downloadHandler = new DownloadHandlerFile(partPath) { removeFileOnAbort = true };
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                    streamToDisk = false;
                }

                yield return request.SendWebRequest();

                if (downloadRequest == request)
                    downloadRequest = null;

                if (version != playVersion)
                {
                    TryDeleteFile(partPath);
                    if (downloadPartPath == partPath)
                        downloadPartPath = null;
                    yield break;
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Logs.LogDebug($"TikTok video download failed: {request.error}");
                    TryDeleteFile(partPath);
                    downloadCoroutine = null;
                    downloadPartPath = null;
                    if (active)
                        HandlePlaybackFailure("Video failed to download.");
                    yield break;
                }

                try
                {
                    if (!streamToDisk)
                        File.WriteAllBytes(partPath, request.downloadHandler.data);

                    if (!File.Exists(partPath) || new FileInfo(partPath).Length < MinVideoBytes)
                    {
                        TryDeleteFile(partPath);
                        downloadCoroutine = null;
                        downloadPartPath = null;
                        if (active)
                            HandlePlaybackFailure("Video failed to download.");
                        yield break;
                    }

                    if (File.Exists(targetPath))
                        File.Delete(targetPath);
                    File.Move(partPath, targetPath);
                    downloadPartPath = null;
                    PruneCache(video.id);
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                    TryDeleteFile(partPath);
                    downloadCoroutine = null;
                    downloadPartPath = null;
                    if (active)
                        HandlePlaybackFailure("Could not save video.");
                    yield break;
                }
            }

            downloadCoroutine = null;
            if (version != playVersion || !active)
                yield break;

            BeginPlayback(video, targetPath);
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static string CachePathFor(TikTokVideo video)
        {
            string safeId = SafeFileName(video?.id);
            if (string.IsNullOrEmpty(safeId))
                safeId = Mathf.Abs((video?.playUrl ?? "").GetHashCode()).ToString();
            return Path.Combine(CacheDirectory, safeId + ".mp4");
        }

        private static string SafeFileName(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            char[] invalid = Path.GetInvalidFileNameChars();
            System.Text.StringBuilder builder = new System.Text.StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                    builder.Append(c);
                else if (Array.IndexOf(invalid, c) < 0)
                    builder.Append('_');
            }

            return builder.ToString();
        }

        private static bool TryGetCachedPath(TikTokVideo video, out string path)
        {
            path = CachePathFor(video);
            try
            {
                FileInfo info = new FileInfo(path);
                if (info.Exists && info.Length >= MinVideoBytes)
                    return true;
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }

            path = null;
            return false;
        }

        private static void PruneCache(string keepId)
        {
            try
            {
                string directory = CacheDirectory;
                if (!Directory.Exists(directory))
                    return;

                string keepName = SafeFileName(keepId) + ".mp4";
                List<FileInfo> files = new DirectoryInfo(directory).GetFiles("*.mp4").ToList();
                long total = 0;
                foreach (FileInfo file in files)
                    total += file.Length;

                List<FileInfo> deletable = files
                    .Where(file => file.Name != keepName)
                    .OrderBy(file => file.LastWriteTimeUtc)
                    .ToList();

                int index = 0;
                while (index < deletable.Count && (files.Count > MaxCacheFiles || total > MaxCacheBytes))
                {
                    FileInfo oldest = deletable[index++];
                    total -= oldest.Length;
                    files.Remove(oldest);
                    try { oldest.Delete(); }
                    catch (Exception exception) { Logs.Debug(exception); }
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void CleanupPartFiles()
        {
            try
            {
                string directory = CacheDirectory;
                if (!Directory.Exists(directory))
                    return;

                foreach (string file in Directory.GetFiles(directory, "*.part"))
                    TryDeleteFile(file);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void SetupScene()
        {
            if (sceneRoot != null)
                return;

            renderTexture = new RenderTexture(RenderWidth, RenderHeight, 0)
            {
                name = "Vorx_PhoneTexture",
            };
            renderTexture.Create();

            sceneRoot = new GameObject("Vorx_InGamePhone");
            Object.DontDestroyOnLoad(sceneRoot);

            Shader frameShader = Vorx.Extensions.GameObj.FindShader("Universal Render Pipeline/Unlit")
                ?? Vorx.Extensions.GameObj.FindShader("Unlit/Color")
                ?? Vorx.Extensions.GameObj.FindShader("Sprites/Default");
            frameMaterial = new Material(frameShader);
            SetMaterialColor(frameMaterial, new Color(0.02f, 0.02f, 0.025f, 1f));

            GameObject frameGo = new GameObject("Frame");
            frameGo.transform.SetParent(sceneRoot.transform, false);
            frameGo.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            frameGo.transform.localScale = new Vector3(ScreenWidthUnits + 0.024f, ScreenHeightUnits + 0.032f, 1f);
            MeshFilter frameFilter = frameGo.AddComponent<MeshFilter>();
            frameFilter.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            MeshRenderer frameRenderer = frameGo.AddComponent<MeshRenderer>();
            frameRenderer.material = frameMaterial;

            screenGo = new GameObject("Screen");
            screenGo.transform.SetParent(sceneRoot.transform, false);
            screenGo.transform.localPosition = Vector3.zero;
            screenGo.transform.localScale = new Vector3(ScreenWidthUnits, ScreenHeightUnits, 1f);
            MeshFilter screenFilter = screenGo.AddComponent<MeshFilter>();
            screenFilter.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            MeshRenderer screenRenderer = screenGo.AddComponent<MeshRenderer>();

            Shader screenShader = Vorx.Extensions.GameObj.FindShader("Universal Render Pipeline/Unlit")
                ?? Vorx.Extensions.GameObj.FindShader("Unlit/Texture")
                ?? Vorx.Extensions.GameObj.FindShader("Sprites/Default");
            screenMaterial = new Material(screenShader);
            screenMaterial.mainTexture = renderTexture;
            if (screenMaterial.HasProperty("_BaseMap"))
                screenMaterial.SetTexture("_BaseMap", renderTexture);
            screenRenderer.material = screenMaterial;
            ApplyScreenBrightness();

            videoPlayer = sceneRoot.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false;
            videoPlayer.source = VideoSource.Url;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = renderTexture;
            videoPlayer.isLooping = loopVideo;
            videoPlayer.skipOnDrop = true;
            videoPlayer.waitForFirstFrame = false;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            videoPlayer.controlledAudioTrackCount = 1;
            videoPlayer.EnableAudioTrack(0, true);

            audioSource = sceneRoot.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = loopVideo;
            audioSource.spatialBlend = 0.75f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.minDistance = 0.6f;
            audioSource.maxDistance = 18f;
            audioSource.volume = volumeScale;
            videoPlayer.SetTargetAudioSource(0, audioSource);

            videoPlayer.loopPointReached += OnVideoEnded;
            videoPlayer.errorReceived += OnVideoError;
            videoPlayer.prepareCompleted += OnVideoPrepared;

            statusText = CreatePhoneText("Status", 0.026f, new Vector3(0f, 0.02f, -0.012f), TextAlignmentOptions.Center);
            descText = CreatePhoneText("Description", 0.017f, new Vector3(0f, -0.16f, -0.012f), TextAlignmentOptions.Top);
        }

        private static TextMeshPro CreatePhoneText(string name, float fontSize, Vector3 localPosition, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(sceneRoot.transform, false);
            go.transform.localPosition = localPosition;

            TextMeshPro text = go.AddComponent<TextMeshPro>();
            text.richText = false;
            text.alignment = alignment;
            text.fontSize = fontSize;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = new Color(1f, 1f, 1f, 0.96f);
            text.outlineWidth = 0.2f;
            text.outlineColor = new Color(0f, 0f, 0f, 0.95f);
            text.SafeSetFont(activeFont != null ? activeFont : LiberationSans);
            text.SafeSetFontStyle(activeFontStyle);
            text.SafeSetText("");
            go.SetActive(false);
            return text;
        }

        private static void DestroyScene()
        {
            if (videoPlayer != null)
            {
                try
                {
                    videoPlayer.loopPointReached -= OnVideoEnded;
                    videoPlayer.errorReceived -= OnVideoError;
                    videoPlayer.prepareCompleted -= OnVideoPrepared;
                    videoPlayer.Stop();
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                }

                try { videoPlayer.targetTexture = null; }
                catch (Exception exception) { Logs.Debug(exception); }
            }

            if (audioSource != null)
            {
                try { audioSource.Stop(); }
                catch (Exception exception) { Logs.Debug(exception); }
            }

            if (sceneRoot != null)
            {
                sceneRoot.SetActive(false);
                Object.Destroy(sceneRoot);
            }

            sceneRoot = null;
            screenGo = null;
            videoPlayer = null;
            audioSource = null;
            statusText = null;
            descText = null;
            appliedFont = null;

            if (screenMaterial != null)
            {
                Object.Destroy(screenMaterial);
                screenMaterial = null;
            }

            if (frameMaterial != null)
            {
                Object.Destroy(frameMaterial);
                frameMaterial = null;
            }

            if (renderTexture != null)
            {
                try
                {
                    renderTexture.Release();
                    Object.Destroy(renderTexture);
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                }

                renderTexture = null;
            }
        }

        private static void SetMaterialColor(Material material, Color color)
        {
            if (material == null)
                return;

            material.color = color;
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
        }

        private static void ApplyScreenBrightness()
        {
            if (screenMaterial == null)
                return;

            float value = brightnessScale;
            SetMaterialColor(screenMaterial, new Color(value, value, value, 1f));
        }

        private static void StopVideo()
        {
            if (videoPlayer == null)
                return;

            transitioning = true;
            try
            {
                videoPlayer.Stop();
                videoPlayer.url = "";
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
            finally
            {
                transitioning = false;
            }
        }

        private static void BeginPlayback(TikTokVideo video, string path)
        {
            if (!active || videoPlayer == null || path == null)
                return;

            transitioning = true;
            try
            {
                videoPlayer.Stop();
                videoPlayer.url = "file://" + Path.GetFullPath(path);
                videoPlayer.isLooping = loopVideo;
                videoPlayer.SetTargetAudioSource(0, audioSource);
                if (audioSource != null)
                    audioSource.volume = volumeScale;

                loadingVideo = true;
                isVideoPrepared = false;
                pausedByUser = false;
                statusMessage = "Loading video...";
                UpdatePhoneTextContent();
                videoPlayer.Prepare();
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                transitioning = false;
                HandlePlaybackFailure("Could not play video.");
                return;
            }
            finally
            {
                transitioning = false;
            }
        }

        private static void OnVideoPrepared(VideoPlayer source)
        {
            if (!active || source == null || transitioning)
                return;

            loadingVideo = false;
            isVideoPrepared = true;
            pausedByUser = false;
            consecutiveFailures = 0;
            pendingAutoSkipTime = -1f;
            statusMessage = "";
            try
            {
                if (audioSource != null)
                {
                    audioSource.volume = volumeScale;
                    audioSource.loop = loopVideo;
                }
                source.isLooping = loopVideo;
                source.Play();
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                HandlePlaybackFailure("Could not play video.");
                return;
            }

            UpdatePhoneTextContent();
        }

        private static void OnVideoEnded(VideoPlayer source)
        {
            if (!active || transitioning || loopVideo || !isVideoPrepared)
                return;

            if (autoAdvance)
            {
                if (feed.Count > 1)
                    Next();
            }
            else
            {
                pausedByUser = true;
                statusMessage = "Finished";
                UpdatePhoneTextContent();
            }
        }

        private static void OnVideoError(VideoPlayer source, string message)
        {
            if (!active || transitioning)
                return;

            Logs.LogDebug($"TikTok video playback error: {message}");
            HandlePlaybackFailure("Playback failed.");
        }

        private static void HandlePlaybackFailure(string message)
        {
            if (!active)
                return;

            loadingVideo = false;
            isVideoPrepared = false;
            consecutiveFailures++;
            statusMessage = string.IsNullOrEmpty(message) ? "Video failed to load." : message;
            UpdatePhoneTextContent();

            if (consecutiveFailures >= 3)
            {
                statusMessage = "Videos failed to load. Press refresh.";
                pendingAutoSkipTime = -1f;
                UpdatePhoneTextContent();
                return;
            }

            if (autoAdvance && feed.Count > 1)
                pendingAutoSkipTime = Time.unscaledTime + 1.2f;
        }

        public static void Update()
        {
            if (!active)
                return;

            UpdateTransform();
            UpdateFontsIfNeeded();

            if (pendingAutoSkipTime > 0f && Time.unscaledTime >= pendingAutoSkipTime)
            {
                pendingAutoSkipTime = -1f;
                Next();
            }

            bool rightPrimary = Controllers.rightPrimary;
            bool rightSecondary = Controllers.rightSecondary;
            bool leftPrimary = Controllers.leftPrimary;
            bool leftSecondary = Controllers.leftSecondary;
            Vector2 rightStick = Controllers.rightJoystick;

            bool canControl = Vorx.Frontend.Settings.menu == null && !Vorx.Frontend.Keyboard.inTextInput;
            if (!canControl)
            {
                lastRightPrimary = rightPrimary;
                lastRightSecondary = rightSecondary;
                lastLeftPrimary = leftPrimary;
                lastLeftSecondary = leftSecondary;
                joystickLatched = Mathf.Abs(rightStick.y) > 0.3f;
                return;
            }

            if (rightPrimary && !lastRightPrimary)
                Next();
            if (rightSecondary && !lastRightSecondary)
                Previous();
            if (leftPrimary && !lastLeftPrimary)
                TogglePause();
            if (leftSecondary && !lastLeftSecondary)
                Refresh();

            if (!joystickLatched && Mathf.Abs(rightStick.y) > 0.75f && Mathf.Abs(rightStick.y) > Mathf.Abs(rightStick.x) * 1.25f)
            {
                joystickLatched = true;
                if (rightStick.y > 0f)
                    Next();
                else
                    Previous();
            }
            else if (joystickLatched && Mathf.Abs(rightStick.y) < 0.35f)
            {
                joystickLatched = false;
            }

            lastRightPrimary = rightPrimary;
            lastRightSecondary = rightSecondary;
            lastLeftPrimary = leftPrimary;
            lastLeftSecondary = leftSecondary;
        }

        private static void UpdateTransform()
        {
            if (sceneRoot == null)
                return;

            Camera camera = References.MainCamera;
            if (camera == null || References.Tagger == null)
            {
                if (sceneRoot.activeSelf)
                    sceneRoot.SetActive(false);
                return;
            }

            Transform hand = useLeftHand ? References.LeftHand : References.RightHand;
            if (hand == null)
            {
                if (sceneRoot.activeSelf)
                    sceneRoot.SetActive(false);
                return;
            }

            if (!sceneRoot.activeSelf)
                sceneRoot.SetActive(true);

            float playerScale = 1f;
            if (References.LocalRig != null && References.LocalRig.scaleFactor > 0.05f)
                playerScale = References.LocalRig.scaleFactor;

            Vector3 cameraPosition = camera.transform.position;
            Vector3 handPosition = hand.position;
            Vector3 towardCamera = cameraPosition - handPosition;
            if (towardCamera.sqrMagnitude > 0.0001f)
                towardCamera.Normalize();

            Vector3 position = handPosition
                + Vector3.up * (0.22f * playerScale)
                + towardCamera * (0.04f * playerScale);
            Vector3 facing = position - cameraPosition;
            sceneRoot.transform.position = position;
            if (facing.sqrMagnitude > 0.0001f)
                sceneRoot.transform.rotation = Quaternion.LookRotation(facing, camera.transform.up);
            sceneRoot.transform.localScale = Vector3.one * (playerScale * phoneScale);
        }

        private static void UpdateFontsIfNeeded()
        {
            TMP_FontAsset font = activeFont != null ? activeFont : LiberationSans;
            FontStyles style = activeFontStyle;
            if (appliedFont == font && appliedFontStyle == style)
                return;

            appliedFont = font;
            appliedFontStyle = style;
            ApplyPhoneFont(statusText, font, style);
            ApplyPhoneFont(descText, font, style);
        }

        private static void ApplyPhoneFont(TextMeshPro text, TMP_FontAsset font, FontStyles style)
        {
            if (text == null)
                return;

            text.SafeSetFont(font);
            text.SafeSetFontStyle(style);
        }

        private static void UpdatePhoneTextContent()
        {
            if (statusText != null)
            {
                string raw = statusMessage ?? "";
                string shown = WrapText(raw, 22, 3);
                if (lastShownStatus != shown)
                {
                    lastShownStatus = shown;
                    statusText.SafeSetText(shown);
                }
                bool visible = shown.Length > 0;
                if (statusText.gameObject.activeSelf != visible)
                    statusText.gameObject.SetActive(visible);
            }

            if (descText != null)
            {
                string author = currentVideo == null || string.IsNullOrEmpty(currentVideo.author) ? "" : "@" + currentVideo.author;
                string description = currentVideo?.desc ?? "";
                string raw = author.Length > 0 ? author + "\n" + description : description;
                string shown = WrapText(raw, 30, 4);
                if (lastShownDesc != shown)
                {
                    lastShownDesc = shown;
                    descText.SafeSetText(shown);
                }
                bool visible = shown.Length > 0;
                if (descText.gameObject.activeSelf != visible)
                    descText.gameObject.SetActive(visible);
            }
        }

        private static string WrapText(string input, int width, int maxLines)
        {
            if (string.IsNullOrWhiteSpace(input) || width < 4 || maxLines < 1)
                return "";

            string normalized = input.Replace("\r", "").Replace('\n', ' ').Trim();
            while (normalized.Contains("  "))
                normalized = normalized.Replace("  ", " ");

            List<string> lines = new List<string>();
            int index = 0;
            while (index < normalized.Length && lines.Count < maxLines)
            {
                int remaining = normalized.Length - index;
                int take = Mathf.Min(width, remaining);
                if (take < remaining)
                {
                    int space = normalized.LastIndexOf(' ', index + take - 1, take);
                    if (space > index)
                        take = space - index;
                }

                string line = normalized.Substring(index, take).Trim();
                if (line.Length > 0)
                    lines.Add(line);
                index += take;
                while (index < normalized.Length && char.IsWhiteSpace(normalized[index]))
                    index++;
            }

            if (index < normalized.Length && lines.Count > 0)
            {
                string last = lines[lines.Count - 1];
                if (last.Length > width - 3)
                    last = last.Substring(0, Mathf.Max(0, width - 3)).TrimEnd();
                lines[lines.Count - 1] = last + "...";
            }

            return string.Join("\n", lines);
        }
    }
}
