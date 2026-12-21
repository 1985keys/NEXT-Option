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
            if (u is AC4ArmsFortUnit afCheck && afCheck.IsNeutralEvil)
                return false;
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
            if (uHq == null && u is AC4ArmsFortUnit afAllyU) uHq = afAllyU.RecordedHQ;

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

        public static bool IsTargetableHostile(Unit u, FactionHQ attackerHq = null, bool attackerIsNeutralEvil = false)
        {
            if (u == null || !u.gameObject.activeInHierarchy || u.disabled || u.Networkdisabled || u.unitState == Unit.UnitState.Destroyed)
                return false;
            if (u is PilotDismounted || u is Missile)
                return false;
            if (u is AC4NextUnit nextU && nextU.IsNeutralEvil)
                return !attackerIsNeutralEvil;
            if (u is AC4ArmsFortUnit afHostile && afHostile.IsNeutralEvil)
                return !attackerIsNeutralEvil;

            FactionHQ uHq = u.MapHQ ?? u.Editor_HQ;
            if (uHq == null) { try { uHq = u.NetworkHQ; } catch { } }
            if (uHq == null && u is AC4NextUnit ac4u) uHq = ac4u.RecordedHQ;
            if (uHq == null && u is AC4GruntUnit gruntU) uHq = gruntU.RecordedHQ;
            if (uHq == null && u is AC4ArmsFortUnit afHostileHq) uHq = afHostileHq.RecordedHQ;
            if (uHq == null)
                return false;

            if (attackerIsNeutralEvil)
                return true;
            if (attackerHq == null)
                return !IsSelfOrAlly(u);
            return uHq != attackerHq && (attackerHq.faction == null || uHq.faction != attackerHq.faction);
        }

        private static Aircraft _prevAircraft;
        private static string _toastMsg;
        private static float _toastTimer;
        private static bool _wasGamePaused;
        private static bool _autoDeboardedForPause;
        private static int _lastLevelInstanceId = int.MinValue;
        private static bool _wasInMenuState = true;

        public static string CurrentToast => _toastTimer > 0f ? _toastMsg : null;

        public static bool IsGamePausedNow()
        {
            return (GameManager.gameState == GameState.SinglePlayer || GameManager.gameState == GameState.Multiplayer)
                && (GameplayUI.GameIsPaused || Time.timeScale <= 0.001f);
        }

        public static void SetToast(string msg, float sec = 4.0f)
        {
            _toastMsg = msg;
            _toastTimer = sec;
        }

        public static void SyncFlightControlsAndCursor()
        {
            if (AC4GarageUI.IsOpen || AC4ArmsFortManager.CheatMenuOpen)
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
            AC4VoiceManager.Tick(Time.unscaledDeltaTime);
            AC4ArmsFortManager.Tick(Time.unscaledDeltaTime);
            AC4SaveData.TickSaveFlush(Time.unscaledDeltaTime);

            bool inMenu = GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized;
            int levelId = NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.GetInstanceID() : 0;
            if ((inMenu && !_wasInMenuState) || (!inMenu && levelId != 0 && levelId != _lastLevelInstanceId))
            {
                AC4ArmsFortManager.OnMissionReset();
                if (inMenu) AC4ArmsFortManager.CheatMenuOpen = false;
            }
            _wasInMenuState = inMenu;
            if (levelId != 0) _lastLevelInstanceId = levelId;

            try
            {
                bool isPaused = IsGamePausedNow();
                if (isPaused && !_wasGamePaused)
                {
                    _wasGamePaused = true;
                    if (!AC4GarageUI.IsOpen && PlayerNext != null && PlayerNext.activeInHierarchy)
                    {
                        if (IsPiloting)
                        {
                            _autoDeboardedForPause = true;
                            EnterPausedFreeCam(silent: true);
                        }
                    }
                }
                else if (!isPaused && _wasGamePaused)
                {
                    _wasGamePaused = false;
                    if (_autoDeboardedForPause)
                    {
                        _autoDeboardedForPause = false;
                        if (!AC4GarageUI.IsOpen && PlayerNext != null && PlayerNext.activeInHierarchy)
                        {
                            IsPiloting = true;
                            if (SceneSingleton<DynamicMap>.i != null && (SceneSingleton<CombatHUD>.i == null || SceneSingleton<CombatHUD>.i.aircraft == null))
                                SceneSingleton<DynamicMap>.i.Minimize();
                            SyncFlightControlsAndCursor();
                            AC4Camera.UpdateCamera();
                        }
                    }
                }

                bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (shiftHeld && (Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7)))
                {
                    AC4GarageUI.Toggle();
                }
                if (shiftHeld && (Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8)))
                {
                    if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
                        SetToast("NEXT READY! Start a mission to deploy with Shift+8.", 3.5f);
                    else
                        ToggleDeployOrBoard();
                }
                if (shiftHeld && (Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Keypad9)))
                {
                    AC4ArmsFortManager.CheatMenuOpen = !AC4ArmsFortManager.CheatMenuOpen;
                    SyncFlightControlsAndCursor();
                }

                if (!isPaused && PlayerNext != null && PlayerNext.activeInHierarchy && PlayerMotor != null)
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

                        // Step movement & camera BEFORE FCS & weapons so aim, muzzle bones, and reticle are 100% synced at Mach 2
                        PlayerMotor.Step(dt, AC4Camera.YawDeg, AC4Camera.PitchDeg, true);
                        Physics.SyncTransforms();
                        AC4Camera.UpdateCamera();
                        PlayerFCS?.UpdateFCS(dt, AC4Camera.MainCam);
                        PlayerWeapons?.Step(dt, true);
                        AC4EnemyManager.TickEncounterRoll(dt);
                        AC4GruntManager.TickGruntRoll(dt);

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
                            AC4ArmsFortManager.NotifyPlayerDeathOrEject();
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
                AC4MusicManager.Tick(Time.unscaledDeltaTime);
                AC4KojimaZone.TickPlayerFlag();
            }
            catch (Exception ex)
            {
                AC4Plugin.Log?.LogError($"AC4Session.Tick error: {ex}");
            }
        }

        public static void ToggleDeployOrBoard()
        {
            if (IsGamePausedNow())
            {
                if (PlayerNext != null)
                {
                    if (IsPiloting)
                        _autoDeboardedForPause = true;
                    EnterPausedFreeCam(silent: true);
                }
                return;
            }
            if (IsPiloting)
            {
                _autoDeboardedForPause = false;
                DismountOnly();
                return;
            }
            if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
            {
                SetToast("Enter any mission / Free Flight first, then press Shift+8 to deploy NEXT!");
                return;
            }
            if (AC4GarageUI.IsOpen)
            {
                AC4GarageUI.CloseWithoutRebuild();
            }
            if (PlayerNext != null)
            {
                _autoDeboardedForPause = false;
                BoardExistingPlayerNext();
                return;
            }
            _autoDeboardedForPause = false;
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
            AC4VoiceManager.Play("combat_start", 12f, highPriority: true);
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
            AC4EmblemManager.ApplyToAssembly(PlayerHandles, lo.emblemName);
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
            PlayerWeapons.Init(PlayerHandles, PlayerAnimator, PlayerResources, PlayerFCS, PlayerMotor, lo, PlayerSpecs);

            GameManager.GetLocalPlayer<NuclearOption.Networking.Player>(out var localPlayer);
            FactionHQ hq = PlayerFaction ?? localPlayer?.HQ;
            string unitDisplayName = string.IsNullOrWhiteSpace(lo.name) ? "AC4 NEXT" : $"AC4 NEXT {lo.name}";
            PlayerUnit.InitNextUnit(unitDisplayName, hq, localPlayer, PlayerSpecs);

            var armorProps = AC4NextUnit.BuildNextArmorProperties(PlayerSpecs);
            var dmgReceiver = root.AddComponent<AC4DamageReceiver>();
            dmgReceiver.resources = PlayerResources;
            dmgReceiver.unit = PlayerUnit;
            dmgReceiver.armorProps = AC4NextUnit.CloneArmorProperties(armorProps);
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
                        subRecv.armorProps = AC4NextUnit.CloneArmorProperties(armorProps);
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
                if (AC4SaveData.Current?.vobOnDeploy ?? false)
                    PlayerMotor?.ActivateVob(6.5f);
            }
            AC4Multiplayer.BroadcastLocalSpawn(lo, pos, yaw);
            SyncFlightControlsAndCursor();
            if (boardImmediately)
                AC4VoiceManager.Play("combat_start", 12f, highPriority: true);
            AC4Plugin.Log.LogInfo($"Deployed AC4 NEXT '{lo.name}' at {pos} (AP={PlayerSpecs.totalAP}, PA={PlayerSpecs.paMax:F0}, piloting={boardImmediately})");
        }

        public static void EnterPausedFreeCam(bool silent = true)
        {
            IsPiloting = false;
            PlayerNext?.GetComponent<AC4LoopAudioHost>()?.StopAll();

            if (PlayerNext != null)
            {
                PlayerNext.SetActive(true);
                var cam = CameraStateManager.i;
                if (cam != null && cam.freeState != null && (cam.currentState != cam.freeState || cam.followingUnit != null))
                {
                    Vector3 aimTarget = PlayerNext.transform.position + Vector3.up * 5.2f;
                    Vector3 camPos = cam.mainCamera != null ? cam.mainCamera.transform.position : cam.transform.position;
                    float dist = Vector3.Distance(camPos, aimTarget);
                    Quaternion camRot;
                    if (dist < 2.5f || dist > 55f)
                    {
                        Vector3 fallbackPos = aimTarget - PlayerNext.transform.forward * 18f + Vector3.up * 3.5f;
                        camRot = Quaternion.LookRotation((aimTarget - fallbackPos).normalized, Vector3.up);
                        dist = 18.5f;
                    }
                    else
                    {
                        camRot = Quaternion.LookRotation((aimTarget - camPos).normalized, Vector3.up);
                    }
                    cam.FocusPosition(aimTarget, camRot, dist);
                }
            }

            if (Cursor.lockState == CursorLockMode.Locked && (SceneSingleton<GameplayUI>.i == null || SceneSingleton<GameplayUI>.i.menuCanvas == null || SceneSingleton<GameplayUI>.i.menuCanvas.enabled))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            SyncFlightControlsAndCursor();
            AC4SaveData.FlushNowIfDirty();
            if (!silent)
                SetToast("EXITED NEXT (FREE CAM). Press Shift+8 or Resume to continue.");
        }

        public static void DismountOnly()
        {
            if (IsGamePausedNow())
            {
                EnterPausedFreeCam(silent: true);
                return;
            }

            IsPiloting = false;
            _autoDeboardedForPause = false;
            if (PlayerMotor != null)
            {
                PlayerMotor.isOveredBoosting = false;
                PlayerMotor.isQuickBoosting = false;
                PlayerMotor.obChargeTimer = 0f;
            }
            PlayerNext?.GetComponent<AC4LoopAudioHost>()?.StopAll();

            Aircraft retAc = _prevAircraft;
            if (retAc == null && GameManager.GetLocalAircraft(out var localAc))
                retAc = localAc;
            if (retAc != null && !retAc.disabled)
            {
                CameraStateManager.i?.SetFollowingUnit(retAc);
                if (CombatHUD.i != null) CombatHUD.i.SetAircraft(retAc);
            }
            else if (PlayerNext != null && CameraStateManager.i != null)
            {
                Vector3 aimTarget = PlayerNext.transform.position + Vector3.up * 5.2f;
                Vector3 fallbackPos = aimTarget - PlayerNext.transform.forward * 18f + Vector3.up * 3.5f;
                CameraStateManager.i.FocusPosition(aimTarget, Quaternion.LookRotation((aimTarget - fallbackPos).normalized, Vector3.up), 18.5f);
            }
            SyncFlightControlsAndCursor();
            AC4SaveData.FlushNowIfDirty();
            SetToast("EXITED NEXT (PARKED). Press Shift+8 to re-board.");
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
            SetToast("NEXT destroyed. Press Shift+8 to redeploy.");
        }
    }

    public class AC4NextUnit : Unit, IRadarReturn
    {
        public static readonly List<AC4NextUnit> ActiveNextUnits = new List<AC4NextUnit>(8);

        public FactionHQ RecordedHQ { get; private set; }
        public bool IsLocalPlayerOwned { get; private set; }
        public bool IsNeutralEvil { get; set; }
        public Vector3 CurrentVelocity { get; private set; }

        public static ArmorProperties BuildNextArmorProperties(AC4Specs specs)
        {
            float shellDef = specs != null ? specs.shellDef : 3200f;
            float energyDef = specs != null ? specs.energyDef : 3000f;
            return new ArmorProperties
            {
                pierceArmor = Mathf.Clamp(shellDef * 0.036f, 110f, 240f),
                blastArmor = Mathf.Clamp(shellDef * 0.34f, 1050f, 1850f),
                fireArmor = Mathf.Clamp(energyDef * 0.024f, 65f, 145f),
                pierceTolerance = Mathf.Clamp(shellDef * 0.0045f, 12f, 26f),
                blastTolerance = Mathf.Clamp(shellDef * 0.14f, 380f, 820f),
                fireTolerance = Mathf.Clamp(energyDef * 0.0048f, 10f, 24f)
            };
        }

        public static ArmorProperties CloneArmorProperties(ArmorProperties src)
        {
            if (src == null) return BuildNextArmorProperties(null);
            return new ArmorProperties
            {
                pierceArmor = src.pierceArmor,
                blastArmor = src.blastArmor,
                fireArmor = src.fireArmor,
                pierceTolerance = src.pierceTolerance,
                blastTolerance = src.blastTolerance,
                fireTolerance = src.fireTolerance
            };
        }

        private GridSquare _nextGridSquare;
        private float _gridTimer;
        private float _hqSpotTimer;
        private float _ecmActiveTimer;
        private float _flareIrTimer;
        private float _lastMissileWarnTime = -99f;
        private float _rwrToastCooldown;
        private IRSource _flareIrSource;
        private Transform _flareTransform;
        private bool _cleanedUp;

        public bool HasActiveFlares => _flareIrTimer > 0f;
        public bool HasIncomingMissileAlert => (Time.unscaledTime - _lastMissileWarnTime) < 0.75f;
        public Vector3 ActiveFlareWorldPos => _flareTransform != null ? _flareTransform.position : (transform.position + transform.right * 28f);

        public void NotifyIncomingMissile(Vector3 missilePos)
        {
            _lastMissileWarnTime = Time.unscaledTime;
            if (IsLocalPlayerOwned)
                AC4VoiceManager.Play("missile_alert", 18f);
        }

        public void SetVelocityAndAlt(Vector3 vel, float altAboveGround)
        {
            CurrentVelocity = vel;
            speed = vel.magnitude;
            // Keep radarAlt high enough (torso + thruster height >= 18m) so surface clutter never divides by 0
            // and enemy A2A seekers/fighters never skip the NEXT due to minAltitude cutoff.
            radarAlt = Mathf.Max(altAboveGround + 7.5f, 18f);
        }

        public void TriggerPlayerFlares(float duration = 2.8f)
        {
            _flareIrTimer = Mathf.Max(_flareIrTimer, duration);
            if (_flareTransform == null)
            {
                var go = new GameObject("AC4_PlayerFlareDecoy");
                _flareTransform = go.transform;
            }
            // Place decoy IR source detached in world space beside/behind the NEXT so IR missiles steer away
            Vector3 side = (UnityEngine.Random.value > 0.5f ? transform.right : -transform.right) * UnityEngine.Random.Range(24f, 42f);
            _flareTransform.position = transform.position + Vector3.up * 8f - transform.forward * 14f + side;
            try
            {
                if (_flareIrSource != null) RemoveIRSource(_flareIrSource);
                _flareIrSource = new IRSource(_flareTransform, 9.5f, flare: true);
                AddIRSource(_flareIrSource);
            }
            catch { }
            TriggerECM(2.4f);
        }

        public void TriggerECM(float duration = 5.0f)
        {
            _ecmActiveTimer = Mathf.Max(_ecmActiveTimer, duration);
        }

        public float GetECMIntensity()
        {
            return _ecmActiveTimer > 0f ? 2.5f : 0f;
        }

        public float GetRadarReturn(Vector3 source, Radar radar, Unit emitter, float dist, float clutter, RadarParams radarParams, bool triggerWarning)
        {
            Vector3 direction = dist > 0.01f ? (transform.position - source) / dist : transform.forward;
            float baseSignal = Mathf.Min(radarParams.maxRange / Mathf.Max(dist, 1f) * Mathf.Pow(Mathf.Max(RCS, 12f), 0.25f), radarParams.maxSignal);
            float safeClutter = Mathf.Min(clutter, 8f);
            float net = baseSignal - safeClutter * radarParams.clutterFactor;
            if (net > radarParams.minSignal)
            {
                float s = Mathf.Lerp(net, radarParams.maxSignal, 0.5f);
                float doppler = Mathf.Min(Mathf.Abs(Vector3.Dot(direction, CurrentVelocity)), 250f) * radarParams.dopplerFactor;
                s *= (1f + doppler);
                if (triggerWarning && IsLocalPlayerOwned && Time.unscaledTime > _rwrToastCooldown)
                {
                    _rwrToastCooldown = Time.unscaledTime + 6f;
                }
                return Mathf.Max(0f, s - GetECMIntensity());
            }
            return Mathf.Max(0f, net);
        }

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
                _cachedNextDef.radarSize = 24f;
                _cachedNextDef.visibleRange = 32000f;
                _cachedNextDef.iconRange = 32000f;
                _cachedNextDef.mapIconSize = 1.35f;
                _cachedNextDef.mapOrient = true;
                _cachedNextDef.captureStrength = 4.5f;
                _cachedNextDef.captureDefense = 2.5f;
                _cachedNextDef.value = 220f;
                // Must be <= 1f so fighter cannons, A2A missiles, SPAAG, CIWS & SAMs all pass CombatAI armor checks!
                _cachedNextDef.armorTier = 1f;
                _cachedNextDef.damageTolerance = 6f;
            }

            _cachedNextDef.unitName = displayName;
            _cachedNextDef.mass = specs != null ? specs.totalWeight : 20000f;

            if (donor != null)
            {
                _cachedNextDef.unitPrefab = donor.unitPrefab;
                _cachedNextDef.mapIcon = donor.mapIcon;
                _cachedNextDef.friendlyIcon = donor.friendlyIcon;
                _cachedNextDef.hostileIcon = donor.hostileIcon;
            }
            // High air + surface identity + lethal antiAir/antiSurface threat ensures fighters, SAMs, ground & naval units target us!
            _cachedNextDef.typeIdentity = new TypeIdentity(1f, 1f, 0f, 0.35f, 0.3f);
            _cachedNextDef.roleIdentity = new RoleIdentity
            {
                antiSurface = 0.95f,
                antiAir = 0.90f,
                antiMissile = 0.25f,
                antiRadar = 0.50f
            };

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
                    if (v != null && v.mapIcon != null && v.mapIconSize > 0.1f)
                    {
                        donor = v;
                        if (v.captureStrength > 0f) break;
                    }
                }
                if (donor == null && Encyclopedia.i.aircraft != null)
                {
                    foreach (var a in Encyclopedia.i.aircraft)
                    {
                        if (a != null && a.mapIcon != null) { donor = a; break; }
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
            radarAlt = 22f;
            networked = false;

            if (partLookup == null) partLookup = new List<UnitPart>(2);
            partLookup.Clear();
            var torsoProxyGo = new GameObject("AC4_TorsoPart");
            torsoProxyGo.transform.SetParent(transform, false);
            torsoProxyGo.transform.localPosition = new Vector3(0f, 5.2f, 0f);
            var up = torsoProxyGo.AddComponent<UnitPart>();
            up.parentUnit = this;
            up.rb = rbComp;
            up.hitPoints = 100f;
            partLookup.Add(up);

            try { AddIRSource(new IRSource(torsoProxyGo.transform, 4.2f, false)); } catch { }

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
                try { SceneSingleton<DynamicMap>.i?.AddIcon(persistentID); } catch { }
            }

            if (!ActiveNextUnits.Contains(this))
                ActiveNextUnits.Add(this);

            UpdateGridPresence();
            PushTrackingToHQs();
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
            if (DynamicMap.i != null && persistentID.IsValid && !DynamicMap.TryGetMapIcon(this, out _))
            {
                try { DynamicMap.i.AddIcon(persistentID); } catch { }
            }
        }

        private void Update()
        {
            if (_cleanedUp || disabled || Time.timeScale <= 0.001f) return;
            float dt = Time.deltaTime;
            if (_ecmActiveTimer > 0f) _ecmActiveTimer = Mathf.Max(0f, _ecmActiveTimer - dt);
            if (_flareIrTimer > 0f)
            {
                _flareIrTimer -= dt;
                if (_flareTransform != null)
                    _flareTransform.position += Vector3.down * (9f * dt);
                if (_flareIrTimer <= 0f)
                {
                    if (_flareIrSource != null)
                    {
                        try { RemoveIRSource(_flareIrSource); } catch { }
                        _flareIrSource = null;
                    }
                    if (_flareTransform != null)
                    {
                        UnityEngine.Object.Destroy(_flareTransform.gameObject);
                        _flareTransform = null;
                    }
                }
            }

            _gridTimer -= dt;
            if (_gridTimer <= 0f)
            {
                _gridTimer = 0.25f;
                if (!ActiveNextUnits.Contains(this))
                ActiveNextUnits.Add(this);

            UpdateGridPresence();
            DetectHostileAc4UnitsForPlayer();
            }

            // Broadcast tracking data to opposing HQs so ground/naval units, fighters, and Aces High spot us reliably
            _hqSpotTimer -= dt;
            if (_hqSpotTimer <= 0f)
            {
                _hqSpotTimer = 0.45f;
                PushTrackingToHQs();
            }
        }

        private void PushTrackingToHQs()
        {
            try
            {
                var allHqs = FactionRegistry.GetAllHQs();
                if (allHqs == null) return;
                foreach (var hq in allHqs)
                {
                    if (hq == null) continue;
                    if (!IsNeutralEvil && hq == RecordedHQ && !IsLocalPlayerOwned)
                    {
                        hq.RpcUpdateTrackingInfo(persistentID);
                        continue;
                    }
                    hq.RpcUpdateTrackingInfo(persistentID);
                }
            }
            catch { }
        }

        private void DetectHostileAc4UnitsForPlayer()
        {
            if (!IsLocalPlayerOwned || RecordedHQ == null) return;
            Vector3 eye = transform.position + Vector3.up * 6f;

            var afs = AC4ArmsFortUnit.ActiveAFs;
            for (int i = 0; i < afs.Count; i++)
            {
                var af = afs[i];
                if (af == null || af.disabled || !af.persistentID.IsValid) continue;
                if (!af.IsNeutralEvil && af.RecordedHQ == RecordedHQ) continue;
                float dist = Vector3.Distance(eye, af.transform.position);
                if (dist > 14000f) continue;
                if (dist <= 4500f || !Physics.Linecast(eye, af.GetBestSubPartAimPoint(eye), (int)PhysicsLayers.StaticsMask))
                    RecordedHQ.RpcUpdateTrackingInfo(af.persistentID);
            }

            var grunts = AC4GruntUnit.ActiveGrunts;
            for (int i = 0; i < grunts.Count; i++)
            {
                var g = grunts[i];
                if (g == null || g.disabled || !g.persistentID.IsValid) continue;
                if (g.RecordedHQ == RecordedHQ) continue;
                float dist = Vector3.Distance(eye, g.transform.position);
                if (dist > 6000f) continue;
                if (dist <= 1800f || !Physics.Linecast(eye, g.transform.position + Vector3.up * 6f, (int)PhysicsLayers.StaticsMask))
                    RecordedHQ.RpcUpdateTrackingInfo(g.persistentID);
            }
        }

        public void MarkKilledOrRemoved()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;
            ActiveNextUnits.Remove(this);
            try
            {
                _nextGridSquare?.units.Remove(this);
                _nextGridSquare = null;
                if (_flareTransform != null)
                {
                    UnityEngine.Object.Destroy(_flareTransform.gameObject);
                    _flareTransform = null;
                }
                if (NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active && NetworkHQ != null)
                {
                    NetworkHQ.RemoveFactionUnit(this);
                }
                disabled = true;
                unitState = UnitState.Destroyed;
                UnitRegistry.UnregisterUnit(this);
                if (DynamicMap.TryGetMapIcon(this, out var mapIcon) && mapIcon != null && DynamicMap.i != null)
                    DynamicMap.i.RemoveIcon(mapIcon);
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
        public ArmorProperties armorProps;
        public uint remoteOwnerNetId;

        public void TakeAC4Damage(float ac4Damage, float paShred, float rawRecordDmg, PersistentID dealerID)
        {
            if (remoteOwnerNetId != 0)
            {
                AC4Multiplayer.SendDamageToRemoteOwner(remoteOwnerNetId, dealerID, ac4Damage, paShred, false);
                return;
            }
            if (resources == null) return;
            if (unit != null && dealerID.IsValid && dealerID != unit.persistentID)
                unit.RecordDamage(dealerID, rawRecordDmg);
            resources.ApplyIncomingDamage(ac4Damage, paShred);
        }

        public void TakeDamage(float pierceDamage, float blastDamage, float amountAffected, float fireDamage, float impactDamage, PersistentID dealerID)
        {
            if (resources == null) return;

            var ap = armorProps ??= AC4NextUnit.BuildNextArmorProperties(null);
            float affected = Mathf.Clamp01(amountAffected);

            float pNet = pierceDamage > 0f ? Mathf.Max(pierceDamage - ap.pierceArmor, 0f) / Mathf.Max(ap.pierceTolerance, 0.5f) : 0f;
            float pChip = pierceDamage > 1.5f ? Mathf.Min(pierceDamage, ap.pierceArmor) * 0.008f : 0f;
            float bNet = blastDamage > 0f && affected > 0f ? Mathf.Max(blastDamage - ap.blastArmor, 0f) * affected / Mathf.Max(ap.blastTolerance, 1f) : 0f;
            float bChip = blastDamage > 5f && affected > 0f ? Mathf.Min(blastDamage, ap.blastArmor) * affected * 0.0005f : 0f;
            float fNet = fireDamage > 0f ? Mathf.Max(fireDamage - ap.fireArmor, 0f) / Mathf.Max(ap.fireTolerance, 0.5f) : 0f;

            float noHp = pNet + pChip + bNet + bChip + fNet + impactDamage * 0.10f;
            if (noHp <= 0.001f) return;

            bool isNuclear = blastDamage >= 35000f;
            bool isBlast = (blastDamage > 1.5f && pierceDamage <= 1f) || affected < 0.99f;

            float rawAc4 = noHp * 52f;
            float shred = pNet * 12f + bNet * 22f + fNet * 10f + impactDamage * 1.1f + pChip * 3.5f;

            if (unit != null && dealerID.IsValid && dealerID != unit.persistentID)
                unit.RecordDamage(dealerID, noHp);

            if (remoteOwnerNetId != 0)
            {
                AC4Multiplayer.SendDamageToRemoteOwner(remoteOwnerNetId, dealerID, rawAc4, shred, isNuclear);
                return;
            }
            resources.ApplyNuclearOptionDamage(rawAc4, shred, isBlast, dealerID, isNuclear);
        }

        public void ApplyDamage(float pierceDamage, float blastDamage, float fireDamage, float impactDamage)
        {
            TakeDamage(pierceDamage, blastDamage, 1f, fireDamage, impactDamage, PersistentID.None);
        }

        public void TakeShockwave(Vector3 origin, float overpressure, float blastPower)
        {
            if (resources == null) return;
            bool isNuclear = blastPower >= 9.0f || overpressure >= 35000f;
            if (isNuclear)
            {
                float nucDmg = Mathf.Max(blastPower * blastPower * 220f, overpressure * 0.35f);
                float nucShred = Mathf.Max(blastPower * 180f, overpressure * 0.60f);
                resources.ApplyNuclearOptionDamage(nucDmg, nucShred, isBlastOrShockwave: true, PersistentID.None, isNuclear: true);
                return;
            }
            // Conventional explosions already call FragTrace.TakeDamage in the same frame; apply only concussive PA wear here.
            float convShred = Mathf.Clamp(overpressure * 0.035f, 0f, 650f);
            if (convShred > 1f)
                resources.ApplyNuclearOptionDamage(0f, convShred, isBlastOrShockwave: true, PersistentID.None, isNuclear: false);
        }

        public void Break(Vector3 velocity, Vector3 relativePos) { }
        public ArmorProperties GetArmorProperties() => armorProps ??= AC4NextUnit.BuildNextArmorProperties(null);
        public Unit GetUnit() => unit;
        public float GetMass() => 18f;
        public Transform GetTransform() => transform;
    }
}
