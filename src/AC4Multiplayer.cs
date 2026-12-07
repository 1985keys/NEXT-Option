using System;
using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace ArmoredCore4NO
{
    [NetworkMessage]
    public struct AC4NetSpawnMsg
    {
        public uint ownerNetId;
        public string name;
        public int headId;
        public int coreId;
        public int armsId;
        public int legsId;
        public int boosterId;
        public int armUnitRId;
        public int armUnitLId;
        public int backUnitRId;
        public int backUnitLId;
        public int shoulderId;
        public string baseHex;
        public string aidHex;
        public string supportHex;
        public string optionalHex;
        public string jointHex;
        public string eyeHex;
        public Vector3 pos;
        public float yaw;
    }

    [NetworkMessage]
    public struct AC4NetStateMsg
    {
        public uint ownerNetId;
        public Vector3 pos;
        public Vector3 vel;
        public float yaw;
        public float aimPitch;
        public float aimYaw;
        public bool grounded;
        public bool boostActive;
        public bool overedBoost;
        public int qbSeq;
        public int qbDir;
    }

    [NetworkMessage]
    public struct AC4NetDespawnMsg
    {
        public uint ownerNetId;
    }

    public static class AC4Multiplayer
    {
        private class RemoteNextEntry
        {
            public AC4NetSpawnMsg meta;
            public AC4AssemblyHandles handles;
            public AC4Animator anim;
            public Vector3 targetPos;
            public Vector3 vel;
            public float targetYaw;
            public float aimPitch;
            public float aimYaw;
            public bool grounded;
            public bool boostActive;
            public bool overedBoost;
            public int qbSeq;
            public int qbDir;
        }

        private static readonly Dictionary<uint, RemoteNextEntry> _remotes = new Dictionary<uint, RemoteNextEntry>();
        private static readonly Dictionary<uint, AC4NetSpawnMsg> _serverKnownSpawns = new Dictionary<uint, AC4NetSpawnMsg>();
        private static bool _handlersRegistered;
        private static float _stateSyncTimer;

        public static bool IsMultiplayerActive
        {
            get
            {
                var nm = NetworkManagerNuclearOption.i;
                if (nm == null || !nm.IsNetworkActive) return false;
                if (nm.Server.Active && nm.Server.AuthenticatedPlayers != null && nm.Server.AuthenticatedPlayers.Count > 1) return true;
                return nm.Client.Active && !nm.Server.Active;
            }
        }

        public static uint LocalPlayerNetId
        {
            get
            {
                if (GameManager.GetLocalPlayer<NuclearOption.Networking.Player>(out var lp) && lp != null)
                    return lp.NetId;
                return 0;
            }
        }

        public static void EnsureHandlers()
        {
            if (_handlersRegistered) return;
            var nm = NetworkManagerNuclearOption.i;
            if (nm == null || !nm.IsNetworkActive) return;

            if (nm.Server.Active && nm.Server.MessageHandler != null)
            {
                nm.Server.MessageHandler.RegisterHandler<AC4NetSpawnMsg>(OnServerSpawn);
                nm.Server.MessageHandler.RegisterHandler<AC4NetStateMsg>(OnServerState);
                nm.Server.MessageHandler.RegisterHandler<AC4NetDespawnMsg>(OnServerDespawn);
            }
            if (nm.Client.Active && nm.Client.MessageHandler != null)
            {
                nm.Client.MessageHandler.RegisterHandler<AC4NetSpawnMsg>(OnClientSpawn);
                nm.Client.MessageHandler.RegisterHandler<AC4NetStateMsg>(OnClientState);
                nm.Client.MessageHandler.RegisterHandler<AC4NetDespawnMsg>(OnClientDespawn);
            }
            _handlersRegistered = true;
        }

        public static void ResetOnDisconnect()
        {
            _handlersRegistered = false;
            _serverKnownSpawns.Clear();
            foreach (var r in _remotes.Values)
            {
                if (r?.handles?.root != null)
                    UnityEngine.Object.Destroy(r.handles.root);
            }
            _remotes.Clear();
        }

        public static void BroadcastLocalSpawn(AC4Loadout lo, Vector3 pos, float yaw)
        {
            var nm = NetworkManagerNuclearOption.i;
            if (nm == null || !nm.IsNetworkActive) return;
            EnsureHandlers();

            uint myId = LocalPlayerNetId;
            if (myId == 0 || lo == null) return;

            var msg = new AC4NetSpawnMsg
            {
                ownerNetId = myId,
                name = lo.name ?? "NEXT",
                headId = lo.headId,
                coreId = lo.coreId,
                armsId = lo.armsId,
                legsId = lo.legsId,
                boosterId = lo.boosterId,
                armUnitRId = lo.armUnitRId,
                armUnitLId = lo.armUnitLId,
                backUnitRId = lo.backUnitRId,
                backUnitLId = lo.backUnitLId,
                shoulderId = lo.shoulderId,
                baseHex = lo.colors.baseHex,
                aidHex = lo.colors.aidHex,
                supportHex = lo.colors.supportHex,
                optionalHex = lo.colors.optionalHex,
                jointHex = lo.colors.jointHex,
                eyeHex = lo.colors.eyeHex,
                pos = pos,
                yaw = yaw,
            };

            if (nm.Server.Active)
            {
                _serverKnownSpawns[myId] = msg;
                nm.Server.SendToAll(msg, true, Channel.Reliable);
            }
            else if (nm.Client.Active)
            {
                nm.Client.Send(msg);
            }
        }

        public static void BroadcastLocalDespawn()
        {
            var nm = NetworkManagerNuclearOption.i;
            if (nm == null || !nm.IsNetworkActive) return;
            uint myId = LocalPlayerNetId;
            if (myId == 0) return;

            var msg = new AC4NetDespawnMsg { ownerNetId = myId };
            if (nm.Server.Active)
            {
                _serverKnownSpawns.Remove(myId);
                nm.Server.SendToAll(msg, true, Channel.Reliable);
            }
            else if (nm.Client.Active)
            {
                nm.Client.Send(msg);
            }
        }

        public static void Tick(float dt)
        {
            var nm = NetworkManagerNuclearOption.i;
            if (nm == null || !nm.IsNetworkActive)
            {
                if (_handlersRegistered || _remotes.Count > 0) ResetOnDisconnect();
                return;
            }
            EnsureHandlers();

            // Send local player NEXT state at ~18Hz
            if (AC4Session.PlayerNext != null && AC4Session.PlayerMotor != null)
            {
                _stateSyncTimer -= dt;
                if (_stateSyncTimer <= 0f)
                {
                    _stateSyncTimer = 0.055f;
                    uint myId = LocalPlayerNetId;
                    if (myId != 0)
                    {
                        var st = new AC4NetStateMsg
                        {
                            ownerNetId = myId,
                            pos = AC4Session.PlayerNext.transform.position,
                            vel = AC4Session.PlayerMotor.velocity,
                            yaw = AC4Session.PlayerMotor.yawDeg,
                            aimPitch = AC4Session.PlayerAnimator != null ? AC4Session.PlayerAnimator.aimPitchDeg : 0f,
                            aimYaw = AC4Session.PlayerAnimator != null ? AC4Session.PlayerAnimator.aimYawOffsetDeg : 0f,
                            grounded = AC4Session.PlayerMotor.isGrounded,
                            boostActive = AC4Session.PlayerMotor.boostActive,
                            overedBoost = AC4Session.PlayerMotor.isOveredBoosting,
                            qbSeq = AC4Session.PlayerMotor.qbTriggerSeq,
                            qbDir = AC4Session.PlayerMotor.qbDir,
                        };
                        if (nm.Server.Active) nm.Server.SendToAll(st, true, Channel.Unreliable);
                        else if (nm.Client.Active) nm.Client.Send(st);
                    }
                }
            }

            // Smoothly interpolate & animate remote players' NEXTs
            foreach (var r in _remotes.Values)
            {
                if (r?.handles?.root == null) continue;
                var tr = r.handles.root.transform;
                tr.position = Vector3.Lerp(tr.position, r.targetPos, Mathf.Clamp01(dt * 14f));
                float curYaw = tr.eulerAngles.y;
                float nextYaw = Mathf.LerpAngle(curYaw, r.targetYaw, Mathf.Clamp01(dt * 14f));
                tr.rotation = Quaternion.Euler(0f, nextYaw, 0f);

                if (r.anim != null)
                {
                    r.anim.aimPitchDeg = r.aimPitch;
                    r.anim.aimYawOffsetDeg = r.aimYaw;
                    Vector3 lv = tr.InverseTransformDirection(r.vel);
                    float spdRatio = new Vector2(r.vel.x, r.vel.z).magnitude / 60f;
                    r.anim.UpdateMovementAndParts(lv, spdRatio, r.grounded, false, r.qbDir, r.overedBoost, false, lv.normalized, dt, 0f, false, r.qbSeq, r.boostActive);
                }
                AC4SfxBank.SetLoop(
                    r.handles.root, "net_boost", "se_booster", 10,
                    r.boostActive && !r.overedBoost && r.vel.sqrMagnitude > 16f,
                    targetVolume: 0.48f, pitch: 1.02f, fadeSpeed: 8f, is2D: false, minDist: 25f, maxDist: 650f);
                AC4SfxBank.SetLoop(
                    r.handles.root, "net_ob", "se_booster", 13,
                    r.overedBoost,
                    targetVolume: 0.72f, pitch: 1.06f, fadeSpeed: 8f, is2D: false, minDist: 25f, maxDist: 850f);
            }
        }

        private static void OnServerSpawn(INetworkPlayer sender, AC4NetSpawnMsg msg)
        {
            _serverKnownSpawns[msg.ownerNetId] = msg;
            NetworkManagerNuclearOption.i?.Server.SendToAll(msg, false, Channel.Reliable);
            // Send existing spawns back to sender if needed
            foreach (var kv in _serverKnownSpawns)
            {
                if (kv.Key != msg.ownerNetId)
                    sender.Send(kv.Value);
            }
        }

        private static void OnServerState(INetworkPlayer sender, AC4NetStateMsg msg)
        {
            NetworkManagerNuclearOption.i?.Server.SendToAll(msg, false, Channel.Unreliable);
        }

        private static void OnServerDespawn(INetworkPlayer sender, AC4NetDespawnMsg msg)
        {
            _serverKnownSpawns.Remove(msg.ownerNetId);
            NetworkManagerNuclearOption.i?.Server.SendToAll(msg, false, Channel.Reliable);
        }

        private static void OnClientSpawn(INetworkPlayer _, AC4NetSpawnMsg msg)
        {
            if (msg.ownerNetId == 0 || msg.ownerNetId == LocalPlayerNetId) return;
            if (_remotes.TryGetValue(msg.ownerNetId, out var old) && old?.handles?.root != null)
                UnityEngine.Object.Destroy(old.handles.root);

            var lo = new AC4Loadout
            {
                name = msg.name,
                headId = msg.headId,
                coreId = msg.coreId,
                armsId = msg.armsId,
                legsId = msg.legsId,
                boosterId = msg.boosterId,
                armUnitRId = msg.armUnitRId,
                armUnitLId = msg.armUnitLId,
                backUnitRId = msg.backUnitRId,
                backUnitLId = msg.backUnitLId,
                shoulderId = msg.shoulderId,
                colors = new AC4ColorConfig
                {
                    baseHex = msg.baseHex,
                    aidHex = msg.aidHex,
                    supportHex = msg.supportHex,
                    optionalHex = msg.optionalHex,
                    jointHex = msg.jointHex,
                    eyeHex = msg.eyeHex
                }
            };

            var h = AC4Assembler.Assemble(lo, withColliders: true);
            h.root.name = $"AC4_REMOTE_{msg.ownerNetId}_{msg.name}";
            h.root.transform.position = msg.pos;
            h.root.transform.rotation = Quaternion.Euler(0f, msg.yaw, 0f);
            var anim = h.root.AddComponent<AC4Animator>();
            anim.Init(h);

            _remotes[msg.ownerNetId] = new RemoteNextEntry
            {
                meta = msg,
                handles = h,
                anim = anim,
                targetPos = msg.pos,
                targetYaw = msg.yaw
            };
        }

        private static void OnClientState(INetworkPlayer _, AC4NetStateMsg msg)
        {
            if (msg.ownerNetId == 0 || msg.ownerNetId == LocalPlayerNetId) return;
            if (_remotes.TryGetValue(msg.ownerNetId, out var r))
            {
                r.targetPos = msg.pos;
                r.vel = msg.vel;
                r.targetYaw = msg.yaw;
                r.aimPitch = msg.aimPitch;
                r.aimYaw = msg.aimYaw;
                r.grounded = msg.grounded;
                r.boostActive = msg.boostActive;
                r.overedBoost = msg.overedBoost;
                r.qbSeq = msg.qbSeq;
                r.qbDir = msg.qbDir;
            }
        }

        private static void OnClientDespawn(INetworkPlayer _, AC4NetDespawnMsg msg)
        {
            if (_remotes.TryGetValue(msg.ownerNetId, out var r))
            {
                if (r?.handles?.root != null)
                    UnityEngine.Object.Destroy(r.handles.root);
                _remotes.Remove(msg.ownerNetId);
            }
        }
    }
}
