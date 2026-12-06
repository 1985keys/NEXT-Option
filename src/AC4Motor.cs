using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    /// <summary>
    /// AC4 NEXT High-Speed Physics & Thrust Controller:
    /// - Regular boost-gliding / walking over terrain & water (Datum.LocalSeaY)
    /// - Quick Boost (4-way tap dash + Second-Stage chain boost window)
    /// - Quick Turn (QB-assisted instant snap turn)
    /// - Overed Boost (Charge ignition -> Initial Boom -> Supersonic Cruise)
    /// - Assault Armor (PA discharge AO Kojima detonation hitting all IDamageables)
    /// </summary>
    public class AC4Motor : MonoBehaviour
    {
        private Rigidbody _rb;
        private AC4AssemblyHandles _h;
        private AC4Animator _anim;
        private AC4Resources _res;
        private AC4Specs _specs;

        public bool boostActive = true;
        public bool isGrounded;
        public bool isQuickBoosting;
        public bool isOveredBoosting;
        public float obChargeTimer;
        public float qbTimer;
        public float qbCooldown;
        public float secondStageWindow;
        public int qbDir; // 0=F, 1=B, 2=L, 3=R
        public int qbTriggerSeq;
        public Vector3 boostInputDirLocal;
        public Vector3 velocity;
        public float yawDeg;

        private float _altAboveGround;
        private float _stepSfxTimer;
        private Vector3 _qbVel;
        private bool _wasGrounded = true;

        private static readonly RaycastHit[] _rayHits = new RaycastHit[32];
        private static readonly Collider[] _overlapCols = new Collider[24];
        private static readonly List<Unit> _aaUnits = new List<Unit>(128);

        public bool JustLanded { get; private set; }
        public float TurnDeltaDeg { get; private set; }

        public void Init(AC4AssemblyHandles handles, AC4Animator animator, AC4Resources resources, AC4Specs specs)
        {
            _h = handles;
            _anim = animator;
            _res = resources;
            _specs = specs;

            _rb = gameObject.GetComponent<Rigidbody>() ?? gameObject.AddComponent<Rigidbody>();
            _rb.mass = Mathf.Max(8f, specs.totalWeight * 0.001f);
            _rb.drag = 0f;
            _rb.angularDrag = 0f;
            _rb.useGravity = false;
            _rb.isKinematic = true; // Custom controller handles physics directly; prevents PhysX/Transform jitter
            _rb.interpolation = RigidbodyInterpolation.None;

            yawDeg = transform.eulerAngles.y;
            isGrounded = true;
            _wasGrounded = true;
        }

        public void Step(float dt, float aimYawDeg, float aimPitchDeg, bool playerControlled)
        {
            if (_specs == null || _res == null) return;

            // Sample player movement inputs
            float fwd = 0f, strafe = 0f;
            bool jumpHeld = false;
            bool qbTap = false;
            bool obToggle = false;
            bool aaTrigger = false;
            bool toggleBoost = false;

            if (playerControlled && !AC4GarageUI.IsOpen)
            {
                if (Input.GetKey(KeyCode.W)) fwd += 1f;
                if (Input.GetKey(KeyCode.S)) fwd -= 1f;
                if (Input.GetKey(KeyCode.D)) strafe += 1f;
                if (Input.GetKey(KeyCode.A)) strafe -= 1f;
                jumpHeld = Input.GetKey(KeyCode.Space);
                qbTap = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
                obToggle = Input.GetKeyDown(KeyCode.B);
                aaTrigger = Input.GetKeyDown(KeyCode.X);
                toggleBoost = Input.GetKeyDown(KeyCode.G);
                if (Input.GetKeyDown(KeyCode.K)) Unstuck();
            }

            if (toggleBoost) boostActive = !boostActive;

            // Smooth yaw turn toward camera aim
            float turnDiff = Mathf.DeltaAngle(yawDeg, aimYawDeg);
            float turnRate = _specs.turnSpeedDeg * (qbTap ? 1.85f : 1.0f);
            float yawStep = Mathf.Clamp(turnDiff, -turnRate * dt, turnRate * dt);
            TurnDeltaDeg = dt > 1e-4f ? yawStep / dt : 0f;
            yawDeg += yawStep;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            float prevY = transform.position.y;
            float preSurfaceY = FindSurfaceY(transform.position, isGrounded ? 2.2f : 1.6f);
            _altAboveGround = transform.position.y - preSurfaceY;
            // Hysteresis prevents idle <-> air flicker on rolling hills!
            bool nowGrounded = !jumpHeld && (_wasGrounded ? _altAboveGround <= 1.35f : _altAboveGround <= 0.45f) && velocity.y <= 3.5f;
            JustLanded = nowGrounded && !_wasGrounded && velocity.y < -6f;
            isGrounded = nowGrounded;
            _wasGrounded = nowGrounded;

            // Handle Overed Boost toggle & ignition
            if (obToggle)
            {
                if (isOveredBoosting)
                {
                    isOveredBoosting = false;
                    obChargeTimer = 0f;
                }
                else if (_res.currentEN > _res.maxEN * 0.25f)
                {
                    isOveredBoosting = true;
                    obChargeTimer = 0.28f;
                    _anim?.OpenPart("core", 1.2f);
                    _anim?.OpenPart("overedbooster", 1.2f);
                    AC4SfxBank.PlayCue("se_booster", 1, transform.position, 0.9f);
                }
            }

            // Assault Armor Discharge (X)
            if (aaTrigger && _res.TryDischargeAssaultArmor(out float aaPower))
            {
                isOveredBoosting = false;
                AC4VfxBank.SpawnAssaultArmorBlast(transform.position + Vector3.up * 5f, AC4SaveData.Current.activeLoadout.colors.EyeColor, 115f);
                AC4SfxBank.PlayCue("se_bombs", 5, transform.position, 1.0f);
                ApplyAssaultArmorDamage(aaPower, 115f);
            }

            // Quick Boost directional dash (LeftShift) with AC4 2nd-Stage chain boost
            if (qbCooldown > 0f) qbCooldown -= dt;
            if (qbTimer > 0f) qbTimer -= dt;
            if (secondStageWindow > 0f) secondStageWindow -= dt;
            isQuickBoosting = qbTimer > 0f;

            if (qbTap && qbCooldown <= 0f)
            {
                bool isSecondStage = secondStageWindow > 0f && secondStageWindow < 0.22f;
                float stageMul = isSecondStage ? 1.38f : 1.0f;
                if (_res.ConsumeEN(4500f))
                {
                    Vector2 in2 = new Vector2(strafe, fwd);
                    if (in2.sqrMagnitude < 0.05f) in2 = new Vector2(0f, 1f);
                    in2.Normalize();

                    if (Mathf.Abs(in2.y) >= Mathf.Abs(in2.x))
                        qbDir = in2.y >= 0f ? 0 : 1;
                    else
                        qbDir = in2.x >= 0f ? 3 : 2;

                    float basePower = qbDir == 0 ? _specs.mainQbThrust
                                    : qbDir == 1 ? _specs.backQbThrust
                                    : _specs.sideQbThrust;
                    float qbSpeed = Mathf.Clamp(basePower * 0.0029f * stageMul, 75f, 195f);

                    Vector3 worldDir = transform.TransformDirection(new Vector3(in2.x, 0f, in2.y)).normalized;
                    _qbVel = worldDir * qbSpeed;
                    velocity = new Vector3(_qbVel.x, Mathf.Max(velocity.y, 4f), _qbVel.z);

                    qbTimer = 0.22f;
                    qbCooldown = 0.24f;
                    secondStageWindow = 0.36f;
                    qbTriggerSeq++;
                    isQuickBoosting = true;
                    isOveredBoosting = false;

                    AC4VfxBank.SpawnQuickBoostBurst(transform.position + Vector3.up * 5.2f, -worldDir,
                        isSecondStage ? new Color(1f, 0.55f, 0.15f) : new Color(0.35f, 0.85f, 1.0f),
                        isSecondStage ? 1.55f : 1.15f);
                    AC4SfxBank.PlayCue("se_booster", isSecondStage ? 9 : 3, transform.position, 0.9f);
                }
            }

            // Compute desired horizontal velocity
            Vector3 desiredLocalInput = new Vector3(strafe, jumpHeld ? 1f : 0f, fwd);
            boostInputDirLocal = boostActive ? desiredLocalInput : Vector3.zero;
            bool drainingEn = false;

            if (isOveredBoosting)
            {
                if (obChargeTimer > 0f)
                {
                    obChargeTimer -= dt;
                    if (obChargeTimer <= 0f)
                    {
                        float burstSpd = Mathf.Clamp(_specs.obBurstThrust * 0.0042f, 130f, 250f);
                        velocity += transform.forward * (burstSpd * 0.65f);
                        AC4VfxBank.SpawnQuickBoostBurst(transform.position + Vector3.up * 5.2f, -transform.forward, new Color(0.25f, 1f, 0.72f), 2.3f);
                        AC4SfxBank.PlayCue("se_booster", 13, transform.position, 0.95f);
                    }
                }
                else
                {
                    drainingEn = true;
                    if (!_res.ConsumeEN(11500f * dt))
                    {
                        isOveredBoosting = false;
                    }
                    else
                    {
                        float cruise = Mathf.Clamp(_specs.obCruiseThrust * 0.0055f, 115f, 225f);
                        Vector3 steerDir = (transform.forward + transform.right * (strafe * 0.38f)).normalized;
                        Vector3 targetVel = steerDir * cruise;
                        velocity.x = Mathf.Lerp(velocity.x, targetVel.x, dt * 4.5f);
                        velocity.z = Mathf.Lerp(velocity.z, targetVel.z, dt * 4.5f);
                    }
                }
            }
            else if (!isQuickBoosting)
            {
                Vector3 moveWorld = transform.TransformDirection(new Vector3(strafe, 0f, fwd));
                if (moveWorld.sqrMagnitude > 1f) moveWorld.Normalize();

                float targetSpd = boostActive ? _specs.maxMoveSpeed : _specs.maxMoveSpeed * 0.28f;
                if (boostActive && moveWorld.sqrMagnitude > 0.05f && !_res.ConsumeEN(2800f * dt))
                    targetSpd = _specs.maxMoveSpeed * 0.45f; // fallback glide speed when EN starved
                else if (boostActive && moveWorld.sqrMagnitude > 0.05f)
                    drainingEn = true;

                Vector3 targetH = moveWorld * targetSpd;
                float accel = isGrounded ? 10.5f : 5.5f;
                velocity.x = Mathf.Lerp(velocity.x, targetH.x, dt * accel);
                velocity.z = Mathf.Lerp(velocity.z, targetH.z, dt * accel);
            }

            // Vertical Booster / Jump / Gravity
            if (jumpHeld && _res.ConsumeEN(5200f * dt))
            {
                drainingEn = true;
                float vertSpd = Mathf.Clamp(_specs.mainVertThrust * 0.0046f, 22f, 58f);
                if (isGrounded && velocity.y < 14f)
                {
                    velocity.y = Mathf.Max(velocity.y, _specs.jumpSpeed * 0.65f);
                    isGrounded = false;
                    _wasGrounded = false;
                }
                velocity.y = Mathf.MoveTowards(velocity.y, vertSpd, dt * 62f);
            }
            else if (isGrounded)
            {
                velocity.y = 0f;
            }
            else
            {
                velocity.y -= 26.5f * dt;
            }

            // Apply motion with 3D building/wall sweep + depenetration, then conform to ground/roof surface
            Vector3 sweptPos = MoveAndCollide(transform.position, ref velocity, dt);
            float probeTop = Mathf.Max(prevY, sweptPos.y) + (isGrounded ? 2.2f : 1.6f);
            float surfaceY = FindSurfaceY(new Vector3(sweptPos.x, probeTop - 1.6f, sweptPos.z), 1.6f);
            if (isGrounded)
            {
                if (surfaceY < sweptPos.y - 2.6f)
                {
                    // Stepped off a roof/cliff edge -> transition to airborne instead of snapping down instantly
                    isGrounded = false;
                    _wasGrounded = false;
                    transform.position = sweptPos;
                }
                else
                {
                    transform.position = new Vector3(sweptPos.x, surfaceY, sweptPos.z);
                    velocity.y = 0f;
                }
            }
            else if (sweptPos.y < surfaceY)
            {
                transform.position = new Vector3(sweptPos.x, surfaceY, sweptPos.z);
                if (velocity.y < -12f)
                {
                    JustLanded = true;
                    AC4SfxBank.PlayCue("se_ac", 0, transform.position, 0.7f);
                }
                velocity.y = 0f;
                isGrounded = true;
                _wasGrounded = true;
            }
            else
            {
                transform.position = sweptPos;
            }
            _altAboveGround = transform.position.y - surfaceY;

            if (isGrounded && !boostActive && new Vector2(velocity.x, velocity.z).magnitude > 3f)
            {
                _stepSfxTimer -= dt;
                if (_stepSfxTimer <= 0f)
                {
                    _stepSfxTimer = 0.48f;
                    AC4SfxBank.PlayCue("se_ac", 0, transform.position, 0.55f);
                }
            }

            _res.Tick(dt, isOveredBoosting, drainingEn);

            if (_anim != null)
            {
                _anim.aimPitchDeg = aimPitchDeg;
                _anim.aimYawOffsetDeg = Mathf.DeltaAngle(yawDeg, aimYawDeg);
                Vector3 localVel = transform.InverseTransformDirection(velocity);
                float spdRatio = new Vector2(velocity.x, velocity.z).magnitude / Mathf.Max(10f, _specs.maxMoveSpeed);
                _anim.UpdateMovementAndParts(localVel, spdRatio, isGrounded, isQuickBoosting, qbDir, isOveredBoosting, aaTrigger, boostInputDirLocal, dt, TurnDeltaDeg, JustLanded, qbTriggerSeq, boostActive);
            }
        }

        private void ApplyAssaultArmorDamage(float power, float radius)
        {
            if (UnitRegistry.allUnits == null) return;
            Vector3 center = transform.position + Vector3.up * 5f;
            PersistentID dealerId = AC4Session.PlayerUnitId;
            _aaUnits.Clear();
            _aaUnits.AddRange(UnitRegistry.allUnits);
            for (int i = 0; i < _aaUnits.Count; i++)
            {
                var u = _aaUnits[i];
                if (u == null || AC4Session.IsSelfOrAlly(u)) continue;
                float dist = Vector3.Distance(center, u.transform.position);
                if (dist > radius) continue;
                float falloff = 1f - (dist / radius) * 0.65f;
                float aaDmg = Mathf.Clamp(power * 0.06f * falloff, 140f, 480f);
                AC4Weapons.ApplyUnitAreaDamage(
                    u, 0f, aaDmg, aaDmg * 0.35f, aaDmg * 0.4f, dealerId,
                    center, 180f * falloff, aaDmg);
            }
            _aaUnits.Clear();
        }

        public void Unstuck()
        {
            Vector3 p = transform.position;
            float highSurface = FindSurfaceY(p, 42f);
            Vector3 candidate = new Vector3(p.x, Mathf.Max(p.y + 4.5f, highSurface + 0.5f), p.z);

            float bodyH = Mathf.Clamp(_h != null ? _h.totalHeight : 10.5f, 7f, 16f);
            float rad = 2.0f;
            for (int tries = 0; tries < 8; tries++)
            {
                int ov = Physics.OverlapCapsuleNonAlloc(
                    candidate + Vector3.up * (rad + 1.0f),
                    candidate + Vector3.up * (bodyH - rad),
                    rad, _overlapCols, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int i = 0; i < ov; i++)
                {
                    if (_overlapCols[i] != null && !_overlapCols[i].transform.IsChildOf(transform))
                    {
                        blocked = true;
                        break;
                    }
                }
                if (!blocked) break;
                candidate.y += 4.0f;
            }

            transform.position = candidate;
            velocity = Vector3.zero;
            isGrounded = false;
            _wasGrounded = false;
            Physics.SyncTransforms();
            AC4SfxBank.PlayCue("se_booster", 3, candidate, 0.7f);
            AC4Session.SetToast("UNSTUCK: Repositioned to clear space", 2.5f);
        }

        private float FindSurfaceY(Vector3 pos, float stepUpHeight = 2.0f)
        {
            Vector3 rayOrigin = pos + Vector3.up * stepUpHeight;
            int hitCount = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, _rayHits, 2500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float surfaceY = Datum.LocalSeaY;
            for (int i = 0; i < hitCount; i++)
            {
                var h = _rayHits[i];
                if (h.collider != null && !h.collider.transform.IsChildOf(transform))
                {
                    if (h.point.y > surfaceY)
                        surfaceY = h.point.y;
                }
            }
            return surfaceY;
        }

        private Vector3 MoveAndCollide(Vector3 startPos, ref Vector3 vel, float dt)
        {
            Vector3 pos = startPos;
            Vector3 move = vel * dt;

            float bodyH = Mathf.Clamp(_h != null ? _h.totalHeight : 10.5f, 7f, 16f);
            float rad = 1.95f;
            float botOff = 2.15f + rad; // 2.15m clearance lets AC glide/step over low bridge guardrails while blocking walls/buildings
            float topOff = Mathf.Max(botOff + 0.6f, bodyH - rad);

            if (move.sqrMagnitude > 1e-8f)
            {
                int steps = Mathf.Clamp(Mathf.CeilToInt(move.magnitude / 1.25f), 1, 12);
                Vector3 stepVec = move / steps;

                for (int s = 0; s < steps; s++)
                {
                    float subY = stepVec.y;
                    if (subY > 0.001f)
                    {
                        int ceilCount = Physics.CapsuleCastNonAlloc(
                            pos + Vector3.up * botOff,
                            pos + Vector3.up * topOff,
                            rad * 0.92f,
                            Vector3.up,
                            _rayHits,
                            subY + 0.1f,
                            Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore);

                        float minDist = float.MaxValue;
                        for (int i = 0; i < ceilCount; i++)
                        {
                            var h = _rayHits[i];
                            if (h.collider != null && !h.collider.transform.IsChildOf(transform) && h.normal.y < -0.35f && h.distance < minDist)
                                minDist = h.distance;
                        }
                        if (minDist < float.MaxValue)
                        {
                            subY = Mathf.Max(0f, minDist - 0.05f);
                            if (vel.y > 0f) vel.y = 0f;
                        }
                    }

                    Vector3 hRem = new Vector3(stepVec.x, 0f, stepVec.z);
                    for (int slide = 0; slide < 2; slide++)
                    {
                        float hLen = hRem.magnitude;
                        if (hLen < 1e-4f) break;

                        Vector3 hDir = hRem / hLen;
                        int wallCount = Physics.CapsuleCastNonAlloc(
                            pos + Vector3.up * botOff,
                            pos + Vector3.up * topOff,
                            rad,
                            hDir,
                            _rayHits,
                            hLen + 0.05f,
                            Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore);

                        RaycastHit bestWall = default;
                        float bestWallDist = float.MaxValue;
                        for (int i = 0; i < wallCount; i++)
                        {
                            var h = _rayHits[i];
                            if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                            if (h.normal.y > 0.58f) continue; // walkable slope/terrain/ramp
                            if (h.distance < bestWallDist)
                            {
                                bestWallDist = h.distance;
                                bestWall = h;
                            }
                        }

                        if (bestWallDist == float.MaxValue)
                        {
                            pos += hRem;
                            break;
                        }

                        float adv = Mathf.Max(0f, bestWallDist - 0.04f);
                        pos += hDir * adv;

                        Vector3 wallN = new Vector3(bestWall.normal.x, 0f, bestWall.normal.z);
                        if (wallN.sqrMagnitude < 1e-4f) break;
                        wallN.Normalize();

                        Vector3 hv = new Vector3(vel.x, 0f, vel.z);
                        float vn = Vector3.Dot(hv, wallN);
                        if (vn < 0f)
                        {
                            hv -= wallN * vn;
                            vel.x = hv.x;
                            vel.z = hv.z;
                        }

                        float remLen = Mathf.Max(0f, hLen - adv);
                        hRem = Vector3.ProjectOnPlane(hDir * remLen, wallN);
                        hRem.y = 0f;
                    }

                    pos.y += subY;
                }
            }

            // Depenetration pass using actual head/torso/leg hitboxes against static/building geometry
            if (_h != null && _h.hitboxes != null && _h.hitboxes.Count > 0 && (pos - startPos).sqrMagnitude > 1e-6f)
            {
                transform.position = pos;
                Physics.SyncTransforms();

                for (int i = 0; i < _h.hitboxes.Count; i++)
                {
                    var bc = _h.hitboxes[i];
                    if (bc == null || !bc.enabled) continue;
                    string bname = bc.gameObject.name;
                    if (!string.Equals(bname, "head", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(bname, "core", StringComparison.OrdinalIgnoreCase))
                        continue; // Keep leg hitboxes for combat damage only so feet/knees never snag on bridge guardrails!

                    Vector3 worldCenter = bc.transform.TransformPoint(bc.center);
                    Vector3 halfExtents = Vector3.Scale(bc.size * 0.5f, bc.transform.lossyScale);
                    halfExtents = new Vector3(Mathf.Abs(halfExtents.x), Mathf.Abs(halfExtents.y), Mathf.Abs(halfExtents.z));
                    int overlapCount = Physics.OverlapBoxNonAlloc(worldCenter, halfExtents, _overlapCols, bc.transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

                    for (int j = 0; j < overlapCount; j++)
                    {
                        var other = _overlapCols[j];
                        if (other == null || other.transform.IsChildOf(transform)) continue;
                        if (Physics.ComputePenetration(
                            bc, bc.transform.position, bc.transform.rotation,
                            other, other.transform.position, other.transform.rotation,
                            out Vector3 pushDir, out float pushDist) && pushDist > 0.004f)
                        {
                            if (Mathf.Abs(pushDir.y) < 0.70f)
                            {
                                Vector3 hp = new Vector3(pushDir.x, 0f, pushDir.z);
                                if (hp.sqrMagnitude > 1e-4f)
                                {
                                    hp.Normalize();
                                    pos += hp * pushDist;
                                    Vector3 hv = new Vector3(vel.x, 0f, vel.z);
                                    float vn = Vector3.Dot(hv, hp);
                                    if (vn < 0f)
                                    {
                                        hv -= hp * vn;
                                        vel.x = hv.x;
                                        vel.z = hv.z;
                                    }
                                    transform.position = pos;
                                    Physics.SyncTransforms();
                                }
                            }
                            else if (pushDir.y < -0.45f)
                            {
                                pos.y += pushDir.y * pushDist;
                                if (vel.y > 0f) vel.y = 0f;
                                transform.position = pos;
                                Physics.SyncTransforms();
                            }
                        }
                    }
                }
            }

            return pos;
        }
    }
}
