/*
 * Vorx  Modules/Categories/Important.cs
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

using GorillaExtensions;
using HarmonyLib;
using Photon.Pun;
using Vorx.Backend;
using Vorx.Core;
using Vorx.Extensions;
using Vorx.Libraries.Audio;
using Vorx.Libraries.Controls;
using Vorx.Libraries.Core;
using Vorx.Libraries.DiscordRPC;
using Vorx.Libraries.DiscordRPC.Entities;
using Vorx.Libraries.Interface;
using Vorx.Patches.Events;
using Vorx.Patches.Terms;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.TextCore;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using Valve.Newtonsoft.Json;
using static Vorx.Extensions.GameObj;
using static Vorx.Frontend.Core;
using static Vorx.Frontend.Keyboard;
using static Vorx.Frontend.Prompts;
using static Vorx.Frontend.Resources.Fonts;
using static Vorx.Frontend.Settings;
using static Vorx.Libraries.Controls.Controllers;
using static Vorx.Modules.Manager;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace Vorx.Modules.Categories
{
    public static class Important
    {
        #region Types
        public class CustomRoomConfig
        {
            public string name;
            public bool isPublic;
            public byte size;
        }

        internal enum VirtualKeyCodes : uint
        {
            NEXT_TRACK = 0xB0,
            PREVIOUS_TRACK = 0xB1,
            PLAY_PAUSE = 0xB3,
        }
        #endregion

        #region Settings
        public static string oldId = "";

        public static Coroutine queueCoroutine;
        public static int reconnectDelay = 1;

        private static DiscordRpcClient discord;
        private static DateTime? startTime;
        private static DateTime? endTime;
        private static float updateTime;

        private static bool quickSongExists;
        private static Process quickSongServer;
        private static ClientWebSocket quickSongSocket;
        private static int quickSongPort;
        private static bool quickSongQuerying;

        private static Process mediaHelperProcess;
        private static readonly object mediaHelperLock = new object();
        private static string mediaHelperLatestLine;
        private static float mediaHelperRetryTime;
        private static bool iconLoaded;

        // Polls Windows' built-in media session API (SMTC) so media integration works without QuickSong.
        private const string MediaHelperScript = @"param([int]$ParentPid = 0)
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime]
$null = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties, Windows.Media.Control, ContentType=WindowsRuntime]
$null = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus, Windows.Media.Control, ContentType=WindowsRuntime]
$asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
function Await($op, $type) {
    $task = $asTaskGeneric.MakeGenericMethod($type).Invoke($null, @($op))
    $task.Wait(-1) | Out-Null
    $task.Result
}
$manager = $null
$ticks = 0
while ($true) {
    if ($ParentPid -gt 0 -and ($ticks % 8) -eq 0) {
        try { $null = [System.Diagnostics.Process]::GetProcessById($ParentPid) }
        catch { break }
    }
    $ticks++
    $result = @{ Title = ''; Artist = ''; StartTime = 0; EndTime = 0; ElapsedTime = 0; Status = 'Stopped'; ThumbnailBase64 = '' }
    try {
        if ($null -eq $manager) {
            $manager = Await ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]::RequestAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager])
        }
        $chosen = $null
        $chosenRank = 99
        foreach ($session in @($manager.GetSessions())) {
            $app = [string]$session.SourceAppUserModelId
            $info = $session.GetPlaybackInfo()
            $status = [string]$info.PlaybackStatus
            $isSpotify = $app -match 'Spotify'
            $isPlaying = $status -eq 'Playing'
            $rank = 3
            if ($isSpotify -and $isPlaying) { $rank = 0 }
            elseif ($isPlaying) { $rank = 1 }
            elseif ($isSpotify) { $rank = 2 }
            if ($rank -lt $chosenRank) {
                $chosenRank = $rank
                $chosen = $session
            }
        }
        if ($null -ne $chosen) {
            $props = Await ($chosen.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
            $timeline = $chosen.GetTimelineProperties()
            $info = $chosen.GetPlaybackInfo()
            $status = [string]$info.PlaybackStatus
            $start = [double]$timeline.StartTime.TotalSeconds
            $end = [double]$timeline.EndTime.TotalSeconds
            $position = [double]$timeline.Position.TotalSeconds
            if ($status -eq 'Playing') {
                $delta = ([DateTimeOffset]::Now - $timeline.LastUpdatedTime).TotalSeconds
                if ($delta -gt 0 -and $delta -lt 3600) { $position += $delta }
            }
            if ($position -lt $start) { $position = $start }
            if ($end -gt $start -and $position -gt $end) { $position = $end }
            $result.Title = [string]$props.Title
            $result.Artist = [string]$props.Artist
            $result.StartTime = [Math]::Round($start, 3)
            $result.EndTime = [Math]::Round($end, 3)
            $result.ElapsedTime = [Math]::Round($position, 3)
            $result.Status = $status
        }
    } catch {
        $manager = $null
    }
    [Console]::Out.WriteLine(($result | ConvertTo-Json -Compress))
    [Console]::Out.Flush()
    Start-Sleep -Milliseconds 300
}
";

        public static string Title { get; private set; } = "Unknown";
        public static string Artist { get; private set; } = "Unknown";
        public static Texture2D Icon { get; private set; } = new Texture2D(2, 2);
        public static bool Paused { get; private set; } = true;

        public static float StartTime { get; private set; }
        public static float EndTime { get; private set; }
        public static float ElapsedTime { get; private set; }

        public static bool ValidData { get; private set; }

        private static float updateDataDelay;
        private static float inputDelay;

        private static GameObject mediaIcon;
        private static Material mediaIconMaterial;

        private static TextMeshPro mediaText;

        private static TMP_SpriteAsset _mediaSpriteSheet;

        // The sheet packs the image once, so it is only built after the image has downloaded.
        private static bool MediaSpriteImagesReady()
        {
            string url = $"{PluginInfo.ServerResourcePath}/Images/Mods/Important/pause.png";
            Libraries.Core.Assets.LoadTextureFromURL(url, "Images/Mods/Important/pause.png");
            return Libraries.Core.Assets.IsTextureReady(url);
        }
        public static TMP_SpriteAsset MediaSpriteSheet
        {
            get
            {
                if (_mediaSpriteSheet == null && MediaSpriteImagesReady())
                {
                    _mediaSpriteSheet = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                    _mediaSpriteSheet.name = "Vorx_SpriteSheet";

                    var textureList = new List<Texture2D>();
                    var spriteDataList = new List<(string name, int index)>();

                    void AddSprite(string name, Texture2D tex)
                    {
                        spriteDataList.Add((name, textureList.Count));
                        textureList.Add(tex);
                    }

                    AddSprite("Pause", Libraries.Core.Assets.LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Important/pause.png", $"Images/Mods/Important/pause.png"));

                    int maxSize = 512;
                    Texture2D spriteSheet = new Texture2D(maxSize, maxSize);
                    Rect[] rects = spriteSheet.PackTextures(textureList.ToArray(), 2, maxSize);

                    _mediaSpriteSheet.spriteSheet = spriteSheet;
                    _mediaSpriteSheet.material = new Material(GameObj.FindShader("TextMeshPro/Sprite"))
                    {
                        mainTexture = spriteSheet
                    };

                    _mediaSpriteSheet.spriteInfoList = new List<TMP_Sprite>();
                    Traverse.Create(_mediaSpriteSheet).Field("m_Version").SetValue("1.1.0");

                    _mediaSpriteSheet.spriteGlyphTable.Clear();
                    for (int i = 0; i < spriteDataList.Count; i++)
                    {
                        var rect = rects[i];

                        var glyph = new TMP_SpriteGlyph
                        {
                            index = (uint)i,
                            metrics = new GlyphMetrics(
                                width: rect.width * spriteSheet.width,
                                height: rect.height * spriteSheet.height,
                                bearingX: -(rect.width * spriteSheet.width) / 2f,
                                bearingY: rect.height * spriteSheet.height * 0.8f,
                                advance: rect.width * spriteSheet.width
                            ),
                            glyphRect = new GlyphRect(
                                x: (int)(rect.x * spriteSheet.width),
                                y: (int)(rect.y * spriteSheet.height),
                                width: (int)(rect.width * spriteSheet.width),
                                height: (int)(rect.height * spriteSheet.height)
                            ),
                            scale = 1f,
                            atlasIndex = 0
                        };
                        _mediaSpriteSheet.spriteGlyphTable.Add(glyph);
                    }

                    _mediaSpriteSheet.spriteCharacterTable.Clear();
                    for (int i = 0; i < spriteDataList.Count; i++)
                    {
                        var (name, _) = spriteDataList[i];

                        var character = new TMP_SpriteCharacter(0xFFFE, _mediaSpriteSheet.spriteGlyphTable[i])
                        {
                            name = name,
                            scale = 1f,
                            glyphIndex = (uint)i
                        };
                        _mediaSpriteSheet.spriteCharacterTable.Add(character);
                    }

                    _mediaSpriteSheet.UpdateLookupTables();
                }
                return _mediaSpriteSheet;
            }
        }

#pragma warning disable CS0618 // Type or member is obsolete
        private static bool wasenabled = true;

        public static float zoomFOV = 35f;
        public static bool disableCameraZoom;

        private static bool reportMenuToggle;

        private static bool acceptedTOS;

        public static GameObject physicalQuitBox;

        private static float lastTime;

        private static Vector3? oldLocalPosition;

        public static bool lastTagLag;

        public static bool lastSteam;
        #endregion

        #region Methods
        public async static void CheckNewAcc()
        {
            await Task.Delay(10000);

            if (PhotonNetwork.LocalPlayer.UserId != oldId)
                playTime = 0f;
        }

        public static void RestartGame()
        {
            Preferences.Save();
            string logoLines = PluginInfo.Logo.Split(@"
")
                .Aggregate("", (current, line) => current + (Environment.NewLine + "echo      " + line));

            string restartScript = @"@echo off
title Vorx - Restarting Gorilla Tag
color 5

cls
echo." + logoLines + @"
echo.

echo Your game is restarting, please wait...
echo.

:WAIT_LOOP
tasklist /FI ""IMAGENAME eq Gorilla Tag.exe"" | find /I ""Gorilla Tag.exe"" >nul
if %ERRORLEVEL%==0 (
    timeout /t 1 >nul
    goto WAIT_LOOP
)

start steam://run/1533390
exit";

            string fileName = $"{PluginInfo.BaseDirectory}/RestartScript.bat";

            File.WriteAllText(fileName, restartScript);

            string filePath = Files.GetGamePath() + "/" + fileName;
            Files.Start(filePath);
            Application.Quit();
        }

        public static void OpenGorillaTagFolder()
        {
            string filePath = Assembly.GetExecutingAssembly().Location.Split("BepInEx\\")[0];
            Files.Start(filePath);
        }
        public static void DiscordRPC()
        {
            if (discord == null)
            {
                discord = new DiscordRpcClient("1436519874368114850")
                {
                    Logger = new Libraries.DiscordRPC.Logging.DiscordLogManager()
                };

                discord.Initialize();
            }

            if (Networking.InRoom)
            {
                endTime = null;

                if (startTime == null)
                    startTime = DateTime.UtcNow;
            }
            else
            {
                startTime = null;

                if (endTime == null)
                    endTime = DateTime.UtcNow;
            }

            if (Time.time > updateTime)
            {
                updateTime = Time.time + 1f;
                bool inRoom = Networking.InRoom;
                string roomName = inRoom ? Libraries.Networking.Rooms.DisplayRoomName(ManagerRegistry.NetworkSystem.RoomName) : "-";

                discord.SetPresence(new RichPresence
                {
                    Details = inRoom ? $"Playing {ManagerRegistry.GorillaGameManager.GameType().ToString().ToLower()}" : "Playing alone",
                    State = inRoom ? $"Room: {roomName} ({PhotonNetwork.PlayerList.Length}/{PhotonNetwork.CurrentRoom.MaxPlayers})" : "Not in a room",
                    Assets = new Libraries.DiscordRPC.Entities.Assets
                    {
                        LargeImageKey = "cone",
                        LargeImageText = "Vorx",
                        SmallImageKey = inRoom ? "online" : "offline",
                        SmallImageText = inRoom ? "Online" : "Offline"
                    },
                    Timestamps = inRoom ? new Timestamps
                    {
                        Start = startTime ?? endTime ?? DateTime.UtcNow
                    } : null,
                    Buttons = new[]
                    {
                        new Button
                        {
                            Label = "Discord Server",
                            Url = PluginInfo.DiscordInvite
                        },
                        new Button
                        {
                            Label = "Download",
                            Url = PluginInfo.GitMaster + "/"
                        }
                    }
                });
            }
        }

        public static void DisableDiscordRPC()
        {
            if (discord != null)
            {
                discord.ClearPresence();
                discord.Dispose();
                discord = null;
            }
        }
        public static void EnsureIntegrationProgram()
        {
            quickSongExists = File.Exists(Path.Combine(Files.GetGamePath(), PluginInfo.BaseDirectory, "QuickSong.exe"));
            if (!quickSongExists && !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Logs.LogError("Media Integration requires Windows media sessions or QuickSong.exe");
                Notifications.SendFormat("red", "ERROR", "Media Integration requires Windows media sessions.");
            }
        }

        private static string MediaHelperPath =>
            Path.Combine(Files.GetGamePath(), PluginInfo.BaseDirectory.Replace('/', Path.DirectorySeparatorChar), "VorxMediaHelper.ps1");

        private static void StartMediaHelper()
        {
            StopMediaHelper();

            try
            {
                string scriptPath = MediaHelperPath;
                string directory = Path.GetDirectoryName(scriptPath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllText(scriptPath, MediaHelperScript, new UTF8Encoding(false));

                string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
                if (!File.Exists(powershell))
                    powershell = "powershell.exe";

                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = powershell,
                    Arguments = $"-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\" -ParentPid {Process.GetCurrentProcess().Id}",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8
                };

                Process process = Process.Start(startInfo);
                if (process == null)
                {
                    Logs.LogError("Could not start the built-in media helper");
                    return;
                }

                mediaHelperProcess = process;

                Thread reader = new Thread(() => ReadMediaHelper(process))
                {
                    IsBackground = true,
                    Name = "Vorx Media Helper"
                };
                reader.Start();
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not start the built-in media helper: {e.Message}");
            }
        }

        private static void ReadMediaHelper(Process process)
        {
            try
            {
                string line;
                while ((line = process.StandardOutput.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    lock (mediaHelperLock)
                    {
                        if (ReferenceEquals(mediaHelperProcess, process))
                            mediaHelperLatestLine = line;
                    }
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        private static void StopMediaHelper()
        {
            Process process = mediaHelperProcess;
            mediaHelperProcess = null;
            lock (mediaHelperLock)
                mediaHelperLatestLine = null;

            if (process == null)
                return;

            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            try { process.Dispose(); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        // Picks a random port from the dynamic range that is free and not a round number.
        private static int FindQuickSongPort()
        {
            System.Random random = new System.Random();
            for (int i = 0; i < 100; i++)
            {
                int port = random.Next(49152, 65536);
                if (port % 100 == 0)
                    continue;

                try
                {
                    TcpListener probe = new TcpListener(IPAddress.Loopback, port);
                    probe.Start();
                    probe.Stop();
                    return port;
                }
                catch (SocketException) { }
            }

            return 0;
        }

        public static void StartQuickSongServer()
        {
            StopQuickSongServer();

            quickSongPort = FindQuickSongPort();
            if (quickSongPort == 0)
            {
                Logs.LogError("Could not find a free port for QuickSong");
                return;
            }

            try
            {
                quickSongServer = Process.Start(new ProcessStartInfo
                {
                    FileName = $"{Files.GetGamePath()}/{PluginInfo.BaseDirectory}/QuickSong.exe",
                    Arguments = $"-server {quickSongPort}",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not start QuickSong: {e.Message}");
            }
        }

        public static void StopQuickSongServer()
        {
            StopMediaHelper();

            try { quickSongSocket?.Dispose(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            quickSongSocket = null;

            try
            {
                if (quickSongServer != null && !quickSongServer.HasExited)
                    quickSongServer.Kill();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            quickSongServer = null;
        }

        private static async Task<string> QueryQuickSong(string option)
        {
            if (quickSongSocket == null || quickSongSocket.State != WebSocketState.Open)
            {
                quickSongSocket?.Dispose();
                quickSongSocket = new ClientWebSocket();
                await quickSongSocket.ConnectAsync(new Uri($"ws://localhost:{quickSongPort}/"), CancellationToken.None);
            }

            await quickSongSocket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(option)), WebSocketMessageType.Text, true, CancellationToken.None);

            byte[] buffer = new byte[16384];
            using MemoryStream reply = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await quickSongSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                reply.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            return Encoding.UTF8.GetString(reply.ToArray());
        }

        private static string ReadMediaString(Dictionary<string, object> data, string key)
        {
            if (data == null || !data.TryGetValue(key, out object value) || value == null)
                return "";
            return Convert.ToString(value) ?? "";
        }

        private static float ReadMediaFloat(Dictionary<string, object> data, string key)
        {
            if (data == null || !data.TryGetValue(key, out object value) || value == null)
                return 0f;
            try { return Convert.ToSingle(value); }
            catch (Exception swallowed) { Logs.Debug(swallowed); return 0f; }
        }

        private static void ApplyMediaData(Dictionary<string, object> data)
        {
            string title = ReadMediaString(data, "Title").Trim();
            string artist = ReadMediaString(data, "Artist").Trim();
            string status = ReadMediaString(data, "Status");

            Title = title.Length > 0 ? title : "Unknown";
            Artist = artist.Length > 0 ? artist : "Unknown";
            StartTime = ReadMediaFloat(data, "StartTime");
            EndTime = ReadMediaFloat(data, "EndTime");
            ElapsedTime = ReadMediaFloat(data, "ElapsedTime");
            Paused = !string.Equals(status, "Playing", StringComparison.OrdinalIgnoreCase);
            ValidData = title.Length > 0 && !string.Equals(title, "Unknown", StringComparison.OrdinalIgnoreCase);

            string thumbnail = ReadMediaString(data, "ThumbnailBase64");
            iconLoaded = false;
            if (thumbnail.Length > 0)
            {
                try { iconLoaded = Icon.LoadImage(Convert.FromBase64String(thumbnail)); }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        private static void UpdateDataFromHelper()
        {
            string output;
            lock (mediaHelperLock)
                output = mediaHelperLatestLine;

            if (string.IsNullOrEmpty(output))
                return;

            try
            {
                Dictionary<string, object> data = JsonConvert.DeserializeObject<Dictionary<string, object>>(output);
                if (data != null)
                    ApplyMediaData(data);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static async Task UpdateDataAsync()
        {
            if (quickSongQuerying)
                return;

            quickSongQuerying = true;

            try
            {
                string output = await QueryQuickSong("-all");
                Dictionary<string, object> data = JsonConvert.DeserializeObject<Dictionary<string, object>>(output);
                if (data != null)
                    ApplyMediaData(data);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
            finally
            {
                quickSongQuerying = false;
            }
        }

        private static IEnumerator UpdateDataCoroutine(float delay = 0f)
        {
            yield return new WaitForSeconds(delay);

            _ = UpdateDataAsync();
            yield return null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, CallingConvention = CallingConvention.StdCall)]
        internal static extern void keybd_event(uint bVk, uint bScan, uint dwFlags, uint dwExtraInfo);
        internal static void SendKey(VirtualKeyCodes virtualKeyCode) => keybd_event((uint)virtualKeyCode, 0, 0, 0);

        public static void RedeemAllShinyRocks() =>
            Coroutines.instance.StartCoroutine(RedeemShinyRocks());

        public static void PreviousTrack()
        {
            if (quickSongExists)
                Coroutines.instance.StartCoroutine(UpdateDataCoroutine(0.1f));
            updateDataDelay = 0f;
            ElapsedTime = 0f;
            SendKey(VirtualKeyCodes.PREVIOUS_TRACK);
        }

        public static void PauseTrack()
        {
            Paused = !Paused;
            updateDataDelay = 0f;
            SendKey(VirtualKeyCodes.PLAY_PAUSE);
        }

        public static void SkipTrack()
        {
            if (quickSongExists)
                Coroutines.instance.StartCoroutine(UpdateDataCoroutine(0.1f));
            updateDataDelay = 0f;
            ElapsedTime = 0f;
            SendKey(VirtualKeyCodes.NEXT_TRACK);
        }

        public static void MediaIntegration()
        {
            bool usingHelper = !quickSongExists && RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

            if (quickSongExists || usingHelper)
            {
                if (usingHelper)
                {
                    if (mediaHelperProcess == null || mediaHelperProcess.HasExited)
                    {
                        if (Time.time >= mediaHelperRetryTime)
                        {
                            mediaHelperRetryTime = Time.time + 5f;
                            StartMediaHelper();
                        }
                    }

                    if (Time.time > updateDataDelay)
                    {
                        updateDataDelay = Time.time + 0.25f;
                        UpdateDataFromHelper();
                    }
                }
                else
                {
                    if (quickSongServer == null || quickSongServer.HasExited)
                    {
                        StartQuickSongServer();
                        updateDataDelay = Time.time + 1f;
                    }

                    if (Time.time > updateDataDelay)
                    {
                        updateDataDelay = Time.time + 5f;
                        Coroutines.instance.StartCoroutine(UpdateDataCoroutine());
                    }
                }

                if (mediaIcon == null)
                {
                    mediaIcon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(mediaIcon.GetComponent<Collider>());

                    if (mediaIconMaterial == null)
                        mediaIconMaterial = new Material(Libraries.Core.Assets.LoadAsset<Shader>("Chams"));

                    mediaIcon.GetComponent<Renderer>().material = mediaIconMaterial;
                }

                mediaIcon.transform.localScale = new Vector3(0.25f, 0.25f, 0.01f) * References.LocalRig.scaleFactor;
                mediaIcon.transform.position = References.HeadCollider.transform.TransformPoint(new Vector3(-0.5f, 0.2f, 1f));
                mediaIcon.transform.LookAt(References.HeadCollider.transform.position);

                if (mediaText == null)
                {
                    GameObject textHolder = new GameObject("Vorx_MediaText");

                    TextMeshPro text = textHolder.GetOrAddComponent<TextMeshPro>();
                    text.color = Color.white;
                    text.fontSize = 0.75f;
                    text.fontStyle = activeFontStyle;
                    text.font = activeFont;
                    text.alignment = TextAlignmentOptions.Left;
                    text.spriteAsset = MediaSpriteSheet;
                    text.margin = new Vector4(0.5f, 0, 0, 0);

                    if (text != null && text.fontMaterial != null)
                        text.fontMaterial.shader = Extensions.TextMeshPro.TmpShader;

                    mediaText = text;
                }

                mediaText.transform.localScale = Vector3.one * References.LocalRig.scaleFactor;
                mediaText.transform.position = References.HeadCollider.transform.TransformPoint(new Vector3(-0.35f, 0.2f, 1f));
                mediaText.transform.LookAt(References.MainCamera.transform.position);
                mediaText.transform.Rotate(0f, 180f, 0f);
                mediaText.transform.position += mediaText.transform.right * mediaText.bounds.size.x;

                FollowMenuSettings(mediaText);

                float clampedElapsed = Mathf.Clamp(ElapsedTime, StartTime, EndTime);
                mediaText.text =
                    $@"{Artist} - {Title}
{(Paused ? "  <sprite name=\"Pause\"> " : "")}{Mathf.Floor(clampedElapsed / 60)}:{Mathf.Floor(clampedElapsed % 60):00} - {Mathf.Floor(EndTime / 60)}:{Mathf.Floor(EndTime % 60):00}";

                if (!Paused)
                    ElapsedTime += Time.deltaTime;

                if (Time.time > inputDelay)
                {
                    if (Mathf.Abs(leftJoystick.x) > 0.5f)
                    {
                        inputDelay = Time.time + 0.5f;
                        Sounds.Play(Sounds.DefaultSounds["Button"]);

                        if (leftJoystick.x > 0f)
                            SkipTrack();
                        else
                            PreviousTrack();
                    }

                    if (leftJoystickClick)
                    {
                        inputDelay = Time.time + 0.5f;
                        Sounds.Play(Sounds.DefaultSounds["Button"]);

                        PauseTrack();
                    }
                }

                Texture2D targetIcon = Icon == null || !ValidData || !iconLoaded ? null : Icon;
                Renderer icon = mediaIcon.GetComponent<Renderer>();

                bool showIcon = targetIcon != null;
                if (icon.enabled != showIcon)
                    icon.enabled = showIcon;

                if (showIcon && icon.material.GetTexture("_MainTex") != targetIcon)
                    icon.material.SetTexture("_MainTex", targetIcon);
            }
        }

        public static void DisableMediaIntegration()
        {
            quickSongExists = false;
            StopQuickSongServer();

            Title = "Unknown";
            Artist = "Unknown";
            StartTime = 0f;
            EndTime = 0f;
            ElapsedTime = 0f;
            Paused = true;
            ValidData = false;
            iconLoaded = false;

            if (mediaIcon != null)
                Object.Destroy(mediaIcon);

            if (mediaText != null)
                Object.Destroy(mediaText.gameObject);

            mediaIcon = null;
            mediaText = null;
        }

        public static void EnableFPC()
        {
            if (TPC != null)
                wasenabled = TPC.gameObject.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled;
        }
        public static void MoveFPC()
        {
            if (TPC != null)
            {
                if (menu != null && !XRSettings.isDeviceActive)
                    return;

                float FOV = 90f;
                bool zooming = !disableCameraZoom && UnityEngine.InputSystem.Keyboard.current.cKey.isPressed;
                if (zooming)
                {
                    Vector2 scroll = Mouse.current.scroll.ReadValue();
                    zoomFOV += -scroll.y * 5f;
                    zoomFOV = Mathf.Clamp(zoomFOV, 10f, 90f);
                    TPC.fieldOfView = Mathf.Lerp(TPC.fieldOfView, zoomFOV, 0.1f);
                }
                else
                {
                    zoomFOV = 35f;
                    TPC.fieldOfView = Mathf.Lerp(TPC.fieldOfView, FOV, 0.1f);
                }
                TPC.gameObject.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled = false;
                TPC.gameObject.transform.position = zooming ? Vector3.Lerp(TPC.transform.position, References.HeadCollider.transform.position, 0.1f) : References.HeadCollider.transform.position;
                TPC.gameObject.transform.rotation = Quaternion.Lerp(TPC.transform.rotation, References.HeadCollider.transform.rotation, 0.075f);
            }
        }

        public static void DisableFPC()
        {
            if (TPC != null)
            {
                TPC.GetComponent<Camera>().fieldOfView = 60f;
                TPC.gameObject.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled = wasenabled;
            }
        }
#pragma warning restore CS0618 // Type or member is obsolete

        public static void ForceEnableHands(bool enabled = true)
        {
            if (!XRSettings.isDeviceActive)
                return;

            ManagerRegistry.ConnectedControllerHandler.overrideLeftEnable = enabled;
            ManagerRegistry.ConnectedControllerHandler.overrideRightEnable = enabled;
            ManagerRegistry.ConnectedControllerHandler.UpdateControllerStates();
        }
        public static void OculusReportMenu()
        {
            if (leftPrimary && !reportMenuToggle)
            {
                GorillaMetaReport metaReporting = GetObject("Miscellaneous Scripts").transform.Find("MetaReporting").GetComponent<GorillaMetaReport>();
                metaReporting.gameObject.SetActive(true);
                metaReporting.enabled = true;

                metaReporting.StartOverlay();
            }
            reportMenuToggle = leftPrimary;
        }
        public static void AcceptTOS()
        {
            try
            {
                GameObject RoomObject = GetObject("Miscellaneous Scripts/PrivateUIRoom_HandRays");
                if (RoomObject == null)
                    return;

                HandRayController HandRayController = RoomObject.GetComponent<HandRayController>();
                PrivateUIRoom PrivateUIRoom = RoomObject.GetComponent<PrivateUIRoom>();

                if (!acceptedTOS && PrivateUIRoom.inOverlay)
                {
                    HandRayController.DisableHandRays();

                    PrivateUIRoom.StopOverlay();
                    PrivateUIRoom.overlayForcedSources = 0;
                    if (!TermsOfService.enabled)
                    {
                        References.Tagger.tapHapticStrength = 0.5f;
                        GorillaSnapTurn.LoadSettingsFromCache();
                        TermsOfService.enabled = true;
                    }

                    acceptedTOS = true;
                }

                if (RoomObject.activeSelf)
                    RoomObject.SetActive(false);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static IEnumerator RedeemShinyRocks()
        {
            Task<GetPlayerData_Data> newSessionDataTask = KIDManager.TryGetPlayerData(true);

            while (!newSessionDataTask.IsCompleted)
                yield return null;
            if (newSessionDataTask.IsFaulted)
                Notifications.SendFormat("red", "ERROR", "Failed to redeem shiny rocks.");

            GetPlayerData_Data newSessionData = newSessionDataTask.Result;
            if (newSessionData.responseType == GetSessionResponseType.NOT_FOUND)
            {
                Task optInTask = KIDManager.Server_OptIn();

                while (!optInTask.IsCompleted)
                    yield return null;
                if (optInTask.IsFaulted)
                    Notifications.SendFormat("red", "ERROR", "Failed to redeem shiny rocks.");

                Notifications.SendFormat("green", "SUCCESS", "Successfully redeemed shiny rocks!");
                ManagerRegistry.CosmeticsController.GetCurrencyBalance();
            }
            else
                Notifications.SendFormat("red", "ERROR", "You have already redeemed the shiny rocks.");
            yield break;
        }

        public static void JoinDiscord() =>
            Files.OpenURL(PluginInfo.DiscordInvite);

        public static void OpenExternalWebPage() =>
            PromptText("Enter the web page URL you want to open. Leave it blank to open the Vorx GitHub page.", () => OpenExternalWebPageUrl(keyboardInput), null, "Open", "Cancel");

        private static void OpenExternalWebPageUrl(string input)
        {
            string url = (input ?? "").Trim();
            if (url.Length == 0)
                url = PluginInfo.GitMaster;
            else if (!url.Contains("://"))
                url = "https://" + url;

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || string.IsNullOrWhiteSpace(uri.Host))
            {
                Notifications.SendFormat("red", "WEB", "That is not a valid http or https web page URL.");
                return;
            }

            try
            {
                Files.OpenURL(uri.AbsoluteUri);
                Notifications.SendFormat("green", "WEB", "Opening the web page in your browser.");
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                Notifications.SendFormat("red", "WEB", "Could not open the web page.");
            }
        }

        public static void CopyPlayerPosition()
        {
            string text = "Body\n";
            Transform p = References.BodyCollider.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);\n\n";

            text += "Head\n";
            p = References.HeadCollider.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);\n\n";

            text += "Left Hand\n";
            p = References.LocalRig.leftHand.rigTarget.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);\n\n";

            text += "Right Hand\n";
            p = References.LocalRig.rightHand.rigTarget.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);";

            GUIUtility.systemCopyBuffer = text;
        }
        public static void PhysicalQuitbox()
        {
            GameObject quitBox = GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/QuitBox");
            physicalQuitBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            physicalQuitBox.transform.position = quitBox.transform.position;
            physicalQuitBox.transform.rotation = quitBox.transform.rotation;
            physicalQuitBox.transform.localScale = quitBox.transform.localScale;
            physicalQuitBox.GetComponent<Renderer>().material = CustomBoards.BoardMaterial;

            quitBox.SetActive(false);
        }

        public static void DisablePhysicalQuitbox()
        {
            Object.Destroy(physicalQuitBox);
            GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/QuitBox").SetActive(true);
        }

        public static void BlockOnMute()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal() && rig.rigContainer.IsMuted)
                    Settings.BlockPlayer(rig);
                else
                    if (Settings.Blocked.Contains(rig))
                    Settings.UnblockPlayer(rig);
            }
        }
        public static void CapFPS(int fps)
        {
            float targetDelta = 1f / fps;
            float elapsed = Time.realtimeSinceStartup - lastTime;

            if (elapsed < targetDelta)
            {
                int sleepMs = Mathf.FloorToInt((targetDelta - elapsed) * 1000);
                if (sleepMs > 0)
                    Thread.Sleep(sleepMs);
            }

            lastTime = Time.realtimeSinceStartup;
        }

        public static void UncapFPS()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = int.MaxValue;
        }
        public static bool movePCHandsWithClick;

        public static void PCButtonClick()
        {
            if (Mouse.current.leftButton.isPressed)
            {
                Ray ray = TPC.ScreenPointToRay(Mouse.current.position.ReadValue());
                bool hit = Physics.Raycast(ray, out var Ray, 512f, NoInvisLayerMask());

                oldLocalPosition ??= References.Tagger.rightHandTriggerCollider.transform.localPosition;
                References.Tagger.rightHandTriggerCollider.GetComponent<TransformFollow>().enabled = false;
                References.Tagger.rightHandTriggerCollider.transform.position = Ray.point;

                if (movePCHandsWithClick && hit)
                    References.LocalRig.rightHand.rigTarget.position = Ray.point;
            }
            else
            {
                if (oldLocalPosition != null)
                {
                    References.Tagger.rightHandTriggerCollider.transform.localPosition = oldLocalPosition.Value;
                    oldLocalPosition = null;
                }
                References.Tagger.rightHandTriggerCollider.GetComponent<TransformFollow>().enabled = true;
            }
        }

        public static void DisablePCButtonClick()
        {
            if (oldLocalPosition != null)
            {
                References.Tagger.rightHandTriggerCollider.transform.localPosition = oldLocalPosition.Value;
                oldLocalPosition = null;
            }
        }

        public static void PCControllerEmulation()
        {
            bool rightPrimary = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.RightPrimaryButton]);
            bool rightSecondary = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.RightSecondaryButton]);
            bool leftPrimary = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.LeftPrimaryButton]);
            bool leftSecondary = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.LeftSecondaryButton]);
            bool leftGrip = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.LeftGrip]);
            bool rightGrip = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.RightGrip]);
            bool leftTrigger = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.LeftTrigger]);
            bool rightTrigger = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.RightTrigger]);

            References.InputPoller.rightControllerPrimaryButton |= rightPrimary;
            References.InputPoller.rightControllerSecondaryButton |= rightSecondary;
            References.InputPoller.leftControllerPrimaryButton |= leftPrimary;
            References.InputPoller.leftControllerSecondaryButton |= leftSecondary;
            References.InputPoller.leftGrab |= leftGrip;
            References.InputPoller.leftControllerGripFloat += leftGrip ? 1f : 0f;
            References.InputPoller.rightGrab |= rightGrip;
            References.InputPoller.rightControllerGripFloat += rightGrip ? 1f : 0f;
            References.InputPoller.leftControllerTriggerButton |= leftTrigger;
            References.InputPoller.leftControllerIndexFloat += leftTrigger ? 1f : 0f;
            References.InputPoller.rightControllerTriggerButton |= rightTrigger;
            References.InputPoller.rightControllerIndexFloat += rightTrigger ? 1f : 0f;
        }

        private static readonly int[] ChristmasLightIndexes = { 3, 4, 5, 18, 19, 28, 30 };

        private static void SetChristmasLights(bool active)
        {
            try
            {
                var lights = GetObject("Environment Objects/LocalObjects_Prefab/Forest").transform.Children()
                    .Where(child => child.name.StartsWith("UnityTempFile"))
                    .ToList();

                foreach (int index in ChristmasLightIndexes)
                    if (index < lights.Count)
                        lights[index].SetActive(active);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void DisableChristmasLights() => SetChristmasLights(false);

        public static void EnableChristmasLights() => SetChristmasLights(true);

        public static void DisableAprilFoolsFX()
        {
            try
            {
                AprilFoolsGravityFX[] gravityFxManagerThingies = GetAllType<AprilFoolsGravityFX>();

                foreach (AprilFoolsGravityFX gravityFxManager in gravityFxManagerThingies)
                {
                    gravityFxManager.BackToNormal();
                    gravityFxManager.Destroy();
                }

                GravityFXToggle.enabled = true;
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void EnableAprilFoolsFX()
        {
            try
            {
                GravityFXToggle.enabled = false;
                new GameObject().AddComponent<AprilFoolsGravityFX>().Start();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void ConnectToRegion(string region)
        {
            string currentRegion = PhotonNetwork.CloudRegion;
            if (!string.IsNullOrEmpty(currentRegion))
                currentRegion = currentRegion.Replace("/*", "");

            if (currentRegion != region)
                PhotonNetwork.ConnectToRegion(region);

            ManagerRegistry.NetworkSystem.currentRegionIndex = Array.IndexOf(ManagerRegistry.NetworkSystem.regionNames, region);

            NetworkSystemPUN punNetwork = (NetworkSystemPUN)ManagerRegistry.NetworkSystem;
            for (int i = 0; i < punNetwork.regionData.Length; i++)
            {
                NetworkRegionInfo regionInfo = punNetwork.regionData[i];
                regionInfo.pingToRegion = Array.IndexOf(ManagerRegistry.NetworkSystem.regionNames, regionInfo) == i ? 0 : 9999;
            }
        }
        #endregion
    }
}
