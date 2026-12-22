/*
 * Vorx  Modules/Categories/GoreRagdoll.cs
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
    public sealed class GoreRagdoll : MonoBehaviour
    {
        public static readonly List<GoreRagdoll> All = new List<GoreRagdoll>();

        public readonly List<GorePart> Parts = new List<GorePart>();
        public float scale = 1f;

        public int ownerActor;
        public int sequence;
        public bool hasNetworkId;
        public bool suppressNetworkUpdate;

        private static int sequenceCounter;
        private static PhysicsMaterial sharedPhysicsMaterial;

        public bool IsLocallyOwned => !hasNetworkId || ownerActor == GoreNetwork.LocalActorNumber;

        private static PhysicsMaterial SharedPhysicsMaterial
        {
            get
            {
                if (sharedPhysicsMaterial == null)
                {
                    sharedPhysicsMaterial = new PhysicsMaterial("VorxGorePhysics")
                    {
                        dynamicFriction = 0.72f,
                        staticFriction = 0.8f,
                        bounciness = 0.04f,
                        frictionCombine = PhysicsMaterialCombine.Average,
                        bounceCombine = PhysicsMaterialCombine.Average
                    };
                }
                return sharedPhysicsMaterial;
            }
        }

        private void Awake()
        {
            if (!All.Contains(this))
                All.Add(this);
        }

        private void OnDestroy()
        {
            All.Remove(this);
        }

        public static GoreRagdoll Spawn(Vector3 groundPosition, Quaternion facing, float ragdollScale)
        {
            if (!GoreMaterials.EnsureCreated())
                return null;

            float s = Mathf.Clamp(ragdollScale, 0.45f, 2.2f);
            GameObject root = new GameObject("VorxGoreRagdoll");
            root.transform.position = groundPosition + Vector3.up * (0.025f * s);
            root.transform.rotation = facing;
            GoreRagdoll ragdoll = root.AddComponent<GoreRagdoll>();
            ragdoll.scale = s;
            ragdoll.ownerActor = GoreNetwork.LocalActorNumber;
            ragdoll.sequence = NextSequence();
            ragdoll.hasNetworkId = GoreNetwork.InRoomNow && ragdoll.ownerActor > 0;
            try
            {
                ragdoll.Build();
            }
            catch
            {
                Object.Destroy(root);
                throw;
            }
            if (ragdoll.hasNetworkId)
                GoreNetwork.BroadcastRagdollSpawn(ragdoll);
            return ragdoll;
        }

        public static GoreRagdoll SpawnRemote(int ownerActor, int sequence, Vector3 rootPosition, Quaternion facing, float ragdollScale)
        {
            if (!GoreMaterials.EnsureCreated() || ownerActor <= 0 || sequence <= 0)
                return null;

            float s = Mathf.Clamp(ragdollScale, 0.45f, 2.2f);
            GameObject root = new GameObject("VorxGoreRagdoll");
            root.transform.position = rootPosition;
            root.transform.rotation = facing;
            GoreRagdoll ragdoll = root.AddComponent<GoreRagdoll>();
            ragdoll.scale = s;
            ragdoll.ownerActor = ownerActor;
            ragdoll.sequence = sequence;
            ragdoll.hasNetworkId = true;
            try
            {
                ragdoll.Build();
            }
            catch
            {
                Object.Destroy(root);
                throw;
            }
            return ragdoll;
        }

        private static int NextSequence()
        {
            unchecked
            {
                sequenceCounter++;
                if (sequenceCounter <= 0)
                    sequenceCounter = 1;
            }
            return sequenceCounter;
        }

        public static GoreRagdoll FindByNetworkId(int ownerActor, int sequence)
        {
            if (ownerActor <= 0 || sequence <= 0)
                return null;
            for (int i = 0; i < All.Count; i++)
            {
                GoreRagdoll ragdoll = All[i];
                if (ragdoll != null && ragdoll.hasNetworkId && ragdoll.ownerActor == ownerActor && ragdoll.sequence == sequence)
                    return ragdoll;
            }
            return null;
        }

        public static void TrimTo(int max)
        {
            Prune();
            int localCount = 0;
            for (int i = 0; i < All.Count; i++)
                if (All[i] != null && All[i].IsLocallyOwned)
                    localCount++;

            while (localCount > max)
            {
                GoreRagdoll oldest = null;
                for (int i = 0; i < All.Count; i++)
                {
                    GoreRagdoll candidate = All[i];
                    if (candidate != null && candidate.IsLocallyOwned)
                    {
                        oldest = candidate;
                        break;
                    }
                }
                if (oldest == null)
                    break;
                RemoveRagdoll(oldest, true);
                localCount--;
            }
        }

        private static void RemoveRagdoll(GoreRagdoll ragdoll, bool broadcast)
        {
            if (ragdoll == null)
                return;
            if (broadcast && ragdoll.hasNetworkId)
                GoreNetwork.BroadcastRagdollRemove(ragdoll.ownerActor, ragdoll.sequence);
            All.Remove(ragdoll);
            Object.Destroy(ragdoll.gameObject);
        }

        public static void DestroyAll()
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i] != null)
                    Object.Destroy(All[i].gameObject);
            All.Clear();
        }

        public static void ClearAllNetworked()
        {
            GoreNetwork.BroadcastClearRagdolls();
            DestroyAll();
        }

        public static void DestroyAllByOwner(int actor)
        {
            if (actor <= 0)
                return;

            for (int i = All.Count - 1; i >= 0; i--)
            {
                GoreRagdoll ragdoll = All[i];
                if (ragdoll == null)
                {
                    All.RemoveAt(i);
                    continue;
                }
                if (ragdoll.hasNetworkId && ragdoll.ownerActor == actor)
                {
                    All.RemoveAt(i);
                    Object.Destroy(ragdoll.gameObject);
                }
            }
        }

        public static void SetBonesVisible(bool visible)
        {
            for (int r = 0; r < All.Count; r++)
            {
                GoreRagdoll ragdoll = All[r];
                if (ragdoll == null)
                    continue;
                for (int p = 0; p < ragdoll.Parts.Count; p++)
                {
                    GorePart part = ragdoll.Parts[p];
                    if (part == null)
                        continue;
                    for (int b = 0; b < part.boneVisuals.Count; b++)
                        if (part.boneVisuals[b] != null)
                            part.boneVisuals[b].SetActive(visible);
                }
            }
        }

        private static void Prune()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i] == null)
                    All.RemoveAt(i);
        }

        private void Build()
        {
            float s = scale;
            Material fur = GoreMaterials.Fur;
            Material darkFur = GoreMaterials.DarkFur;

            GorePart pelvis = AddPart("pelvis", "Pelvis", PrimitiveType.Sphere, new Vector3(0f, 0.72f, 0f) * s,
                new Vector3(0.37f, 0.25f, 0.29f) * s, Quaternion.identity, null, Vector3.zero, 8f, 1.55f, fur, false);

            GorePart torso = AddPart("torso", "Torso", PrimitiveType.Sphere, new Vector3(0f, 0.89f, 0.005f) * s,
                new Vector3(0.43f, 0.29f, 0.32f) * s, Quaternion.identity, pelvis, new Vector3(0f, 0.78f, 0f) * s, 10f, 1.35f, fur, false);
            AddBelly(torso);

            GorePart chest = AddPart("chest", "Chest", PrimitiveType.Sphere, new Vector3(0f, 1.08f, 0f) * s,
                new Vector3(0.54f, 0.34f, 0.36f) * s, Quaternion.identity, torso, new Vector3(0f, 0.97f, 0f) * s, 13f, 1.3f, fur, false);

            GorePart head = AddPart("head", "Head", PrimitiveType.Sphere, new Vector3(0f, 1.37f, 0.015f) * s,
                new Vector3(0.35f, 0.34f, 0.36f) * s, Quaternion.identity, chest, new Vector3(0f, 1.225f, 0.005f) * s, 5f, 1.12f, fur, true);
            AddFace(head);

            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                int sign = sideIndex == 0 ? -1 : 1;
                string suffix = sign < 0 ? "L" : "R";
                string label = sign < 0 ? "Left" : "Right";

                Vector3 shoulder = new Vector3(sign * 0.265f, 1.175f, 0f) * s;
                Vector3 elbow = new Vector3(sign * 0.455f, 0.925f, 0.03f) * s;
                Vector3 wrist = new Vector3(sign * 0.505f, 0.665f, 0.105f) * s;
                Vector3 handTip = new Vector3(sign * 0.525f, 0.555f, 0.135f) * s;

                float upperLength = Vector3.Distance(shoulder, elbow);
                Quaternion upperRotation = Quaternion.FromToRotation(Vector3.up, (elbow - shoulder).normalized);
                GorePart upperArm = AddPart("upper_arm_" + suffix, label + " Upper Arm", PrimitiveType.Capsule,
                    (shoulder + elbow) * 0.5f, new Vector3(0.175f * s, upperLength * 0.5f + 0.025f * s, 0.175f * s),
                    upperRotation, chest, shoulder, 4.5f, 1f, fur, true);

                float forearmLength = Vector3.Distance(elbow, wrist);
                Quaternion forearmRotation = Quaternion.FromToRotation(Vector3.up, (wrist - elbow).normalized);
                GorePart forearm = AddPart("forearm_" + suffix, label + " Forearm", PrimitiveType.Capsule,
                    (elbow + wrist) * 0.5f, new Vector3(0.15f * s, forearmLength * 0.5f + 0.02f * s, 0.15f * s),
                    forearmRotation, upperArm, elbow, 4f, 1f, fur, true);

                Quaternion handRotation = Quaternion.FromToRotation(Vector3.up, (handTip - wrist).normalized);
                GorePart hand = AddPart("hand_" + suffix, label + " Hand", PrimitiveType.Sphere,
                    (wrist + handTip) * 0.5f, new Vector3(0.17f, 0.145f, 0.165f) * s,
                    handRotation, forearm, wrist, 2f, 1f, fur, true);
                AddHandDetails(hand, sign, suffix);

                Vector3 hip = new Vector3(sign * 0.145f, 0.62f, 0f) * s;
                Vector3 knee = new Vector3(sign * 0.15f, 0.355f, 0.015f) * s;
                Vector3 ankle = new Vector3(sign * 0.15f, 0.105f, 0f) * s;

                float thighLength = Vector3.Distance(hip, knee);
                Quaternion thighRotation = Quaternion.FromToRotation(Vector3.up, (knee - hip).normalized);
                GorePart thigh = AddPart("thigh_" + suffix, label + " Thigh", PrimitiveType.Capsule,
                    (hip + knee) * 0.5f, new Vector3(0.21f * s, thighLength * 0.5f + 0.03f * s, 0.21f * s),
                    thighRotation, pelvis, hip, 6.5f, 1.08f, fur, true);

                float shinLength = Vector3.Distance(knee, ankle);
                Quaternion shinRotation = Quaternion.FromToRotation(Vector3.up, (ankle - knee).normalized);
                GorePart shin = AddPart("shin_" + suffix, label + " Shin", PrimitiveType.Capsule,
                    (knee + ankle) * 0.5f, new Vector3(0.17f * s, shinLength * 0.5f + 0.025f * s, 0.17f * s),
                    shinRotation, thigh, knee, 5f, 1.05f, fur, true);

                GorePart foot = AddPart("foot_" + suffix, label + " Foot", PrimitiveType.Sphere,
                    new Vector3(sign * 0.15f, 0.06f, 0.085f) * s, new Vector3(0.18f, 0.12f, 0.30f) * s,
                    Quaternion.identity, shin, ankle, 2f, 1f, fur, true);
                AddFootToes(foot);
            }

            InitializeCollisions();
            Physics.SyncTransforms();
        }

        private GorePart AddPart(string id, string displayName, PrimitiveType shapeType, Vector3 centerLocal, Vector3 sizeLocal,
            Quaternion localRotation, GorePart parent, Vector3 anchorLocal, float mass, float tearResistance, Material material, bool isLimb)
        {
            GameObject partObject = new GameObject("Gore_" + id);
            partObject.layer = References.PhysicsLayer;
            partObject.transform.SetParent(transform, false);
            partObject.transform.position = transform.TransformPoint(centerLocal);
            partObject.transform.rotation = transform.rotation * localRotation;

            GameObject visual = GoreMaterials.CreateShape(shapeType, id + "_Shape", partObject.transform, Vector3.zero,
                Quaternion.identity, sizeLocal, material, true);
            visual.layer = References.PhysicsLayer;
            Collider collider = visual.GetComponent<Collider>();
            if (collider != null)
                collider.sharedMaterial = SharedPhysicsMaterial;

            Rigidbody body = partObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.useGravity = true;
            body.linearDamping = 0.06f;
            body.angularDamping = 0.4f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxDepenetrationVelocity = 4.5f;
            body.maxAngularVelocity = 18f;
            body.solverIterations = 8;
            body.solverVelocityIterations = 4;

            GorePart part = partObject.AddComponent<GorePart>();
            part.ragdoll = this;
            part.body = body;
            part.collider = collider;
            part.partId = id;
            part.displayName = displayName;
            part.attachedParent = parent;
            part.severable = parent != null;
            part.isLimb = isLimb;
            part.tearResistance = Mathf.Max(0.2f, tearResistance);
            part.health = 1f;
            part.boneRadius = Mathf.Max(0.022f * scale, Mathf.Min(sizeLocal.x, Mathf.Min(sizeLocal.y, sizeLocal.z)) * 0.17f);
            part.boneLength = Mathf.Clamp(Mathf.Min(sizeLocal.x, sizeLocal.z) * 0.72f, 0.11f * scale, 0.2f * scale);

            if (parent != null)
            {
                Vector3 worldAnchor = transform.TransformPoint(anchorLocal);
                Vector3 localAnchor = partObject.transform.InverseTransformPoint(worldAnchor);
                CharacterJoint joint = partObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent.body;
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = localAnchor;
                joint.connectedAnchor = parent.transform.InverseTransformPoint(worldAnchor);
                joint.axis = Vector3.up;
                joint.swingAxis = Vector3.right;
                joint.enableCollision = false;
                joint.enablePreprocessing = true;
                joint.breakForce = Mathf.Infinity;
                joint.breakTorque = Mathf.Infinity;
                ConfigureJointLimits(joint, id);
                part.joint = joint;
                part.localAnchor = localAnchor;
            }
            else
            {
                part.localAnchor = Vector3.zero;
            }

            Parts.Add(part);
            return part;
        }

        private void ConfigureJointLimits(CharacterJoint joint, string id)
        {
            float twist = 35f, swing1 = 60f, swing2 = 50f;
            switch (id)
            {
                case "torso":
                    twist = 28f; swing1 = 38f; swing2 = 32f;
                    break;
                case "chest":
                    twist = 25f; swing1 = 32f; swing2 = 30f;
                    break;
                case "head":
                    twist = 38f; swing1 = 48f; swing2 = 45f;
                    break;
                default:
                    if (id.StartsWith("upper_arm"))
                    {
                        twist = 52f; swing1 = 85f; swing2 = 72f;
                    }
                    else if (id.StartsWith("forearm"))
                    {
                        twist = 35f; swing1 = 68f; swing2 = 45f;
                    }
                    else if (id.StartsWith("hand"))
                    {
                        twist = 45f; swing1 = 55f; swing2 = 45f;
                    }
                    else if (id.StartsWith("thigh"))
                    {
                        twist = 40f; swing1 = 72f; swing2 = 60f;
                    }
                    else if (id.StartsWith("shin"))
                    {
                        twist = 20f; swing1 = 65f; swing2 = 32f;
                    }
                    else if (id.StartsWith("foot"))
                    {
                        twist = 25f; swing1 = 42f; swing2 = 32f;
                    }
                    break;
            }

            joint.lowTwistLimit = new SoftJointLimit { limit = -twist };
            joint.highTwistLimit = new SoftJointLimit { limit = twist };
            joint.swing1Limit = new SoftJointLimit { limit = swing1 };
            joint.swing2Limit = new SoftJointLimit { limit = swing2 };
            joint.twistLimitSpring = new SoftJointLimitSpring { spring = 0f, damper = 0f };
            joint.swingLimitSpring = new SoftJointLimitSpring { spring = 0f, damper = 0f };
            joint.enableProjection = true;
            joint.projectionDistance = 0.055f * scale;
            joint.projectionAngle = 18f;
        }

        private void InitializeCollisions()
        {
            for (int i = 0; i < Parts.Count; i++)
            {
                Collider a = Parts[i].collider;
                if (a == null)
                    continue;
                for (int j = i + 1; j < Parts.Count; j++)
                {
                    Collider b = Parts[j].collider;
                    if (b != null)
                        Physics.IgnoreCollision(a, b, true);
                }
            }
        }

        public void RefreshCollisionsAfterDetach(GorePart severed)
        {
            if (severed == null)
                return;

            HashSet<GorePart> subtree = new HashSet<GorePart> { severed };
            Queue<GorePart> queue = new Queue<GorePart>();
            queue.Enqueue(severed);
            while (queue.Count > 0)
            {
                GorePart current = queue.Dequeue();
                for (int i = 0; i < Parts.Count; i++)
                {
                    GorePart other = Parts[i];
                    if (other == null || other.detached || other.attachedParent != current)
                        continue;
                    if (subtree.Add(other))
                        queue.Enqueue(other);
                }
            }

            for (int i = 0; i < Parts.Count; i++)
            {
                GorePart sub = Parts[i];
                if (sub == null || sub.collider == null || !subtree.Contains(sub))
                    continue;
                for (int j = 0; j < Parts.Count; j++)
                {
                    GorePart other = Parts[j];
                    if (other == null || other.collider == null || other == sub || subtree.Contains(other))
                        continue;
                    Physics.IgnoreCollision(sub.collider, other.collider, false);
                }
            }
        }

        private void AddBelly(GorePart torso)
        {
            float s = scale;
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "BellyPatch", torso.transform,
                new Vector3(0f, -0.025f, 0.145f) * s, Quaternion.identity,
                new Vector3(0.27f, 0.215f, 0.055f) * s, GoreMaterials.Face, false);
        }

        private void AddFace(GorePart head)
        {
            float s = scale;
            Transform parent = head.transform;
            Material dark = GoreMaterials.DarkFur;

            GoreMaterials.CreateShape(PrimitiveType.Sphere, "Crest", parent, new Vector3(0f, 0.145f, 0.0f) * s,
                Quaternion.identity, new Vector3(0.2f, 0.09f, 0.2f) * s, dark, false);
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "EarL", parent, new Vector3(-0.172f, 0f, 0f) * s,
                Quaternion.identity, new Vector3(0.075f, 0.11f, 0.065f) * s, dark, false);
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "EarR", parent, new Vector3(0.172f, 0f, 0f) * s,
                Quaternion.identity, new Vector3(0.075f, 0.11f, 0.065f) * s, dark, false);

            GoreMaterials.CreateShape(PrimitiveType.Sphere, "BrowRidge", parent, new Vector3(0f, 0.105f, 0.145f) * s,
                Quaternion.identity, new Vector3(0.25f, 0.055f, 0.085f) * s, dark, false);
            GoreMaterials.CreateShape(PrimitiveType.Cube, "BrowL", parent, new Vector3(-0.07f, 0.098f, 0.165f) * s,
                Quaternion.Euler(0f, 0f, -18f), new Vector3(0.125f, 0.038f, 0.04f) * s, dark, false);
            GoreMaterials.CreateShape(PrimitiveType.Cube, "BrowR", parent, new Vector3(0.07f, 0.098f, 0.165f) * s,
                Quaternion.Euler(0f, 0f, 18f), new Vector3(0.125f, 0.038f, 0.04f) * s, dark, false);

            GoreMaterials.CreateShape(PrimitiveType.Sphere, "EyeL", parent, new Vector3(-0.07f, 0.045f, 0.168f) * s,
                Quaternion.identity, new Vector3(0.052f, 0.047f, 0.036f) * s, GoreMaterials.Eye, false);
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "EyeR", parent, new Vector3(0.07f, 0.045f, 0.168f) * s,
                Quaternion.identity, new Vector3(0.052f, 0.047f, 0.036f) * s, GoreMaterials.Eye, false);
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "PupilL", parent, new Vector3(-0.07f, 0.045f, 0.182f) * s,
                Quaternion.identity, new Vector3(0.026f, 0.028f, 0.02f) * s, GoreMaterials.Pupil, false);
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "PupilR", parent, new Vector3(0.07f, 0.045f, 0.182f) * s,
                Quaternion.identity, new Vector3(0.026f, 0.028f, 0.02f) * s, GoreMaterials.Pupil, false);

            GoreMaterials.CreateShape(PrimitiveType.Sphere, "Muzzle", parent, new Vector3(0f, -0.075f, 0.16f) * s,
                Quaternion.identity, new Vector3(0.25f, 0.16f, 0.17f) * s, GoreMaterials.Face, false);
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "Nose", parent, new Vector3(0f, -0.04f, 0.235f) * s,
                Quaternion.identity, new Vector3(0.12f, 0.075f, 0.075f) * s, dark, false);
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "NostrilL", parent, new Vector3(-0.033f, -0.04f, 0.268f) * s,
                Quaternion.identity, new Vector3(0.028f, 0.026f, 0.016f) * s, GoreMaterials.Pupil, false);
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "NostrilR", parent, new Vector3(0.033f, -0.04f, 0.268f) * s,
                Quaternion.identity, new Vector3(0.028f, 0.026f, 0.016f) * s, GoreMaterials.Pupil, false);

            GoreMaterials.CreateShape(PrimitiveType.Sphere, "Mouth", parent, new Vector3(0f, -0.122f, 0.215f) * s,
                Quaternion.identity, new Vector3(0.155f, 0.042f, 0.06f) * s, GoreMaterials.Mouth, false);
            GoreMaterials.CreateShape(PrimitiveType.Cube, "FangL", parent, new Vector3(-0.055f, -0.105f, 0.231f) * s,
                Quaternion.Euler(0f, 0f, 8f), new Vector3(0.024f, 0.042f, 0.022f) * s, GoreMaterials.Bone, false);
            GoreMaterials.CreateShape(PrimitiveType.Cube, "FangR", parent, new Vector3(0.055f, -0.105f, 0.231f) * s,
                Quaternion.Euler(0f, 0f, -8f), new Vector3(0.024f, 0.042f, 0.022f) * s, GoreMaterials.Bone, false);
        }

        private void AddHandDetails(GorePart hand, int sign, string suffix)
        {
            float s = scale;
            Transform parent = hand.transform;
            float[] xs = { -0.052f, -0.018f, 0.018f, 0.052f };
            for (int i = 0; i < xs.Length; i++)
            {
                float lengthScale = i == 0 || i == 3 ? 0.9f : 1.05f;
                Vector3 position = new Vector3(xs[i], i == 1 || i == 2 ? 0.104f : 0.096f, 0.012f) * s;
                Quaternion rotation = Quaternion.Euler(16f, 0f, -xs[i] * 220f);
                GoreMaterials.CreateShape(PrimitiveType.Capsule, "Finger_" + suffix + "_" + i, parent, position, rotation,
                    new Vector3(0.036f, 0.041f * lengthScale, 0.038f) * s, GoreMaterials.Fur, false);
            }

            GoreMaterials.CreateShape(PrimitiveType.Capsule, "Thumb_" + suffix, parent,
                new Vector3(-sign * 0.082f, 0.035f, 0.045f) * s, Quaternion.Euler(28f, 0f, sign * 48f),
                new Vector3(0.042f, 0.043f, 0.044f) * s, GoreMaterials.DarkFur, false);
        }

        private void AddFootToes(GorePart foot)
        {
            float s = scale;
            for (int i = 0; i < 3; i++)
            {
                Vector3 position = new Vector3((i - 1) * 0.055f, -0.012f, 0.148f) * s;
                GoreMaterials.CreateShape(PrimitiveType.Sphere, "Toe_" + i, foot.transform, position, Quaternion.identity,
                    new Vector3(0.062f, 0.062f, 0.068f) * s, GoreMaterials.DarkFur, false);
            }
        }
    }

    public sealed class GorePart : MonoBehaviour
    {
        public GoreRagdoll ragdoll;
        public Rigidbody body;
        public Collider collider;
        public CharacterJoint joint;
        public GorePart attachedParent;
        public string partId;
        public string displayName;
        public bool severable;
        public bool isLimb;
        public bool detached;
        public float tearResistance = 1f;
        public float health = 1f;
        public Vector3 localAnchor;
        public float boneRadius = 0.035f;
        public float boneLength = 0.16f;
        public int woundsAdded;
        public readonly List<GameObject> boneVisuals = new List<GameObject>();

        public bool IsAttached => attachedParent != null && !detached;
        public Vector3 WorldAnchor => transform.TransformPoint(localAnchor);
        public Vector3 Center => body != null ? body.worldCenterOfMass : transform.position;

        public bool HasDetachedAncestor()
        {
            GorePart current = attachedParent;
            int guard = 0;
            while (current != null && guard++ < 64)
            {
                if (current.detached)
                    return true;
                current = current.attachedParent;
            }
            return false;
        }

        public int PartIndex => ragdoll != null ? ragdoll.Parts.IndexOf(this) : -1;

        public bool TakeHit(float damage, Vector3 hitPoint, Vector3 hitDirection, float knockback, float hitScale = -1f)
        {
            if (this == null)
                return false;
            float s = hitScale > 0f ? hitScale : (ragdoll != null ? ragdoll.scale : 1f);
            Vector3 direction = hitDirection.sqrMagnitude > 0.0001f ? hitDirection.normalized : transform.up;
            bool attached = IsAttached;
            if (attached)
                health = Mathf.Max(0f, health - damage / Mathf.Max(0.2f, tearResistance));

            AddWound(hitPoint, s);
            if (body != null && body.gameObject.activeInHierarchy)
            {
                body.AddForceAtPosition(direction * knockback, hitPoint, ForceMode.VelocityChange);
                body.WakeUp();
            }

            Vector3 outward = (hitPoint - Center);
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : direction;
            Vector3 spray = direction * 0.55f + outward * 0.85f + Vector3.up * 0.35f + Random.insideUnitSphere * 0.25f;
            GoreEffects.SpawnBloodBurst(hitPoint, spray, false, s);

            bool sever = attached && health <= 0f;
            BroadcastHit(damage, hitPoint, direction, knockback, s, sever, false);

            if (sever)
            {
                SeverInternal(direction * Mathf.Max(1.6f, knockback * 1.25f) + Vector3.up * 0.55f + outward * 0.6f,
                    hitPoint, false, true);
                return true;
            }

            if (Random.value < 0.35f)
                GoreEffects.SpawnBloodPool(hitPoint, s * Random.Range(0.45f, 0.75f), 0.8f);
            return false;
        }

        public void ApplyNetworkHit(float damage, Vector3 hitPoint, Vector3 hitDirection, float knockback, float hitScale,
            bool severed, bool fromGrab)
        {
            if (this == null)
                return;
            float s = hitScale > 0f ? hitScale : (ragdoll != null ? ragdoll.scale : 1f);
            Vector3 direction = hitDirection.sqrMagnitude > 0.0001f ? hitDirection.normalized : transform.up;
            bool attached = IsAttached;
            if (attached)
                health = Mathf.Max(0f, health - damage / Mathf.Max(0.2f, tearResistance));

            AddWound(hitPoint, s);
            if (body != null && body.gameObject.activeInHierarchy)
            {
                body.AddForceAtPosition(direction * knockback, hitPoint, ForceMode.VelocityChange);
                body.WakeUp();
            }

            Vector3 outward = (hitPoint - Center);
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : direction;
            Vector3 spray = direction * 0.55f + outward * 0.85f + Vector3.up * 0.35f + Random.insideUnitSphere * 0.25f;
            GoreEffects.SpawnBloodBurst(hitPoint, spray, false, s);

            if (attached && health <= 0f)
                health = 0f;

            if (Random.value < 0.35f)
                GoreEffects.SpawnBloodPool(hitPoint, s * Random.Range(0.45f, 0.75f), 0.8f);
        }

        public bool ApplyGrabDamage(float damage, Vector3 pullDirection)
        {
            if (!IsAttached || damage <= 0f)
                return false;
            health = Mathf.Max(0f, health - damage / Mathf.Max(0.2f, tearResistance));
            if (health > 0f)
                return false;

            Vector3 direction = pullDirection.sqrMagnitude > 0.0001f ? pullDirection.normalized : transform.up;
            Sever(direction * 2.4f + Vector3.up * 0.6f, WorldAnchor, true);
            return true;
        }

        public void AddWound(Vector3 worldPoint, float hitScale = -1f)
        {
            if (woundsAdded >= 10)
                return;
            float s = hitScale > 0f ? hitScale : (ragdoll != null ? ragdoll.scale : 1f);
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            if (local.sqrMagnitude < 0.0001f)
                local = Vector3.forward * (0.05f * s);
            Vector3 outwardLocal = local.sqrMagnitude > 0.0001f ? local.normalized : Vector3.forward;
            Vector3 inward = -outwardLocal;
            float size = Random.Range(0.085f, 0.14f) * s;
            int seed = Random.Range(1, int.MaxValue);
            Vector3 worldNormal = transform.TransformDirection(outwardLocal);
            if (GoreEffects.SpawnAttachedWound(transform, worldPoint, worldNormal, size, seed, false) == null)
            {
                Vector3 coreLocal = local + inward * (0.012f * s);
                GoreMaterials.CreateShape(PrimitiveType.Sphere, "Wound", transform, coreLocal,
                    Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                    new Vector3(size * 0.6f, size * 0.55f, size * 0.4f), GoreMaterials.Gore, false);
            }
            woundsAdded++;
        }

        public void Sever(Vector3 deltaVelocity, Vector3 hitPoint, bool fromGrab)
        {
            SeverInternal(deltaVelocity, hitPoint, fromGrab, true);
        }

        public void ApplyNetworkSever(Vector3 deltaVelocity, Vector3 hitPoint, bool fromGrab)
        {
            SeverInternal(deltaVelocity, hitPoint, fromGrab, false);
        }

        private void SeverInternal(Vector3 deltaVelocity, Vector3 hitPoint, bool fromGrab, bool broadcast)
        {
            if (detached || attachedParent == null)
                return;

            detached = true;
            GorePart parent = attachedParent;
            float s = ragdoll != null ? ragdoll.scale : 1f;
            Vector3 worldAnchor = transform.TransformPoint(localAnchor);
            Vector3 parentLocalAnchor = parent.transform.InverseTransformPoint(worldAnchor);

            if (joint != null)
            {
                joint.connectedBody = null;
                Object.Destroy(joint);
                joint = null;
            }

            if (body != null && body.gameObject.activeInHierarchy)
            {
                body.linearVelocity += deltaVelocity;
                body.angularVelocity += Random.insideUnitSphere * 2.4f;
                body.WakeUp();
            }

            if (ragdoll != null)
                ragdoll.RefreshCollisionsAfterDetach(this);

            if (broadcast && ragdoll != null && ragdoll.hasNetworkId && GoreNetwork.InRoomNow)
            {
                int index = PartIndex;
                if (index >= 0)
                    GoreNetwork.BroadcastRagdollSever(ragdoll, index, deltaVelocity, worldAnchor, fromGrab);
            }

            Vector3 childDirection = localAnchor.sqrMagnitude > 0.0001f ? localAnchor.normalized : Vector3.up;
            Vector3 parentDirection = parentLocalAnchor.sqrMagnitude > 0.0001f ? parentLocalAnchor.normalized : Vector3.down;
            AddBoneStump(this, localAnchor, childDirection, s);
            AddBoneStump(parent, parentLocalAnchor, parentDirection, s);

            Vector3 burstDirection = deltaVelocity.sqrMagnitude > 0.001f ? deltaVelocity.normalized : Vector3.up;
            GoreEffects.SpawnBloodBurst(worldAnchor, burstDirection + Vector3.up * 0.5f + Random.insideUnitSphere * 0.45f, true, s);
            GoreEffects.SpawnSound(worldAnchor, GoreAssets.Tear, 0.8f);
            GoreEffects.SpawnBloodPool(worldAnchor, s * Random.Range(0.95f, 1.35f));
            int chunkCount = Mathf.CeilToInt((fromGrab ? 2.2f : 3.2f) * Mathf.Clamp(Gore.intensityPercent / 100f, 0.25f, 2f));
            GoreEffects.SpawnGoreChunks(worldAnchor, burstDirection + Vector3.up * 0.55f, s, Mathf.Clamp(chunkCount, 1, 6), true);
        }

        private void BroadcastHit(float damage, Vector3 hitPoint, Vector3 direction, float knockback, float hitScale, bool severed, bool fromGrab)
        {
            if (ragdoll == null || !ragdoll.hasNetworkId || !GoreNetwork.InRoomNow)
                return;
            int index = PartIndex;
            if (index < 0)
                return;
            GoreNetwork.BroadcastRagdollHit(ragdoll, index, damage, hitPoint, direction, knockback, hitScale, severed, fromGrab);
        }

        private static void AddBoneStump(GorePart owner, Vector3 localPosition, Vector3 localDirection, float scale)
        {
            if (owner == null || !GoreMaterials.EnsureCreated())
                return;

            Transform parent = owner.transform;
            Vector3 direction = localDirection.sqrMagnitude > 0.0001f ? localDirection.normalized : Vector3.up;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, direction);
            float radius = Mathf.Max(0.02f * scale, owner.boneRadius);
            float collarRadius = Mathf.Min(0.165f * scale, Mathf.Max(radius * 3.25f, 0.052f * scale));

            GoreMaterials.CreateShape(PrimitiveType.Sphere, "FleshCollar", parent, localPosition + direction * (0.005f * scale),
                rotation, new Vector3(collarRadius * 2f, 0.034f * scale, collarRadius * 2f), GoreMaterials.Gore, false);
            GoreMaterials.CreateShape(PrimitiveType.Sphere, "FleshCollarInner", parent, localPosition + direction * (0.022f * scale),
                rotation, new Vector3(collarRadius * 1.15f, 0.024f * scale, collarRadius * 1.15f), GoreMaterials.Gore, false);

            float length = owner.boneLength;
            GameObject exposedBone = GoreMaterials.CreateShape(PrimitiveType.Capsule, "ExposedBone", parent, localPosition + direction * (length * 0.34f),
                rotation, new Vector3(radius * 2f, length * 0.5f, radius * 2f), GoreMaterials.Bone, false);
            GameObject boneKnob = GoreMaterials.CreateShape(PrimitiveType.Sphere, "BoneKnob", parent, localPosition + direction * (length * 0.84f),
                rotation, Vector3.one * (radius * 2.85f), GoreMaterials.Bone, false);
            GameObject boneShard = GoreMaterials.CreateShape(PrimitiveType.Capsule, "BoneShard", parent,
                localPosition + direction * (length * 0.28f) + Quaternion.AngleAxis(90f, Vector3.forward) * direction * (radius * 0.85f),
                rotation * Quaternion.Euler(0f, 0f, 48f), new Vector3(radius * 0.9f, length * 0.25f, radius * 0.9f), GoreMaterials.Bone, false);

            bool showBones = Gore.bonesEnabled;
            AddBoneVisual(owner, exposedBone, showBones);
            AddBoneVisual(owner, boneKnob, showBones);
            AddBoneVisual(owner, boneShard, showBones);

            if (Random.value < 0.65f)
            {
                bool gut = Random.value < 0.22f;
                float strandLength = Random.Range(0.08f, 0.17f) * scale * (gut ? 1.35f : 1f);
                float strandThickness = Mathf.Max(0.006f, radius * Random.Range(0.22f, 0.4f));
                GoreEffects.SpawnDangle(parent, localPosition + direction * (0.008f * scale), strandLength, strandThickness, gut);
            }

            if (Random.value < 0.2f)
            {
                GameObject organ = GoreAssets.CreateOrgan(Random.Range(0, 5), parent);
                if (organ != null)
                {
                    organ.transform.localPosition = localPosition + direction * (0.03f * scale);
                    organ.transform.localRotation = Random.rotationUniform;
                    organ.transform.localScale = Vector3.one * (scale * Random.Range(0.7f, 1.1f));
                }
            }
        }

        private static void AddBoneVisual(GorePart owner, GameObject bone, bool visible)
        {
            if (owner == null || bone == null)
                return;
            bone.SetActive(visible);
            owner.boneVisuals.Add(bone);
        }
    }
}
