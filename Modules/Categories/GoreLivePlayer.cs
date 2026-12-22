/*
 * Vorx  Modules/Categories/GoreLivePlayer.cs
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
using System.Collections.Generic;
using Photon.Realtime;
using UnityEngine;
using Vorx.Core;
using Vorx.Extensions;
using Object = UnityEngine.Object;

namespace Vorx.Modules.Categories
{
    /// <summary>
    /// Safe, non-destructive live-player gore overlays for VRRig instances: attached wound decals,
    /// dangling strands, fur stain overlays, tag-gore bursts, and local screen blood.
    /// Game-owned skinned meshes, materials, and Photon state are never modified.
    /// </summary>
    public static class GoreLivePlayer
    {
        public const int AnchorHead = 0;
        public const int AnchorBody = 1;
        public const int AnchorLeftHand = 2;
        public const int AnchorRightHand = 3;

        private const int MaxWoundsPerRig = 10;
        private const int MaxRecords = 96;
        private const int MaxSeenWounds = 1024;
        private const int MaxTrackedStates = 48;

        public struct WoundRecord
        {
            public int SenderActor;
            public int TargetActor;
            public int AnchorIndex;
            public Vector3 LocalPoint;
            public Vector3 LocalNormal;
            public Vector3 LocalDirection;
            public int Seed;
            public float Size;
            public bool Bleeder;
        }

        private sealed class RigState
        {
            public VRRig rig;
            public int actor;
            public bool hasMatIndex;
            public int matIndex;
            public readonly List<GameObject> wounds = new List<GameObject>();
            public SkinnedMeshRenderer stainRenderer;
            public int stainLevel = -1;
            public float stainCleanAt;
        }

        private static readonly Dictionary<VRRig, RigState> states = new Dictionary<VRRig, RigState>();
        private static readonly List<WoundRecord> records = new List<WoundRecord>();
        private static readonly HashSet<long> seenWounds = new HashSet<long>();

        // ---------------------------------------------------------------------------------------
        // Targeting and hit entry points
        // ---------------------------------------------------------------------------------------

        public static VRRig GetRigFromCollider(Collider collider)
        {
            if (collider == null)
                return null;

            try
            {
                VRRig rig = collider.GetComponentInParent<VRRig>();
                if (rig == null && collider.attachedRigidbody != null)
                    rig = collider.attachedRigidbody.GetComponentInParent<VRRig>();
                if (rig == null || rig.isLocal)
                    return null;
                if (GetActorNumber(rig) <= 0)
                    return null;
                return rig;
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                return null;
            }
        }

        public static bool TryFindMeleeTarget(Vector3 start, Vector3 tip, float sampleRadius, out VRRig target, out Vector3 point, out Vector3 normal)
        {
            target = null;
            point = Vector3.zero;
            normal = Vector3.zero;
            if (!Gore.livePlayerGoreEnabled)
                return false;

            try
            {
                IReadOnlyList<VRRig> rigs = VRRigCache.ActiveRigs;
                if (rigs == null)
                    return false;
                float bestScore = float.MaxValue;
                float segmentRadius = Mathf.Max(0.02f, sampleRadius);

                for (int r = 0; r < rigs.Count; r++)
                {
                    VRRig rig = rigs[r];
                    if (rig == null || rig.isLocal || !rig.gameObject.activeInHierarchy)
                        continue;
                    if (GetActorNumber(rig) <= 0)
                        continue;

                    float s = Mathf.Clamp(rig.scaleFactor, 0.5f, 2f);
                    for (int anchorIndex = 0; anchorIndex < 4; anchorIndex++)
                    {
                        Transform anchor = GetAnchor(rig, anchorIndex);
                        if (anchor == null)
                            continue;

                        Vector3 anchorPos = anchor.position;
                        Vector3 closest = ClosestPointOnSegment(start, tip, anchorPos);
                        Vector3 delta = closest - anchorPos;
                        float radius = GetAnchorRadius(anchorIndex) * s + segmentRadius;
                        float distance = delta.magnitude;
                        if (distance > radius)
                            continue;

                        float score = distance / Mathf.Max(0.02f, radius);
                        if (score >= bestScore)
                            continue;

                        Vector3 outward = distance > 0.0001f ? delta / distance : -(tip - start).normalized;
                        if (outward.sqrMagnitude < 0.0001f)
                            outward = anchor.forward;
                        float inset = Mathf.Min(distance, GetAnchorRadius(anchorIndex) * s * 0.72f);
                        bestScore = score;
                        target = rig;
                        point = anchorPos + outward * inset;
                        normal = outward;
                    }
                }

                return target != null;
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                target = null;
                return false;
            }
        }

        public static bool TryHitRigFromWorld(VRRig rig, Vector3 worldPoint, Vector3 worldNormal, Vector3 worldDirection,
            float damage, float weaponScale, bool fromGun)
        {
            if (rig == null || rig.isLocal || !Gore.livePlayerGoreEnabled)
                return false;

            int targetActor;
            try { targetActor = GetActorNumber(rig); }
            catch { return false; }
            if (targetActor <= 0)
                return false;

            try
            {
                float s = Mathf.Clamp(rig.scaleFactor, 0.5f, 2f);
                int anchorIndex = ChooseAnchor(rig, worldPoint);
                Transform anchor = GetAnchor(rig, anchorIndex);
                if (anchor == null)
                    return false;

                Vector3 normal = worldNormal.sqrMagnitude > 0.0001f ? worldNormal.normalized : (worldPoint - anchor.position);
                if (normal.sqrMagnitude < 0.0001f)
                    normal = anchor.forward;
                normal.Normalize();

                Vector3 direction = worldDirection.sqrMagnitude > 0.0001f ? worldDirection.normalized : -normal;
                Vector3 localPoint = anchor.InverseTransformPoint(worldPoint);
                Vector3 localNormal = anchor.InverseTransformDirection(normal).normalized;
                Vector3 localDirection = anchor.InverseTransformDirection(direction).normalized;

                int seed = NextSeed();
                float size = UnityEngine.Random.Range(0.095f, 0.15f) * Mathf.Clamp(s, 0.5f, 1.7f) * (fromGun ? 0.95f : 1.08f);
                float damageClamped = Mathf.Clamp(damage, 0.05f, 3f);
                bool bleeder = UnityEngine.Random.value < Mathf.Clamp01(0.3f + damageClamped * 0.3f + (fromGun ? 0f : 0.12f));

                int senderActor = GoreNetwork.LocalActorNumber;
                bool broadcast = GoreNetwork.InRoomNow;
                return ApplyWound(rig, senderActor, targetActor, anchorIndex, localPoint, localNormal, localDirection,
                    seed, size, bleeder, true, broadcast);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                return false;
            }
        }

        public static void ApplyNetworkHit(int senderActor, int targetActor, int anchorIndex, Vector3 localPoint,
            Vector3 localNormal, Vector3 localDirection, int seed, float size, bool bleeder)
        {
            if (!Gore.livePlayerGoreEnabled)
                return;

            VRRig rig = ResolveRig(targetActor);
            if (rig == null)
                return;

            try
            {
                ApplyWound(rig, senderActor, targetActor, anchorIndex, localPoint, localNormal, localDirection,
                    seed, size, bleeder, false, false);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        // ---------------------------------------------------------------------------------------
        // Tag gore and stain handling
        // ---------------------------------------------------------------------------------------

        public static void Update()
        {
            PruneStates();
            UpdateTagWatcher();
            CleanupStains();
        }

        private static void UpdateTagWatcher()
        {
            IReadOnlyList<VRRig> rigs = VRRigCache.ActiveRigs;
            if (rigs == null)
                return;

            for (int i = 0; i < rigs.Count; i++)
            {
                VRRig rig = rigs[i];
                if (rig == null || !rig.gameObject.activeInHierarchy)
                    continue;

                // Keep the stain overlay in sync if the game swaps the rig's mesh or bones.
                if (states.TryGetValue(rig, out RigState existing) && existing != null && existing.stainRenderer != null)
                {
                    SkinnedMeshRenderer skin = rig.mainSkin;
                    if (skin != null && skin.sharedMesh != null)
                    {
                        if (existing.stainRenderer.sharedMesh != skin.sharedMesh)
                            existing.stainRenderer.sharedMesh = skin.sharedMesh;
                        existing.stainRenderer.bones = skin.bones;
                        existing.stainRenderer.rootBone = skin.rootBone;
                        existing.stainRenderer.localBounds = skin.localBounds;
                        existing.stainRenderer.enabled = skin.enabled;
                    }
                }

                int actor = GetActorNumber(rig);
                int matIndex = rig.setMatIndex;

                if (states.TryGetValue(rig, out RigState state))
                {
                    if (state.actor != actor)
                    {
                        RemoveState(state);
                        continue;
                    }

                    bool wasZero = state.hasMatIndex && state.matIndex == 0;
                    state.matIndex = matIndex;
                    state.hasMatIndex = true;
                    if (wasZero && matIndex != 0 && Gore.tagGoreEnabled)
                        TriggerTagGore(rig, actor);
                }
                else
                {
                    states[rig] = new RigState
                    {
                        rig = rig,
                        actor = actor,
                        matIndex = matIndex,
                        hasMatIndex = true
                    };
                }
            }
        }

        private static void TriggerTagGore(VRRig rig, int actor)
        {
            if (rig == null || !GoreMaterials.EnsureCreated())
                return;

            try
            {
                float s = Mathf.Clamp(rig.scaleFactor, 0.5f, 2f);
                Transform body = GetAnchor(rig, AnchorBody);
                Transform head = GetAnchor(rig, AnchorHead);
                Vector3 position = body != null && body != rig.transform
                    ? body.position
                    : (head != null && head != rig.transform ? head.position : rig.transform.position + Vector3.up * (1.05f * s));
                if (head != null && head != rig.transform && body != null && body != rig.transform)
                    position = Vector3.Lerp(position, head.position, 0.35f);

                int seed = NextSeed();
                Vector3 direction = (Vector3.up + UnityEngine.Random.insideUnitSphere * 0.35f).normalized;

                GoreEffects.SpawnBloodBurst(position, direction, true, s * 1.15f);
                GoreEffects.SpawnSound(position, GoreAssets.Splat, 0.8f);
                GoreEffects.SpawnBloodPool(position, 0.75f * s, 1f);
                GoreEffects.SpawnDecalsBelow(position, 0.55f * s, UnityEngine.Random.Range(0.16f, 0.38f) * s, 3, seed);
                GoreEffects.SpawnGoreChunks(position, direction, s, 2, false);

                if (Gore.furStainsEnabled)
                    AddStain(rig, actor, 1);

                if (rig.isLocal || (actor > 0 && actor == GoreNetwork.LocalActorNumber))
                    GoreEffects.SetScreenBlood(0.9f);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void AddStain(VRRig rig, int actor, int add)
        {
            if (rig == null || !Gore.furStainsEnabled || !GoreAssets.EnsureLoaded())
                return;

            try
            {
                RigState state = GetOrCreateState(rig, actor);
                if (state == null)
                    return;

                int level = Mathf.Clamp((state.stainLevel < 0 ? -1 : state.stainLevel) + add, 0, 2);
                if (!EnsureStainRenderer(state, level))
                    return;

                state.stainLevel = level;
                state.stainCleanAt = Time.time + Mathf.Max(15f, Gore.decalSeconds);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static bool EnsureStainRenderer(RigState state, int level)
        {
            if (state == null || state.rig == null)
                return false;
            SkinnedMeshRenderer skin = state.rig.mainSkin;
            if (skin == null || skin.sharedMesh == null)
                return false;

            Material[] stains = GoreAssets.Stains;
            if (stains == null || stains.Length == 0)
                return false;
            Material stain = stains[Mathf.Clamp(level, 0, stains.Length - 1)];
            if (stain == null)
                return false;
            if (stain.renderQueue < 3100)
                stain.renderQueue = 3100;

            if (state.stainRenderer == null)
            {
                Transform parent = skin.transform;
                GameObject overlayObject = new GameObject("VorxGoreStainOverlay");
                overlayObject.layer = skin.gameObject.layer;
                overlayObject.transform.SetParent(parent, false);
                overlayObject.transform.localPosition = Vector3.zero;
                overlayObject.transform.localRotation = Quaternion.identity;
                overlayObject.transform.localScale = Vector3.one;

                SkinnedMeshRenderer overlay = overlayObject.AddComponent<SkinnedMeshRenderer>();
                overlay.sharedMesh = skin.sharedMesh;
                overlay.bones = skin.bones;
                overlay.rootBone = skin.rootBone;
                overlay.localBounds = skin.localBounds;
                overlay.updateWhenOffscreen = true;
                overlay.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                overlay.receiveShadows = false;
                overlay.lightProbeUsage = skin.lightProbeUsage;
                overlay.reflectionProbeUsage = skin.reflectionProbeUsage;
                overlay.enabled = skin.enabled;
                state.stainRenderer = overlay;
            }

            int subMeshCount = state.stainRenderer.sharedMesh != null ? Mathf.Max(1, state.stainRenderer.sharedMesh.subMeshCount) : 1;
            Material[] materials = new Material[subMeshCount];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = stain;
            state.stainRenderer.sharedMaterials = materials;
            state.stainRenderer.enabled = skin.enabled;
            return true;
        }

        private static void CleanupStains()
        {
            if (states.Count == 0)
                return;

            List<RigState> expired = null;
            foreach (KeyValuePair<VRRig, RigState> pair in states)
            {
                RigState state = pair.Value;
                if (state == null || state.stainRenderer == null)
                    continue;
                if (Time.time >= state.stainCleanAt)
                {
                    if (expired == null)
                        expired = new List<RigState>();
                    expired.Add(state);
                }
            }

            if (expired == null)
                return;

            for (int i = 0; i < expired.Count; i++)
            {
                RigState state = expired[i];
                if (state == null)
                    continue;
                DestroyStainRenderer(state);
            }
        }

        private static void DestroyStainRenderer(RigState state)
        {
            if (state.stainRenderer != null)
                Object.Destroy(state.stainRenderer.gameObject);
            state.stainRenderer = null;
            state.stainLevel = -1;
            state.stainCleanAt = 0f;
        }

        // ---------------------------------------------------------------------------------------
        // Wound application
        // ---------------------------------------------------------------------------------------

        private static bool ApplyWound(VRRig rig, int senderActor, int targetActor, int anchorIndex, Vector3 localPoint,
            Vector3 localNormal, Vector3 localDirection, int seed, float size, bool bleeder, bool recordLocal, bool broadcast)
        {
            if (rig == null || !Gore.livePlayerGoreEnabled)
                return false;

            Transform anchor = GetAnchor(rig, anchorIndex);
            if (anchor == null)
                return false;

            long key = WoundKey(senderActor, seed);
            if (seenWounds.Contains(key))
                return false;

            size = Mathf.Clamp(size, 0.035f, 0.5f);
            Vector3 worldPoint = anchor.TransformPoint(localPoint);
            if (!IsFinite(worldPoint))
                return false;
            Vector3 worldNormal = anchor.TransformDirection(localNormal);
            if (worldNormal.sqrMagnitude < 0.0001f)
                worldNormal = (worldPoint - anchor.position);
            if (worldNormal.sqrMagnitude < 0.0001f)
                worldNormal = anchor.forward;
            worldNormal.Normalize();
            Vector3 worldDirection = anchor.TransformDirection(localDirection);
            if (worldDirection.sqrMagnitude < 0.0001f)
                worldDirection = -worldNormal;
            worldDirection.Normalize();

            RigState state = GetOrCreateState(rig, targetActor);
            if (state == null)
                return false;

            PruneWounds(state);
            while (state.wounds.Count >= MaxWoundsPerRig)
            {
                GameObject oldest = state.wounds[0];
                state.wounds.RemoveAt(0);
                if (oldest != null)
                    Object.Destroy(oldest);
            }

            GameObject wound = GoreEffects.SpawnAttachedWound(anchor, worldPoint, worldNormal, size, seed, bleeder);
            if (wound == null)
                return false;

            state.wounds.Add(wound);
            if (seenWounds.Count >= MaxSeenWounds)
                seenWounds.Clear();
            seenWounds.Add(key);

            float s = Mathf.Clamp(rig.scaleFactor, 0.5f, 2f);
            TrySpawnDangle(wound, seed, size, s, bleeder);

            Vector3 burstDirection = (worldDirection * 0.65f + worldNormal * 0.55f + Vector3.up * 0.2f).normalized;
            GoreEffects.SpawnBloodBurst(worldPoint, burstDirection, bleeder, s * 0.95f);
            GoreEffects.SpawnSound(worldPoint, bleeder ? GoreAssets.Tear : GoreAssets.Splat, 0.55f);
            if (GoreAssets.Hash01(seed, 41) < 0.55f)
                GoreEffects.SpawnBloodPool(worldPoint, s * GoreAssets.Range(seed, 42, 0.45f, 0.85f));
            GoreEffects.SpawnDecalsBelow(worldPoint, 0.38f * s, 0.2f * s, 1, seed);
            if (bleeder)
                GoreEffects.SpawnGoreChunks(worldPoint, worldNormal + Vector3.up * 0.35f, s, 1, false);
            if (bleeder && Gore.furStainsEnabled)
                AddStain(rig, targetActor, 1);

            if (rig.isLocal || (targetActor > 0 && targetActor == GoreNetwork.LocalActorNumber))
                GoreEffects.SetScreenBlood(bleeder ? 0.8f : 0.45f);

            if (recordLocal)
            {
                records.Add(new WoundRecord
                {
                    SenderActor = senderActor,
                    TargetActor = targetActor,
                    AnchorIndex = anchorIndex,
                    LocalPoint = localPoint,
                    LocalNormal = localNormal,
                    LocalDirection = localDirection,
                    Seed = seed,
                    Size = size,
                    Bleeder = bleeder
                });
                if (records.Count > MaxRecords)
                    records.RemoveAt(0);
            }

            if (broadcast)
            {
                GoreNetwork.BroadcastLiveHit(targetActor, anchorIndex, localPoint, localNormal, localDirection,
                    seed, size, bleeder);
            }

            return true;
        }

        private static void TrySpawnDangle(GameObject wound, int seed, float size, float rigScale, bool bleeder)
        {
            if (wound == null)
                return;
            float chance = bleeder ? 0.7f : 0.3f;
            if (GoreAssets.Hash01(seed, 33) > chance)
                return;

            bool gut = GoreAssets.Hash01(seed, 34) < 0.16f;
            float length = GoreAssets.Range(seed, 35, 0.07f, 0.18f) * Mathf.Max(0.75f, rigScale) * (gut ? 1.35f : 1f);
            float thickness = Mathf.Max(0.008f, size * (gut ? 0.17f : 0.1f));
            GoreEffects.SpawnDangle(wound.transform, new Vector3(0.001f, 0f, 0f), length, thickness, gut);
        }

        // ---------------------------------------------------------------------------------------
        // State management and helpers
        // ---------------------------------------------------------------------------------------

        private static RigState GetOrCreateState(VRRig rig, int actor)
        {
            if (rig == null)
                return null;
            if (states.TryGetValue(rig, out RigState state))
            {
                if (state == null || state.rig != rig)
                {
                    state = new RigState { rig = rig, actor = actor };
                    states[rig] = state;
                }
                else if (state.actor != actor)
                {
                    RemoveState(state);
                    state = new RigState { rig = rig, actor = actor };
                    states[rig] = state;
                }
                return state;
            }
            state = new RigState { rig = rig, actor = actor };
            states[rig] = state;
            return state;
        }

        private static void RemoveState(RigState state)
        {
            if (state == null)
                return;
            if (!ReferenceEquals(state.rig, null))
                states.Remove(state.rig);
            for (int i = 0; i < state.wounds.Count; i++)
                if (state.wounds[i] != null)
                    Object.Destroy(state.wounds[i]);
            state.wounds.Clear();
            DestroyStainRenderer(state);
        }

        private static void PruneStates()
        {
            if (states.Count == 0)
                return;

            List<RigState> invalid = null;
            foreach (KeyValuePair<VRRig, RigState> pair in states)
            {
                VRRig rig = pair.Key;
                RigState state = pair.Value;
                bool active = !ReferenceEquals(rig, null) && state != null && rig != null && rig.gameObject.activeInHierarchy && IsRigActive(rig);
                if (!active || state == null || state.rig != rig)
                {
                    if (state != null)
                    {
                        if (invalid == null)
                            invalid = new List<RigState>();
                        invalid.Add(state);
                    }
                    continue;
                }

                if (state.wounds.Count > 0)
                    PruneWounds(state);

                if (state.stainRenderer != null)
                {
                    SkinnedMeshRenderer skin = rig.mainSkin;
                    bool visible = skin != null && skin.enabled;
                    if (state.stainRenderer.enabled != visible)
                        state.stainRenderer.enabled = visible;
                }
            }

            if (invalid == null)
                return;

            for (int i = 0; i < invalid.Count; i++)
                RemoveState(invalid[i]);
        }

        private static void PruneWounds(RigState state)
        {
            if (state == null || state.wounds.Count == 0)
                return;
            for (int i = state.wounds.Count - 1; i >= 0; i--)
                if (state.wounds[i] == null)
                    state.wounds.RemoveAt(i);
        }

        private static bool IsRigActive(VRRig rig)
        {
            if (rig == null)
                return false;
            try
            {
                IReadOnlyList<VRRig> rigs = VRRigCache.ActiveRigs;
                for (int i = 0; i < rigs.Count; i++)
                    if (rigs[i] == rig)
                        return true;
            }
            catch
            {
                // Fall through to local reference check.
            }
            return rig == VRRig.LocalRig;
        }

        private static Transform GetAnchor(VRRig rig, int anchorIndex)
        {
            if (rig == null)
                return null;
            switch (anchorIndex)
            {
                case AnchorHead:
                    if (rig.headMesh != null)
                        return rig.headMesh.transform;
                    break;
                case AnchorBody:
                    if (rig.bodyTransform != null)
                        return rig.bodyTransform;
                    break;
                case AnchorLeftHand:
                    if (rig.leftHandTransform != null)
                        return rig.leftHandTransform;
                    break;
                case AnchorRightHand:
                    if (rig.rightHandTransform != null)
                        return rig.rightHandTransform;
                    break;
            }
            return rig.transform;
        }

        private static float GetAnchorRadius(int anchorIndex)
        {
            switch (anchorIndex)
            {
                case AnchorHead:
                    return 0.27f;
                case AnchorBody:
                    return 0.34f;
                case AnchorLeftHand:
                case AnchorRightHand:
                    return 0.16f;
                default:
                    return 0.22f;
            }
        }

        private static int ChooseAnchor(VRRig rig, Vector3 worldPoint)
        {
            int best = AnchorBody;
            float bestScore = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                Transform anchor = GetAnchor(rig, i);
                if (anchor == null)
                    continue;
                float radius = GetAnchorRadius(i);
                float score = Vector3.Distance(anchor.position, worldPoint) / Mathf.Max(0.05f, radius);
                if (i != AnchorBody && anchor == rig.transform)
                    score += 0.25f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            return best;
        }

        private static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 point)
        {
            Vector3 ab = b - a;
            float lengthSqr = ab.sqrMagnitude;
            if (lengthSqr < 0.000001f)
                return a;
            float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / lengthSqr);
            return a + ab * t;
        }

        public static int GetActorNumber(VRRig rig)
        {
            if (rig == null)
                return 0;
            try
            {
                NetPlayer player = rig.GetPlayer();
                if (player != null && !player.IsNull)
                    return player.ActorNumber;
            }
            catch
            {
                // Fall back to local check below.
            }
            if (rig.isLocal)
                return GoreNetwork.LocalActorNumber;
            return 0;
        }

        private static VRRig ResolveRig(int actor)
        {
            if (actor <= 0)
                return null;

            try
            {
                VRRig local = VRRig.LocalRig;
                if (local != null && GetActorNumber(local) == actor)
                    return local;

                NetworkSystem net = ManagerRegistry.NetworkSystem;
                if (net != null)
                {
                    NetPlayer player = net.GetPlayer(actor);
                    if (player != null && !player.IsNull)
                    {
                        VRRig rig = Managers_GetRig(player);
                        if (rig != null)
                            return rig;
                    }
                }

                IReadOnlyList<VRRig> rigs = VRRigCache.ActiveRigs;
                if (rigs != null)
                {
                    for (int i = 0; i < rigs.Count; i++)
                    {
                        VRRig rig = rigs[i];
                        if (rig != null && GetActorNumber(rig) == actor)
                            return rig;
                    }
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
            return null;
        }

        private static VRRig Managers_GetRig(NetPlayer player)
        {
            try { return Vorx.Extensions.Players.GetVRRigFromPlayer(player); }
            catch { return null; }
        }

        private static int NextSeed()
        {
            int seed = 0;
            for (int i = 0; i < 8; i++)
            {
                seed = UnityEngine.Random.Range(1, int.MaxValue);
                if (seed != 0)
                    break;
            }
            return seed;
        }

        private static long WoundKey(int senderActor, int seed) =>
            ((long)(uint)senderActor << 32) | (uint)seed;

        private static bool IsFinite(Vector3 value) =>
            !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z)
            && !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);

        // ---------------------------------------------------------------------------------------
        // Public cleanup and resync accessors
        // ---------------------------------------------------------------------------------------

        public static List<WoundRecord> GetLocalWoundRecords()
        {
            List<WoundRecord> result = new List<WoundRecord>();
            int local = GoreNetwork.LocalActorNumber;
            for (int i = 0; i < records.Count; i++)
                if (records[i].SenderActor == local)
                    result.Add(records[i]);
            return result;
        }

        public static void ClearStains()
        {
            foreach (KeyValuePair<VRRig, RigState> pair in states)
                if (pair.Value != null)
                    DestroyStainRenderer(pair.Value);
        }

        public static void ClearForActor(int actorNumber)
        {
            if (actorNumber <= 0)
                return;

            List<RigState> remove = null;
            foreach (KeyValuePair<VRRig, RigState> pair in states)
            {
                if (pair.Value != null && pair.Value.actor == actorNumber)
                {
                    if (remove == null)
                        remove = new List<RigState>();
                    remove.Add(pair.Value);
                }
            }
            if (remove != null)
                for (int i = 0; i < remove.Count; i++)
                    RemoveState(remove[i]);

            for (int i = records.Count - 1; i >= 0; i--)
            {
                WoundRecord record = records[i];
                if (record.TargetActor == actorNumber || record.SenderActor == actorNumber)
                    records.RemoveAt(i);
            }

            uint leavingActor = (uint)actorNumber;
            seenWounds.RemoveWhere(key => (uint)(key >> 32) == leavingActor);
        }

        public static void ClearAll()
        {
            List<RigState> all = new List<RigState>(states.Values);
            states.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                RigState state = all[i];
                if (state == null)
                    continue;
                for (int w = 0; w < state.wounds.Count; w++)
                    if (state.wounds[w] != null)
                        Object.Destroy(state.wounds[w]);
                state.wounds.Clear();
                DestroyStainRenderer(state);
            }
            records.Clear();
            seenWounds.Clear();
        }
    }
}
