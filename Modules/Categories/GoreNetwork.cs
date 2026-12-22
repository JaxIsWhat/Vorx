/*
 * Vorx  Modules/Categories/GoreNetwork.cs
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
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Vorx.Core;
using PhotonRoom = Photon.Realtime.Room;

namespace Vorx.Modules.Categories
{
    /// <summary>
    /// Synchronizes Vorx gore ragdolls, live-player wounds, and clear actions between Vorx clients
    /// in the same Photon room. Every client applies its own local actions first and broadcasts the
    /// result; remote clients reproduce the same deterministic action locally.
    /// </summary>
    [AddOnStart]
    public sealed class GoreNetwork : MonoBehaviour
    {
        public const byte GoreEventCode = 219;

        private const byte CmdRagdollSpawn = 1;
        private const byte CmdRagdollHit = 2;
        private const byte CmdRagdollSever = 3;
        private const byte CmdRagdollRemove = 4;
        private const byte CmdClearRagdolls = 5;
        private const byte CmdLiveHit = 6;
        private const byte CmdClearLive = 7;
        private const byte CmdClearFx = 8;

        private const int MaxPayloadArgs = 20;
        private const int MaxRemoteRagdolls = 64;
        private const int MaxEventsPerSecond = 90;

        private sealed class RateBucket
        {
            public float windowStart;
            public int count;
        }

        private static readonly Dictionary<int, RateBucket> rateBuckets = new Dictionary<int, RateBucket>();
        private static readonly RaiseEventOptions OthersOptions = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
        private static GoreNetwork instance;

        private bool systemSubscribed;
        private bool clientSubscribed;
        private float nextSubscribeAttempt;
        private float nextBucketPrune;

        public static bool InRoomNow
        {
            get
            {
                try
                {
                    return PhotonNetwork.InRoom
                        && ManagerRegistry.NetworkSystem != null
                        && ManagerRegistry.NetworkSystem.InRoom
                        && PhotonNetwork.CurrentRoom != null;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static int LocalActorNumber
        {
            get
            {
                try
                {
                    Player local = PhotonNetwork.LocalPlayer;
                    if (local != null)
                        return local.ActorNumber;

                    NetPlayer netLocal = ManagerRegistry.NetworkSystem != null ? ManagerRegistry.NetworkSystem.LocalPlayer : null;
                    if (netLocal != null)
                        return netLocal.ActorNumber;
                }
                catch
                {
                    // Ignore: called during startup or shutdown transitions.
                }
                return 0;
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            TrySubscribe();
        }

        private void OnEnable()
        {
            TrySubscribe();
        }

        private void Update()
        {
            if (!systemSubscribed || !clientSubscribed)
            {
                if (Time.unscaledTime >= nextSubscribeAttempt)
                {
                    nextSubscribeAttempt = Time.unscaledTime + 1f;
                    TrySubscribe();
                }
            }

            if (Time.unscaledTime >= nextBucketPrune)
            {
                nextBucketPrune = Time.unscaledTime + 10f;
                if (rateBuckets.Count > MaxRemoteRagdolls)
                    rateBuckets.Clear();
            }

            try { GoreLivePlayer.Update(); }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;

            try
            {
                if (systemSubscribed)
                {
                    NetworkSystem net = ManagerRegistry.NetworkSystem;
                    if (net != null)
                    {
                        net.OnJoinedRoomEvent -= HandleJoinedRoom;
                        net.OnReturnedToSinglePlayer -= HandleLeftRoom;
                        net.OnPreLeavingRoom -= HandleLeftRoom;
                        net.OnPlayerLeft -= HandlePlayerLeft;
                        net.OnPlayerJoined -= HandlePlayerJoined;
                        net.OnMasterClientSwitchedEvent -= HandleMasterClientSwitched;
                    }
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }

            try
            {
                if (clientSubscribed)
                {
                    LoadBalancingClient client = ManagerRegistry.NetworkingClient;
                    if (client != null)
                        client.EventReceived -= OnEvent;
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private void TrySubscribe()
        {
            if (!systemSubscribed)
            {
                try
                {
                    NetworkSystem net = ManagerRegistry.NetworkSystem;
                    if (net != null)
                    {
                        net.OnJoinedRoomEvent += HandleJoinedRoom;
                        net.OnReturnedToSinglePlayer += HandleLeftRoom;
                        net.OnPreLeavingRoom += HandleLeftRoom;
                        net.OnPlayerLeft += HandlePlayerLeft;
                        net.OnPlayerJoined += HandlePlayerJoined;
                        net.OnMasterClientSwitchedEvent += HandleMasterClientSwitched;
                        systemSubscribed = true;
                    }
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                }
            }

            if (!clientSubscribed)
            {
                try
                {
                    LoadBalancingClient client = ManagerRegistry.NetworkingClient;
                    if (client != null)
                    {
                        client.EventReceived += OnEvent;
                        clientSubscribed = true;
                    }
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                }
            }
        }

        private void HandleJoinedRoom()
        {
            rateBuckets.Clear();
            ClearAllNetworkedState();
        }

        private void HandleLeftRoom()
        {
            ClearAllNetworkedState();
        }

        private void HandleMasterClientSwitched(NetPlayer newMaster)
        {
            rateBuckets.Clear();
        }

        private void HandlePlayerLeft(NetPlayer player)
        {
            if (player == null)
                return;

            int actor;
            try { actor = player.ActorNumber; }
            catch { return; }
            if (actor <= 0)
                return;

            rateBuckets.Remove(actor);
            try { GoreRagdoll.DestroyAllByOwner(actor); }
            catch (Exception exception) { Logs.Debug(exception); }
            try { GoreLivePlayer.ClearForActor(actor); }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        private void HandlePlayerJoined(NetPlayer player)
        {
            if (player == null || !InRoomNow)
                return;

            int actor;
            try
            {
                if (player.IsLocal)
                    return;
                actor = player.ActorNumber;
            }
            catch
            {
                return;
            }
            if (actor <= 0)
                return;

            ResendLocalStateTo(actor);
        }

        private static void ClearAllNetworkedState()
        {
            rateBuckets.Clear();
            try { GoreRagdoll.DestroyAll(); }
            catch (Exception exception) { Logs.Debug(exception); }
            try { GoreLivePlayer.ClearAll(); }
            catch (Exception exception) { Logs.Debug(exception); }
            try { GoreEffects.ClearAll(); }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        private static void ResendLocalStateTo(int targetActor)
        {
            int local = LocalActorNumber;
            if (local <= 0 || targetActor <= 0)
                return;

            try
            {
                List<GoreRagdoll> snapshot = new List<GoreRagdoll>(GoreRagdoll.All);
                for (int i = 0; i < snapshot.Count; i++)
                {
                    GoreRagdoll ragdoll = snapshot[i];
                    if (ragdoll == null || !ragdoll.hasNetworkId || ragdoll.ownerActor != local)
                        continue;

                    BroadcastRagdollSpawn(ragdoll, targetActor);

                    for (int p = 0; p < ragdoll.Parts.Count; p++)
                    {
                        GorePart part = ragdoll.Parts[p];
                        if (part == null || !part.detached || part.attachedParent == null)
                            continue;

                        SendToActor(targetActor, CmdRagdollSever,
                            ragdoll.ownerActor, ragdoll.sequence, p, Vector3.zero, part.WorldAnchor, false);
                    }
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }

            try
            {
                List<GoreLivePlayer.WoundRecord> records = GoreLivePlayer.GetLocalWoundRecords();
                for (int i = 0; i < records.Count; i++)
                {
                    GoreLivePlayer.WoundRecord record = records[i];
                    if (record.SenderActor != local)
                        continue;
                    SendToActor(targetActor, CmdLiveHit,
                        record.TargetActor, record.AnchorIndex, record.LocalPoint, record.LocalNormal,
                        record.LocalDirection, record.Seed, record.Size, record.Bleeder);
                }
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
            }
        }

        private static bool AllowEvent(int senderActor, int payloadLength)
        {
            if (senderActor <= 0)
                return false;
            if (payloadLength < 1 || payloadLength > MaxPayloadArgs)
                return false;

            float now = Time.unscaledTime;
            if (!rateBuckets.TryGetValue(senderActor, out RateBucket bucket))
            {
                bucket = new RateBucket { windowStart = now, count = 0 };
                rateBuckets[senderActor] = bucket;
            }

            if (now - bucket.windowStart >= 1f)
            {
                bucket.windowStart = now;
                bucket.count = 0;
            }

            if (bucket.count >= MaxEventsPerSecond)
                return false;

            bucket.count++;
            return true;
        }

        private static void OnEvent(EventData data)
        {
            if (data == null || data.Code != GoreEventCode)
                return;
            if (!InRoomNow)
                return;

            try
            {
                PhotonRoom room = PhotonNetwork.CurrentRoom;
                if (room == null)
                    return;

                int senderActor = data.Sender;
                if (senderActor <= 0)
                    return;

                NetPlayer sender = room.GetPlayer(senderActor);
                if (sender == null || sender.IsLocal)
                    return;

                object[] args = data.CustomData as object[];
                if (!AllowEvent(senderActor, args == null ? 0 : args.Length))
                    return;
                if (args[0] == null)
                    return;

                byte command = Convert.ToByte(args[0]);
                switch (command)
                {
                    case CmdRagdollSpawn:
                        HandleRagdollSpawn(senderActor, args);
                        break;
                    case CmdRagdollHit:
                        HandleRagdollHit(senderActor, args);
                        break;
                    case CmdRagdollSever:
                        HandleRagdollSever(senderActor, args);
                        break;
                    case CmdRagdollRemove:
                        HandleRagdollRemove(senderActor, args);
                        break;
                    case CmdClearRagdolls:
                        GoreRagdoll.DestroyAll();
                        break;
                    case CmdLiveHit:
                        HandleLiveHit(senderActor, args);
                        break;
                    case CmdClearLive:
                        GoreLivePlayer.ClearAll();
                        break;
                    case CmdClearFx:
                        GoreEffects.ClearAll();
                        break;
                }
            }
            catch (Exception exception)
            {
                if (Logs.ShouldLogRepeated("gore-network-event", out int count))
                    Logs.LogError($"Error processing gore event (x{count}): {exception}");
            }
        }

        private static void HandleRagdollSpawn(int senderActor, object[] args)
        {
            if (args.Length < 6)
                return;

            int owner = ToInt(args[1]);
            int sequence = ToInt(args[2]);
            if (owner != senderActor || sequence <= 0)
                return;

            Vector3 position = ToVector3(args[3]);
            Quaternion facing = ToQuaternion(args[4]);
            float scale = ToFloat(args[5]);
            if (!IsFinite(position) || position.sqrMagnitude > 100000000f || !IsFinite(facing) || !IsFinite(scale))
                return;

            facing = NormalizeQuaternion(facing);
            scale = Mathf.Clamp(scale, 0.45f, 2.2f);

            if (GoreRagdoll.FindByNetworkId(owner, sequence) != null)
                return;

            while (CountRemoteRagdolls() >= MaxRemoteRagdolls)
            {
                GoreRagdoll oldestRemote = null;
                for (int i = 0; i < GoreRagdoll.All.Count; i++)
                {
                    GoreRagdoll candidate = GoreRagdoll.All[i];
                    if (candidate != null && candidate.hasNetworkId && candidate.ownerActor != LocalActorNumber)
                    {
                        oldestRemote = candidate;
                        break;
                    }
                }
                if (oldestRemote == null)
                    break;
                GoreRagdoll.All.Remove(oldestRemote);
                Destroy(oldestRemote.gameObject);
            }

            try { GoreRagdoll.SpawnRemote(owner, sequence, position, facing, scale); }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        private static void HandleRagdollHit(int senderActor, object[] args)
        {
            if (args.Length < 11)
                return;

            int owner = ToInt(args[1]);
            int sequence = ToInt(args[2]);
            int partIndex = ToInt(args[3]);
            float damage = ToFloat(args[4]);
            Vector3 hitPoint = ToVector3(args[5]);
            Vector3 hitDir = ToVector3(args[6]);
            float knockback = ToFloat(args[7]);
            float hitScale = ToFloat(args[8]);
            bool severed = args[9] is bool s && s;
            bool fromGrab = args[10] is bool g && g;

            if (owner <= 0 || sequence <= 0 || partIndex < 0 || partIndex > 127)
                return;
            if (!IsFinite(damage) || !IsFinite(hitPoint) || !IsFinite(hitDir) || !IsFinite(knockback) || !IsFinite(hitScale))
                return;

            GoreRagdoll ragdoll = GoreRagdoll.FindByNetworkId(owner, sequence);
            if (ragdoll == null || partIndex >= ragdoll.Parts.Count)
                return;

            GorePart part = ragdoll.Parts[partIndex];
            if (part == null)
                return;

            damage = Mathf.Clamp(damage, 0f, 20f);
            knockback = Mathf.Clamp(knockback, 0f, 20f);
            hitScale = Mathf.Clamp(hitScale, 0.3f, 3f);
            if (hitDir.sqrMagnitude > 0.0001f)
                hitDir.Normalize();

            try { part.ApplyNetworkHit(damage, hitPoint, hitDir, knockback, hitScale, severed, fromGrab); }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        private static void HandleRagdollSever(int senderActor, object[] args)
        {
            if (args.Length < 7)
                return;

            int owner = ToInt(args[1]);
            int sequence = ToInt(args[2]);
            int partIndex = ToInt(args[3]);
            Vector3 delta = ToVector3(args[4]);
            Vector3 hitPoint = ToVector3(args[5]);
            bool fromGrab = args[6] is bool g && g;

            if (owner <= 0 || sequence <= 0 || partIndex < 0 || partIndex > 127)
                return;
            if (!IsFinite(delta) || !IsFinite(hitPoint))
                return;
            if (delta.sqrMagnitude > 400f)
                delta = Vector3.ClampMagnitude(delta, 20f);

            GoreRagdoll ragdoll = GoreRagdoll.FindByNetworkId(owner, sequence);
            if (ragdoll == null || partIndex >= ragdoll.Parts.Count)
                return;

            GorePart part = ragdoll.Parts[partIndex];
            if (part == null)
                return;

            try { part.ApplyNetworkSever(delta, hitPoint, fromGrab); }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        private static void HandleRagdollRemove(int senderActor, object[] args)
        {
            if (args.Length < 3)
                return;

            int owner = ToInt(args[1]);
            int sequence = ToInt(args[2]);
            if (owner <= 0 || sequence <= 0 || owner != senderActor)
                return;

            GoreRagdoll ragdoll = GoreRagdoll.FindByNetworkId(owner, sequence);
            if (ragdoll == null)
                return;

            GoreRagdoll.All.Remove(ragdoll);
            Destroy(ragdoll.gameObject);
        }

        private static void HandleLiveHit(int senderActor, object[] args)
        {
            if (args.Length < 9)
                return;

            int targetActor = ToInt(args[1]);
            int anchorIndex = ToInt(args[2]);
            Vector3 localPoint = ToVector3(args[3]);
            Vector3 localNormal = ToVector3(args[4]);
            Vector3 localDir = ToVector3(args[5]);
            int seed = ToInt(args[6]);
            float size = ToFloat(args[7]);
            bool bleeder = args[8] is bool b && b;

            if (targetActor <= 0 || anchorIndex < 0 || anchorIndex > 3)
                return;
            if (!IsFinite(localPoint) || !IsFinite(localNormal) || !IsFinite(localDir) || !IsFinite(size))
                return;
            if (localPoint.sqrMagnitude > 100f)
                return;
            if (size <= 0f || size > 1f)
                size = Mathf.Clamp(size, 0.04f, 0.5f);
            if (localNormal.sqrMagnitude > 0.0001f)
                localNormal.Normalize();
            if (localDir.sqrMagnitude > 0.0001f)
                localDir.Normalize();

            try { GoreLivePlayer.ApplyNetworkHit(senderActor, targetActor, anchorIndex, localPoint, localNormal, localDir, seed, size, bleeder); }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        public static void BroadcastRagdollSpawn(GoreRagdoll ragdoll, int targetActor = 0)
        {
            if (ragdoll == null || !ragdoll.hasNetworkId || !InRoomNow)
                return;

            object[] payload =
            {
                ragdoll.ownerActor, ragdoll.sequence, ragdoll.transform.position, ragdoll.transform.rotation, ragdoll.scale
            };

            if (targetActor > 0)
                SendToActor(targetActor, CmdRagdollSpawn, payload);
            else
                Send(CmdRagdollSpawn, payload);
        }

        public static void BroadcastRagdollHit(GoreRagdoll ragdoll, int partIndex, float damage, Vector3 hitPoint, Vector3 hitDir,
            float knockback, float hitScale, bool severed, bool fromGrab)
        {
            if (ragdoll == null || !ragdoll.hasNetworkId || !InRoomNow)
                return;

            Send(CmdRagdollHit,
                ragdoll.ownerActor, ragdoll.sequence, partIndex, damage, hitPoint, hitDir, knockback, hitScale, severed, fromGrab);
        }

        public static void BroadcastRagdollSever(GoreRagdoll ragdoll, int partIndex, Vector3 deltaVelocity, Vector3 hitPoint, bool fromGrab)
        {
            if (ragdoll == null || !ragdoll.hasNetworkId || !InRoomNow)
                return;

            Send(CmdRagdollSever,
                ragdoll.ownerActor, ragdoll.sequence, partIndex, deltaVelocity, hitPoint, fromGrab);
        }

        public static void BroadcastRagdollRemove(int ownerActor, int sequence)
        {
            if (ownerActor <= 0 || sequence <= 0 || !InRoomNow)
                return;

            Send(CmdRagdollRemove, ownerActor, sequence);
        }

        public static void BroadcastClearRagdolls()
        {
            if (!InRoomNow)
                return;

            Send(CmdClearRagdolls);
        }

        public static void BroadcastLiveHit(int targetActor, int anchorIndex, Vector3 localPoint, Vector3 localNormal,
            Vector3 localDir, int seed, float size, bool bleeder)
        {
            if (targetActor <= 0 || !InRoomNow)
                return;

            Send(CmdLiveHit, targetActor, anchorIndex, localPoint, localNormal, localDir, seed, size, bleeder);
        }

        public static void BroadcastClearLive()
        {
            if (!InRoomNow)
                return;

            Send(CmdClearLive);
        }

        public static void BroadcastClearFx()
        {
            if (!InRoomNow)
                return;

            Send(CmdClearFx);
        }

        private static void Send(byte command, params object[] args)
        {
            SendCore(command, args, OthersOptions);
        }

        private static void SendToActor(int targetActor, byte command, params object[] args)
        {
            if (targetActor <= 0)
                return;

            RaiseEventOptions options = new RaiseEventOptions { TargetActors = new[] { targetActor } };
            SendCore(command, args, options);
        }

        private static void SendCore(byte command, object[] args, RaiseEventOptions options)
        {
            if (!InRoomNow)
                return;

            try
            {
                int length = args == null ? 1 : args.Length + 1;
                if (length > MaxPayloadArgs)
                    return;

                object[] payload = new object[length];
                payload[0] = command;
                if (args != null)
                    Array.Copy(args, 0, payload, 1, args.Length);

                PhotonNetwork.RaiseEvent(GoreEventCode, payload, options, SendOptions.SendReliable);
            }
            catch (Exception exception)
            {
                if (Logs.ShouldLogRepeated("gore-network-send", out int count))
                    Logs.LogWarning($"Could not send gore event (x{count}): {exception.Message}");
            }
        }

        private static int CountRemoteRagdolls()
        {
            int local = LocalActorNumber;
            int count = 0;
            for (int i = 0; i < GoreRagdoll.All.Count; i++)
            {
                GoreRagdoll ragdoll = GoreRagdoll.All[i];
                if (ragdoll != null && ragdoll.hasNetworkId && ragdoll.ownerActor != local)
                    count++;
            }
            return count;
        }

        private static float ToFloat(object value)
        {
            if (value is float f)
                return f;
            if (value is int i)
                return i;
            if (value is double d)
                return (float)d;
            if (value is byte b)
                return b;
            if (value is short s)
                return s;
            try { return Convert.ToSingle(value); }
            catch { return float.NaN; }
        }

        private static int ToInt(object value)
        {
            if (value is int i)
                return i;
            if (value is byte b)
                return b;
            if (value is short s)
                return s;
            if (value is uint u)
                return unchecked((int)u);
            try { return Convert.ToInt32(value); }
            catch { return 0; }
        }

        private static Vector3 ToVector3(object value)
        {
            if (value is Vector3 v)
                return v;
            if (value is float[] floats && floats.Length >= 3)
                return new Vector3(floats[0], floats[1], floats[2]);
            return new Vector3(float.NaN, float.NaN, float.NaN);
        }

        private static Quaternion ToQuaternion(object value)
        {
            if (value is Quaternion q)
                return q;
            if (value is float[] floats && floats.Length >= 4)
                return new Quaternion(floats[0], floats[1], floats[2], floats[3]);
            return new Quaternion(float.NaN, float.NaN, float.NaN, float.NaN);
        }

        private static Quaternion NormalizeQuaternion(Quaternion value)
        {
            float sqr = value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w;
            if (sqr < 0.0001f || float.IsNaN(sqr) || float.IsInfinity(sqr))
                return Quaternion.identity;
            float inv = 1f / Mathf.Sqrt(sqr);
            return new Quaternion(value.x * inv, value.y * inv, value.z * inv, value.w * inv);
        }

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(Vector3 value) =>
            IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);

        private static bool IsFinite(Quaternion value) =>
            IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z) && IsFinite(value.w);
    }
}
