using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    public enum AC4WeaponAnimKind
    {
        Handgun,
        RifleAuto,
        RifleSemi,
        Shotgun,
        HeavyCannon,
        LaserRifle,
        MissilePod,
        Blade,
        PileBunker,
        BackCannon,
        Flare
    }

    public class AC4WeaponSlotState
    {
        public string slotName;      // "arm_r", "arm_l", "back_r", "back_l", "shoulder"
        public AC4PartDef part;
        public List<Transform> muzzles;
        public int ammo;
        public int magAmmo;
        public int maxMag;
        public float cooldown;
        public float magReloadTimer;
        public float chargeTimer;
        public int burstRemaining;
        public float burstTimer;
        public int nextMuzzleIdx;
        public bool isRight;
        public bool pendingFire;
        public float pendingDeployTimer;
        public bool wasRapidLoopActive;

        public bool IsRapidLoop => Profile.Archetype != AC4WeaponArchetype.Unknown
            ? Profile.IsRapidLoop
            : (part?.weapon != null && !IsMissile && !IsRocket && !IsBlade && !IsFlare && (
                part.weapon.reloadFrames <= 10
                || part.subCategory.Contains("GATLING")
                || part.subCategory.Contains("MACHINE GUN")
                || part.subCategory.Contains("CHAIN GUN")
                || part.subCategory.Contains("CHAINGUN")
                || part.subCategory.Contains("PULSE")));

        public bool IsLaser => part?.weapon != null && (
            part.weapon.damageType.Equals("Energy", StringComparison.OrdinalIgnoreCase)
            || part.subCategory.Contains("LASER")
            || part.subCategory.Contains("HI-LASER")
            || part.subCategory.Contains("PULSE")
            || part.subCategory.Contains("PLASMA")
            || part.subCategory.Contains("KOJIMA"));

        public bool IsBlade => part?.weapon != null && (
            part.weapon.prog == "BLD"
            || part.weapon.prog == "PILE"
            || part.weapon.prog == "BLADE"
            || part.subCategory.Contains("BLADE")
            || part.subCategory.Contains("PILE")
            || part.subCategory.Contains("KOJIMA BLADE")
            || part.subCategory.Contains("DOZAR"));

        public bool IsMissile => part?.weapon != null && (
            part.weapon.prog == "MIS"
            || part.subCategory.Contains("MISSILE"));

        public bool IsRocket => part?.weapon != null && part.subCategory.Contains("ROCKET");
        public bool IsFlare => part?.weapon != null && (part.subCategory.Contains("FLARE") || part.weapon.dispType == "FLARE");
        public bool IsRailgun => part?.weapon != null && part.subCategory.Contains("RAIL");
        public bool IsEmpCapable
        {
            get
            {
                if (part == null) return false;
                string sc = (part.subCategory ?? "").ToUpperInvariant();
                string nm = (part.name ?? "").ToUpperInvariant();
                return sc.Contains("ECM") || sc.Contains("EMP") || sc.Contains("SHOCK") || sc.Contains("AMPLIFIER") || sc.Contains("JAM")
                    || nm.Contains("ECM") || nm.Contains("EMP");
            }
        }
        public AC4WeaponProfile Profile { get; internal set; }

        public bool IsHeavy => IsBlade || IsFlare || IsRailgun || IsRocket
            || (part != null && (part.subCategory.Contains("SHOTGUN")
                || part.subCategory.Contains("BUCKSHOT")
                || part.subCategory.Contains("BAZOOKA")
                || part.subCategory.Contains("GRENADE")
                || part.subCategory.Contains("CANNON")
                || part.subCategory.Contains("KOJIMA")
                || part.subCategory.Contains("SNIPER")));

        public AC4WeaponAnimKind GetAnimKind()
        {
            if (part?.weapon == null) return AC4WeaponAnimKind.RifleSemi;
            string sc = (part.subCategory ?? "").ToUpperInvariant();
            string dt = (part.weapon.dispType ?? "").ToUpperInvariant();
            if (sc.Contains("PILE") || sc.Contains("BUNKER")) return AC4WeaponAnimKind.PileBunker;
            if (IsBlade) return AC4WeaponAnimKind.Blade;
            if (IsFlare) return AC4WeaponAnimKind.Flare;
            if (slotName.StartsWith("back_", StringComparison.OrdinalIgnoreCase) && !IsMissile && !sc.Contains("RADAR"))
                return AC4WeaponAnimKind.BackCannon;
            if (IsMissile) return AC4WeaponAnimKind.MissilePod;
            if (sc.Contains("SHOTGUN") || sc.Contains("BUCKSHOT") || dt == "SHOTGUN") return AC4WeaponAnimKind.Shotgun;
            if (sc.Contains("HANDGUN") || sc.Contains("PULSE GUN") || sc == "HAND GUN") return AC4WeaponAnimKind.Handgun;
            if (IsRailgun || sc.Contains("BAZOOKA") || sc.Contains("GRENADE") || sc.Contains("SNIPER")
                || sc.Contains("HI-LASER") || sc.Contains("HI LASER") || sc.Contains("PLASMA")
                || sc.Contains("KOJIMA") || sc.Contains("SLUG") || dt == "KOJIMA" || dt == "RAILGUN")
                return AC4WeaponAnimKind.HeavyCannon;
            if (sc.Contains("GATLING") || sc.Contains("MACHINE GUN") || (!IsHeavy && part.weapon.reloadFrames <= 10))
                return AC4WeaponAnimKind.RifleAuto;
            if (IsLaser) return AC4WeaponAnimKind.LaserRifle;
            return AC4WeaponAnimKind.RifleSemi;
        }
    }

    public class AC4Weapons : MonoBehaviour
    {
        public AC4WeaponSlotState slotArmR;
        public AC4WeaponSlotState slotArmL;
        public AC4WeaponSlotState slotBackR;
        public AC4WeaponSlotState slotBackL;
        public AC4WeaponSlotState slotShoulder;

        private AC4AssemblyHandles _h;
        private AC4Animator _anim;
        private AC4Resources _res;
        private AC4FCS _fcs;
        private AC4Motor _motor;
        private AC4Specs _specs;

        private static readonly RaycastHit[] _weaponRayHits = new RaycastHit[32];
        private static readonly List<Unit> _unitScratch = new List<Unit>(128);
        private static readonly Dictionary<int, (Unit sender, float until)> _hijackedNoMissiles = new Dictionary<int, (Unit, float)>();
        private static readonly List<int> _hijackPrune = new List<int>(16);

        public static bool EmpAutoInterceptEnabled { get; set; } = true;
        public float EmpHackCooldown { get; private set; }
        public bool HasEmpShoulder => slotShoulder != null && slotShoulder.IsEmpCapable;

        public void Init(AC4AssemblyHandles h, AC4Animator anim, AC4Resources res, AC4FCS fcs, AC4Motor motor, AC4Loadout lo, AC4Specs specs = null)
        {
            _h = h; _anim = anim; _res = res; _fcs = fcs; _motor = motor;
            _specs = specs ?? AC4Session.PlayerSpecs;

            var am = AC4Catalog.GetPart("arms", lo.armsId);
            var armR = am != null && am.isWeaponArm ? am : AC4Catalog.GetPart("arm_unit", lo.armUnitRId);
            var armL = am != null && am.isWeaponArm ? am : AC4Catalog.GetPart("arm_unit", lo.armUnitLId);
            var backR = AC4Catalog.GetPart("back_unit", lo.backUnitRId);
            var backL = AC4Catalog.GetPart("back_unit", lo.backUnitLId);
            var sh = AC4Catalog.GetPart("shoulder", lo.shoulderId);

            slotArmR = BuildSlot("arm_r", armR, h.muzzleR, true);
            slotArmL = BuildSlot("arm_l", armL, h.muzzleL, false);
            slotBackR = BuildSlot("back_r", backR, h.backMuzzlesR, true);
            slotBackL = BuildSlot("back_l", backL, h.backMuzzlesL, false);
            slotShoulder = BuildSlot("shoulder", sh, h.shoulderMuzzles, true);
        }

        private AC4WeaponSlotState BuildSlot(string slotName, AC4PartDef p, List<Transform> muzzles, bool isR)
        {
            if (p?.weapon == null) return null;
            int total = Mathf.Max(1, p.weapon.magBullets * p.weapon.magCartridges);
            var prof = AC4WeaponProfiles.Resolve(p, slotName);
            int maxMag = Mathf.Max(1, p.weapon.magBullets);
            if (prof.Archetype == AC4WeaponArchetype.AssaultCannon && maxMag > 16)
                maxMag = 15;
            return new AC4WeaponSlotState
            {
                slotName = slotName,
                part = p,
                muzzles = muzzles ?? new List<Transform>(),
                ammo = total,
                maxMag = maxMag,
                magAmmo = Mathf.Min(maxMag, total),
                isRight = isR,
                Profile = prof,
            };
        }

        public void Step(float dt, bool playerControlled)
        {
            bool inputOpen = playerControlled && !AC4GarageUI.IsOpen && !AC4BossIntro.IsActive;
            bool holdR = inputOpen && (Input.GetMouseButton(0) || Input.GetKey(KeyCode.F));
            bool holdL = inputOpen && Input.GetMouseButton(1);
            bool holdBR = inputOpen && (Input.GetKey(KeyCode.Alpha1) || Input.GetKey(KeyCode.Q));
            bool holdBL = inputOpen && (Input.GetKey(KeyCode.Alpha2) || Input.GetKey(KeyCode.E));
            bool holdSh = inputOpen && (Input.GetKey(KeyCode.Alpha3) || Input.GetKey(KeyCode.R));

            if (EmpHackCooldown > 0f)
                EmpHackCooldown = Mathf.Max(0f, EmpHackCooldown - dt);

            if (HasEmpShoulder)
            {
                if (inputOpen && Input.GetKeyDown(KeyCode.H))
                {
                    EmpAutoInterceptEnabled = !EmpAutoInterceptEnabled;
                    AC4SfxBank.Play2D("se_fe", EmpAutoInterceptEnabled ? 1 : 2, 0.5f);
                    AC4Session.SetToast($"EMP RETURN-TO-SENDER: {(EmpAutoInterceptEnabled ? "ARMED [H / R]" : "MANUAL [R]")}", 2.2f);
                }

                bool triggerEmp = holdSh && EmpHackCooldown <= 0f;
                if (!triggerEmp && inputOpen && EmpAutoInterceptEnabled && EmpHackCooldown <= 0f && HasCloseIncomingHostileMissile(260f))
                    triggerEmp = true;

                if (triggerEmp && _res != null && _res.ConsumeEN(4800f))
                {
                    EmpHackCooldown = 7.5f;
                    if (slotShoulder != null) slotShoulder.cooldown = 7.5f;
                    _anim?.TriggerWeaponFire("shoulder", true, false, true, 0.8f, AC4WeaponAnimKind.Flare);
                    ExecuteEmpMissileHack(950f);
                }
            }

            if (inputOpen)
            {
                if (Input.GetKeyDown(KeyCode.U)) PurgeSmartWeapon();
                if (Input.GetKeyDown(KeyCode.Alpha4)) SwapHangarWeapon(true);
                if (Input.GetKeyDown(KeyCode.Alpha5)) SwapHangarWeapon(false);
            }

            TickSlot(slotArmR, dt, holdR);
            TickSlot(slotArmL, dt, holdL);
            TickSlot(slotBackR, dt, holdBR);
            TickSlot(slotBackL, dt, holdBL);
            if (!HasEmpShoulder)
                TickSlot(slotShoulder, dt, holdSh);

            if (_anim != null)
            {
                _anim.UpdateArmWeaponStates(
                    slotArmR != null ? slotArmR.GetAnimKind() : AC4WeaponAnimKind.RifleSemi,
                    slotArmL != null ? slotArmL.GetAnimKind() : AC4WeaponAnimKind.RifleSemi,
                    slotArmR != null && slotArmR.magReloadTimer > 0f,
                    slotArmL != null && slotArmL.magReloadTimer > 0f,
                    slotArmR != null && slotArmR.part != null && slotArmR.part.isWeaponArm,
                    IsSlotTriggerFiring(slotArmR, holdR),
                    IsSlotTriggerFiring(slotArmL, holdL));
            }
        }

        private bool IsSlotTriggerFiring(AC4WeaponSlotState st, bool firePressed)
        {
            if (!firePressed || st?.part?.weapon == null) return false;
            if (st.ammo <= 0 || st.magReloadTimer > 0f) return false;
            float enCost = st.part.weapon.epDrain > 0 ? st.part.weapon.epDrain * 0.28f : 0f;
            return enCost <= 0f || (_res != null && _res.currentEN >= enCost);
        }

        private void TickSlot(AC4WeaponSlotState st, float dt, bool firePressed)
        {
            if (st == null || st.part?.weapon == null) return;
            var w = st.part.weapon;

            bool isTriggerFiring = IsSlotTriggerFiring(st, firePressed);
            _anim?.SetSlotTriggerHeld(st.slotName, st.isRight, isTriggerFiring);

            bool keepRapidLoop = st.IsRapidLoop && isTriggerFiring && !st.pendingFire;
            bool isPlayer = _motor != null && _motor == AC4Session.PlayerMotor;
            AC4SfxBank.SetLoop(
                gameObject,
                $"wep_{st.slotName}",
                "se_weapon",
                w.shootSe > 0 ? w.shootSe : 30,
                keepRapidLoop,
                targetVolume: 0.65f,
                pitch: 1.00f,
                fadeSpeed: 20f,
                is2D: isPlayer,
                dopplerLevel: 0f);
            bool skipRepeatShotSfx = keepRapidLoop && st.wasRapidLoopActive;
            st.wasRapidLoopActive = keepRapidLoop;

            // Keep missile bay / folding back doors open automatically while FCS locks onto an enemy!
            if (st.IsMissile && _fcs != null && _fcs.primaryTarget != null && st.ammo > 0)
                _anim?.OpenPart(st.slotName, 0.85f);

            // Continue burst salvo (missiles / burst volleys) before cooling down slot
            if (st.burstRemaining > 0)
            {
                st.burstTimer -= dt;
                if (st.burstTimer <= 0f)
                {
                    st.burstRemaining--;
                    st.burstTimer = Mathf.Clamp(st.Profile.BurstIntervalSec, 0.04f, 0.25f);
                    LaunchSingleMissile(st, st.burstRemaining);
                }
            }
            else if (st.cooldown > 0f)
            {
                st.cooldown -= dt;
            }

            if (st.magReloadTimer > 0f)
            {
                st.magReloadTimer -= dt;
                if (st.magReloadTimer <= 0f)
                    st.magAmmo = Mathf.Min(st.maxMag, st.ammo);
            }

            bool ready = st.ammo > 0 && st.cooldown <= 0f && st.magReloadTimer <= 0f && st.burstRemaining <= 0;
            if (!st.pendingFire)
            {
                if (!firePressed || !ready) return;
                if (_anim != null && _anim.NeedsDeployBeforeFire(st.slotName, st.isRight))
                {
                    _anim.OpenPart(st.slotName, 1.95f);
                    st.pendingFire = true;
                    st.pendingDeployTimer = 0f;
                    return;
                }
            }
            else
            {
                if (!ready)
                {
                    st.pendingFire = false;
                    st.pendingDeployTimer = 0f;
                    return;
                }
                _anim?.OpenPart(st.slotName, 1.95f);
                st.pendingDeployTimer += dt;
                if (_anim != null && !_anim.IsPartOpenReady(st.slotName, st.isRight) && st.pendingDeployTimer < 0.72f)
                    return;
                st.pendingFire = false;
                st.pendingDeployTimer = 0f;
            }

            float enCost = w.epDrain > 0 ? w.epDrain * 0.28f : 0f;
            if (_specs != null && !_specs.enDeficit && _specs.enEfficiency > 0f)
                enCost *= Mathf.Clamp(1.05f / _specs.enEfficiency, 0.78f, 1.45f);
            else if (_specs != null && _specs.enDeficit)
                enCost *= 1.45f;
            if (enCost > 0f && !_res.ConsumeEN(enCost))
                return;

            var prof = st.Profile;
            if (prof.IsUtility) return;

            float cdSec = prof.CooldownSec > 0.01f
                ? prof.CooldownSec
                : Mathf.Clamp(w.reloadFrames / 60f, 0.06f, 4.5f);
            st.cooldown = cdSec;

            // Play deploy/recoil/spinner .ani AND procedural arm/torso weapon recoil
            _anim?.TriggerWeaponFire(st.slotName, st.isRight, st.IsHeavy, st.IsLaser || st.IsBlade, cdSec, st.GetAnimKind());

            if (st.IsBlade)
            {
                ExecuteBladeSlash(st);
            }
            else if (st.IsFlare)
            {
                DeployFlares(st);
            }
            else if (st.IsMissile)
            {
                int salvo = Mathf.Clamp(prof.PlayerSalvoCount, 1, 8);
                salvo = Mathf.Min(salvo, st.ammo);
                st.burstRemaining = salvo - 1;
                st.burstTimer = Mathf.Clamp(prof.BurstIntervalSec, 0.04f, 0.20f);
                LaunchSingleMissile(st, salvo);
                st.ammo -= salvo;
            }
            else if (prof.IsLaserBeam)
            {
                FireLaserOrKojima(st, !skipRepeatShotSfx);
                ConsumeBullet(st);
            }
            else
            {
                FireKineticOrExplosive(st, !skipRepeatShotSfx);
                ConsumeBullet(st);
            }
        }

        private void ConsumeBullet(AC4WeaponSlotState st)
        {
            st.ammo = Mathf.Max(0, st.ammo - 1);
            st.magAmmo = Mathf.Max(0, st.magAmmo - 1);
            if (st.magAmmo <= 0 && st.ammo > 0)
            {
                float mRel = st.Profile.MagReloadSec;
                if (mRel > 0.05f)
                {
                    float relScale = AC4RegulationDB.Current.reloadMult;
            var loRel = AC4SaveData.Current?.activeLoadout;
            if (loRel?.frsTuning != null && loRel.frsTuning.Length > 28)
                relScale /= (1f + 0.16f * (loRel.frsTuning[28] / 50f));
            st.magReloadTimer = Mathf.Clamp(mRel * relScale, 0.35f, 3.0f);
                    if (st.part.weapon.reloadSe >= 0)
                        AC4SfxBank.PlayCue("se_weapon", st.part.weapon.reloadSe, transform.position, 0.7f);
                    if (st.maxMag > 0 && st.part.weapon.magReloadFrames <= 0)
                        st.magAmmo = Mathf.Min(st.maxMag, st.ammo);
                }
                else if (st.slotName.StartsWith("back_", StringComparison.OrdinalIgnoreCase) && st.IsRapidLoop)
                {
                    // Prevent indefinite zero-reload back gatling/chain gun spam with periodic belt feed pause
                    st.magReloadTimer = 1.6f;
                    st.magAmmo = Mathf.Min(st.maxMag, 60);
                }
            }
        }

        private Transform NextMuzzle(AC4WeaponSlotState st)
        {
            if (st.muzzles != null && st.muzzles.Count > 0)
            {
                var m = st.muzzles[st.nextMuzzleIdx % st.muzzles.Count];
                st.nextMuzzleIdx++;
                if (m != null) return m;
            }
            return transform;
        }

        private void FireLaserOrKojima(AC4WeaponSlotState st, bool playShotSfx = true)
        {
            var w = st.part.weapon;
            var prof = st.Profile;
            var m0 = NextMuzzle(st);
            Vector3 shooterVel = _motor != null ? _motor.velocity : Vector3.zero;
            Vector3 targetPt = _fcs.GetAimPoint(m0.position, 4500f, shooterVel, inheritShooterVel: false);
            Vector3 baseDir = (targetPt - m0.position).normalized;

            string subCat = (st.part.subCategory ?? "").ToUpperInvariant();
            bool isKojima = prof.IsKojima || subCat.Contains("KOJIMA") || w.kojiDrain > 0;
            bool isPlasma = prof.IsPlasma || subCat.Contains("PLASMA");
            bool isHiLaser = prof.Archetype == AC4WeaponArchetype.HiLaserRifle || prof.Archetype == AC4WeaponArchetype.HiLaserCannon;
            float maxRng = Mathf.Max(isKojima ? 1850f : 1150f, prof.MaxRange);
            float dmg = prof.Damage > 0f ? prof.Damage : Mathf.Clamp(w.damagePower * 0.032f, 22f, isKojima ? 360f : (isPlasma ? 260f : 210f));
            float paBlast = prof.PaBonusDamage > 0f ? prof.PaBonusDamage : (isKojima ? dmg * 0.95f : (isPlasma ? dmg * 0.55f : dmg * 0.20f));
            Color col = isKojima ? new Color(0.22f, 1.0f, 0.68f)
                      : isHiLaser ? new Color(0.95f, 0.32f, 1.0f)
                      : isPlasma ? new Color(0.45f, 0.72f, 1.0f)
                      : new Color(0.32f, 0.84f, 1.0f);

            int beams = Mathf.Clamp(prof.PelletOrBeamCount, 1, 3);
            Vector3 refRight = Vector3.Cross(Vector3.up, baseDir);
            if (refRight.sqrMagnitude < 1e-4f) refRight = Vector3.right;
            refRight.Normalize();

            for (int b = 0; b < beams; b++)
            {
                var m = b == 0 ? m0 : NextMuzzle(st);
                Vector3 start = m.position;
                float fanDeg = beams == 1 ? 0f : (b - (beams - 1) * 0.5f) * 1.15f;
                Vector3 dir = Quaternion.AngleAxis(fanDeg, Vector3.up) * (b == 0 ? baseDir : (targetPt - start).normalized);
                Vector3 end = start + dir * maxRng;

                int hitCount = Physics.RaycastNonAlloc(start + dir * 2f, dir, _weaponRayHits, maxRng, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                RaycastHit bestHit = default;
                float bestDist = float.MaxValue;
                for (int i = 0; i < hitCount; i++)
                {
                    var h = _weaponRayHits[i];
                    if (h.collider != null && !h.collider.transform.IsChildOf(transform) && h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        bestHit = h;
                    }
                }
                // Slight FCS beam-width magnetism so high-speed targets never slip between limb gaps
                if (bestDist == float.MaxValue || bestHit.collider.GetComponentInParent<IDamageable>() == null)
                {
                    float beamCatchR = isKojima || isPlasma ? 2.8f : 1.85f;
                    float searchLen = Mathf.Min(maxRng, bestDist);
                    int sCount = Physics.SphereCastNonAlloc(start + dir * 2f, beamCatchR, dir, _weaponRayHits, searchLen, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    float bestUnitDist = bestDist;
                    RaycastHit bestUnitHit = default;
                    for (int i = 0; i < sCount; i++)
                    {
                        var h = _weaponRayHits[i];
                        if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                        var uHit = h.collider.GetComponentInParent<Unit>();
                        if (uHit == null || !AC4Session.IsTargetableHostile(uHit)) continue;
                        if (h.distance < bestUnitDist)
                        {
                            bestUnitDist = h.distance;
                            bestUnitHit = h;
                        }
                    }
                    if (bestUnitDist < bestDist)
                    {
                        bestDist = bestUnitDist;
                        bestHit = bestUnitHit;
                    }
                }
                bool didHit = bestDist < float.MaxValue;
                bool hitArmor = false;
                Vector3 hitNormal = Vector3.up;
                if (didHit)
                {
                    end = bestHit.point;
                    hitNormal = bestHit.normal;
                    hitArmor = bestHit.collider.GetComponentInParent<IDamageable>() != null;
                    ApplyDamageToHit(bestHit.collider, end, dmg, (isKojima || isPlasma) ? paBlast * 0.5f : 0f, prof.Penetration > 0f ? prof.Penetration : w.damagePen * 0.05f, AC4Session.PlayerUnitId);
                    if (prof.BlastRadius > 1f)
                    {
                        Unit directUnit = bestHit.collider.GetComponentInParent<Unit>();
                        float rSqr = prof.BlastRadius * prof.BlastRadius;
                        _unitScratch.Clear();
                        if (NetworkSceneSingleton<LevelInfo>.i != null)
                            BattlefieldGrid.GetUnitsInRangeNonAlloc(end.ToGlobalPosition(), prof.BlastRadius + 20f, _unitScratch);
                        else if (UnitRegistry.allUnits != null)
                            _unitScratch.AddRange(UnitRegistry.allUnits);
                        for (int i = 0; i < _unitScratch.Count; i++)
                        {
                            var u = _unitScratch[i];
                            if (u == null || u == directUnit || AC4Session.IsSelfOrAlly(u)) continue;
                            float dSqr = (end - u.transform.position).sqrMagnitude;
                            if (dSqr > rSqr) continue;
                            float fall = 1f - Mathf.Sqrt(dSqr) / prof.BlastRadius * 0.65f;
                            ApplyUnitAreaDamage(u, 0f, dmg * 0.65f * fall, dmg * 0.25f * fall, paBlast * fall, AC4Session.PlayerUnitId);
                        }
                        _unitScratch.Clear();
                        ApplyExplosionToAfSubParts(end, prof.BlastRadius, 0f, dmg * 0.65f, dmg * 0.25f, paBlast, AC4Session.PlayerUnitId, bestHit.collider);
                    }
                    if (!isKojima && !isPlasma)
                    {
                        AC4VfxBank.SpawnExplosion(end, 0.95f, col, hitNormal, hitArmor);
                        AC4SfxBank.PlayCue("se_bombs", 8, end, 0.75f);
                    }
                }

                if (isKojima)
                {
                    bool heavyKoji = subCat.Contains("CANNON") || st.slotName.StartsWith("back_", StringComparison.OrdinalIgnoreCase);
                    AC4VfxBank.SpawnKojimaBlast(start, end, col, heavyKoji, didHit, hitNormal, hitArmor);
                    if (didHit && b == 0) AC4SfxBank.PlayCue("se_bombs", 5, end, 0.92f);
                }
                else if (isPlasma)
                {
                    bool heavyPlasma = subCat.Contains("CANNON") || st.slotName.StartsWith("back_", StringComparison.OrdinalIgnoreCase);
                    AC4VfxBank.SpawnPlasmaBlast(start, end, col, heavyPlasma, didHit, hitNormal, hitArmor);
                    if (didHit && b == 0) AC4SfxBank.PlayCue("se_bombs", 7, end, 0.85f);
                }
                else
                {
                    float beamWidth = subCat.Contains("CANNON") ? 0.95f : (isHiLaser ? 0.65f : 0.44f);
                    AC4VfxBank.SpawnEnergyBeam(start, end, col, beamWidth, isHiLaser ? 0.30f : 0.24f, didHit, hitNormal, hitArmor);
                }
            }
            if (playShotSfx)
                AC4SfxBank.PlayCue("se_weapon", w.shootSe > 0 ? w.shootSe : 13, m0.position, 0.85f, 1.0f, 35f, 900f, 0f, is2D: _motor == AC4Session.PlayerMotor);
        }

        private void FireKineticOrExplosive(AC4WeaponSlotState st, bool playShotSfx = true)
        {
            var w = st.part.weapon;
            var prof = st.Profile;
            int pellets = Mathf.Clamp(prof.PelletOrBeamCount, 1, 16);
            string subCat = (st.part.subCategory ?? "").ToUpperInvariant();
            bool isSniper = prof.Archetype == AC4WeaponArchetype.SniperRifle || prof.Archetype == AC4WeaponArchetype.SniperCannon;
            bool isAuto = prof.IsRapidLoop;

            float speed = Mathf.Clamp(prof.ProjectileSpeed > 1f ? prof.ProjectileSpeed : w.initSpeed, 220f, 2900f);
            bool explosive = prof.IsExplosive;
            Color tracerCol = prof.IsRailgun ? new Color(0.55f, 0.92f, 1f) : (explosive ? new Color(1f, 0.5f, 0.15f) : new Color(1f, 0.86f, 0.35f));

            Vector3 shooterVel = _motor != null ? _motor.velocity : Vector3.zero;
            var m0 = NextMuzzle(st);
            Vector3 targetPt = _fcs.GetAimPoint(m0.position, speed, shooterVel, inheritShooterVel: true);
            Vector3 baseDir = (targetPt - m0.position).normalized;

            float precRank = Mathf.Clamp(w.precision, 1f, 16f);
            float stabMul = _specs != null ? Mathf.Clamp(1.45f - _specs.weaponStability * 0.50f, 0.65f, 1.25f) : 1.0f;
            float spreadDeg;
            if (pellets > 1)
                spreadDeg = Mathf.Clamp(0.85f + precRank * 0.10f, 0.85f, 2.0f) * stabMul;
            else if (isSniper || prof.IsRailgun)
                spreadDeg = Mathf.Clamp(0.005f + precRank * 0.004f, 0.005f, 0.045f) * stabMul;
            else if (prof.Archetype == AC4WeaponArchetype.AssaultRifle || prof.Archetype == AC4WeaponArchetype.Rifle || prof.Archetype == AC4WeaponArchetype.AssaultCannon)
                spreadDeg = Mathf.Clamp(0.015f + precRank * 0.006f, 0.015f, 0.09f) * stabMul;
            else if (isAuto)
                spreadDeg = Mathf.Clamp(0.05f + precRank * 0.014f, 0.05f, 0.22f) * stabMul;
            else
                spreadDeg = Mathf.Clamp(0.03f + precRank * 0.012f, 0.03f, 0.18f) * stabMul;

            AC4VfxBank.SpawnMuzzleFlash(
                m0.position,
                Quaternion.LookRotation(baseDir),
                tracerCol,
                explosive ? 1.55f : (prof.IsRailgun ? 1.55f : 0.95f),
                isEnergy: prof.IsRailgun || prof.Archetype == AC4WeaponArchetype.PulseWeapon);

            float life = Mathf.Clamp(prof.MaxRange / Mathf.Max(180f, speed), 2.5f, 6.0f);
            float rawDmg = prof.Damage;
            float pen = Mathf.Max(prof.Penetration, prof.PaBonusDamage * 1.4f);
            float blastR = prof.BlastRadius;

            float magnetConeDot;
            float magnetTurnDeg;
            float magnetCatchRadius;
            if (isSniper || prof.IsRailgun)
            {
                magnetConeDot = 0.88f;   // ~28 deg cone
                magnetTurnDeg = 55f;
                magnetCatchRadius = 2.6f;
            }
            else if (prof.IsRapidLoop)
            {
                magnetConeDot = 0.78f;   // ~38 deg tracking cone for rapid tracers
                magnetTurnDeg = 95f;
                magnetCatchRadius = 3.0f;
            }
            else if (explosive)
            {
                magnetConeDot = 0.82f;
                magnetTurnDeg = 68f;
                magnetCatchRadius = 3.8f;
            }
            else
            {
                magnetConeDot = 0.80f;   // ~36 deg tracking cone for rifles / assault rifles / shotguns
                magnetTurnDeg = 82f;
                magnetCatchRadius = 3.0f;
            }
            Unit magnetTgt = _fcs != null ? _fcs.FindCrosshairMagnetTarget(m0.position, baseDir, Mathf.Max(prof.MaxRange * 1.25f, 3400f), magnetConeDot) : null;

            float fwdClear = Mathf.Clamp(1.8f + Mathf.Max(0f, Vector3.Dot(shooterVel, baseDir)) * Time.deltaTime * 0.45f, 1.8f, 5.5f);
            if (magnetTgt != null)
            {
                float dToTgt = Vector3.Distance(m0.position, AC4FCS.GetTargetAimPoint(magnetTgt));
                fwdClear = Mathf.Min(fwdClear, Mathf.Max(1.0f, dToTgt * 0.45f));
            }

            for (int i = 0; i < pellets; i++)
            {
                var m = (i == 0) ? m0 : NextMuzzle(st);
                Vector3 muzzleAimDir = (i == 0 || m == m0) ? baseDir : (targetPt - m.position).normalized;
                Vector3 dir = Quaternion.Euler(
                    UnityEngine.Random.Range(-spreadDeg, spreadDeg),
                    UnityEngine.Random.Range(-spreadDeg, spreadDeg), 0f) * muzzleAimDir;

                var projGo = new GameObject("AC4_Proj");
                projGo.transform.position = m.position + dir * fwdClear;
                Vector3 projVel = shooterVel + dir * speed;
                projGo.transform.rotation = Quaternion.LookRotation(projVel.sqrMagnitude > 1f ? projVel.normalized : dir);
                var proj = projGo.AddComponent<AC4Projectile>();
                proj.InitKinetic(transform, projVel, rawDmg, pen, blastR, tracerCol, explosive, life, st.part, null, magnetTgt, magnetConeDot, magnetTurnDeg, magnetCatchRadius);
            }

            if (playShotSfx)
                AC4SfxBank.PlayCue("se_weapon", w.shootSe > 0 ? w.shootSe : 39, m0.position, 0.80f, UnityEngine.Random.Range(0.96f, 1.04f), 35f, 900f, 0f, is2D: _motor == AC4Session.PlayerMotor);
        }

        private void LaunchSingleMissile(AC4WeaponSlotState st, int targetIdxSeed)
        {
            var w = st.part.weapon;
            var prof = st.Profile;
            var m = NextMuzzle(st);
            Unit tgt = null;
            if (_fcs != null && _fcs.lockedTargets.Count > 0)
                tgt = _fcs.lockedTargets[Mathf.Abs(targetIdxSeed) % _fcs.lockedTargets.Count];

            // Determine launch direction: vertical VLS if back missile upward, else forward from hatch tube
            bool vertical = prof.IsVerticalMissile || m.forward.y > 0.4f || (w.bullet != null && w.bullet.prog == 1);
            Vector3 initDir = vertical ? (Vector3.up * 0.85f + transform.forward * 0.35f).normalized : (transform.forward * 0.85f + m.forward * 0.35f).normalized;
            float spd = Mathf.Clamp(prof.ProjectileSpeed > 1f ? prof.ProjectileSpeed : 210f, 130f, 360f);
            float maxSpd = Mathf.Clamp(prof.MissileMaxSpeed > spd ? prof.MissileMaxSpeed : spd * 1.35f, spd * 1.2f, 520f);
            Color mCol = prof.IsKojima ? new Color(0.25f, 1f, 0.72f) : (prof.IsPlasma ? new Color(0.45f, 0.75f, 1f) : new Color(1f, 0.65f, 0.25f));

            AC4VfxBank.SpawnMuzzleFlash(m.position, Quaternion.LookRotation(initDir), mCol, prof.IsHeavyMissile ? 1.45f : 1.05f, isEnergy: prof.IsKojima || prof.IsPlasma);

            var mGo = new GameObject($"AC4_Missile_{st.part.name}");
            mGo.transform.position = m.position + initDir * 0.6f;
            mGo.transform.rotation = Quaternion.LookRotation(initDir);
            var mis = mGo.AddComponent<AC4Projectile>();
            float dmg = prof.Damage;
            float turnRate = Mathf.Clamp(prof.HomingTurnDeg, 105f, 290f);
            float blastR = Mathf.Clamp(prof.BlastRadius, 14f, 48f);
            bool flareable = string.Equals(st.slotName, "shoulder", StringComparison.OrdinalIgnoreCase)
                          || st.slotName.StartsWith("back_", StringComparison.OrdinalIgnoreCase);
            mis.InitMissile(transform, tgt, initDir * spd, maxSpd, turnRate, dmg, blastR, mCol, null, flareable, countAsEnemyMissile: false);

            AC4SfxBank.PlayCue("se_weapon", w.shootSe > 0 ? w.shootSe : 5, m.position, 0.78f, UnityEngine.Random.Range(0.94f, 1.06f));
        }

        private void ExecuteBladeSlash(AC4WeaponSlotState st)
        {
            var w = st.part.weapon;
            var prof = st.Profile;
            bool isPile = prof.IsPileBunker || (st.part != null && ((st.part.subCategory ?? "").Contains("PILE") || (st.part.subCategory ?? "").Contains("BUNKER")));
            _anim?.TriggerBlade(st.isRight, isPile);
            float range = Mathf.Max(34f, prof.MaxRange > 1f ? prof.MaxRange : w.effectiveRange * 0.45f);
            Color c = (prof.IsKojima || st.part.subCategory.Contains("KOJIMA")) ? new Color(0.25f, 1f, 0.72f) : new Color(0.35f, 0.82f, 1f);
            AC4VfxBank.SpawnBladeSlash(transform, Vector3.up * 5.2f + Vector3.forward * 2.5f, c, range, st.isRight);
            AC4SfxBank.PlayCue("se_weapon", w.shootSe > 0 ? w.shootSe : 30, transform.position, 0.95f);

            if (_motor != null)
            {
                Vector3 lungeDir = _fcs.primaryTarget != null ? (_fcs.primaryTarget.transform.position - transform.position).normalized : transform.forward;
                _motor.velocity = lungeDir * 95f;
            }

            Vector3 center = transform.position + transform.forward * (range * 0.45f) + Vector3.up * 5f;
            float hitRadius = range * 0.75f;
            float hitRadiusSqr = hitRadius * hitRadius;
            float dmg = prof.Damage * AC4RegulationDB.Current.bladeMult;
            PersistentID dealerId = AC4Session.PlayerUnitId;
            _unitScratch.Clear();
            if (NetworkSceneSingleton<LevelInfo>.i != null)
                BattlefieldGrid.GetUnitsInRangeNonAlloc(center.ToGlobalPosition(), hitRadius + 20f, _unitScratch);
            else if (UnitRegistry.allUnits != null)
                _unitScratch.AddRange(UnitRegistry.allUnits);
            for (int i = 0; i < _unitScratch.Count; i++)
            {
                var u = _unitScratch[i];
                if (u == null || (u.transform.position - center).sqrMagnitude > hitRadiusSqr || AC4Session.IsSelfOrAlly(u)) continue;
                ApplyUnitAreaDamage(u, dmg, 0f, 0f, Mathf.Max(dmg * 0.5f, prof.PaBonusDamage), dealerId);
                AC4VfxBank.SpawnExplosion(u.transform.position, 1.6f, c, Vector3.up, true);
            }
            _unitScratch.Clear();
            ApplyExplosionToAfSubParts(center, hitRadius, dmg, 0f, 0f, Mathf.Max(dmg * 0.5f, prof.PaBonusDamage), dealerId, null);
        }

        public void DeployBuiltInFlares()
        {
            Vector3 shipVel = _motor != null ? _motor.velocity : Vector3.zero;
            Vector3 orig = transform.position + Vector3.up * 6f;
            if (!AC4VfxBank.SpawnNativeFlares(AC4Session.PlayerUnit, transform, orig, shipVel, 8))
            {
                for (int i = 0; i < 8; i++)
                {
                    Vector3 side = ((i & 1) == 0 ? transform.right : -transform.right) + transform.up * UnityEngine.Random.Range(0.25f, 0.75f) - transform.forward * 0.45f;
                    var flGo = new GameObject("AC4_BuiltinFlare");
                    flGo.transform.position = orig;
                    var p = flGo.AddComponent<AC4Projectile>();
                    p.InitKinetic(transform, shipVel * 0.55f + side.normalized * UnityEngine.Random.Range(32f, 56f), 0f, 0f, 0f, new Color(1f, 0.90f, 0.42f), false, 2.5f, null);
                }
            }
            AC4Session.PlayerUnit?.TriggerPlayerFlares(2.8f);
            AC4SfxBank.PlayCue("se_weapon", 1, transform.position, 0.72f, 1.0f, 35f, 900f, 0f, is2D: _motor == AC4Session.PlayerMotor);
        }

        private void DeployFlares(AC4WeaponSlotState st)
        {
            int cnt = Mathf.Clamp(AC4WeaponProfiles.UnpackCount(st.part.weapon.onceCnt), 4, 16);
            Vector3 shipVel = _motor != null ? _motor.velocity : Vector3.zero;
            Vector3 orig = transform.position + Vector3.up * 6f;
            if (!AC4VfxBank.SpawnNativeFlares(AC4Session.PlayerUnit, transform, orig, shipVel, cnt))
            {
                for (int i = 0; i < cnt; i++)
                {
                    Vector3 side = ((i & 1) == 0 ? transform.right : -transform.right) + transform.up * UnityEngine.Random.Range(0.2f, 0.7f) - transform.forward * 0.35f;
                    var flGo = new GameObject("AC4_Flare");
                    flGo.transform.position = orig;
                    var p = flGo.AddComponent<AC4Projectile>();
                    p.InitKinetic(transform, side.normalized * UnityEngine.Random.Range(28f, 52f), 0f, 0f, 0f, new Color(1f, 0.9f, 0.45f), false, 2.4f, st.part);
                }
            }
            st.ammo = Mathf.Max(0, st.ammo - 1);
            AC4Session.PlayerUnit?.TriggerPlayerFlares(2.6f);
            AC4SfxBank.PlayCue("se_weapon", st.part.weapon.shootSe > 0 ? st.part.weapon.shootSe : 1, transform.position, 0.8f);
        }

        public static bool TryGetHijackedAim(Missile m, out Vector3 aimPos, out Vector3 aimVel)
        {
            aimPos = default;
            aimVel = default;
            if (m == null || _hijackedNoMissiles.Count == 0) return false;
            int id = m.GetInstanceID();
            if (!_hijackedNoMissiles.TryGetValue(id, out var info)) return false;
            if (Time.time > info.until || info.sender == null || info.sender.disabled || info.sender.Networkdisabled)
            {
                _hijackedNoMissiles.Remove(id);
                return false;
            }
            aimPos = AC4FCS.GetTargetAimPoint(info.sender);
            aimVel = AC4FCS.GetUnitVelocity(info.sender);
            return true;
        }

        private bool HasCloseIncomingHostileMissile(float radius)
        {
            Vector3 me = transform.position + Vector3.up * 5f;
            float rSqr = radius * radius;
            if (AC4Projectile.HasHostileMissileNear(me, AC4Session.PlayerUnitId, rSqr))
                return true;

            if (UnitRegistry.allUnits != null && AC4Session.PlayerUnit != null)
            {
                for (int i = 0; i < UnitRegistry.allUnits.Count; i++)
                {
                    if (UnitRegistry.allUnits[i] is Missile m && !m.disabled && m.targetID == AC4Session.PlayerUnitId)
                    {
                        if ((m.transform.position - me).sqrMagnitude <= rSqr)
                            return true;
                    }
                }
            }
            return false;
        }

        private Unit FindNearestHostileForEmp(Vector3 fromPos)
        {
            Unit best = _fcs != null ? _fcs.primaryTarget : null;
            if (best != null && AC4Session.IsTargetableHostile(best)) return best;
            if (UnitRegistry.allUnits == null) return null;
            float bestD = float.MaxValue;
            for (int i = 0; i < UnitRegistry.allUnits.Count; i++)
            {
                var u = UnitRegistry.allUnits[i];
                if (!AC4Session.IsTargetableHostile(u)) continue;
                float d = (u.transform.position - fromPos).sqrMagnitude;
                if (d < bestD) { bestD = d; best = u; }
            }
            return best;
        }

        private void ExecuteEmpMissileHack(float radius)
        {
            Vector3 center = transform.position + Vector3.up * 5.2f;
            float rSqr = radius * radius;
            int hacked = 0;
            Color empCol = new Color(0.25f, 0.90f, 1.0f);

            // Prune expired hijacks
            if (_hijackedNoMissiles.Count > 0)
            {
                float now = Time.time;
                _hijackPrune.Clear();
                foreach (var kv in _hijackedNoMissiles)
                    if (kv.Value.sender == null || now > kv.Value.until) _hijackPrune.Add(kv.Key);
                for (int i = 0; i < _hijackPrune.Count; i++) _hijackedNoMissiles.Remove(_hijackPrune[i]);
            }

            // 1. Hijack mod AC4Projectile missiles
            hacked += AC4Projectile.HijackHostileMissilesNear(center, rSqr, transform, AC4Session.PlayerUnitId, empCol);

            // 2. Hijack Nuclear Option native Missiles
            if (UnitRegistry.allUnits != null)
            {
                FactionHQ playerHq = AC4Session.PlayerFaction;
                for (int i = 0; i < UnitRegistry.allUnits.Count; i++)
                {
                    if (!(UnitRegistry.allUnits[i] is Missile m) || m == null || m.disabled)
                        continue;
                    if (m.ownerID == AC4Session.PlayerUnitId)
                        continue;
                    if ((m.transform.position - center).sqrMagnitude > rSqr)
                        continue;

                    Unit origSender = m.owner;
                    if (origSender == null && m.ownerID.IsValid)
                        UnitRegistry.TryGetUnit(m.ownerID, out origSender);
                    if (origSender == null || !AC4Session.IsTargetableHostile(origSender))
                        origSender = FindNearestHostileForEmp(m.transform.position);
                    if (origSender == null)
                        continue;

                    m.NetworkownerID = AC4Session.PlayerUnitId;
                    try
                    {
                        if (playerHq != null)
                        {
                            m.NetworkHQ = playerHq;
                            playerHq.RpcUpdateTrackingInfo(origSender.persistentID);
                        }
                    }
                    catch { }

                    Vector3 tgtPos = AC4FCS.GetTargetAimPoint(origSender);
                    Vector3 tgtVel = AC4FCS.GetUnitVelocity(origSender);
                    Vector3 toSender = (tgtPos - m.transform.position).normalized;
                    if (m.rb != null)
                    {
                        float spd = Mathf.Max(m.rb.linearVelocity.magnitude, 240f);
                        m.rb.linearVelocity = toSender * spd;
                        m.rb.angularVelocity = Vector3.zero;
                        m.transform.rotation = Quaternion.LookRotation(toSender);
                    }
                    try
                    {
                        m.SetTarget(origSender);
                        m.SetAimpoint(tgtPos.ToGlobalPosition(), tgtVel);
                        m.SetProxyFuse(origSender.GetRandomPart()?.transform ?? origSender.transform, origSender.rb);
                    }
                    catch { }

                    _hijackedNoMissiles[m.GetInstanceID()] = (origSender, Time.time + 18f);
                    AC4VfxBank.SpawnEnergyBeam(center, m.transform.position, empCol, 0.35f, 0.32f, true, -toSender, false);
                    hacked++;
                }
            }

            AC4VfxBank.SpawnEmpHackPulse(center, empCol, 115f);
            AC4SfxBank.Play2D("se_bombs", 5, 0.72f);
            AC4Session.PlayerUnit?.TriggerECM(3.2f);
            if (hacked > 0)
            {
                AC4VoiceManager.Play("emp_hack", 16f, highPriority: true);
                AC4Session.SetToast($"EMP RETURN TO SENDER: {hacked} MISSILE(S) HIJACKED!", 2.8f);
            }
            else
                AC4Session.SetToast("EMP PULSE DISCHARGED (ECM ACTIVE)", 1.8f);
        }

        internal static IDamageable ResolveTargetDamageable(Unit u)
        {
            if (u == null) return null;
            if (u is AC4ArmsFortUnit afUnit)
            {
                var afRecv = afUnit.GetBestDamageReceiverNear(u.transform.position);
                if (afRecv != null) return afRecv;
            }
            if (u is AC4NextUnit)
            {
                var nextRecv = u.GetComponent<AC4DamageReceiver>();
                if (nextRecv != null) return nextRecv;
            }
            if (u.partLookup != null)
            {
                for (int i = 0; i < u.partLookup.Count; i++)
                {
                    var p = u.partLookup[i];
                    if (p != null && p.hitPoints > 0f) return p;
                }
            }
            var dmgs = u.GetComponentsInChildren<IDamageable>(true);
            if (dmgs == null || dmgs.Length == 0) return null;
            for (int i = 0; i < dmgs.Length; i++)
            {
                if (dmgs[i] is UnitPart up && up.hitPoints > 0f) return up;
            }
            return dmgs[0];
        }

        private static bool IsPlayerDealer(PersistentID dealerId)
        {
            if (!AC4Session.IsPiloting && AC4Session.PlayerUnit == null) return false;
            if (!dealerId.IsValid) return true;
            return AC4Session.PlayerUnit != null && dealerId == AC4Session.PlayerUnitId;
        }

        internal static void ApplyUnitAreaDamage(
            Unit u, float pierce, float blast, float fire, float impact, PersistentID dealerId,
            Vector3? shockwaveOrigin = null, float shockOverpressure = 0f, float shockPower = 0f)
        {
            if (u == null || u.Networkdisabled) return;
            if (dealerId.IsValid && u.persistentID == dealerId) return;
            if (!dealerId.IsValid && u == AC4Session.PlayerUnit) return;
            var targetDmg = ResolveTargetDamageable(u);
            if (targetDmg == null) return;
            if (shockwaveOrigin.HasValue)
            {
                try { targetDmg.TakeShockwave(shockwaveOrigin.Value, shockOverpressure, shockPower); } catch { }
            }
            if (targetDmg is AC4DamageReceiver ac4Recv)
            {
                float totalAc4 = (pierce + blast + fire * 0.5f) * 36f;
                float shredAc4 = (impact + blast * 0.7f) * 32f;
                ac4Recv.TakeAC4Damage(totalAc4, shredAc4, pierce + blast + fire * 0.5f, dealerId);
            }
            else if (targetDmg is AC4AfDamageReceiver afRecv)
            {
                if (AC4AfDamageReceiver.IsNextGradeDealer(dealerId))
                {
                    float totalAc4 = (pierce + blast + fire * 0.5f) * 36f;
                    float shredAc4 = (impact + blast * 0.7f) * 32f;
                    afRecv.TakeAC4NextDamage(totalAc4, shredAc4, afRecv.transform.position, dealerId, IsPlayerDealer(dealerId) && !AC4Session.IsSelfOrAlly(u));
                    return;
                }
                afRecv.TakeDamage(pierce, blast, 1f, fire, impact, dealerId);
                return;
            }
            else
            {
                try { targetDmg.TakeDamage(pierce, blast, 1f, fire, impact, dealerId); } catch { }
            }
            if (IsPlayerDealer(dealerId) && !AC4Session.IsSelfOrAlly(u) && (pierce + blast + impact) > 0.5f)
                AC4HUD.NotifyHitMarker((pierce + blast) >= 130f || u.disabled);
        }

        private static readonly Collider[] _afOverlapHits = new Collider[64];
        private static readonly HashSet<AC4AfSubPart> _afHitDedup = new HashSet<AC4AfSubPart>();

        internal static void ApplyExplosionToAfSubParts(Vector3 center, float radius, float pierce, float blast, float fire, float impact, PersistentID dealerId, Collider excludeDirectCol)
        {
            if (AC4ArmsFortUnit.ActiveAFs.Count == 0 || radius <= 0.1f) return;
            int cnt = Physics.OverlapSphereNonAlloc(center, radius, _afOverlapHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            _afHitDedup.Clear();
            bool isPlayer = IsPlayerDealer(dealerId);
            bool isNext = AC4AfDamageReceiver.IsNextGradeDealer(dealerId);
            for (int i = 0; i < cnt; i++)
            {
                var c = _afOverlapHits[i];
                if (c == null || c == excludeDirectCol) continue;
                var recv = c.GetComponent<AC4AfDamageReceiver>() ?? c.GetComponentInParent<AC4AfDamageReceiver>();
                if (recv == null || recv.AfUnit == null || recv.SubPart == null || !_afHitDedup.Add(recv.SubPart)) continue;
                if (dealerId.IsValid && recv.AfUnit.persistentID == dealerId) continue;
                if (isPlayer && AC4Session.IsSelfOrAlly(recv.AfUnit)) continue;

                float dist = Vector3.Distance(center, c.ClosestPoint(center));
                float fall = Mathf.Clamp(1f - (dist / radius) * 0.65f, 0.2f, 1f);
                if (isNext)
                {
                    float tot = (pierce + blast * 1.15f + fire * 0.5f) * 36f * fall;
                    float shr = (impact + blast * 0.7f) * 32f * fall;
                    recv.TakeAC4NextDamage(tot, shr, center, dealerId, isPlayer);
                }
                else
                {
                    recv.TakeDamage(pierce * fall, blast * fall, 1f, fire * fall, impact * fall, dealerId);
                }
            }
            _afHitDedup.Clear();
        }

        internal static void ApplyDamageToHit(Collider col, Vector3 hitPos, float pierce, float blast, float impact, PersistentID dealerId)
        {
            if (col == null) return;
            var dmg = col.GetComponentInParent<IDamageable>();
            if (dmg != null)
            {
                var hitUnit = dmg.GetUnit();
                if (hitUnit != null && ((dealerId.IsValid && hitUnit.persistentID == dealerId) || (!dealerId.IsValid && hitUnit == AC4Session.PlayerUnit)))
                    return;
                if (dmg is UnitPart up && up.hitPoints <= 0f && up.parentUnit != null && !up.parentUnit.disabled)
                {
                    ApplyUnitAreaDamage(up.parentUnit, pierce, blast, blast * 0.3f, impact, dealerId);
                    return;
                }
                if (dmg is AC4DamageReceiver ac4Recv)
                {
                    float totalAc4 = (pierce + blast * 1.15f) * 36f;
                    float shredAc4 = (impact + blast * 0.7f) * 32f;
                    ac4Recv.TakeAC4Damage(totalAc4, shredAc4, pierce + blast, dealerId);
                }
                else if (dmg is AC4AfDamageReceiver afRecv)
                {
                    if (AC4AfDamageReceiver.IsNextGradeDealer(dealerId))
                    {
                        float totalAc4 = (pierce + blast * 1.15f) * 36f;
                        float shredAc4 = (impact + blast * 0.7f) * 32f;
                        afRecv.TakeAC4NextDamage(totalAc4, shredAc4, hitPos, dealerId, IsPlayerDealer(dealerId) && (hitUnit == null || !AC4Session.IsSelfOrAlly(hitUnit)));
                    }
                    else
                    {
                        afRecv.TakeDamage(pierce, blast, 1f, blast * 0.3f, impact, dealerId);
                    }
                    return;
                }
                else
                {
                    try { dmg.TakeDamage(pierce, blast, 1f, blast * 0.3f, impact, dealerId); } catch { }
                }
                if (IsPlayerDealer(dealerId) && (hitUnit == null || !AC4Session.IsSelfOrAlly(hitUnit)) && (pierce + blast + impact) > 0.5f)
                    AC4HUD.NotifyHitMarker((pierce + blast) >= 130f || (hitUnit != null && hitUnit.disabled));
                return;
            }
            var unit = col.GetComponentInParent<Unit>();
            if (unit != null)
                ApplyUnitAreaDamage(unit, pierce, blast, blast * 0.3f, impact, dealerId);
        }

        public int RecoverAmmoOnKill(float fraction)
        {
            if (fraction <= 0f) return 0;
            int totalAdded = 0;
            AC4WeaponSlotState[] slots = { slotArmR, slotArmL, slotBackR, slotBackL, slotShoulder };
            for (int i = 0; i < slots.Length; i++)
            {
                var st = slots[i];
                if (st?.part?.weapon == null) continue;
                int maxTotal = Mathf.Max(1, st.part.weapon.magBullets * st.part.weapon.magCartridges);
                if (st.ammo >= maxTotal) continue;
                int add = Mathf.Max(1, Mathf.RoundToInt(maxTotal * fraction));
                int next = Mathf.Min(maxTotal, st.ammo + add);
                totalAdded += next - st.ammo;
                st.ammo = next;
                st.magAmmo = Mathf.Min(st.maxMag, Mathf.Max(st.magAmmo, st.ammo));
            }
            return totalAdded;
        }

        public bool PurgeSmartWeapon()
        {
            AC4WeaponSlotState[] order = { slotBackR, slotBackL, slotShoulder, slotArmR, slotArmL };
            // 1. Prefer empty weapons first
            for (int i = 0; i < order.Length; i++)
            {
                var st = order[i];
                if (st?.part != null && st.ammo <= 0)
                    return PurgeWeaponSlot(st.slotName);
            }
            // 2. Otherwise purge heaviest equipped back/shoulder/arm weapon
            AC4WeaponSlotState heaviest = null;
            for (int i = 0; i < order.Length; i++)
            {
                var st = order[i];
                if (st?.part == null) continue;
                if (heaviest == null || st.part.weight > heaviest.part.weight)
                    heaviest = st;
            }
            return heaviest != null && PurgeWeaponSlot(heaviest.slotName);
        }

        public bool PurgeWeaponSlot(string slotName)
        {
            AC4WeaponSlotState st = slotName switch
            {
                "arm_r" => slotArmR,
                "arm_l" => slotArmL,
                "back_r" => slotBackR,
                "back_l" => slotBackL,
                "shoulder" => slotShoulder,
                _ => null
            };
            if (st?.part == null) return false;
            string purgedName = st.part.name;

            if (_h != null && _h.parts.TryGetValue(slotName, out var inst) && inst?.rootTransform != null)
            {
                GameObject debris = inst.rootTransform.gameObject;
                _h.parts.Remove(slotName);
                debris.transform.SetParent(null, true);
                var td = debris.AddComponent<AC4DebrisProp>();
                Vector3 kick = transform.right * (st.isRight ? 18f : -18f) + Vector3.up * 12f - transform.forward * 10f;
                td.velocity = (_motor != null ? _motor.velocity * 0.45f : Vector3.zero) + kick;
                td.angularVel = new Vector3(85f, 120f, 65f);
                td.life = 14f;
                AC4VfxBank.SpawnPaHitSpark(debris.transform.position, new Color(1f, 0.78f, 0.35f), Vector3.up, false);
            }

            // Clear slot state
            if (slotName == "arm_r") slotArmR = null;
            else if (slotName == "arm_l") slotArmL = null;
            else if (slotName == "back_r") slotBackR = null;
            else if (slotName == "back_l") slotBackL = null;
            else if (slotName == "shoulder") slotShoulder = null;

            // Recalculate effective weight & EN drain immediately!
            var baseLo = AC4SaveData.CloneLoadout(AC4SaveData.Current?.activeLoadout);
            if (slotArmR == null) baseLo.armUnitRId = 0;
            if (slotArmL == null) baseLo.armUnitLId = 0;
            if (slotBackR == null) baseLo.backUnitRId = 0;
            if (slotBackL == null) baseLo.backUnitLId = 0;
            if (slotShoulder == null) baseLo.shoulderId = 0;
            _specs = AC4Catalog.ComputeSpecs(baseLo);
            _motor?.UpdateSpecs(_specs);

            AC4SfxBank.PlayCue("se_bombs", 1, transform.position, 0.72f);
            AC4Session.SetToast($"PURGED {purgedName} — WEIGHT {_specs.totalWeight:N0}", 2.4f);
            AC4Multiplayer.BroadcastEvent(AC4NetEventKind.Purge, transform.position, Vector3.up, slotName);
            return true;
        }

        public bool SwapHangarWeapon(bool rightSide)
        {
            var lo = AC4SaveData.Current?.activeLoadout;
            if (lo == null) return false;
            int hangarId = rightSide ? lo.hangerRId : lo.hangerLId;
            if (hangarId <= 0)
            {
                AC4Session.SetToast($"No {(rightSide ? "RIGHT" : "LEFT")} hangar spare equipped.", 2.0f);
                return false;
            }
            var spare = AC4Catalog.GetPart("arm_unit", hangarId);
            if (spare?.weapon == null) return false;

            string slotName = rightSide ? "arm_r" : "arm_l";
            var curSlot = rightSide ? slotArmR : slotArmL;
            if (curSlot?.part != null)
                PurgeWeaponSlot(slotName);

            var muzzles = rightSide ? _h?.muzzleR : _h?.muzzleL;
            var newSlot = BuildSlot(slotName, spare, muzzles, rightSide);
            if (rightSide) { slotArmR = newSlot; lo.hangerRId = 0; }
            else { slotArmL = newSlot; lo.hangerLId = 0; }

            AC4SfxBank.PlayCue("se_ac", 12, transform.position, 0.85f);
            AC4Session.SetToast($"HANGAR DRAW ({(rightSide ? "R" : "L")}): {spare.name}", 2.5f);
            return true;
        }
    }

    public class AC4Projectile : MonoBehaviour
    {
        private Transform _owner;
        private PersistentID _ownerUnitId;
        private Unit _target;
        private Unit _magnetTarget;
        private float _magnetConeDot = 0.89f;
        private float _magnetTurnDeg;
        private float _magnetCatchRadius;
        private Vector3 _vel;
        private float _maxSpd;
        private float _turnDeg;
        private float _dmg;
        private float _pen;
        private float _blastR;
        private float _life;
        private float _age;
        private bool _isMissile;
        private bool _isEnemyMissile;
        private bool _flareable;
        private bool _flared;
        private bool _flareChecked;
        private Vector3 _decoyOffset;
        private bool _explosive;
        private Color _col;
        private GameObject _visObj;
        private List<ParticleSystem> _trails;
        private TrailRenderer _trailRend;
        private bool _detached;
        private static readonly RaycastHit[] _projRayHits = new RaycastHit[24];
        private static readonly List<Unit> _blastUnits = new List<Unit>(128);
        private static readonly Dictionary<int, float> _enemyFlareCooldowns = new Dictionary<int, float>();
        private static readonly List<int> _flareCdPrune = new List<int>(32);
        private static readonly List<AC4Projectile> _activeProjectiles = new List<AC4Projectile>(128);
        private static readonly HashSet<AC4Projectile> _liveEnemyMissiles = new HashSet<AC4Projectile>();

        public static int LiveEnemyMissileCount
        {
            get
            {
                if (_liveEnemyMissiles.Count > 0)
                    _liveEnemyMissiles.RemoveWhere(p => p == null);
                return _liveEnemyMissiles.Count;
            }
        }

        public static void ClearPausedParticlesAndTrails()
        {
            for (int i = _activeProjectiles.Count - 1; i >= 0; i--)
            {
                var p = _activeProjectiles[i];
                if (p == null)
                {
                    _activeProjectiles.RemoveAt(i);
                    continue;
                }
                if (p._trailRend != null) p._trailRend.Clear();
                if (p._trails != null)
                {
                    for (int t = 0; t < p._trails.Count; t++)
                    {
                        var ps = p._trails[t];
                        if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
                var allPs = p.GetComponentsInChildren<ParticleSystem>(true);
                for (int k = 0; k < allPs.Length; k++)
                {
                    if (allPs[k] != null) allPs[k].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        public void InitKinetic(Transform owner, Vector3 vel, float dmg, float pen, float blastRadius, Color col, bool explosive, float life = 3.2f, AC4PartDef part = null, PersistentID? ownerUnitIdOverride = null, Unit magnetTarget = null, float magnetConeDot = 0.89f, float magnetTurnDeg = 0f, float magnetCatchRadius = 0f)
        {
            _owner = owner; _ownerUnitId = ownerUnitIdOverride ?? AC4Session.PlayerUnitId; _vel = vel; _dmg = dmg; _pen = pen; _blastR = blastRadius; _col = col; _explosive = explosive; _life = life; _age = 0f;
            _magnetTarget = magnetTarget; _magnetConeDot = magnetConeDot; _magnetTurnDeg = magnetTurnDeg; _magnetCatchRadius = magnetCatchRadius;
            _visObj = AC4VfxBank.AttachKineticProjectileVisual(transform, part, col);
            _trailRend = GetComponent<TrailRenderer>();
            if (!_activeProjectiles.Contains(this)) _activeProjectiles.Add(this);
        }

        public void InitMissile(Transform owner, Unit target, Vector3 vel, float maxSpd, float turnDeg, float dmg, float blastRadius, Color col, PersistentID? ownerUnitIdOverride = null, bool flareable = false, bool countAsEnemyMissile = false)
        {
            _owner = owner; _ownerUnitId = ownerUnitIdOverride ?? AC4Session.PlayerUnitId; _target = target; _vel = vel; _maxSpd = maxSpd; _turnDeg = turnDeg; _dmg = dmg; _blastR = blastRadius; _col = col; _isMissile = true; _flareable = flareable; _isEnemyMissile = countAsEnemyMissile; _explosive = true; _life = 9.0f; _age = 0f;
            _visObj = AC4VfxBank.AttachMissileVisual(transform, col, out _trails, out _trailRend);
            if (!_activeProjectiles.Contains(this)) _activeProjectiles.Add(this);
            if (_isEnemyMissile) _liveEnemyMissiles.Add(this);
        }

        public static bool HasHostileMissileNear(Vector3 pos, PersistentID selfId, float rSqr)
        {
            for (int i = 0; i < _activeProjectiles.Count; i++)
            {
                var p = _activeProjectiles[i];
                if (p == null || !p._isMissile || p._ownerUnitId == selfId || p._flared) continue;
                if ((p.transform.position - pos).sqrMagnitude <= rSqr) return true;
            }
            return false;
        }

        public static int HijackHostileMissilesNear(Vector3 pos, float rSqr, Transform newOwnerT, PersistentID newOwnerId, Color arcCol)
        {
            int count = 0;
            for (int i = 0; i < _activeProjectiles.Count; i++)
            {
                var p = _activeProjectiles[i];
                if (p == null || !p._isMissile || p._ownerUnitId == newOwnerId) continue;
                if ((p.transform.position - pos).sqrMagnitude > rSqr) continue;

                Unit origShooter = null;
                if (p._ownerUnitId.IsValid) UnitRegistry.TryGetUnit(p._ownerUnitId, out origShooter);
                if ((origShooter == null || !AC4Session.IsTargetableHostile(origShooter)) && p._owner != null)
                    origShooter = p._owner.GetComponentInParent<Unit>();
                if (origShooter == null || !AC4Session.IsTargetableHostile(origShooter))
                {
                    if (UnitRegistry.allUnits != null)
                    {
                        float bestD = float.MaxValue;
                        for (int j = 0; j < UnitRegistry.allUnits.Count; j++)
                        {
                            var cand = UnitRegistry.allUnits[j];
                            if (!AC4Session.IsTargetableHostile(cand)) continue;
                            float d = (cand.transform.position - p.transform.position).sqrMagnitude;
                            if (d < bestD) { bestD = d; origShooter = cand; }
                        }
                    }
                }
                if (origShooter == null) continue;

                p.HijackReturnToSender(origShooter, newOwnerT, newOwnerId);
                AC4VfxBank.SpawnEnergyBeam(pos, p.transform.position, arcCol, 0.35f, 0.30f, true, (pos - p.transform.position).normalized, false);
                count++;
            }
            return count;
        }

        public void HijackReturnToSender(Unit senderTarget, Transform newOwnerT, PersistentID newOwnerId)
        {
            _target = senderTarget;
            _owner = newOwnerT;
            _ownerUnitId = newOwnerId;
            _flared = false;
            _flareChecked = true;
            if (_isEnemyMissile)
            {
                _isEnemyMissile = false;
                _liveEnemyMissiles.Remove(this);
            }
            _turnDeg = Mathf.Max(_turnDeg, 360f);
            _maxSpd = Mathf.Max(_maxSpd, 420f);
            _life = Mathf.Max(_life, 6.5f);
            Vector3 dir = (AC4FCS.GetTargetAimPoint(senderTarget) - transform.position).normalized;
            _vel = dir * Mathf.Max(_vel.magnitude, 240f);
            _col = new Color(0.25f, 0.90f, 1.0f);
        }

        private void CheckEnemyFlareCountermeasure()
        {
            if (_flareChecked || _flared || !_flareable || _target == null || _target.disabled || _target.Networkdisabled)
                return;

            float distSqr = (_target.transform.position - transform.position).sqrMagnitude;
            if (_age < 0.35f || distSqr > 1350f * 1350f)
                return;

            _flareChecked = true;

            // Check if target already has an active decoy flare IR source burning nearby
            try
            {
                var ir = _target.GetIRSource();
                if (ir != null && ir.flare && UnityEngine.Random.value < 0.72f)
                {
                    DivertToFlare(ir.transform != null ? ir.transform.position : _target.transform.position);
                    return;
                }
            }
            catch { }

            int tgtId = _target.GetInstanceID();
            float now = Time.unscaledTime;
            if (_enemyFlareCooldowns.Count > 64)
            {
                _flareCdPrune.Clear();
                foreach (var kv in _enemyFlareCooldowns)
                {
                    if (now > kv.Value + 4f) _flareCdPrune.Add(kv.Key);
                }
                for (int i = 0; i < _flareCdPrune.Count; i++) _enemyFlareCooldowns.Remove(_flareCdPrune[i]);
                if (_enemyFlareCooldowns.Count > 256) _enemyFlareCooldowns.Clear();
                _flareCdPrune.Clear();
            }
            if (_enemyFlareCooldowns.TryGetValue(tgtId, out float readyAt) && now < readyAt)
                return;

            float cd = AC4SaveData.Current?.difficulty switch
            {
                AC4Difficulty.Easy => 7.5f,
                AC4Difficulty.Hard => 4.0f,
                AC4Difficulty.Raven => 3.0f,
                _ => 5.5f
            };

            if (_target is Aircraft ac)
            {
                bool hasFlares = ac.countermeasureManager != null && ac.countermeasureManager.GetFlareAmmoProportion() > 0.01f;
                if (hasFlares)
                {
                    _enemyFlareCooldowns[tgtId] = now + cd;
                    try { ac.countermeasureManager.PopFlares(); } catch { }
                    if (UnityEngine.Random.value < 0.72f)
                        DivertToFlare(ac.transform.position + ac.transform.right * UnityEngine.Random.Range(-32f, 32f) - Vector3.up * 18f);
                }
            }
            else if (_target is AC4NextUnit enemyNext && !enemyNext.IsLocalPlayerOwned)
            {
                var ai = enemyNext.GetComponent<AC4EnemyAI>();
                if (ai != null && ai.TryPopCountermeasureFlare(transform.position, cd))
                {
                    _enemyFlareCooldowns[tgtId] = now + cd;
                    if (UnityEngine.Random.value < 0.75f)
                        DivertToFlare(enemyNext.transform.position + enemyNext.transform.right * UnityEngine.Random.Range(-28f, 28f) + Vector3.up * 12f);
                }
            }
            else if (_target is AC4NextUnit playerNext && playerNext.IsLocalPlayerOwned)
            {
                if (playerNext.HasActiveFlares && UnityEngine.Random.value < 0.72f)
                {
                    DivertToFlare(playerNext.ActiveFlareWorldPos);
                }
            }
        }

        private void DivertToFlare(Vector3 decoyWorld)
        {
            _flared = true;
            _target = null;
            _decoyOffset = (decoyWorld - transform.position).normalized + new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f), UnityEngine.Random.Range(-0.2f, 0.45f), UnityEngine.Random.Range(-0.4f, 0.4f));
            if (_decoyOffset.sqrMagnitude > 0.01f) _decoyOffset.Normalize();
            _life = Mathf.Min(_life, 0.72f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            _life -= dt;
            if (_life <= 0f)
            {
                if (_flared)
                    AC4VfxBank.SpawnExplosion(transform.position, 0.65f, new Color(1f, 0.85f, 0.35f), Vector3.up, false);
                CleanupTrails();
                Destroy(gameObject);
                return;
            }

            if (_isMissile)
            {
                if (_target == AC4Session.PlayerUnit && !_flared && (_target.transform.position - transform.position).sqrMagnitude < 3200f * 3200f)
                    AC4Session.PlayerUnit?.NotifyIncomingMissile(transform.position);
                CheckEnemyFlareCountermeasure();
                if (_flared)
                {
                    float spd = Mathf.MoveTowards(_vel.magnitude, _maxSpd * 0.9f, dt * 80f);
                    Vector3 newDir = Vector3.RotateTowards(_vel.normalized, _decoyOffset, _turnDeg * 1.4f * Mathf.Deg2Rad * dt, 0f);
                    _vel = newDir * spd;
                }
                else if (_target != null && !_target.Networkdisabled)
                {
                    Vector3 aim = AC4FCS.GetTargetAimPoint(_target);
                    Vector3 tgtVel = AC4FCS.GetUnitVelocity(_target);
                    float lead = Mathf.Clamp(Vector3.Distance(transform.position, aim) / Mathf.Max(80f, _vel.magnitude), 0f, 1.4f);
                    Vector3 desired = ((aim + tgtVel * lead) - transform.position).normalized;
                    float spd = Mathf.MoveTowards(_vel.magnitude, _maxSpd, dt * 160f);
                    Vector3 newDir = Vector3.RotateTowards(_vel.normalized, desired, _turnDeg * Mathf.Deg2Rad * dt, 0f);
                    _vel = newDir * spd;
                }
            }
            else if (_life < 2.2f && _dmg <= 0f)
            {
                _vel += Vector3.down * 14f * dt; // flare gravity
            }
            else if (_magnetTarget != null && _magnetTurnDeg > 0.1f && !_magnetTarget.disabled && !_magnetTarget.Networkdisabled && _vel.sqrMagnitude > 4f)
            {
                Vector3 tgtAim = AC4FCS.GetTargetAimPoint(_magnetTarget);
                Vector3 tgtVel = AC4FCS.GetUnitVelocity(_magnetTarget);
                float curSpd = _vel.magnitude;
                float toDist = Vector3.Distance(transform.position, tgtAim);
                float lead = AC4FCS.SolveInterceptTime(tgtAim - transform.position, tgtVel, curSpd, 1.25f);
                Vector3 toLead = (tgtAim + tgtVel * lead) - transform.position;
                if (toLead.sqrMagnitude > 1f)
                {
                    Vector3 curDir = _vel / curSpd;
                    Vector3 desired = toLead.normalized;
                    float align = Vector3.Dot(curDir, desired);
                    float activeCone = toDist < 260f ? 0.25f : (toDist < 700f ? Mathf.Min(_magnetConeDot, 0.70f) : _magnetConeDot);
                    if (align >= activeCone)
                    {
                        float turnBoost = toDist < 260f ? 3.1f : (toDist < 700f ? 1.75f : 1.0f);
                        Vector3 steered = Vector3.RotateTowards(curDir, desired, _magnetTurnDeg * turnBoost * Mathf.Deg2Rad * dt, 0f);
                        _vel = steered * curSpd;
                    }
                }
            }

            Vector3 step = _vel * dt;
            float dist = step.magnitude;
            if (_dmg > 0f && dist > 0.01f)
            {
                Vector3 moveDir = step / dist;
                int hitCount = Physics.RaycastNonAlloc(transform.position, moveDir, _projRayHits, dist + 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                RaycastHit bestHit = default;
                float bestDist = float.MaxValue;
                for (int i = 0; i < hitCount; i++)
                {
                    var h = _projRayHits[i];
                    if (h.collider == null) continue;
                    if (_owner != null && h.collider.transform.IsChildOf(_owner)) continue;
                    if (h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        bestHit = h;
                    }
                }
                // Swept closest-point proximity hit envelope against magnetized target (prevents collider gaps & frame-step tunneling)
                if (_magnetTarget != null && !_magnetTarget.disabled && !_magnetTarget.Networkdisabled
                    && (bestDist == float.MaxValue || bestHit.collider.GetComponentInParent<IDamageable>() == null))
                {
                    Vector3 tgtAim = AC4FCS.GetTargetAimPoint(_magnetTarget);
                    Vector3 toAim = tgtAim - transform.position;
                    float projAlong = Mathf.Clamp(Vector3.Dot(toAim, moveDir), 0f, dist);
                    if (projAlong <= bestDist + 1.0f)
                    {
                        Vector3 closestPt = transform.position + moveDir * projAlong;
                        float missDist = Vector3.Distance(closestPt, tgtAim);
                        float envelope = _magnetTarget is AC4NextUnit
                            ? 5.5f
                            : Mathf.Clamp(_magnetTarget.maxRadius * 0.85f, 3.8f, 8.5f);
                        envelope = Mathf.Max(envelope, _magnetCatchRadius);
                        if (missDist <= envelope)
                        {
                            DetonateDirectOnUnit(_magnetTarget, Vector3.Lerp(closestPt, tgtAim, 0.65f), -moveDir);
                            return;
                        }
                    }
                }
                // Generous proximity catch radius for player gunshots against hostile units
                if (_magnetCatchRadius > 0.1f && (bestDist == float.MaxValue || bestHit.collider.GetComponentInParent<IDamageable>() == null))
                {
                    float catchLen = Mathf.Min(dist + 0.8f, bestDist);
                    int sCount = Physics.SphereCastNonAlloc(transform.position, _magnetCatchRadius, moveDir, _projRayHits, catchLen, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    float bestUnitDist = bestDist;
                    RaycastHit bestUnitHit = default;
                    for (int i = 0; i < sCount; i++)
                    {
                        var h = _projRayHits[i];
                        if (h.collider == null || (_owner != null && h.collider.transform.IsChildOf(_owner))) continue;
                        var uHit = h.collider.GetComponentInParent<Unit>();
                        if (uHit == null || !AC4Session.IsTargetableHostile(uHit)) continue;
                        if (h.distance < bestUnitDist)
                        {
                            bestUnitDist = h.distance;
                            bestUnitHit = h;
                        }
                    }
                    if (bestUnitDist < bestDist)
                    {
                        bestDist = bestUnitDist;
                        bestHit = bestUnitHit;
                    }
                }
                if (bestDist < float.MaxValue)
                {
                    Detonate(bestHit.point, bestHit.normal, bestHit.collider);
                    return;
                }
            }

            if (_vel.sqrMagnitude > 1f)
                transform.rotation = Quaternion.LookRotation(_vel.normalized);
            transform.position += step;
        }

        private void DetonateDirectOnUnit(Unit u, Vector3 pos, Vector3 normal)
        {
            if (_explosive)
            {
                Detonate(pos, normal, null);
                AC4Weapons.ApplyUnitAreaDamage(u, _dmg * 0.45f, _dmg * 0.55f, _dmg * 0.25f, Mathf.Max(_pen, _dmg * 0.4f), _ownerUnitId);
                return;
            }
            AC4Weapons.ApplyUnitAreaDamage(u, _dmg, 0f, 0f, _pen, _ownerUnitId);
            AC4VfxBank.SpawnExplosion(pos, 0.55f, _col, normal, hitArmor: true);
            CleanupTrails();
            Destroy(gameObject);
        }

        private void Detonate(Vector3 pos, Vector3 normal, Collider directCol)
        {
            bool hitArmor = directCol != null && directCol.GetComponentInParent<IDamageable>() != null;
            if (_explosive)
            {
                AC4VfxBank.SpawnExplosion(pos, Mathf.Clamp(_blastR * 0.1f, 0.8f, 3.0f), _col, normal, hitArmor);
                AC4SfxBank.PlayCue("se_bombs", 8, pos, 0.85f);
                Unit directUnit = directCol != null ? directCol.GetComponentInParent<Unit>() : null;
                bool hitDirectInSphere = false;
                bool isPlayerProj = !_ownerUnitId.IsValid || _ownerUnitId == AC4Session.PlayerUnitId;
                float blastRSqr = _blastR * _blastR;
                _blastUnits.Clear();
                if (NetworkSceneSingleton<LevelInfo>.i != null)
                    BattlefieldGrid.GetUnitsInRangeNonAlloc(pos.ToGlobalPosition(), _blastR + 20f, _blastUnits);
                else if (UnitRegistry.allUnits != null)
                    _blastUnits.AddRange(UnitRegistry.allUnits);
                for (int i = 0; i < _blastUnits.Count; i++)
                {
                    var u = _blastUnits[i];
                    if (u == null) continue;
                    if (_ownerUnitId.IsValid && u.persistentID == _ownerUnitId) continue;
                    float dSqr = (pos - u.transform.position).sqrMagnitude;
                    if (dSqr > blastRSqr) continue;
                    if (isPlayerProj && AC4Session.IsSelfOrAlly(u)) continue;
                    float d = Mathf.Sqrt(dSqr);
                    if (u == directUnit) hitDirectInSphere = true;
                    float falloff = 1f - (d / _blastR) * 0.7f;
                    AC4Weapons.ApplyUnitAreaDamage(u, 0f, _dmg * falloff, _dmg * 0.25f, _dmg * 0.35f, _ownerUnitId);
                }
                _blastUnits.Clear();
                if (directCol != null && !hitDirectInSphere)
                {
                    AC4Weapons.ApplyDamageToHit(directCol, pos, _dmg * 0.35f, _dmg * 0.65f, _pen, _ownerUnitId);
                }
                AC4Weapons.ApplyExplosionToAfSubParts(pos, _blastR, 0f, _dmg, _dmg * 0.25f, _dmg * 0.35f, _ownerUnitId, directCol);
            }
            else
            {
                AC4Weapons.ApplyDamageToHit(directCol, pos, _dmg, 0f, _pen, _ownerUnitId);
                AC4VfxBank.SpawnExplosion(pos, 0.45f, _col, normal, hitArmor);
            }
            CleanupTrails();
            Destroy(gameObject);
        }

        private void CleanupTrails()
        {
            if (_isEnemyMissile) _liveEnemyMissiles.Remove(this);
            _activeProjectiles.Remove(this);
            if (_detached) return;
            _detached = true;
            AC4VfxBank.DetachAndFadeTrails(_trails, _trailRend, _visObj);
        }

        private void OnDestroy()
        {
            CleanupTrails();
        }
    }
}
