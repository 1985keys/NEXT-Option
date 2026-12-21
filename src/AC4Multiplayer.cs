using System;
using System.Collections.Generic;
using Mirage;
using Mirage.Serialization;
using NuclearOption.Networking;
using UnityEngine;

namespace ArmoredCore4NO
{
    public enum AC4NetEventKind : byte
    {
        AssaultArmor = 1,
        Purge = 2,
        VobStart = 3,
        VobJettison = 4,
        WeaponFire = 5,
        Kill = 6
    }

    [NetworkMessage]
    public struct AC4NetRequestSyncMsg
    {
        public uint requesterNetId;
    }

    [NetworkMessage]
    public struct AC4NetSpawnMsg
    {
        public uint ownerNetId;
        public string name;
        public string factionName;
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
        public int hangerRId;
        public int hangerLId;
        public string baseHex;
        public string aidHex;
        public string supportHex;
        public string optionalHex;
        public string jointHex;
        public string eyeHex;
        public string emblemName;
        public float maxAP;
        public float maxPA;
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
        public float currentAP;
        public float currentPA;
        public bool grounded;
        public bool boostActive;
        public bool overedBoost;
        public bool vobActive;
        public int qbSeq;
        public int qbDir;
    }

    [NetworkMessage]
    public struct AC4NetDamageMsg
    {
        public uint targetOwnerNetId;
        public uint dealerPersistentId;
        public float rawDamage;
        public float paShred;
        public bool isNuclear;
    }

    [NetworkMessage]
    public struct AC4NetEventMsg
    {
        public uint ownerNetId;
        public byte kind;
        public Vector3 pos;
        public Vector3 dir;
        public string tag;
    }

    [NetworkMessage]
    public struct AC4NetDespawnMsg
    {
        public uint ownerNetId;
    }

    /// <summary>
    /// Full Mirage multiplayer sync for AC4 NEXTs:
    /// - Broadcasts AC4NetRequestSyncMsg on match join so non-AC jet/heli pilots immediately see all active ACs.
    /// - Spawns a full AC4NextUnit + FactionHQ + UnitRegistry + DynamicMap icon + AC4DamageReceiver for remote ACs,
    ///   so non-AC players AND AC players can track, radar-lock, missile, shoot, and damage each other.
    /// - Syncs Assault Armor, Weapon Purge, VOB ignition/jettison, Emblems, AP/PA, and Kills.
    /// Note: Clients still require the ArmoredCore4NO plugin installed to deserialize custom messages and render AC meshes.
    /// </summary>
    public static class AC4Multiplayer
    {
        private class RemoteNextEntry
        {
            public AC4NetSpawnMsg meta;
            public AC4AssemblyHandles handles;
            public AC4Animator anim;
            public AC4NextUnit unit;
            public AC4Resources resources;
            public Vector3 targetPos;
            public Vector3 vel;
            public float targetYaw;
            public float aimPitch;
            public float aimYaw;
            public bool grounded;
            public bool boostActive;
            public bool overedBoost;
            public bool vobActive;
            public int qbSeq;
            public int qbDir;
        }

        private static readonly Dictionary<uint, RemoteNextEntry> _remotes = new Dictionary<uint, RemoteNextEntry>();
        private static readonly Dictionary<uint, AC4NetSpawnMsg> _serverKnownSpawns = new Dictionary<uint, AC4NetSpawnMsg>();
        private static bool _handlersRegistered;
        private static bool _serializersRegistered;
        private static bool _syncRequested;
        private static float _stateSyncTimer;

        private static void EnsureSerializers()
        {
            if (_serializersRegistered) return;
            _serializersRegistered = true;

            Writer<AC4NetRequestSyncMsg>.Write = (w, m) => w.WriteUInt32(m.requesterNetId);
            Reader<AC4NetRequestSyncMsg>.Read = r => new AC4NetRequestSyncMsg { requesterNetId = r.ReadUInt32() };

            Writer<AC4NetSpawnMsg>.Write = (w, m) =>
            {
                w.WriteUInt32(m.ownerNetId);
                w.WriteString(m.name ?? "");
                w.WriteString(m.factionName ?? "");
                w.WriteInt32(m.headId); w.WriteInt32(m.coreId); w.WriteInt32(m.armsId); w.WriteInt32(m.legsId); w.WriteInt32(m.boosterId);
                w.WriteInt32(m.armUnitRId); w.WriteInt32(m.armUnitLId); w.WriteInt32(m.backUnitRId); w.WriteInt32(m.backUnitLId); w.WriteInt32(m.shoulderId);
                w.WriteInt32(m.hangerRId); w.WriteInt32(m.hangerLId);
                w.WriteString(m.baseHex ?? ""); w.WriteString(m.aidHex ?? ""); w.WriteString(m.supportHex ?? "");
                w.WriteString(m.optionalHex ?? ""); w.WriteString(m.jointHex ?? ""); w.WriteString(m.eyeHex ?? "");
                w.WriteString(m.emblemName ?? "");
                w.WriteSingle(m.maxAP); w.WriteSingle(m.maxPA);
                w.WriteVector3(m.pos); w.WriteSingle(m.yaw);
            };
            Reader<AC4NetSpawnMsg>.Read = r => new AC4NetSpawnMsg
            {
                ownerNetId = r.ReadUInt32(),
                name = r.ReadString(),
                factionName = r.ReadString(),
                headId = r.ReadInt32(), coreId = r.ReadInt32(), armsId = r.ReadInt32(), legsId = r.ReadInt32(), boosterId = r.ReadInt32(),
                armUnitRId = r.ReadInt32(), armUnitLId = r.ReadInt32(), backUnitRId = r.ReadInt32(), backUnitLId = r.ReadInt32(), shoulderId = r.ReadInt32(),
                hangerRId = r.ReadInt32(), hangerLId = r.ReadInt32(),
                baseHex = r.ReadString(), aidHex = r.ReadString(), supportHex = r.ReadString(),
                optionalHex = r.ReadString(), jointHex = r.ReadString(), eyeHex = r.ReadString(),
                emblemName = r.ReadString(),
                maxAP = r.ReadSingle(), maxPA = r.ReadSingle(),
                pos = r.ReadVector3(), yaw = r.ReadSingle()
            };

            Writer<AC4NetStateMsg>.Write = (w, m) =>
            {
                w.WriteUInt32(m.ownerNetId);
                w.WriteVector3(m.pos); w.WriteVector3(m.vel);
                w.WriteSingle(m.yaw); w.WriteSingle(m.aimPitch); w.WriteSingle(m.aimYaw);
                w.WriteSingle(m.currentAP); w.WriteSingle(m.currentPA);
                w.WriteBoolean(m.grounded); w.WriteBoolean(m.boostActive); w.WriteBoolean(m.overedBoost); w.WriteBoolean(m.vobActive);
                w.WriteInt32(m.qbSeq); w.WriteInt32(m.qbDir);
            };
            Reader<AC4NetStateMsg>.Read = r => new AC4NetStateMsg
            {
                ownerNetId = r.ReadUInt32(),
                pos = r.ReadVector3(), vel = r.ReadVector3(),
                yaw = r.ReadSingle(), aimPitch = r.ReadSingle(), aimYaw = r.ReadSingle(),
                currentAP = r.ReadSingle(), currentPA = r.ReadSingle(),
                grounded = r.ReadBoolean(), boostActive = r.ReadBoolean(), overedBoost = r.ReadBoolean(), vobActive = r.ReadBoolean(),
                qbSeq = r.ReadInt32(), qbDir = r.ReadInt32()
            };

            Writer<AC4NetDamageMsg>.Write = (w, m) =>
            {
                w.WriteUInt32(m.targetOwnerNetId);
                w.WriteUInt32(m.dealerPersistentId);
                w.WriteSingle(m.rawDamage); w.WriteSingle(m.paShred);
                w.WriteBoolean(m.isNuclear);
            };
            Reader<AC4NetDamageMsg>.Read = r => new AC4NetDamageMsg
            {
                targetOwnerNetId = r.ReadUInt32(),
                dealerPersistentId = r.ReadUInt32(),
                rawDamage = r.ReadSingle(), paShred = r.ReadSingle(),
                isNuclear = r.ReadBoolean()
            };

            Writer<AC4NetEventMsg>.Write = (w, m) =>
            {
                w.WriteUInt32(m.ownerNetId);
                w.WriteByte(m.kind);
                w.WriteVector3(m.pos); w.WriteVector3(m.dir);
                w.WriteString(m.tag ?? "");
            };
            Reader<AC4NetEventMsg>.Read = r => new AC4NetEventMsg
            {
                ownerNetId = r.ReadUInt32(),
                kind = r.ReadByte(),
                pos = r.ReadVector3(), dir = r.ReadVector3(),
                tag = r.ReadString()
            };

            Writer<AC4NetDespawnMsg>.Write = (w, m) => w.WriteUInt32(m.ownerNetId);
            Reader<AC4NetDespawnMsg>.Read = r => new AC4NetDespawnMsg { ownerNetId = r.ReadUInt32() };
        }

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
            EnsureSerializers();
            if (_handlersRegistered) return;
            var nm = NetworkManagerNuclearOption.i;
            if (nm == null || !nm.IsNetworkActive) return;

            if (nm.Server.Active && nm.Server.MessageHandler != null)
            {
                nm.Server.MessageHandler.RegisterHandler<AC4NetRequestSyncMsg>(OnServerRequestSync);
                nm.Server.MessageHandler.RegisterHandler<AC4NetSpawnMsg>(OnServerSpawn);
                nm.Server.MessageHandler.RegisterHandler<AC4NetStateMsg>(OnServerState);
                nm.Server.MessageHandler.RegisterHandler<AC4NetDamageMsg>(OnServerDamage);
                nm.Server.MessageHandler.RegisterHandler<AC4NetEventMsg>(OnServerEvent);
                nm.Server.MessageHandler.RegisterHandler<AC4NetDespawnMsg>(OnServerDespawn);
            }
            if (nm.Client.Active && nm.Client.MessageHandler != null)
            {
                nm.Client.MessageHandler.RegisterHandler<AC4NetSpawnMsg>(OnClientSpawn);
                nm.Client.MessageHandler.RegisterHandler<AC4NetStateMsg>(OnClientState);
                nm.Client.MessageHandler.RegisterHandler<AC4NetDamageMsg>(OnClientDamage);
                nm.Client.MessageHandler.RegisterHandler<AC4NetEventMsg>(OnClientEvent);
                nm.Client.MessageHandler.RegisterHandler<AC4NetDespawnMsg>(OnClientDespawn);
            }
            _handlersRegistered = true;
            _syncRequested = false;
        }

        public static void ResetOnDisconnect()
        {
            _handlersRegistered = false;
            _syncRequested = false;
            _serverKnownSpawns.Clear();
            foreach (var r in _remotes.Values)
            {
                if (r?.unit != null) r.unit.MarkKilledOrRemoved();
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

            string fName = AC4Session.PlayerFaction?.faction?.factionName ?? "";
            float maxAp = AC4Session.PlayerResources != null ? AC4Session.PlayerResources.maxAP : 30000f;
            float maxPa = AC4Session.PlayerResources != null ? AC4Session.PlayerResources.maxPA : 6000f;

            var msg = new AC4NetSpawnMsg
            {
                ownerNetId = myId,
                name = lo.name ?? "NEXT",
                factionName = fName,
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
                hangerRId = lo.hangerRId,
                hangerLId = lo.hangerLId,
                baseHex = lo.colors.baseHex,
                aidHex = lo.colors.aidHex,
                supportHex = lo.colors.supportHex,
                optionalHex = lo.colors.optionalHex,
                jointHex = lo.colors.jointHex,
                eyeHex = lo.colors.eyeHex,
                emblemName = lo.emblemName ?? "",
                maxAP = maxAp,
                maxPA = maxPa,
                pos = pos,
                yaw = yaw,
            };

            if (nm.Server.Active)
            {
                _serverKnownSpawns[myId] = msg;
                nm.Server.SendToAll(msg, true, false, Channel.Reliable);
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
            EnsureHandlers();
            uint myId = LocalPlayerNetId;
            if (myId == 0) return;

            var msg = new AC4NetDespawnMsg { ownerNetId = myId };
            if (nm.Server.Active)
            {
                _serverKnownSpawns.Remove(myId);
                nm.Server.SendToAll(msg, true, false, Channel.Reliable);
            }
            else if (nm.Client.Active)
            {
                nm.Client.Send(msg);
            }
        }

        public static void SendDamageToRemoteOwner(uint targetOwnerNetId, PersistentID dealerId, float rawDmg, float paShred, bool isNuclear)
        {
            var nm = NetworkManagerNuclearOption.i;
            if (nm == null || !nm.IsNetworkActive || targetOwnerNetId == 0) return;
            EnsureHandlers();
            var msg = new AC4NetDamageMsg
            {
                targetOwnerNetId = targetOwnerNetId,
                dealerPersistentId = dealerId.Id,
                rawDamage = rawDmg,
                paShred = paShred,
                isNuclear = isNuclear
            };
            if (nm.Server.Active)
                nm.Server.SendToAll(msg, true, false, Channel.Reliable);
            else if (nm.Client.Active)
                nm.Client.Send(msg);
        }

        public static void BroadcastEvent(AC4NetEventKind kind, Vector3 pos, Vector3 dir, string tag = "")
        {
            if (!IsMultiplayerActive) return;
            var nm = NetworkManagerNuclearOption.i;
            if (nm == null || !nm.IsNetworkActive) return;
            EnsureHandlers();
            uint myId = LocalPlayerNetId;
            if (myId == 0) return;
            var msg = new AC4NetEventMsg
            {
                ownerNetId = myId,
                kind = (byte)kind,
                pos = pos,
                dir = dir,
                tag = tag ?? ""
            };
            if (nm.Server.Active)
                nm.Server.SendToAll(msg, true, false, Channel.Reliable);
            else if (nm.Client.Active)
                nm.Client.Send(msg);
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

            // Crucial fix: Even non-AC players (flying jets/helis) request all currently spawned player ACs!
            if (!_syncRequested && nm.Client.Active && !nm.Server.Active && GameManager.gameState != GameState.Menu)
            {
                uint myId = LocalPlayerNetId;
                if (myId != 0)
                {
                    _syncRequested = true;
                    nm.Client.Send(new AC4NetRequestSyncMsg { requesterNetId = myId });
                }
            }

            // Send local player NEXT state at ~18Hz (only when another peer is connected)
            if (IsMultiplayerActive && AC4Session.PlayerNext != null && AC4Session.PlayerMotor != null)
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
                            currentAP = AC4Session.PlayerResources != null ? AC4Session.PlayerResources.currentAP : 0f,
                            currentPA = AC4Session.PlayerResources != null ? AC4Session.PlayerResources.currentPA : 0f,
                            grounded = AC4Session.PlayerMotor.isGrounded,
                            boostActive = AC4Session.PlayerMotor.boostActive,
                            overedBoost = AC4Session.PlayerMotor.isOveredBoosting,
                            vobActive = AC4Session.PlayerMotor.isVobActive,
                            qbSeq = AC4Session.PlayerMotor.qbTriggerSeq,
                            qbDir = AC4Session.PlayerMotor.qbDir,
                        };
                        if (nm.Server.Active) nm.Server.SendToAll(st, true, false, Channel.Unreliable);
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

                if (r.unit != null)
                    r.unit.SetVelocityAndAlt(r.vel, r.targetPos.y - Datum.LocalSeaY);

                if (r.anim != null)
                {
                    r.anim.aimPitchDeg = r.aimPitch;
                    r.anim.aimYawOffsetDeg = r.aimYaw;
                    Vector3 lv = tr.InverseTransformDirection(r.vel);
                    float spdRatio = new Vector2(r.vel.x, r.vel.z).magnitude / 60f;
                    r.anim.UpdateMovementAndParts(lv, spdRatio, r.grounded, false, r.qbDir, r.overedBoost || r.vobActive, false, lv.normalized, dt, 0f, false, r.qbSeq, r.boostActive);
                }
                AC4SfxBank.SetLoop(
                    r.handles.root, "net_boost", "se_booster", 10,
                    r.boostActive && !r.overedBoost && !r.vobActive && r.vel.sqrMagnitude > 16f,
                    targetVolume: 0.48f, pitch: 1.02f, fadeSpeed: 8f, is2D: false, minDist: 25f, maxDist: 650f);
                AC4SfxBank.SetLoop(
                    r.handles.root, "net_ob", "se_booster", 13,
                    r.overedBoost || r.vobActive,
                    targetVolume: 0.72f, pitch: r.vobActive ? 0.90f : 1.06f, fadeSpeed: 8f, is2D: false, minDist: 25f, maxDist: 950f);
            }
        }

        private static void OnServerRequestSync(INetworkPlayer sender, AC4NetRequestSyncMsg msg)
        {
            foreach (var kv in _serverKnownSpawns)
            {
                if (kv.Key != msg.requesterNetId)
                    sender.Send(kv.Value);
            }
        }

        private static void OnServerSpawn(INetworkPlayer sender, AC4NetSpawnMsg msg)
        {
            _serverKnownSpawns[msg.ownerNetId] = msg;
            NetworkManagerNuclearOption.i?.Server.SendToAll(msg, true, false, Channel.Reliable);
            foreach (var kv in _serverKnownSpawns)
            {
                if (kv.Key != msg.ownerNetId)
                    sender.Send(kv.Value);
            }
        }

        private static void OnServerState(INetworkPlayer sender, AC4NetStateMsg msg)
        {
            NetworkManagerNuclearOption.i?.Server.SendToAll(msg, true, false, Channel.Unreliable);
        }

        private static void OnServerDamage(INetworkPlayer sender, AC4NetDamageMsg msg)
        {
            NetworkManagerNuclearOption.i?.Server.SendToAll(msg, true, false, Channel.Reliable);
        }

        private static void OnServerEvent(INetworkPlayer sender, AC4NetEventMsg msg)
        {
            NetworkManagerNuclearOption.i?.Server.SendToAll(msg, true, false, Channel.Reliable);
        }

        private static void OnServerDespawn(INetworkPlayer sender, AC4NetDespawnMsg msg)
        {
            _serverKnownSpawns.Remove(msg.ownerNetId);
            NetworkManagerNuclearOption.i?.Server.SendToAll(msg, true, false, Channel.Reliable);
        }

        private static FactionHQ ResolveFactionHQ(string factionName)
        {
            if (!string.IsNullOrEmpty(factionName))
            {
                var all = FactionRegistry.GetAllHQs();
                if (all != null)
                {
                    foreach (var hq in all)
                    {
                        if (hq?.faction != null && string.Equals(hq.faction.factionName, factionName, StringComparison.OrdinalIgnoreCase))
                            return hq;
                    }
                }
            }
            return null;
        }

        private static void OnClientSpawn(INetworkPlayer _, AC4NetSpawnMsg msg)
        {
            if (msg.ownerNetId == 0 || msg.ownerNetId == LocalPlayerNetId) return;
            if (_remotes.TryGetValue(msg.ownerNetId, out var old))
            {
                if (old?.unit != null) old.unit.MarkKilledOrRemoved();
                if (old?.handles?.root != null) UnityEngine.Object.Destroy(old.handles.root);
                _remotes.Remove(msg.ownerNetId);
            }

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
                hangerRId = msg.hangerRId,
                hangerLId = msg.hangerLId,
                emblemName = msg.emblemName ?? "",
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

            var specs = AC4Catalog.ComputeSpecs(lo);
            var h = AC4Assembler.Assemble(lo, withColliders: true);
            h.root.name = $"AC4_REMOTE_{msg.ownerNetId}_{msg.name}";
            h.root.transform.position = msg.pos;
            h.root.transform.rotation = Quaternion.Euler(0f, msg.yaw, 0f);
            AC4EmblemManager.ApplyToAssembly(h, lo.emblemName);

            var rb = h.root.GetComponent<Rigidbody>() ?? h.root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            h.root.AddComponent<NetworkIdentity>();

            var anim = h.root.AddComponent<AC4Animator>();
            anim.Init(h);

            var res = h.root.AddComponent<AC4Resources>();
            res.Init(specs, lo.colors.EyeColor);
            if (msg.maxAP > 100f) { res.maxAP = msg.maxAP; res.currentAP = msg.maxAP; }
            if (msg.maxPA > 100f) { res.maxPA = msg.maxPA; res.currentPA = msg.maxPA; }

            // Crucial fix: register remote player AC as a real AC4NextUnit in UnitRegistry, FactionHQ, DynamicMap & IDamageable!
            FactionHQ hq = ResolveFactionHQ(msg.factionName);
            var unit = h.root.AddComponent<AC4NextUnit>();
            string dispName = string.IsNullOrWhiteSpace(msg.name) ? $"REMOTE NEXT #{msg.ownerNetId}" : $"NEXT {msg.name}";
            unit.InitNextUnit(dispName, hq, null, specs, isPlayerOwned: false);

            var armorProps = AC4NextUnit.BuildNextArmorProperties(specs);
            var recv = h.root.AddComponent<AC4DamageReceiver>();
            recv.resources = res;
            recv.unit = unit;
            recv.armorProps = AC4NextUnit.CloneArmorProperties(armorProps);
            recv.remoteOwnerNetId = msg.ownerNetId;
            unit.RegisterDamageable(recv);

            if (h.hitboxes != null)
            {
                foreach (var hb in h.hitboxes)
                {
                    if (hb != null && hb.gameObject != h.root && hb.gameObject.GetComponent<AC4DamageReceiver>() == null)
                    {
                        var sub = hb.gameObject.AddComponent<AC4DamageReceiver>();
                        sub.resources = res;
                        sub.unit = unit;
                        sub.armorProps = AC4NextUnit.CloneArmorProperties(armorProps);
                        sub.remoteOwnerNetId = msg.ownerNetId;
                    }
                }
            }

            _remotes[msg.ownerNetId] = new RemoteNextEntry
            {
                meta = msg,
                handles = h,
                anim = anim,
                unit = unit,
                resources = res,
                targetPos = msg.pos,
                targetYaw = msg.yaw
            };
            AC4Plugin.Log?.LogInfo($"Synced remote player NEXT '{dispName}' (owner={msg.ownerNetId}, faction={msg.factionName})");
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
                r.vobActive = msg.vobActive;
                r.qbSeq = msg.qbSeq;
                r.qbDir = msg.qbDir;
                if (r.resources != null)
                {
                    r.resources.currentAP = msg.currentAP;
                    r.resources.currentPA = msg.currentPA;
                }
            }
        }

        private static void OnClientDamage(INetworkPlayer _, AC4NetDamageMsg msg)
        {
            if (msg.targetOwnerNetId == LocalPlayerNetId && AC4Session.PlayerResources != null)
            {
                AC4Session.PlayerResources.ApplyNuclearOptionDamage(msg.rawDamage, msg.paShred, false, PersistentID.None, msg.isNuclear);
            }
        }

        private static void OnClientEvent(INetworkPlayer _, AC4NetEventMsg msg)
        {
            if (msg.ownerNetId == 0 || msg.ownerNetId == LocalPlayerNetId) return;
            AC4NetEventKind kind = (AC4NetEventKind)msg.kind;
            switch (kind)
            {
                case AC4NetEventKind.AssaultArmor:
                    AC4VfxBank.SpawnAssaultArmorBlast(msg.pos, new Color(0.25f, 1f, 0.72f), 115f);
                    AC4SfxBank.PlayCue("se_bombs", 5, msg.pos, 0.9f);
                    break;
                case AC4NetEventKind.VobStart:
                    AC4VfxBank.SpawnQuickBoostBurst(msg.pos, -msg.dir, new Color(0.45f, 0.92f, 1f), 2.4f);
                    break;
                case AC4NetEventKind.VobJettison:
                    AC4VfxBank.SpawnExplosion(msg.pos, 1.4f, new Color(1f, 0.65f, 0.25f), Vector3.up, false);
                    break;
                case AC4NetEventKind.Purge:
                    AC4VfxBank.SpawnPaHitSpark(msg.pos, new Color(1f, 0.78f, 0.35f), Vector3.up, false);
                    if (_remotes.TryGetValue(msg.ownerNetId, out var r) && r?.handles != null && !string.IsNullOrEmpty(msg.tag))
                    {
                        if (r.handles.parts.TryGetValue(msg.tag, out var inst) && inst?.rootTransform != null)
                        {
                            r.handles.parts.Remove(msg.tag);
                            var debris = inst.rootTransform.gameObject;
                            debris.transform.SetParent(null, true);
                            var td = debris.AddComponent<AC4DebrisProp>();
                            td.velocity = r.vel * 0.4f + Vector3.up * 12f;
                            td.angularVel = new Vector3(80f, 110f, 55f);
                            td.life = 12f;
                        }
                    }
                    break;
            }
        }

        private static void OnClientDespawn(INetworkPlayer _, AC4NetDespawnMsg msg)
        {
            if (_remotes.TryGetValue(msg.ownerNetId, out var r))
            {
                if (r?.unit != null) r.unit.MarkKilledOrRemoved();
                if (r?.handles?.root != null)
                    UnityEngine.Object.Destroy(r.handles.root);
                _remotes.Remove(msg.ownerNetId);
            }
        }
    }
}
