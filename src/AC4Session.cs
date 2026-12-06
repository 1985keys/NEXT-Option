using System;
using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4Session
    {
        public static AC4AssemblyHandles PlayerHandles { get; private set; }
        public static GameObject PlayerNext => PlayerHandles?.root;
        public static AC4NextUnit PlayerUnit { get; private set; }
        public static PersistentID PlayerUnitId => PlayerUnit != null ? PlayerUnit.persistentID : PersistentID.None;
        public static AC4Motor PlayerMotor { get; private set; }
        public static AC4Animator PlayerAnimator { get; private set; }
        public static AC4Resources PlayerResources { get; private set; }
        public static AC4FCS PlayerFCS { get; private set; }
        public static AC4Weapons PlayerWeapons { get; private set; }
        public static AC4Specs PlayerSpecs { get; private set; }

        public static bool IsPiloting { get; private set; }
        private static FactionHQ _cachedHq;
        private static Faction _cachedFaction;
        private static NuclearOption.Networking.Player _cachedLocalPlayer;
        private static Aircraft _cachedLocalAircraft;
        private static readonly HashSet<PersistentID> _cachedAlliedIds = new HashSet<PersistentID>();
        private static float _allyCacheTime = -99f;

        public static void InvalidateAllyCache()
        {
            _allyCacheTime = -99f;
            _cachedAlliedIds.Clear();
        }

        public static void RefreshAllyCacheIfStale()
        {
            float now = Time.unscaledTime;
            if (now - _allyCacheTime < 0.35f) return;
            _allyCacheTime = now;

            _cachedHq = null;
            _cachedFaction = null;
            _cachedLocalPlayer = null;
            _cachedLocalAircraft = null;

            if (GameManager.GetLocalPlayer<NuclearOption.Networking.Player>(out var lp))
                _cachedLocalPlayer = lp;
            if (GameManager.GetLocalAircraft(out var lac))
                _cachedLocalAircraft = lac;

            if (GameManager.GetLocalHQ(out var hq) && hq != null)
                _cachedHq = hq;
            else if (_cachedLocalPlayer != null && _cachedLocalPlayer.HQ != null)
                _cachedHq = _cachedLocalPlayer.HQ;
            else if (_cachedLocalAircraft != null)
                _cachedHq = _cachedLocalAircraft.NetworkHQ ?? _cachedLocalAircraft.MapHQ ?? _cachedLocalAircraft.Editor_HQ;
            else if (_prevAircraft != null)
                _cachedHq = _prevAircraft.NetworkHQ ?? _prevAircraft.MapHQ ?? _prevAircraft.Editor_HQ;
            else if (PlayerUnit != null)
                _cachedHq = PlayerUnit.RecordedHQ;

            if (GameManager.GetLocalFaction(out var lf) && lf != null)
                _cachedFaction = lf;
            else if (_cachedHq != null)
                _cachedFaction = _cachedHq.faction;

            _cachedAlliedIds.Clear();
            if (_cachedHq != null && _cachedHq.factionUnits != null)
            {
                var fu = _cachedHq.factionUnits;
                for (int i = 0; i < fu.Count; i++)
                    _cachedAlliedIds.Add(fu[i]);
            }
        }

        public static FactionHQ PlayerFaction
        {
            get
            {
                if (Time.unscaledTime - _allyCacheTime >= 0.35f)
                    RefreshAllyCacheIfStale();
                return _cachedHq;
            }
        }

        public static bool IsSelfOrAlly(Unit u)
        {
            if (u == null) return true;
            if (u == PlayerUnit || (PlayerNext != null && (u.gameObject == PlayerNext || u.transform.IsChildOf(PlayerNext.transform))))
                return true;
            if (PlayerUnitId.IsValid && u.persistentID == PlayerUnitId)
                return true;
            if (u is AC4NextUnit nextU && nextU.IsLocalPlayerOwned)
                return true;
            if ((_cachedLocalAircraft != null && u == _cachedLocalAircraft) || (_prevAircraft != null && u == _prevAircraft))
                return true;
            if (u is Aircraft && GameManager.IsLocalAircraft(u))
                return true;

            if (Time.unscaledTime - _allyCacheTime >= 0.35f)
                RefreshAllyCacheIfStale();

            FactionHQ myHq = _cachedHq;
            Faction myFaction = _cachedFaction;

            if (myHq != null && u.persistentID.IsValid && _cachedAlliedIds.Contains(u.persistentID))
                return true;

            FactionHQ uHq = u.MapHQ ?? u.Editor_HQ;
            if (uHq == null)
            {
                try { uHq = u.NetworkHQ; } catch { }
            }
            if (uHq == null && u is AC4NextUnit ac4u) uHq = ac4u.RecordedHQ;

            if (myHq != null && uHq == myHq)
                return true;

            if (myFaction != null && uHq != null && uHq.faction == myFaction)
                return true;

            if (u.persistentID.IsValid && UnitRegistry.TryGetPersistentUnit(u.persistentID, out var pu))
            {
                if (myHq != null && pu.GetHQ() == myHq) return true;
                if (myFaction != null && pu.GetFaction() == myFaction) return true;
                if (_cachedLocalPlayer != null && pu.player == _cachedLocalPlayer)
                    return true;
            }

            return false;
        }

        private static Aircraft _prevAircraft;
        private static string _toastMsg;
        private static float _toastTimer;

        public static string CurrentToast => _toastTimer > 0f ? _toastMsg : null;

        public static void SetToast(string msg, float sec = 4.0f)
        {
            _toastMsg = msg;
            _toastTimer = sec;
        }

        public static void SyncFlightControlsAndCursor()
        {
            if (AC4GarageUI.IsOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                GameManager.flightControlsEnabled = false;
            }
            else if (IsPiloting)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                GameManager.flightControlsEnabled = false;
            }
            else
            {
                GameManager.flightControlsEnabled = true;
            }
        }

        public static void Tick()
        {
            if (_toastTimer > 0f) _toastTimer -= Time.unscaledDeltaTime;
            AC4SaveData.TickSaveFlush(Time.unscaledDeltaTime);

            try
            {
                if (Input.GetKeyDown(KeyCode.F8) || Input.GetKeyDown(KeyCode.Home))
                {
                    AC4GarageUI.Toggle();
                }
                if (Input.GetKeyDown(KeyCode.F9) || Input.GetKeyDown(KeyCode.Insert))
                {
                    ToggleDeployOrBoard();
                }

                if (PlayerNext != null && PlayerNext.activeInHierarchy && PlayerMotor != null)
                {
                    float dt = Time.deltaTime;
                    if (IsPiloting)
                    {
                        // Keep cursor locked during piloting unless Garage is open
                        if (!AC4GarageUI.IsOpen && Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
                        {
                            Cursor.lockState = CursorLockMode.Locked;
                            Cursor.visible = false;
                        }
                        else if (Input.GetKeyDown(KeyCode.Escape) && Cursor.lockState == CursorLockMode.Locked)
                        {
                            Cursor.lockState = CursorLockMode.None;
                            Cursor.visible = true;
                        }

                        PlayerFCS?.UpdateFCS(dt, AC4Camera.MainCam);
                        PlayerMotor.Step(dt, AC4Camera.YawDeg, AC4Camera.PitchDeg, true);
                        PlayerWeapons?.Step(dt, true);
                        AC4EnemyManager.TickEncounterRoll(dt);

                        // Rebuild/destroy cleanly if AP depleted in combat
                        if (PlayerResources != null && PlayerResources.currentAP <= 0f)
                        {
                            if (PlayerUnit != null)
                            {
                                try { PlayerUnit.ReportKilled(); } catch { }
                                PlayerUnit.MarkKilledOrRemoved();
                            }
                            AC4VfxBank.SpawnExplosion(PlayerNext.transform.position + Vector3.up * 6f, 3.2f, new Color(1f, 0.45f, 0.15f));
                            AC4SfxBank.PlayCue("se_bombs", 5, PlayerNext.transform.position, 1.0f);
                            SetToast("CRITICAL AP ZERO - NEXT DESTROYED");
                            DestroyAndDismount();
                        }
                    }
                    else
                    {
                        // Parked / dismounted NEXT stays alive in world: settles on ground & returns to idle pose
                        PlayerMotor.Step(dt, PlayerMotor.yawDeg, 0f, false);
                        PlayerWeapons?.Step(dt, false);
                    }
                }
                AC4Multiplayer.Tick(Time.deltaTime);
            }
            catch (Exception ex)
            {
                AC4Plugin.Log?.LogError($"AC4Session.Tick error: {ex}");
            }
        }

        public static void ToggleDeployOrBoard()
        {
            if (IsPiloting)
            {
                DismountOnly();
                return;
            }
            if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
            {
                SetToast("Enter any mission / Free Flight first, then press F9 (or Ins) to deploy NEXT!");
                return;
            }
            if (PlayerNext != null)
            {
                BoardExistingPlayerNext();
                return;
            }
            SpawnAndBoardPlayerNext();
        }

        public static void BoardExistingPlayerNext()
        {
            if (PlayerNext == null)
            {
                SpawnAndBoardPlayerNext();
                return;
            }
            if (GameManager.GetLocalAircraft(out var ac) && ac != null)
                _prevAircraft = ac;

            PlayerNext.SetActive(true);
            IsPiloting = true;
            float yaw = PlayerMotor != null ? PlayerMotor.yawDeg : PlayerNext.transform.eulerAngles.y;
            AC4Camera.Reset(yaw);
            SyncFlightControlsAndCursor();
            string nm = AC4SaveData.Current?.activeLoadout?.name ?? "NEXT";
            SetToast($"BOARDED {nm}");
            AC4SfxBank.Play2D("se_fe", 1, 0.7f);
        }

        public static void SpawnAndBoardPlayerNext()
        {
            Vector3 spawnPos = new Vector3(0f, Datum.LocalSeaY + 25f, 0f);
            float yaw = 0f;

            if (GameManager.GetLocalAircraft(out var ac) && ac != null)
            {
                _prevAircraft = ac;
                spawnPos = ac.transform.position + ac.transform.forward * 22f;
                yaw = ac.transform.eulerAngles.y;
            }
            else if (AC4Camera.MainCam != null)
            {
                spawnPos = AC4Camera.MainCam.transform.position + AC4Camera.MainCam.transform.forward * 28f;
                yaw = AC4Camera.MainCam.transform.eulerAngles.y;
            }

            if (Physics.Raycast(spawnPos + Vector3.up * 500f, Vector3.down, out RaycastHit hit, 3000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                spawnPos.y = Mathf.Max(Datum.LocalSeaY, hit.point.y);
            else
                spawnPos.y = Mathf.Max(Datum.LocalSeaY, spawnPos.y);

            RebuildPlayerNext(spawnPos, yaw, boardImmediately: true);
            AC4EnemyManager.TryRollSpawnEnemyAC();
        }

        public static void RebuildPlayerNext(Vector3? posOverride = null, float? yawOverride = null, bool boardImmediately = true)
        {
            Vector3 pos = posOverride ?? (PlayerNext != null ? PlayerNext.transform.position : Vector3.zero);
            float yaw = yawOverride ?? (PlayerNext != null ? PlayerNext.transform.eulerAngles.y : 0f);

            if (PlayerNext != null)
            {
                PlayerUnit?.MarkKilledOrRemoved();
                UnityEngine.Object.Destroy(PlayerNext);
                PlayerUnit = null;
            }

            var lo = AC4SaveData.Current.activeLoadout;
            PlayerSpecs = AC4Catalog.ComputeSpecs(lo);
            PlayerHandles = AC4Assembler.Assemble(lo, withColliders: true);
            var root = PlayerHandles.root;
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            root.AddComponent<NetworkIdentity>();
            PlayerUnit = root.AddComponent<AC4NextUnit>();

            PlayerAnimator = root.AddComponent<AC4Animator>();
            PlayerAnimator.Init(PlayerHandles);

            PlayerResources = root.AddComponent<AC4Resources>();
            PlayerResources.Init(PlayerSpecs, lo.colors.EyeColor);

            PlayerFCS = root.AddComponent<AC4FCS>();
            PlayerFCS.Init(PlayerSpecs);

            PlayerMotor = root.AddComponent<AC4Motor>();
            PlayerMotor.Init(PlayerHandles, PlayerAnimator, PlayerResources, PlayerSpecs);

            PlayerWeapons = root.AddComponent<AC4Weapons>();
            PlayerWeapons.Init(PlayerHandles, PlayerAnimator, PlayerResources, PlayerFCS, PlayerMotor, lo);

            GameManager.GetLocalPlayer<NuclearOption.Networking.Player>(out var localPlayer);
            FactionHQ hq = PlayerFaction ?? localPlayer?.HQ;
            string unitDisplayName = string.IsNullOrWhiteSpace(lo.name) ? "AC4 NEXT" : $"AC4 NEXT {lo.name}";
            PlayerUnit.InitNextUnit(unitDisplayName, hq, localPlayer, PlayerSpecs);

            var dmgReceiver = root.AddComponent<AC4DamageReceiver>();
            dmgReceiver.resources = PlayerResources;
            dmgReceiver.unit = PlayerUnit;
            PlayerUnit.RegisterDamageable(dmgReceiver);
            if (PlayerHandles?.hitboxes != null)
            {
                foreach (var hb in PlayerHandles.hitboxes)
                {
                    if (hb != null && hb.gameObject != root && hb.gameObject.GetComponent<AC4DamageReceiver>() == null)
                    {
                        var subRecv = hb.gameObject.AddComponent<AC4DamageReceiver>();
                        subRecv.resources = PlayerResources;
                        subRecv.unit = PlayerUnit;
                    }
                }
            }

            if (boardImmediately && !AC4SaveData.Current.unlockAllParts)
            {
                int sortieCost = Mathf.Clamp(Mathf.RoundToInt(PlayerSpecs.totalWeight * 0.15f), 1500, 6000);
                if (AC4SaveData.Current.credits >= sortieCost)
                {
                    AC4SaveData.Current.credits -= sortieCost;
                    AC4SaveData.MarkDirty();
                }
            }

            IsPiloting = boardImmediately;
            if (boardImmediately)
            {
                AC4Camera.Reset(yaw);
                SetToast($"DEPLOYED {lo.name}");
                AC4SfxBank.Play2D("se_fe", 1, 0.7f);
            }
            AC4Multiplayer.BroadcastLocalSpawn(lo, pos, yaw);
            SyncFlightControlsAndCursor();
            AC4Plugin.Log.LogInfo($"Deployed AC4 NEXT '{lo.name}' at {pos} (AP={PlayerSpecs.totalAP}, PA={PlayerSpecs.paMax:F0}, piloting={boardImmediately})");
        }

        public static void DismountOnly()
        {
            IsPiloting = false;
            if (PlayerMotor != null)
            {
                PlayerMotor.isOveredBoosting = false;
                PlayerMotor.isQuickBoosting = false;
                PlayerMotor.obChargeTimer = 0f;
            }
            Aircraft retAc = _prevAircraft;
            if (retAc == null && GameManager.GetLocalAircraft(out var localAc))
                retAc = localAc;
            if (retAc != null)
            {
                CameraStateManager.i?.SetFollowingUnit(retAc);
                if (CombatHUD.i != null) CombatHUD.i.SetAircraft(retAc);
            }
            SyncFlightControlsAndCursor();
            AC4SaveData.FlushNowIfDirty();
            SetToast("EXITED NEXT (PARKED). Press F9 / Ins to re-board.");
        }

        public static void DismountToPrevious() => DismountOnly();

        public static void DestroyAndDismount()
        {
            IsPiloting = false;
            AC4Multiplayer.BroadcastLocalDespawn();
            if (PlayerNext != null)
            {
                PlayerUnit?.MarkKilledOrRemoved();
                UnityEngine.Object.Destroy(PlayerNext);
                PlayerHandles = null;
                PlayerUnit = null;
                PlayerMotor = null;
                PlayerAnimator = null;
                PlayerResources = null;
                PlayerFCS = null;
                PlayerWeapons = null;
            }
            Aircraft retAc = _prevAircraft;
            if (retAc == null && GameManager.GetLocalAircraft(out var localAc))
                retAc = localAc;
            if (retAc != null)
            {
                CameraStateManager.i?.SetFollowingUnit(retAc);
                if (CombatHUD.i != null) CombatHUD.i.SetAircraft(retAc);
            }
            SyncFlightControlsAndCursor();
            SetToast("NEXT destroyed. Press F9 / Ins to redeploy.");
        }
    }

    public class AC4NextUnit : Unit
    {
        public FactionHQ RecordedHQ { get; private set; }
        public bool IsLocalPlayerOwned { get; private set; }

        private GridSquare _nextGridSquare;
        private float _gridTimer;
        private bool _cleanedUp;

        public override void Awake()
        {
            // Intentionally avoid base.Awake(): definition & NetworkIdentity state are initialized in InitNextUnit
        }

        public override void OnEnable()
        {
            // Intentionally avoid base.OnEnable(): preserve GameObject name & manual Mirage registration
        }

        private static UnitDefinition _cachedNextDef;

        private static UnitDefinition GetOrRegisterNextDefinition(string displayName, AC4Specs specs, UnitDefinition donor)
        {
            if (_cachedNextDef == null)
            {
                _cachedNextDef = ScriptableObject.CreateInstance<UnitDefinition>();
                _cachedNextDef.name = "AC4_NEXT_Definition";
                _cachedNextDef.hideFlags = HideFlags.DontUnloadUnusedAsset;
                _cachedNextDef.bogeyName = "UNIDENTIFIED NEXT";
                _cachedNextDef.code = "NEXT";
                _cachedNextDef.jsonKey = "AC4_NEXT";
                _cachedNextDef.width = 7f;
                _cachedNextDef.length = 6f;
                _cachedNextDef.height = 11f;
                _cachedNextDef.radarSize = 14f;
                _cachedNextDef.visibleRange = 24000f;
                _cachedNextDef.iconRange = 24000f;
                _cachedNextDef.mapIconSize = 1.25f;
                _cachedNextDef.captureStrength = 4.5f;
                _cachedNextDef.captureDefense = 2.5f;
                _cachedNextDef.value = 90f;
                _cachedNextDef.armorTier = 3f;
                _cachedNextDef.damageTolerance = 100f;
            }

            _cachedNextDef.unitName = displayName;
            _cachedNextDef.mass = specs != null ? specs.totalWeight : 20000f;

            if (donor != null)
            {
                _cachedNextDef.unitPrefab = donor.unitPrefab;
                _cachedNextDef.mapIcon = donor.mapIcon;
                _cachedNextDef.friendlyIcon = donor.friendlyIcon;
                _cachedNextDef.hostileIcon = donor.hostileIcon;
                _cachedNextDef.roleIdentity = donor.roleIdentity;
            }
            // High surface + air TypeIdentity ensures both anti-surface & anti-air AI target the AC!
            _cachedNextDef.typeIdentity = new TypeIdentity(1f, 0.85f, 0f, 0.35f, 0.35f);

            if (Encyclopedia.i != null)
            {
                if (Encyclopedia.i.IndexLookup != null)
                {
                    var netDef = (INetworkDefinition)_cachedNextDef;
                    int? curIdx = netDef.LookupIndex;
                    bool alreadyAtIdx = curIdx.HasValue
                        && curIdx.Value >= 0
                        && curIdx.Value < Encyclopedia.i.IndexLookup.Count
                        && ReferenceEquals(Encyclopedia.i.IndexLookup[curIdx.Value], _cachedNextDef);
                    if (!alreadyAtIdx)
                    {
                        int existing = Encyclopedia.i.IndexLookup.IndexOf(_cachedNextDef);
                        if (existing >= 0)
                        {
                            netDef.LookupIndex = existing;
                        }
                        else
                        {
                            int newIdx = Encyclopedia.i.IndexLookup.Count;
                            Encyclopedia.i.IndexLookup.Add(_cachedNextDef);
                            netDef.LookupIndex = newIdx;
                        }
                    }
                }
                if (Encyclopedia.Lookup != null)
                {
                    Encyclopedia.Lookup["AC4_NEXT"] = _cachedNextDef;
                    Encyclopedia.Lookup[_cachedNextDef.name] = _cachedNextDef;
                }
                if (Encyclopedia.i.otherUnits != null && !Encyclopedia.i.otherUnits.Contains(_cachedNextDef))
                    Encyclopedia.i.otherUnits.Add(_cachedNextDef);
            }

            return _cachedNextDef;
        }

        public void InitNextUnit(string displayName, FactionHQ hq, NuclearOption.Networking.Player localPlayer, AC4Specs specs, bool isPlayerOwned = true)
        {
            UnitDefinition donor = null;
            if (Encyclopedia.i != null && Encyclopedia.i.vehicles != null)
            {
                foreach (var v in Encyclopedia.i.vehicles)
                {
                    if (v != null && v.mapIcon != null)
                    {
                        donor = v;
                        if (v.captureStrength > 0f) break;
                    }
                }
            }

            var def = GetOrRegisterNextDefinition(displayName, specs, donor);

            definition = def;
            unitName = displayName;
            UniqueName = "";
            persistentID = UnitRegistry.GetNextIndex();
            if (isPlayerOwned && hq == null) hq = AC4Session.PlayerFaction;
            RecordedHQ = hq;
            MapHQ = hq;
            IsLocalPlayerOwned = isPlayerOwned;
            HQ = new NetworkBehaviorSyncvar(hq);
            var rbComp = GetComponent<Rigidbody>();
            if (rbComp != null)
            {
                typeof(Unit).GetField("<rb>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(this, rbComp);
            }
            disabled = false;
            unitState = UnitState.Active;
            RCS = def.radarSize;
            visibility = def.visibleRange;
            maxRadius = 6.0f;
            obstacleTop = 11f;
            networked = false;

            try { AddIRSource(new IRSource(transform, 3.5f, false)); } catch { }

            if (UnitRegistry.allUnits != null && persistentID.IsValid)
            {
                UnitRegistry.RegisterUnit(this, persistentID);
                if (UnitRegistry.TryGetPersistentUnit(persistentID, out var pu))
                {
                    pu.player = localPlayer;
                    pu.SetHQ(hq);
                    pu.unitName = displayName;
                }
                if (hq != null && NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active)
                {
                    hq.RegisterFactionUnit(this);
                }
            }

            UpdateGridPresence();
        }

        public void UpdateGridPresence()
        {
            if (_cleanedUp || disabled || unitState != UnitState.Active) return;

            if (RecordedHQ == null || NetworkHQ == null)
            {
                FactionHQ lateHq = RecordedHQ ?? AC4Session.PlayerFaction;
                if (lateHq == null && GameManager.GetLocalHQ(out var gHq)) lateHq = gHq;
                if (lateHq != null)
                {
                    RecordedHQ = lateHq;
                    HQ = new NetworkBehaviorSyncvar(lateHq);
                    GameManager.GetLocalPlayer<NuclearOption.Networking.Player>(out var latePlayer);
                    if (UnitRegistry.TryGetPersistentUnit(persistentID, out var pu))
                    {
                        pu.player = latePlayer;
                        pu.SetHQ(lateHq);
                    }
                    if (NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active)
                    {
                        lateHq.RegisterFactionUnit(this);
                    }
                }
            }

            if (NetworkSceneSingleton<LevelInfo>.i != null)
            {
                BattlefieldGrid.UpdateUnit(this, ref _nextGridSquare);
            }
        }

        private void Update()
        {
            if (_cleanedUp || disabled) return;
            _gridTimer -= Time.deltaTime;
            if (_gridTimer <= 0f)
            {
                _gridTimer = 0.25f;
                UpdateGridPresence();
            }
        }

        public void MarkKilledOrRemoved()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;
            try
            {
                _nextGridSquare?.units.Remove(this);
                _nextGridSquare = null;
                if (NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active && NetworkHQ != null)
                {
                    NetworkHQ.RemoveFactionUnit(this);
                }
                disabled = true;
                unitState = UnitState.Destroyed;
            }
            catch { }
        }

        protected override void OnDestroy()
        {
            MarkKilledOrRemoved();
            try { base.OnDestroy(); } catch { }
        }
    }

    public class AC4DamageReceiver : MonoBehaviour, IDamageable
    {
        public AC4Resources resources;
        public Unit unit;

        public void TakeDamage(float pierceDamage, float blastDamage, float amountAffected, float fireDamage, float impactDamage, PersistentID dealerID)
        {
            if (resources == null) return;
            // Scale incoming Nuclear Option HP damage (~20-350) into AC4 PA/AP scale (~700-12000)
            float rawNo = pierceDamage + blastDamage * amountAffected + fireDamage * 0.5f;
            float total = rawNo * 36f;
            float shred = (impactDamage + blastDamage * 0.7f) * 32f;
            if (unit != null && dealerID.IsValid && dealerID != unit.persistentID)
                unit.RecordDamage(dealerID, rawNo);
            resources.ApplyIncomingDamage(total, shred);
        }

        public void ApplyDamage(float pierceDamage, float blastDamage, float fireDamage, float impactDamage)
        {
            TakeDamage(pierceDamage, blastDamage, 1f, fireDamage, impactDamage, PersistentID.None);
        }

        public void TakeShockwave(Vector3 origin, float overpressure, float blastPower)
        {
            resources?.ApplyIncomingDamage(blastPower * 12f, overpressure * 28f);
        }

        public void Detach(Vector3 velocity, Vector3 angularVelocity) { }
        public ArmorProperties GetArmorProperties() => default;
        public Unit GetUnit() => unit;
        public float GetMass() => 18f;
        public Transform GetTransform() => transform;
    }
}
