/*
 * Vorx  Modules/Categories/GoreEffects.cs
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

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vorx.Core;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Vorx.Modules.Categories
{
    public static class GoreEffects
    {
        public const int MaxDecals = 260;
        public const int MaxDebris = 110;

        private static readonly List<GameObject> decals = new List<GameObject>();
        private static readonly List<GameObject> pools = new List<GameObject>();
        private static readonly List<GameObject> debris = new List<GameObject>();
        private static readonly List<GameObject> transients = new List<GameObject>();

        private static GameObject screenRoot;
        private static GoreScreenBlood screenBlood;
        private static float nextSoundTime;
        private static readonly RaycastHit[] surfaceHits = new RaycastHit[32];

        public static int PoolCount => pools.Count;
        public static int DebrisCount => debris.Count;
        public static int DecalCount => decals.Count;

        private static bool EnsureAssets()
        {
            try { return GoreMaterials.EnsureCreated() && GoreAssets.EnsureLoaded(); }
            catch { return false; }
        }

        private static void TrackTransient(GameObject transient)
        {
            if (transient == null)
                return;
            Prune(transients);
            transients.Add(transient);
        }

        private static void Track(GameObject item, List<GameObject> list, int max)
        {
            if (item == null)
                return;
            Prune(list);
            list.Add(item);
            while (list.Count > max)
            {
                GameObject oldest = list[0];
                list.RemoveAt(0);
                if (oldest != null)
                    Object.Destroy(oldest);
            }
        }

        private static void Prune(List<GameObject> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] == null)
                    list.RemoveAt(i);
        }

        public static void SpawnBloodBurst(Vector3 point, Vector3 direction, bool big, float scale = 1f)
        {
            if (!Gore.bloodParticlesEnabled || !EnsureAssets())
                return;

            try
            {
                float intensity = Mathf.Clamp(Gore.intensityPercent / 100f, 0.25f, 2.2f);
                float safeScale = Mathf.Clamp(scale, 0.5f, 2f);
                Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.up;
                Color blood = GoreMaterials.BloodColor;
                Color mist = new Color(Mathf.Clamp01(blood.r * 0.55f + 0.05f), Mathf.Clamp01(blood.g * 0.3f), Mathf.Clamp01(blood.b * 0.3f), 0.4f);

                int dropCount = Mathf.Clamp(Mathf.RoundToInt((big ? 36f : 15f) * intensity), 3, 110);
                int mistCount = Mathf.Clamp(Mathf.RoundToInt((big ? 12f : 5f) * intensity), 1, 28);

                SpawnParticles("VorxGoreMist", point, dir, mistCount, GoreAssets.Mist, mist,
                    0.06f * safeScale, 0.19f * safeScale, 0.25f, 1.25f, 0.12f, 0.35f, 0.9f, false, 75f);
                SpawnParticles("VorxGoreDrops", point, dir, dropCount, GoreAssets.Drop, blood,
                    0.008f * safeScale, 0.032f * safeScale, big ? 2.4f : 1.6f, big ? 6.8f : 4.8f, 1.15f, 0.5f, 1.2f, true, big ? 75f : 32f);

                if (big)
                    SpawnSound(point, GoreAssets.Splat, 0.65f);
                else if (Random.value < 0.25f)
                    SpawnSound(point, GoreAssets.DripSound, 0.35f);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void SpawnParticles(string name, Vector3 pos, Vector3 dir, int count, Material material, Color color,
            float sizeMin, float sizeMax, float speedMin, float speedMax, float gravity, float lifeMin, float lifeMax,
            bool collide, float cone)
        {
            if (count <= 0 || material == null)
                return;

            GameObject go = new GameObject(name);
            go.layer = 2;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.0001f ? dir : Vector3.up, Vector3.up);

            ParticleSystem particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.35f;
            main.startDelay = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = color;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count + 8;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = cone;
            shape.radius = cone < 15f ? 0.012f : 0.04f;

            if (collide)
            {
                ParticleSystem.CollisionModule collision = particles.collision;
                collision.enabled = true;
                collision.type = (ParticleSystemCollisionType)1;
                collision.dampen = new ParticleSystem.MinMaxCurve(0.6f);
                collision.bounce = new ParticleSystem.MinMaxCurve(0.05f);
                collision.lifetimeLoss = new ParticleSystem.MinMaxCurve(0.85f);
                collision.sendCollisionMessages = false;
            }
            else
            {
                ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
                sizeOverLifetime.enabled = true;
                sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 1f));

                ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
                colorOverLifetime.enabled = true;
                Gradient fade = new Gradient();
                fade.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0f, 1f) });
                colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);
            }

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer == null)
                renderer = go.AddComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            if (collide)
            {
                renderer.renderMode = (ParticleSystemRenderMode)1;
                renderer.velocityScale = 0.018f;
                renderer.lengthScale = 1f;
            }
            else
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            particles.Play(true);
            TrackTransient(go);
            Object.Destroy(go, 3.5f);
        }

        public static void SpawnDrip(Vector3 pos, float scale = 1f)
        {
            if (!Gore.bloodParticlesEnabled || !EnsureAssets())
                return;
            try
            {
                float safeScale = Mathf.Clamp(scale, 0.4f, 2f);
                Color blood = GoreMaterials.BloodColor;
                SpawnParticles("VorxGoreDrip", pos, Vector3.down, 1, GoreAssets.Drop, blood,
                    0.012f * safeScale, 0.022f * safeScale, 0.05f, 0.3f, 1f, 0.7f, 1.15f, true, 12f);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static void SpawnBloodPool(Vector3 around, float sizeScale, float thicknessScale = 1f)
        {
            if (!Gore.bloodPoolsEnabled || !EnsureAssets())
                return;

            try
            {
                if (!TryFindFloor(around, out RaycastHit ground))
                    return;

                Prune(pools);
                while (pools.Count >= Gore.MaxBloodPools)
                {
                    GameObject oldest = pools[0];
                    pools.RemoveAt(0);
                    if (oldest != null)
                        Object.Destroy(oldest);
                }

                float intensity = Mathf.Clamp(Gore.intensityPercent / 100f, 0.4f, 1.8f);
                float finalSize = Mathf.Clamp(
                    Random.Range(0.55f, 0.78f) * Mathf.Clamp(sizeScale, 0.4f, 2.2f) * Mathf.Lerp(0.75f, 1.2f, Mathf.InverseLerp(0.4f, 1.8f, intensity)),
                    0.22f, 1.75f);
                finalSize = FitDecal(ground.point, ground.normal, finalSize);

                Material material = GoreAssets.Pools[Random.Range(0, GoreAssets.Pools.Length)];
                GameObject pool = CreateQuad("VorxGorePool", material);
                pool.transform.position = ground.point + ground.normal * Random.Range(0.003f, 0.007f);
                pool.transform.rotation = Quaternion.FromToRotation(Vector3.back, ground.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                pool.transform.localScale = Vector3.one * (finalSize * 0.2f);
                pool.AddComponent<GoreGrow>().Init(finalSize, Random.Range(0.7f, 1.2f));
                pool.AddComponent<GoreFader>().Init(Mathf.Max(30f, Gore.decalSeconds * 3f), 1f);
                Track(pool, pools, Gore.MaxBloodPools);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static bool TryFindFloor(Vector3 around, out RaycastHit ground)
        {
            ground = default;
            RaycastHit[] hits = Physics.RaycastAll(around + Vector3.up * 0.55f, Vector3.down, 8f, Gore.RaycastMask, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.normal.y < 0.5f)
                    continue;
                if (hit.rigidbody != null)
                    continue;
                if (hit.collider.GetComponentInParent<VRRig>() != null)
                    continue;
                if (hit.collider.GetComponentInParent<GorePart>() != null)
                    continue;
                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    ground = hit;
                }
            }
            return bestDistance < float.MaxValue;
        }

        private static bool TrySurface(Vector3 from, Vector3 direction, float distance, out RaycastHit best)
        {
            best = default;
            float bestDistance = float.MaxValue;
            int count = Physics.RaycastNonAlloc(from, direction, surfaceHits, distance, Gore.RaycastMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = surfaceHits[i];
                if (hit.collider == null)
                    continue;
                if (hit.collider.attachedRigidbody != null)
                    continue;
                if (hit.collider.GetComponentInParent<VRRig>() != null)
                    continue;
                if (hit.collider.GetComponentInParent<GorePart>() != null)
                    continue;
                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    best = hit;
                }
            }
            return bestDistance < float.MaxValue;
        }

        private static bool Backed(Vector3 point, Vector3 normal)
        {
            return TrySurface(point + normal * 0.06f, -normal, 0.14f, out _);
        }

        private static float FitDecal(Vector3 point, Vector3 normal, float size)
        {
            Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 bitangent = Vector3.Cross(normal, tangent);
            for (int i = 0; i < 2; i++)
            {
                float offset = size * 0.3f;
                if (Backed(point + tangent * offset, normal)
                    && Backed(point - tangent * offset, normal)
                    && Backed(point + bitangent * offset, normal)
                    && Backed(point - bitangent * offset, normal))
                    break;
                size *= 0.5f;
            }
            return Mathf.Max(size, 0.06f);
        }

        private static GameObject CreateQuad(string name, Material material)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.layer = 2;
            Collider collider = quad.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Object.Destroy(collider);
            }
            MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return quad;
        }

        public static void SpawnDecal(Vector3 point, Vector3 normal, float size, int seed = 0)
        {
            if (!Gore.bloodDecalsEnabled || !EnsureAssets() || normal.sqrMagnitude < 0.0001f)
                return;

            try
            {
                normal.Normalize();
                size = FitDecal(point, normal, Mathf.Clamp(size, 0.05f, 1.5f));
                Material material = GoreAssets.Splats[GoreAssets.RangeInt(seed, 11, 0, GoreAssets.Splats.Length)];
                Quaternion turn = Quaternion.FromToRotation(Vector3.back, normal)
                    * Quaternion.Euler(0f, 0f, GoreAssets.Range(seed, 12, 0f, 360f));
                Mark("VorxGoreSplat", material, point, normal, turn, size, size, 0.97f);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void Mark(string name, Material material, Vector3 pos, Vector3 normal, Quaternion turn, float width, float height, float alpha)
        {
            GameObject quad = CreateQuad(name, material);
            quad.transform.position = pos + normal * Random.Range(0.006f, 0.014f);
            quad.transform.rotation = turn;
            quad.transform.localScale = new Vector3(width, height, 1f);
            quad.AddComponent<GoreFader>().Init(Mathf.Max(4f, Gore.decalSeconds), alpha);
            Track(quad, decals, MaxDecals);
        }

        public static void SpawnStreak(Vector3 point, Vector3 normal, Vector3 along, float size)
        {
            if (!Gore.bloodDecalsEnabled || !EnsureAssets() || normal.sqrMagnitude < 0.0001f)
                return;

            try
            {
                normal.Normalize();
                Vector3 direction = along - normal * Vector3.Dot(along, normal);
                if (direction.sqrMagnitude < 0.0001f)
                    direction = Vector3.Cross(normal, Mathf.Abs(normal.x) > 0.9f ? Vector3.up : Vector3.right);
                direction.Normalize();
                float length = Mathf.Clamp(size * Random.Range(1.5f, 4f), size, size * 4f);
                Material material = GoreAssets.Streaks[Random.Range(0, GoreAssets.Streaks.Length)];
                Mark("VorxGoreStreak", material, point, normal,
                    Quaternion.LookRotation(-normal, direction), size, length, 0.95f);
                if (Mathf.Abs(normal.y) < 0.35f && size > 0.09f)
                    SpawnTrickle(point, normal, size);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static void SpawnImpact(Vector3 point, Vector3 normal, Vector3 velocity, float size)
        {
            if (!Gore.bloodDecalsEnabled || !EnsureAssets() || normal.sqrMagnitude < 0.0001f)
                return;

            try
            {
                normal.Normalize();
                float speed = velocity.magnitude;
                if (speed < 0.001f)
                {
                    SpawnDecal(point, normal, size);
                    return;
                }

                float perpendicular = Mathf.Abs(Vector3.Dot(velocity / speed, normal));
                Vector3 tangent = velocity - normal * Vector3.Dot(velocity, normal);
                if (perpendicular > 0.6f || tangent.sqrMagnitude < 0.0001f)
                {
                    SpawnDecal(point, normal, size);
                }
                else
                {
                    float stretch = Mathf.Clamp(1f / Mathf.Max(perpendicular, 0.2f), 1.5f, 4f);
                    Vector3 along = tangent.normalized;
                    Material material = GoreAssets.Streaks[Random.Range(0, GoreAssets.Streaks.Length)];
                    Mark("VorxGoreStreak", material, point, normal,
                        Quaternion.LookRotation(-normal, along), size, size * stretch, 0.95f);
                }
                if (Mathf.Abs(normal.y) < 0.35f && size > 0.09f)
                    SpawnTrickle(point, normal, size);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static void SpawnTrickle(Vector3 point, Vector3 normal, float size)
        {
            if (!Gore.bloodDecalsEnabled || !EnsureAssets() || normal.sqrMagnitude < 0.0001f)
                return;

            try
            {
                normal.Normalize();
                Vector3 down = Vector3.down - normal * Vector3.Dot(Vector3.down, normal);
                if (down.sqrMagnitude < 0.0001f)
                    return;
                down.Normalize();
                float length = Mathf.Clamp(size * Random.Range(1.5f, 4f), 0.05f, 1.4f);
                for (int i = 0; i < 3; i++)
                {
                    if (Backed(point + down * length, normal))
                        break;
                    length *= 0.5f;
                }
                GameObject run = CreateQuad("VorxGoreRun", GoreAssets.Trickle);
                run.transform.rotation = Quaternion.LookRotation(-normal, -down);
                run.AddComponent<GoreRun>().Init(point + normal * Random.Range(0.004f, 0.006f), down, size * 0.22f, length, Random.Range(3f, 8f));
                run.AddComponent<GoreFader>().Init(Mathf.Max(4f, Gore.decalSeconds), 0.95f);
                Track(run, decals, MaxDecals);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static void SpawnDecalsBelow(Vector3 pos, float spread, float size, int count, int seed)
        {
            if (!Gore.bloodDecalsEnabled || !EnsureAssets())
                return;

            for (int i = 0; i < count; i++)
            {
                Vector3 origin = pos + new Vector3(
                    GoreAssets.Range(seed, i * 7 + 1, -spread, spread),
                    0.85f,
                    GoreAssets.Range(seed, i * 7 + 2, -spread, spread));
                if (TrySurface(origin, Vector3.down, 7f, out RaycastHit hit))
                    SpawnDecal(hit.point, hit.normal, size * GoreAssets.Range(seed, i * 7 + 3, 0.75f, 1.35f), seed + i * 17);
            }
        }

        public static GameObject SpawnAttachedWound(Transform anchor, Vector3 worldPoint, Vector3 worldNormal, float size, int seed, bool bleeder)
        {
            if (anchor == null || !EnsureAssets())
                return null;

            try
            {
                Vector3 normal = worldNormal.sqrMagnitude > 0.0001f ? worldNormal.normalized : anchor.forward;
                Material material = GoreAssets.Splats[GoreAssets.RangeInt(seed, 23, 0, GoreAssets.Splats.Length)];
                GameObject quad = CreateQuad("VorxGoreWound", material);
                quad.transform.position = worldPoint + normal * 0.008f;
                quad.transform.rotation = Quaternion.FromToRotation(Vector3.back, normal)
                    * Quaternion.Euler(0f, 0f, GoreAssets.Range(seed, 24, 0f, 360f));
                quad.transform.SetParent(anchor, true);

                Vector3 parentScale = anchor.lossyScale;
                float sx = Mathf.Max(Mathf.Abs(parentScale.x), 0.0001f);
                float sy = Mathf.Max(Mathf.Abs(parentScale.y), 0.0001f);
                quad.transform.localScale = new Vector3(
                    size * GoreAssets.Range(seed, 25, 0.8f, 1.15f) / sx,
                    size * GoreAssets.Range(seed, 26, 0.65f, 0.95f) / sy,
                    1f);

                float lifetime = Mathf.Max(18f, Gore.decalSeconds * 2f);
                quad.AddComponent<GoreFader>().Init(lifetime, 0.97f);
                if (bleeder)
                    GoreBleeder.Attach(quad, 14f, 4f, Mathf.Max(0.5f, size * 7f));
                return quad;
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
                return null;
            }
        }

        public static void SpawnGoreChunks(Vector3 point, Vector3 direction, float scale, int count, bool includeBone)
        {
            if (!Gore.debrisEnabled || count <= 0 || !EnsureAssets())
                return;

            try
            {
                Prune(debris);
                if (direction.sqrMagnitude < 0.0001f)
                    direction = Vector3.up;
                Vector3 baseDirection = direction.normalized;
                float safeScale = Mathf.Clamp(scale, 0.5f, 2f);
                int layer = References.PhysicsLayer;

                for (int i = 0; i < count; i++)
                {
                    while (debris.Count >= MaxDebris)
                    {
                        GameObject oldest = debris[0];
                        debris.RemoveAt(0);
                        if (oldest != null)
                            Object.Destroy(oldest);
                    }

                    bool bone = includeBone && i == count - 1;
                    if (!bone && Random.value < 0.16f)
                    {
                        GameObject organ = GoreAssets.CreateOrgan(Random.Range(0, 5), null);
                        if (organ != null)
                        {
                            organ.layer = layer;
                            organ.transform.position = point + Random.insideUnitSphere * (0.08f * safeScale);
                            organ.transform.rotation = Random.rotationUniform;
                            organ.transform.localScale = Vector3.one * (Random.Range(0.85f, 1.4f) * safeScale);
                            SphereCollider organCollider = organ.AddComponent<SphereCollider>();
                            organCollider.radius = 0.07f;
                            Rigidbody organBody = organ.AddComponent<Rigidbody>();
                            organBody.mass = Random.Range(0.18f, 0.32f);
                            organBody.linearDamping = 0.14f;
                            organBody.angularDamping = 0.55f;
                            organBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                            organBody.maxAngularVelocity = 16f;
                            organBody.linearVelocity = baseDirection * Random.Range(1.6f, 4.2f) + Random.insideUnitSphere * 1.4f + Vector3.up * Random.Range(0.4f, 1.7f);
                            organBody.angularVelocity = Random.insideUnitSphere * 9f;
                            debris.Add(organ);
                            Object.Destroy(organ, Random.Range(16f, 26f));
                            continue;
                        }
                    }

                    bool furry = !bone && Random.value < 0.22f;
                    Mesh mesh = bone ? GoreAssets.BoneMesh : (Random.value < 0.55f ? GoreAssets.ChunkMesh : GoreAssets.MeatMesh);
                    Material material = bone ? GoreAssets.Bone : (furry ? GoreAssets.Fur : GoreAssets.Flesh);
                    if (mesh == null)
                        continue;

                    GameObject chunk = new GameObject(bone ? "VorxGoreBoneChunk" : "VorxGoreMeatChunk");
                    chunk.layer = layer;
                    chunk.transform.position = point + Random.insideUnitSphere * (0.085f * safeScale);
                    chunk.transform.rotation = Random.rotationUniform;
                    float scaleFactor = Random.Range(0.85f, 1.7f) * safeScale;
                    chunk.transform.localScale = Vector3.one * scaleFactor;

                    MeshFilter filter = chunk.AddComponent<MeshFilter>();
                    filter.sharedMesh = mesh;
                    MeshRenderer renderer = chunk.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    renderer.receiveShadows = false;

                    SphereCollider collider = chunk.AddComponent<SphereCollider>();
                    collider.radius = 0.045f;

                    Rigidbody body = chunk.AddComponent<Rigidbody>();
                    body.mass = bone ? Random.Range(0.16f, 0.28f) : Random.Range(0.2f, 0.42f);
                    body.linearDamping = 0.12f;
                    body.angularDamping = 0.5f;
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    body.maxAngularVelocity = 18f;
                    body.linearVelocity = baseDirection * Random.Range(1.8f, 4.6f) + Random.insideUnitSphere * 1.5f + Vector3.up * Random.Range(0.45f, 1.85f);
                    body.angularVelocity = Random.insideUnitSphere * 10f;

                    debris.Add(chunk);
                    Object.Destroy(chunk, Random.Range(16f, 26f));
                }
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static void SpawnTracer(Vector3 from, Vector3 to, Color color)
        {
            try
            {
                if (!GoreMaterials.EnsureCreated())
                    return;
                GameObject go = new GameObject("VorxGoreTracer");
                go.layer = 2;
                LineRenderer line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.SetPosition(0, from);
                line.SetPosition(1, to);
                line.startWidth = 0.018f;
                line.endWidth = 0.006f;
                line.startColor = color;
                line.endColor = new Color(color.r, color.g, color.b, 0.25f);
                line.numCapVertices = 2;
                line.sharedMaterial = GoreMaterials.Tracer;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                TrackTransient(go);
                Object.Destroy(go, 0.08f);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static void SpawnMuzzleFlash(Vector3 point, Vector3 direction)
        {
            try
            {
                if (!GoreMaterials.EnsureCreated())
                    return;
                GameObject flash = GoreMaterials.CreateShape(PrimitiveType.Sphere, "VorxGoreMuzzleFlash", null,
                    point, Quaternion.LookRotation(direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.forward),
                    Vector3.one * Random.Range(0.075f, 0.11f), GoreMaterials.Flash, false);
                flash.layer = 2;
                TrackTransient(flash);
                Object.Destroy(flash, 0.055f);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static void SpawnSound(Vector3 position, AudioClip clip, float volume = 1f)
        {
            if (clip == null || !Gore.bloodSoundsEnabled || !GoreAssets.EnsureLoaded())
                return;

            try
            {
                float soundVolume = Gore.SoundVolume * Mathf.Clamp(volume, 0f, 2f);
                if (soundVolume <= 0.001f)
                    return;
                if (Time.unscaledTime < nextSoundTime)
                    return;
                nextSoundTime = Time.unscaledTime + 0.03f;
                GameObject go = new GameObject("VorxGoreSound");
                go.layer = 2;
                go.transform.position = position;
                AudioSource source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = clip;
                source.volume = soundVolume;
                source.pitch = Random.Range(0.9f, 1.1f);
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 1f;
                source.maxDistance = 20f;
                source.Play();
                TrackTransient(go);
                Object.Destroy(go, 1.6f);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static GameObject SpawnDangle(Transform parent, Vector3 localOffset, float length, float thickness, bool gut = false)
        {
            return GoreDangle.Spawn(parent, localOffset, length, thickness, gut);
        }

        public static void SetScreenBlood(float amount)
        {
            if (!Gore.screenBloodEnabled || !EnsureAssets())
                return;

            try
            {
                EnsureScreenOverlay();
                if (screenBlood != null)
                    screenBlood.Pulse(amount);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void EnsureScreenOverlay()
        {
            if (screenRoot != null && screenBlood != null)
                return;
            if (!GoreAssets.EnsureLoaded())
                return;

            screenRoot = new GameObject("VorxGoreScreenOverlay");
            Canvas canvas = screenRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;

            GameObject imageObject = new GameObject("BloodOverlay", typeof(RectTransform), typeof(RawImage));
            imageObject.transform.SetParent(screenRoot.transform, false);
            RawImage image = imageObject.GetComponent<RawImage>();
            image.texture = GoreAssets.ScreenTexture;
            image.raycastTarget = false;
            image.color = new Color(1f, 1f, 1f, 0f);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            screenBlood = screenRoot.AddComponent<GoreScreenBlood>();
            screenBlood.Init(image);
            TrackTransient(screenRoot);
        }

        public static void ClearScreenBlood()
        {
            if (screenRoot != null)
                Object.Destroy(screenRoot);
            screenRoot = null;
            screenBlood = null;
        }

        public static void ClearAll()
        {
            for (int i = 0; i < pools.Count; i++)
                if (pools[i] != null)
                    Object.Destroy(pools[i]);
            pools.Clear();

            for (int i = 0; i < decals.Count; i++)
                if (decals[i] != null)
                    Object.Destroy(decals[i]);
            decals.Clear();

            for (int i = 0; i < debris.Count; i++)
                if (debris[i] != null)
                    Object.Destroy(debris[i]);
            debris.Clear();

            for (int i = 0; i < transients.Count; i++)
                if (transients[i] != null)
                    Object.Destroy(transients[i]);
            transients.Clear();

            ClearScreenBlood();
        }
    }

    public sealed class GoreFader : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Renderer renderer;
        private MaterialPropertyBlock block;
        private float life = 30f;
        private float age;
        private float alpha = 1f;
        private float next;

        public void Init(float lifeSeconds, float startAlpha)
        {
            renderer = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
            life = Mathf.Max(0.25f, lifeSeconds);
            alpha = Mathf.Clamp01(startAlpha);
            age = 0f;
            next = 0f;
            Apply(alpha, 0f);
        }

        private void Apply(float a, float dry)
        {
            if (renderer == null)
                return;
            Color tint = GoreAssets.IsLoaded ? GoreAssets.BloodTint : Color.white;
            Color color = new Color(
                tint.r * (1f - 0.5f * dry),
                tint.g * (1f - 0.35f * dry),
                tint.b * (1f - 0.45f * dry),
                Mathf.Clamp01(a));
            block.Clear();
            block.SetColor(ColorId, color);
            block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(block);
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= life)
            {
                Destroy(gameObject);
                return;
            }
            if (age < next)
                return;
            next = age + 0.2f;
            float num = age / life;
            Apply(alpha * (1f - num * num * num), Mathf.Clamp01(age / 40f));
        }
    }

    public sealed class GoreGrow : MonoBehaviour
    {
        private float size = 1f;
        private float seconds = 1f;
        private float age;

        public void Init(float finalSize, float growSeconds)
        {
            size = Mathf.Max(0.05f, finalSize);
            seconds = Mathf.Max(0.05f, growSeconds);
            age = 0f;
            Apply(0.2f);
        }

        private void Apply(float t)
        {
            transform.localScale = Vector3.one * (size * t);
        }

        private void Update()
        {
            if (age >= seconds)
                return;
            age += Time.deltaTime;
            float num = Mathf.Clamp01(age / seconds);
            Apply(0.2f + 0.8f * num * (2f - num));
        }
    }

    public sealed class GoreRun : MonoBehaviour
    {
        private Vector3 top;
        private Vector3 down;
        private float width;
        private float length;
        private float seconds;
        private float age;

        public void Init(Vector3 start, Vector3 direction, float w, float l, float time)
        {
            top = start;
            down = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.down;
            width = Mathf.Max(0.01f, w);
            length = Mathf.Max(width, l);
            seconds = Mathf.Max(0.1f, time);
            age = 0f;
            Apply(0.08f);
        }

        private void Apply(float t)
        {
            float currentLength = Mathf.Max(length * t, width);
            transform.localScale = new Vector3(width, currentLength, 1f);
            transform.position = top + down * (currentLength * 0.5f);
        }

        private void Update()
        {
            if (age >= seconds)
                return;
            age += Time.deltaTime;
            float num = Mathf.Clamp01(age / seconds);
            Apply(0.08f + 0.92f * num * (2f - num));
        }
    }

    public sealed class GoreDangle : MonoBehaviour
    {
        private const int PointCount = 5;
        private readonly Vector3[] now = new Vector3[PointCount];
        private readonly Vector3[] before = new Vector3[PointCount];
        private readonly GameObject[] links = new GameObject[PointCount - 1];
        private float segment = 0.05f;
        private float thickness = 0.01f;
        private bool ready;

        public static GameObject Spawn(Transform parent, Vector3 localOffset, float length, float thickness, bool gut = false)
        {
            if (parent == null || !GoreAssets.EnsureLoaded())
                return null;

            try
            {
                GameObject go = new GameObject(gut ? "VorxGoreGuts" : "VorxGoreDangle");
                go.layer = 2;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localOffset;
                GoreDangle dangle = go.AddComponent<GoreDangle>();
                dangle.Init(length, thickness, gut);
                return go;
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
                return null;
            }
        }

        private void Init(float length, float linkThickness, bool gut)
        {
            segment = Mathf.Max(0.01f, length / (PointCount - 1));
            thickness = Mathf.Max(0.002f, linkThickness);
            Mesh mesh = GoreAssets.StrandMesh;
            Material material = gut ? GoreAssets.Gut : GoreAssets.Flesh;
            if (mesh == null || material == null)
                return;

            for (int i = 0; i < PointCount; i++)
                now[i] = before[i] = transform.position + Vector3.down * (segment * i);
            for (int j = 0; j < links.Length; j++)
                links[j] = GoreAssets.CreatePiece("VorxGoreStrand", mesh, material, null);
            ready = true;
            UpdateLinks();
        }

        private void LateUpdate()
        {
            if (!ready)
                return;
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.02f);
            if (dt <= 0f)
                return;

            Vector3 anchorNow = transform.position;
            Vector3 jump = anchorNow - now[0];
            if (jump.sqrMagnitude > 0.25f)
            {
                for (int i = 0; i < PointCount; i++)
                {
                    now[i] += jump;
                    before[i] = now[i];
                }
            }
            now[0] = anchorNow;
            float damping = Mathf.Pow(0.96f, dt * 72f);
            for (int i = 1; i < PointCount; i++)
            {
                Vector3 current = now[i];
                Vector3 velocity = (current - before[i]) * damping + Vector3.down * (9.81f * dt * dt);
                before[i] = current;
                now[i] = current + velocity;
            }
            for (int iteration = 0; iteration < 4; iteration++)
            {
                for (int i = 1; i < PointCount; i++)
                {
                    Vector3 delta = now[i] - now[i - 1];
                    if (delta.sqrMagnitude > 0.000001f)
                        now[i] = now[i - 1] + delta.normalized * segment;
                }
            }
            UpdateLinks();
        }

        private void UpdateLinks()
        {
            for (int i = 0; i < links.Length; i++)
            {
                GameObject link = links[i];
                if (link == null)
                    continue;
                Vector3 delta = now[i + 1] - now[i];
                float distance = delta.magnitude;
                if (distance < 0.001f || distance > 2.5f)
                {
                    link.transform.localScale = Vector3.zero;
                    continue;
                }
                float width = thickness * (1f - 0.12f * i);
                link.transform.position = now[i];
                link.transform.rotation = Quaternion.FromToRotation(Vector3.up, delta / distance);
                link.transform.localScale = new Vector3(width, distance, width);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < links.Length; i++)
                if (links[i] != null)
                    Object.Destroy(links[i]);
        }
    }

    public sealed class GoreBleeder : MonoBehaviour
    {
        private float duration;
        private float stopAfter;
        private float scale = 1f;
        private float age;
        private float nextDrip;

        public static void Attach(GameObject target, float seconds, float stopSeconds, float visualScale)
        {
            if (target == null || seconds <= 0f)
                return;
            GoreBleeder bleeder = target.AddComponent<GoreBleeder>();
            bleeder.duration = seconds;
            bleeder.stopAfter = stopSeconds;
            bleeder.scale = Mathf.Clamp(visualScale, 0.4f, 3f);
            bleeder.nextDrip = Random.Range(0.2f, 0.7f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= stopAfter)
            {
                enabled = false;
                return;
            }
            if (age < nextDrip)
                return;
            float pressure = 1f - Mathf.Clamp01(age / Mathf.Max(0.1f, duration));
            nextDrip = age + (pressure > 0f ? Random.Range(0.3f, 0.65f) : Random.Range(0.9f, 1.8f));
            GoreEffects.SpawnDrip(transform.position, scale);
        }
    }

    public sealed class GoreScreenBlood : MonoBehaviour
    {
        private RawImage image;
        private float current;

        public void Init(RawImage rawImage)
        {
            image = rawImage;
            current = 0f;
            Apply();
        }

        public void Pulse(float amount)
        {
            current = Mathf.Max(current, Mathf.Clamp01(amount));
            Apply();
        }

        private void Update()
        {
            if (image == null)
                return;
            if (!Gore.screenBloodEnabled)
                current = 0f;
            else
                current = Mathf.MoveTowards(current, 0f, Time.unscaledDeltaTime * 0.18f);
            Apply();
        }

        private void Apply()
        {
            if (image == null)
                return;
            Color tint = GoreAssets.IsLoaded ? GoreAssets.ScreenTint : Color.white;
            image.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(current) * 0.88f);
            image.enabled = current > 0.001f && Gore.screenBloodEnabled;
        }
    }
}
