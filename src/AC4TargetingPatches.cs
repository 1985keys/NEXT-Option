using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Jobs;
using NuclearOption.Networking;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ArmoredCore4NO
{
    /// <summary>
    /// Harmony patches and optional runtime compatibility hooks for:
    /// 1. Proper supersonic velocity lead + torso center aiming against AC4NextUnit (guns, turrets, missiles, fighters).
    /// 2. Enemy fighter gun &amp; A2A missile engagement against AC4NextUnit.
    /// 3. Absolute highest targeting priority by ALL vanilla &amp; modded Ground/Naval units and turrets.
    /// 4. Main Menu "AC4 GARAGE" button injection for direct out-of-match customization.
    /// 5. Soft integration with NOAcesHigh (Aces High) so aerial Aces detect, track, launch against, and dogfight player ACs.
    /// </summary>
    public static class AC4TargetingPatches
    {
        private static AccessTools.FieldRef<T, TField> TryFieldRef<T, TField>(string name) where T : class
        {
            try { return AccessTools.FieldRefAccess<T, TField>(name); }
            catch { return null; }
        }

        private static readonly AccessTools.FieldRef<AimSolver, Unit> AimCurrentTarget = TryFieldRef<AimSolver, Unit>("currentTarget");
        private static readonly AccessTools.FieldRef<AimSolver, Unit> AimAttachedUnit = TryFieldRef<AimSolver, Unit>("attachedUnit");
        private static readonly AccessTools.FieldRef<AimSolver, Transform> AimFiringTransform = TryFieldRef<AimSolver, Transform>("firingTransform");
        private static readonly AccessTools.FieldRef<AimSolver, WeaponInfo> AimWeaponInfo = TryFieldRef<AimSolver, WeaponInfo>("weaponInfo");

        private static readonly AccessTools.FieldRef<Turret, Unit> TurretAttachedUnit = TryFieldRef<Turret, Unit>("attachedUnit");
        private static readonly AccessTools.FieldRef<Turret, List<Unit>> TurretPotentialTargets = TryFieldRef<Turret, List<Unit>>("potentialTargets");
        private static readonly AccessTools.FieldRef<Turret, FiringCone[]> TurretFiringCones = TryFieldRef<Turret, FiringCone[]>("firingCones");
        private static readonly AccessTools.FieldRef<Turret, WeaponStation[]> TurretWeaponStations = TryFieldRef<Turret, WeaponStation[]>("weaponStations");
        private static readonly AccessTools.FieldRef<Turret, bool> TurretOnlyDefensive = TryFieldRef<Turret, bool>("onlyDefensive");
        private static readonly AccessTools.FieldRef<Turret, bool> TurretDisabled = TryFieldRef<Turret, bool>("disabled");

        private static readonly AccessTools.FieldRef<FireControl, Unit> FcAttachedUnit = TryFieldRef<FireControl, Unit>("attachedUnit");
        private static readonly AccessTools.FieldRef<FireControl, Radar> FcRadar = TryFieldRef<FireControl, Radar>("radar");
        private static readonly AccessTools.FieldRef<FireControl, List<Turret>> FcAvailableTurrets = TryFieldRef<FireControl, List<Turret>>("availableTurrets");

        private static readonly AccessTools.FieldRef<ShipAI, Ship> ShipAiShip = TryFieldRef<ShipAI, Ship>("ship");
        private static readonly AccessTools.FieldRef<ShipAI, Unit> ShipAiTarget = TryFieldRef<ShipAI, Unit>("currentTarget");
        private static readonly AccessTools.FieldRef<ShipAI, float> ShipAiPriority = TryFieldRef<ShipAI, float>("currentTargetPriority");

        private static readonly AccessTools.FieldRef<TargetDetector, Unit> DetectorAttachedUnit = TryFieldRef<TargetDetector, Unit>("attachedUnit");
        private static readonly AccessTools.FieldRef<TargetDetector, Transform> DetectorScanner = TryFieldRef<TargetDetector, Transform>("scanner");
        private static readonly AccessTools.FieldRef<TargetDetector, float> DetectorVisualRange = TryFieldRef<TargetDetector, float>("visualRange");
        private static readonly AccessTools.FieldRef<MapIcon, bool> MapIconSelected = TryFieldRef<MapIcon, bool>("isSelected");

        private static readonly AccessTools.FieldRef<AIPilotCombatModes, Unit> PilotCurrentTarget = TryFieldRef<AIPilotCombatModes, Unit>("currentTarget");
        private static readonly AccessTools.FieldRef<AIPilotCombatModes, WeaponInfo> PilotCurrentWeaponInfo = TryFieldRef<AIPilotCombatModes, WeaponInfo>("currentWeaponInfo");
        private static readonly AccessTools.FieldRef<AIPilotCombatModes, Vector3> PilotAimTargetVel = TryFieldRef<AIPilotCombatModes, Vector3>("aimTargetVel");
        private static readonly AccessTools.FieldRef<AIPilotCombatModes, Vector3> PilotTargetVel = TryFieldRef<AIPilotCombatModes, Vector3>("targetVel");
        private static readonly AccessTools.FieldRef<AIPilotCombatModes, float> PilotLastGunFiredTime = TryFieldRef<AIPilotCombatModes, float>("lastGunFiredTime");
        private static readonly AccessTools.FieldRef<PilotBaseState, Aircraft> PilotAircraft = TryFieldRef<PilotBaseState, Aircraft>("aircraft");
        private static readonly AccessTools.FieldRef<PilotBaseState, GlobalPosition> PilotDestination = TryFieldRef<PilotBaseState, GlobalPosition>("destination");
        private static readonly AccessTools.FieldRef<PilotBaseState, Pilot> PilotField = TryFieldRef<PilotBaseState, Pilot>("pilot");

        private static readonly FieldInfo MainMenuMissionsBtn = AccessTools.Field(typeof(MainMenu), "missionsButton");
        private static readonly Dictionary<int, float> _detectorNextCheck = new Dictionary<int, float>(256);
        private static readonly List<int> _pruneKeys = new List<int>(64);

        private static bool IsHostileNext(Unit analyzer, Unit candidate)
        {
            if (!(candidate is AC4NextUnit ac) || ac.disabled || analyzer == null)
                return false;
            if (ac.IsNeutralEvil)
                return true;
            FactionHQ aHq = analyzer.NetworkHQ ?? analyzer.MapHQ ?? analyzer.Editor_HQ;
            FactionHQ cHq = ac.NetworkHQ ?? ac.RecordedHQ ?? ac.MapHQ;
            return aHq != null && cHq != null && aHq != cHq;
        }

        private static bool IsHostileAf(Unit analyzer, Unit candidate)
        {
            if (!(candidate is AC4ArmsFortUnit af) || af.disabled || analyzer == null || analyzer == af)
                return false;
            if (af.IsNeutralEvil)
                return true;
            FactionHQ aHq = analyzer.NetworkHQ ?? analyzer.MapHQ ?? analyzer.Editor_HQ;
            FactionHQ cHq = af.RecordedHQ ?? af.MapHQ;
            return aHq != null && cHq != null && aHq != cHq;
        }

        private static bool IsHostileModBossOrNext(Unit analyzer, Unit candidate)
            => IsHostileNext(analyzer, candidate) || IsHostileAf(analyzer, candidate);

        private static readonly AccessTools.FieldRef<BulletSim, List<BulletSim.Bullet>> BulletSimBullets
            = TryFieldRef<BulletSim, List<BulletSim.Bullet>>("bullets");

        [HarmonyPatch(typeof(BulletSim), nameof(BulletSim.AddBullet))]
        private static class BulletSim_AddBullet_Patch
        {
            static void Postfix(BulletSim __instance, Unit target)
            {
                if (!(target is AC4NextUnit) || BulletSimBullets == null)
                    return;
                var list = BulletSimBullets(__instance);
                if (list != null && list.Count > 0)
                    list[list.Count - 1].proximityFuse = false;
            }
        }

        [HarmonyPatch(typeof(UnitMapIcon), "IsLocalPlayerAircraft")]
        private static class UnitMapIcon_IsLocalPlayerAircraft_Patch
        {
            static void Postfix(UnitMapIcon __instance, ref bool __result)
            {
                if (!__result && AC4Session.IsPiloting && AC4Session.PlayerUnit != null && __instance.unit == AC4Session.PlayerUnit)
                    __result = true;
            }
        }

        [HarmonyPatch(typeof(DynamicMap), "CenterMinimizedMap")]
        private static class DynamicMap_CenterMinimizedMap_Patch
        {
            static bool Prefix(DynamicMap __instance)
            {
                if (!AC4Session.IsPiloting || AC4Session.PlayerNext == null || __instance == null || __instance.mapImage == null || __instance.mapBackground == null)
                    return true;
                if (SceneSingleton<CameraStateManager>.i == null)
                    return true;

                Vector3 camMap = SceneSingleton<CameraStateManager>.i.transform.position.ToGlobalPosition().AsVector3() * __instance.mapDisplayFactor;
                Vector3 acFwd = AC4Session.PlayerNext.transform.forward;
                acFwd.y = 0f;
                if (acFwd.sqrMagnitude < 1e-4f) acFwd = Vector3.forward;
                Vector3 leadMap = camMap + acFwd.normalized * __instance.mapDisplayFactor * 3600f;

                __instance.mapImage.transform.eulerAngles = new Vector3(0f, 0f, AC4Session.PlayerNext.transform.eulerAngles.y);
                __instance.mapImage.transform.localPosition =
                    (__instance.mapImage.transform.right * (0f - leadMap.x) + __instance.mapImage.transform.up * (0f - leadMap.z))
                    * __instance.mapImage.transform.localScale.x
                    * __instance.mapBackground.transform.localScale.x;

                if (__instance.viewIndicator != null)
                {
                    __instance.viewIndicator.transform.localPosition = new Vector3(camMap.x, camMap.z, 0f);
                    __instance.viewIndicator.transform.eulerAngles = new Vector3(0f, 0f, __instance.mapImage.transform.eulerAngles.z - SceneSingleton<CameraStateManager>.i.transform.eulerAngles.y);
                }
                return false;
            }
        }

        private static readonly AccessTools.FieldRef<IRFlare, Vector3> IrFlareVel = TryFieldRef<IRFlare, Vector3>("velocity");
        private static readonly AccessTools.FieldRef<IRFlare, IRSource> IrFlareIR = TryFieldRef<IRFlare, IRSource>("IR");
        private static readonly AccessTools.FieldRef<IRFlare, ParticleSystem> IrFlareSmoke = TryFieldRef<IRFlare, ParticleSystem>("smokeParticles");

        private class AC4FlareUnitLink : MonoBehaviour
        {
            public Unit owner;
            public IRSource ir;
            private float _born;
            private bool _detached;

            private void OnEnable() => _born = Time.timeSinceLevelLoad;

            private void Update()
            {
                if (_detached || ir == null || owner == null) return;
                if (Time.timeSinceLevelLoad - _born < 0.5f) return;
                if (FastMath.OutOfRange(transform.position, owner.transform.position, 100f))
                {
                    _detached = true;
                    try { owner.RemoveIRSource(ir); } catch { }
                }
            }

            private void OnDestroy()
            {
                if (!_detached && ir != null && owner != null)
                {
                    _detached = true;
                    try { owner.RemoveIRSource(ir); } catch { }
                }
            }
        }

        [HarmonyPatch(typeof(IRFlare), nameof(IRFlare.LaunchFlare))]
        private static class IRFlare_LaunchFlare_Patch
        {
            static bool Prefix(IRFlare __instance, Aircraft aircraft, Transform launchPoint, Vector3 launchVelocity)
            {
                if (aircraft != null || IrFlareVel == null || IrFlareIR == null)
                    return true;

                var ir = new IRSource(__instance.transform, 2.2f, flare: true);
                IrFlareIR(__instance) = ir;
                Vector3 pos = launchPoint != null ? launchPoint.position : __instance.transform.position;
                __instance.transform.position = pos - launchVelocity * Time.deltaTime;
                IrFlareVel(__instance) = launchVelocity;

                Unit ownerU = launchPoint != null ? launchPoint.GetComponentInParent<Unit>() : null;
                if (ownerU != null)
                {
                    try { ownerU.AddIRSource(ir); } catch { }
                    var lnk = __instance.gameObject.AddComponent<AC4FlareUnitLink>();
                    lnk.owner = ownerU;
                    lnk.ir = ir;
                }

                ParticleSystem smoke = IrFlareSmoke != null ? IrFlareSmoke(__instance) : null;
                if (smoke != null)
                {
                    var main = smoke.main;
                    main.simulationSpace = ParticleSystemSimulationSpace.Custom;
                    main.customSimulationSpace = Datum.origin;
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = __instance.transform.GlobalPosition().AsVector3(),
                        velocity = launchVelocity + main.startSpeed.constant * launchVelocity.magnitude * 0.01f * new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f))
                    };
                    smoke.Emit(ep, 1);
                }
                return false;
            }
        }

        private static AC4NextUnit FindLiveNextById(PersistentID id)
        {
            var list = AC4NextUnit.ActiveNextUnits;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u != null && !u.disabled && u.persistentID == id)
                    return u;
            }
            return null;
        }

        private static void PruneExpired(Dictionary<int, float> dict, float now)
        {
            if (dict.Count <= 96) return;
            _pruneKeys.Clear();
            foreach (var kv in dict)
            {
                if (now > kv.Value + 5f) _pruneKeys.Add(kv.Key);
            }
            for (int i = 0; i < _pruneKeys.Count; i++) dict.Remove(_pruneKeys[i]);
            if (dict.Count > 512) dict.Clear();
            _pruneKeys.Clear();
        }

        private static AC4ArmsFortUnit FindLiveAfById(PersistentID id)
        {
            var list = AC4ArmsFortUnit.ActiveAFs;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u != null && !u.disabled && u.persistentID == id)
                    return u;
            }
            return null;
        }

        private static bool IsGroundOrNaval(Unit u)
        {
            if (u == null) return false;
            return !(u is Aircraft) && !(u is Missile) && !(u is AC4NextUnit) && !(u is AC4ArmsFortUnit);
        }

        // =====================================================================
        // 1. SUPERSONIC VELOCITY LEAD & CENTER-MASS AIMING AGAINST AC4NextUnit
        // =====================================================================

        [HarmonyPatch(typeof(TargetCalc), nameof(TargetCalc.TargetLeadTime))]
        private static class TargetCalc_LeadTime_Patch
        {
            static bool Prefix(Unit target, GameObject gun, Rigidbody muzzleRB, float muzzleVelocity, float dragCoef, int iterations, ref float __result)
            {
                if (!(target is AC4NextUnit ac) || ac.disabled || gun == null)
                    return true;

                Vector3 targetVel = AC4FCS.GetUnitVelocity(ac);
                Vector3 targetPos = ac.transform.position + Vector3.up * 5.2f;
                float projSpeed = muzzleVelocity;
                if (muzzleRB != null)
                    projSpeed += Vector3.Dot(muzzleRB.linearVelocity, gun.transform.forward);
                projSpeed = Mathf.Max(projSpeed, 25f);

                float safeDrag = Mathf.Max(dragCoef, 0.0001f);
                float t = 0f;
                int iters = Mathf.Clamp(iterations, 2, 5);
                for (int i = 0; i < iters; i++)
                {
                    float dist = Vector3.Distance(targetPos + targetVel * t, gun.transform.position);
                    t = (Mathf.Pow(2.71828f, safeDrag * dist / projSpeed) - 1f) / safeDrag;
                    if (!float.IsFinite(t) || t > 120f)
                    {
                        __result = 120f;
                        return false;
                    }
                }
                __result = Mathf.Max(0f, t);
                return false;
            }
        }

        [HarmonyPatch(typeof(TargetCalc), nameof(TargetCalc.GetLeadFromMaxTargetSpeed))]
        private static class TargetCalc_LeadFromMaxSpeed_Patch
        {
            static void Postfix(Unit target, Transform targetTransform, ref GlobalPosition newKnownPos, ref Vector3 knownVel)
            {
                if (target is AC4NextUnit ac && !ac.disabled && targetTransform != null)
                {
                    newKnownPos = (targetTransform.position + Vector3.up * 5.2f).ToGlobalPosition();
                    knownVel = AC4FCS.GetUnitVelocity(ac);
                }
                else if (target is AC4ArmsFortUnit af && !af.disabled)
                {
                    newKnownPos = af.GetBestSubPartAimPoint(targetTransform != null ? targetTransform.position : af.transform.position).ToGlobalPosition();
                    knownVel = af.CurrentVelocity;
                }
            }
        }

        [HarmonyPatch(typeof(AimSolver), nameof(AimSolver.GetAimVector))]
        private static class AimSolver_GetAimVector_Patch
        {
            static void Postfix(AimSolver __instance, ref float targetRange, ref Vector3 __result)
            {
                if (AimCurrentTarget == null || AimFiringTransform == null || AimWeaponInfo == null)
                    return;
                Unit currentTarget = AimCurrentTarget(__instance);
                bool isNext = currentTarget is AC4NextUnit ac && !ac.disabled;
                bool isAf = !isNext && currentTarget is AC4ArmsFortUnit af && !af.disabled;
                if (!isNext && !isAf)
                    return;

                Transform firingTransform = AimFiringTransform(__instance);
                WeaponInfo weaponInfo = AimWeaponInfo(__instance);
                if (firingTransform == null || weaponInfo == null)
                    return;

                Unit attachedUnit = AimAttachedUnit != null ? AimAttachedUnit(__instance) : null;
                GlobalPosition fromPos = firingTransform.GlobalPosition();
                Vector3 tgtWorld = isNext
                    ? (((AC4NextUnit)currentTarget).transform.position + Vector3.up * 5.2f)
                    : ((AC4ArmsFortUnit)currentTarget).GetBestSubPartAimPoint(firingTransform.position);
                GlobalPosition targetPos = tgtWorld.ToGlobalPosition();
                targetRange = FastMath.Distance(targetPos, fromPos);

                Vector3 tVel = AC4FCS.GetUnitVelocity(currentTarget);
                Vector3 sVel = (attachedUnit != null && attachedUnit.speed >= 1f && attachedUnit.rb != null)
                    ? attachedUnit.rb.linearVelocity
                    : Vector3.zero;

                if (weaponInfo.missile)
                {
                    float mSpd = Mathf.Max(weaponInfo.GetMaxSpeed() * 0.7f, 20f);
                    float leadT = Mathf.Min(targetRange / mSpd, 10f);
                    __result = targetPos + tVel * leadT - fromPos;
                    return;
                }

                float projSpeed = Mathf.Max(weaponInfo.muzzleVelocity > 0f ? weaponInfo.muzzleVelocity : weaponInfo.GetMaxSpeed(), 50f);
                Vector3 toTarget = (Vector3)(targetPos - fromPos);
                float t = targetRange / projSpeed;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 predicted = toTarget + (tVel - sVel) * t + 0.5f * 9.81f * weaponInfo.gravMult * t * t * Vector3.up;
                    t = predicted.magnitude / projSpeed;
                }
                t = Mathf.Clamp(t, 0f, 12f);
                __result = toTarget + (tVel - sVel) * t + 0.5f * 9.81f * weaponInfo.gravMult * t * t * Vector3.up;
            }
        }

        private static readonly Dictionary<int, (bool diverted, float until)> _flareSpoofCache
            = new Dictionary<int, (bool, float)>();

        [HarmonyPatch(typeof(Missile), nameof(Missile.SetAimpoint))]
        private static class Missile_SetAimpoint_Patch
        {
            static void Prefix(Missile __instance, ref GlobalPosition aimPoint, ref Vector3 targetVel)
            {
                if (AC4Weapons.TryGetHijackedAim(__instance, out Vector3 hijackedAim, out Vector3 hijackedVel))
                {
                    aimPoint = hijackedAim.ToGlobalPosition();
                    targetVel = hijackedVel;
                    return;
                }
                if ((AC4NextUnit.ActiveNextUnits.Count == 0 && AC4ArmsFortUnit.ActiveAFs.Count == 0) || !__instance.targetID.IsValid)
                    return;
                AC4NextUnit ac = FindLiveNextById(__instance.targetID);
                if (ac == null)
                {
                    AC4ArmsFortUnit afTgt = FindLiveAfById(__instance.targetID);
                    if (afTgt != null)
                    {
                        aimPoint = afTgt.GetBestSubPartAimPoint(__instance.transform.position).ToGlobalPosition();
                        targetVel = afTgt.CurrentVelocity;
                    }
                    return;
                }

                if (ac.IsLocalPlayerOwned)
                {
                    if (FastMath.InRange(__instance.transform.position, ac.transform.position, 3500f))
                        ac.NotifyIncomingMissile(__instance.transform.position);

                    if (ac.HasActiveFlares && FastMath.Distance(aimPoint, ac.GlobalPosition()) < 65f)
                    {
                        int id = __instance.GetInstanceID();
                        float now = Time.unscaledTime;
                        if (!_flareSpoofCache.TryGetValue(id, out var entry) || now > entry.until)
                        {
                            if (_flareSpoofCache.Count > 64)
                            {
                                _pruneKeys.Clear();
                                foreach (var kv in _flareSpoofCache)
                                {
                                    if (now > kv.Value.until + 4f) _pruneKeys.Add(kv.Key);
                                }
                                for (int k = 0; k < _pruneKeys.Count; k++) _flareSpoofCache.Remove(_pruneKeys[k]);
                                if (_flareSpoofCache.Count > 256) _flareSpoofCache.Clear();
                                _pruneKeys.Clear();
                            }
                            bool bite = UnityEngine.Random.value < 0.68f;
                            entry = (bite, now + 3.2f);
                            _flareSpoofCache[id] = entry;
                        }
                        if (entry.diverted)
                        {
                            aimPoint = ac.ActiveFlareWorldPos.ToGlobalPosition();
                            targetVel = Vector3.down * 8f;
                            if (NetworkManagerNuclearOption.i == null || NetworkManagerNuclearOption.i.Server.Active)
                            {
                                try { __instance.SetTarget(null); } catch { }
                            }
                            return;
                        }
                    }
                }

                // Only adjust aimpoint when seeker is actually tracking the NEXT (preserve flare decoy seduction!)
                if (FastMath.Distance(aimPoint, ac.GlobalPosition()) < 65f)
                {
                    aimPoint = (ac.transform.position + Vector3.up * 5.2f).ToGlobalPosition();
                    targetVel = AC4FCS.GetUnitVelocity(ac);
                }
            }
        }

        [HarmonyPatch(typeof(AIPilotCombatModes), "UseFixedGuns")]
        private static class AIPilot_UseFixedGuns_Patch
        {
            static void Postfix(AIPilotCombatModes __instance)
            {
                if (AC4NextUnit.ActiveNextUnits.Count == 0 || PilotCurrentTarget == null || PilotAircraft == null)
                    return;

                Unit currentTarget = PilotCurrentTarget(__instance);
                if (!(currentTarget is AC4NextUnit ac) || ac.disabled)
                    return;

                Aircraft aircraft = PilotAircraft(__instance);
                WeaponInfo wi = PilotCurrentWeaponInfo != null ? PilotCurrentWeaponInfo(__instance) : null;
                if (aircraft == null || wi == null || aircraft.weaponManager?.currentWeaponStation == null)
                    return;

                Vector3 tVel = AC4FCS.GetUnitVelocity(ac);
                if (PilotTargetVel != null) PilotTargetVel(__instance) = tVel;
                if (PilotAimTargetVel != null) PilotAimTargetVel(__instance) = tVel;

                float dist = Vector3.Distance(ac.transform.position, aircraft.transform.position);
                float projSpeed = Mathf.Max(wi.muzzleVelocity, 300f);
                float t = Mathf.Clamp(dist / projSpeed, 0f, 4f);
                Vector3 leadPos = ac.transform.position + Vector3.up * 5.2f + tVel * t + 0.5f * 9.81f * wi.gravMult * t * t * Vector3.up;
                if (PilotDestination != null) PilotDestination(__instance) = leadPos.ToGlobalPosition();

                Vector3 gunFwd = Vector3.zero;
                var weps = aircraft.weaponManager.currentWeaponStation.Weapons;
                for (int i = 0; i < weps.Count; i++)
                {
                    if (weps[i] != null)
                        gunFwd += weps[i].transform.forward;
                }
                if (gunFwd.sqrMagnitude > 0.001f)
                {
                    float aimAngle = Vector3.Angle(gunFwd.normalized, leadPos - aircraft.transform.position);
                    float lastFire = PilotLastGunFiredTime != null ? PilotLastGunFiredTime(__instance) : 0f;
                    if (dist < wi.targetRequirements.maxRange * 0.95f && aimAngle < 4.2f && Time.timeSinceLevelLoad - lastFire > wi.fireInterval)
                    {
                        var pilotObj = PilotField != null ? PilotField(__instance) : null;
                        pilotObj?.Fire();
                        if (PilotLastGunFiredTime != null) PilotLastGunFiredTime(__instance) = Time.timeSinceLevelLoad;
                    }
                }
            }
        }

        // =====================================================================
        // 2. FIGHTER ENGAGEMENT & GROUND/NAVAL HIGHEST PRIORITY OVER ALL UNITS
        // =====================================================================

        [HarmonyPatch(typeof(TargetDetector), "VisualCheck")]
        private static class TargetDetector_VisualCheck_Patch
        {
            static void Postfix(TargetDetector __instance)
            {
                var nextUnits = AC4NextUnit.ActiveNextUnits;
                var afUnits = AC4ArmsFortUnit.ActiveAFs;
                var gruntUnits = AC4GruntUnit.ActiveGrunts;
                if ((nextUnits.Count == 0 && afUnits.Count == 0 && gruntUnits.Count == 0) || DetectorAttachedUnit == null || DetectorScanner == null)
                    return;

                float now = Time.unscaledTime;
                int id = __instance.GetInstanceID();
                if (_detectorNextCheck.TryGetValue(id, out float nextAt) && now < nextAt)
                    return;
                _detectorNextCheck[id] = now + 0.90f;
                if (_detectorNextCheck.Count > 256) PruneExpired(_detectorNextCheck, now);

                Unit attached = DetectorAttachedUnit(__instance);
                if (attached == null || attached.disabled)
                    return;

                Transform scanner = DetectorScanner(__instance);
                List<Unit> detected = __instance.detectedTargets;
                if (scanner == null || detected == null)
                    return;

                float vRange = DetectorVisualRange != null ? DetectorVisualRange(__instance) : 5000f;
                float maxDist = Mathf.Max(vRange * 1.4f, 12000f);
                GlobalPosition scanPos = scanner.GlobalPosition();
                for (int i = 0; i < nextUnits.Count; i++)
                {
                    var nextU = nextUnits[i];
                    if (!IsHostileNext(attached, nextU) || detected.Contains(nextU))
                        continue;
                    if (FastMath.InRange(scanPos, nextU.GlobalPosition(), maxDist))
                        DetectorManager.RequestLoSCheck(__instance, nextU);
                }

                float afDetectDist = Mathf.Max(vRange * 2.2f, 8500f);
                for (int i = 0; i < afUnits.Count; i++)
                {
                    var afU = afUnits[i];
                    if (!IsHostileAf(attached, afU) || detected.Contains(afU))
                        continue;
                    if (FastMath.InRange(scanPos, afU.GlobalPosition(), afDetectDist))
                    {
                        Vector3 aimPt = afU.GetBestSubPartAimPoint(scanner.position);
                        if (!Physics.Linecast(scanner.position, aimPt, (int)PhysicsLayers.StaticsMask))
                            __instance.DetectTarget(afU);
                    }
                }

                float gruntDetectDist = Mathf.Max(vRange * 1.35f, 4000f);
                FactionHQ attachedHq = attached.NetworkHQ ?? attached.MapHQ ?? attached.Editor_HQ;
                for (int i = 0; i < gruntUnits.Count; i++)
                {
                    var gruntU = gruntUnits[i];
                    if (gruntU == null || gruntU.disabled || detected.Contains(gruntU))
                        continue;
                    FactionHQ gHq = gruntU.RecordedHQ ?? gruntU.NetworkHQ ?? gruntU.MapHQ;
                    if (attachedHq == null || gHq == null || gHq == attachedHq)
                        continue;
                    if (FastMath.InRange(scanPos, gruntU.GlobalPosition(), gruntDetectDist))
                        DetectorManager.RequestLoSCheck(__instance, gruntU);
                }
            }
        }

        [HarmonyPatch(typeof(Radar), "RadarCheck")]
        private static class Radar_RadarCheck_Patch
        {
            static void Postfix(Radar __instance)
            {
                var afUnits = AC4ArmsFortUnit.ActiveAFs;
                if (afUnits.Count == 0 || DetectorAttachedUnit == null || DetectorScanner == null)
                    return;

                Unit attached = DetectorAttachedUnit(__instance);
                Transform scanner = DetectorScanner(__instance);
                if (attached == null || attached.disabled || scanner == null)
                    return;
                FactionHQ attachedHq = attached.NetworkHQ ?? attached.MapHQ ?? attached.Editor_HQ;
                if (attachedHq == null)
                    return;

                float maxRadarRange = __instance.RadarParameters.maxRange;
                GlobalPosition scanPos = scanner.GlobalPosition();
                for (int i = 0; i < afUnits.Count; i++)
                {
                    var afU = afUnits[i];
                    if (afU == null || afU.disabled) continue;
                    // Boscali/Primeva AFs already sit in HQ.factionRadarReturn; NeutralEvil has RecordedHQ == null and needs explicit RadarCheck.
                    if (!afU.IsNeutralEvil && afU.RecordedHQ != null) continue;
                    if (FastMath.InRange(scanPos, afU.GlobalPosition(), maxRadarRange))
                        DetectorManager.RequestRadarCheck(__instance, afU, afU);
                }
            }
        }

        [HarmonyPatch(typeof(UnitMapIcon), "GetColor")]
        private static class UnitMapIcon_GetColor_Patch
        {
            static void Postfix(UnitMapIcon __instance, ref Color __result)
            {
                if (__instance == null || !(__instance.unit is AC4ArmsFortUnit afU) || !afU.IsNeutralEvil)
                    return;
                bool sel = MapIconSelected != null && MapIconSelected(__instance);
                __result = sel
                    ? NuclearOption.UIStyleSystem.ThemeManager.Active.ColorTheme.MapIconHostileSelected
                    : NuclearOption.UIStyleSystem.ThemeManager.Active.ColorTheme.MapIconHostile;
            }
        }

        [HarmonyPatch(typeof(DynamicMap), nameof(DynamicMap.AddIcon), new[] { typeof(PersistentID) })]
        private static class DynamicMap_AddIcon_Patch
        {
            static bool Prefix(PersistentID id)
            {
                if (UnitRegistry.TryGetUnit(id, out Unit u) && u is Ship && u.GetComponent<AC4MotherwillCarrierHost>() != null)
                    return false;
                return true;
            }
        }

        [HarmonyPatch(typeof(Ship), "CheckShipBuoyancy")]
        private static class Ship_CheckShipBuoyancy_Patch
        {
            static bool Prefix(Ship __instance) => __instance == null || __instance.GetComponent<AC4MotherwillCarrierHost>() == null;
        }

        [HarmonyPatch(typeof(Ship), "ApplyJobResults")]
        private static class Ship_ApplyJobResults_Patch
        {
            static bool Prefix(Ship __instance) => __instance == null || __instance.GetComponent<AC4MotherwillCarrierHost>() == null;
        }

        [HarmonyPatch(typeof(CombatAI), nameof(CombatAI.AnalyzeTarget))]
        private static class CombatAI_AnalyzeTarget_Patch
        {
            static void Postfix(WeaponStation weaponStation, Unit analyzer, TrackingInfo trackingInfo, ref bool waitingForAlliedAttacks, float armorTierOptimism, float targetDistance, float maxRangeMultiplier, ref OpportunityThreat __result)
            {
                if ((AC4NextUnit.ActiveNextUnits.Count == 0 && AC4ArmsFortUnit.ActiveAFs.Count == 0) || trackingInfo == null || weaponStation == null || weaponStation.Cargo)
                    return;
                if (!trackingInfo.TryGetUnit(out Unit target) || !IsHostileModBossOrNext(analyzer, target))
                    return;

                WeaponInfo wi = weaponStation.WeaponInfo;
                if (wi == null)
                    return;

                bool isAf = target is AC4ArmsFortUnit;
                if (!isAf && (wi.nuclear || wi.targetRequirements.maxAltitude < 2f))
                    return;

                float dist = targetDistance >= 0f
                    ? targetDistance
                    : FastMath.Distance(analyzer.GlobalPosition(), trackingInfo.GetPosition());
                float maxR = wi.targetRequirements.maxRange * Mathf.Max(maxRangeMultiplier, 1f);
                if (dist > maxR || dist < wi.targetRequirements.minRange)
                    return;

                if (isAf)
                {
                    float afAlt = target is AC4ArmsFortUnit afU && afU.Def != null ? afU.Def.CruiseAlt : 0f;
                    if (afAlt > 50f && wi.targetRequirements.maxAltitude < 50f)
                        return;
                    float distFactor = Mathf.Lerp(1f, 0.28f, Mathf.Clamp01(dist / Mathf.Max(maxR, 200f)));
                    float mult = wi.nuclear ? 220f : (wi.bomb ? 110f : 85f);
                    float opp = Mathf.Max(__result.opportunity, 45f) * mult * distFactor;
                    float thr = Mathf.Max(__result.threat, 60f) * 16f;
                    __result = new OpportunityThreat(opp, thr);
                    waitingForAlliedAttacks = false;
                    return;
                }

                bool isPlayerNext = target == AC4Session.PlayerUnit;

                if (IsGroundOrNaval(analyzer))
                {
                    if (wi.armorTierEffectiveness + armorTierOptimism + 1f < target.definition.armorTier)
                        return;

                    float distFactor = Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(dist / Mathf.Max(maxR, 100f)));
                    float opp = Mathf.Max(__result.opportunity, 40f) * (isPlayerNext ? 250f : 65f) * distFactor;
                    float thr = Mathf.Max(__result.threat, 50f) * (isPlayerNext ? 25f : 12f);
                    __result = new OpportunityThreat(opp, thr);
                    waitingForAlliedAttacks = false;
                    return;
                }

                if (analyzer is Aircraft)
                {
                    bool usableFighterGun = wi.gun && wi.boresight;
                    bool usableA2A = wi.missile && !wi.bomb && wi.targetRequirements.maxAltitude >= 500f && wi.targetRequirements.minAltitude <= 1500f;
                    if (!usableFighterGun && !usableA2A)
                        return;

                    float distFactor = Mathf.Lerp(1f, 0.15f, Mathf.Clamp01(dist / Mathf.Max(maxR, 500f)));
                    float roleWeight = usableFighterGun
                        ? (dist < 2800f ? 2.2f : 0.75f)
                        : (dist > 1500f ? 1.8f : 0.85f);

                    float baseOpp = __result.opportunity > 0f ? __result.opportunity : 20f;
                    float opp = Mathf.Max(baseOpp * (isPlayerNext ? 10f : 8f), 32f) * distFactor * roleWeight;
                    float thr = Mathf.Max(__result.threat, 15f) * 4f + 10f;
                    __result = new OpportunityThreat(opp, thr);
                    waitingForAlliedAttacks = false;
                }
            }
        }

        [HarmonyPatch(typeof(CombatAI), nameof(CombatAI.ChooseHQTarget))]
        private static class CombatAI_ChooseHQTarget_Patch
        {
            static void Postfix(Unit searcher, List<WeaponStation> stationList, ref CombatAI.TargetSearchResults __result)
            {
                var nextUnits = AC4NextUnit.ActiveNextUnits;
                var afUnits = AC4ArmsFortUnit.ActiveAFs;
                if ((nextUnits.Count == 0 && afUnits.Count == 0) || searcher == null || stationList == null || stationList.Count == 0)
                    return;
                FactionHQ hq = searcher.NetworkHQ ?? searcher.MapHQ;
                if (hq == null) return;

                bool isGroundNaval = IsGroundOrNaval(searcher);
                bool isAircraft = searcher is Aircraft;
                if (!isGroundNaval && !isAircraft)
                    return;

                float maxStationRange = 0f;
                for (int i = 0; i < stationList.Count; i++)
                {
                    WeaponStation st = stationList[i];
                    if (st == null || st.Ammo <= 0 || st.Cargo || st.WeaponInfo == null) continue;
                    float r = st.WeaponInfo.targetRequirements.maxRange;
                    if (r > maxStationRange) maxStationRange = r;
                }
                if (maxStationRange <= 0f) return;

                float searchCap = isGroundNaval ? Mathf.Max(maxStationRange * 1.45f, 8000f) : 45000f;
                GlobalPosition searcherPos = searcher.GlobalPosition();

                Unit bestTarget = null;
                WeaponStation bestStation = null;
                float bestScore = 0f;
                float bestOpp = 0f;

                for (int n = 0; n < nextUnits.Count + afUnits.Count; n++)
                {
                    Unit cand = n < nextUnits.Count ? (Unit)nextUnits[n] : afUnits[n - nextUnits.Count];
                    if (!IsHostileModBossOrNext(searcher, cand))
                        continue;

                    if (!FastMath.InRange(searcherPos, cand.GlobalPosition(), searchCap))
                        continue;

                    TrackingInfo track = hq.GetTrackingData(cand.persistentID);
                    if (track == null)
                        continue;

                    float dist = FastMath.Distance(track.GetPosition(), searcherPos);
                    if (isAircraft && dist > 45000f && __result.target != null)
                        continue;

                    bool isAf = cand is AC4ArmsFortUnit;
                    for (int i = 0; i < stationList.Count; i++)
                    {
                        WeaponStation st = stationList[i];
                        if (st == null || st.Ammo <= 0 || st.Cargo || st.WeaponInfo == null)
                            continue;
                        if (!isAf && st.WeaponInfo.nuclear)
                            continue;
                        if (dist > st.WeaponInfo.targetRequirements.maxRange * (isGroundNaval ? 1.35f : 1.5f))
                            continue;
                        if (st.WeaponInfo.energy && searcher.GetPowerSupply().GetCharge() < 0.4f)
                            continue;

                        OpportunityThreat ot = CombatAI.AnalyzeTarget(st, searcher, track, out _, 0f, dist, isGroundNaval ? 1.25f : 1.5f);
                        float score = ot.opportunity * (1f + ot.threat) / Mathf.Max(dist, 50f);
                        if (isAf) score *= 0.85f;
                        if (dist > st.WeaponInfo.targetRequirements.maxRange * 1.2f)
                            score *= 0.35f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestOpp = ot.opportunity;
                            bestStation = st;
                            bestTarget = cand;
                        }
                    }
                }

                if (bestTarget != null && bestStation != null && (isGroundNaval || bestOpp > 0f))
                {
                    __result = new CombatAI.TargetSearchResults(bestTarget, bestStation, Mathf.Max(bestOpp, 100f), false, false);
                }
            }
        }

        [HarmonyPatch(typeof(Turret), "ChooseTarget")]
        private static class Turret_ChooseTarget_Patch
        {
            static void Prefix(Turret __instance)
            {
                var nextUnits = AC4NextUnit.ActiveNextUnits;
                var afUnits = AC4ArmsFortUnit.ActiveAFs;
                if (nextUnits.Count == 0 && afUnits.Count == 0) return;
                if ((TurretOnlyDefensive != null && TurretOnlyDefensive(__instance)) || (TurretDisabled != null && TurretDisabled(__instance)))
                    return;
                if (TurretAttachedUnit == null || TurretPotentialTargets == null || TurretWeaponStations == null)
                    return;

                Unit attached = TurretAttachedUnit(__instance);
                if (!IsGroundOrNaval(attached))
                    return;
                FactionHQ hq = attached.NetworkHQ ?? attached.MapHQ;
                if (hq == null) return;

                List<Unit> potential = TurretPotentialTargets(__instance);
                WeaponStation[] stations = TurretWeaponStations(__instance);
                if (potential == null || stations == null || stations.Length == 0 || stations[0] == null || stations[0].WeaponInfo == null)
                    return;

                float maxR = stations[0].WeaponInfo.targetRequirements.maxRange * 1.25f;
                float maxRSqr = maxR * maxR;
                FiringCone[] cones = TurretFiringCones != null ? TurretFiringCones(__instance) : null;
                Vector3 turretPos = __instance.transform.position;

                for (int i = 0; i < nextUnits.Count + afUnits.Count; i++)
                {
                    Unit cand = i < nextUnits.Count ? (Unit)nextUnits[i] : afUnits[i - nextUnits.Count];
                    if (!IsHostileModBossOrNext(attached, cand) || potential.Contains(cand))
                        continue;

                    Vector3 aimPt = cand is AC4ArmsFortUnit afU ? afU.GetBestSubPartAimPoint(turretPos) : cand.transform.position;
                    Vector3 targetVec = aimPt - turretPos;
                    if (targetVec.sqrMagnitude > maxRSqr)
                        continue;
                    if (hq.GetTrackingData(cand.persistentID) == null)
                        continue;
                    if (cones != null && cones.Length > 0 && !FiringConeChecker.VectorWithinFiringCones(cones, targetVec, out _))
                        continue;

                    potential.Add(cand);
                }
            }
        }

        [HarmonyPatch(typeof(FireControl), "DistributeTurretTargets")]
        private static class FireControl_DistributeTurretTargets_Patch
        {
            static void Postfix(FireControl __instance)
            {
                var nextUnits = AC4NextUnit.ActiveNextUnits;
                var afUnits = AC4ArmsFortUnit.ActiveAFs;
                if ((nextUnits.Count == 0 && afUnits.Count == 0) || FcAttachedUnit == null || FcRadar == null || FcAvailableTurrets == null)
                    return;

                Unit attached = FcAttachedUnit(__instance);
                if (!IsGroundOrNaval(attached))
                    return;
                FactionHQ hq = attached.NetworkHQ ?? attached.MapHQ;
                if (hq == null) return;

                TargetDetector radar = FcRadar(__instance);
                List<Turret> turrets = FcAvailableTurrets(__instance);
                if (radar == null || turrets == null || turrets.Count == 0)
                    return;

                GlobalPosition attPos = attached.GlobalPosition();
                Unit chosenTarget = null;
                float bestDist = float.MaxValue;
                for (int i = 0; i < nextUnits.Count + afUnits.Count; i++)
                {
                    Unit cand = i < nextUnits.Count ? (Unit)nextUnits[i] : afUnits[i - nextUnits.Count];
                    if (!IsHostileModBossOrNext(attached, cand))
                        continue;
                    bool detected = radar.detectedTargets != null && radar.detectedTargets.Contains(cand);
                    if (!detected && hq.GetTrackingData(cand.persistentID) == null)
                        continue;
                    float d = FastMath.Distance(attPos, cand.GlobalPosition());
                    if (cand == AC4Session.PlayerUnit) d *= 0.25f;
                    else if (cand is AC4ArmsFortUnit) d *= 0.55f;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        chosenTarget = cand;
                    }
                }
                if (chosenTarget == null)
                    return;

                float trueDist = FastMath.Distance(attPos, chosenTarget.GlobalPosition());
                for (int i = 0; i < turrets.Count; i++)
                {
                    Turret t = turrets[i];
                    if (t == null) continue;
                    WeaponStation[] stations = t.GetWeaponStations();
                    if (stations != null && stations.Length > 0 && stations[0] != null && stations[0].WeaponInfo != null)
                    {
                        float maxR = stations[0].WeaponInfo.targetRequirements.maxRange * 1.25f;
                        if (trueDist <= maxR)
                            t.SetTargetFromController(chosenTarget);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(ShipAI), "AssessHQTargets")]
        private static class ShipAI_AssessHQTargets_Patch
        {
            static void Postfix(ShipAI __instance)
            {
                var nextUnits = AC4NextUnit.ActiveNextUnits;
                var afUnits = AC4ArmsFortUnit.ActiveAFs;
                if ((nextUnits.Count == 0 && afUnits.Count == 0) || ShipAiShip == null)
                    return;

                Ship ship = ShipAiShip(__instance);
                if (ship == null || ship.disabled)
                    return;
                FactionHQ hq = ship.NetworkHQ ?? ship.MapHQ;
                if (hq == null) return;

                GlobalPosition shipPos = ship.GlobalPosition();
                Unit chosenTarget = null;
                float bestScore = 0f;
                for (int i = 0; i < nextUnits.Count + afUnits.Count; i++)
                {
                    Unit cand = i < nextUnits.Count ? (Unit)nextUnits[i] : afUnits[i - nextUnits.Count];
                    if (!IsHostileModBossOrNext(ship, cand)) continue;
                    if (hq.GetTrackingData(cand.persistentID) == null) continue;
                    float d = Mathf.Max(100f, FastMath.Distance(shipPos, cand.GlobalPosition()));
                    float score = (cand == AC4Session.PlayerUnit ? 200000f : (cand is AC4ArmsFortUnit ? 140000f : 60000f)) / d;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        chosenTarget = cand;
                    }
                }
                if (chosenTarget == null)
                    return;

                for (int i = 0; i < ship.weaponStations.Count; i++)
                {
                    WeaponStation st = ship.weaponStations[i];
                    if (st != null && st.Ammo > 0 && st.WeaponInfo != null && (chosenTarget is AC4ArmsFortUnit || st.WeaponInfo.targetRequirements.maxAltitude >= 2f))
                    {
                        if (ShipAiTarget != null) ShipAiTarget(__instance) = chosenTarget;
                        if (ShipAiPriority != null) ShipAiPriority(__instance) = 100000f;
                        return;
                    }
                }
            }
        }

        // =====================================================================
        // 3. MAIN MENU "AC4 GARAGE" BUTTON INJECTION
        // =====================================================================

        [HarmonyPatch(typeof(MainMenu), "Start")]
        private static class MainMenu_Start_Patch
        {
            static void Postfix(MainMenu __instance)
            {
                try
                {
                    Button missionsBtn = MainMenuMissionsBtn?.GetValue(__instance) as Button;
                    if (missionsBtn == null || missionsBtn.transform.parent == null)
                        return;

                    Transform parent = missionsBtn.transform.parent;
                    if (parent.Find("AC4NO-Garage") != null)
                        return;

                    GameObject btnObj = UnityEngine.Object.Instantiate(missionsBtn.gameObject, parent);
                    btnObj.name = "AC4NO-Garage";
                    btnObj.transform.SetSiblingIndex(missionsBtn.transform.GetSiblingIndex() + 1);

                    Button btn = btnObj.GetComponent<Button>();
                    btn.onClick = new Button.ButtonClickedEvent();
                    btn.onClick.AddListener(new UnityAction(() => AC4GarageUI.Toggle()));

                    // Remove any localization components so our custom label persists
                    MonoBehaviour[] monos = btnObj.GetComponentsInChildren<MonoBehaviour>(true);
                    for (int i = 0; i < monos.Length; i++)
                    {
                        MonoBehaviour m = monos[i];
                        if (m == null) continue;
                        string typeName = m.GetType().Name;
                        if (typeName.IndexOf("Locali", StringComparison.OrdinalIgnoreCase) >= 0)
                            UnityEngine.Object.Destroy(m);
                        else if (typeName.IndexOf("TMP_Text", StringComparison.OrdinalIgnoreCase) >= 0
                              || typeName.IndexOf("TextMeshPro", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            PropertyInfo textProp = m.GetType().GetProperty("text");
                            textProp?.SetValue(m, "AC4 GARAGE");
                        }
                    }

                    Text[] legacyTexts = btnObj.GetComponentsInChildren<Text>(true);
                    for (int i = 0; i < legacyTexts.Length; i++)
                        legacyTexts[i].text = "AC4 GARAGE";

                    AC4Plugin.Log?.LogInfo("AC4 Main Menu 'AC4 GARAGE' button injected cleanly.");
                }
                catch (Exception ex)
                {
                    AC4Plugin.Log?.LogWarning($"AC4 Main Menu button injection skipped: {ex.Message}");
                }
            }
        }

        // =====================================================================
        // 4. OPTIONAL RUNTIME COMPATIBILITY WITH NOAcesHigh (ACES HIGH)
        // =====================================================================

        private static bool _acesCompatActive;
        private static Assembly _acesAsm;
        private static MethodInfo _acesAddThreat;
        private static MethodInfo _acesPickSquadron;
        private static MethodInfo _acesSpawnAt;
        private static MethodInfo _acesRegister;
        private static MethodInfo _acesAnnounceLaunch;
        private static MethodInfo _acesSpawnRest;
        private static MethodInfo _acesEncounterOf;
        private static MethodInfo _acesIsAce;
        private static MethodInfo _acesFlatForward;
        private static PropertyInfo _acesPluginInstance;
        private static FieldInfo _acesFieldActive;
        private static FieldInfo _acesFieldCount;
        private static FieldInfo _acesFormationBreakKm;

        public static void ApplyOptionalCompat(Harmony harmony)
        {
            if (harmony == null || _acesCompatActive)
                return;

            try
            {
                _acesAsm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, "NOAcesHigh", StringComparison.OrdinalIgnoreCase));
                if (_acesAsm == null)
                    return;

                Type sessionType = _acesAsm.GetType("NOAcesHigh.Session");
                Type spawnerType = _acesAsm.GetType("NOAcesHigh.AceSpawner");
                Type encType = _acesAsm.GetType("NOAcesHigh.Encounters");
                Type patchesType = _acesAsm.GetType("NOAcesHigh.Patches");
                Type formsType = _acesAsm.GetType("NOAcesHigh.Formations");
                Type pluginType = _acesAsm.GetType("NOAcesHigh.Plugin");

                if (sessionType == null || spawnerType == null || encType == null || patchesType == null)
                    return;

                _acesAddThreat = AccessTools.Method(encType, "AddThreat");
                _acesPickSquadron = AccessTools.Method(encType, "PickSquadron");
                _acesSpawnAt = AccessTools.Method(spawnerType, "SpawnAt");
                _acesRegister = AccessTools.Method(encType, "Register");
                _acesAnnounceLaunch = AccessTools.Method(encType, "AnnounceLaunch");
                _acesSpawnRest = AccessTools.Method(encType, "SpawnRest");
                _acesEncounterOf = AccessTools.Method(encType, "EncounterOf");
                _acesIsAce = AccessTools.Method(encType, "IsAce", new[] { typeof(Unit) });
                _acesFlatForward = formsType != null ? AccessTools.Method(formsType, "FlatForward") : null;
                _acesPluginInstance = pluginType != null ? AccessTools.Property(pluginType, "Instance") : null;
                _acesFieldActive = AccessTools.Field(encType, "_active");
                _acesFieldCount = AccessTools.Field(encType, "_count");
                _acesFormationBreakKm = pluginType != null ? AccessTools.Field(pluginType, "FormationBreakKm") : null;

                MethodInfo mFlyingPlayers = AccessTools.Method(sessionType, "FlyingPlayers");
                if (mFlyingPlayers != null)
                    harmony.Patch(mFlyingPlayers, postfix: new HarmonyMethod(typeof(AC4TargetingPatches), nameof(AcesFlyingPlayersPostfix)));

                if (_acesSpawnAt != null)
                    harmony.Patch(_acesSpawnAt, prefix: new HarmonyMethod(typeof(AC4TargetingPatches), nameof(AcesSpawnAtPrefix)));

                MethodInfo mLaunch = AccessTools.Method(encType, "Launch");
                if (mLaunch != null)
                    harmony.Patch(mLaunch, prefix: new HarmonyMethod(typeof(AC4TargetingPatches), nameof(AcesLaunchPrefix)));

                MethodInfo mPickTarget = AccessTools.Method(encType, "PickTarget");
                if (mPickTarget != null)
                    harmony.Patch(mPickTarget, prefix: new HarmonyMethod(typeof(AC4TargetingPatches), nameof(AcesPickTargetPrefix)));

                MethodInfo mFormGoal = AccessTools.Method(encType, "TryGetFormationGoal");
                if (mFormGoal != null)
                    harmony.Patch(mFormGoal, postfix: new HarmonyMethod(typeof(AC4TargetingPatches), nameof(AcesTryGetFormationGoalPostfix)));

                MethodInfo mFormBreak = AccessTools.Method(encType, "CheckFormationBreak");
                if (mFormBreak != null)
                    harmony.Patch(mFormBreak, postfix: new HarmonyMethod(typeof(AC4TargetingPatches), nameof(AcesCheckFormationBreakPostfix)));

                MethodInfo mChooseHQ = AccessTools.Method(patchesType, "ChooseHQTargetPostfix");
                if (mChooseHQ != null)
                    harmony.Patch(mChooseHQ, postfix: new HarmonyMethod(typeof(AC4TargetingPatches), nameof(AcesChooseHQTargetPostfix)));

                _acesCompatActive = true;
                AC4Plugin.Log?.LogInfo("AC4 x NOAcesHigh compatibility hooks registered.");
            }
            catch (Exception ex)
            {
                AC4Plugin.Log?.LogWarning($"NOAcesHigh compatibility setup skipped: {ex.Message}");
            }
        }

        public static void NotifyAcesHighKill(Unit victim, FactionHQ killerHQ)
        {
            if (!_acesCompatActive || _acesAddThreat == null || victim == null || killerHQ == null)
                return;
            if (!AC4Session.IsPiloting || AC4Session.PlayerUnit == null || victim.NetworkHQ == killerHQ)
                return;

            try
            {
                GameManager.GetLocalPlayer(out Player lp);
                float amount = Mathf.Max((victim.definition != null ? victim.definition.value : 40f) * 0.35f, 15f);
                _acesAddThreat.Invoke(null, new object[] { killerHQ, lp, amount, $"AC4 NEXT destroyed {victim.unitName}" });
            }
            catch { }
        }

        private static void AcesFlyingPlayersPostfix(FactionHQ hq, ref Player[] __result)
        {
            if (!AC4Session.IsPiloting || AC4Session.PlayerUnit == null || AC4Session.PlayerUnit.disabled)
                return;
            if (hq == null || hq != AC4Session.PlayerFaction)
                return;
            if (!GameManager.GetLocalPlayer(out Player lp) || lp == null)
                return;

            if (__result == null)
            {
                __result = new[] { lp };
                return;
            }
            for (int i = 0; i < __result.Length; i++)
            {
                if (__result[i] == lp) return;
            }
            var merged = new Player[__result.Length + 1];
            Array.Copy(__result, merged, __result.Length);
            merged[__result.Length] = lp;
            __result = merged;
        }

        private static bool AcesPickTargetPrefix(FactionHQ hq, object near, ref Player __result)
        {
            if (near == null || !AC4Session.IsPiloting || AC4Session.PlayerUnit == null || AC4Session.PlayerUnit.disabled)
                return true;
            if (hq != AC4Session.PlayerFaction)
                return true;
            if (GameManager.GetLocalPlayer(out Player lp) && lp != null && lp.Aircraft == null)
            {
                __result = lp;
                return false;
            }
            return true;
        }

        private static void AcesSpawnAtPrefix(ref GlobalPosition anchor, ref Player targetPlayer, FactionHQ targetHQ)
        {
            if (!AC4Session.IsPiloting || AC4Session.PlayerUnit == null || AC4Session.PlayerUnit.disabled)
                return;
            if (targetHQ != AC4Session.PlayerFaction)
                return;

            anchor = AC4Session.PlayerUnit.transform.GlobalPosition();
            if (targetPlayer == null && GameManager.GetLocalPlayer(out Player lp) && lp != null)
                targetPlayer = lp;
        }

        private static float _lastAceSquadSpawnTime = -99f;

        private static bool AcesLaunchPrefix(Aircraft target, FactionHQ targetHQ, object chosen, float? distance, float? speed, bool skipIntro, List<Aircraft> units, bool huntAny, ref object __result)
        {
            if (AC4Session.IsPiloting && AC4Session.PlayerUnit != null && !AC4Session.PlayerUnit.disabled
                && chosen == null && targetHQ != null && targetHQ == AC4Session.PlayerFaction
                && (Time.unscaledTime - _lastAceSquadSpawnTime) >= 75f)
            {
                float chance = AC4EnemyManager.CurrentDifficulty >= AC4Difficulty.Raven ? 0.32f : 0.22f;
                if (UnityEngine.Random.value < chance)
                {
                    _lastAceSquadSpawnTime = Time.unscaledTime;
                    int sqSize = AC4EnemyManager.CurrentDifficulty >= AC4Difficulty.Raven ? UnityEngine.Random.Range(3, 5) : UnityEngine.Random.Range(2, 4);
                    AC4EnemyManager.SpawnAceSquadron(null, sqSize);
                }
            }

            if (target != null || !AC4Session.IsPiloting || AC4Session.PlayerUnit == null || AC4Session.PlayerUnit.disabled)
                return true;
            if (targetHQ == null || targetHQ != AC4Session.PlayerFaction)
                return true;
            if (_acesPickSquadron == null || _acesSpawnAt == null || _acesRegister == null || _acesFieldCount == null)
                return true;

            try
            {
                Type factionsType = _acesAsm.GetType("NOAcesHigh.Factions");
                MethodInfo mOpp = factionsType != null ? AccessTools.Method(factionsType, "Opponent") : null;
                FactionHQ enemyHQ = mOpp != null ? mOpp.Invoke(null, new object[] { targetHQ }) as FactionHQ : null;
                object def = chosen ?? (enemyHQ != null ? _acesPickSquadron.Invoke(null, new object[] { enemyHQ }) : null);
                if (def == null)
                    return true;

                int count = (int)_acesFieldCount.GetValue(null);
                GameManager.GetLocalPlayer(out Player lp);
                GlobalPosition anchor = AC4Session.PlayerUnit.transform.GlobalPosition();

                object enc = _acesSpawnAt.Invoke(null, new object[] { def, anchor, lp, targetHQ, count, distance, speed, true });
                if (enc == null)
                    return true;

                Type encObjType = enc.GetType();
                AccessTools.Field(encObjType, "SkipIntro")?.SetValue(enc, skipIntro);
                AccessTools.Field(encObjType, "HuntAny")?.SetValue(enc, huntAny);
                if (units != null)
                {
                    if (AccessTools.Field(encObjType, "TargetUnits")?.GetValue(enc) is List<Aircraft> tList)
                        tList.AddRange(units);
                }

                _acesFieldActive?.SetValue(null, enc);
                _acesFieldCount?.SetValue(null, count + 1);

                if (AccessTools.Field(encObjType, "Members")?.GetValue(enc) is IEnumerable members)
                {
                    foreach (object m in members.Cast<object>().ToList())
                        _acesRegister.Invoke(null, new object[] { enc, m });
                }

                var sw = System.Diagnostics.Stopwatch.StartNew();
                bool hasPending = false;
                if (AccessTools.Field(encObjType, "PendingSpawns")?.GetValue(enc) is ICollection pending && pending.Count > 0)
                    hasPending = true;

                if (hasPending && _acesSpawnRest != null && _acesPluginInstance != null)
                {
                    MonoBehaviour pluginHost = _acesPluginInstance.GetValue(null) as MonoBehaviour;
                    Action onDone = () => { try { _acesAnnounceLaunch?.Invoke(null, new object[] { enc, sw }); } catch { } };
                    if (pluginHost != null && _acesSpawnRest.Invoke(null, new object[] { enc, onDone }) is IEnumerator co)
                        pluginHost.StartCoroutine(co);
                }
                else
                {
                    _acesAnnounceLaunch?.Invoke(null, new object[] { enc, sw });
                }

                __result = enc;
                return false;
            }
            catch (Exception ex)
            {
                AC4Plugin.Log?.LogWarning($"AC4 x NOAcesHigh Launch prefix fallback: {ex.Message}");
                return true;
            }
        }

        private static void AcesTryGetFormationGoalPostfix(Aircraft lead, ref Vector3 goal, ref bool __result)
        {
            if (__result || lead == null || _acesEncounterOf == null)
                return;
            if (!AC4Session.IsPiloting || AC4Session.PlayerUnit == null || AC4Session.PlayerUnit.disabled)
                return;

            try
            {
                object enc = _acesEncounterOf.Invoke(null, new object[] { lead });
                if (enc == null) return;
                Type t = enc.GetType();
                if ((bool)(AccessTools.Field(t, "Ended")?.GetValue(enc) ?? true)) return;
                if (!(bool)(AccessTools.Field(t, "FormationHeld")?.GetValue(enc) ?? false)) return;

                goal = AC4Session.PlayerUnit.transform.position;
                __result = true;
            }
            catch { }
        }

        private static void AcesCheckFormationBreakPostfix(object enc)
        {
            if (enc == null || !AC4Session.IsPiloting || AC4Session.PlayerUnit == null || AC4Session.PlayerUnit.disabled)
                return;

            try
            {
                Type t = enc.GetType();
                FieldInfo fHeld = AccessTools.Field(t, "FormationHeld");
                if (fHeld == null || !(bool)fHeld.GetValue(enc))
                    return;

                float breakRange = 18000f;
                if (_acesFormationBreakKm?.GetValue(null) is object cfg)
                {
                    PropertyInfo valProp = cfg.GetType().GetProperty("Value");
                    if (valProp != null)
                        breakRange = Convert.ToSingle(valProp.GetValue(cfg)) * 1000f;
                }

                IEnumerable members = AccessTools.Field(t, "Members")?.GetValue(enc) as IEnumerable;
                if (members == null) return;

                GlobalPosition playerPos = AC4Session.PlayerUnit.GlobalPosition();
                bool inRange = false;
                foreach (object m in members)
                {
                    if (m == null) continue;
                    Type mt = m.GetType();
                    bool alive = (bool)(AccessTools.Field(mt, "Alive")?.GetValue(m) ?? false);
                    Aircraft ac = AccessTools.Field(mt, "Aircraft")?.GetValue(m) as Aircraft;
                    if (!alive || ac == null || ac.disabled) continue;

                    if (FastMath.Distance(ac.GlobalPosition(), playerPos) < breakRange)
                    {
                        inRange = true;
                        break;
                    }
                }

                if (inRange)
                {
                    fHeld.SetValue(enc, false);
                    AccessTools.Field(t, "BrokeAt")?.SetValue(enc, Time.time);
                    object lead = AccessTools.Property(t, "LeadMember")?.GetValue(enc);
                    Aircraft leadAc = lead != null ? AccessTools.Field(lead.GetType(), "Aircraft")?.GetValue(lead) as Aircraft : null;
                    Vector3 brkDir = Vector3.forward;
                    if (leadAc != null && _acesFlatForward != null)
                        brkDir = (Vector3)_acesFlatForward.Invoke(null, new object[] { leadAc, leadAc.transform.forward });
                    AccessTools.Field(t, "BreakHeading")?.SetValue(enc, brkDir);
                }
            }
            catch { }
        }

        private static void AcesChooseHQTargetPostfix(Unit searcher, List<WeaponStation> stationList, ref CombatAI.TargetSearchResults __result)
        {
            if (searcher == null || stationList == null || _acesIsAce == null)
                return;
            if (!AC4Session.IsPiloting || AC4Session.PlayerUnit == null || AC4Session.PlayerUnit.disabled)
                return;
            if (searcher.NetworkHQ == null || searcher.NetworkHQ == AC4Session.PlayerFaction)
                return;

            try
            {
                if (!(bool)_acesIsAce.Invoke(null, new object[] { searcher }))
                    return;

                FactionHQ hq = searcher.NetworkHQ;
                TrackingInfo track = hq.GetTrackingData(AC4Session.PlayerUnit.persistentID);
                if (track == null)
                    return;

                float dist = FastMath.Distance(track.GetPosition(), searcher.GlobalPosition());
                WeaponStation bestStation = null;
                float bestOpp = 0f;
                for (int i = 0; i < stationList.Count; i++)
                {
                    WeaponStation st = stationList[i];
                    if (st == null || st.Ammo <= 0 || st.Cargo) continue;
                    OpportunityThreat ot = CombatAI.AnalyzeTarget(st, searcher, track, out _, 0f, dist, 1.5f);
                    if (ot.opportunity > bestOpp)
                    {
                        bestOpp = ot.opportunity;
                        bestStation = st;
                    }
                }

                if (bestStation != null)
                    __result = new CombatAI.TargetSearchResults(AC4Session.PlayerUnit, bestStation, Mathf.Max(bestOpp, 150f), __result.outOfAmmo, false);
            }
            catch { }
        }
    }
}
