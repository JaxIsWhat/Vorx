/*
 * Vorx  Modules/Categories/Gore.cs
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
using UnityEngine;
using Vorx.Backend;
using Vorx.Core;
using Vorx.Extensions;
using Vorx.Libraries.Interface;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Vorx.Modules.Categories
{
    public static class Gore
    {
        public const int DefaultMaxRagdolls = 3;
        public const int DefaultIntensityPercent = 100;
        public const int DefaultScalePercent = 100;
        public const int DefaultBloodColorIndex = 0;
        public const int DefaultStyleIndex = 0;
        public const int DefaultWeaponIndex = 0;
        public const int DefaultWeaponHandIndex = 0;
        public const int DefaultDecalSeconds = 90;
        public const int DefaultSoundVolumePercent = 70;
        public const int MaxBloodPools = 36;

        public static readonly string[] BloodColorNames =
        {
            "Classic Red", "Dark Crimson", "Bright Red", "Alien Green", "Toxic Blue"
        };

        public static readonly string[] StyleNames =
        {
            "Gorilla Fur", "Zombie", "Pale"
        };

        public static readonly string[] WeaponNames =
        {
            "Cleaver", "Machete", "Battle Axe", "Sledgehammer", "Bone Saw"
        };

        public static readonly string[] WeaponHandNames =
        {
            "Right Hand", "Left Hand"
        };

        public static int maxRagdolls = DefaultMaxRagdolls;
        public static int intensityPercent = DefaultIntensityPercent;
        public static int scalePercent = DefaultScalePercent;
        public static int bloodColorIndex = DefaultBloodColorIndex;
        public static int styleIndex = DefaultStyleIndex;
        public static int weaponIndex = DefaultWeaponIndex;
        public static int weaponHandIndex = DefaultWeaponHandIndex;
        public static int decalSeconds = DefaultDecalSeconds;
        public static int soundVolumePercent = DefaultSoundVolumePercent;

        public static bool grabTearingEnabled = true;
        public static bool bloodParticlesEnabled = true;
        public static bool bloodPoolsEnabled = true;
        public static bool bloodDecalsEnabled = true;
        public static bool bloodSoundsEnabled = true;
        public static bool bonesEnabled = true;
        public static bool debrisEnabled = true;
        public static bool screenBloodEnabled = true;
        public static bool livePlayerGoreEnabled = true;
        public static bool tagGoreEnabled = true;
        public static bool furStainsEnabled;

        public static bool weaponsEnabled;
        public static bool gunEnabled;

        private static bool shownSpawnTip;

        public static float RagdollScale => Mathf.Clamp(scalePercent, 50, 150) / 100f;
        public static float IntensityMultiplier => Mathf.Clamp(intensityPercent / 100f, 0.25f, 2.2f);
        public static float SoundVolume => Mathf.Clamp01(soundVolumePercent / 100f);
        public static int RaycastMask => GameObj.NoInvisLayerMask() | (1 << References.PhysicsLayer);

        public static void SpawnRagdoll()
        {
            try
            {
                if (!GoreMaterials.EnsureCreated())
                {
                    Notifications.SendFormat("red", "GORE", "Could not create the gore materials.");
                    return;
                }
                if (!TryGetSpawnPose(out Vector3 ground, out Quaternion rotation))
                {
                    Notifications.SendFormat("red", "GORE", "Could not find a place to spawn the ragdoll. Look toward open ground.");
                    return;
                }

                EnsureRuntime();
                GoreRagdoll ragdoll = GoreRagdoll.Spawn(ground, rotation, RagdollScale);
                if (ragdoll == null)
                {
                    Notifications.SendFormat("red", "GORE", "Could not spawn the gore ragdoll.");
                    return;
                }
                GoreRagdoll.TrimTo(maxRagdolls);

                if (!shownSpawnTip)
                {
                    shownSpawnTip = true;
                    Notifications.SendFormat("red", "GORE", "Spawned a networked gore ragdoll. Other Vorx players in the room can see and interact with it. Grip and pull a limb to rip it off, or enable Gore Weapons or Gore Gun.");
                }
            }
            catch (Exception exception)
            {
                Logs.LogError("Could not spawn gore ragdoll: " + exception);
                Notifications.SendFormat("red", "GORE", "Could not spawn the gore ragdoll. See the log for details.");
            }
        }

        private static bool TryGetSpawnPose(out Vector3 groundPosition, out Quaternion rotation)
        {
            groundPosition = Vector3.zero;
            rotation = Quaternion.identity;

            Transform cameraTransform = References.MainCamera != null ? References.MainCamera.transform : null;
            if (cameraTransform == null && References.HeadCollider != null)
                cameraTransform = References.HeadCollider.transform;
            if (cameraTransform == null && References.Player != null)
                cameraTransform = References.Player.transform;
            if (cameraTransform == null)
                return false;

            Vector3 forward = cameraTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = cameraTransform.up;
                forward.y = 0f;
            }
            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.forward;
            forward.Normalize();

            float distance = Mathf.Lerp(1.02f, 1.62f, Mathf.InverseLerp(50f, 150f, scalePercent));
            Vector3 planned = cameraTransform.position + forward * distance;
            Vector3 rayOrigin = new Vector3(planned.x, cameraTransform.position.y + 1.25f, planned.z);

            RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 14f, RaycastMask, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            bool found = false;
            Vector3 bestPoint = Vector3.zero;
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.normal.y < 0.45f)
                    continue;
                if (hit.rigidbody != null)
                    continue;
                if (hit.collider.GetComponentInParent<GorePart>() != null)
                    continue;
                if (hit.collider.GetComponentInParent<VRRig>() != null)
                    continue;
                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    bestPoint = hit.point;
                    found = true;
                }
            }

            if (found)
                groundPosition = bestPoint;
            else
                groundPosition = new Vector3(planned.x, cameraTransform.position.y - 1.1f, planned.z);

            rotation = Quaternion.LookRotation(-forward, Vector3.up) * Quaternion.Euler(0f, Random.Range(-9f, 9f), 0f);
            return true;
        }

        public static void ClearRagdolls()
        {
            GoreRagdoll.ClearAllNetworked();
            if (GoreRuntime.instance != null)
                GoreRuntime.instance.ForgetGrabs();
        }

        public static void ClearBloodAndDebris()
        {
            GoreEffects.ClearAll();
            GoreLivePlayer.ClearAll();
            GoreNetwork.BroadcastClearLive();
            GoreNetwork.BroadcastClearFx();
        }

        public static void ClearLiveWounds()
        {
            GoreLivePlayer.ClearAll();
            GoreNetwork.BroadcastClearLive();
        }

        public static void TearNearestLimb()
        {
            GorePart target = FindNearestAttachedPart(true);
            if (target == null)
            {
                Notifications.SendFormat("yellow", "GORE", "Spawn a gore ragdoll first.");
                return;
            }

            Transform reference = GetReferenceTransform();
            Vector3 away = reference != null ? (target.transform.position - reference.position) : target.transform.forward;
            away = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.up;
            target.Sever(away * 3.1f + Vector3.up * 1.25f + Random.insideUnitSphere * 0.65f, target.WorldAnchor, true);
            EnsureRuntime();
        }

        public static void TearAllLimbsFromNearest()
        {
            GoreRagdoll ragdoll = FindNearestRagdoll();
            if (ragdoll == null)
            {
                Notifications.SendFormat("yellow", "GORE", "Spawn a gore ragdoll first.");
                return;
            }

            Transform reference = GetReferenceTransform();
            Vector3 origin = ragdoll.transform.position + Vector3.up * (0.85f * ragdoll.scale);
            GorePart[] parts = ragdoll.Parts.ToArray();
            bool any = false;
            for (int i = 0; i < parts.Length; i++)
            {
                GorePart part = parts[i];
                if (part == null || !part.IsAttached || part.HasDetachedAncestor())
                    continue;
                if (!part.isLimb && part.partId != "head")
                    continue;

                Vector3 outward = part.transform.position - origin;
                if (outward.sqrMagnitude < 0.001f)
                    outward = reference != null ? (part.transform.position - reference.position) : Vector3.up;
                outward = outward.sqrMagnitude > 0.001f ? outward.normalized : Vector3.up;
                part.Sever(outward * Random.Range(2.4f, 4.3f) + Vector3.up * Random.Range(0.8f, 1.7f) + Random.insideUnitSphere * 0.5f, part.WorldAnchor, true);
                any = true;
            }

            if (!any)
                Notifications.SendFormat("yellow", "GORE", "That gore ragdoll has no limbs left to rip off.");
            EnsureRuntime();
        }

        private static Transform GetReferenceTransform()
        {
            if (References.MainCamera != null)
                return References.MainCamera.transform;
            if (References.HeadCollider != null)
                return References.HeadCollider.transform;
            if (References.Player != null)
                return References.Player.transform;
            return null;
        }

        private static GoreRagdoll FindNearestRagdoll()
        {
            Transform reference = GetReferenceTransform();
            Vector3 point = reference != null ? reference.position : Vector3.zero;
            GoreRagdoll best = null;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < GoreRagdoll.All.Count; i++)
            {
                GoreRagdoll ragdoll = GoreRagdoll.All[i];
                if (ragdoll == null)
                    continue;
                float sqr = (ragdoll.transform.position + Vector3.up * (0.7f * ragdoll.scale) - point).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = ragdoll;
                }
            }
            return best;
        }

        private static GorePart FindNearestAttachedPart(bool preferLimbs)
        {
            Transform reference = GetReferenceTransform();
            Vector3 point = reference != null ? reference.position : Vector3.zero;
            GorePart bestLimb = null, bestAny = null;
            float bestLimbSqr = float.MaxValue, bestAnySqr = float.MaxValue;

            for (int r = 0; r < GoreRagdoll.All.Count; r++)
            {
                GoreRagdoll ragdoll = GoreRagdoll.All[r];
                if (ragdoll == null)
                    continue;
                for (int i = 0; i < ragdoll.Parts.Count; i++)
                {
                    GorePart part = ragdoll.Parts[i];
                    if (part == null || !part.IsAttached)
                        continue;
                    float sqr = (part.transform.position - point).sqrMagnitude;
                    if (preferLimbs && part.isLimb && sqr < bestLimbSqr)
                    {
                        bestLimbSqr = sqr;
                        bestLimb = part;
                    }
                    if (sqr < bestAnySqr)
                    {
                        bestAnySqr = sqr;
                        bestAny = part;
                    }
                }
            }

            return bestLimb ?? bestAny;
        }

        public static void ApplyMaxRagdolls(int value)
        {
            maxRagdolls = Mathf.Clamp(value, 1, 8);
            GoreRagdoll.TrimTo(maxRagdolls);
        }

        public static void ApplyIntensity(int value) => intensityPercent = Mathf.Clamp(value, 25, 200);
        public static void ApplyScale(int value) => scalePercent = Mathf.Clamp(value, 50, 150);

        public static void ApplyBloodColor(int index)
        {
            bloodColorIndex = Mathf.Clamp(index, 0, BloodColorNames.Length - 1);
            GoreMaterials.ApplyLook();
        }

        public static void ApplyStyle(int index)
        {
            styleIndex = Mathf.Clamp(index, 0, StyleNames.Length - 1);
            GoreMaterials.ApplyLook();
        }

        public static void ApplyWeapon(int index)
        {
            weaponIndex = Mathf.Clamp(index, 0, WeaponNames.Length - 1);
            if (GoreRuntime.instance != null)
                GoreRuntime.instance.OnWeaponSettingsChanged();
        }

        public static void ApplyWeaponHand(int index)
        {
            weaponHandIndex = Mathf.Clamp(index, 0, WeaponHandNames.Length - 1);
            if (GoreRuntime.instance != null)
                GoreRuntime.instance.OnWeaponSettingsChanged();
        }

        public static void SetGrabTearing(bool enabled) => grabTearingEnabled = enabled;
        public static void SetBloodParticles(bool enabled) => bloodParticlesEnabled = enabled;
        public static void SetBloodPools(bool enabled) => bloodPoolsEnabled = enabled;
        public static void SetBloodDecals(bool enabled) => bloodDecalsEnabled = enabled;
        public static void SetBloodSounds(bool enabled) => bloodSoundsEnabled = enabled;
        public static void SetBones(bool enabled)
        {
            bonesEnabled = enabled;
            GoreRagdoll.SetBonesVisible(enabled);
        }
        public static void SetDebris(bool enabled) => debrisEnabled = enabled;
        public static void SetScreenBlood(bool enabled)
        {
            screenBloodEnabled = enabled;
            if (!enabled)
                GoreEffects.ClearScreenBlood();
        }
        public static void SetLivePlayerGore(bool enabled)
        {
            livePlayerGoreEnabled = enabled;
            if (!enabled)
                GoreLivePlayer.ClearAll();
        }
        public static void SetTagGore(bool enabled) => tagGoreEnabled = enabled;
        public static void SetFurStains(bool enabled)
        {
            furStainsEnabled = enabled;
            if (!enabled)
                GoreLivePlayer.ClearStains();
        }
        public static void ApplyDecalSeconds(int seconds) => decalSeconds = Mathf.Clamp(seconds, 15, 300);
        public static void ApplySoundVolume(int percent) => soundVolumePercent = Mathf.Clamp(percent, 0, 100);

        public static void EnsureRuntime() => GoreRuntime.Ensure();

        public static void EnableWeapons()
        {
            weaponsEnabled = true;
            EnsureRuntime();
        }

        public static void UpdateWeapons()
        {
            weaponsEnabled = true;
            EnsureRuntime();
        }

        public static void DisableWeapons()
        {
            weaponsEnabled = false;
            if (GoreRuntime.instance != null)
                GoreRuntime.instance.SyncWeaponVisibility();
        }

        public static void EnableGun()
        {
            gunEnabled = true;
            EnsureRuntime();
        }

        public static void UpdateGun()
        {
            gunEnabled = true;
            EnsureRuntime();
        }

        public static void DisableGun()
        {
            gunEnabled = false;
            if (GoreRuntime.instance != null)
                GoreRuntime.instance.SyncWeaponVisibility();
        }
    }
}
