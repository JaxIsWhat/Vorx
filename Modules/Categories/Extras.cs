/*
 * Vorx  Modules/Categories/Extras.cs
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

using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vorx.Core;
using Vorx.Libraries.Audio;
using Vorx.Libraries.Controls;
using Vorx.Libraries.Interface;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Vorx.Modules.Categories
{
    public static class Extras
    {
        #region HUD Overlays

        private static readonly HashSet<string> activeHud = new HashSet<string>();
        private static float nextHudUpdateTime;

        public static void EnableHud(string key)
        {
            if (string.IsNullOrEmpty(key))
                return;

            activeHud.Add(key);
            nextHudUpdateTime = 0f;
            string value = GetHudValue(key);
            if (value != null)
                Notifications.information[key] = value;
        }

        public static void DisableHud(string key)
        {
            if (string.IsNullOrEmpty(key))
                return;

            activeHud.Remove(key);
            Notifications.information.Remove(key);
        }

        public static void UpdateHud()
        {
            if (activeHud.Count == 0)
                return;

            if (Time.unscaledTime < nextHudUpdateTime)
                return;

            nextHudUpdateTime = Time.unscaledTime + 0.05f;

            foreach (string key in activeHud)
            {
                string value = GetHudValue(key);
                if (value == null)
                    continue;

                if (!Notifications.information.TryGetValue(key, out string existing) || existing != value)
                    Notifications.information[key] = value;
            }
        }

        private static string GetHudValue(string key)
        {
            switch (key)
            {
                case "HUD FPS":
                    return Mathf.RoundToInt(1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString();
                case "HUD Frame":
                    return (Time.unscaledDeltaTime * 1000f).ToString("0.0") + " ms";
                case "HUD Ping":
                    return PhotonNetwork.InRoom ? PhotonNetwork.GetPing() + " ms" : "Offline";
                case "HUD Room":
                    return GetRoomName() ?? "Not in room";
                case "HUD Players":
                    return PhotonNetwork.InRoom ? PhotonNetwork.PlayerList.Length.ToString() : "0";
                case "HUD Max":
                    return PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null ? PhotonNetwork.CurrentRoom.MaxPlayers.ToString() : "-";
                case "HUD Clock":
                    return DateTime.Now.ToString("h:mm:ss tt");
                case "HUD Date":
                    return DateTime.Now.ToString("MMM d, yyyy");
                case "HUD Uptime":
                    return FormatDuration(GetSessionUptime());
                case "HUD Position":
                {
                    var rig = References.LocalRig;
                    if (rig != null)
                        return FormatVector(rig.transform.position);
                    if (References.HeadCollider != null)
                        return FormatVector(References.HeadCollider.transform.position);
                    return "Unavailable";
                }
                case "HUD Velocity":
                {
                    Rigidbody body = References.Rigidbody;
                    return body != null ? body.linearVelocity.magnitude.ToString("0.0") + " m/s" : "0.0 m/s";
                }
                case "HUD Scale":
                    return GetPlayerScale().ToString("0.00") + "x";
                case "HUD Scene":
                    return SceneManager.GetActiveScene().name;
                case "HUD Master":
                    return PhotonNetwork.InRoom && PhotonNetwork.MasterClient != null ? PhotonNetwork.MasterClient.NickName : "-";
                case "HUD Hands":
                    SampleHandMotion();
                    return $"L {leftHandSpeed:0.0} / R {rightHandSpeed:0.0} m/s";
                case "HUD Platform":
                    return Application.platform.ToString();
                case "HUD Version":
                    return PluginInfo.Version;
                case "HUD Mods":
                    return GetEnabledModCount().ToString();
                default:
                    return null;
            }
        }

        #endregion

        #region Local Visuals

        private enum VisualType
        {
            Marker,
            Light,
            Trail,
            Beam,
            LookRay,
            HandConnection,
            Axes
        }

        private sealed class VisualEntry
        {
            public string key;
            public VisualType type;
            public GameObject go;
            public GameObject marker;
            public Renderer renderer;
            public LineRenderer line;
            public TrailRenderer trail;
            public Light light;
            public Material material;
            public Material[] materials;
            public LineRenderer[] lines;
            public float baseSize;
            public Color color;
        }

        private static readonly Dictionary<string, VisualEntry> visuals = new Dictionary<string, VisualEntry>();
        private static GameObject visualRoot;
        private static int lastVisualFrame = -1;

        private static int sampledMotionFrame = -1;
        private static bool hasHandPositions;
        private static float lastMotionSampleTime;
        private static Vector3 lastLeftHandPosition;
        private static Vector3 lastRightHandPosition;
        private static Vector3 leftHandVelocity;
        private static Vector3 rightHandVelocity;
        private static float leftHandSpeed;
        private static float rightHandSpeed;

        public static void EnableVisual(string key)
        {
            if (string.IsNullOrEmpty(key) || visuals.ContainsKey(key))
                return;

            switch (key)
            {
                case "headMarker":
                    CreateMarker(key, new Color(1f, 0.95f, 0.4f, 1f), 0.2f);
                    break;
                case "leftHandMarker":
                    CreateMarker(key, new Color(0.35f, 0.75f, 1f, 1f), 0.11f);
                    break;
                case "rightHandMarker":
                    CreateMarker(key, new Color(1f, 0.45f, 0.35f, 1f), 0.11f);
                    break;
                case "bodyMarker":
                    CreateMarker(key, new Color(0.45f, 1f, 0.55f, 1f), 0.28f);
                    break;
                case "footMarker":
                    CreateMarker(key, new Color(0.75f, 0.5f, 1f, 1f), 0.14f);
                    break;
                case "leftHandTrail":
                    CreateTrail(key, new Color(0.35f, 0.75f, 1f, 0.9f));
                    break;
                case "rightHandTrail":
                    CreateTrail(key, new Color(1f, 0.45f, 0.35f, 0.9f));
                    break;
                case "headLight":
                    CreateLight(key, new Color(1f, 0.98f, 0.9f, 1f), 6f, 2.2f);
                    break;
                case "rightHandLight":
                    CreateLight(key, new Color(1f, 0.8f, 0.45f, 1f), 4.5f, 2f);
                    break;
                case "leftVelocityBeam":
                    CreateLine(key, new Color(0.35f, 0.75f, 1f, 1f), 0.025f, VisualType.Beam);
                    break;
                case "rightVelocityBeam":
                    CreateLine(key, new Color(1f, 0.45f, 0.35f, 1f), 0.025f, VisualType.Beam);
                    break;
                case "lookRay":
                    CreateLine(key, new Color(1f, 0.95f, 0.35f, 1f), 0.015f, VisualType.LookRay);
                    break;
                case "handConnection":
                    CreateLine(key, new Color(0.8f, 0.65f, 1f, 1f), 0.015f, VisualType.HandConnection);
                    break;
                case "worldAxes":
                    CreateAxes(key);
                    break;
            }
        }

        public static void DisableVisual(string key)
        {
            if (string.IsNullOrEmpty(key))
                return;

            if (visuals.TryGetValue(key, out VisualEntry entry))
            {
                visuals.Remove(key);
                DestroyVisualEntry(entry);
            }

            if (visuals.Count == 0 && visualRoot != null)
            {
                Object.Destroy(visualRoot);
                visualRoot = null;
            }
        }

        public static void UpdateVisuals()
        {
            if (lastVisualFrame == Time.frameCount)
                return;

            lastVisualFrame = Time.frameCount;

            if (visuals.Count == 0)
                return;

            SampleHandMotion();

            var rig = References.LocalRig;
            Transform leftHand = References.LeftHand;
            Transform rightHand = References.RightHand;
            Transform head = References.HeadCollider != null ? References.HeadCollider.transform : null;
            if (head == null && rig != null)
                head = rig.head != null ? rig.head.rigTarget : null;

            Camera camera = References.MainCamera;
            float playerScale = GetPlayerScale();
            float visualScale = Mathf.Clamp(playerScale, 0.5f, 3f);

            foreach (KeyValuePair<string, VisualEntry> pair in visuals)
            {
                VisualEntry entry = pair.Value;
                if (entry == null || entry.go == null)
                    continue;

                switch (entry.type)
                {
                    case VisualType.Marker:
                    {
                        bool valid = TryGetMarkerPosition(entry.key, leftHand, rightHand, head, out Vector3 position);
                        if (entry.marker != null)
                        {
                            if (entry.marker.activeSelf != valid)
                                entry.marker.SetActive(valid);

                            if (valid)
                            {
                                entry.marker.transform.position = position;
                                entry.marker.transform.localScale = Vector3.one * (entry.baseSize * visualScale);
                            }
                        }
                        break;
                    }
                    case VisualType.Light:
                    {
                        Transform source = entry.key == "headLight" ? head : rightHand;
                        bool valid = source != null;
                        if (entry.light != null)
                        {
                            entry.light.enabled = valid;
                            if (valid)
                            {
                                Vector3 offset = entry.key == "headLight" ? Vector3.up * (0.08f * visualScale) : Vector3.zero;
                                entry.go.transform.position = source.position + offset;
                            }
                        }
                        break;
                    }
                    case VisualType.Trail:
                    {
                        Transform hand = entry.key == "leftHandTrail" ? leftHand : rightHand;
                        if (entry.trail != null)
                        {
                            bool valid = hand != null;
                            if (valid)
                            {
                                entry.go.transform.position = hand.position;
                                if (!entry.trail.enabled)
                                {
                                    entry.trail.Clear();
                                    entry.trail.enabled = true;
                                }
                            }
                            else if (entry.trail.enabled)
                            {
                                entry.trail.enabled = false;
                            }
                        }
                        break;
                    }
                    case VisualType.Beam:
                    {
                        bool isLeft = entry.key == "leftVelocityBeam";
                        Transform hand = isLeft ? leftHand : rightHand;
                        Vector3 velocity = isLeft ? leftHandVelocity : rightHandVelocity;
                        bool valid = hand != null;
                        if (entry.line != null)
                        {
                            entry.line.enabled = valid;
                            if (valid)
                            {
                                Vector3 direction = velocity.sqrMagnitude > 0.0001f
                                    ? velocity.normalized
                                    : (camera != null ? camera.transform.forward : Vector3.forward);
                                float length = Mathf.Clamp(0.25f + velocity.magnitude * 0.1f, 0.25f, 2.5f) * visualScale;
                                Vector3 start = hand.position;
                                entry.line.SetPosition(0, start);
                                entry.line.SetPosition(1, start + direction * length);
                            }
                        }
                        break;
                    }
                    case VisualType.LookRay:
                    {
                        if (entry.line != null)
                        {
                            bool valid = camera != null || head != null;
                            entry.line.enabled = valid;
                            if (valid)
                            {
                                Vector3 origin = camera != null ? camera.transform.position : head.position;
                                Vector3 forward = camera != null ? camera.transform.forward : head.forward;
                                if (forward.sqrMagnitude < 0.0001f)
                                    forward = Vector3.forward;
                                entry.line.SetPosition(0, origin + forward * 0.1f);
                                entry.line.SetPosition(1, origin + forward * (6f * visualScale));
                            }
                        }
                        break;
                    }
                    case VisualType.HandConnection:
                    {
                        if (entry.line != null)
                        {
                            bool valid = leftHand != null && rightHand != null;
                            entry.line.enabled = valid;
                            if (valid)
                            {
                                entry.line.SetPosition(0, leftHand.position);
                                entry.line.SetPosition(1, rightHand.position);
                            }
                        }
                        break;
                    }
                    case VisualType.Axes:
                    {
                        if (entry.lines != null)
                        {
                            for (int i = 0; i < entry.lines.Length; i++)
                            {
                                if (entry.lines[i] != null)
                                    entry.lines[i].enabled = true;
                            }
                        }
                        break;
                    }
                }
            }
        }

        private static VisualEntry CreateEntry(string key)
        {
            if (visualRoot == null)
            {
                visualRoot = new GameObject("Vorx_ExtrasVisuals");
                Object.DontDestroyOnLoad(visualRoot);
            }

            GameObject go = new GameObject("Vorx_Visual_" + key);
            go.transform.SetParent(visualRoot.transform, false);

            VisualEntry entry = new VisualEntry
            {
                key = key,
                go = go
            };
            visuals[key] = entry;
            return entry;
        }

        private static void DestroyVisualEntry(VisualEntry entry)
        {
            if (entry == null)
                return;

            if (entry.material != null)
            {
                Object.Destroy(entry.material);
                entry.material = null;
            }

            if (entry.materials != null)
            {
                for (int i = 0; i < entry.materials.Length; i++)
                {
                    if (entry.materials[i] != null)
                        Object.Destroy(entry.materials[i]);
                }
                entry.materials = null;
            }

            if (entry.go != null)
                Object.Destroy(entry.go);
        }

        private static void CreateMarker(string key, Color color, float size)
        {
            VisualEntry entry = CreateEntry(key);
            entry.type = VisualType.Marker;
            entry.color = color;
            entry.baseSize = size;

            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "Marker";
            marker.transform.SetParent(entry.go.transform, false);
            marker.transform.localScale = Vector3.one * size;

            Collider collider = marker.GetComponent<Collider>();
            if (collider != null)
                Object.Destroy(collider);

            MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                Material material = new Material(SolidShader());
                ApplyMaterialColor(material, color);
                renderer.material = material;

                entry.material = material;
                entry.renderer = renderer;
            }

            entry.marker = marker;
            entry.go.SetActive(true);
            marker.SetActive(false);
        }

        private static void CreateTrail(string key, Color color)
        {
            VisualEntry entry = CreateEntry(key);
            entry.type = VisualType.Trail;
            entry.color = color;

            TrailRenderer trail = entry.go.AddComponent<TrailRenderer>();
            Material material = new Material(LineShader());
            ApplyMaterialColor(material, color);

            trail.material = material;
            trail.time = 0.4f;
            trail.startWidth = 0.06f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.02f;
            trail.numCapVertices = 4;
            trail.numCornerVertices = 2;
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.autodestruct = false;
            trail.emitting = true;
            trail.Clear();
            trail.enabled = false;

            entry.trail = trail;
            entry.material = material;
        }

        private static void CreateLight(string key, Color color, float range, float intensity)
        {
            VisualEntry entry = CreateEntry(key);
            entry.type = VisualType.Light;
            entry.color = color;

            Light light = entry.go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.enabled = false;

            entry.light = light;
        }

        private static void CreateLine(string key, Color color, float width, VisualType type)
        {
            VisualEntry entry = CreateEntry(key);
            entry.type = type;
            entry.color = color;

            LineRenderer line = entry.go.AddComponent<LineRenderer>();
            Material material = new Material(LineShader());
            ApplyMaterialColor(material, color);

            ConfigureLine(line, material, color, width);
            line.enabled = false;

            entry.line = line;
            entry.material = material;
        }

        private static void CreateAxes(string key)
        {
            VisualEntry entry = CreateEntry(key);
            entry.type = VisualType.Axes;

            Color[] colors =
            {
                new Color(1f, 0.25f, 0.25f, 1f),
                new Color(0.3f, 1f, 0.35f, 1f),
                new Color(0.35f, 0.65f, 1f, 1f)
            };
            Vector3[] ends =
            {
                new Vector3(2f, 0f, 0f),
                new Vector3(0f, 2f, 0f),
                new Vector3(0f, 0f, 2f)
            };
            string[] names = { "X", "Y", "Z" };

            entry.lines = new LineRenderer[3];
            entry.materials = new Material[3];

            for (int i = 0; i < 3; i++)
            {
                GameObject lineGo = new GameObject("Axis" + names[i]);
                lineGo.transform.SetParent(entry.go.transform, false);

                LineRenderer line = lineGo.AddComponent<LineRenderer>();
                Material material = new Material(LineShader());
                ApplyMaterialColor(material, colors[i]);
                ConfigureLine(line, material, colors[i], 0.03f);
                line.SetPosition(0, Vector3.zero);
                line.SetPosition(1, ends[i]);

                entry.lines[i] = line;
                entry.materials[i] = material;
            }
        }

        private static void ConfigureLine(LineRenderer line, Material material, Color color, float width)
        {
            if (line == null)
                return;

            line.material = material;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = width;
            line.endWidth = width;
            line.startColor = color;
            line.endColor = color;
            line.numCapVertices = 4;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        private static Shader LineShader()
        {
            return Vorx.Extensions.GameObj.FindShader("GUI/Text Shader")
                ?? Vorx.Extensions.GameObj.FindShader("Sprites/Default")
                ?? Shader.Find("Sprites/Default");
        }

        private static Shader SolidShader()
        {
            return Vorx.Extensions.GameObj.FindShader("Universal Render Pipeline/Unlit")
                ?? Vorx.Extensions.GameObj.FindShader("Unlit/Color")
                ?? Vorx.Extensions.GameObj.FindShader("Sprites/Default")
                ?? Shader.Find("Sprites/Default");
        }

        private static void ApplyMaterialColor(Material material, Color color)
        {
            if (material == null)
                return;

            material.color = color;
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
            if (material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") == null)
                material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            if (material.HasProperty("_MainTex") && material.GetTexture("_MainTex") == null)
                material.SetTexture("_MainTex", Texture2D.whiteTexture);
        }

        private static bool TryGetMarkerPosition(string key, Transform leftHand, Transform rightHand, Transform head, out Vector3 position)
        {
            position = Vector3.zero;

            switch (key)
            {
                case "headMarker":
                    if (head != null)
                    {
                        position = head.position;
                        return true;
                    }
                    return false;
                case "leftHandMarker":
                    if (leftHand != null)
                    {
                        position = leftHand.position;
                        return true;
                    }
                    return false;
                case "rightHandMarker":
                    if (rightHand != null)
                    {
                        position = rightHand.position;
                        return true;
                    }
                    return false;
                case "bodyMarker":
                    if (References.BodyCollider != null)
                    {
                        position = References.BodyCollider.transform.TransformPoint(References.BodyCollider.center);
                        return true;
                    }
                    if (References.LocalRig != null)
                    {
                        position = References.LocalRig.transform.position + Vector3.up * (0.5f * Mathf.Clamp(GetPlayerScale(), 0.5f, 3f));
                        return true;
                    }
                    return false;
                case "footMarker":
                    if (References.LocalRig != null)
                    {
                        position = References.LocalRig.transform.position + Vector3.up * (0.05f * Mathf.Clamp(GetPlayerScale(), 0.5f, 3f));
                        return true;
                    }
                    if (head != null)
                    {
                        position = head.position - Vector3.up * (0.9f * Mathf.Clamp(GetPlayerScale(), 0.5f, 3f));
                        return true;
                    }
                    return false;
                default:
                    return false;
            }
        }

        private static void SampleHandMotion()
        {
            if (sampledMotionFrame == Time.frameCount)
                return;

            sampledMotionFrame = Time.frameCount;

            Transform leftHand = References.LeftHand;
            Transform rightHand = References.RightHand;
            bool valid = leftHand != null && rightHand != null;

            if (!valid)
            {
                hasHandPositions = false;
                leftHandVelocity = Vector3.zero;
                rightHandVelocity = Vector3.zero;
                leftHandSpeed = 0f;
                rightHandSpeed = 0f;
                return;
            }

            Vector3 leftPosition = leftHand.position;
            Vector3 rightPosition = rightHand.position;
            float now = Time.unscaledTime;

            if (!hasHandPositions)
            {
                hasHandPositions = true;
                lastLeftHandPosition = leftPosition;
                lastRightHandPosition = rightPosition;
                lastMotionSampleTime = now;
                leftHandVelocity = Vector3.zero;
                rightHandVelocity = Vector3.zero;
                leftHandSpeed = 0f;
                rightHandSpeed = 0f;
                return;
            }

            float deltaTime = now - lastMotionSampleTime;
            Vector3 previousLeft = lastLeftHandPosition;
            Vector3 previousRight = lastRightHandPosition;
            lastLeftHandPosition = leftPosition;
            lastRightHandPosition = rightPosition;
            lastMotionSampleTime = now;

            if (deltaTime <= 0.0001f || deltaTime > 0.5f)
            {
                leftHandVelocity = Vector3.zero;
                rightHandVelocity = Vector3.zero;
                leftHandSpeed = 0f;
                rightHandSpeed = 0f;
                return;
            }

            Vector3 instantLeft = (leftPosition - previousLeft) / deltaTime;
            Vector3 instantRight = (rightPosition - previousRight) / deltaTime;
            leftHandVelocity = Vector3.Lerp(leftHandVelocity, instantLeft, 0.45f);
            rightHandVelocity = Vector3.Lerp(rightHandVelocity, instantRight, 0.45f);
            leftHandSpeed = leftHandVelocity.magnitude;
            rightHandSpeed = rightHandVelocity.magnitude;
        }

        #endregion

        #region Local QoL Toggles

        private static bool fogSaved;
        private static bool savedFogValue;

        private static bool shadowsSaved;
        private static ShadowQuality savedShadowQuality;

        private static bool vSyncSaved;
        private static int savedVSyncCount;

        private static bool frameRateSaved;
        private static int savedTargetFrameRate;

        private static bool antiAliasingSaved;
        private static int savedAntiAliasing;

        private static bool lowerNearClip;
        private static bool nearClipSaved;
        private static float savedNearClip = 0.01f;

        private static bool extendFarClip;
        private static bool farClipSaved;
        private static float savedFarClip = 1000f;

        private static bool hideLocalRig;
        private static float nextHideRigScan;
        private static readonly List<HiddenRendererState> hiddenLocalRenderers = new List<HiddenRendererState>();
        private static readonly HashSet<Renderer> hiddenLocalRendererSet = new HashSet<Renderer>();
        private static int lastQolFrame = -1;

        private sealed class HiddenRendererState
        {
            public Renderer renderer;
            public bool wasEnabled;
        }

        public static void EnableNoFog()
        {
            if (!fogSaved)
            {
                savedFogValue = RenderSettings.fog;
                fogSaved = true;
            }
            RenderSettings.fog = false;
        }

        public static void DisableNoFog()
        {
            if (!fogSaved)
                return;

            RenderSettings.fog = savedFogValue;
            fogSaved = false;
        }

        public static void EnableNoShadows()
        {
            if (!shadowsSaved)
            {
                savedShadowQuality = QualitySettings.shadows;
                shadowsSaved = true;
            }
            QualitySettings.shadows = ShadowQuality.Disable;
        }

        public static void DisableNoShadows()
        {
            if (!shadowsSaved)
                return;

            QualitySettings.shadows = savedShadowQuality;
            shadowsSaved = false;
        }

        public static void EnableNoVSync()
        {
            if (!vSyncSaved)
            {
                savedVSyncCount = QualitySettings.vSyncCount;
                vSyncSaved = true;
            }
            QualitySettings.vSyncCount = 0;
        }

        public static void DisableNoVSync()
        {
            if (!vSyncSaved)
                return;

            QualitySettings.vSyncCount = savedVSyncCount;
            vSyncSaved = false;
        }

        public static void EnableUnlockFrameRate()
        {
            if (!frameRateSaved)
            {
                savedTargetFrameRate = Application.targetFrameRate;
                frameRateSaved = true;
            }
            Application.targetFrameRate = -1;
        }

        public static void DisableUnlockFrameRate()
        {
            if (!frameRateSaved)
                return;

            Application.targetFrameRate = savedTargetFrameRate;
            frameRateSaved = false;
        }

        public static void EnableNoAntiAliasing()
        {
            if (!antiAliasingSaved)
            {
                savedAntiAliasing = QualitySettings.antiAliasing;
                antiAliasingSaved = true;
            }
            QualitySettings.antiAliasing = 0;
        }

        public static void DisableNoAntiAliasing()
        {
            if (!antiAliasingSaved)
                return;

            QualitySettings.antiAliasing = savedAntiAliasing;
            antiAliasingSaved = false;
        }

        public static void EnableHideLocalRig()
        {
            hideLocalRig = true;
            nextHideRigScan = 0f;
            ScanHideLocalRig();
        }

        public static void DisableHideLocalRig()
        {
            hideLocalRig = false;
            RestoreHiddenLocalRenderers();
        }

        public static void EnableLowerNearClip()
        {
            lowerNearClip = true;
            ApplyNearClip();
        }

        public static void DisableLowerNearClip()
        {
            lowerNearClip = false;
            if (nearClipSaved)
            {
                Camera camera = References.MainCamera;
                if (camera != null)
                    camera.nearClipPlane = savedNearClip;
                nearClipSaved = false;
            }
        }

        public static void EnableExtendFarClip()
        {
            extendFarClip = true;
            ApplyFarClip();
        }

        public static void DisableExtendFarClip()
        {
            extendFarClip = false;
            if (farClipSaved)
            {
                Camera camera = References.MainCamera;
                if (camera != null)
                    camera.farClipPlane = savedFarClip;
                farClipSaved = false;
            }
        }

        public static void UpdateQoL()
        {
            if (lastQolFrame == Time.frameCount)
                return;

            lastQolFrame = Time.frameCount;

            if (fogSaved && RenderSettings.fog)
                RenderSettings.fog = false;

            if (shadowsSaved && QualitySettings.shadows != ShadowQuality.Disable)
                QualitySettings.shadows = ShadowQuality.Disable;

            if (vSyncSaved && QualitySettings.vSyncCount != 0)
                QualitySettings.vSyncCount = 0;

            if (frameRateSaved && Application.targetFrameRate != -1)
                Application.targetFrameRate = -1;

            if (antiAliasingSaved && QualitySettings.antiAliasing != 0)
                QualitySettings.antiAliasing = 0;

            if (lowerNearClip)
                ApplyNearClip();

            if (extendFarClip)
                ApplyFarClip();

            if (hideLocalRig && Time.unscaledTime >= nextHideRigScan)
            {
                nextHideRigScan = Time.unscaledTime + 0.25f;
                ScanHideLocalRig();
            }
        }

        private static void ApplyNearClip()
        {
            Camera camera = References.MainCamera;
            if (camera == null)
                return;

            if (!nearClipSaved)
            {
                savedNearClip = camera.nearClipPlane;
                nearClipSaved = true;
            }

            if (Mathf.Abs(camera.nearClipPlane - 0.01f) > 0.00001f)
                camera.nearClipPlane = 0.01f;
        }

        private static void ApplyFarClip()
        {
            Camera camera = References.MainCamera;
            if (camera == null)
                return;

            if (!farClipSaved)
            {
                savedFarClip = camera.farClipPlane;
                farClipSaved = true;
            }

            if (Mathf.Abs(camera.farClipPlane - 1000f) > 0.01f)
                camera.farClipPlane = 1000f;
        }

        private static void ScanHideLocalRig()
        {
            var rig = References.LocalRig;
            if (rig == null)
                return;

            try
            {
                Renderer[] renderers = rig.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null || !hiddenLocalRendererSet.Add(renderer))
                        continue;

                    hiddenLocalRenderers.Add(new HiddenRendererState
                    {
                        renderer = renderer,
                        wasEnabled = renderer.enabled
                    });
                    renderer.enabled = false;
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void RestoreHiddenLocalRenderers()
        {
            for (int i = 0; i < hiddenLocalRenderers.Count; i++)
            {
                HiddenRendererState state = hiddenLocalRenderers[i];
                if (state.renderer != null)
                    state.renderer.enabled = state.wasEnabled;
            }

            hiddenLocalRenderers.Clear();
            hiddenLocalRendererSet.Clear();
        }

        #endregion

        #region Session and Value Helpers

        private static float sessionStartRealtime = -1f;
        private static DateTime sessionStartWallClock;

        private static float enabledModCountNextUpdate;
        private static int enabledModCountCache;

        private static void EnsureSessionStart()
        {
            if (sessionStartRealtime >= 0f)
                return;

            sessionStartRealtime = Time.realtimeSinceStartup;
            sessionStartWallClock = DateTime.Now;
        }

        private static float GetSessionUptime()
        {
            EnsureSessionStart();
            return Mathf.Max(0f, Time.realtimeSinceStartup - sessionStartRealtime);
        }

        private static float GetPlayerScale()
        {
            var rig = References.LocalRig;
            if (rig != null && rig.scaleFactor > 0.05f)
                return rig.scaleFactor;
            return 1f;
        }

        private static string GetRoomName()
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
                return null;
            return PhotonNetwork.CurrentRoom.Name;
        }

        private static string GetConnectionStatus()
        {
            if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null)
                return $"In room {PhotonNetwork.CurrentRoom.Name} ({PhotonNetwork.PlayerList.Length}/{PhotonNetwork.CurrentRoom.MaxPlayers})";
            if (PhotonNetwork.IsConnected)
                return "Connected, not in a room";
            return "Offline";
        }

        private static int GetEnabledModCount()
        {
            if (Time.unscaledTime < enabledModCountNextUpdate)
                return enabledModCountCache;

            enabledModCountNextUpdate = Time.unscaledTime + 0.25f;
            int count = 0;

            try
            {
                foreach (Module[] list in Manager.modules.Values)
                {
                    if (list == null)
                        continue;

                    for (int i = 0; i < list.Length; i++)
                    {
                        Module module = list[i];
                        if (module != null && module.enabled)
                            count++;
                    }
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }

            enabledModCountCache = count;
            return count;
        }

        private static string GetEnabledModNames()
        {
            List<string> names = new List<string>();
            HashSet<string> seen = new HashSet<string>();

            try
            {
                foreach (Module[] list in Manager.modules.Values)
                {
                    if (list == null)
                        continue;

                    for (int i = 0; i < list.Length; i++)
                    {
                        Module module = list[i];
                        if (module == null || !module.enabled || !seen.Add(module.name))
                            continue;
                        names.Add(module.name);
                    }
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }

            return names.Count > 0 ? string.Join(", ", names) : "None";
        }

        private static string FormatVector(Vector3 vector) =>
            $"{vector.x:0.00}, {vector.y:0.00}, {vector.z:0.00}";

        private static string FormatRotation(Transform transform) =>
            FormatVector(transform.eulerAngles);

        private static string FormatDuration(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{total / 3600:00}:{(total % 3600) / 60:00}:{total % 60:00}";
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024L)
                return bytes + " B";
            if (bytes < 1024L * 1024L)
                return (bytes / 1024.0).ToString("0.0") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
        }

        private static string Shorten(string value, int maxLength = 60)
        {
            if (string.IsNullOrEmpty(value))
                return "";
            return value.Length <= maxLength ? value : value.Substring(0, Mathf.Max(0, maxLength - 3)) + "...";
        }

        private static void Clip(string label, string value)
        {
            try
            {
                string text = value ?? "";
                GUIUtility.systemCopyBuffer = text;
                Notifications.SendFormat("green", "COPIED", $"{label}: {Shorten(text)}");
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                Notifications.SendFormat("red", "ERROR", $"Could not copy {label.ToLowerInvariant()}.");
            }
        }

        private static void NotifyUnavailable(string what) =>
            Notifications.SendFormat("red", "ERROR", $"{what} is not available right now.");

        private static Transform GetHeadTransform()
        {
            if (References.HeadCollider != null)
                return References.HeadCollider.transform;
            var rig = References.LocalRig;
            if (rig != null && rig.head != null)
                return rig.head.rigTarget;
            return null;
        }

        private static string GetInputButtonsString() =>
            $"L Primary: {Controllers.leftPrimary}, R Primary: {Controllers.rightPrimary}, L Secondary: {Controllers.leftSecondary}, R Secondary: {Controllers.rightSecondary}, L Grab: {Controllers.leftGrab}, R Grab: {Controllers.rightGrab}, L Stick: {Controllers.leftJoystickClick}, R Stick: {Controllers.rightJoystickClick}";

        private static string GetTriggerString() =>
            $"Left: {Controllers.leftTrigger:0.00}, Right: {Controllers.rightTrigger:0.00}";

        private static string GetJoystickString() =>
            $"Left: ({Controllers.leftJoystick.x:0.00}, {Controllers.leftJoystick.y:0.00}), Right: ({Controllers.rightJoystick.x:0.00}, {Controllers.rightJoystick.y:0.00})";

        private static string GetHandSpeedString()
        {
            SampleHandMotion();
            return $"Left: {leftHandSpeed:0.0} m/s, Right: {rightHandSpeed:0.0} m/s";
        }

        #endregion

        #region Clipboard One-Shots

        public static void CopySessionUptime() =>
            Clip("Session uptime", FormatDuration(GetSessionUptime()));

        public static void CopyClockTime() =>
            Clip("Clock time", DateTime.Now.ToString("h:mm:ss tt"));

        public static void CopyDateStamp() =>
            Clip("Date stamp", DateTime.Now.ToString("yyyy-MM-dd"));

        public static void CopyMenuVersion() =>
            Clip("Menu version", PluginInfo.Version);

        public static void CopyVelocity()
        {
            Rigidbody body = References.Rigidbody;
            if (body == null)
            {
                NotifyUnavailable("Your velocity");
                return;
            }

            Clip("Velocity", FormatVector(body.linearVelocity) + $" ({body.linearVelocity.magnitude:0.00} m/s)");
        }

        public static void CopyLeftHandPosition()
        {
            Transform hand = References.LeftHand;
            if (hand == null)
            {
                NotifyUnavailable("Your left hand");
                return;
            }

            Clip("Left hand position", FormatVector(hand.position));
        }

        public static void CopyRightHandPosition()
        {
            Transform hand = References.RightHand;
            if (hand == null)
            {
                NotifyUnavailable("Your right hand");
                return;
            }

            Clip("Right hand position", FormatVector(hand.position));
        }

        public static void CopyLeftHandRotation()
        {
            Transform hand = References.LeftHand;
            if (hand == null)
            {
                NotifyUnavailable("Your left hand");
                return;
            }

            Clip("Left hand rotation", FormatRotation(hand));
        }

        public static void CopyRightHandRotation()
        {
            Transform hand = References.RightHand;
            if (hand == null)
            {
                NotifyUnavailable("Your right hand");
                return;
            }

            Clip("Right hand rotation", FormatRotation(hand));
        }

        public static void CopyMyHeadPosition()
        {
            Transform head = GetHeadTransform();
            if (head == null)
            {
                NotifyUnavailable("Your head");
                return;
            }

            Clip("Head position", FormatVector(head.position));
        }

        public static void CopyHeadRotation()
        {
            Transform head = GetHeadTransform();
            if (head == null)
            {
                NotifyUnavailable("Your head");
                return;
            }

            Clip("Head rotation", FormatRotation(head));
        }

        public static void CopyCameraPosition()
        {
            Camera camera = References.MainCamera;
            if (camera == null)
            {
                NotifyUnavailable("Your camera");
                return;
            }

            Clip("Camera position", FormatVector(camera.transform.position));
        }

        public static void CopyCameraRotation()
        {
            Camera camera = References.MainCamera;
            if (camera == null)
            {
                NotifyUnavailable("Your camera");
                return;
            }

            Clip("Camera rotation", FormatRotation(camera.transform));
        }

        public static void CopyRoomPlayerList()
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.PlayerList == null)
            {
                NotifyUnavailable("The room player list");
                return;
            }

            string list = string.Join(", ", PhotonNetwork.PlayerList.Select(player => player.NickName));
            Clip("Room player list", string.IsNullOrEmpty(list) ? "None" : list);
        }

        public static void CopyEnabledModCount() =>
            Clip("Enabled mod count", GetEnabledModCount().ToString());

        public static void CopyCategoryNames()
        {
            string names = string.Join(", ", Manager.modules.Keys);
            Clip("Category names", names);
        }

        public static void CopyPlatformName() =>
            Clip("Platform name", Application.platform.ToString());

        public static void CopyInputButtons() =>
            Clip("Input buttons", GetInputButtonsString());

        public static void CopyTriggerValues() =>
            Clip("Trigger values", GetTriggerString());

        public static void CopyJoystickValues() =>
            Clip("Joystick values", GetJoystickString());

        #endregion

        #region Notification One-Shots

        public static void NotifySessionUptime() =>
            Notifications.SendFormat("cyan", "SESSION", $"Uptime: {FormatDuration(GetSessionUptime())}");

        public static void NotifyClockTime() =>
            Notifications.SendFormat("cyan", "CLOCK", DateTime.Now.ToString("h:mm:ss tt"));

        public static void NotifyDateStamp() =>
            Notifications.SendFormat("cyan", "DATE", DateTime.Now.ToString("yyyy-MM-dd"));

        public static void NotifyRoomSummary()
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
            {
                Notifications.SendFormat("cyan", "ROOM", "Not in a room");
                return;
            }

            string master = PhotonNetwork.MasterClient != null ? PhotonNetwork.MasterClient.NickName : "None";
            Notifications.SendFormat("cyan", "ROOM", $"{PhotonNetwork.CurrentRoom.Name} ({PhotonNetwork.PlayerList.Length}/{PhotonNetwork.CurrentRoom.MaxPlayers}), Master: {master}");
        }

        public static void NotifyPlayerCount() =>
            Notifications.SendFormat("cyan", "ROOM", PhotonNetwork.InRoom ? $"{PhotonNetwork.PlayerList.Length} player(s) in the room" : "Not in a room");

        public static void NotifyEnabledModCount() =>
            Notifications.SendFormat("cyan", "MODS", $"{GetEnabledModCount()} mod(s) enabled");

        public static void NotifyMenuVersion() =>
            Notifications.SendFormat("cyan", "VERSION", $"Vorx {PluginInfo.Version}");

        public static void NotifyPlatformName() =>
            Notifications.SendFormat("cyan", "PLATFORM", Application.platform.ToString());

        public static void NotifyCurrentSceneName() =>
            Notifications.SendFormat("cyan", "SCENE", SceneManager.GetActiveScene().name);

        public static void NotifyFps() =>
            Notifications.SendFormat("cyan", "FPS", Mathf.RoundToInt(1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString());

        public static void NotifyPing() =>
            Notifications.SendFormat("cyan", "PING", PhotonNetwork.InRoom ? PhotonNetwork.GetPing() + " ms" : "Offline");

        public static void NotifyInputButtons() =>
            Notifications.SendFormat("cyan", "INPUT", GetInputButtonsString());

        public static void NotifyHandSpeed() =>
            Notifications.SendFormat("cyan", "HANDS", GetHandSpeedString());

        public static void NotifyPlayerScale() =>
            Notifications.SendFormat("cyan", "SCALE", GetPlayerScale().ToString("0.00") + "x");

        #endregion

        #region Extra Copy and Notify One-Shots

        public static void CopySessionStartTime()
        {
            EnsureSessionStart();
            Clip("Session start time", sessionStartWallClock.ToString("yyyy-MM-dd HH:mm:ss"));
        }

        public static void CopyDeviceModel() =>
            Clip("Device model", SystemInfo.deviceModel);

        public static void CopyGraphicsDevice() =>
            Clip("Graphics device", $"{SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");

        public static void CopyScreenResolution() =>
            Clip("Screen resolution", $"{Screen.width}x{Screen.height}");

        public static void CopyAllEnabledModNames() =>
            Clip("Enabled mod names", GetEnabledModNames());

        public static void CopyConnectionStatus() =>
            Clip("Connection status", GetConnectionStatus());

        public static void NotifyDeviceModel() =>
            Notifications.SendFormat("cyan", "DEVICE", SystemInfo.deviceModel);

        public static void NotifyScreenResolution() =>
            Notifications.SendFormat("cyan", "SCREEN", $"{Screen.width}x{Screen.height}");

        public static void NotifyGraphicsDevice() =>
            Notifications.SendFormat("cyan", "GPU", $"{SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");

        public static void NotifyConnectionStatus() =>
            Notifications.SendFormat("cyan", "NETWORK", GetConnectionStatus());

        #endregion

        #region Fun One-Shots

        private static readonly string[] CoinSides = { "Heads", "Tails" };

        private static readonly string[] PlayingCardRanks =
        {
            "Ace", "2", "3", "4", "5", "6", "7", "8", "9", "10", "Jack", "Queen", "King"
        };

        private static readonly string[] PlayingCardSuits =
        {
            "Spades", "Hearts", "Diamonds", "Clubs"
        };

        private static readonly string[] Magic8BallAnswers =
        {
            "It is certain.", "It is decidedly so.", "Without a doubt.", "Yes, definitely.",
            "You may rely on it.", "As I see it, yes.", "Most likely.", "Outlook good.",
            "Yes.", "Signs point to yes.", "Reply hazy, try again.", "Ask again later.",
            "Better not tell you now.", "Cannot predict now.", "Concentrate and ask again.",
            "Don't count on it.", "My reply is no.", "My sources say no.",
            "Outlook not so good.", "Very doubtful."
        };

        private static readonly string[] Compliments =
        {
            "You are doing great today!", "Your energy is contagious!", "You make the lobby more fun!",
            "You are smarter than you think!", "Keep being awesome!", "You have great taste in games!",
            "You are a great friend!", "Your vibe is immaculate!", "You are crushing it!",
            "The world is better with you in it!"
        };

        private static readonly string[] Tips =
        {
            "You can search mods by name or tooltip.",
            "Bind your favorite mods with the left grab button in the menu.",
            "Use the Phone Mods category to doomscroll TikToks in-game.",
            "Lyrics Settings lets you change the lyric font, outline, and timing.",
            "Phone Settings lets you switch hands, change feed, volume, and grip drop.",
            "Use Copy All Enabled Mod Names to share your setup with friends.",
            "You can add mods to Quick Actions with the left trigger in the menu.",
            "Open Custom TikTok Link to play a specific video on the phone.",
            "Gore Mods lets you spawn client-side ragdolls and rip them apart with gore weapons.",
            "You can adjust menu scale and font from the Menu Settings.",
            "Use the HUD overlays to keep an eye on FPS, ping, and stats."
        };

        public static void FlipCoin() =>
            Notifications.SendFormat("cyan", "COIN", $"You flipped {CoinSides[Random.Range(0, CoinSides.Length)]}!");

        public static void RollDie() =>
            Notifications.SendFormat("cyan", "DICE", $"You rolled a {Random.Range(1, 7)}!");

        public static void RollTwoDice()
        {
            int first = Random.Range(1, 7);
            int second = Random.Range(1, 7);
            Notifications.SendFormat("cyan", "DICE", $"You rolled {first} and {second} (total {first + second})!");
        }

        public static void DrawPlayingCard()
        {
            string rank = PlayingCardRanks[Random.Range(0, PlayingCardRanks.Length)];
            string suit = PlayingCardSuits[Random.Range(0, PlayingCardSuits.Length)];
            Notifications.SendFormat("cyan", "CARDS", $"You drew the {rank} of {suit}!");
        }

        public static void Magic8Ball() =>
            Notifications.SendFormat("cyan", "8 BALL", Magic8BallAnswers[Random.Range(0, Magic8BallAnswers.Length)]);

        public static void RandomNumber1To100() =>
            Notifications.SendFormat("cyan", "NUMBER", $"Your random number is {Random.Range(1, 101)}!");

        public static void RandomCompliment() =>
            Notifications.SendFormat("cyan", "COMPLIMENT", Compliments[Random.Range(0, Compliments.Length)]);

        public static void RandomTip() =>
            Notifications.SendFormat("cyan", "TIP", Tips[Random.Range(0, Tips.Length)]);

        public static void TestNotificationSound() => PlayTestSound("Notification", "notification");

        public static void TestButtonSound() => PlayTestSound("Button", "button");

        public static void TestOpenSound() => PlayTestSound("Open", "menu open");

        public static void TestSelectSound() => PlayTestSound("Select", "select");

        private static void PlayTestSound(string soundKey, string label)
        {
            try
            {
                if (!Sounds.DefaultSounds.TryGetValue(soundKey, out string sound))
                {
                    NotifyUnavailable($"The {label} sound");
                    return;
                }

                if (string.IsNullOrEmpty(sound) || sound == "None")
                {
                    Notifications.SendFormat("yellow", "SOUND", $"The {label} sound is set to None. Pick one in the sound settings.");
                    return;
                }

                Sounds.Play(sound, action: clip =>
                {
                    if (clip != null)
                        Sounds.Play2DAudio(clip, Vorx.Frontend.Settings.buttonClickVolume / 10f);
                }, vibrate: false);

                Notifications.SendFormat("green", "SOUND", $"Played the {label} sound.");
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                Notifications.SendFormat("red", "ERROR", $"Could not play the {label} sound.");
            }
        }

        #endregion

        #region Phone One-Shots

        public static void ResetPhoneCache()
        {
            int deleted = Phone.ClearCache();
            Notifications.SendFormat("green", "PHONE", $"Cleared {deleted} cached video(s).");
        }

        public static void NotifyPhoneCacheSize()
        {
            Phone.GetCacheStats(out int files, out long bytes);
            Notifications.SendFormat("cyan", "PHONE", $"Cache: {files} video(s), {FormatBytes(bytes)}");
        }

        public static void CopyPhoneCachePath() =>
            Clip("Phone cache path", Phone.CacheDirectory);

        public static void NotifyPhoneState() =>
            Notifications.SendFormat("cyan", "PHONE", Phone.GetStatusSummary());

        #endregion
    }
}
