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
        private static readonly FieldInfo AimCurrentTarget = AccessTools.Field(typeof(AimSolver), "currentTarget");
        private static readonly FieldInfo AimAttachedUnit = AccessTools.Field(typeof(AimSolver), "attachedUnit");
        private static readonly FieldInfo AimFiringTransform = AccessTools.Field(typeof(AimSolver), "firingTransform");
        private static readonly FieldInfo AimWeaponInfo = AccessTools.Field(typeof(AimSolver), "weaponInfo");

        private static readonly FieldInfo TurretAttachedUnit = AccessTools.Field(typeof(Turret), "attachedUnit");
        private static readonly FieldInfo TurretPotentialTargets = AccessTools.Field(typeof(Turret), "potentialTargets");
        private static readonly FieldInfo TurretFiringCones = AccessTools.Field(typeof(Turret), "firingCones");
        private static readonly FieldInfo TurretWeaponStations = AccessTools.Field(typeof(Turret), "weaponStations");
        private static readonly FieldInfo TurretOnlyDefensive = AccessTools.Field(typeof(Turret), "onlyDefensive");
        private static readonly FieldInfo TurretDisabled = AccessTools.Field(typeof(Turret), "disabled");

        private static readonly FieldInfo FcAttachedUnit = AccessTools.Field(typeof(FireControl), "attachedUnit");
        private static readonly FieldInfo FcRadar = AccessTools.Field(typeof(FireControl), "radar");
        private static readonly FieldInfo FcAvailableTurrets = AccessTools.Field(typeof(FireControl), "availableTurrets");

        private static readonly FieldInfo ShipAiShip = AccessTools.Field(typeof(ShipAI), "ship");
        private static readonly FieldInfo ShipAiTarget = AccessTools.Field(typeof(ShipAI), "currentTarget");
        private static readonly FieldInfo ShipAiPriority = AccessTools.Field(typeof(ShipAI), "currentTargetPriority");

        private static readonly FieldInfo DetectorAttachedUnit = AccessTools.Field(typeof(TargetDetector), "attachedUnit");
        private static readonly FieldInfo DetectorScanner = AccessTools.Field(typeof(TargetDetector), "scanner");
        private static readonly FieldInfo DetectorVisualRange = AccessTools.Field(typeof(TargetDetector), "visualRange");
        private static readonly FieldInfo DetectorDetectedTargets = AccessTools.Field(typeof(TargetDetector), "detectedTargets");

        private static readonly FieldInfo PilotCurrentTarget = AccessTools.Field(typeof(AIPilotCombatModes), "currentTarget");
        private static readonly FieldInfo PilotCurrentWeaponInfo = AccessTools.Field(typeof(AIPilotCombatModes), "currentWeaponInfo");
        private static readonly FieldInfo PilotAircraft = AccessTools.Field(typeof(PilotBaseState), "aircraft");
        private static readonly FieldInfo PilotDestination = AccessTools.Field(typeof(PilotBaseState), "destination");
        private static readonly FieldInfo PilotAimTargetVel = AccessTools.Field(typeof(AIPilotCombatModes), "aimTargetVel");
        private static readonly FieldInfo PilotTargetVel = AccessTools.Field(typeof(AIPilotCombatModes), "targetVel");
        private static readonly FieldInfo PilotLastGunFiredTime = AccessTools.Field(typeof(AIPilotCombatModes), "lastGunFiredTime");
        private static readonly FieldInfo PilotField = AccessTools.Field(typeof(PilotBaseState), "pilot");

        private static readonly FieldInfo MainMenuMissionsBtn = AccessTools.Field(typeof(MainMenu), "missionsButton");

        private static bool IsHostileNext(Unit analyzer, Unit candidate)
        {
            return candidate is AC4NextUnit ac
                && !ac.disabled
                && analyzer != null
                && analyzer.NetworkHQ != null
                && ac.NetworkHQ != null
                && analyzer.NetworkHQ != ac.NetworkHQ;
        }

        private static IEnumerable<AC4NextUnit> EnumerateLiveNextUnits()
        {
            if (AC4Session.PlayerUnit != null && !AC4Session.PlayerUnit.disabled)
                yield return AC4Session.PlayerUnit;
            var enemies = AC4EnemyManager.ActiveEnemies;
            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    var ai = enemies[i];
                    if (ai == null) continue;
                    var u = ai.GetComponent<AC4NextUnit>();
                    if (u != null && !u.disabled)
                        yield return u;
                }
            }
        }

        private static bool IsGroundOrNaval(Unit u)
        {
            if (u == null) return false;
            return !(u is Aircraft) && !(u is Missile) && !(u is AC4NextUnit);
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
                    projSpeed += Vector3.Dot(muzzleRB.velocity, gun.transform.forward);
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
            }
        }

        [HarmonyPatch(typeof(AimSolver), nameof(AimSolver.GetAimVector))]
        private static class AimSolver_GetAimVector_Patch
        {
            static void Postfix(AimSolver __instance, ref float targetRange, ref Vector3 __result)
            {
                Unit currentTarget = AimCurrentTarget?.GetValue(__instance) as Unit;
                if (!(currentTarget is AC4NextUnit ac) || ac.disabled)
                    return;

                Transform firingTransform = AimFiringTransform?.GetValue(__instance) as Transform;
                WeaponInfo weaponInfo = AimWeaponInfo?.GetValue(__instance) as WeaponInfo;
                if (firingTransform == null || weaponInfo == null)
                    return;

                Unit attachedUnit = AimAttachedUnit?.GetValue(__instance) as Unit;
                GlobalPosition fromPos = firingTransform.GlobalPosition();
                GlobalPosition targetPos = (ac.transform.position + Vector3.up * 5.2f).ToGlobalPosition();
                targetRange = FastMath.Distance(targetPos, fromPos);

                Vector3 tVel = AC4FCS.GetUnitVelocity(ac);
                Vector3 sVel = (attachedUnit != null && attachedUnit.speed >= 1f && attachedUnit.rb != null)
                    ? attachedUnit.rb.velocity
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
                if (!__instance.targetID.IsValid)
                    return;
                if (!UnitRegistry.TryGetUnit(__instance.targetID, out Unit target))
                    return;
                if (!(target is AC4NextUnit ac) || ac.disabled)
                    return;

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
                if (PilotCurrentTarget == null || PilotAircraft == null)
                    return;

                Unit currentTarget = PilotCurrentTarget.GetValue(__instance) as Unit;
                if (!(currentTarget is AC4NextUnit ac) || ac.disabled)
                    return;

                Aircraft aircraft = PilotAircraft.GetValue(__instance) as Aircraft;
                WeaponInfo wi = PilotCurrentWeaponInfo?.GetValue(__instance) as WeaponInfo;
                if (aircraft == null || wi == null || aircraft.weaponManager?.currentWeaponStation == null)
                    return;

                Vector3 tVel = AC4FCS.GetUnitVelocity(ac);
                PilotTargetVel?.SetValue(__instance, tVel);
                PilotAimTargetVel?.SetValue(__instance, tVel);

                float dist = Vector3.Distance(ac.transform.position, aircraft.transform.position);
                float projSpeed = Mathf.Max(wi.muzzleVelocity, 300f);
                float t = Mathf.Clamp(dist / projSpeed, 0f, 4f);
                Vector3 leadPos = ac.transform.position + Vector3.up * 5.2f + tVel * t + 0.5f * 9.81f * wi.gravMult * t * t * Vector3.up;
                PilotDestination?.SetValue(__instance, leadPos.ToGlobalPosition());

                Vector3 gunFwd = Vector3.zero;
                foreach (Weapon w in aircraft.weaponManager.currentWeaponStation.Weapons)
                {
                    if (w != null)
                        gunFwd += w.transform.forward;
                }
                if (gunFwd.sqrMagnitude > 0.001f)
                {
                    float aimAngle = Vector3.Angle(gunFwd.normalized, leadPos - aircraft.transform.position);
                    float lastFire = (float)(PilotLastGunFiredTime?.GetValue(__instance) ?? 0f);
                    if (dist < wi.targetRequirements.maxRange * 0.95f && aimAngle < 4.2f && Time.timeSinceLevelLoad - lastFire > wi.fireInterval)
                    {
                        var pilotObj = PilotField?.GetValue(__instance) as Pilot;
                        pilotObj?.Fire();
                        PilotLastGunFiredTime?.SetValue(__instance, Time.timeSinceLevelLoad);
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
                Unit attached = DetectorAttachedUnit?.GetValue(__instance) as Unit;
                if (attached == null || attached.NetworkHQ == null)
                    return;

                Transform scanner = DetectorScanner?.GetValue(__instance) as Transform;
                List<Unit> detected = DetectorDetectedTargets?.GetValue(__instance) as List<Unit>;
                if (scanner == null || detected == null)
                    return;

                float vRange = (float)(DetectorVisualRange?.GetValue(__instance) ?? 5000f);
                float maxDist = Mathf.Max(vRange * 1.4f, 12000f);
                foreach (var nextU in EnumerateLiveNextUnits())
                {
                    if (!IsHostileNext(attached, nextU) || detected.Contains(nextU))
                        continue;
                    if (FastMath.InRange(scanner.GlobalPosition(), nextU.GlobalPosition(), maxDist))
                        DetectorManager.RequestLoSCheck(__instance, nextU);
                }
            }
        }

        [HarmonyPatch(typeof(CombatAI), nameof(CombatAI.AnalyzeTarget))]
        private static class CombatAI_AnalyzeTarget_Patch
        {
            static void Postfix(WeaponStation weaponStation, Unit analyzer, TrackingInfo trackingInfo, float armorTierOptimism, float targetDistance, float maxRangeMultiplier, ref OpportunityThreat __result)
            {
                if (trackingInfo == null || weaponStation == null || weaponStation.Cargo)
                    return;
                if (!trackingInfo.TryGetUnit(out Unit target) || !IsHostileNext(analyzer, target))
                    return;

                WeaponInfo wi = weaponStation.WeaponInfo;
                if (wi == null || wi.nuclear || wi.targetRequirements.maxAltitude < 2f)
                    return;

                float dist = targetDistance >= 0f
                    ? targetDistance
                    : FastMath.Distance(analyzer.GlobalPosition(), trackingInfo.GetPosition());
                float maxR = wi.targetRequirements.maxRange * Mathf.Max(maxRangeMultiplier, 1f);
                if (dist > maxR || dist < wi.targetRequirements.minRange)
                    return;

                bool isPlayerNext = target == AC4Session.PlayerUnit;

                if (IsGroundOrNaval(analyzer))
                {
                    if (wi.armorTierEffectiveness + armorTierOptimism + 1f < target.definition.armorTier)
                        return;

                    float distFactor = Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(dist / Mathf.Max(maxR, 100f)));
                    float opp = Mathf.Max(__result.opportunity, 40f) * (isPlayerNext ? 250f : 65f) * distFactor;
                    float thr = Mathf.Max(__result.threat, 50f) * (isPlayerNext ? 25f : 12f);
                    __result = new OpportunityThreat(opp, thr);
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
                }
            }
        }

        [HarmonyPatch(typeof(CombatAI), nameof(CombatAI.ChooseHQTarget))]
        private static class CombatAI_ChooseHQTarget_Patch
        {
            static void Postfix(Unit searcher, List<WeaponStation> stationList, ref CombatAI.TargetSearchResults __result)
            {
                if (searcher == null || stationList == null || stationList.Count == 0 || searcher.NetworkHQ == null)
                    return;

                bool isGroundNaval = IsGroundOrNaval(searcher);
                bool isAircraft = searcher is Aircraft;
                if (!isGroundNaval && !isAircraft)
                    return;

                AC4NextUnit bestNext = null;
                WeaponStation bestStation = null;
                float bestScore = 0f;
                float bestOpp = 0f;

                foreach (var nextU in EnumerateLiveNextUnits())
                {
                    if (!IsHostileNext(searcher, nextU))
                        continue;

                    TrackingInfo track = searcher.NetworkHQ.GetTrackingData(nextU.persistentID);
                    if (track == null)
                        continue;

                    float dist = FastMath.Distance(track.GetPosition(), searcher.GlobalPosition());
                    if (isAircraft && dist > 42000f && __result.target != null)
                        continue;

                    for (int i = 0; i < stationList.Count; i++)
                    {
                        WeaponStation st = stationList[i];
                        if (st == null || st.Ammo <= 0 || st.Cargo || st.WeaponInfo == null)
                            continue;
                        if (st.WeaponInfo.energy && searcher.GetPowerSupply().GetCharge() < 0.4f)
                            continue;

                        OpportunityThreat ot = CombatAI.AnalyzeTarget(st, searcher, track, 0f, dist, isGroundNaval ? 1.25f : 1.5f);
                        float score = ot.opportunity * (1f + ot.threat) / Mathf.Max(dist, 50f);
                        if (dist > st.WeaponInfo.targetRequirements.maxRange * 1.2f)
                            score *= 0.35f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestOpp = ot.opportunity;
                            bestStation = st;
                            bestNext = nextU;
                        }
                    }
                }

                if (bestNext != null && bestStation != null && (isGroundNaval || bestOpp > 0f))
                {
                    __result = new CombatAI.TargetSearchResults(bestNext, bestStation, Mathf.Max(bestOpp, 100f), false);
                }
            }
        }

        [HarmonyPatch(typeof(Turret), "ChooseTarget")]
        private static class Turret_ChooseTarget_Patch
        {
            static void Prefix(Turret __instance)
            {
                if ((bool)(TurretOnlyDefensive?.GetValue(__instance) ?? false) || (bool)(TurretDisabled?.GetValue(__instance) ?? false))
                    return;

                Unit attached = TurretAttachedUnit?.GetValue(__instance) as Unit;
                if (!IsGroundOrNaval(attached) || attached.NetworkHQ == null)
                    return;

                List<Unit> potential = TurretPotentialTargets?.GetValue(__instance) as List<Unit>;
                if (potential == null)
                    return;

                WeaponStation[] stations = TurretWeaponStations?.GetValue(__instance) as WeaponStation[];
                if (stations == null || stations.Length == 0 || stations[0] == null || stations[0].WeaponInfo == null)
                    return;

                float maxR = stations[0].WeaponInfo.targetRequirements.maxRange * 1.2f;
                FiringCone[] cones = TurretFiringCones?.GetValue(__instance) as FiringCone[];

                foreach (var nextU in EnumerateLiveNextUnits())
                {
                    if (!IsHostileNext(attached, nextU) || potential.Contains(nextU))
                        continue;
                    if (attached.NetworkHQ.GetTrackingData(nextU.persistentID) == null)
                        continue;

                    Vector3 targetVec = nextU.transform.position - __instance.transform.position;
                    if (targetVec.magnitude > maxR)
                        continue;
                    if (cones != null && cones.Length > 0 && !FiringConeChecker.VectorWithinFiringCones(cones, targetVec, out _))
                        continue;

                    potential.Add(nextU);
                }
            }
        }

        [HarmonyPatch(typeof(FireControl), "DistributeTurretTargets")]
        private static class FireControl_DistributeTurretTargets_Patch
        {
            static void Postfix(FireControl __instance)
            {
                Unit attached = FcAttachedUnit?.GetValue(__instance) as Unit;
                if (!IsGroundOrNaval(attached) || attached.NetworkHQ == null)
                    return;

                TargetDetector radar = FcRadar?.GetValue(__instance) as TargetDetector;
                List<Turret> turrets = FcAvailableTurrets?.GetValue(__instance) as List<Turret>;
                if (radar == null || turrets == null || turrets.Count == 0)
                    return;

                AC4NextUnit chosenNext = null;
                float bestDist = float.MaxValue;
                foreach (var nextU in EnumerateLiveNextUnits())
                {
                    if (!IsHostileNext(attached, nextU))
                        continue;
                    bool detected = radar.detectedTargets != null && radar.detectedTargets.Contains(nextU);
                    if (!detected && attached.NetworkHQ.GetTrackingData(nextU.persistentID) == null)
                        continue;
                    float d = FastMath.Distance(attached.GlobalPosition(), nextU.GlobalPosition());
                    if (nextU == AC4Session.PlayerUnit) d *= 0.25f;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        chosenNext = nextU;
                    }
                }
                if (chosenNext == null)
                    return;

                float trueDist = FastMath.Distance(attached.GlobalPosition(), chosenNext.GlobalPosition());
                for (int i = 0; i < turrets.Count; i++)
                {
                    Turret t = turrets[i];
                    if (t == null) continue;
                    WeaponStation[] stations = t.GetWeaponStations();
                    if (stations != null && stations.Length > 0 && stations[0] != null && stations[0].WeaponInfo != null)
                    {
                        float maxR = stations[0].WeaponInfo.targetRequirements.maxRange * 1.2f;
                        if (trueDist <= maxR)
                            t.SetTargetFromController(chosenNext);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(ShipAI), "AssessHQTargets")]
        private static class ShipAI_AssessHQTargets_Patch
        {
            static void Postfix(ShipAI __instance)
            {
                Ship ship = ShipAiShip?.GetValue(__instance) as Ship;
                if (ship == null || ship.disabled || ship.NetworkHQ == null)
                    return;

                AC4NextUnit chosenNext = null;
                float bestScore = 0f;
                foreach (var nextU in EnumerateLiveNextUnits())
                {
                    if (!IsHostileNext(ship, nextU)) continue;
                    if (ship.NetworkHQ.GetTrackingData(nextU.persistentID) == null) continue;
                    float d = Mathf.Max(100f, FastMath.Distance(ship.GlobalPosition(), nextU.GlobalPosition()));
                    float score = (nextU == AC4Session.PlayerUnit ? 200000f : 60000f) / d;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        chosenNext = nextU;
                    }
                }
                if (chosenNext == null)
                    return;

                for (int i = 0; i < ship.weaponStations.Count; i++)
                {
                    WeaponStation st = ship.weaponStations[i];
                    if (st != null && st.Ammo > 0 && st.WeaponInfo != null && st.WeaponInfo.targetRequirements.maxAltitude >= 2f)
                    {
                        ShipAiTarget?.SetValue(__instance, chosenNext);
                        ShipAiPriority?.SetValue(__instance, 100000f);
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

        private static bool AcesLaunchPrefix(Aircraft target, FactionHQ targetHQ, object chosen, float? distance, float? speed, bool skipIntro, List<Aircraft> units, bool huntAny, ref object __result)
        {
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
                    OpportunityThreat ot = CombatAI.AnalyzeTarget(st, searcher, track, 0f, dist, 1.5f);
                    if (ot.opportunity > bestOpp)
                    {
                        bestOpp = ot.opportunity;
                        bestStation = st;
                    }
                }

                if (bestStation != null)
                    __result = new CombatAI.TargetSearchResults(AC4Session.PlayerUnit, bestStation, Mathf.Max(bestOpp, 150f), __result.outOfAmmo);
            }
            catch { }
        }
    }
}
