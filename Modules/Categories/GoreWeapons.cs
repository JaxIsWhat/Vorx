/*
 * Vorx  Modules/Categories/GoreWeapons.cs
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
using Vorx.Libraries.Controls;
using Object = UnityEngine.Object;

namespace Vorx.Modules.Categories
{
    public sealed class GoreRuntime : MonoBehaviour
    {
        public static GoreRuntime instance;

        private const float GrabBaseReach = 0.24f;
        private const float GrabPullThreshold = 0.23f;
        private const float GunDamage = 0.9f;
        private const float GunKnockback = 1.7f;
        private const float MeleeBaseCooldown = 0.16f;

        private static readonly float[] MeleeDamage = { 1.15f, 1f, 1.65f, 1.35f, 0.68f };
        private static readonly float[] MeleeKnockback = { 1.5f, 1.15f, 1.9f, 2.7f, 0.95f };
        private static readonly float[] MeleeReach = { 0.56f, 0.74f, 0.72f, 0.72f, 0.66f };
        private static readonly float[] MeleeRadius = { 0.15f, 0.12f, 0.18f, 0.17f, 0.15f };
        private static readonly float[] MeleeCooldown = { 0.34f, 0.28f, 0.46f, 0.55f, 0.22f };

        private sealed class HandGrabState
        {
            public bool wasGripping;
            public GorePart part;
            public Vector3 localPoint;
            public Vector3 handStart;
            public Vector3 handPosition;
            public Vector3 lastHandPosition;
            public Vector3 handVelocity;
            public bool hasSample;
            public bool hasLastSample;
            public float nextGrabAttemptTime;
            public float nextStrainFxTime;
            public float nextStrainHapticTime;
        }

        private sealed class HandPose
        {
            public bool valid;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 up;
            public Vector3 forward;
            public float scale = 1f;
        }

        private readonly HandGrabState[] hands = { new HandGrabState(), new HandGrabState() };
        private readonly HandPose[] poses = { new HandPose(), new HandPose() };

        private GameObject weaponRoot;
        private int builtWeaponIndex = -1;
        private bool builtWeaponLeft;
        private bool rebuildWeapon;

        private GameObject gunRoot;
        private Transform gunMuzzle;
        private bool builtGunLeft;
        private bool rebuildGun;

        private bool lastLeftTriggerHeld;
        private bool lastRightTriggerHeld;
        private bool hasLastMeleePos;
        private Vector3 lastMeleePos;
        private float nextMeleeAttackTime;
        private float nextGunShotTime;

        private bool destroyed;

        public static void Ensure()
        {
            if (instance != null)
                return;

            try
            {
                GameObject runtimeObject = new GameObject("VorxGoreRuntime");
                instance = runtimeObject.AddComponent<GoreRuntime>();
            }
            catch (Exception exception)
            {
                Logs.LogError("Could not create the gore runtime: " + exception);
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Object.Destroy(gameObject);
                return;
            }
            instance = this;
            try { GoreMaterials.EnsureCreated(); }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        private void OnDestroy()
        {
            if (destroyed)
                return;
            destroyed = true;

            if (instance == this)
                instance = null;

            try { GoreRagdoll.DestroyAll(); }
            catch (Exception exception) { Logs.Debug(exception); }
            try { GoreLivePlayer.ClearAll(); }
            catch (Exception exception) { Logs.Debug(exception); }
            try { GoreEffects.ClearAll(); }
            catch (Exception exception) { Logs.Debug(exception); }
            DestroyGunRoot();
            DestroyWeaponRoot();
        }

        public void SyncWeaponVisibility()
        {
            if (!Gore.weaponsEnabled || Gore.gunEnabled)
            {
                if (weaponRoot != null)
                {
                    weaponRoot.SetActive(false);
                    DestroyWeaponRoot();
                }
                ResetMeleeTracking();
            }
            else if (weaponRoot != null && !weaponRoot.activeSelf)
            {
                weaponRoot.SetActive(true);
            }

            if (!Gore.gunEnabled)
            {
                if (gunRoot != null)
                {
                    gunRoot.SetActive(false);
                    DestroyGunRoot();
                }
            }
        }

        public void OnWeaponSettingsChanged()
        {
            rebuildWeapon = true;
            rebuildGun = true;
            ResetMeleeTracking();
            nextMeleeAttackTime = 0f;
            nextGunShotTime = 0f;
        }

        public void ForgetGrabs()
        {
            for (int i = 0; i < hands.Length; i++)
            {
                HandGrabState state = hands[i];
                state.part = null;
                state.wasGripping = false;
                state.hasSample = false;
                state.hasLastSample = false;
                state.handVelocity = Vector3.zero;
                state.nextGrabAttemptTime = 0f;
            }
        }

        private void Update()
        {
            UpdatePoses();

            bool canControl = Vorx.Frontend.Settings.menu == null && !Vorx.Frontend.Keyboard.inTextInput;
            bool leftGripHeld = Controllers.leftGrab;
            bool rightGripHeld = Controllers.rightGrab;
            bool leftTriggerHeld = Controllers.leftTrigger > 0.5f;
            bool rightTriggerHeld = Controllers.rightTrigger > 0.5f;

            UpdateHandInput(0, canControl && leftGripHeld);
            UpdateHandInput(1, canControl && rightGripHeld);

            bool weaponLeft = Gore.weaponHandIndex == 1;
            HandPose toolPose = poses[weaponLeft ? 0 : 1];
            if (canControl)
            {
                if (Gore.gunEnabled)
                {
                    UpdateGun(toolPose, weaponLeft, leftTriggerHeld, rightTriggerHeld);
                    ResetMeleeTracking();
                }
                else if (Gore.weaponsEnabled)
                {
                    UpdateMelee(toolPose, weaponLeft, leftTriggerHeld, rightTriggerHeld);
                }
                else
                {
                    ResetMeleeTracking();
                }
            }
            else
            {
                ResetMeleeTracking();
            }

            lastLeftTriggerHeld = leftTriggerHeld;
            lastRightTriggerHeld = rightTriggerHeld;
        }

        private void FixedUpdate()
        {
            for (int i = 0; i < hands.Length; i++)
            {
                HandGrabState state = hands[i];
                GorePart part = state.part;
                if (!state.hasSample || part == null || part.body == null || !part.gameObject.activeInHierarchy)
                    continue;
                if (part.body.isKinematic)
                    continue;

                Vector3 worldPoint = part.transform.TransformPoint(state.localPoint);
                Vector3 delta = state.handPosition - worldPoint;
                if (!IsFinite(delta))
                    continue;

                Vector3 pointVelocity = part.body.GetPointVelocity(worldPoint);
                Vector3 acceleration = delta * 420f - (pointVelocity - state.handVelocity * 0.6f) * 27f;
                acceleration = Vector3.ClampMagnitude(acceleration, 110f);
                if (!IsFinite(acceleration))
                    continue;

                float partMass = part.body.mass;
                float mass = Mathf.Clamp(GetGrabMass(part), partMass, partMass * 1.5f);
                part.body.AddForceAtPosition(acceleration * mass, worldPoint, ForceMode.Force);
                part.body.WakeUp();
            }
        }

        private void LateUpdate()
        {
            UpdatePoses();

            bool gunVisible = Gore.gunEnabled;
            bool meleeVisible = Gore.weaponsEnabled && !gunVisible;
            bool left = Gore.weaponHandIndex == 1;
            HandPose pose = poses[left ? 0 : 1];

            if (gunVisible)
            {
                if (weaponRoot != null && weaponRoot.activeSelf)
                    weaponRoot.SetActive(false);

                if (gunRoot == null || rebuildGun || builtGunLeft != left)
                {
                    DestroyGunRoot();
                    gunRoot = BuildGun(out gunMuzzle);
                    builtGunLeft = left;
                    rebuildGun = false;
                }
                ApplyToolPose(gunRoot, pose);
            }
            else if (meleeVisible)
            {
                if (gunRoot != null && gunRoot.activeSelf)
                    gunRoot.SetActive(false);

                int index = Mathf.Clamp(Gore.weaponIndex, 0, Gore.WeaponNames.Length - 1);
                if (weaponRoot == null || rebuildWeapon || builtWeaponIndex != index || builtWeaponLeft != left)
                {
                    DestroyWeaponRoot();
                    weaponRoot = BuildMeleeWeapon(index);
                    builtWeaponIndex = index;
                    builtWeaponLeft = left;
                    rebuildWeapon = false;
                }
                ApplyToolPose(weaponRoot, pose);
            }
            else
            {
                if (gunRoot != null && gunRoot.activeSelf)
                    gunRoot.SetActive(false);
                if (weaponRoot != null && weaponRoot.activeSelf)
                    weaponRoot.SetActive(false);
            }
        }

        private void UpdatePoses()
        {
            UpdatePose(true, poses[0]);
            UpdatePose(false, poses[1]);
        }

        private static void UpdatePose(bool left, HandPose pose)
        {
            pose.valid = false;
            try
            {
                if (References.Player == null)
                    return;
                Transform hand = left ? References.LeftHand : References.RightHand;
                if (hand == null)
                    return;

                var data = Controllers.GetTrueHandPosition(left);
                if (!IsFinite(data.position) || !IsFinite(data.forward) || data.forward.sqrMagnitude < 0.0001f)
                    return;

                pose.position = data.position;
                pose.rotation = data.rotation;
                pose.up = IsFinite(data.up) && data.up.sqrMagnitude > 0.0001f ? data.up.normalized : Vector3.up;
                pose.forward = data.forward.normalized;
                pose.scale = Mathf.Clamp(References.Player.scale, 0.55f, 2f);
                pose.valid = true;
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private void UpdateHandInput(int handIndex, bool gripHeld)
        {
            HandGrabState state = hands[handIndex];
            HandPose pose = poses[handIndex];
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                deltaTime = Time.unscaledDeltaTime;
            if (deltaTime <= 0f)
                deltaTime = 0.0001f;

            if (pose.valid)
            {
                if (state.hasLastSample)
                {
                    Vector3 velocity = (pose.position - state.lastHandPosition) / deltaTime;
                    if (IsFinite(velocity))
                        state.handVelocity = Vector3.ClampMagnitude(velocity, 18f);
                }
                else
                {
                    state.handVelocity = Vector3.zero;
                }

                state.lastHandPosition = pose.position;
                state.hasLastSample = true;
                state.handPosition = pose.position;
            }
            else
            {
                state.hasLastSample = false;
                state.handPosition = pose.position;
                state.handVelocity = Vector3.zero;
                if (state.part != null || state.wasGripping)
                {
                    ReleaseGrab(state, false);
                    state.wasGripping = false;
                }
                return;
            }

            if (!gripHeld)
            {
                if (state.wasGripping)
                    ReleaseGrab(state, true);
                state.wasGripping = false;
                state.hasSample = false;
                state.nextGrabAttemptTime = 0f;
                return;
            }

            if (!state.wasGripping)
            {
                state.wasGripping = true;
                state.nextGrabAttemptTime = 0f;
                if (TryStartGrab(handIndex, state, pose))
                    state.hasSample = true;
                return;
            }

            if (state.part != null && (!state.part.gameObject.activeInHierarchy || state.part.body == null))
            {
                state.part = null;
                state.hasSample = false;
            }

            if (state.part == null)
            {
                state.hasSample = false;
                if (Time.time >= state.nextGrabAttemptTime)
                {
                    state.nextGrabAttemptTime = Time.time + 0.12f;
                    if (TryStartGrab(handIndex, state, pose))
                        state.hasSample = true;
                }
                return;
            }

            state.hasSample = true;
            UpdateGrabStrain(handIndex, state, pose);
        }

        private bool TryStartGrab(int handIndex, HandGrabState state, HandPose pose)
        {
            GorePart otherPart = hands[1 - handIndex].part;
            GorePart best = null;
            Vector3 bestPoint = Vector3.zero;
            float bestSqr = float.MaxValue;

            for (int r = 0; r < GoreRagdoll.All.Count; r++)
            {
                GoreRagdoll ragdoll = GoreRagdoll.All[r];
                if (ragdoll == null)
                    continue;
                for (int i = 0; i < ragdoll.Parts.Count; i++)
                {
                    GorePart part = ragdoll.Parts[i];
                    if (part == null || part == otherPart || part.collider == null || part.body == null)
                        continue;
                    if (!part.collider.enabled || !part.collider.gameObject.activeInHierarchy)
                        continue;

                    Vector3 closest = part.collider.ClosestPoint(pose.position);
                    if (!IsFinite(closest))
                        continue;
                    float sqr = (closest - pose.position).sqrMagnitude;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        best = part;
                        bestPoint = closest;
                    }
                }
            }

            float reach = Mathf.Max(0.16f, GrabBaseReach * pose.scale);
            if (best == null || bestSqr > reach * reach)
                return false;

            state.part = best;
            state.localPoint = best.transform.InverseTransformPoint(bestPoint);
            state.handStart = pose.position;
            state.handPosition = pose.position;
            state.hasSample = true;
            state.nextStrainFxTime = 0f;
            state.nextStrainHapticTime = 0f;
            state.nextGrabAttemptTime = 0f;
            best.body.WakeUp();
            Vibrate(handIndex == 0, 0.35f, 0.05f);
            return true;
        }

        private void UpdateGrabStrain(int handIndex, HandGrabState state, HandPose pose)
        {
            GorePart part = state.part;
            if (part == null || !Gore.grabTearingEnabled || !part.IsAttached || !part.severable)
                return;

            float scale = part.ragdoll != null ? part.ragdoll.scale : 1f;
            Vector3 displacement = pose.position - state.handStart;
            float pull = displacement.magnitude;
            float threshold = GrabPullThreshold * scale;
            if (pull <= threshold)
                return;

            float excess = pull - threshold;
            float speed = state.handVelocity.magnitude;
            if (speed < 0.12f && excess < 0.16f * scale)
                return;

            float intensity = Mathf.Clamp(Gore.intensityPercent / 100f, 0.25f, 2f);
            float damageRate = (0.18f + excess * 2.2f + speed * 0.32f) * intensity;
            if (damageRate <= 0f)
                return;

            Vector3 direction = displacement.sqrMagnitude > 0.0001f ? displacement.normalized : pose.forward;
            float damage = damageRate * Mathf.Max(Time.deltaTime, 0.0001f);
            if (part.ApplyGrabDamage(damage, direction))
            {
                Vibrate(handIndex == 0, 0.85f, 0.12f);
                return;
            }

            if (Time.time >= state.nextStrainHapticTime)
            {
                state.nextStrainHapticTime = Time.time + 0.14f;
                Vibrate(handIndex == 0, 0.18f + Mathf.Clamp01(excess * 3f) * 0.25f, 0.04f);
            }

            if (Time.time >= state.nextStrainFxTime)
            {
                state.nextStrainFxTime = Time.time + 0.38f;
                Vector3 point = part.WorldAnchor;
                GoreEffects.SpawnBloodBurst(point, direction + Vector3.up * 0.4f, false, scale * 0.85f);
            }
        }

        private void ReleaseGrab(HandGrabState state, bool applyThrow)
        {
            GorePart part = state.part;
            if (part != null && applyThrow && part.body != null && part.gameObject.activeInHierarchy && !part.body.isKinematic)
            {
                Vector3 handVelocity = state.handVelocity;
                if (IsFinite(handVelocity) && handVelocity.sqrMagnitude > 0.36f)
                {
                    Vector3 impulse = Vector3.ClampMagnitude(handVelocity, 8f) * 0.45f;
                    part.body.AddForce(impulse, ForceMode.VelocityChange);
                }
            }

            state.part = null;
            state.hasSample = false;
        }

        private static bool IsInSubtree(GorePart candidate, GorePart root)
        {
            GorePart current = candidate;
            int guard = 0;
            while (current != null && guard++ < 64)
            {
                if (current == root)
                    return true;
                current = current.attachedParent;
            }
            return false;
        }

        private static float GetGrabMass(GorePart part)
        {
            GoreRagdoll ragdoll = part.ragdoll;
            if (ragdoll == null)
                return part.body != null ? part.body.mass : 1f;

            bool attached = part.IsAttached;
            float total = 0f;
            for (int i = 0; i < ragdoll.Parts.Count; i++)
            {
                GorePart other = ragdoll.Parts[i];
                if (other == null || other.body == null)
                    continue;
                if (attached || IsInSubtree(other, part))
                    total += other.body.mass;
            }
            return total > 0f ? total : (part.body != null ? part.body.mass : 1f);
        }

        private void UpdateMelee(HandPose pose, bool left, bool leftTriggerHeld, bool rightTriggerHeld)
        {
            bool triggerHeld = left ? leftTriggerHeld : rightTriggerHeld;
            bool wasTriggerHeld = left ? lastLeftTriggerHeld : lastRightTriggerHeld;
            bool triggerPressed = triggerHeld && !wasTriggerHeld;

            if (!pose.valid)
            {
                ResetMeleeTracking();
                return;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                deltaTime = Time.unscaledDeltaTime;
            if (deltaTime <= 0f)
                deltaTime = 0.0001f;

            float speed = 0f;
            if (hasLastMeleePos)
                speed = (pose.position - lastMeleePos).magnitude / deltaTime;
            lastMeleePos = pose.position;
            hasLastMeleePos = true;

            bool fastSwing = speed > 3.3f;
            bool attacking = triggerPressed || fastSwing || (triggerHeld && speed > 0.85f);
            if (!attacking || Time.time < nextMeleeAttackTime)
                return;

            int index = Mathf.Clamp(Gore.weaponIndex, 0, MeleeDamage.Length - 1);
            bool hit = TryMeleeHit(pose, index);
            if (hit)
            {
                nextMeleeAttackTime = Time.time + MeleeCooldown[index];
                Vibrate(left, 0.7f, 0.08f);
            }
            else
            {
                nextMeleeAttackTime = Time.time + MeleeBaseCooldown;
            }
        }

        private bool TryMeleeHit(HandPose pose, int weaponIndex)
        {
            float scale = pose.scale;
            int safeIndex = Mathf.Clamp(weaponIndex, 0, MeleeDamage.Length - 1);
            float reach = MeleeReach[safeIndex] * scale;
            float radius = MeleeRadius[safeIndex] * scale + 0.045f * scale;
            float radiusSqr = radius * radius;

            Vector3 origin = pose.position + pose.forward * (0.08f * scale);
            Vector3 tip = pose.position + pose.forward * Mathf.Max(0.2f * scale, reach);
            Vector3 start = Vector3.Lerp(origin, tip, 0.28f);

            GorePart best = null;
            Vector3 bestPoint = Vector3.zero;
            float bestSqr = radiusSqr;

            for (int r = 0; r < GoreRagdoll.All.Count; r++)
            {
                GoreRagdoll ragdoll = GoreRagdoll.All[r];
                if (ragdoll == null)
                    continue;
                for (int p = 0; p < ragdoll.Parts.Count; p++)
                {
                    GorePart part = ragdoll.Parts[p];
                    if (part == null || part.collider == null || !part.collider.enabled || !part.collider.gameObject.activeInHierarchy)
                        continue;

                    for (int sampleIndex = 0; sampleIndex < 4; sampleIndex++)
                    {
                        float t = sampleIndex / 3f;
                        Vector3 sample = Vector3.Lerp(start, tip, t);
                        Vector3 closest = part.collider.ClosestPoint(sample);
                        if (!IsFinite(closest))
                            continue;
                        float sqr = (closest - sample).sqrMagnitude;
                        if (sqr < bestSqr)
                        {
                            bestSqr = sqr;
                            best = part;
                            bestPoint = closest;
                        }
                    }
                }
            }

            VRRig liveTarget = null;
            Vector3 livePoint = Vector3.zero;
            Vector3 liveNormal = Vector3.zero;
            float liveSqr = float.MaxValue;
            if (Gore.livePlayerGoreEnabled
                && GoreLivePlayer.TryFindMeleeTarget(start, tip, radius, out VRRig foundRig, out Vector3 foundPoint, out Vector3 foundNormal))
            {
                for (int sampleIndex = 0; sampleIndex < 4; sampleIndex++)
                {
                    float t = sampleIndex / 3f;
                    Vector3 sample = Vector3.Lerp(start, tip, t);
                    float sqr = (foundPoint - sample).sqrMagnitude;
                    if (sqr < liveSqr)
                        liveSqr = sqr;
                }
                if (best == null || liveSqr < bestSqr)
                {
                    liveTarget = foundRig;
                    livePoint = foundPoint;
                    liveNormal = foundNormal;
                }
            }

            Vector3 lineOrigin = pose.position + pose.forward * (0.04f * scale);
            if (liveTarget != null)
            {
                if (IsLineBlockedToRig(lineOrigin, livePoint, liveTarget))
                    return false;

                Vector3 fromHandLive = livePoint - pose.position;
                Vector3 liveDirection = pose.forward * 0.72f + (fromHandLive.sqrMagnitude > 0.0001f ? fromHandLive.normalized * 0.28f : Vector3.zero) + Vector3.down * 0.1f;
                liveDirection = liveDirection.sqrMagnitude > 0.0001f ? liveDirection.normalized : pose.forward;
                return GoreLivePlayer.TryHitRigFromWorld(liveTarget, livePoint, liveNormal, liveDirection,
                    MeleeDamage[safeIndex], scale, false);
            }

            if (best == null)
                return false;

            if (IsLineBlocked(lineOrigin, bestPoint, best))
                return false;

            Vector3 fromHand = bestPoint - pose.position;
            Vector3 direction = pose.forward * 0.72f + (fromHand.sqrMagnitude > 0.0001f ? fromHand.normalized * 0.28f : Vector3.zero) + Vector3.down * 0.1f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : pose.forward;
            best.TakeHit(MeleeDamage[safeIndex], bestPoint, direction, MeleeKnockback[safeIndex], scale);
            return true;
        }

        private void UpdateGun(HandPose pose, bool left, bool leftTriggerHeld, bool rightTriggerHeld)
        {
            bool triggerHeld = left ? leftTriggerHeld : rightTriggerHeld;
            bool wasTriggerHeld = left ? lastLeftTriggerHeld : lastRightTriggerHeld;
            bool triggerPressed = triggerHeld && !wasTriggerHeld;
            if (!triggerPressed || !pose.valid || Time.time < nextGunShotTime)
                return;

            FireGun(pose, left);
        }

        private void FireGun(HandPose pose, bool left)
        {
            nextGunShotTime = Time.time + 0.16f;
            Vector3 origin = pose.position + pose.forward * (0.05f * pose.scale);
            Vector3 direction = pose.forward;
            Vector3 tracerStart = GetGunMuzzleWorld(pose);
            Vector3 end = origin + direction * 90f;
            bool hitPart = false;

            RaycastHit[] hits = Physics.RaycastAll(origin, direction, 90f, Gore.RaycastMask, QueryTriggerInteraction.Ignore);
            if (hits != null && hits.Length > 0)
            {
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < hits.Length; i++)
                {
                    RaycastHit hit = hits[i];
                    Collider collider = hit.collider;
                    if (collider == null || IsLocalPlayerCollider(collider))
                        continue;

                    end = hit.point;
                    GorePart part = collider.GetComponentInParent<GorePart>();
                    if (part != null)
                    {
                        Vector3 hitDirection = (direction + Vector3.down * 0.08f).normalized;
                        part.TakeHit(GunDamage, hit.point, hitDirection, GunKnockback, pose.scale);
                        hitPart = true;
                    }
                    else
                    {
                        VRRig rig = GoreLivePlayer.GetRigFromCollider(collider);
                        if (rig != null)
                        {
                            Vector3 liveDirection = (direction + Vector3.down * 0.08f).normalized;
                            if (GoreLivePlayer.TryHitRigFromWorld(rig, hit.point, hit.normal, liveDirection,
                                GunDamage, pose.scale, true))
                                hitPart = true;
                        }
                    }
                    break;
                }
            }

            GoreEffects.SpawnTracer(tracerStart, end, GoreMaterials.BloodLightColor);
            GoreEffects.SpawnMuzzleFlash(tracerStart, direction);
            Vibrate(left, hitPart ? 0.55f : 0.25f, 0.06f);
        }

        private Vector3 GetGunMuzzleWorld(HandPose pose)
        {
            if (gunRoot != null && gunMuzzle != null && gunRoot.activeInHierarchy)
                return gunMuzzle.position;
            return pose.position + pose.forward * (0.45f * pose.scale) + pose.up * (0.03f * pose.scale);
        }

        private static bool IsLineBlocked(Vector3 origin, Vector3 target, GorePart expected)
        {
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance < 0.001f)
                return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, delta / distance, distance + 0.05f, Gore.RaycastMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider collider = hits[i].collider;
                if (collider == null || IsLocalPlayerCollider(collider))
                    continue;
                GorePart hitPart = collider.GetComponentInParent<GorePart>();
                if (hitPart == expected)
                    continue;
                if (hits[i].distance < distance - 0.025f)
                    return true;
            }
            return false;
        }

        private static bool IsLineBlockedToRig(Vector3 origin, Vector3 target, VRRig targetRig)
        {
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance < 0.001f)
                return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, delta / distance, distance + 0.05f, Gore.RaycastMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider collider = hits[i].collider;
                if (collider == null || IsLocalPlayerCollider(collider))
                    continue;
                if (targetRig != null)
                {
                    if (collider.transform == targetRig.transform || collider.transform.IsChildOf(targetRig.transform))
                        continue;
                    if (collider.GetComponentInParent<VRRig>() == targetRig)
                        continue;
                }
                if (hits[i].distance < distance - 0.025f)
                    return true;
            }
            return false;
        }

        private static bool IsLocalPlayerCollider(Collider collider)
        {
            if (collider == null)
                return false;
            try
            {
                Transform t = collider.transform;
                if (References.Tagger != null && (t == References.Tagger.transform || t.IsChildOf(References.Tagger.transform)))
                    return true;
                if (References.Player != null && (t == References.Player.transform || t.IsChildOf(References.Player.transform)))
                    return true;
                if (References.LocalRig != null && (t == References.LocalRig.transform || t.IsChildOf(References.LocalRig.transform)))
                    return true;
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
            return false;
        }

        private void ResetMeleeTracking()
        {
            hasLastMeleePos = false;
            lastMeleePos = Vector3.zero;
        }

        private static void Vibrate(bool left, float strength, float duration)
        {
            try
            {
                if (References.Tagger != null)
                    References.Tagger.StartVibration(left, References.Tagger.tagHapticStrength * strength, duration);
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z)
                && !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);
        }

        private static void ApplyToolPose(GameObject root, HandPose pose)
        {
            if (root == null)
                return;
            if (!pose.valid)
            {
                if (root.activeSelf)
                    root.SetActive(false);
                return;
            }

            if (!root.activeSelf)
                root.SetActive(true);

            Vector3 forward = pose.forward.sqrMagnitude > 0.0001f ? pose.forward.normalized : Vector3.forward;
            Vector3 up = pose.up.sqrMagnitude > 0.0001f ? pose.up.normalized : Vector3.up;
            Vector3 position = pose.position - forward * (0.035f * pose.scale) + up * (0.01f * pose.scale);
            root.transform.SetPositionAndRotation(position, pose.rotation);
            root.transform.localScale = Vector3.one * Mathf.Max(0.5f, pose.scale);
        }

        private void DestroyWeaponRoot()
        {
            if (weaponRoot != null)
                Object.Destroy(weaponRoot);
            weaponRoot = null;
            builtWeaponIndex = -1;
        }

        private void DestroyGunRoot()
        {
            if (gunRoot != null)
                Object.Destroy(gunRoot);
            gunRoot = null;
            gunMuzzle = null;
        }

        private static GameObject AddShape(Transform parent, PrimitiveType type, string name, Vector3 position,
            Vector3 euler, Vector3 scale, Material material)
        {
            return GoreMaterials.CreateShape(type, name, parent, position, Quaternion.Euler(euler), scale, material, false);
        }

        private static GameObject BuildMeleeWeapon(int index)
        {
            GameObject root = new GameObject("VorxGoreWeapon");
            root.layer = 2;
            Transform t = root.transform;

            try { GoreMaterials.EnsureCreated(); }
            catch (Exception exception) { Logs.Debug(exception); }

            Material metal = GoreMaterials.WeaponMetal;
            Material edge = GoreMaterials.WeaponEdge;
            Material dark = GoreMaterials.WeaponDark;
            Material wood = GoreMaterials.WeaponWood;
            Material gore = GoreMaterials.Gore;

            switch (Mathf.Clamp(index, 0, 4))
            {
                case 0:
                    AddShape(t, PrimitiveType.Cube, "Handle", new Vector3(0f, 0f, -0.005f), Vector3.zero, new Vector3(0.032f, 0.044f, 0.19f), wood);
                    AddShape(t, PrimitiveType.Cube, "HandleWrap", new Vector3(0f, 0f, 0.02f), Vector3.zero, new Vector3(0.036f, 0.048f, 0.07f), dark);
                    AddShape(t, PrimitiveType.Sphere, "RivetL", new Vector3(-0.018f, 0f, 0.085f), Vector3.zero, Vector3.one * 0.016f, metal);
                    AddShape(t, PrimitiveType.Sphere, "RivetR", new Vector3(0.018f, 0f, 0.085f), Vector3.zero, Vector3.one * 0.016f, metal);
                    AddShape(t, PrimitiveType.Cube, "Blade", new Vector3(0f, 0.055f, 0.31f), Vector3.zero, new Vector3(0.014f, 0.25f, 0.42f), metal);
                    AddShape(t, PrimitiveType.Cube, "BladeEdge", new Vector3(0f, -0.068f, 0.31f), Vector3.zero, new Vector3(0.018f, 0.02f, 0.43f), edge);
                    AddShape(t, PrimitiveType.Cube, "BladeSpine", new Vector3(0f, 0.18f, 0.31f), Vector3.zero, new Vector3(0.022f, 0.022f, 0.43f), dark);
                    AddShape(t, PrimitiveType.Sphere, "StainA", new Vector3(0.009f, 0.03f, 0.3f), Vector3.zero, new Vector3(0.008f, 0.09f, 0.12f), gore);
                    AddShape(t, PrimitiveType.Sphere, "StainB", new Vector3(0.009f, -0.02f, 0.4f), Vector3.zero, new Vector3(0.008f, 0.055f, 0.075f), gore);
                    break;
                case 1:
                    AddShape(t, PrimitiveType.Cube, "Handle", new Vector3(0f, 0f, -0.015f), Vector3.zero, new Vector3(0.03f, 0.042f, 0.19f), wood);
                    AddShape(t, PrimitiveType.Cube, "HandleWrap", new Vector3(0f, 0f, 0.01f), Vector3.zero, new Vector3(0.034f, 0.046f, 0.075f), dark);
                    AddShape(t, PrimitiveType.Cube, "Guard", new Vector3(0f, 0f, 0.078f), Vector3.zero, new Vector3(0.11f, 0.028f, 0.024f), dark);
                    AddShape(t, PrimitiveType.Cube, "Blade", new Vector3(0f, 0.006f, 0.395f), Vector3.zero, new Vector3(0.014f, 0.068f, 0.6f), metal);
                    AddShape(t, PrimitiveType.Cube, "BladeTip", new Vector3(0f, 0.018f, 0.715f), new Vector3(-22f, 0f, 0f), new Vector3(0.014f, 0.058f, 0.12f), metal);
                    AddShape(t, PrimitiveType.Cube, "BladeEdge", new Vector3(0f, -0.031f, 0.4f), Vector3.zero, new Vector3(0.018f, 0.012f, 0.61f), edge);
                    AddShape(t, PrimitiveType.Cube, "Fuller", new Vector3(0f, 0.012f, 0.36f), Vector3.zero, new Vector3(0.016f, 0.014f, 0.44f), dark);
                    AddShape(t, PrimitiveType.Sphere, "StainA", new Vector3(0.009f, 0.004f, 0.5f), Vector3.zero, new Vector3(0.008f, 0.035f, 0.13f), gore);
                    break;
                case 2:
                    AddShape(t, PrimitiveType.Cube, "Shaft", new Vector3(0f, 0f, 0.235f), Vector3.zero, new Vector3(0.032f, 0.032f, 0.68f), wood);
                    AddShape(t, PrimitiveType.Cube, "ShaftWrap", new Vector3(0f, 0f, -0.03f), Vector3.zero, new Vector3(0.038f, 0.038f, 0.12f), dark);
                    AddShape(t, PrimitiveType.Cube, "HeadCollar", new Vector3(0f, 0f, 0.46f), Vector3.zero, new Vector3(0.068f, 0.11f, 0.11f), dark);
                    AddShape(t, PrimitiveType.Cube, "BladeTop", new Vector3(0f, 0.125f, 0.46f), Vector3.zero, new Vector3(0.032f, 0.16f, 0.19f), metal);
                    AddShape(t, PrimitiveType.Cube, "EdgeTop", new Vector3(0f, 0.215f, 0.46f), Vector3.zero, new Vector3(0.038f, 0.028f, 0.21f), edge);
                    AddShape(t, PrimitiveType.Cube, "BladeBottom", new Vector3(0f, -0.125f, 0.46f), Vector3.zero, new Vector3(0.032f, 0.16f, 0.19f), metal);
                    AddShape(t, PrimitiveType.Cube, "EdgeBottom", new Vector3(0f, -0.215f, 0.46f), Vector3.zero, new Vector3(0.038f, 0.028f, 0.21f), edge);
                    AddShape(t, PrimitiveType.Cube, "Spike", new Vector3(0f, 0f, 0.62f), Vector3.zero, new Vector3(0.028f, 0.028f, 0.16f), metal);
                    AddShape(t, PrimitiveType.Sphere, "Stain", new Vector3(0.018f, 0.14f, 0.46f), Vector3.zero, new Vector3(0.008f, 0.065f, 0.09f), gore);
                    break;
                case 3:
                    AddShape(t, PrimitiveType.Cube, "Handle", new Vector3(0f, 0f, 0.225f), Vector3.zero, new Vector3(0.036f, 0.036f, 0.68f), wood);
                    AddShape(t, PrimitiveType.Cube, "HandleWrap", new Vector3(0f, 0f, -0.025f), Vector3.zero, new Vector3(0.042f, 0.042f, 0.13f), dark);
                    AddShape(t, PrimitiveType.Cube, "Head", new Vector3(0f, 0f, 0.485f), Vector3.zero, new Vector3(0.32f, 0.16f, 0.17f), metal);
                    AddShape(t, PrimitiveType.Cube, "HeadCapL", new Vector3(-0.165f, 0f, 0.485f), Vector3.zero, new Vector3(0.05f, 0.185f, 0.19f), edge);
                    AddShape(t, PrimitiveType.Cube, "HeadCapR", new Vector3(0.165f, 0f, 0.485f), Vector3.zero, new Vector3(0.05f, 0.185f, 0.19f), edge);
                    AddShape(t, PrimitiveType.Cube, "HeadBand", new Vector3(0f, 0f, 0.485f), Vector3.zero, new Vector3(0.07f, 0.18f, 0.19f), dark);
                    AddShape(t, PrimitiveType.Sphere, "Stain", new Vector3(0.06f, 0.072f, 0.5f), Vector3.zero, new Vector3(0.07f, 0.008f, 0.06f), gore);
                    break;
                default:
                    AddShape(t, PrimitiveType.Cube, "Handle", new Vector3(0f, 0f, -0.01f), Vector3.zero, new Vector3(0.032f, 0.046f, 0.19f), wood);
                    AddShape(t, PrimitiveType.Cube, "HandleWrap", new Vector3(0f, 0f, 0.015f), Vector3.zero, new Vector3(0.036f, 0.05f, 0.07f), dark);
                    AddShape(t, PrimitiveType.Cube, "Guard", new Vector3(0f, 0f, 0.078f), Vector3.zero, new Vector3(0.09f, 0.03f, 0.022f), dark);
                    AddShape(t, PrimitiveType.Cube, "Blade", new Vector3(0f, 0.015f, 0.37f), Vector3.zero, new Vector3(0.012f, 0.105f, 0.56f), metal);
                    AddShape(t, PrimitiveType.Cube, "BladeSpine", new Vector3(0f, 0.058f, 0.37f), Vector3.zero, new Vector3(0.018f, 0.018f, 0.56f), dark);
                    for (int tooth = 0; tooth < 9; tooth++)
                    {
                        float z = 0.13f + tooth * 0.06f;
                        AddShape(t, PrimitiveType.Cube, "Tooth" + tooth, new Vector3(0f, -0.052f, z), new Vector3(28f, 0f, 0f), new Vector3(0.016f, 0.038f, 0.04f), edge);
                    }
                    AddShape(t, PrimitiveType.Sphere, "StainA", new Vector3(0.009f, 0.02f, 0.27f), Vector3.zero, new Vector3(0.008f, 0.035f, 0.1f), gore);
                    AddShape(t, PrimitiveType.Sphere, "StainB", new Vector3(0.009f, 0.025f, 0.47f), Vector3.zero, new Vector3(0.008f, 0.045f, 0.09f), gore);
                    break;
            }

            return root;
        }

        private static GameObject BuildGun(out Transform muzzle)
        {
            GameObject root = new GameObject("VorxGoreGun");
            root.layer = 2;
            Transform t = root.transform;

            try { GoreMaterials.EnsureCreated(); }
            catch (Exception exception) { Logs.Debug(exception); }

            Material metal = GoreMaterials.WeaponMetal;
            Material edge = GoreMaterials.WeaponEdge;
            Material dark = GoreMaterials.WeaponDark;
            Material wood = GoreMaterials.WeaponWood;
            Material gore = GoreMaterials.Gore;

            AddShape(t, PrimitiveType.Cube, "Body", new Vector3(0f, 0.015f, 0.12f), Vector3.zero, new Vector3(0.078f, 0.105f, 0.3f), dark);
            AddShape(t, PrimitiveType.Cube, "SidePanelL", new Vector3(-0.042f, 0.02f, 0.13f), Vector3.zero, new Vector3(0.008f, 0.06f, 0.18f), metal);
            AddShape(t, PrimitiveType.Cube, "SidePanelR", new Vector3(0.042f, 0.02f, 0.13f), Vector3.zero, new Vector3(0.008f, 0.06f, 0.18f), metal);
            AddShape(t, PrimitiveType.Cube, "GoreVialL", new Vector3(-0.048f, 0.02f, 0.12f), Vector3.zero, new Vector3(0.012f, 0.035f, 0.11f), gore);
            AddShape(t, PrimitiveType.Cube, "GoreVialR", new Vector3(0.048f, 0.02f, 0.12f), Vector3.zero, new Vector3(0.012f, 0.035f, 0.11f), gore);
            AddShape(t, PrimitiveType.Cube, "Rail", new Vector3(0f, 0.074f, 0.14f), Vector3.zero, new Vector3(0.05f, 0.024f, 0.24f), dark);
            AddShape(t, PrimitiveType.Cube, "Barrel", new Vector3(0f, 0.03f, 0.38f), Vector3.zero, new Vector3(0.046f, 0.052f, 0.24f), metal);
            AddShape(t, PrimitiveType.Cube, "BarrelTop", new Vector3(0f, 0.062f, 0.38f), Vector3.zero, new Vector3(0.028f, 0.018f, 0.2f), dark);
            AddShape(t, PrimitiveType.Cube, "MuzzleRing", new Vector3(0f, 0.03f, 0.515f), Vector3.zero, new Vector3(0.064f, 0.068f, 0.05f), edge);
            AddShape(t, PrimitiveType.Cube, "MuzzleBore", new Vector3(0f, 0.03f, 0.543f), Vector3.zero, new Vector3(0.03f, 0.032f, 0.012f), dark);
            AddShape(t, PrimitiveType.Cube, "Grip", new Vector3(0f, -0.085f, -0.015f), new Vector3(-14f, 0f, 0f), new Vector3(0.056f, 0.16f, 0.078f), wood);
            AddShape(t, PrimitiveType.Cube, "TriggerGuard", new Vector3(0f, -0.05f, 0.03f), Vector3.zero, new Vector3(0.035f, 0.016f, 0.07f), dark);
            AddShape(t, PrimitiveType.Cube, "Magazine", new Vector3(0f, -0.1f, 0.1f), new Vector3(12f, 0f, 0f), new Vector3(0.046f, 0.16f, 0.08f), metal);
            AddShape(t, PrimitiveType.Cube, "Sight", new Vector3(0f, 0.094f, 0.24f), Vector3.zero, new Vector3(0.018f, 0.02f, 0.05f), edge);
            AddShape(t, PrimitiveType.Cube, "Pump", new Vector3(0f, -0.04f, 0.28f), Vector3.zero, new Vector3(0.06f, 0.055f, 0.11f), wood);

            GameObject muzzleObject = new GameObject("Muzzle");
            muzzleObject.layer = 2;
            muzzleObject.transform.SetParent(t, false);
            muzzleObject.transform.localPosition = new Vector3(0f, 0.03f, 0.56f);
            muzzleObject.transform.localRotation = Quaternion.identity;
            muzzle = muzzleObject.transform;

            return root;
        }
    }
}
