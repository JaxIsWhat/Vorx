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
using Vorx.Core;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Vorx.Modules.Categories
{
    public static class GoreEffects
    {
        public const int MaxDebris = 48;

        private static readonly List<GorePool> pools = new List<GorePool>();
        private static readonly List<GameObject> debris = new List<GameObject>();
        private static readonly List<GameObject> transients = new List<GameObject>();

        public static int PoolCount => pools.Count;
        public static int DebrisCount => debris.Count;

        private static void TrackTransient(GameObject transient)
        {
            if (transient == null)
                return;
            for (int i = transients.Count - 1; i >= 0; i--)
                if (transients[i] == null)
                    transients.RemoveAt(i);
            transients.Add(transient);
        }

        public static void SpawnBloodBurst(Vector3 point, Vector3 direction, bool big, float scale = 1f)
        {
            if (!Gore.bloodParticlesEnabled || !GoreMaterials.EnsureCreated())
                return;

            try
            {
                float intensity = Mathf.Clamp(Gore.intensityPercent / 100f, 0.25f, 2.2f);
                int count = Mathf.RoundToInt((big ? 42f : 18f) * intensity);
                count = Mathf.Clamp(count, 4, 110);
                if (direction.sqrMagnitude < 0.0001f)
                    direction = Vector3.up;
                float safeScale = Mathf.Clamp(scale, 0.5f, 2f);

                GameObject go = new GameObject("VorxGoreBloodBurst");
                go.transform.position = point;
                go.transform.rotation = big ? Quaternion.identity : Quaternion.LookRotation((direction.normalized + Vector3.up * 0.15f).normalized, Vector3.up);

                ParticleSystem particles = go.AddComponent<ParticleSystem>();
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                ParticleSystem.MainModule main = particles.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = 0.22f;
                main.startDelay = 0f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.82f);
                float speedScale = Mathf.Lerp(0.75f, 1.25f, Mathf.InverseLerp(0.5f, 2f, safeScale));
                main.startSpeed = big
                    ? new ParticleSystem.MinMaxCurve(2.8f * speedScale, 7.4f * speedScale)
                    : new ParticleSystem.MinMaxCurve(1.9f * speedScale, 5.4f * speedScale);
                main.startSize = new ParticleSystem.MinMaxCurve(0.028f * safeScale, 0.078f * safeScale);
                main.startColor = new ParticleSystem.MinMaxGradient(GoreMaterials.BloodLightColor, GoreMaterials.BloodDarkColor);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 2.35f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = count + 8;

                ParticleSystem.EmissionModule emission = particles.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;
                emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)count) });

                ParticleSystem.ShapeModule shape = particles.shape;
                shape.enabled = true;
                shape.shapeType = big ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
                shape.radius = big ? 0.075f * safeScale : 0.018f * safeScale;
                shape.angle = big ? 90f : 30f;

                Gradient fade = new Gradient();
                fade.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) });
                ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
                colorOverLifetime.enabled = true;
                colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

                ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
                if (renderer == null)
                    renderer = go.AddComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = GoreMaterials.Particle;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                particles.Play(true);
                TrackTransient(go);
                Object.Destroy(go, 4f);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        public static void SpawnBloodPool(Vector3 around, float sizeScale, float thicknessScale = 1f)
        {
            if (!Gore.bloodPoolsEnabled || !GoreMaterials.EnsureCreated())
                return;

            try
            {
                if (!TryFindFloor(around, out RaycastHit ground))
                    return;

                PrunePools();
                while (pools.Count >= Gore.MaxBloodPools)
                {
                    GorePool oldest = pools[0];
                    pools.RemoveAt(0);
                    if (oldest != null)
                        Object.Destroy(oldest.gameObject);
                }

                float intensity = Mathf.Clamp(Gore.intensityPercent / 100f, 0.4f, 1.8f);
                float radius = Mathf.Clamp(0.27f * sizeScale * Mathf.Lerp(0.75f, 1.15f, Mathf.InverseLerp(0.4f, 1.8f, intensity)) + Random.Range(-0.035f, 0.055f), 0.14f, 0.78f);
                float thickness = 0.022f * Mathf.Clamp(thicknessScale, 0.6f, 1.5f);
                Vector3 targetScale = new Vector3(radius * 2f, thickness, radius * 2f);
                Vector3 initialScale = new Vector3(targetScale.x * 0.28f, targetScale.y, targetScale.z * 0.28f);
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, ground.normal);

                GameObject root = GoreMaterials.CreateShape(PrimitiveType.Sphere, "VorxGoreBloodPool", null,
                    ground.point + ground.normal * (thickness * 0.35f), rotation, initialScale, GoreMaterials.Gore, false);
                root.layer = 2;

                AddPoolLobe(root.transform, new Vector3(0.52f, 0f, 0.18f), new Vector3(0.62f, 1f, 0.55f));
                AddPoolLobe(root.transform, new Vector3(-0.34f, 0f, 0.42f), new Vector3(0.5f, 1f, 0.48f));
                AddPoolLobe(root.transform, new Vector3(0.12f, 0f, -0.46f), new Vector3(0.44f, 1f, 0.52f));

                GorePool pool = root.AddComponent<GorePool>();
                pool.Initialize(initialScale, targetScale, Time.time, Random.Range(0.7f, 1.15f));
                pools.Add(pool);
                Object.Destroy(root, Random.Range(28f, 40f));
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static void AddPoolLobe(Transform root, Vector3 localPosition, Vector3 localScale)
        {
            GameObject lobe = GoreMaterials.CreateShape(PrimitiveType.Sphere, "Lobe", root, localPosition, Quaternion.identity, localScale, GoreMaterials.Gore, false);
            lobe.layer = 2;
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

        public static void SpawnGoreChunks(Vector3 point, Vector3 direction, float scale, int count, bool includeBone)
        {
            if (!Gore.debrisEnabled || count <= 0 || !GoreMaterials.EnsureCreated())
                return;

            try
            {
                PruneDebris();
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
                    float size = Random.Range(0.05f, 0.095f) * safeScale;
                    PrimitiveType type = bone ? PrimitiveType.Capsule : PrimitiveType.Sphere;
                    Vector3 localScale = bone
                        ? new Vector3(size * 0.65f, size * 1.2f, size * 0.65f)
                        : new Vector3(size, size * Random.Range(0.75f, 1.05f), size * Random.Range(0.8f, 1.15f));
                    Vector3 position = point + Random.insideUnitSphere * (0.085f * safeScale);
                    Quaternion rotation = Random.rotationUniform;

                    GameObject chunk = GoreMaterials.CreateShape(type, bone ? "VorxGoreBoneChunk" : "VorxGoreMeatChunk", null,
                        position, rotation, localScale, bone ? GoreMaterials.Bone : GoreMaterials.Gore, true);
                    chunk.layer = layer;

                    Rigidbody body = chunk.AddComponent<Rigidbody>();
                    body.mass = bone ? Random.Range(0.16f, 0.28f) : Random.Range(0.2f, 0.42f);
                    body.linearDamping = 0.12f;
                    body.angularDamping = 0.5f;
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    body.maxAngularVelocity = 18f;
                    body.linearVelocity = baseDirection * Random.Range(1.8f, 4.6f) + Random.insideUnitSphere * 1.5f + Vector3.up * Random.Range(0.45f, 1.85f);
                    body.angularVelocity = Random.insideUnitSphere * 10f;

                    debris.Add(chunk);
                    Object.Destroy(chunk, Random.Range(16f, 25f));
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

        private static void PrunePools()
        {
            for (int i = pools.Count - 1; i >= 0; i--)
                if (pools[i] == null)
                    pools.RemoveAt(i);
        }

        private static void PruneDebris()
        {
            for (int i = debris.Count - 1; i >= 0; i--)
                if (debris[i] == null)
                    debris.RemoveAt(i);
        }

        public static void ClearAll()
        {
            for (int i = 0; i < pools.Count; i++)
                if (pools[i] != null)
                    Object.Destroy(pools[i].gameObject);
            pools.Clear();

            for (int i = 0; i < debris.Count; i++)
                if (debris[i] != null)
                    Object.Destroy(debris[i]);
            debris.Clear();

            for (int i = 0; i < transients.Count; i++)
                if (transients[i] != null)
                    Object.Destroy(transients[i]);
            transients.Clear();
        }
    }

    public sealed class GorePool : MonoBehaviour
    {
        private Vector3 initialScale = Vector3.one;
        private Vector3 targetScale = Vector3.one;
        private float startTime;
        private float growDuration = 0.9f;

        public void Initialize(Vector3 initial, Vector3 target, float time, float duration)
        {
            initialScale = initial;
            targetScale = target;
            startTime = time;
            growDuration = Mathf.Max(0.05f, duration);
            transform.localScale = initialScale;
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.time - startTime) / growDuration);
            t = t * t * (3f - 2f * t);
            transform.localScale = Vector3.Lerp(initialScale, targetScale, t);
        }
    }
}
