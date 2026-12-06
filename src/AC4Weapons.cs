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

        public bool IsLaser => part?.weapon != null && (
            part.weapon.damageType.Equals("Energy", StringComparison.OrdinalIgnoreCase)
            || part.subCategory.Contains("LASER")
            || part.subCategory.Contains("HI-LASER")
            || part.subCategory.Contains("PULSE")
            || part.subCategory.Contains("PLASMA")
            || part.subCategory.Contains("KOJIMA"));

        public bool IsBlade => part?.weapon != null && (
            part.weapon.prog == "BLADE"
            || part.subCategory.Contains("BLADE")
            || part.subCategory.Contains("PILE")
            || part.subCategory.Contains("KOJIMA BLADE"));

        public bool IsMissile => part?.weapon != null && (
            part.weapon.prog == "MIS"
            || part.subCategory.Contains("MISSILE"));

        public bool IsRocket => part?.weapon != null && part.subCategory.Contains("ROCKET");
        public bool IsFlare => part?.weapon != null && (part.subCategory.Contains("FLARE") || part.weapon.dispType == "FLARE");
        public bool IsRailgun => part?.weapon != null && part.subCategory.Contains("RAILGUN");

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

        private static readonly RaycastHit[] _weaponRayHits = new RaycastHit[32];
        private static readonly List<Unit> _unitScratch = new List<Unit>(128);

        public void Init(AC4AssemblyHandles h, AC4Animator anim, AC4Resources res, AC4FCS fcs, AC4Motor motor, AC4Loadout lo)
        {
            _h = h; _anim = anim; _res = res; _fcs = fcs; _motor = motor;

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
            return new AC4WeaponSlotState
            {
                slotName = slotName,
                part = p,
                muzzles = muzzles ?? new List<Transform>(),
                ammo = total,
                maxMag = Mathf.Max(1, p.weapon.magBullets),
                magAmmo = Mathf.Max(1, p.weapon.magBullets),
                isRight = isR,
            };
        }

        public void Step(float dt, bool playerControlled)
        {
            bool inputOpen = playerControlled && !AC4GarageUI.IsOpen;
            bool holdR = inputOpen && (Input.GetMouseButton(0) || Input.GetKey(KeyCode.F));
            bool holdL = inputOpen && Input.GetMouseButton(1);
            bool holdBR = inputOpen && (Input.GetKey(KeyCode.Alpha1) || Input.GetKey(KeyCode.Q));
            bool holdBL = inputOpen && (Input.GetKey(KeyCode.Alpha2) || Input.GetKey(KeyCode.E));
            bool holdSh = inputOpen && (Input.GetKey(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.R));

            TickSlot(slotArmR, dt, holdR);
            TickSlot(slotArmL, dt, holdL);
            TickSlot(slotBackR, dt, holdBR);
            TickSlot(slotBackL, dt, holdBL);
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

            _anim?.SetSlotTriggerHeld(st.slotName, st.isRight, IsSlotTriggerFiring(st, firePressed));

            // Keep missile bay / folding back doors open automatically while FCS locks onto an enemy!
            if (st.IsMissile && _fcs != null && _fcs.primaryTarget != null && st.ammo > 0)
                _anim?.OpenPart(st.slotName, 0.85f);

            if (st.cooldown > 0f) st.cooldown -= dt;
            if (st.magReloadTimer > 0f)
            {
                st.magReloadTimer -= dt;
                if (st.magReloadTimer <= 0f)
                    st.magAmmo = Mathf.Min(st.maxMag, st.ammo);
            }

            // Continue burst salvo (missiles / burst volleys)
            if (st.burstRemaining > 0)
            {
                st.burstTimer -= dt;
                if (st.burstTimer <= 0f)
                {
                    st.burstRemaining--;
                    st.burstTimer = Mathf.Clamp(w.autoInterval / 60f, 0.04f, 0.25f);
                    LaunchSingleMissile(st, st.burstRemaining);
                }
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
            if (enCost > 0f && !_res.ConsumeEN(enCost))
                return;

            float cdSec = Mathf.Clamp(w.reloadFrames / 60f, 0.06f, 4.5f);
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
                int salvo = Mathf.Clamp(Mathf.Max(w.onceCnt, w.autoCnt), 1, 16);
                salvo = Mathf.Min(salvo, st.ammo);
                st.burstRemaining = salvo - 1;
                st.burstTimer = Mathf.Clamp(w.autoInterval / 60f, 0.04f, 0.18f);
                LaunchSingleMissile(st, salvo);
                st.ammo -= salvo;
            }
            else if (st.IsLaser)
            {
                FireLaserOrKojima(st);
                ConsumeBullet(st);
            }
            else
            {
                FireKineticOrExplosive(st);
                ConsumeBullet(st);
            }
        }

        private void ConsumeBullet(AC4WeaponSlotState st)
        {
            st.ammo = Mathf.Max(0, st.ammo - 1);
            st.magAmmo = Mathf.Max(0, st.magAmmo - 1);
            if (st.magAmmo <= 0 && st.ammo > 0 && st.part.weapon.magReloadFrames > 0)
            {
                st.magReloadTimer = Mathf.Clamp(st.part.weapon.magReloadFrames / 60f, 0.4f, 3.0f);
                if (st.part.weapon.reloadSe >= 0)
                    AC4SfxBank.PlayCue("se_weapon", st.part.weapon.reloadSe, transform.position, 0.7f);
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

        private void FireLaserOrKojima(AC4WeaponSlotState st)
        {
            var w = st.part.weapon;
            var m = NextMuzzle(st);
            Vector3 start = m.position;
            float speed = Mathf.Max(900f, w.initSpeed);
            Vector3 targetPt = _fcs.GetAimPoint(start, speed * 4f);
            Vector3 dir = (targetPt - start).normalized;

            float maxRng = Mathf.Max(850f, w.effectiveRange * 2.2f);
            Vector3 end = start + dir * maxRng;
            bool isKojima = st.part.subCategory.Contains("KOJIMA") || w.kojiDrain > 0;
            float dmg = Mathf.Clamp(w.damagePower * 0.032f, 22f, isKojima ? 320f : 210f);
            Color col = isKojima ? new Color(0.25f, 1.0f, 0.72f)
                      : st.part.subCategory.Contains("HI-LASER") ? new Color(0.95f, 0.35f, 1.0f)
                      : new Color(0.35f, 0.78f, 1.0f);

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
            if (bestDist < float.MaxValue)
            {
                end = bestHit.point;
                bool hitArmor = bestHit.collider.GetComponentInParent<IDamageable>() != null;
                ApplyDamageToHit(bestHit.collider, end, dmg, isKojima ? dmg * 0.8f : 0f, w.damagePen * 0.35f, AC4Session.PlayerUnitId);
                AC4VfxBank.SpawnExplosion(end, isKojima ? 2.2f : 0.85f, col, bestHit.normal, hitArmor);
                AC4SfxBank.PlayCue("se_bombs", isKojima ? 5 : 8, end, 0.8f);
            }

            float beamWidth = isKojima ? 1.45f : (st.part.subCategory.Contains("CANNON") ? 0.95f : 0.45f);
            AC4VfxBank.SpawnLaserBeam(start, end, col, beamWidth, isKojima ? 0.42f : 0.24f);
            AC4SfxBank.PlayCue("se_weapon", w.shootSe > 0 ? w.shootSe : 13, start, 0.9f);
        }

        private void FireKineticOrExplosive(AC4WeaponSlotState st)
        {
            var w = st.part.weapon;
            int pellets = Mathf.Max(1, w.onceCnt);
            float speed = Mathf.Clamp(w.initSpeed * 0.85f, 180f, 1800f);
            bool explosive = w.damageRadial > 0 || st.part.subCategory.Contains("BAZOOKA") || st.part.subCategory.Contains("GRENADE") || st.IsRocket;
            Color tracerCol = st.IsRailgun ? new Color(0.6f, 0.9f, 1f) : (explosive ? new Color(1f, 0.5f, 0.15f) : new Color(1f, 0.86f, 0.35f));

            var m0 = NextMuzzle(st);
            Vector3 targetPt = _fcs.GetAimPoint(m0.position, speed);
            Vector3 baseDir = (targetPt - m0.position).normalized;
            bool isAuto = st.part.subCategory.Contains("GATLING") || st.part.subCategory.Contains("MACHINE GUN") || w.reloadFrames <= 10;
            float spreadDeg = pellets > 1
                ? Mathf.Clamp((100 - w.precision) * 0.03f + 1.6f, 1.4f, 3.4f)
                : (isAuto ? Mathf.Clamp((100 - w.precision) * 0.012f + 0.25f, 0.2f, 1.05f)
                          : Mathf.Clamp((100 - w.precision) * 0.005f + 0.05f, 0.05f, 0.42f));

            AC4VfxBank.SpawnMuzzleFlash(
                m0.position,
                Quaternion.LookRotation(baseDir),
                tracerCol,
                explosive ? 1.55f : (st.IsRailgun ? 1.35f : 0.9f),
                isEnergy: st.IsRailgun);

            for (int i = 0; i < pellets; i++)
            {
                var m = (i == 0) ? m0 : NextMuzzle(st);
                Vector3 muzzleAimDir = (i == 0 || m == m0) ? baseDir : (targetPt - m.position).normalized;
                Vector3 dir = Quaternion.Euler(
                    UnityEngine.Random.Range(-spreadDeg, spreadDeg),
                    UnityEngine.Random.Range(-spreadDeg, spreadDeg), 0f) * muzzleAimDir;

                var projGo = new GameObject("AC4_Proj");
                projGo.transform.position = m.position + dir * 1.5f;
                projGo.transform.rotation = Quaternion.LookRotation(dir);
                var proj = projGo.AddComponent<AC4Projectile>();
                float rawDmg = explosive
                    ? Mathf.Clamp(w.damagePower * 0.042f / Mathf.Sqrt(pellets), 45f, 260f)
                    : Mathf.Clamp(w.damagePower * 0.035f / Mathf.Sqrt(pellets), 8f, st.IsRailgun ? 240f : 95f);
                float blastR = explosive ? Mathf.Clamp(w.damageRadial * 0.15f + 12f, 12f, 55f) : 0f;
                proj.InitKinetic(transform, dir * speed, rawDmg, w.damagePen * 0.04f, blastR, tracerCol, explosive, 3.2f, st.part);
            }

            AC4SfxBank.PlayCue("se_weapon", w.shootSe > 0 ? w.shootSe : 39, m0.position, 0.85f, UnityEngine.Random.Range(0.95f, 1.05f));
        }

        private void LaunchSingleMissile(AC4WeaponSlotState st, int targetIdxSeed)
        {
            var w = st.part.weapon;
            var m = NextMuzzle(st);
            Unit tgt = null;
            if (_fcs != null && _fcs.lockedTargets.Count > 0)
                tgt = _fcs.lockedTargets[Mathf.Abs(targetIdxSeed) % _fcs.lockedTargets.Count];

            // Determine launch direction: vertical VLS if back missile upward, else forward from hatch tube
            bool vertical = m.forward.y > 0.4f || (st.part.subCategory.Contains("VERTICAL") || (w.bullet != null && w.bullet.prog == 1));
            Vector3 initDir = vertical ? (Vector3.up * 0.85f + transform.forward * 0.35f).normalized : (transform.forward * 0.85f + m.forward * 0.35f).normalized;
            float spd = Mathf.Clamp(Mathf.Max(w.initSpeed, 140f) * 1.6f, 130f, 460f);

            AC4VfxBank.SpawnMuzzleFlash(m.position, Quaternion.LookRotation(initDir), new Color(1f, 0.65f, 0.25f), 1.05f, isEnergy: false);

            var mGo = new GameObject($"AC4_Missile_{st.part.name}");
            mGo.transform.position = m.position + initDir * 0.6f;
            mGo.transform.rotation = Quaternion.LookRotation(initDir);
            var mis = mGo.AddComponent<AC4Projectile>();
            float dmg = Mathf.Clamp(Mathf.Max(w.damagePower, 1500) * 0.045f, 65f, 210f);
            float turnRate = Mathf.Clamp((w.bullet?.homing ?? 2.5f) * 48f, 95f, 260f);
            mis.InitMissile(transform, tgt, initDir * spd, spd * 1.35f, turnRate, dmg, 18f, new Color(1f, 0.65f, 0.25f));

            AC4SfxBank.PlayCue("se_weapon", w.shootSe > 0 ? w.shootSe : 5, m.position, 0.78f, UnityEngine.Random.Range(0.94f, 1.06f));
        }

        private void ExecuteBladeSlash(AC4WeaponSlotState st)
        {
            var w = st.part.weapon;
            bool isPile = st.part != null && ((st.part.subCategory ?? "").Contains("PILE") || (st.part.subCategory ?? "").Contains("BUNKER"));
            _anim?.TriggerBlade(st.isRight, isPile);
            float range = Mathf.Max(34f, w.effectiveRange * 0.45f);
            Color c = st.part.subCategory.Contains("KOJIMA") ? new Color(0.25f, 1f, 0.72f) : new Color(0.35f, 0.82f, 1f);
            AC4VfxBank.SpawnBladeSlash(transform, Vector3.up * 5.2f + Vector3.forward * 2.5f, c, range, st.isRight);
            AC4SfxBank.PlayCue("se_weapon", w.shootSe > 0 ? w.shootSe : 30, transform.position, 0.95f);

            if (_motor != null)
            {
                Vector3 lungeDir = _fcs.primaryTarget != null ? (_fcs.primaryTarget.transform.position - transform.position).normalized : transform.forward;
                _motor.velocity = lungeDir * 95f;
            }

            if (UnitRegistry.allUnits != null)
            {
                Vector3 center = transform.position + transform.forward * (range * 0.45f) + Vector3.up * 5f;
                float hitRadius = range * 0.75f;
                float hitRadiusSqr = hitRadius * hitRadius;
                float dmg = Mathf.Clamp(Mathf.Max(w.damagePower, 8000) * 0.042f, 240f, 650f);
                PersistentID dealerId = AC4Session.PlayerUnitId;
                _unitScratch.Clear();
                _unitScratch.AddRange(UnitRegistry.allUnits);
                for (int i = 0; i < _unitScratch.Count; i++)
                {
                    var u = _unitScratch[i];
                    if (u == null || (u.transform.position - center).sqrMagnitude > hitRadiusSqr || AC4Session.IsSelfOrAlly(u)) continue;
                    ApplyUnitAreaDamage(u, dmg, 0f, 0f, dmg * 0.5f, dealerId);
                    AC4VfxBank.SpawnExplosion(u.transform.position, 1.6f, c, Vector3.up, true);
                }
                _unitScratch.Clear();
            }
        }

        private void DeployFlares(AC4WeaponSlotState st)
        {
            int cnt = Mathf.Clamp(st.part.weapon.onceCnt, 4, 16);
            for (int i = 0; i < cnt; i++)
            {
                Vector3 side = ((i & 1) == 0 ? transform.right : -transform.right) + transform.up * UnityEngine.Random.Range(0.2f, 0.7f) - transform.forward * 0.35f;
                var flGo = new GameObject("AC4_Flare");
                flGo.transform.position = transform.position + Vector3.up * 6f;
                var p = flGo.AddComponent<AC4Projectile>();
                p.InitKinetic(transform, side.normalized * UnityEngine.Random.Range(28f, 52f), 0f, 0f, 0f, new Color(1f, 0.9f, 0.45f), false, 2.4f, st.part);
            }
            st.ammo = Mathf.Max(0, st.ammo - 1);
            AC4SfxBank.PlayCue("se_weapon", st.part.weapon.shootSe > 0 ? st.part.weapon.shootSe : 1, transform.position, 0.8f);
        }

        internal static IDamageable ResolveTargetDamageable(Unit u)
        {
            if (u == null) return null;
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
            try { targetDmg.TakeDamage(pierce, blast, 1f, fire, impact, dealerId); } catch { }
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
                try { dmg.TakeDamage(pierce, blast, 1f, blast * 0.3f, impact, dealerId); } catch { }
                return;
            }
            var unit = col.GetComponentInParent<Unit>();
            if (unit != null)
                ApplyUnitAreaDamage(unit, pierce, blast, blast * 0.3f, impact, dealerId);
        }
    }

    public class AC4Projectile : MonoBehaviour
    {
        private Transform _owner;
        private PersistentID _ownerUnitId;
        private Unit _target;
        private Vector3 _vel;
        private float _maxSpd;
        private float _turnDeg;
        private float _dmg;
        private float _pen;
        private float _blastR;
        private float _life;
        private bool _isMissile;
        private bool _explosive;
        private Color _col;
        private GameObject _visObj;
        private List<ParticleSystem> _trails;
        private TrailRenderer _trailRend;
        private bool _detached;
        private static readonly RaycastHit[] _projRayHits = new RaycastHit[24];
        private static readonly List<Unit> _blastUnits = new List<Unit>(128);

        public void InitKinetic(Transform owner, Vector3 vel, float dmg, float pen, float blastRadius, Color col, bool explosive, float life = 3.2f, AC4PartDef part = null, PersistentID? ownerUnitIdOverride = null)
        {
            _owner = owner; _ownerUnitId = ownerUnitIdOverride ?? AC4Session.PlayerUnitId; _vel = vel; _dmg = dmg; _pen = pen; _blastR = blastRadius; _col = col; _explosive = explosive; _life = life;
            _visObj = AC4VfxBank.AttachKineticProjectileVisual(transform, part, col);
            _trailRend = GetComponent<TrailRenderer>();
        }

        public void InitMissile(Transform owner, Unit target, Vector3 vel, float maxSpd, float turnDeg, float dmg, float blastRadius, Color col, PersistentID? ownerUnitIdOverride = null)
        {
            _owner = owner; _ownerUnitId = ownerUnitIdOverride ?? AC4Session.PlayerUnitId; _target = target; _vel = vel; _maxSpd = maxSpd; _turnDeg = turnDeg; _dmg = dmg; _blastR = blastRadius; _col = col; _isMissile = true; _explosive = true; _life = 9.0f;
            _visObj = AC4VfxBank.AttachMissileVisual(transform, col, out _trails, out _trailRend);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _life -= dt;
            if (_life <= 0f) { CleanupTrails(); Destroy(gameObject); return; }

            if (_isMissile)
            {
                if (_target != null && !_target.Networkdisabled)
                {
                    Vector3 aim = AC4FCS.GetTargetAimPoint(_target);
                    Vector3 desired = (aim - transform.position).normalized;
                    float spd = Mathf.MoveTowards(_vel.magnitude, _maxSpd, dt * 160f);
                    Vector3 newDir = Vector3.RotateTowards(_vel.normalized, desired, _turnDeg * Mathf.Deg2Rad * dt, 0f);
                    _vel = newDir * spd;
                }
            }
            else if (_life < 2.2f && _dmg <= 0f)
            {
                _vel += Vector3.down * 14f * dt; // flare gravity
            }

            Vector3 step = _vel * dt;
            float dist = step.magnitude;
            if (_dmg > 0f && dist > 0.01f)
            {
                int hitCount = Physics.RaycastNonAlloc(transform.position, _vel.normalized, _projRayHits, dist + 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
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

        private void Detonate(Vector3 pos, Vector3 normal, Collider directCol)
        {
            bool hitArmor = directCol != null && directCol.GetComponentInParent<IDamageable>() != null;
            if (_explosive)
            {
                AC4VfxBank.SpawnExplosion(pos, Mathf.Clamp(_blastR * 0.1f, 0.8f, 3.0f), _col, normal, hitArmor);
                AC4SfxBank.PlayCue("se_bombs", 8, pos, 0.85f);
                Unit directUnit = directCol != null ? directCol.GetComponentInParent<Unit>() : null;
                bool hitDirectInSphere = false;
                if (UnitRegistry.allUnits != null)
                {
                    bool isPlayerProj = !_ownerUnitId.IsValid || _ownerUnitId == AC4Session.PlayerUnitId;
                    float blastRSqr = _blastR * _blastR;
                    _blastUnits.Clear();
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
                }
                if (directCol != null && !hitDirectInSphere)
                {
                    AC4Weapons.ApplyDamageToHit(directCol, pos, _dmg * 0.35f, _dmg * 0.65f, _pen, _ownerUnitId);
                }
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
