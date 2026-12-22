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
        private const string ForYouUrl = "https://www.tiktok.com/foryou?lang=en&region=US&app_language=en";
        private const string EmbedTagBase = "https://www.tiktok.com/embed/tag/";
        private const string EmbedQuery = "?lang=en&region=US";

        private const int RenderWidth = 720;
        private const int RenderHeight = 1280;
        private const float ScreenWidthUnits = 0.09f;
        private const float ScreenHeightUnits = ScreenWidthUnits * RenderHeight / RenderWidth;
        private const int MaxCacheFiles = 60;
        private const long MaxCacheBytes = 350L * 1024L * 1024L;
        private const long MinVideoBytes = 1024L;

        private const float PhoneBodyThickness = 0.010f;
        private const float PhoneBezelSide = 0.006f;
        private const float PhoneBezelVertical = 0.009f;
        private const float PhoneCornerRadius = 0.011f;
        private const float PhoneCameraIslandSize = 0.034f;
        private const float PhoneCameraIslandThickness = 0.0024f;
        private const float PhoneCameraLensThickness = 0.0018f;
        private const float PhoneRearExtent = PhoneBodyThickness * 0.5f + PhoneCameraIslandThickness + PhoneCameraLensThickness;
        // Distance from the palm.01 bone origin to the grip surface, and the gap left between that surface and the rear-most point of the phone.
        private const float PhonePalmSurfaceOffset = 0.042f;
        private const float PhonePalmSurfaceGap = 0.002f;
        private const float PhonePalmYOffset = 0.048f;
        private const float TouchHorizontalPadding = 0.006f;
        private const float TouchVerticalPadding = 0.006f;
        private const float TouchFrontDepth = 0.035f;
        private const float TouchBackDepth = 0.010f;
        private const float SwipeDistanceFraction = 0.16f;
        private const float SwipeCooldown = 0.28f;

        private const float PhoneMass = 0.18f;
        private const float PhonePickupRadius = 0.2f;
        private const float PhoneMaxThrowSpeed = 6f;
        private const float PhoneMaxSpinSpeed = 20f;
        private const float PhoneGripCooldown = 0.2f;
        private const float ProgressBarWidth = ScreenWidthUnits * 0.82f;
        private const float ProgressBarHeight = 0.0016f;

        public const int DefaultHandIndex = 0;
        public const int DefaultVolumePercent = 70;
        public const bool DefaultAutoAdvance = true;
        public const int DefaultBrightnessPercent = 100;
        public const int DefaultScalePercent = 100;
        public const int DefaultFeedIndex = 0;

        public static readonly string[] HandNames = { "Right Hand", "Left Hand" };

        public static readonly string[] FeedNames =
        {
            "For You", "USA", "American", "foryoupage", "memes", "funny", "gorillatag", "cats", "satisfying"
        };

        // Every feed is built from US/English tags and filtered again after parsing so the phone
        // never serves random region-locked or non-English videos such as the Arabic #fyp page.
        private static readonly string[][] FeedTagGroups =
        {
            new[] { "usa_tiktok", "usa", "foryoupage", "memes" },
            new[] { "usa_tiktok", "usa", "america", "american" },
            new[] { "usafunny", "americanmemes", "usamemes", "americangottalent" },
            new[] { "foryoupage", "usa_tiktok" },
            new[] { "memes", "americanmemes", "usamemes" },
            new[] { "funny", "usafunny", "americanmemes" },
            new[] { "gorillatag" },
            new[] { "cats" },
            new[] { "satisfying" },
        };

        private static readonly Regex FrontityScriptRegex = new Regex(
            "<script[^>]*id\\s*=\\s*[\"']__FRONTITY_CONNECT_STATE__[\"'][^>]*>([\\s\\S]*?)</script>",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex UniversalScriptRegex = new Regex(
            "<script[^>]*id\\s*=\\s*\"__UNIVERSAL_DATA_FOR_REHYDRATION__\"[^>]*>([\\s\\S]*?)</script>",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex WordRegex = new Regex(@"[A-Za-z\u00C0-\u024F']+", RegexOptions.Compiled);

        private static readonly HashSet<string> NonEnglishStopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "el", "los", "las", "una", "unos", "unas", "del", "que", "por", "para", "con", "como", "pero",
            "más", "mas", "muy", "sus", "al", "lo", "les", "sin", "sobre", "entre", "cuando", "donde", "todo",
            "todos", "toda", "todas", "tiene", "tienes", "soy", "eres", "fue", "hay", "otra", "otro", "porque",
            "también", "tambien", "hasta", "desde", "quien", "quién", "cual", "cuál", "ganó", "gano",
            "favorito", "nuevo", "nueva", "mira", "jajaja", "jaja", "comedia",
            "não", "nao", "você", "voce", "uma", "com", "dos", "das", "seu", "sua", "ele", "ela", "foi",
            "são", "sao", "em", "da", "no", "na", "os", "as", "ao", "aos", "tambem", "isso", "isto", "esse",
            "essa", "este", "esta", "meu", "minha", "obrigado", "obrigada", "kkk", "kkkk",
            "des", "une", "pour", "avec", "dans", "est", "pas", "sur", "mais", "qui", "ce", "cette", "sont",
            "vous", "nous", "je", "tu", "il", "elle", "au", "aux", "du", "et", "en", "très", "tres", "bien",
            "tout", "tous", "faire", "peut", "avoir", "été", "ete",
            "der", "und", "ist", "nicht", "ich", "du", "er", "sie", "es", "wir", "ihr", "mit", "für", "fur",
            "auf", "ein", "eine", "einen", "dem", "den", "von", "zu", "sich", "auch", "aber", "wie", "was",
            "wenn", "noch", "nur", "oder", "habe", "sind", "wird", "werden",
            "gli", "della", "che", "è", "non", "sono", "come", "più", "piu", "questo", "questa", "quello",
            "quella", "molto", "anche", "nel", "nella", "alla", "dei", "delle"
        };

        private static readonly HashSet<string> EnglishStopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "you", "that", "this", "with", "for", "have", "what", "when", "your", "from", "they",
            "just", "like", "not", "are", "was", "but", "how", "why", "who", "get", "can", "all", "out", "his",
            "her", "she", "him", "one", "my", "of", "to", "in", "is", "it", "on", "at", "be", "we", "he", "do",
            "so", "if", "or", "as", "an", "by", "up", "us", "go", "me", "no", "yes", "omg", "lol", "bro", "then",
            "than", "them", "these", "those", "there", "their", "here", "where", "will", "would", "could",
            "should", "about", "into", "over", "after", "before", "because", "been", "being", "has", "had",
            "did", "does", "doing", "really", "very", "much", "many", "some", "any", "more", "most", "other",
            "only", "also", "even", "still", "back", "now", "new", "day", "time", "good", "best", "love",
            "life", "look", "see", "know", "think", "want", "need", "make", "made", "take", "give", "video",
            "watch", "follow", "comment", "share", "funny", "cat", "cats", "dog", "dogs", "baby", "guy", "girl",
            "man", "woman", "people", "world", "today", "never", "ever", "every", "everything", "something",
            "nothing", "thing", "things", "way", "well", "right", "left", "first", "last", "next", "going",
            "gonna", "wanna", "got", "let", "say", "said", "tell", "told", "ask", "asked", "try", "trying",
            "keep", "kept", "put", "putting", "come", "came", "coming", "went", "gone", "our", "ours", "mine",
            "yours", "hers", "theirs", "its", "die", "hat", "see", "saw", "seen", "did", "done", "don't",
            "can't", "won't", "didn't", "doesn't", "isn't", "aren't", "wasn't", "weren't", "that's", "what's",
            "let's", "you're", "we're", "they're", "i've", "you've", "we've", "they've", "i'll", "you'll",
            "he'll", "she'll", "we'll", "they'll", "i'd", "you'd", "he'd", "she'd", "we'd", "they'd", "there's",
            "here's", "who's", "how's", "when's", "where's", "why's"
        };

        private sealed class TikTokVideo
        {
            public string id;
            public string playUrl;
            public string desc;
            public string author;
            public string coverUrl;
            public string language;
            public string location;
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
        private static Material bodyMaterial;
        private static Material trimMaterial;
        private static Material lensMaterial;
        private static Material flashMaterial;
        private static Material overlayMaterial;
        private static Material accentMaterial;
        private static Mesh bodyMesh;
        private static Mesh cameraIslandMesh;
        private static VideoPlayer videoPlayer;
        private static AudioSource audioSource;
        private static TextMeshPro statusText;
        private static TextMeshPro descText;
        private static TextMeshPro feedText;
        private static Transform progressFill;
        private static TMP_FontAsset appliedFont;
        private static FontStyles appliedFontStyle;

        private static Rigidbody phoneRigidbody;
        private static Collider[] phoneColliders;
        private static PhysicsMaterial phonePhysicsMaterial;
        private static bool phoneDropped;
        private static bool gripDropEnabled = true;
        private static float lastDropTime = -100f;
        private static float lastPickupTime = -100f;
        private static Vector3 heldSamplePosition;
        private static Quaternion heldSampleRotation;
        private static float heldSampleTime;
        private static bool hasHeldSample;
        private static Vector3 heldSampleLinearVelocity;
        private static Vector3 heldSampleAngularVelocity;

        private static readonly Transform[] scrollFingers = new Transform[3];
        private static readonly Transform[] scrollFingerParents = new Transform[3];
        private static Transform touchFinger;
        private static Transform touchFingerParent;
        private static Vector3 touchStartLocal;
        private static Vector3 touchLastLocal;
        private static bool touchSwiped;
        private static float lastSwipeTime = -100f;

        private static string statusMessage = "";
        private static string lastShownStatus = null;
        private static string lastShownDesc = null;
        private static string lastShownFeed = null;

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
        private static bool lastLeftGrab;
        private static bool lastRightGrab;
        private static bool joystickLatched;

        public static bool IsActive => active;
        public static bool IsDropped => phoneDropped;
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
            phoneDropped = false;
            hasHeldSample = false;
            lastDropTime = -100f;
            lastPickupTime = -100f;
            lastShownStatus = null;
            lastShownDesc = null;
            lastShownFeed = null;
            appliedFont = null;
            appliedFontStyle = activeFontStyle;
            lastSwipeTime = -100f;
            ResetTouch();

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
            lastLeftGrab = Controllers.leftGrab;
            lastRightGrab = Controllers.rightGrab;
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
            lastShownFeed = null;
            feed.Clear();
            customVideos.Clear();
            lastRightPrimary = false;
            lastRightSecondary = false;
            lastLeftPrimary = false;
            lastLeftSecondary = false;
            lastLeftGrab = false;
            lastRightGrab = false;
            joystickLatched = false;
            phoneDropped = false;
            hasHeldSample = false;
            ResetTouch();
            DestroyScene();
        }

        public static void ApplyHand(int index)
        {
            useLeftHand = Mathf.Clamp(index, 0, HandNames.Length - 1) == 1;
            ResetTouch();
            if (active && !phoneDropped)
                UpdateTransform();
        }

        public static void SetGripDrop(bool enabled) =>
            gripDropEnabled = enabled;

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
            lastShownFeed = null;
            UpdatePhoneTextContent();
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

        public static void DropFromMenu()
        {
            if (!active)
            {
                Notifications.SendFormat("yellow", "PHONE", "Enable In-Game Phone first.");
                return;
            }

            if (phoneDropped)
            {
                Notifications.SendFormat("yellow", "PHONE", "The phone is already dropped.");
                return;
            }

            if (!DropPhoneInternal())
            {
                Notifications.SendFormat("red", "PHONE", "Could not drop the phone.");
                return;
            }

            Notifications.SendFormat("cyan", "PHONE", "Phone dropped. Press grip near it with either hand or use Pick Up Phone to pick it back up.");
        }

        public static void PickUpFromMenu()
        {
            if (!active)
            {
                Notifications.SendFormat("yellow", "PHONE", "Enable In-Game Phone first.");
                return;
            }

            if (!phoneDropped)
            {
                Notifications.SendFormat("yellow", "PHONE", "The phone is already in your hand.");
                return;
            }

            if (!PickUpPhoneInternal(useLeftHand, false))
            {
                Notifications.SendFormat("red", "PHONE", "Could not pick up the phone.");
                return;
            }

            lastLeftGrab = Controllers.leftGrab;
            lastRightGrab = Controllers.rightGrab;
            Notifications.SendFormat("green", "PHONE", "Phone picked up.");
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
            string placement = phoneDropped ? "dropped" : useLeftHand ? "held in left hand" : "held in right hand";
            string video = currentVideo == null ? "none" : string.IsNullOrEmpty(currentVideo.author) ? currentVideo.id : "@" + currentVideo.author;
            return $"{state}, {placement}, feed: {feed.Count} video(s), current: {video}";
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
            List<string> urls = new List<string>();
            int index = Mathf.Clamp(feedIndex, 0, FeedTagGroups.Length - 1);
            if (index == 0)
                urls.Add(ForYouUrl);

            foreach (string tag in FeedTagGroups[index])
            {
                if (string.IsNullOrEmpty(tag))
                    continue;

                string url = EmbedTagBase + Uri.EscapeDataString(tag) + EmbedQuery;
                if (!urls.Contains(url))
                    urls.Add(url);
            }

            if (urls.Count == 0)
                urls.Add(ForYouUrl);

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
                    request.SetRequestHeader("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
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

                    List<TikTokVideo> parsed = ParseTikTokHtml(request.downloadHandler.text);
                    List<TikTokVideo> eligible = new List<TikTokVideo>(parsed.Count);
                    foreach (TikTokVideo video in parsed)
                    {
                        if (IsAmericanEnglishVideo(video))
                            eligible.Add(video);
                    }

                    AddUniqueVideos(collected, seen, eligible);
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
                request.SetRequestHeader("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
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

            string language = obj["textLanguage"]?.ToString();
            if (string.IsNullOrEmpty(language) || language.Equals("un", StringComparison.OrdinalIgnoreCase))
                language = obj["videoLanguage"]?.ToString();
            if (string.IsNullOrEmpty(language) || language.Equals("un", StringComparison.OrdinalIgnoreCase))
                language = obj["titleLanguage"]?.ToString();
            string location = obj["locationCreated"]?.ToString();
            if (string.IsNullOrEmpty(location) && obj["author"] is JObject authorMeta)
                location = authorMeta["region"]?.ToString();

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
                language = language ?? "",
                location = location ?? "",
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

        private static bool IsLatinLetter(char c) =>
            (c >= 'A' && c <= 'Z')
            || (c >= 'a' && c <= 'z')
            || (c >= '\u00C0' && c <= '\u024F')
            || (c >= '\u1E00' && c <= '\u1EFF');

        private static bool IsAmericanEnglishVideo(TikTokVideo video)
        {
            if (video == null)
                return false;

            string language = (video.language ?? "").Trim().ToLowerInvariant();
            if (language.Length > 0 && language != "un" && !language.StartsWith("en", StringComparison.Ordinal))
                return false;

            string text = ((video.desc ?? "") + " " + (video.author ?? "")).Trim();
            if (text.Length == 0)
                return true;

            // Reject Arabic and every other non-Latin script outright so foreign-language videos
            // can never slip through with a few English hashtags attached.
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsLetter(c) && !IsLatinLetter(c))
                    return false;
            }

            if (text.IndexOf('\u00BF') >= 0 || text.IndexOf('\u00A1') >= 0)
                return false;

            int foreignScore = 0;
            int englishScore = 0;
            MatchCollection words = WordRegex.Matches(text);
            for (int i = 0; i < words.Count; i++)
            {
                string word = words[i].Value.ToLowerInvariant();
                if (NonEnglishStopWords.Contains(word))
                    foreignScore++;
                if (EnglishStopWords.Contains(word))
                    englishScore++;
            }

            return foreignScore < 2 || foreignScore <= englishScore;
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

            lastShownStatus = null;
            lastShownDesc = null;
            lastShownFeed = null;
            phoneDropped = false;
            hasHeldSample = false;

            renderTexture = new RenderTexture(RenderWidth, RenderHeight, 0)
            {
                name = "Vorx_PhoneTexture",
            };
            renderTexture.Create();

            sceneRoot = new GameObject("Vorx_InGamePhone");

            float bodyWidth = ScreenWidthUnits + PhoneBezelSide * 2f;
            float bodyHeight = ScreenHeightUnits + PhoneBezelVertical * 2f;
            float halfThickness = PhoneBodyThickness * 0.5f;
            float screenZ = -halfThickness - 0.0005f;

            Shader bodyShader = Vorx.Extensions.GameObj.FindShader("Universal Render Pipeline/Lit")
                ?? Vorx.Extensions.GameObj.FindShader("Universal Render Pipeline/Simple Lit")
                ?? Vorx.Extensions.GameObj.FindShader("Universal Render Pipeline/Unlit")
                ?? Vorx.Extensions.GameObj.FindShader("Unlit/Color")
                ?? Vorx.Extensions.GameObj.FindShader("Sprites/Default");
            bodyMaterial = CreatePhoneMaterial(bodyShader, new Color(0.055f, 0.058f, 0.07f, 1f), 0.35f, 0.55f);
            trimMaterial = CreatePhoneMaterial(bodyShader, new Color(0.16f, 0.17f, 0.2f, 1f), 0.65f, 0.7f);
            lensMaterial = CreatePhoneMaterial(bodyShader, new Color(0.01f, 0.014f, 0.024f, 1f), 0.2f, 0.9f);
            flashMaterial = CreatePhoneMaterial(bodyShader, new Color(0.62f, 0.59f, 0.5f, 1f), 0.1f, 0.4f);

            Shader overlayShader = Vorx.Extensions.GameObj.FindShader("Sprites/Default")
                ?? Vorx.Extensions.GameObj.FindShader("Unlit/Transparent")
                ?? bodyShader;
            overlayMaterial = CreateOverlayMaterial(overlayShader, new Color(0f, 0f, 0f, 0.45f));
            accentMaterial = CreateOverlayMaterial(overlayShader, new Color(1f, 0.22f, 0.42f, 0.95f));

            bodyMesh = CreateRoundedBoxMesh("Vorx_PhoneBodyMesh", bodyWidth, bodyHeight, PhoneBodyThickness, PhoneCornerRadius, 6);
            CreateMeshPart("Body", bodyMesh, bodyMaterial, Vector3.zero, Quaternion.identity, Vector3.one);

            CreateBoxPart("Earpiece", new Vector3(0f, bodyHeight * 0.5f - 0.0045f, screenZ - 0.0002f),
                new Vector3(0.014f, 0.0014f, 0.0006f), Quaternion.identity, lensMaterial);
            CreateCylinderPart("FrontCamera", new Vector3(0.026f, bodyHeight * 0.5f - 0.0045f, screenZ - 0.0001f),
                0.0026f, 0.0006f, lensMaterial);

            CreateBoxPart("PowerButton", new Vector3(bodyWidth * 0.5f + 0.0006f, 0.018f, 0f),
                new Vector3(0.0018f, 0.028f, 0.0045f), Quaternion.identity, trimMaterial);
            CreateBoxPart("VolumeUp", new Vector3(-bodyWidth * 0.5f - 0.0006f, 0.034f, 0f),
                new Vector3(0.0018f, 0.015f, 0.0045f), Quaternion.identity, trimMaterial);
            CreateBoxPart("VolumeDown", new Vector3(-bodyWidth * 0.5f - 0.0006f, 0.014f, 0f),
                new Vector3(0.0018f, 0.015f, 0.0045f), Quaternion.identity, trimMaterial);
            CreateBoxPart("BottomPort", new Vector3(0f, -bodyHeight * 0.5f - 0.0002f, 0f),
                new Vector3(0.008f, 0.0010f, 0.0030f), Quaternion.identity, lensMaterial);

            float islandX = -bodyWidth * 0.5f + 0.006f + PhoneCameraIslandSize * 0.5f;
            float islandY = bodyHeight * 0.5f - 0.006f - PhoneCameraIslandSize * 0.5f;
            float islandZ = halfThickness + PhoneCameraIslandThickness * 0.5f;
            cameraIslandMesh = CreateRoundedBoxMesh("Vorx_PhoneCameraIslandMesh", PhoneCameraIslandSize, PhoneCameraIslandSize,
                PhoneCameraIslandThickness, PhoneCameraIslandSize * 0.24f, 4);
            CreateMeshPart("CameraIsland", cameraIslandMesh, bodyMaterial, new Vector3(islandX, islandY, islandZ),
                Quaternion.identity, Vector3.one);

            float lensZ = islandZ + PhoneCameraIslandThickness * 0.5f + PhoneCameraLensThickness * 0.5f;
            CreateCylinderPart("CameraLens1", new Vector3(islandX - 0.0068f, islandY + 0.0068f, lensZ),
                0.0125f, PhoneCameraLensThickness, lensMaterial);
            CreateCylinderPart("CameraLens2", new Vector3(islandX + 0.0068f, islandY - 0.0068f, lensZ),
                0.0125f, PhoneCameraLensThickness, lensMaterial);
            CreateCylinderPart("CameraFlash", new Vector3(islandX + 0.0105f, islandY + 0.0105f, lensZ + 0.0001f),
                0.0052f, 0.0010f, flashMaterial);

            screenGo = new GameObject("Screen");
            screenGo.transform.SetParent(sceneRoot.transform, false);
            screenGo.transform.localPosition = new Vector3(0f, 0f, screenZ);
            screenGo.transform.localScale = new Vector3(ScreenWidthUnits, ScreenHeightUnits, 1f);
            MeshFilter screenFilter = screenGo.AddComponent<MeshFilter>();
            screenFilter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            MeshRenderer screenRenderer = screenGo.AddComponent<MeshRenderer>();

            Shader screenShader = Vorx.Extensions.GameObj.FindShader("Universal Render Pipeline/Unlit")
                ?? Vorx.Extensions.GameObj.FindShader("Unlit/Texture")
                ?? Vorx.Extensions.GameObj.FindShader("Sprites/Default");
            screenMaterial = new Material(screenShader);
            screenMaterial.mainTexture = renderTexture;
            if (screenMaterial.HasProperty("_BaseMap"))
                screenMaterial.SetTexture("_BaseMap", renderTexture);
            screenRenderer.sharedMaterial = screenMaterial;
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

            float textZ = screenZ - 0.0006f;
            statusText = CreatePhoneText("Status", ScreenWidthUnits * 0.093f,
                new Vector3(0f, ScreenHeightUnits * 0.04f, textZ), TextAlignmentOptions.Center);
            descText = CreatePhoneText("Description", ScreenWidthUnits * 0.061f,
                new Vector3(0f, -ScreenHeightUnits * 0.262f, textZ), TextAlignmentOptions.Top);
            feedText = CreatePhoneText("Feed", ScreenWidthUnits * 0.052f,
                new Vector3(-ScreenWidthUnits * 0.5f + 0.007f, ScreenHeightUnits * 0.5f - 0.0115f, textZ),
                TextAlignmentOptions.TopLeft);
            feedText.color = new Color(0.55f, 0.96f, 1f, 0.98f);

            float progressY = -ScreenHeightUnits * 0.5f + 0.0075f;
            float progressZ = screenZ - 0.0008f;
            CreateBoxPart("ProgressTrack", new Vector3(0f, progressY, progressZ),
                new Vector3(ProgressBarWidth, ProgressBarHeight, 0.0004f), Quaternion.identity, overlayMaterial);
            GameObject progressFillGo = CreateBoxPart("ProgressFill",
                new Vector3(-ProgressBarWidth * 0.5f, progressY, progressZ - 0.0002f),
                new Vector3(ProgressBarWidth, ProgressBarHeight * 0.85f, 0.0004f), Quaternion.identity, accentMaterial);
            progressFill = progressFillGo.transform;
            progressFillGo.SetActive(false);

            SetupPhonePhysics(bodyWidth, bodyHeight, islandX, islandY);
        }

        private static Material CreateOverlayMaterial(Shader shader, Color color)
        {
            Material material = new Material(shader);
            SetMaterialColor(material, color);
            material.renderQueue = 3000;
            return material;
        }

        private static void SetupPhonePhysics(float bodyWidth, float bodyHeight, float islandX, float islandY)
        {
            phoneDropped = false;
            hasHeldSample = false;

            GameObject collisionRoot = new GameObject("Collision");
            collisionRoot.transform.SetParent(sceneRoot.transform, false);
            collisionRoot.layer = References.PhysicsLayer;

            phonePhysicsMaterial = new PhysicsMaterial("VorxPhonePhysics")
            {
                dynamicFriction = 0.55f,
                staticFriction = 0.65f,
                bounciness = 0.22f,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Average,
            };

            BoxCollider bodyCollider = collisionRoot.AddComponent<BoxCollider>();
            bodyCollider.center = Vector3.zero;
            bodyCollider.size = new Vector3(bodyWidth, bodyHeight, PhoneBodyThickness);
            bodyCollider.sharedMaterial = phonePhysicsMaterial;
            bodyCollider.enabled = false;

            float halfThickness = PhoneBodyThickness * 0.5f;
            BoxCollider cameraCollider = collisionRoot.AddComponent<BoxCollider>();
            cameraCollider.center = new Vector3(islandX, islandY, (halfThickness + PhoneRearExtent) * 0.5f);
            cameraCollider.size = new Vector3(PhoneCameraIslandSize, PhoneCameraIslandSize, PhoneRearExtent - halfThickness);
            cameraCollider.sharedMaterial = phonePhysicsMaterial;
            cameraCollider.enabled = false;

            phoneColliders = new Collider[] { bodyCollider, cameraCollider };
            SetPhoneCollidersEnabled(false);

            phoneRigidbody = sceneRoot.AddComponent<Rigidbody>();
            phoneRigidbody.mass = PhoneMass;
            phoneRigidbody.useGravity = true;
            phoneRigidbody.isKinematic = true;
            phoneRigidbody.detectCollisions = false;
            phoneRigidbody.interpolation = RigidbodyInterpolation.None;
            phoneRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            phoneRigidbody.linearDamping = 0.35f;
            phoneRigidbody.angularDamping = 0.65f;
            phoneRigidbody.maxAngularVelocity = PhoneMaxSpinSpeed;
        }

        private static void SetPhoneCollidersEnabled(bool enabled)
        {
            if (phoneColliders == null)
                return;

            for (int i = 0; i < phoneColliders.Length; i++)
            {
                Collider collider = phoneColliders[i];
                if (collider != null)
                    collider.enabled = enabled;
            }
        }

        private static Material CreatePhoneMaterial(Shader shader, Color color, float metallic, float smoothness)
        {
            Material material = new Material(shader);
            SetMaterialColor(material, color);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", smoothness);
            return material;
        }

        private static GameObject CreateMeshPart(string name, Mesh mesh, Material material, Vector3 localPosition,
            Quaternion localRotation, Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(sceneRoot.transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return go;
        }

        private static GameObject CreateBoxPart(string name, Vector3 localPosition, Vector3 localScale,
            Quaternion localRotation, Material material)
        {
            return CreateMeshPart(name, Resources.GetBuiltinResource<Mesh>("Cube.fbx"), material,
                localPosition, localRotation, localScale);
        }

        private static GameObject CreateCylinderPart(string name, Vector3 localPosition, float diameter, float thickness,
            Material material)
        {
            return CreateMeshPart(name, Resources.GetBuiltinResource<Mesh>("Cylinder.fbx"), material,
                localPosition, Quaternion.Euler(90f, 0f, 0f), new Vector3(diameter, thickness * 0.5f, diameter));
        }

        private static Mesh CreateRoundedBoxMesh(string name, float width, float height, float depth,
            float radius, int cornerSegments)
        {
            float halfWidth = width * 0.5f;
            float halfHeight = height * 0.5f;
            float halfDepth = depth * 0.5f;
            radius = Mathf.Clamp(radius, 0.0001f, Mathf.Min(halfWidth, halfHeight) - 0.0001f);
            cornerSegments = Mathf.Max(2, cornerSegments);

            List<Vector2> outline = new List<Vector2>();
            List<Vector2> outlineNormals = new List<Vector2>();
            Vector2[] centers =
            {
                new Vector2(halfWidth - radius, -halfHeight + radius),
                new Vector2(halfWidth - radius, halfHeight - radius),
                new Vector2(-halfWidth + radius, halfHeight - radius),
                new Vector2(-halfWidth + radius, -halfHeight + radius),
            };
            float[] startAngles = { -90f, 0f, 90f, 180f };
            for (int corner = 0; corner < 4; corner++)
            {
                for (int segment = 0; segment <= cornerSegments; segment++)
                {
                    float angle = (startAngles[corner] + 90f * segment / cornerSegments) * Mathf.Deg2Rad;
                    Vector2 normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    outline.Add(centers[corner] + normal * radius);
                    outlineNormals.Add(normal);
                }
            }

            int count = outline.Count;
            List<Vector3> vertices = new List<Vector3>(4 * count + count * 2);
            List<Vector3> normals = new List<Vector3>(4 * count + count * 2);
            List<Vector2> uvs = new List<Vector2>(4 * count + count * 2);
            List<int> triangles = new List<int>();

            // Front face (local -Z).
            int frontCenter = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, -halfDepth));
            normals.Add(Vector3.back);
            uvs.Add(new Vector2(0.5f, 0.5f));
            int frontRimStart = vertices.Count;
            for (int i = 0; i < count; i++)
            {
                vertices.Add(new Vector3(outline[i].x, outline[i].y, -halfDepth));
                normals.Add(Vector3.back);
                uvs.Add(new Vector2(outline[i].x / width + 0.5f, outline[i].y / height + 0.5f));
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                triangles.Add(frontCenter);
                triangles.Add(frontRimStart + next);
                triangles.Add(frontRimStart + i);
            }

            // Back face (local +Z).
            int backCenter = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, halfDepth));
            normals.Add(Vector3.forward);
            uvs.Add(new Vector2(0.5f, 0.5f));
            int backRimStart = vertices.Count;
            for (int i = 0; i < count; i++)
            {
                vertices.Add(new Vector3(outline[i].x, outline[i].y, halfDepth));
                normals.Add(Vector3.forward);
                uvs.Add(new Vector2(outline[i].x / width + 0.5f, outline[i].y / height + 0.5f));
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                triangles.Add(backCenter);
                triangles.Add(backRimStart + i);
                triangles.Add(backRimStart + next);
            }

            // Rounded side wall.
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                int baseIndex = vertices.Count;
                Vector2 normalA = outlineNormals[i];
                Vector2 normalB = outlineNormals[next];

                vertices.Add(new Vector3(outline[i].x, outline[i].y, -halfDepth));
                vertices.Add(new Vector3(outline[next].x, outline[next].y, -halfDepth));
                vertices.Add(new Vector3(outline[next].x, outline[next].y, halfDepth));
                vertices.Add(new Vector3(outline[i].x, outline[i].y, halfDepth));
                normals.Add(new Vector3(normalA.x, normalA.y, 0f));
                normals.Add(new Vector3(normalB.x, normalB.y, 0f));
                normals.Add(new Vector3(normalB.x, normalB.y, 0f));
                normals.Add(new Vector3(normalA.x, normalA.y, 0f));
                uvs.Add(new Vector2((float)i / count, 0f));
                uvs.Add(new Vector2((float)(i + 1) / count, 0f));
                uvs.Add(new Vector2((float)(i + 1) / count, 1f));
                uvs.Add(new Vector2((float)i / count, 1f));

                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 1);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex + 3);
            }

            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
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
                sceneRoot.transform.SetParent(null, false);
                Object.Destroy(sceneRoot);
            }

            ResetTouch();
            if (sceneRoot != null)
            {
                try { sceneRoot.transform.SetParent(null, true); }
                catch (Exception exception) { Logs.Debug(exception); }
            }
            sceneRoot = null;
            screenGo = null;
            videoPlayer = null;
            audioSource = null;
            statusText = null;
            descText = null;
            feedText = null;
            progressFill = null;
            lastShownFeed = null;
            appliedFont = null;

            phoneDropped = false;
            hasHeldSample = false;
            phoneRigidbody = null;
            phoneColliders = null;
            DestroyPhoneAsset(phonePhysicsMaterial);
            phonePhysicsMaterial = null;

            if (screenMaterial != null)
            {
                Object.Destroy(screenMaterial);
                screenMaterial = null;
            }

            DestroyPhoneAsset(bodyMaterial);
            bodyMaterial = null;
            DestroyPhoneAsset(trimMaterial);
            trimMaterial = null;
            DestroyPhoneAsset(lensMaterial);
            lensMaterial = null;
            DestroyPhoneAsset(flashMaterial);
            flashMaterial = null;
            DestroyPhoneAsset(overlayMaterial);
            overlayMaterial = null;
            DestroyPhoneAsset(accentMaterial);
            accentMaterial = null;
            DestroyPhoneAsset(bodyMesh);
            bodyMesh = null;
            DestroyPhoneAsset(cameraIslandMesh);
            cameraIslandMesh = null;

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

        private static void DestroyPhoneAsset(Object asset)
        {
            if (asset == null)
                return;

            try { Object.Destroy(asset); }
            catch (Exception exception) { Logs.Debug(exception); }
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

            if (sceneRoot == null)
            {
                try
                {
                    DestroyScene();
                    SetupScene();

                    if (feed.Count > 0)
                        PlayVideoAt(Mathf.Clamp(currentIndex, 0, feed.Count - 1));
                    else if (!loadingFeed)
                        StartFeedScrape();
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                    return;
                }
            }

            if (phoneDropped)
            {
                UpdateDroppedPhone();
            }
            else
            {
                UpdateTransform();
                UpdateHeldSample();
            }

            UpdateFontsIfNeeded();
            UpdateProgressBar();

            if (pendingAutoSkipTime > 0f && Time.unscaledTime >= pendingAutoSkipTime)
            {
                pendingAutoSkipTime = -1f;
                Next();
            }

            bool rightPrimary = Controllers.rightPrimary;
            bool rightSecondary = Controllers.rightSecondary;
            bool leftPrimary = Controllers.leftPrimary;
            bool leftSecondary = Controllers.leftSecondary;
            bool leftGrab = Controllers.leftGrab;
            bool rightGrab = Controllers.rightGrab;
            Vector2 rightStick = Controllers.rightJoystick;

            bool canControl = Vorx.Frontend.Settings.menu == null && !Vorx.Frontend.Keyboard.inTextInput;
            if (!canControl)
            {
                lastRightPrimary = rightPrimary;
                lastRightSecondary = rightSecondary;
                lastLeftPrimary = leftPrimary;
                lastLeftSecondary = leftSecondary;
                lastLeftGrab = leftGrab;
                lastRightGrab = rightGrab;
                joystickLatched = Mathf.Abs(rightStick.y) > 0.3f;
                ResetTouch();
                return;
            }

            if (!phoneDropped)
            {
                UpdateFingerScrolling();

                bool heldGrip = useLeftHand ? leftGrab : rightGrab;
                bool heldGripPreviously = useLeftHand ? lastLeftGrab : lastRightGrab;
                if (gripDropEnabled
                    && heldGrip
                    && !heldGripPreviously
                    && Time.unscaledTime - lastPickupTime >= PhoneGripCooldown)
                {
                    DropPhoneInternal();
                    TryGripHaptic(useLeftHand, 0.45f);
                }
            }
            else
            {
                TryPickupFromGrips(leftGrab, rightGrab);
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
            lastLeftGrab = leftGrab;
            lastRightGrab = rightGrab;
        }

        private static bool DropPhoneInternal()
        {
            if (sceneRoot == null || phoneRigidbody == null)
                return false;

            bool left = useLeftHand;
            Vector3 linearVelocity = GetHandLinearVelocity(left, heldSampleLinearVelocity);
            Vector3 angularVelocity = GetHandAngularVelocity(left, heldSampleAngularVelocity);

            Vector3 worldPosition = sceneRoot.transform.position;
            Quaternion worldRotation = sceneRoot.transform.rotation;
            Vector3 worldScale = sceneRoot.transform.lossyScale;

            sceneRoot.transform.SetParent(null, true);
            sceneRoot.transform.position = worldPosition;
            sceneRoot.transform.rotation = worldRotation;
            sceneRoot.transform.localScale = worldScale;
            if (!sceneRoot.activeSelf)
                sceneRoot.SetActive(true);

            phoneDropped = true;
            hasHeldSample = false;
            lastDropTime = Time.unscaledTime;
            ResetTouch();

            SetPhoneCollidersEnabled(true);
            phoneRigidbody.isKinematic = false;
            phoneRigidbody.useGravity = true;
            phoneRigidbody.detectCollisions = true;
            phoneRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            phoneRigidbody.linearVelocity = linearVelocity;
            phoneRigidbody.angularVelocity = angularVelocity;
            phoneRigidbody.WakeUp();

            lastShownFeed = null;
            UpdatePhoneTextContent();
            return true;
        }

        private static bool PickUpPhoneInternal(bool left, bool silent)
        {
            if (sceneRoot == null)
                return false;

            phoneDropped = false;
            hasHeldSample = false;
            lastPickupTime = Time.unscaledTime;
            ResetTouch();

            if (phoneRigidbody != null)
            {
                phoneRigidbody.linearVelocity = Vector3.zero;
                phoneRigidbody.angularVelocity = Vector3.zero;
                phoneRigidbody.isKinematic = true;
                phoneRigidbody.detectCollisions = false;
                phoneRigidbody.interpolation = RigidbodyInterpolation.None;
            }
            SetPhoneCollidersEnabled(false);

            if (useLeftHand != left)
            {
                Module handSetting = Manager.GetIndex("Phone Hand");
                if (handSetting != null)
                {
                    string target = HandNames[Mathf.Clamp(left ? 1 : 0, 0, HandNames.Length - 1)];
                    handSetting.value = target;
                    try { handSetting.onValueChanged?.Invoke(); }
                    catch (Exception exception) { Logs.Debug(exception); }
                    if (!handSetting.excludeFromSave)
                        Preferences.SaveButton(handSetting);
                }
                useLeftHand = left;
            }

            Transform anchor = GetPhoneAnchor(References.LocalRig, useLeftHand);
            if (anchor != null)
            {
                sceneRoot.transform.SetParent(anchor, false);
                UpdateTransform();
            }

            lastShownFeed = null;
            if (!silent)
                UpdatePhoneTextContent();
            return true;
        }

        private static void UpdateDroppedPhone()
        {
            if (sceneRoot == null)
                return;

            Vector3 position = sceneRoot.transform.position;
            if (!IsFinite(position) || position.y < -40f)
            {
                RecoverDroppedPhone();
                return;
            }

            Transform reference = References.MainCamera != null ? References.MainCamera.transform : References.LocalRig != null ? References.LocalRig.transform : null;
            if (reference != null && Vector3.Distance(position, reference.position) > 160f)
                RecoverDroppedPhone();
        }

        private static void RecoverDroppedPhone()
        {
            if (!PickUpPhoneInternal(useLeftHand, false))
                return;

            lastLeftGrab = Controllers.leftGrab;
            lastRightGrab = Controllers.rightGrab;
            Notifications.SendFormat("cyan", "PHONE", "Phone recovered.");
        }

        private static void TryPickupFromGrips(bool leftGrab, bool rightGrab)
        {
            if (Time.unscaledTime - lastDropTime < PhoneGripCooldown)
                return;

            bool leftPressed = leftGrab && !lastLeftGrab;
            bool rightPressed = rightGrab && !lastRightGrab;
            if (!leftPressed && !rightPressed)
                return;

            Vector3 phonePosition = sceneRoot != null ? sceneRoot.transform.position : Vector3.zero;
            bool pickupLeft = leftPressed && IsHandNearPhone(true, phonePosition);
            bool pickupRight = rightPressed && IsHandNearPhone(false, phonePosition);
            if (!pickupLeft && !pickupRight)
                return;

            bool left = pickupLeft;
            if (!PickUpPhoneInternal(left, false))
                return;

            lastLeftGrab = leftGrab;
            lastRightGrab = rightGrab;
            TryGripHaptic(left, 0.55f);
            Notifications.SendFormat("green", "PHONE", "Phone picked up.");
        }

        private static bool IsHandNearPhone(bool left, Vector3 phonePosition)
        {
            Transform anchor = GetPhoneAnchor(References.LocalRig, left);
            if (anchor != null && Vector3.Distance(anchor.position, phonePosition) <= PhonePickupRadius)
                return true;

            Transform hand = left ? References.LeftHand : References.RightHand;
            return hand != null && Vector3.Distance(hand.position, phonePosition) <= PhonePickupRadius;
        }

        private static void UpdateHeldSample()
        {
            if (sceneRoot == null || phoneDropped)
                return;

            float now = Time.unscaledTime;
            Vector3 position = sceneRoot.transform.position;
            Quaternion rotation = sceneRoot.transform.rotation;
            if (!hasHeldSample)
            {
                hasHeldSample = true;
                heldSamplePosition = position;
                heldSampleRotation = rotation;
                heldSampleTime = now;
                heldSampleLinearVelocity = Vector3.zero;
                heldSampleAngularVelocity = Vector3.zero;
                return;
            }

            float dt = now - heldSampleTime;
            if (dt < 0.0005f)
                return;

            if (dt > 0.12f)
            {
                // Ignore hitches or teleports so stale motion is not thrown into the physics step.
                heldSamplePosition = position;
                heldSampleRotation = rotation;
                heldSampleTime = now;
                heldSampleLinearVelocity = Vector3.zero;
                heldSampleAngularVelocity = Vector3.zero;
                return;
            }

            Vector3 linear = (position - heldSamplePosition) / dt;
            if (IsFinite(linear))
                heldSampleLinearVelocity = Vector3.Lerp(heldSampleLinearVelocity, Vector3.ClampMagnitude(linear, PhoneMaxThrowSpeed), 0.55f);

            float angle = Quaternion.Angle(heldSampleRotation, rotation);
            if (angle > 0.01f)
            {
                Quaternion delta = rotation * Quaternion.Inverse(heldSampleRotation);
                delta.ToAngleAxis(out float axisAngle, out Vector3 axis);
                if (axisAngle > 180f)
                    axisAngle -= 360f;
                Vector3 angular = axis * (axisAngle * Mathf.Deg2Rad / dt);
                if (IsFinite(angular))
                    heldSampleAngularVelocity = Vector3.Lerp(heldSampleAngularVelocity, Vector3.ClampMagnitude(angular, PhoneMaxSpinSpeed), 0.55f);
            }

            heldSamplePosition = position;
            heldSampleRotation = rotation;
            heldSampleTime = now;
        }

        private static Vector3 GetHandLinearVelocity(bool left, Vector3 fallback)
        {
            Vector3 result = fallback;
            try
            {
                var player = References.Player;
                if (player != null)
                {
                    var hand = left ? player.LeftHand : player.RightHand;
                    if (hand.velocityTracker != null)
                    {
                        Vector3 tracked = hand.velocityTracker.GetAverageVelocity(true, 0f);
                        if (IsFinite(tracked) && tracked.sqrMagnitude > 0.01f)
                            result = tracked;
                    }
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }

            if (!IsFinite(result))
                result = Vector3.zero;
            return Vector3.ClampMagnitude(result, PhoneMaxThrowSpeed);
        }

        private static Vector3 GetHandAngularVelocity(bool left, Vector3 fallback)
        {
            Vector3 result = fallback;
            try
            {
                Transform handTransform = left ? References.LeftHand : References.RightHand;
                if (handTransform != null)
                {
                    GorillaVelocityEstimator estimator = handTransform.GetComponentInParent<GorillaVelocityEstimator>();
                    if (estimator == null)
                        estimator = handTransform.GetComponentInChildren<GorillaVelocityEstimator>();

                    if (estimator != null)
                    {
                        Vector3 tracked = estimator.angularVelocity;
                        if (IsFinite(tracked) && tracked.sqrMagnitude > 0.01f)
                            result = tracked;
                    }
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }

            if (!IsFinite(result))
                result = Vector3.zero;
            return Vector3.ClampMagnitude(result, PhoneMaxSpinSpeed);
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z)
                && !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);
        }

        private static void TryGripHaptic(bool leftHand, float strength)
        {
            try
            {
                if (References.Tagger != null)
                    References.Tagger.StartVibration(leftHand, References.Tagger.tagHapticStrength * strength, 0.05f);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static Transform FindPalmTransform(Transform source, bool leftHand)
        {
            if (source == null)
                return null;

            string palmName = leftHand ? "palm.01.L" : "palm.01.R";
            if (source.name.StartsWith("palm.", StringComparison.OrdinalIgnoreCase))
                return source;

            Transform palm = source.Find(palmName);
            if (palm != null)
                return palm;

            for (int i = 0; i < source.childCount; i++)
            {
                Transform child = source.GetChild(i);
                if (child != null && child.name.Equals(palmName, StringComparison.OrdinalIgnoreCase))
                    return child;
            }

            for (int i = 0; i < source.childCount; i++)
            {
                Transform child = source.GetChild(i);
                if (child != null && child.name.StartsWith("palm.", StringComparison.OrdinalIgnoreCase))
                    return child;
            }

            // Dock anchors such as TransferrableItemLeftHand/RightHand are parented under palm.01.
            Transform parent = source.parent;
            for (int depth = 0; depth < 4 && parent != null; depth++)
            {
                if (parent.name.StartsWith("palm.", StringComparison.OrdinalIgnoreCase))
                    return parent;
                parent = parent.parent;
            }

            return null;
        }

        private static Transform GetPhoneAnchor(VRRig rig) =>
            GetPhoneAnchor(rig, useLeftHand);

        private static Transform GetPhoneAnchor(VRRig rig, bool left)
        {
            if (rig == null)
                return null;

            Transform hand = left ? rig.leftHandTransform : rig.rightHandTransform;
            if (hand == null)
                hand = rig.transform.Find(left ? "rig/hand.L" : "rig/hand.R");

            Transform palm = FindPalmTransform(hand, left);
            if (palm != null)
                return palm;

            palm = rig.transform.Find(left ? "rig/hand.L/palm.01.L" : "rig/hand.R/palm.01.R");
            if (palm != null)
                return palm;

            BodyDockPositions dock = rig.myBodyDockPositions;
            if (dock == null)
                dock = rig.GetComponent<BodyDockPositions>();
            if (dock != null)
            {
                Transform dockAnchor = left ? dock.leftHandTransform : dock.rightHandTransform;
                if (dockAnchor != null)
                {
                    palm = FindPalmTransform(dockAnchor, left);
                    if (palm != null)
                        return palm;
                    if (hand == null)
                        hand = dockAnchor;
                }
            }

            return hand;
        }

        private static void UpdateTransform()
        {
            if (sceneRoot == null || phoneDropped)
                return;

            Camera camera = References.MainCamera;
            Transform anchor = GetPhoneAnchor(References.LocalRig);
            if (camera == null || anchor == null)
            {
                ResetTouch();
                if (sceneRoot.activeSelf)
                    sceneRoot.SetActive(false);
                return;
            }

            if (!sceneRoot.activeSelf)
                sceneRoot.SetActive(true);

            if (sceneRoot.transform.parent != anchor)
            {
                sceneRoot.transform.SetParent(anchor, false);
                hasHeldSample = false;
                ResetTouch();
            }

            Vector3 parentScale = anchor.lossyScale;
            Vector3 scale = new Vector3(phoneScale, phoneScale, phoneScale);
            if (parentScale.x < 0f) scale.x = -scale.x;
            if (parentScale.y < 0f) scale.y = -scale.y;
            if (parentScale.z < 0f) scale.z = -scale.z;
            sceneRoot.transform.localScale = scale;

            // Fingers point along palm-local +Y on both hands, so the phone's top (+Y) stays on +Y.
            // The screen faces phone-local -Z:
            //   left palm.01 grip surface faces +Z (Ry 180 maps -Z to +Z);
            //   right palm.01 grip surface faces -X (Ry 90 maps -Z to -X).
            float rearDistance = PhonePalmSurfaceOffset + PhonePalmSurfaceGap + PhoneRearExtent * phoneScale;
            if (useLeftHand)
            {
                sceneRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                sceneRoot.transform.localPosition = new Vector3(0f, PhonePalmYOffset, rearDistance);
            }
            else
            {
                sceneRoot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                sceneRoot.transform.localPosition = new Vector3(-rearDistance, PhonePalmYOffset, 0f);
            }
        }

        private static void ResetTouch()
        {
            touchFinger = null;
            touchFingerParent = null;
            touchStartLocal = Vector3.zero;
            touchLastLocal = Vector3.zero;
            touchSwiped = false;
        }

        private static Transform FindFingerEnd(Transform bone, int depth)
        {
            if (bone == null || depth > 3)
                return null;

            Transform nextBone = null;
            for (int i = 0; i < bone.childCount; i++)
            {
                Transform child = bone.GetChild(i);
                if (child == null)
                    continue;

                string childName = child.name;
                if (childName.EndsWith("_end", StringComparison.OrdinalIgnoreCase))
                    return child;
                if (childName.EndsWith("_nhd", StringComparison.OrdinalIgnoreCase)
                    || childName.EndsWith("_skl", StringComparison.OrdinalIgnoreCase)
                    || childName.EndsWith("_new", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (nextBone == null)
                    nextBone = child;
            }

            return FindFingerEnd(nextBone, depth + 1);
        }

        private static Vector3 GetFingerTip(Transform finger, Transform parent)
        {
            if (finger == null)
                return Vector3.zero;

            // Print fingers have _nhd/_skl/_new helper children before the real tip/end bone,
            // so walk to the named end transform instead of blindly taking child 0.
            Transform tip = FindFingerEnd(finger, 0);
            if (tip != null)
                return tip.position;

            Vector3 direction = parent != null ? finger.position - parent.position : finger.forward;
            float length = direction.magnitude;
            if (length < 0.0001f)
                return finger.position;

            return finger.position + direction;
        }

        private static bool TryGetTouchLocal(Transform finger, Transform parent, out Vector3 local)
        {
            local = Vector3.zero;
            if (finger == null || sceneRoot == null)
                return false;

            local = sceneRoot.transform.InverseTransformPoint(GetFingerTip(finger, parent));
            float halfWidth = ScreenWidthUnits * 0.5f + TouchHorizontalPadding;
            float halfHeight = ScreenHeightUnits * 0.5f + TouchVerticalPadding;
            if (Mathf.Abs(local.x) > halfWidth || Mathf.Abs(local.y) > halfHeight)
                return false;

            return local.z <= TouchBackDepth && local.z >= -TouchFrontDepth;
        }

        private static Transform FindTouchingFinger(out Vector3 local, out Transform parent)
        {
            local = Vector3.zero;
            parent = null;
            VRRig rig = References.LocalRig;
            if (rig == null || sceneRoot == null)
                return null;

            if (useLeftHand)
            {
                scrollFingers[0] = rig.rightIndex?.fingerBone3;
                scrollFingerParents[0] = rig.rightIndex?.fingerBone2;
                scrollFingers[1] = rig.rightMiddle?.fingerBone3;
                scrollFingerParents[1] = rig.rightMiddle?.fingerBone2;
                scrollFingers[2] = rig.rightThumb?.fingerBone2;
                scrollFingerParents[2] = rig.rightThumb?.fingerBone1;
            }
            else
            {
                scrollFingers[0] = rig.leftIndex?.fingerBone3;
                scrollFingerParents[0] = rig.leftIndex?.fingerBone2;
                scrollFingers[1] = rig.leftMiddle?.fingerBone3;
                scrollFingerParents[1] = rig.leftMiddle?.fingerBone2;
                scrollFingers[2] = rig.leftThumb?.fingerBone2;
                scrollFingerParents[2] = rig.leftThumb?.fingerBone1;
            }

            for (int i = 0; i < scrollFingers.Length; i++)
            {
                Transform finger = scrollFingers[i];
                if (TryGetTouchLocal(finger, scrollFingerParents[i], out local))
                {
                    parent = scrollFingerParents[i];
                    return finger;
                }
            }

            return null;
        }

        private static void UpdateFingerScrolling()
        {
            if (sceneRoot == null || !sceneRoot.activeInHierarchy)
            {
                ResetTouch();
                return;
            }

            if (touchFinger != null)
            {
                if (!TryGetTouchLocal(touchFinger, touchFingerParent, out Vector3 local))
                {
                    if (!touchSwiped)
                        TryCompleteSwipe(touchLastLocal);
                    ResetTouch();
                    return;
                }

                touchLastLocal = local;
                if (!touchSwiped)
                    TryCompleteSwipe(local);
                return;
            }

            Transform finger = FindTouchingFinger(out Vector3 touchLocal, out Transform touchParent);
            if (finger == null)
                return;

            if (Time.unscaledTime - lastSwipeTime < SwipeCooldown)
                return;

            touchFinger = finger;
            touchFingerParent = touchParent;
            touchStartLocal = touchLocal;
            touchLastLocal = touchLocal;
            touchSwiped = false;
        }

        private static void TryCompleteSwipe(Vector3 local)
        {
            float deltaY = local.y - touchStartLocal.y;
            float deltaX = local.x - touchStartLocal.x;
            float threshold = ScreenHeightUnits * SwipeDistanceFraction;
            if (Mathf.Abs(deltaY) < threshold || Mathf.Abs(deltaY) < Mathf.Abs(deltaX) * 0.6f)
                return;

            touchSwiped = true;
            lastSwipeTime = Time.unscaledTime;
            if (deltaY > 0f)
                Next();
            else
                Previous();

            TryScrollHaptic();
        }

        private static void TryScrollHaptic()
        {
            try
            {
                if (References.Tagger != null)
                    References.Tagger.StartVibration(!useLeftHand, References.Tagger.tagHapticStrength / 2f, 0.045f);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void UpdateProgressBar()
        {
            if (progressFill == null)
                return;

            float progress = 0f;
            bool visible = false;
            if (isVideoPrepared && currentVideo != null && videoPlayer != null)
            {
                try
                {
                    double duration = 0.0;
                    if (videoPlayer.frameRate > 0.001f && videoPlayer.frameCount > 0)
                        duration = videoPlayer.frameCount / (double)videoPlayer.frameRate;
                    if (duration > 0.001)
                    {
                        double time = videoPlayer.time;
                        if (!double.IsNaN(time) && !double.IsInfinity(time))
                        {
                            progress = Mathf.Clamp01((float)(time / duration));
                            visible = true;
                        }
                    }
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                }
            }

            if (progressFill.gameObject.activeSelf != visible)
                progressFill.gameObject.SetActive(visible);
            if (!visible)
                return;

            float width = Mathf.Max(0.0005f, ProgressBarWidth * progress);
            Vector3 scale = progressFill.localScale;
            if (Mathf.Abs(scale.x - width) > 0.00005f)
            {
                scale.x = width;
                progressFill.localScale = scale;
            }

            Vector3 position = progressFill.localPosition;
            float targetX = -ProgressBarWidth * 0.5f + width * 0.5f;
            if (Mathf.Abs(position.x - targetX) > 0.00005f)
            {
                position.x = targetX;
                progressFill.localPosition = position;
            }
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
            ApplyPhoneFont(feedText, font, style);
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

            if (feedText != null)
            {
                string shown = "";
                if (active)
                {
                    string feedName = FeedNames[Mathf.Clamp(feedIndex, 0, FeedNames.Length - 1)].ToUpperInvariant();
                    shown = feed.Count > 0 && currentIndex >= 0
                        ? $"{feedName}  {currentIndex + 1}/{feed.Count}"
                        : feedName;
                    if (phoneDropped)
                        shown += "  DROPPED";
                }

                if (lastShownFeed != shown)
                {
                    lastShownFeed = shown;
                    feedText.SafeSetText(shown);
                }
                bool visible = shown.Length > 0;
                if (feedText.gameObject.activeSelf != visible)
                    feedText.gameObject.SetActive(visible);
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
