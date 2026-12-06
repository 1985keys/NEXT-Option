using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4EnemyManager
    {
        public static readonly List<AC4EnemyAI> ActiveEnemies = new List<AC4EnemyAI>();
        private static float _encounterCheckTimer = 30f;

        public static int ActiveCount
        {
            get
            {
                ActiveEnemies.RemoveAll(e => e == null || !e.gameObject.activeInHierarchy);
                return ActiveEnemies.Count;
            }
        }

        public static void TickEncounterRoll(float dt)
        {
            if (!AC4Session.IsPiloting || AC4GarageUI.IsOpen || AC4Session.PlayerNext == null)
                return;

            _encounterCheckTimer -= dt;
            if (_encounterCheckTimer > 0f) return;
            _encounterCheckTimer = 45f;

            TryRollSpawnEnemyAC();
        }

        public static void TryRollSpawnEnemyAC()
        {
            if (!AC4Session.IsPiloting || AC4Session.PlayerNext == null) return;
            if (ActiveCount >= 1) return;
            if (UnityEngine.Random.value >= 0.10f) return; // 10% chance while piloting an AC

            SpawnEnemyACNearby();
        }

        public static AC4EnemyAI SpawnEnemyACNearby()
        {
            var presets = AC4Catalog.Data?.presets;
            if (presets == null || presets.Count == 0 || AC4Session.PlayerNext == null) return null;

            var pr = presets[UnityEngine.Random.Range(0, presets.Count)];
            var lo = AC4Catalog.LoadoutFromPreset(pr);
            var specs = AC4Catalog.ComputeSpecs(lo);

            FactionHQ enemyHq = FindEnemyHQ();
            Vector3 playerPos = AC4Session.PlayerNext.transform.position;
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float dist = UnityEngine.Random.Range(650f, 980f);
            Vector3 spawnPos = playerPos + new Vector3(Mathf.Cos(angle) * dist, 120f, Mathf.Sin(angle) * dist);
            if (Physics.Raycast(spawnPos + Vector3.up * 400f, Vector3.down, out RaycastHit hit, 2500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                spawnPos.y = Mathf.Max(Datum.LocalSeaY + 2f, hit.point.y + 4f);
            else
                spawnPos.y = Mathf.Max(Datum.LocalSeaY + 5f, playerPos.y + 10f);

            var handles = AC4Assembler.Assemble(lo, withColliders: true);
            var root = handles.root;
            root.name = $"AC4_ENEMY_{lo.name}";
            root.transform.position = spawnPos;
            root.transform.LookAt(new Vector3(playerPos.x, spawnPos.y, playerPos.z));

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            root.AddComponent<Mirage.NetworkIdentity>();
            var unit = root.AddComponent<AC4NextUnit>();
            var anim = root.AddComponent<AC4Animator>();
            anim.Init(handles);

            var res = root.AddComponent<AC4Resources>();
            res.Init(specs, lo.colors.EyeColor);

            string unitName = string.IsNullOrEmpty(pr.pilot) ? $"HOSTILE NEXT {lo.name}" : $"{pr.pilot} // {lo.name}";
            unit.InitNextUnit(unitName, enemyHq, null, specs, isPlayerOwned: false);

            var recv = root.AddComponent<AC4DamageReceiver>();
            recv.resources = res;
            recv.unit = unit;
            unit.RegisterDamageable(recv);
            if (handles.hitboxes != null)
            {
                foreach (var hb in handles.hitboxes)
                {
                    if (hb != null && hb.gameObject != root && hb.gameObject.GetComponent<AC4DamageReceiver>() == null)
                    {
                        var sub = hb.gameObject.AddComponent<AC4DamageReceiver>();
                        sub.resources = res;
                        sub.unit = unit;
                    }
                }
            }

            var ai = root.AddComponent<AC4EnemyAI>();
            ai.Init(handles, anim, res, specs, lo, unit);
            ActiveEnemies.Add(ai);

            AC4Session.SetToast($"WARNING: HOSTILE NEXT [{unitName}] DETECTED NEARBY!", 5.0f);
            AC4SfxBank.Play2D("se_fe", 3, 0.75f);
            AC4Plugin.Log?.LogInfo($"Spawned Enemy AI NEXT '{unitName}' at {spawnPos}");
            return ai;
        }

        private static FactionHQ FindEnemyHQ()
        {
            FactionHQ myHq = AC4Session.PlayerFaction;
            var allHqs = FactionRegistry.GetAllHQs();
            if (allHqs != null)
            {
                foreach (var hq in allHqs)
                {
                    if (hq != null && hq != myHq && (myHq == null || hq.faction != myHq.faction))
                        return hq;
                }
            }
            return null;
        }
    }

    public class AC4EnemyAI : MonoBehaviour
    {
        private AC4AssemblyHandles _h;
        private AC4Animator _anim;
        private AC4Resources _res;
        private AC4Specs _specs;
        private AC4Loadout _lo;
        private AC4NextUnit _unit;

        private Vector3 _vel;
        private float _yawDeg;
        private float _strafeSign = 1f;
        private float _strafeTimer = 3f;
        private float _qbTimer;
        private float _qbCooldown = 2.5f;
        private int _qbDir;
        private int _qbSeq;
        private float _fireCooldownR = 0.8f;
        private float _fireCooldownL = 1.1f;
        private float _missileCooldown = 4.5f;
        private bool _wasGrounded = true;

        private AC4PartDef _armR;
        private AC4PartDef _armL;
        private AC4PartDef _backR;
        private static readonly RaycastHit[] _groundHits = new RaycastHit[16];

        public void Init(AC4AssemblyHandles handles, AC4Animator anim, AC4Resources res, AC4Specs specs, AC4Loadout lo, AC4NextUnit unit)
        {
            _h = handles;
            _anim = anim;
            _res = res;
            _specs = specs;
            _lo = lo;
            _unit = unit;
            _yawDeg = transform.eulerAngles.y;
            _armR = AC4Catalog.GetPart("arm_unit", lo.armUnitRId);
            _armL = AC4Catalog.GetPart("arm_unit", lo.armUnitLId);
            _backR = AC4Catalog.GetPart("back_unit", lo.backUnitRId);
        }

        private void Update()
        {
            if (_res == null || _unit == null || _unit.Networkdisabled) return;
            if (_res.currentAP <= 0f)
            {
                try { _unit.ReportKilled(); } catch { }
                _unit.MarkKilledOrRemoved();
                AC4VfxBank.SpawnExplosion(transform.position + Vector3.up * 6f, 2.8f, new Color(1f, 0.45f, 0.15f));
                AC4SfxBank.PlayCue("se_bombs", 5, transform.position, 0.9f);
                AC4SaveData.Current.credits += 120000;
                AC4SaveData.MarkDirty();
                AC4Session.SetToast($"TARGET DESTROYED: {_unit.unitName} (+120,000 COAM)", 4.0f);
                Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;
            Unit target = AC4Session.PlayerUnit != null && !AC4Session.PlayerUnit.Networkdisabled ? AC4Session.PlayerUnit : null;

            float surfaceY = SampleGroundY(transform.position);
            bool grounded = transform.position.y <= surfaceY + 0.8f && _vel.y <= 3f;
            bool justLanded = grounded && !_wasGrounded && _vel.y < -6f;
            _wasGrounded = grounded;

            _strafeTimer -= dt;
            if (_strafeTimer <= 0f)
            {
                _strafeSign = -_strafeSign;
                _strafeTimer = UnityEngine.Random.Range(2.4f, 4.8f);
            }

            Vector3 toTarget = target != null ? (target.transform.position - transform.position) : transform.forward * 300f;
            float dist = toTarget.magnitude;
            float desiredYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            float turnDiff = Mathf.DeltaAngle(_yawDeg, desiredYaw);
            float yawStep = Mathf.Clamp(turnDiff, -165f * dt, 165f * dt);
            _yawDeg += yawStep;
            transform.rotation = Quaternion.Euler(0f, _yawDeg, 0f);

            // AC4 Lynx AI movement: close to 350-550m, circle-strafe, periodic Quick Boost & vertical hops
            float fwdIn = dist > 560f ? 1f : (dist < 240f ? -0.65f : 0.25f);
            float strafeIn = _strafeSign * 0.9f;

            _qbCooldown -= dt;
            _qbTimer -= dt;
            bool isQb = _qbTimer > 0f;
            if (_qbCooldown <= 0f && dist < 1400f && _res.ConsumeEN(4000f))
            {
                _qbDir = _strafeSign > 0f ? 3 : 2;
                Vector3 qbVec = transform.TransformDirection(new Vector3(_strafeSign, 0.15f, fwdIn * 0.4f)).normalized;
                _vel = qbVec * UnityEngine.Random.Range(72f, 115f);
                _qbTimer = 0.24f;
                _qbCooldown = UnityEngine.Random.Range(2.2f, 4.2f);
                _qbSeq++;
                isQb = true;
                AC4VfxBank.SpawnQuickBoostBurst(transform.position + Vector3.up * 5f, -qbVec, _lo.colors.EyeColor, 1.1f);
                AC4SfxBank.PlayCue("se_booster", 3, transform.position, 0.7f);
            }
            else if (!isQb)
            {
                float moveSpd = _specs != null ? Mathf.Clamp(_specs.maxMoveSpeed * 0.75f, 38f, 95f) : 55f;
                Vector3 wish = transform.TransformDirection(new Vector3(strafeIn, 0f, fwdIn)).normalized * moveSpd;
                _vel.x = Mathf.Lerp(_vel.x, wish.x, dt * 4.5f);
                _vel.z = Mathf.Lerp(_vel.z, wish.z, dt * 4.5f);
            }

            if (target != null && target.transform.position.y > transform.position.y + 22f && _res.ConsumeEN(3000f * dt))
                _vel.y = Mathf.MoveTowards(_vel.y, 26f, dt * 45f);
            else if (grounded)
                _vel.y = 0f;
            else
                _vel.y -= 24f * dt;

            transform.position += _vel * dt;
            float postY = SampleGroundY(transform.position);
            if (transform.position.y < postY)
            {
                transform.position = new Vector3(transform.position.x, postY, transform.position.z);
                _vel.y = 0f;
            }

            _res.Tick(dt, false, true);

            if (_anim != null)
            {
                Vector3 localDir = transform.InverseTransformDirection(toTarget.normalized);
                _anim.aimPitchDeg = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.95f, 0.95f)) * Mathf.Rad2Deg;
                _anim.aimYawOffsetDeg = Mathf.DeltaAngle(_yawDeg, desiredYaw);
                Vector3 lv = transform.InverseTransformDirection(_vel);
                _anim.UpdateMovementAndParts(lv, new Vector2(_vel.x, _vel.z).magnitude / 60f, grounded, isQb, _qbDir, false, false, new Vector3(strafeIn, 0f, fwdIn), dt, yawStep / Mathf.Max(1e-4f, dt), justLanded, _qbSeq, true);
            }

            if (target != null && dist < 1300f)
                TickAICombat(dt, target);
        }

        private void TickAICombat(float dt, Unit target)
        {
            Vector3 tgtPos = AC4FCS.GetTargetAimPoint(target);

            _fireCooldownR -= dt;
            if (_fireCooldownR <= 0f && _armR?.weapon != null)
            {
                _fireCooldownR = Mathf.Clamp(_armR.weapon.reloadFrames / 60f * 1.4f, 0.22f, 2.0f);
                FireAIWeapon(_armR, _h.muzzleR, true, tgtPos);
            }

            _fireCooldownL -= dt;
            if (_fireCooldownL <= 0f && _armL?.weapon != null && !_armL.subCategory.Contains("BLADE"))
            {
                _fireCooldownL = Mathf.Clamp(_armL.weapon.reloadFrames / 60f * 1.5f, 0.25f, 2.2f);
                FireAIWeapon(_armL, _h.muzzleL, false, tgtPos);
            }

            _missileCooldown -= dt;
            if (_missileCooldown <= 0f && _backR?.weapon != null)
            {
                _missileCooldown = 6.0f;
                Vector3 mPos = (_h.backMuzzlesR.Count > 0 && _h.backMuzzlesR[0] != null) ? _h.backMuzzlesR[0].position : (transform.position + Vector3.up * 7.5f);
                Vector3 dir = ((tgtPos - mPos).normalized + Vector3.up * 0.25f).normalized;
                var mGo = new GameObject("AC4_AI_Missile");
                mGo.transform.position = mPos + dir;
                mGo.transform.rotation = Quaternion.LookRotation(dir);
                var mis = mGo.AddComponent<AC4Projectile>();
                mis.InitMissile(transform, target, dir * 165f, 280f, 130f, 85f, 14f, new Color(1f, 0.4f, 0.2f), _unit.persistentID);
                _anim?.TriggerWeaponFire("back_r", true, true, false, 1.0f, AC4WeaponAnimKind.MissilePod);
            }
        }

        private void FireAIWeapon(AC4PartDef part, List<Transform> muzzles, bool isRight, Vector3 tgtPos)
        {
            Vector3 mPos = (muzzles != null && muzzles.Count > 0 && muzzles[0] != null)
                ? muzzles[0].position
                : transform.position + Vector3.up * 5.5f + transform.right * (isRight ? 1.5f : -1.5f);

            Vector3 dir = (tgtPos - mPos).normalized;
            dir = Quaternion.Euler(UnityEngine.Random.Range(-1.4f, 1.4f), UnityEngine.Random.Range(-1.4f, 1.4f), 0f) * dir;

            bool isLaser = part.subCategory.Contains("LASER") || part.subCategory.Contains("HI-LASER") || part.subCategory.Contains("KOJIMA");
            Color col = isLaser ? new Color(1f, 0.35f, 0.45f) : new Color(1f, 0.72f, 0.25f);

            if (isLaser)
            {
                Vector3 end = mPos + dir * 1100f;
                if (Physics.Raycast(mPos + dir * 2f, dir, out RaycastHit hit, 1100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(transform))
                {
                    end = hit.point;
                    AC4Weapons.ApplyDamageToHit(hit.collider, end, 35f, 0f, 10f, _unit.persistentID);
                    AC4VfxBank.SpawnExplosion(end, 0.65f, col, hit.normal, true);
                }
                AC4VfxBank.SpawnLaserBeam(mPos, end, col, 0.42f, 0.22f);
            }
            else
            {
                var pGo = new GameObject("AC4_AI_Proj");
                pGo.transform.position = mPos + dir * 1.5f;
                pGo.transform.rotation = Quaternion.LookRotation(dir);
                var proj = pGo.AddComponent<AC4Projectile>();
                proj.InitKinetic(transform, dir * 420f, 22f, 8f, 0f, col, false, 2.8f, part, _unit.persistentID);
                AC4VfxBank.SpawnMuzzleFlash(mPos, Quaternion.LookRotation(dir), col, 0.85f, false);
            }
            _anim?.TriggerWeaponFire(isRight ? "arm_r" : "arm_l", isRight, false, isLaser, 0.22f, AC4WeaponAnimKind.RifleAuto);
        }

        private float SampleGroundY(Vector3 pos)
        {
            int c = Physics.RaycastNonAlloc(pos + Vector3.up * 8f, Vector3.down, _groundHits, 1200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float y = Datum.LocalSeaY;
            for (int i = 0; i < c; i++)
            {
                var h = _groundHits[i];
                if (h.collider != null && !h.collider.transform.IsChildOf(transform) && h.point.y > y)
                    y = h.point.y;
            }
            return y;
        }
    }
}
