/*
 * Vorx  Modules/Categories/Sound/Soundboard.cs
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

using Photon.Voice.Unity;
using Vorx.Core;
using Vorx.Extensions;
using Vorx.Frontend.Classes;
using Vorx.Libraries.Audio;
using Vorx.Libraries.Core;
using Vorx.Libraries.Interface;
using Vorx.Patches.Voice;
using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;
using static Vorx.Core.Security;
using static Vorx.Frontend.Core;
using static Vorx.Frontend.Keyboard;
using static Vorx.Frontend.Prompts;
using static Vorx.Libraries.Audio.Sounds;
using static Vorx.Libraries.Controls.Controllers;
using static Vorx.Libraries.Core.Assets;
using static Vorx.Libraries.Core.Files;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace Vorx.Modules.Categories.Sound
{
    public static class Soundboard
    {
        #region Settings
        public static bool LegacySoundboard = false;
        public static bool LoopAudio = false;
        public static bool OverlapAudio = false;
        public static readonly Dictionary<string, Module[]> CachedButtons = new Dictionary<string, Module[]>();

        public static bool disableLocalSoundboard;

        public sealed class OnlineSound
        {
            public string Name = "";
            public string Url = "";
            public string Source = "";
        }

        private const int OnlineAudioTimeoutSeconds = 60;
        private static readonly Dictionary<string, AudioClip> onlineAudioCache = new Dictionary<string, AudioClip>();
        private static readonly Dictionary<string, List<Action<AudioClip>>> onlineAudioDownloads = new Dictionary<string, List<Action<AudioClip>>>();

        private const string JamendoClientIdKey = "VorxJamendoClientId";
        private const int JamendoPageSize = 20;
        private static string jamendoSearchQuery = "";

        private static string JamendoClientId => PlayerPrefs.GetString(JamendoClientIdKey, "").Trim();
        private static string OnlineSoundsFile => Path.Combine(PluginInfo.BaseDirectory, "Sounds", "online.json");
        #endregion

        public static int BindMode;
        private static bool lastBindPressed;
        public static readonly string[] BindModeNames = {
            "None", "A", "B", "X", "Y", "Left Grip", "Right Grip",
            "Left Trigger", "Right Trigger", "Left Joystick", "Right Joystick"
        };
        public static void LoadSoundboard(bool openCategory = true)
        {
            string key = Audio.Subdirectory ?? "";

            if (Soundboard.CachedButtons.TryGetValue(key, out Module[] buttons))
            {
                Manager.modules["Soundboard"] = buttons;

                if (openCategory)
                    Manager.CurrentCategoryName = "Soundboard";

                return;
            }

            string path = Path.Combine(PluginInfo.BaseDirectory, "Sounds", Audio.Subdirectory.TrimStart('/'));

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            List<Module> soundButtons = new List<Module>();

            if (Audio.Subdirectory != "")
            {
                soundButtons.Add(new Module
                {
                    name = "Exit Audio.Subdirectory",
                    displayName = "Exit " + Audio.Subdirectory.Split("/")[^1],
                    method = () =>
                    {
                        Audio.Subdirectory = RemoveLastDirectory(Audio.Subdirectory);
                        LoadSoundboard();
                    },
                    isTogglable = false,
                    toolTip = "Returns you back to the last folder."
                });
            }
            else
            {
                soundButtons.Add(new Module
                {
                    name = "Exit Soundboard",
                    method = () => Manager.CurrentCategoryName = "Sound Mods",
                    isTogglable = false,
                    toolTip = "Returns you back to the sound mods."
                });
            }

            string[] folders = Directory.GetDirectories(path);
            string[] files = Directory.GetFiles(path);

            soundButtons.AddRange(
                from folder in folders
                let relativePath = Path.GetRelativePath(path, folder)
                select new Module
                {
                    name = "SoundboardFolder" + relativePath.Hash(),
                    displayName = $"<sprite name=\"Folder\">  {relativePath}  ",
                    method = () => OpenFolder(relativePath),
                    isTogglable = false,
                    toolTip = "Opens the " + relativePath + " folder."
                });

            if (!VoiceRecorder.enabled)
                Notifications.SendFormat("red", "WARNING", $"You are using the legacy microphone system. Modern soundboard features will not be implemented.");

            void AddSoundButton(List<Module> buttons, string soundName, object source, string hash)
            {
                string displayName = source is OnlineSound ? "[Online] " + soundName : soundName;
                string soundKey = "SoundboardSound" + hash;

                if (!VoiceRecorder.enabled || LegacySoundboard)
                {
                    if (BindMode > 0)
                    {
                        buttons.Add(new Module
                        {
                            name = soundKey,
                            displayName = displayName,
                            method = () => PrepareBindAudio(source),
                            disableMethod = Audio.StopAllSounds,
                            toolTip = $"Plays {displayName} through your microphone."
                        });
                    }
                    else if (LoopAudio)
                    {
                        buttons.Add(new Module
                        {
                            name = soundKey,
                            displayName = displayName,
                            enableMethod = () => PlaySource(source),
                            disableMethod = Audio.StopAllSounds,
                            toolTip = $"Plays {displayName} through your microphone."
                        });
                    }
                    else
                    {
                        buttons.Add(new Module
                        {
                            name = soundKey,
                            displayName = displayName,
                            method = () => PlaySource(source),
                            isTogglable = false,
                            toolTip = $"Plays {displayName} through your microphone."
                        });
                    }
                }
                else if (BindMode > 0)
                {
                    // Armed sounds listen for the bind every frame, so they play with the menu closed
                    buttons.Add(new Module
                    {
                        name = soundKey,
                        displayName = displayName,
                        method = () => PrepareModernBindAudio(source, hash),
                        disableMethod = () => StopSoundboardSound(hash),
                        toolTip = $"Arms {displayName}. Press your sound binding to play it, even with the menu closed."
                    });
                }
                else
                {
                    buttons.Add(new Module
                    {
                        name = soundKey,
                        displayName = displayName,
                        toolTip = $"Allows you to view {displayName}'s properties.",
                        method = () => LoadSoundProperties(soundName, source, hash),
                        isTogglable = false
                    });
                }
            }

            foreach (string file in files)
            {
                string fileName = Path.GetRelativePath(path, file);
                string soundName = RemoveFileExtension(fileName).Replace("_", " ");
                string soundPath = Path.GetRelativePath(PluginInfo.BaseDirectory, file).Replace("\\", "/");

                AddSoundButton(soundButtons, soundName, soundPath, soundName.Hash());
            }

            foreach (OnlineSound online in LoadOnlineSoundEntries())
                AddSoundButton(soundButtons, online.Name, online, online.Url.Hash());

            soundButtons.Add(new Module
            {
                name = "Stop All Sounds",
                method = Audio.StopAllSounds,
                isTogglable = false,
                toolTip = "Stops all currently playing sounds."
            });

            soundButtons.Add(new Module
            {
                name = "Open Sound Folder",
                aliases = new[] { "Open Soundboard Folder" },
                method = OpenSoundFolder,
                isTogglable = false,
                toolTip = "Opens a folder containing all of your sounds."
            });

            soundButtons.Add(new Module
            {
                name = "Reload Sounds",
                method = () =>
                {
                    Soundboard.CachedButtons.Clear();
                    LoadSoundboard();
                },
                isTogglable = false,
                toolTip = "Reloads all of your sounds."
            });

            soundButtons.Add(new Module
            {
                name = "Get More Sounds",
                method = () => LoadSoundLibrary(),
                isTogglable = false,
                toolTip = "Opens a public audio library, where you can download your own sounds."
            });

            soundButtons.Add(new Module
            {
                name = "Add Online Sound",
                method = AddOnlineSound,
                isTogglable = false,
                toolTip = "Adds a direct audio URL (MP3, OGG, WAV) to the soundboard. It is loaded from the internet when played instead of being downloaded."
            });

            soundButtons.Add(new Module
            {
                name = "Import Online Playlist",
                method = ImportOnlinePlaylist,
                isTogglable = false,
                toolTip = "Imports a JSON playlist of online sounds into the soundboard. Supports arrays like [{ \"name\": \"Song\", \"url\": \"...\" }]."
            });

            soundButtons.Add(new Module
            {
                name = "Download Sound From Link",
                method = DownloadSoundFromLink,
                isTogglable = false,
                toolTip = "Downloads the audio of a YouTube, SoundCloud or other link into your sound folder. The tools it needs are downloaded the first time you use it."
            });

            soundButtons.Add(ButtonHelper.CreateNumeric("Change Soundboard Volume", 0, 100, Mathf.RoundToInt(Fun.soundboardVolumeIndex / 0.05f), Fun.ApplySoundboardVolume, v => (v * 0.05f).ToString(), "Changes the volume of your sounds.", overlapText: "Change Default Soundboard Volume"));
            soundButtons.Add(ButtonHelper.CreateNumeric("Change Soundboard Speed", 0, 100, Mathf.RoundToInt(Fun.soundboardSpeedIndex / 0.05f), Fun.ApplySoundboardSpeed, v => (v * 0.05f).ToString(), "Changes the speed of your sounds.", overlapText: "Change Default Soundboard Speed"));

            Soundboard.CachedButtons[key] = soundButtons.ToArray();
            Manager.modules["Soundboard"] = Soundboard.CachedButtons[key];

            if (openCategory)
                Manager.CurrentCategoryName = "Soundboard";
        }
        public static void OpenFolder(string folder)
        {
            Audio.Subdirectory = string.IsNullOrEmpty(Audio.Subdirectory) ? "/" + folder : Audio.Subdirectory.TrimEnd('/') + "/" + folder;

            LoadSoundboard();
        }
        public static void LoadSoundLibrary()
        {
            List<Module> soundbuttons = new List<Module>
            {
                new Module { name = "Exit Sound Library", method = () => LoadSoundboard(), isTogglable = false, toolTip = "Returns you back to the soundboard." },
                new Module { name = "Stream Vorx Sound Library", method = ImportVorxOnlineLibrary, isTogglable = false, toolTip = "Adds the Vorx sound library to your soundboard as online streams, without downloading the files." },
                new Module { name = "Jamendo Music", method = () => LoadJamendo(), isTogglable = false, toolTip = "Searches Jamendo for music and streams full tracks into the soundboard. Requires a free client ID." },
                new Module { name = "MyInstants Browser", method = () => LoadMyInstants(), isTogglable = false, toolTip = "Browses and searches MyInstants for sounds to download." }
            };

            void Show()
            {
                Manager.modules["Sound Library"] = soundbuttons.ToArray();
                Manager.CurrentCategoryName = "Sound Library";
            }

            GetHttp($"{PluginInfo.ServerResourcePath}/Audio/Mods/Fun/Soundboard/SoundLibrary.json", json =>
            {
                JArray library = JArray.Parse(json);
                int index = 0;
                foreach (JToken audio in library.OrderBy(a => (string)a["name"], StringComparer.OrdinalIgnoreCase))
                {
                    index++;
                    string title = (string)audio["name"], file = (string)audio["file"];
                    soundbuttons.Add(new Module { name = "SoundboardDownload" + index, displayName = title, method = () => DownloadSound(title, $"{PluginInfo.ServerResourcePath}/Audio/Mods/Fun/Soundboard/Sounds/{file}"), isTogglable = false, toolTip = "Downloads " + title + " to your sound library." });
                }

                Show();
            }, ex =>
            {
                Notifications.SendFormat("red", "ERROR", "Failed to load the sound library: " + ex.Message);
                Show();
            });
        }

        public static int libraryPage = 1;
        public static void LoadMyInstants(int page = 1)
        {
            libraryPage = page;

            List<Module> soundbuttons = new List<Module>
            {
                new Module { name = "Exit MyInstants", method = () => LoadSoundLibrary(), isTogglable = false, toolTip = "Returns you back to the sound library." },
                new Module
                {
                    name = "Search Sound Library",
                    displayName = string.IsNullOrEmpty(Audio.librarySearchQuery) ? "Search" : $"Search: {Audio.librarySearchQuery}",
                    method = () => PromptSingleText("Search for a sound on MyInstants.", () =>
                    {
                        Audio.librarySearchQuery = keyboardInput;
                        LoadMyInstants();
                    }),
                    isTogglable = false,
                    toolTip = "Searches MyInstants for a sound to download."
                }
            };

            void Show()
            {
                Manager.modules["Sound Library"] = soundbuttons.ToArray();
                Manager.CurrentCategoryName = "Sound Library";
            }

            string endpoint = string.IsNullOrEmpty(Audio.librarySearchQuery) ? "trending" : "search";
            string url = $"https://myinstants-api.page.gd/{endpoint}?page={page}" + (string.IsNullOrEmpty(Audio.librarySearchQuery) ? "" : $"&q={Uri.EscapeDataString(Audio.librarySearchQuery)}");

            GetHttp(url, body =>
            {
                JObject json = JObject.Parse(body);
                if ((int)json["status"] != 200)
                    throw new Exception(json["message"]?.ToString() ?? "Unknown error");

                int index = 0;
                foreach (JObject sound in json["data"].Cast<JObject>())
                {
                    index++;
                    string title = sound["title"].ToString();
                    string mp3 = sound["mp3"].ToString();
                    soundbuttons.Add(new Module { name = "SoundboardDownload" + index, displayName = title, method = () => DownloadSound(title, mp3), isTogglable = false, toolTip = "Downloads " + title + " to your sound library." });
                }

                if (page > 1)
                    soundbuttons.Add(new Module { name = "Previous Sound Library Page", method = () => LoadMyInstants(page - 1), isTogglable = false, toolTip = "Loads the previous page of sounds." });

                if ((bool?)json["has_next"] == true)
                    soundbuttons.Add(new Module { name = "Next Sound Library Page", method = () => LoadMyInstants(page + 1), isTogglable = false, toolTip = "Loads the next page of sounds." });

                Show();
            }, ex =>
            {
                Notifications.SendFormat("red", "ERROR", "Failed to load the sound library: " + ex.Message);
                Show();
            });
        }
        public static void LoadSoundProperties(string soundName, object soundSource, string hash)
        {
            Module playButton = null;
            Module pauseButton = null;
            Module durationButton = null;
            Module volumeButton = null;
            Module speedButton = null;

            float skipAmount = 1f;
            Module skipAmountButton = null;
            Module skipButton = null;

            bool isActive = Audio.activeSounds.ContainsKey(hash);
            string hashedName = hash;

            void Play()
            {
                if (Soundboard.OverlapAudio)
                {
                    PlaySource(soundSource);
                    playButton.SetEnabled(false);
                    return;
                }

                if (!Audio.activeSounds.ContainsKey(hash))
                {
                    playButton.displayName = "Stop";
                    PlaySoundboardSound(soundSource, hash, Soundboard.LoopAudio, BindMode > 0);

                    System.Collections.IEnumerator Reload()
                    {
                        while (!Audio.activeSounds.ContainsKey(hash))
                            yield return null;

                        LoadSoundProperties(soundName, soundSource, hash);
                        ReloadMenu();
                    }

                    Coroutines.instance.StartCoroutine(Reload());
                }
            }

            void Stop()
            {
                if (Audio.activeSounds.ContainsKey(hash))
                {
                    playButton.displayName = "Play";
                    StopSoundboardSound(hash);
                    LoadSoundProperties(soundName, soundSource, hash);
                    ReloadMenu();
                }
            }

            string FormatDuration(double totalSeconds)
            {
                if (totalSeconds < 0) totalSeconds = 0;

                int days = (int)(totalSeconds / 86400);
                int hours = (int)((totalSeconds % 86400) / 3600);
                int minutes = (int)((totalSeconds % 3600) / 60);
                int seconds = (int)(totalSeconds % 60);

                List<string> parts = new List<string>();

                if (days > 0) parts.Add($"{days} day{(days == 1 ? "" : "s")}");
                if (hours > 0) parts.Add($"{hours} hour{(hours == 1 ? "" : "s")}");
                if (minutes > 0) parts.Add($"{minutes} minute{(minutes == 1 ? "" : "s")}");
                if (seconds > 0 || parts.Count == 0) parts.Add($"{seconds} second{(seconds == 1 ? "" : "s")}");

                return string.Join(" ", parts);
            }

            playButton = new Module
            {
                name = $"Play or Pause SoundboardSound {hashedName}",
                toolTip = $"Plays or pauses the sound {soundName}.",
                displayName = isActive ? "Stop" : "Play",
                enableMethod = Play,
                disableMethod = Stop,
                enabled = isActive
            };

            durationButton = new Module
            {
                label = true,
                name = $"SoundboardSound {hashedName}'s Duration",
                displayName = $"Duration: Loading..",
                method = () =>
                {
                    try
                    {
                        durationButton.displayName = Audio.activeSounds.TryGetValue(hash, out var s) && s.Clip != null
                            ? $"Duration: {FormatDuration(s.Clip.CurrentTime)}"
                            : "Duration: N/A";
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
            };

            var list = new List<Module>
            {
                new Module
                {
                    name = $"Exit {soundName}'s Properties",
                    method = () => LoadSoundboard(),
                    isTogglable = false,
                    toolTip = "Returns you back to the soundboard."
                },
                playButton
            };

            if (soundSource is OnlineSound online)
            {
                list.Add(new Module
                {
                    label = true,
                    name = $"Online URL {hashedName}",
                    displayName = $"URL: {online.Url}"
                });
                list.Add(new Module
                {
                    name = $"Remove Online Sound {hashedName}",
                    displayName = "Remove Online Sound",
                    method = () => RemoveOnlineSound(online),
                    isTogglable = false,
                    toolTip = "Removes this online sound from your soundboard. The URL is not downloaded."
                });
            }

            if (Audio.activeSounds.TryGetValue(hash, out var sound) && sound.Clip != null)
            {
                pauseButton = new Module
                {
                    name = $"Pause SoundboardSound {hashedName}",
                    displayName = "Pause",
                    enableMethod = () =>
                    {
                        sound.Clip.Pause();
                        pauseButton.displayName = "Resume";
                    },
                    disableMethod = () =>
                    {
                        sound.Clip.Resume();
                        pauseButton.displayName = "Pause";
                    },
                    toolTip = $"Pauses or resumes the sound."
                };
                list.Add(pauseButton);
                list.Add(new Module
                {
                    name = $"Loop SoundboardSound {hashedName}",
                    displayName = "Loop",
                    enableMethod = () => sound.Clip.Looping = true,
                    disableMethod = () => sound.Clip.Looping = false,
                    toolTip = "Makes the song loop when it ends."
                });

                skipButton = new Module
                {
                    name = $"Skip SoundboardSound {hashedName}",
                    displayName = $"Skip {Strings.Bracket("green", $"{skipAmount:0.0}s")}",
                    enableMethod = () => sound.Clip.CurrentTime = Mathf.Clamp(sound.Clip.CurrentTime + skipAmount, 0, sound.Clip.Length),
                    disableMethod = () => sound.Clip.CurrentTime = Mathf.Clamp(sound.Clip.CurrentTime - skipAmount, 0, sound.Clip.Length),
                    incremental = true,
                    isTogglable = false,
                    toolTip = "Skips forward or backward in the sound by the skip amount."
                };

                list.Add(skipButton);
                list.Add(durationButton);
                list.Add(new Module
                {
                    label = true,
                    name = $"SoundboardSound {hashedName}'s Length",
                    displayName = $"Length: {FormatDuration(sound.Clip.Length)}"
                });

                volumeButton = ButtonHelper.CreateNumeric(
                    $"Change SoundboardSound {hashedName}'s Volume",
                    min: 0,
                    max: 200,
                    defaultValue: Mathf.RoundToInt(Mathf.Clamp(sound.Clip.Volume, 0, 10) / 0.05f),
                    apply: v => sound.Clip.Volume = v * 0.05f,
                    display: v => (v * 0.05f).ToString("F2"),
                    toolTip: "Changes the volume of the sound. Higher volumes will make the sound louder, while lower volumes will make it quieter.",
                    overlapText: "Change Volume");

                speedButton = ButtonHelper.CreateNumeric(
                    $"Change SoundboardSound {hashedName}'s Speed",
                    min: 0,
                    max: 100,
                    defaultValue: Mathf.RoundToInt(Mathf.Clamp(sound.Clip.Speed, 0, 5) / 0.05f),
                    apply: v => sound.Clip.Speed = v * 0.05f,
                    display: v => (v * 0.05f).ToString("F2"),
                    toolTip: "Changes the speed of the sound. Higher speeds will make the pitch higher, while lower speeds will make it lower.",
                    overlapText: "Change Speed");

                skipAmountButton = ButtonHelper.CreateNumeric(
                    $"Change Skip Amount SoundboardSound {hashedName}",
                    min: 0,
                    max: 60,
                    defaultValue: Mathf.RoundToInt(skipAmount / 0.5f),
                    apply: v =>
                    {
                        skipAmount = v * 0.5f;
                        skipButton.displayName = $"Skip Amount {Strings.Bracket("green", $"{skipAmount:0.0}s")}";
                    },
                    display: v => $"{v * 0.5f:0.0}s",
                    persist: false,
                    toolTip: "Changes how much time is skipped when you press the skip button.",
                    overlapText: "Skip Amount");

                list.Add(skipAmountButton);
                list.Add(volumeButton);
                list.Add(speedButton);
            }

            Manager.modules["Sound Properties"] = list.ToArray();
            Manager.CurrentCategoryName = "Sound Properties";
        }

        #region Online Sounds
        private static bool IsOnlineAudioUrl(string value, out string url)
        {
            url = value?.Trim();

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
                return false;

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                return false;

            url = uri.AbsoluteUri;
            return true;
        }

        private static List<OnlineSound> LoadOnlineSoundEntries()
        {
            try
            {
                if (!File.Exists(OnlineSoundsFile))
                    return new List<OnlineSound>();

                var result = new List<OnlineSound>();
                JArray entries = JArray.Parse(File.ReadAllText(OnlineSoundsFile));

                foreach (JToken token in entries)
                {
                    if (!(token is JObject entry))
                        continue;

                    string name = (string)(entry["name"] ?? entry["title"]);
                    string rawUrl = (string)(entry["url"] ?? entry["mp3"] ?? entry["file"]);

                    if (string.IsNullOrWhiteSpace(name) || !IsOnlineAudioUrl(rawUrl, out string url))
                        continue;

                    result.Add(new OnlineSound
                    {
                        Name = name.Trim(),
                        Url = url,
                        Source = (string)entry["source"] ?? ""
                    });
                }

                return result;
            }
            catch (Exception e)
            {
                Logs.LogWarning("Could not load online sounds: " + e.Message);
                return new List<OnlineSound>();
            }
        }

        private static void SaveOnlineSoundEntries(List<OnlineSound> sounds)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(OnlineSoundsFile));

                var entries = new JArray();
                foreach (OnlineSound sound in sounds)
                {
                    entries.Add(new JObject
                    {
                        ["name"] = sound.Name,
                        ["url"] = sound.Url,
                        ["source"] = sound.Source ?? ""
                    });
                }

                File.WriteAllText(OnlineSoundsFile, entries.ToString());
            }
            catch (Exception e)
            {
                Logs.LogError("Could not save online sounds: " + e.Message);
            }
        }

        private static void ReloadSoundboardWithOnlineChanges()
        {
            CachedButtons.Clear();
            LoadSoundboard();
        }

        public static void AddOnlineSound()
        {
            PromptSingleText("What should this online sound be called?", () =>
            {
                string name = keyboardInput?.Trim();
                if (string.IsNullOrWhiteSpace(name))
                {
                    Notifications.SendFormat("red", "ERROR", "Please enter a name.");
                    return;
                }

                PromptSingleText("Paste a direct audio URL (MP3, OGG, WAV).", () =>
                {
                    if (!IsOnlineAudioUrl(keyboardInput, out string url))
                    {
                        Notifications.SendFormat("red", "ERROR", "That is not a valid HTTP(S) audio URL.");
                        return;
                    }

                    List<OnlineSound> sounds = LoadOnlineSoundEntries();
                    if (sounds.Any(sound => sound.Url == url))
                    {
                        Notifications.SendFormat("orange", "INFO", "That URL is already in your soundboard.");
                        return;
                    }

                    sounds.Add(new OnlineSound { Name = name, Url = url, Source = "Manual" });
                    SaveOnlineSoundEntries(sounds);
                    ReloadSoundboardWithOnlineChanges();
                    Notifications.SendFormat("green", "SUCCESS", $"Added [Online] {name} to the soundboard.");
                }, "Add");
            }, "Name");
        }

        public static void ImportVorxOnlineLibrary()
        {
            string catalogUrl = $"{PluginInfo.ServerResourcePath}/Audio/Mods/Fun/Soundboard/SoundLibrary.json";
            string soundsUrl = $"{PluginInfo.ServerResourcePath}/Audio/Mods/Fun/Soundboard/Sounds/";

            GetHttp(catalogUrl, body => FinishOnlineImport(catalogUrl, body, soundsUrl), ex =>
                Notifications.SendFormat("red", "ERROR", "Failed to load the online sound library: " + ex.Message));
        }

        public static void ImportOnlinePlaylist()
        {
            PromptSingleText("Paste a URL to a JSON playlist of sounds.", () =>
            {
                if (!IsOnlineAudioUrl(keyboardInput, out string url))
                {
                    Notifications.SendFormat("red", "ERROR", "That is not a valid HTTP(S) playlist URL.");
                    return;
                }

                GetHttp(url, body => FinishOnlineImport(url, body), ex =>
                    Notifications.SendFormat("red", "ERROR", "Failed to load the playlist: " + ex.Message));
            }, "Import");
        }

        public static void LoadJamendo(int page = 1)
        {
            if (page < 1)
                page = 1;

            if (string.IsNullOrWhiteSpace(JamendoClientId))
            {
                PromptJamendoClientId(() => LoadJamendo(page));
                return;
            }

            List<OnlineSound> results = new List<OnlineSound>();

            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Jamendo", method = () => LoadSoundLibrary(), isTogglable = false, toolTip = "Returns you back to the sound library." },
                new Module { name = "Set Jamendo Client ID", method = () => PromptJamendoClientId(() => LoadJamendo(page)), isTogglable = false, toolTip = "Updates the Jamendo API client ID saved on this device." },
                new Module
                {
                    name = "Search Jamendo",
                    displayName = string.IsNullOrWhiteSpace(jamendoSearchQuery) ? "Search Jamendo" : $"Search Jamendo: {jamendoSearchQuery}",
                    method = () => PromptSingleText("Search Jamendo for a song, artist, or genre.", () =>
                    {
                        jamendoSearchQuery = keyboardInput?.Trim() ?? "";
                        LoadJamendo(1);
                    }, "Search"),
                    isTogglable = false,
                    toolTip = "Searches Jamendo. Leave the search empty for popular tracks."
                },
                new Module { name = "Add All Jamendo Results", method = () => AddJamendoSounds(results), isTogglable = false, toolTip = "Adds every track on this Jamendo results page to the soundboard." },
                new Module { label = true, name = "Jamendo Loading", displayName = "Loading..." }
            };

            void Show()
            {
                Manager.modules["Sound Library"] = buttons.ToArray();
                Manager.CurrentCategoryName = "Sound Library";
            }

            Show();

            GetHttp(BuildJamendoUrl(page), body =>
            {
                try
                {
                    results.AddRange(ParseJamendoResults(body));
                    buttons.RemoveAll(button => button.name == "Jamendo Loading");

                    if (results.Count == 0)
                    {
                        buttons.Add(new Module { label = true, name = "Jamendo No Results", displayName = "No tracks found." });
                        Show();
                        return;
                    }

                    for (int i = 0; i < results.Count; i++)
                    {
                        OnlineSound track = results[i];
                        buttons.Add(new Module
                        {
                            name = "JamendoResult" + (i + 1),
                            displayName = track.Name,
                            method = () =>
                            {
                                AddJamendoSounds(new List<OnlineSound> { track });
                                PlaySource(track);
                            },
                            isTogglable = false,
                            toolTip = "Adds this Jamendo track to your soundboard and plays it."
                        });
                    }

                    if (page > 1)
                        buttons.Add(new Module { name = "Previous Jamendo Page", method = () => LoadJamendo(page - 1), isTogglable = false, toolTip = "Loads the previous page of results." });

                    if (results.Count >= JamendoPageSize)
                        buttons.Add(new Module { name = "Next Jamendo Page", method = () => LoadJamendo(page + 1), isTogglable = false, toolTip = "Loads the next page of results." });

                    Show();
                }
                catch (Exception e)
                {
                    Logs.LogWarning("Jamendo search failed: " + e);
                    Notifications.SendFormat("red", "ERROR", "Jamendo search failed: " + e.Message);
                    buttons.RemoveAll(button => button.name == "Jamendo Loading");
                    buttons.Add(new Module { label = true, name = "Jamendo Error", displayName = "Jamendo request failed." });
                    Show();
                }
            }, ex =>
            {
                Notifications.SendFormat("red", "ERROR", "Failed to reach Jamendo: " + ex.Message);
                buttons.RemoveAll(button => button.name == "Jamendo Loading");
                buttons.Add(new Module { label = true, name = "Jamendo Error", displayName = "Jamendo request failed." });
                Show();
            });
        }

        private static string BuildJamendoUrl(int page)
        {
            string query = string.IsNullOrWhiteSpace(jamendoSearchQuery)
                ? "order=popularity_week"
                : $"search={Uri.EscapeDataString(jamendoSearchQuery)}&order=relevance";

            return $"https://api.jamendo.com/v3.0/tracks/?client_id={Uri.EscapeDataString(JamendoClientId)}&format=json&limit={JamendoPageSize}&offset={(page - 1) * JamendoPageSize}&audioformat=mp32&{query}";
        }

        private static void PromptJamendoClientId(Action after = null)
        {
            PromptSingleText("Enter your Jamendo API client ID (free from devportal.jamendo.com).", () =>
            {
                string id = keyboardInput?.Trim();
                if (string.IsNullOrWhiteSpace(id))
                {
                    Notifications.SendFormat("red", "ERROR", "Please enter a Jamendo client ID.");
                    return;
                }

                PlayerPrefs.SetString(JamendoClientIdKey, id);
                PlayerPrefs.Save();
                Notifications.SendFormat("green", "SUCCESS", "Jamendo client ID saved.");
                after?.Invoke();
            }, "Save");
        }

        private static List<OnlineSound> ParseJamendoResults(string body)
        {
            var result = new List<OnlineSound>();
            JObject json = JObject.Parse(body);
            string status = (string)json["headers"]?["status"];

            if (!string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
                throw new Exception((string)json["headers"]?["error_message"] ?? "Unknown Jamendo error");

            foreach (JObject track in json["results"]?.Cast<JObject>() ?? Enumerable.Empty<JObject>())
            {
                string name = (string)track["name"];
                string artist = (string)track["artist_name"];
                string audio = (string)track["audio"];

                if (string.IsNullOrWhiteSpace(name) || !IsOnlineAudioUrl(audio, out string url))
                    continue;

                name = name.Trim();
                artist = artist?.Trim();

                string displayName = string.IsNullOrEmpty(artist) || name.IndexOf(artist, StringComparison.OrdinalIgnoreCase) >= 0
                    ? name
                    : $"{name} - {artist}";

                result.Add(new OnlineSound
                {
                    Name = displayName,
                    Url = url,
                    Source = "Jamendo"
                });
            }

            return result;
        }

        private static void AddJamendoSounds(List<OnlineSound> tracks)
        {
            if (tracks == null || tracks.Count == 0)
            {
                Notifications.SendFormat("orange", "INFO", "No Jamendo tracks are loaded yet.");
                return;
            }

            int added = AddOnlineSoundEntries(tracks);
            if (added == 0)
            {
                Notifications.SendFormat("orange", "INFO", "Those Jamendo tracks are already in your soundboard.");
                return;
            }

            Notifications.SendFormat("green", "SUCCESS", $"Added {added} Jamendo track(s) to the soundboard.");
        }

        private static int AddOnlineSoundEntries(IEnumerable<OnlineSound> imported)
        {
            List<OnlineSound> sounds = LoadOnlineSoundEntries();
            int added = 0;

            foreach (OnlineSound sound in imported)
            {
                if (sounds.Any(existing => existing.Url == sound.Url))
                    continue;

                sounds.Add(sound);
                added++;
            }

            if (added > 0)
            {
                SaveOnlineSoundEntries(sounds);
                ReloadSoundboardWithOnlineChanges();
            }

            return added;
        }

        private static void FinishOnlineImport(string catalogUrl, string body, string baseUrl = null)
        {
            try
            {
                List<OnlineSound> imported = ParseOnlineCatalog(catalogUrl, body, baseUrl);
                if (imported.Count == 0)
                {
                    Notifications.SendFormat("red", "ERROR", "No sounds were found in that playlist.");
                    return;
                }

                int added = AddOnlineSoundEntries(imported);
                if (added == 0)
                {
                    Notifications.SendFormat("orange", "INFO", "All sounds from that playlist are already in your soundboard.");
                    return;
                }

                Notifications.SendFormat("green", "SUCCESS", $"Imported {added} online sound(s). {LoadOnlineSoundEntries().Count} total.");
            }
            catch (Exception e)
            {
                Logs.LogError("Could not import online playlist: " + e);
                Notifications.SendFormat("red", "ERROR", "Could not read that playlist: " + e.Message);
            }
        }

        private static List<OnlineSound> ParseOnlineCatalog(string catalogUrl, string body, string baseUrl = null)
        {
            var result = new List<OnlineSound>();
            JToken root = JToken.Parse(body);
            Uri relativeBase = new Uri(catalogUrl);

            if (!string.IsNullOrWhiteSpace(baseUrl) && IsOnlineAudioUrl(baseUrl, out string cleanBase))
            {
                if (!cleanBase.EndsWith("/", StringComparison.Ordinal))
                    cleanBase += "/";

                relativeBase = new Uri(cleanBase);
            }

            JArray entries = root as JArray;
            if (entries == null && root is JObject obj)
            {
                JToken source = obj["sounds"] ?? obj["tracks"] ?? obj["items"] ?? obj["results"] ?? obj["data"];

                if (obj["data"] is JObject data && !(source is JArray))
                    source = data["sounds"] ?? data["tracks"] ?? data["items"] ?? data["results"] ?? data;

                entries = source as JArray;
            }

            if (entries == null)
                return result;

            foreach (JToken token in entries)
            {
                if (!(token is JObject entry))
                    continue;

                string name = (string)(entry["name"] ?? entry["title"] ?? entry["label"]);
                string rawUrl = (string)(entry["url"] ?? entry["mp3"] ?? entry["audio"] ?? entry["src"] ?? entry["file"] ?? entry["path"]);

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(rawUrl))
                    continue;

                if (!Uri.TryCreate(rawUrl, UriKind.RelativeOrAbsolute, out Uri parsed))
                    continue;

                Uri absolute = parsed.IsAbsoluteUri ? parsed : new Uri(relativeBase, parsed);
                if (absolute.Scheme != Uri.UriSchemeHttp && absolute.Scheme != Uri.UriSchemeHttps)
                    continue;

                result.Add(new OnlineSound
                {
                    Name = name.Trim(),
                    Url = absolute.AbsoluteUri,
                    Source = (string)entry["source"] ?? new Uri(catalogUrl).Host
                });
            }

            return result;
        }

        private static void RemoveOnlineSound(OnlineSound sound)
        {
            List<OnlineSound> sounds = LoadOnlineSoundEntries();
            sounds.RemoveAll(entry => entry.Url == sound.Url);
            SaveOnlineSoundEntries(sounds);

            onlineAudioCache.Remove(sound.Url);
            onlineAudioDownloads.Remove(sound.Url);

            ReloadSoundboardWithOnlineChanges();
            Notifications.SendFormat("green", "SUCCESS", $"Removed [Online] {sound.Name}.");
        }

        private static AudioType GetOnlineAudioType(string url)
        {
            string extension = GetFileExtension(url);

            // Jamendo stream URLs use ?format=mp31/mp32 instead of a file extension.
            if (string.IsNullOrEmpty(extension) && Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
            {
                foreach (string parameter in uri.Query.TrimStart('?').Split('&'))
                {
                    string[] pair = parameter.Split(new[] { '=' }, 2);
                    if (pair.Length != 2 || !pair[0].Equals("format", StringComparison.OrdinalIgnoreCase))
                        continue;

                    extension = Uri.UnescapeDataString(pair[1]).ToLowerInvariant();
                    break;
                }
            }

            if (extension.StartsWith("mp3", StringComparison.Ordinal))
                return AudioType.MPEG;

            switch (extension)
            {
                case "mp3": return AudioType.MPEG;
                case "ogg": return AudioType.OGGVORBIS;
                case "wav": return AudioType.WAV;
                case "aif":
                case "aiff": return AudioType.AIFF;
                default: return AudioType.UNKNOWN;
            }
        }

        private static void LoadOnlineAudio(string url, Action<AudioClip> callback)
        {
            if (!IsOnlineAudioUrl(url, out string cleanUrl))
            {
                callback?.Invoke(null);
                return;
            }

            if (onlineAudioCache.TryGetValue(cleanUrl, out AudioClip cached) && cached != null)
            {
                callback?.Invoke(cached);
                return;
            }

            if (onlineAudioDownloads.TryGetValue(cleanUrl, out List<Action<AudioClip>> waiting))
            {
                if (callback != null)
                    waiting.Add(callback);
                return;
            }

            waiting = new List<Action<AudioClip>>();
            if (callback != null)
                waiting.Add(callback);

            onlineAudioDownloads[cleanUrl] = waiting;

            Coroutines.instance.StartCoroutine(Load());

            IEnumerator Load()
            {
                using UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(cleanUrl, GetOnlineAudioType(cleanUrl));
                request.timeout = OnlineAudioTimeoutSeconds;

                yield return request.SendWebRequest();

                AudioClip clip = null;
                if (request.result == UnityWebRequest.Result.Success)
                    clip = DownloadHandlerAudioClip.GetContent(request);
                else
                {
                    Logs.LogWarning($"Failed to load online audio '{cleanUrl}': {request.error}");
                    Notifications.SendFormat("red", "ERROR", "Failed to load online audio: " + request.error);
                }

                if (clip == null && request.result == UnityWebRequest.Result.Success)
                    Notifications.SendFormat("red", "ERROR", "That audio format is unsupported.");

                if (clip != null)
                    onlineAudioCache[cleanUrl] = clip;

                if (!onlineAudioDownloads.TryGetValue(cleanUrl, out List<Action<AudioClip>> callbacks))
                    yield break;

                onlineAudioDownloads.Remove(cleanUrl);

                foreach (Action<AudioClip> done in callbacks)
                {
                    try { done?.Invoke(clip); }
                    catch (Exception e) { Logs.LogError("Online sound callback failed: " + e); }
                }
            }
        }

        private static void PlaySource(object source)
        {
            if (source is OnlineSound online)
                LoadOnlineAudio(online.Url, clip => Fun.PlayAudio(clip));
            else if (source is string path)
                Fun.PlayAudio(path);
            else if (source is AudioClip clip)
                Fun.PlayAudio(clip);
        }
        #endregion

        public static void DownloadSound(string name, string url)
        {
            if (name.Contains(".."))
                name = name.Replace("..", "");

            if (name.Contains(":"))
                return;

            string filename = Path.Combine("Sounds", Audio.Subdirectory.TrimStart('/'), $"{name}.{GetFileExtension(url)}");
            if (File.Exists($"{PluginInfo.BaseDirectory}/{filename}"))
                File.Delete($"{PluginInfo.BaseDirectory}/{filename}");

            audioFilePool.Remove(name);

            LoadSoundFromURL(url, filename, clip =>
            {
                if (clip.length < 20f)
                    Play2DAudio(clip);
            });

            Soundboard.CachedButtons.Remove(Audio.Subdirectory ?? "");

            Notifications.SendFormat("green", "SUCCESS", "Successfully downloaded " + name + " to the soundboard.");
        }
        #region Download From Link
        private static bool linkBusy;
        private const string YtDlpUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/";
        private const string FfmpegUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

        public static void DownloadSoundFromLink()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                Notifications.SendFormat("red", "ERROR", "Downloading from a link only works on Windows.");
                return;
            }

            if (linkBusy)
            {
                Notifications.SendFormat("red", "ERROR", "A link download is already running.");
                return;
            }

            PromptSingleText("Type a link to a video or sound. Leave it empty to use the link in your clipboard.", () =>
            {
                string link = string.IsNullOrWhiteSpace(keyboardInput) ? GUIUtility.systemCopyBuffer : keyboardInput;
                if (!Uri.TryCreate(link?.Trim(), UriKind.Absolute, out Uri uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                {
                    Notifications.SendFormat("red", "ERROR", "That is not a valid link.");
                    return;
                }

                Coroutines.instance.StartCoroutine(DownloadFromLink(uri.AbsoluteUri));
            }, "Download");
        }

        private static IEnumerator FetchText(string url, Action<string> done)
        {
            using UnityWebRequest request = UnityWebRequest.Get(url);
            request.timeout = 30;
            yield return request.SendWebRequest();
            done(request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : null);
        }

        private static bool HashMatches(string file, string expected)
        {
            using SHA256 sha = SHA256.Create();
            using FileStream stream = File.OpenRead(file);
            return string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase);
        }

        // Both tools are checked against the checksum their publisher lists before they are ever run
        private static IEnumerator EnsureLinkTools(Action<bool> done)
        {
            string dir = Path.GetFullPath($"{PluginInfo.BaseDirectory}/Tools");
            string ytdlp = Path.Combine(dir, "yt-dlp.exe");
            string ffmpeg = Path.Combine(dir, "ffmpeg.exe");

            if (File.Exists(ytdlp) && File.Exists(ffmpeg))
            {
                done(true);
                yield break;
            }

            Directory.CreateDirectory(dir);
            Notifications.SendFormat("green", "INFO", "Downloading the tools for link downloads. This only happens once and can take a few minutes.");

            if (!File.Exists(ytdlp))
            {
                string sums = null;
                yield return FetchText(YtDlpUrl + "SHA2-256SUMS", text => sums = text);
                string expected = sums?.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.EndsWith("  yt-dlp.exe"))?.Split(' ')[0];

                string temp = ytdlp + ".dl";
                if (expected != null)
                    yield return DownloadToFile(YtDlpUrl + "yt-dlp.exe", temp, "yt-dlp.exe", 600);

                if (expected == null || !File.Exists(temp) || !HashMatches(temp, expected))
                {
                    if (File.Exists(temp))
                        File.Delete(temp);

                    Notifications.SendFormat("red", "ERROR", "Could not download yt-dlp.");
                    done(false);
                    yield break;
                }

                File.Move(temp, ytdlp);
            }

            if (!File.Exists(ffmpeg))
            {
                string expected = null;
                yield return FetchText(FfmpegUrl + ".sha256", text => expected = text?.Trim().Split(' ')[0]);

                string zipPath = Path.Combine(dir, "ffmpeg.zip");
                if (!string.IsNullOrEmpty(expected))
                    yield return DownloadToFile(FfmpegUrl, zipPath, "ffmpeg.zip", 900);

                bool ok = false;
                try
                {
                    if (File.Exists(zipPath) && HashMatches(zipPath, expected))
                    {
                        using ZipArchive zip = ZipFile.OpenRead(zipPath);
                        ZipArchiveEntry entry = zip.Entries.FirstOrDefault(e => e.FullName.EndsWith("/bin/ffmpeg.exe"));
                        if (entry != null)
                        {
                            string temp = ffmpeg + ".tmp";
                            using (Stream input = entry.Open())
                            using (FileStream output = File.Create(temp))
                                input.CopyTo(output);

                            File.Move(temp, ffmpeg);
                            ok = true;
                        }
                    }
                }
                catch (Exception e)
                {
                    Logs.LogError("Could not unpack ffmpeg: " + e.Message);
                }

                if (File.Exists(zipPath))
                    File.Delete(zipPath);

                if (!ok)
                {
                    Notifications.SendFormat("red", "ERROR", "Could not download ffmpeg.");
                    done(false);
                    yield break;
                }
            }

            done(true);
        }

        private static IEnumerator DownloadFromLink(string link)
        {
            linkBusy = true;

            bool ready = false;
            yield return EnsureLinkTools(ok => ready = ok);
            if (!ready)
            {
                linkBusy = false;
                yield break;
            }

            string toolDir = Path.GetFullPath($"{PluginInfo.BaseDirectory}/Tools");
            string soundDir = Path.GetFullPath(Path.Combine(PluginInfo.BaseDirectory, "Sounds", (Audio.Subdirectory ?? "").TrimStart('/')));
            Directory.CreateDirectory(soundDir);

            StringBuilder log = new StringBuilder();
            DateTime started = DateTime.UtcNow.AddSeconds(-2);

            using Process process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = Path.Combine(toolDir, "yt-dlp.exe"),
                    Arguments = $"--no-config --no-playlist --no-progress --windows-filenames --max-filesize 100M --match-filter \"duration<=900\" --ffmpeg-location \"{toolDir}\" -x --audio-format mp3 -o \"{soundDir}\\%(title).80B.%(ext)s\" -- \"{link}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };

            void Collect(object sender, System.Diagnostics.DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                lock (log) log.AppendLine(e.Data);
            }

            process.OutputDataReceived += Collect;
            process.ErrorDataReceived += Collect;

            bool launched = false;
            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                launched = true;
            }
            catch (Exception e)
            {
                Logs.LogError("Could not start yt-dlp: " + e.Message);
            }

            if (launched)
            {
                Notifications.SendFormat("green", "INFO", "Downloading the sound...");

                float startTime = Time.realtimeSinceStartup;
                while (!process.HasExited)
                {
                    if (Time.realtimeSinceStartup - startTime > 300f)
                    {
                        try { process.Kill(); } catch { }
                        break;
                    }
                    yield return null;
                }

                process.WaitForExit(2000);
            }

            string[] saved = Directory.GetFiles(soundDir, "*.mp3").Where(file => File.GetLastWriteTimeUtc(file) >= started).ToArray();
            linkBusy = false;

            if (saved.Length > 0)
            {
                Soundboard.CachedButtons.Remove(Audio.Subdirectory ?? "");
                if (Manager.CurrentCategoryName == "Soundboard")
                    LoadSoundboard();

                Notifications.SendFormat("green", "SUCCESS", "Downloaded " + Path.GetFileNameWithoutExtension(saved[0]) + " to the soundboard.");
                yield break;
            }

            string error;
            lock (log)
                error = log.ToString().Split('\n').Select(line => line.Trim()).LastOrDefault(line => line.StartsWith("ERROR:"));

            Logs.LogWarning("Link download failed: " + log);
            Notifications.SendFormat("red", "ERROR", error ?? "Nothing new was downloaded. It may already be in your library, or the video is over 15 minutes long.");
        }
        #endregion
        public static void PlaySoundboardSound(object file, string hash, bool loopAudio, bool bind)
        {
            bool[] bindings = {
                rightPrimary,
                rightSecondary,
                leftPrimary,
                leftSecondary,
                leftGrab,
                rightGrab,
                leftTrigger > 0.5f,
                rightTrigger > 0.5f,
                leftJoystickClick,
                rightJoystickClick
            };

            bool shouldPlay = true;
            if (bind && BindMode > 0)
            {
                bool bindPressed = bindings[BindMode - 1];
                shouldPlay = bindPressed && !lastBindPressed;
                lastBindPressed = bindPressed;
            }

            if (!shouldPlay)
                return;

            void Play(AudioClip clip)
            {
                if (clip == null)
                    return;

                if (!Audio.activeSounds.ContainsKey(hash))
                {
                    if (VoiceRecorder.enabled && Networking.InRoom)
                    {
                        var id = Voices.Get().AudioClip(clip, false);
                        Audio.activeSounds[hash] = new Audio.SoundData { Clip = id, AudioClip = clip };
                    }
                }

                var clips = Voices.Get().AudioClips;
                var keys = Audio.activeSounds.Keys.ToList();
            }

            if (file is string filePath)
                LoadSoundFromFile(filePath, Play);
            else if (file is OnlineSound online)
                LoadOnlineAudio(online.Url, Play);
            else if (file is AudioClip audioClip)
                Play(audioClip);
        }
        public static void StopSoundboardSound(string hash)
        {
            if (Audio.activeSounds.Any())
            {
                if (Audio.activeSounds.ContainsKey(hash))
                {
                    if (VoiceRecorder.enabled)
                        Voices.Get().StopAudioClip(Audio.activeSounds[hash].Clip);
                    Audio.activeSounds.Remove(hash);
                }
            }
        }
        private static readonly Dictionary<string, bool> bindHeld = new Dictionary<string, bool>();

        private static bool BindPressed() => BindMode > 0 && (new[] {
            rightPrimary, rightSecondary, leftPrimary, leftSecondary, leftGrab, rightGrab,
            leftTrigger > 0.5f, rightTrigger > 0.5f, leftJoystickClick, rightJoystickClick
        })[BindMode - 1];

        // Runs every frame while the sound is armed. Each sound tracks its own press so several can share one binding.
        public static void PrepareModernBindAudio(object source, string hash)
        {
            bool pressed = BindPressed();
            bindHeld.TryGetValue(hash, out bool wasPressed);
            bindHeld[hash] = pressed;

            if (!pressed || wasPressed)
                return;

            // A clip that already ended is still listed as active until it is stopped, so clear it before deciding
            if (Audio.activeSounds.TryGetValue(hash, out Audio.SoundData data) && data.Clip != null && !data.Clip.Looping && data.Clip.CurrentTime >= data.Clip.Length)
                StopSoundboardSound(hash);

            if (OverlapAudio)
                PlaySource(source);
            else if (Audio.activeSounds.ContainsKey(hash))
                StopSoundboardSound(hash);
            else
                PlaySoundboardSound(source, hash, LoopAudio, false);
        }

        public static void PrepareBindAudio(object source)
        {
            bool[] bindings = {
                rightPrimary,
                rightSecondary,
                leftPrimary,
                leftSecondary,
                leftGrab,
                rightGrab,
                leftTrigger > 0.5f,
                rightTrigger > 0.5f,
                leftJoystickClick,
                rightJoystickClick
            };

            bool bindPressed = bindings[BindMode - 1];
            if (bindPressed && !lastBindPressed)
            {
                if (ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.SourceType == Recorder.InputSourceType.AudioClip)
                    Microphone.FixMicrophone();
                else
                    PlaySource(source);
            }
            lastBindPressed = bindPressed;
        }
        public static void OpenSoundFolder()
        {
            string filePath = GetGamePath() + $"/{PluginInfo.BaseDirectory}/Sounds";
            Files.Start(filePath);
        }
        public static void ApplySoundBindings(int index)
        {
            BindMode = index;
            CachedButtons.Clear(); // the sound buttons are built differently per binding mode
        }
    }
}
