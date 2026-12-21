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
        public bool isVobActive;
        public float vobTimer;
        public float vobMaxDuration = 7.5f;
        public float quickTurnCooldown;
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
        private float _wakeVfxTimer;
        private Vector3 _qbVel;
        private bool _wasGrounded = true;
        private bool _wasBoostThrusting;
        private GameObject _vobRig;
        private bool _vobSpent;

        private static readonly RaycastHit[] _rayHits = new RaycastHit[32];
        private static readonly Collider[] _overlapCols = new Collider[24];
        private static readonly List<Unit> _aaUnits = new List<Unit>(128);

        public bool JustLanded { get; private set; }
        public float TurnDeltaDeg { get; private set; }
        public float AltAboveGround => _altAboveGround;

        public void Init(AC4AssemblyHandles handles, AC4Animator animator, AC4Resources resources, AC4Specs specs)
        {
            _h = handles;
            _anim = animator;
            _res = resources;
            _specs = specs;

            _rb = gameObject.GetComponent<Rigidbody>() ?? gameObject.AddComponent<Rigidbody>();
            _rb.mass = Mathf.Max(8f, specs.totalWeight * 0.001f);
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0f;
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
            bool flareTrigger = false;
            bool autoFlareToggle = false;
            bool toggleBoost = false;

            if (playerControlled && !AC4GarageUI.IsOpen && !AC4BossIntro.IsActive)
            {
                if (Input.GetKey(KeyCode.W)) fwd += 1f;
                if (Input.GetKey(KeyCode.S)) fwd -= 1f;
                if (Input.GetKey(KeyCode.D)) strafe += 1f;
                if (Input.GetKey(KeyCode.A)) strafe -= 1f;
                jumpHeld = Input.GetKey(KeyCode.Space);
                qbTap = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
                obToggle = Input.GetKeyDown(KeyCode.B);
                aaTrigger = Input.GetKeyDown(KeyCode.X);
                flareTrigger = Input.GetKeyDown(KeyCode.V);
                autoFlareToggle = Input.GetKeyDown(KeyCode.C);
                toggleBoost = Input.GetKeyDown(KeyCode.G);
                if (Input.GetKeyDown(KeyCode.K)) Unstuck();
                if (Input.GetKeyDown(KeyCode.J)) ToggleOrJettisonVob();
                if (Input.GetKeyDown(KeyCode.Z)) TriggerQuickTurn(180f, playerControlled);
                if (Input.GetKeyDown(KeyCode.LeftBracket)) TriggerQuickTurn(-90f, playerControlled);
                if (Input.GetKeyDown(KeyCode.RightBracket)) TriggerQuickTurn(90f, playerControlled);
            }

            if (autoFlareToggle)
            {
                _res.autoFlareEnabled = !_res.autoFlareEnabled;
                AC4Session.SetToast($"AUTO-FLARES: {(_res.autoFlareEnabled ? "ON [V: Manual]" : "OFF [V: Manual]")}", 2.0f);
            }
            if (playerControlled && !AC4GarageUI.IsOpen && !AC4BossIntro.IsActive)
            {
                bool autoNeed = _res.autoFlareEnabled && AC4Session.PlayerUnit != null && AC4Session.PlayerUnit.HasIncomingMissileAlert;
                if ((flareTrigger || autoNeed) && _res.TryTriggerPeriodicFlares())
                {
                    AC4Session.PlayerWeapons?.DeployBuiltInFlares();
                }
            }

            if (toggleBoost) boostActive = !boostActive;

            if (quickTurnCooldown > 0f) quickTurnCooldown -= dt;
            if (_wakeVfxTimer > 0f) _wakeVfxTimer -= dt;
            float enCostMult = ((_specs.enDeficit || _specs.enEfficiency <= 0f)
                ? 1.40f
                : Mathf.Clamp(1.06f / _specs.enEfficiency, 0.80f, 1.40f)) * AC4RegulationDB.Current.qbEnCostMult;
            float enPerfThrustMult = _specs.enDeficit ? 0.62f : Mathf.Clamp(0.75f + 0.27f * _specs.enEfficiency, 0.65f, 1.10f);

            // Smooth yaw turn toward camera aim (degraded when unstabilized or overweight)
            float turnDiff = Mathf.DeltaAngle(yawDeg, aimYawDeg);
            float turnRate = _specs.turnSpeedDeg * (qbTap ? 1.85f : (isOveredBoosting ? 1.65f : 1.0f));
            float yawStep = Mathf.Clamp(turnDiff, -turnRate * dt, turnRate * dt);
            TurnDeltaDeg = dt > 1e-4f ? yawStep / dt : 0f;
            yawDeg += yawStep;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            float prevY = transform.position.y;
            float preSurfaceY = FindSurfaceY(transform.position, isGrounded ? 2.2f : 1.6f);
            _altAboveGround = transform.position.y - preSurfaceY;
            // Hysteresis prevents idle <-> air flicker on rolling hills!
            bool obTakeoff = isOveredBoosting && obChargeTimer <= 0f && aimPitchDeg < -2.5f;
            bool nowGrounded = !jumpHeld && !obTakeoff && (_wasGrounded ? _altAboveGround <= 1.35f : _altAboveGround <= 0.45f) && velocity.y <= 3.5f;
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
                    if (playerControlled) AC4VoiceManager.Play("overed_boost", 32f);
                }
            }

            // Assault Armor Discharge (X)
            if (aaTrigger && _res.TryDischargeAssaultArmor(out float aaPower))
            {
                isOveredBoosting = false;
                AC4VfxBank.SpawnAssaultArmorBlast(transform.position + Vector3.up * 5f, AC4SaveData.Current.activeLoadout.colors.EyeColor, 115f);
                AC4SfxBank.PlayCue("se_bombs", 5, transform.position, 1.0f);
                if (playerControlled) AC4VoiceManager.Play("assault_armor", 20f);
                ApplyAssaultArmorDamage(aaPower, 115f);
                AC4Multiplayer.BroadcastEvent(AC4NetEventKind.AssaultArmor, transform.position + Vector3.up * 5f, Vector3.up);
            }

            // Quick Boost directional dash (LeftShift) with AC4 2nd-Stage chain boost
            if (qbCooldown > 0f) qbCooldown -= dt;
            if (qbTimer > 0f) qbTimer -= dt;
            if (secondStageWindow > 0f) secondStageWindow -= dt;
            isQuickBoosting = qbTimer > 0f;

            if (qbTap && qbCooldown <= 0f)
            {
                bool isSecondStage = secondStageWindow > 0f && secondStageWindow < 0.22f;
                Vector3 wallNormal = Vector3.up;
                bool wallKick = (AC4SaveData.Current?.allowWallKick ?? true) && IsNearBounceSurface(out wallNormal);
                float stageMul = (isSecondStage ? 1.38f : 1.0f) * (wallKick ? 1.28f : 1.0f);
                float enNeed = (wallKick ? 2200f : 4500f) * enCostMult;
                if (_res.ConsumeEN(enNeed))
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
                    float qbSpeed = Mathf.Clamp(basePower * 0.0034f * stageMul * _specs.stabilityFactor, 85f, 340f);

                    Vector3 worldDir = transform.TransformDirection(new Vector3(in2.x, 0f, in2.y)).normalized;
                    if (wallKick && Vector3.Dot(worldDir, wallNormal) < 0.15f)
                        worldDir = (worldDir + wallNormal * 0.9f).normalized;
                    _qbVel = worldDir * qbSpeed;
                    velocity = new Vector3(_qbVel.x, Mathf.Max(velocity.y, wallKick ? 16f : 4f), _qbVel.z);

                    qbTimer = 0.22f;
                    qbCooldown = 0.24f;
                    secondStageWindow = 0.36f;
                    qbTriggerSeq++;
                    isQuickBoosting = true;
                    isOveredBoosting = false;

                    Color qbCol = wallKick ? new Color(1f, 0.92f, 0.35f)
                        : (isSecondStage ? new Color(1f, 0.55f, 0.15f) : new Color(0.35f, 0.85f, 1.0f));
                    AC4VfxBank.SpawnQuickBoostBurst(transform.position + Vector3.up * 5.2f, -worldDir, qbCol,
                        wallKick ? 1.65f : (isSecondStage ? 1.55f : 1.15f));
                    if (wallKick && playerControlled)
                        AC4Session.SetToast("WALL-KICK BOOST!", 1.1f);
                    AC4SfxBank.PlayCue("se_booster", isSecondStage ? 9 : 3, transform.position, 0.85f, wallKick ? 1.15f : 1.0f, 35f, 900f, 0f, is2D: playerControlled);
                }
            }

            // Compute desired horizontal velocity (Mach 2 capped in Overed Boost for optimized light/balanced speed builds)
            Vector3 desiredLocalInput = new Vector3(strafe, jumpHeld ? 1f : 0f, fwd);
            boostInputDirLocal = boostActive ? desiredLocalInput : Vector3.zero;
            bool drainingEn = false;

            if (isVobActive)
            {
                vobTimer -= dt;
                float vobPitch = Mathf.Clamp(aimPitchDeg, -35f, 35f);
                Vector3 vobDir = Quaternion.Euler(vobPitch, aimYawDeg, 0f) * Vector3.forward;
                if (isGrounded && vobDir.y < 0.02f) vobDir.y = 0.02f;
                vobDir.Normalize();
                Vector3 targetVel = vobDir * 780f; // Mach ~2.3 Vanguard Overed Boost
                velocity = Vector3.Lerp(velocity, targetVel, dt * 3.2f);
                isGrounded = false;
                _wasGrounded = false;
                if (_wakeVfxTimer <= 0f)
                {
                    _wakeVfxTimer = 0.07f;
                    AC4VfxBank.SpawnQuickBoostBurst(transform.position + Vector3.up * 5.4f - transform.forward * 5.5f, -vobDir, new Color(0.45f, 0.92f, 1.0f), 2.35f);
                }
                if (vobTimer <= 0f)
                    JettisonVob(auto: true);
            }
            else if (isOveredBoosting)
            {
                float obPitch = Mathf.Clamp(aimPitchDeg, -60f, 60f);
                Vector3 aimFwd3D = Quaternion.Euler(obPitch, aimYawDeg, 0f) * Vector3.forward;
                if (obChargeTimer > 0f)
                {
                    obChargeTimer -= dt;
                    if (obChargeTimer <= 0f)
                    {
                        float burstSpd = Mathf.Clamp(_specs.obBurstSpeed, 340f, 680.6f);
                        Vector3 launchDir = isGrounded && aimFwd3D.y < 0.02f
                            ? new Vector3(aimFwd3D.x, 0f, aimFwd3D.z).normalized
                            : aimFwd3D;
                        velocity += launchDir * Mathf.Clamp(burstSpd * 0.48f, 160f, 340f);
                        if (launchDir.y > 0.05f && isGrounded)
                        {
                            isGrounded = false;
                            _wasGrounded = false;
                        }
                        AC4VfxBank.SpawnQuickBoostBurst(transform.position + Vector3.up * 5.2f, -launchDir, new Color(0.25f, 1f, 0.72f), 2.5f);
                        AC4SfxBank.PlayCue("se_booster", 13, transform.position, 0.9f, 1.0f, 35f, 900f, 0f, is2D: playerControlled);
                    }
                }
                else
                {
                    drainingEn = true;
                    if (!_res.ConsumeEN(10500f * enCostMult * dt))
                    {
                        isOveredBoosting = false;
                    }
                    else
                    {
                        float cruise = Mathf.Clamp(_specs.obMaxSpeed, 340f, 680.6f);
                        // Unstabilized lateral CoG induces slight steering pull during Overed Boost
                        float cogPull = Mathf.Abs(_specs.cogX) > 10f ? (_specs.cogX * 0.0022f) : 0f;
                        Vector3 steerDir = (aimFwd3D + transform.right * (strafe * 0.34f * _specs.stabilityFactor + cogPull)).normalized;
                        if (isGrounded && steerDir.y < 0f)
                        {
                            steerDir.y = 0f;
                            if (steerDir.sqrMagnitude > 1e-4f) steerDir.Normalize();
                        }
                        else if (steerDir.y > 0.04f && isGrounded)
                        {
                            isGrounded = false;
                            _wasGrounded = false;
                        }
                        Vector3 targetVel = steerDir * cruise;
                        if (jumpHeld) targetVel.y += 28f;
                        float obAccelRate = Mathf.Lerp(2.2f, 3.8f, Mathf.Clamp01(_specs.weightRatio - 0.4f));
                        velocity = Vector3.Lerp(velocity, targetVel, dt * obAccelRate);
                    }
                }
            }
            else if (!isQuickBoosting)
            {
                Vector3 moveWorld = transform.TransformDirection(new Vector3(strafe, 0f, fwd));
                if (moveWorld.sqrMagnitude > 1f) moveWorld.Normalize();

                float targetSpd = (boostActive ? _specs.maxMoveSpeed : _specs.maxMoveSpeed * 0.28f) * enPerfThrustMult;
                if (boostActive && moveWorld.sqrMagnitude > 0.05f && !_res.ConsumeEN(2800f * enCostMult * dt))
                    targetSpd = _specs.maxMoveSpeed * 0.42f; // fallback glide speed when EN starved
                else if (boostActive && moveWorld.sqrMagnitude > 0.05f)
                    drainingEn = true;

                Vector3 targetH = moveWorld * targetSpd;
                if (boostActive && _specs.cogOffset > 12f && moveWorld.sqrMagnitude > 0.05f)
                {
                    // CoG imbalance pulls boost drift unless countered by stabilizers
                    Vector3 cogDrift = transform.TransformDirection(new Vector3(_specs.cogX * 0.0045f, 0f, _specs.cogZ * 0.0035f)) * targetSpd;
                    targetH += cogDrift;
                }
                float wtAccel = Mathf.Clamp(_specs.weightRatio * 0.9f + 0.15f, 0.55f, 1.35f) * Mathf.Clamp(_specs.stabilityFactor, 0.65f, 1.10f);
                float accel = (isGrounded ? 10.5f : 5.5f) * wtAccel;
                velocity.x = Mathf.Lerp(velocity.x, targetH.x, dt * accel);
                velocity.z = Mathf.Lerp(velocity.z, targetH.z, dt * accel);
            }

            // Vertical Booster / Jump / Gravity
            if (jumpHeld && _res.ConsumeEN(5200f * enCostMult * dt))
            {
                drainingEn = true;
                float vertSpd = Mathf.Clamp(_specs.mainVertThrust * 0.0046f * enPerfThrustMult, 18f, 64f);
                if (isGrounded && velocity.y < 14f)
                {
                    velocity.y = Mathf.Max(velocity.y, _specs.jumpSpeed * 0.65f);
                    isGrounded = false;
                    _wasGrounded = false;
                }
                if (!isOveredBoosting || obChargeTimer > 0f)
                    velocity.y = Mathf.MoveTowards(velocity.y, vertSpd, dt * 62f * _specs.weightRatio);
            }
            else if (isOveredBoosting && obChargeTimer <= 0f)
            {
                if (isGrounded && velocity.y < 0f) velocity.y = 0f;
            }
            else if (AC4BossIntro.IsActive && playerControlled)
            {
                velocity.y = Mathf.MoveTowards(velocity.y, 0f, dt * 35f);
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
            float hSpdSq = velocity.x * velocity.x + velocity.z * velocity.z;
            if (hSpdSq > 115f * 115f && sweptPos.y - Datum.LocalSeaY < 26f && _wakeVfxTimer <= 0f)
            {
                _wakeVfxTimer = 0.08f;
                Vector3 backDir = -new Vector3(velocity.x, 0f, velocity.z).normalized;
                Vector3 side = transform.right * 3.4f;
                Vector3 sprayBase = new Vector3(sweptPos.x, Datum.LocalSeaY + 0.8f, sweptPos.z);
                AC4VfxBank.SpawnQuickBoostBurst(sprayBase + side, (backDir + Vector3.up * 0.42f).normalized, new Color(0.86f, 0.95f, 1.0f), 1.35f);
                AC4VfxBank.SpawnQuickBoostBurst(sprayBase - side, (backDir + Vector3.up * 0.42f).normalized, new Color(0.86f, 0.95f, 1.0f), 1.35f);
            }
            float probeTop = Mathf.Max(prevY, sweptPos.y) + (isGrounded ? 2.2f : 1.6f);
            float surfaceY = FindSurfaceY(new Vector3(sweptPos.x, probeTop - 1.6f, sweptPos.z), 1.6f, out Collider surfaceCol);
            if (isGrounded && !(isOveredBoosting && obChargeTimer <= 0f && velocity.y > 2f))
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
                    Vector3 carry = Vector3.zero;
                    if (surfaceCol != null)
                    {
                        var afSurf = surfaceCol.GetComponentInParent<AC4ArmsFortUnit>();
                        if (afSurf != null)
                            carry = new Vector3(afSurf.CurrentVelocity.x, 0f, afSurf.CurrentVelocity.z) * dt;
                    }
                    transform.position = new Vector3(sweptPos.x + carry.x, surfaceY, sweptPos.z + carry.z);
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
            if (playerControlled)
                AC4Session.PlayerUnit?.SetVelocityAndAlt(velocity, _altAboveGround);

            float horizSpd = new Vector2(velocity.x, velocity.z).magnitude;
            bool isTank = string.Equals(_h?.motionBank, "ac_t_n", StringComparison.OrdinalIgnoreCase);
            bool isQuad = (_h?.motionBank ?? "").StartsWith("ac_4", StringComparison.OrdinalIgnoreCase);

            if (isGrounded && !boostActive && horizSpd > 3f && !isTank)
            {
                _stepSfxTimer -= dt;
                if (_stepSfxTimer <= 0f)
                {
                    _stepSfxTimer = 0.48f;
                    AC4SfxBank.PlayCue("se_ac", 0, transform.position, 0.55f);
                }
            }

            float spdRatio = horizSpd / Mathf.Max(10f, _specs.maxMoveSpeed);
            bool activeInput = Mathf.Abs(fwd) > 0.05f || Mathf.Abs(strafe) > 0.05f;
            bool boostThrusting = playerControlled && !AC4GarageUI.IsOpen && !isOveredBoosting
                && ((boostActive && (activeInput || !isGrounded || horizSpd > 6f)) || jumpHeld);
            if (boostThrusting && !_wasBoostThrusting)
                AC4SfxBank.PlayCue("se_booster", 2, transform.position, 0.50f, 1.0f, 35f, 900f, 0f, is2D: playerControlled);
            _wasBoostThrusting = boostThrusting;

            AC4SfxBank.SetLoop(
                gameObject, "boost_glide", "se_booster", 10,
                boostThrusting,
                targetVolume: (activeInput || jumpHeld) ? 0.58f : 0.34f,
                pitch: 0.95f + Mathf.Clamp01(spdRatio) * 0.14f,
                fadeSpeed: 8f,
                is2D: playerControlled,
                dopplerLevel: 0f);
            AC4SfxBank.SetLoop(
                gameObject, "ob_charge", "se_ac", 2,
                playerControlled && !AC4GarageUI.IsOpen && isOveredBoosting && obChargeTimer > 0f,
                targetVolume: 0.58f, pitch: 1.08f, fadeSpeed: 14f, is2D: true, dopplerLevel: 0f);
            AC4SfxBank.SetLoop(
                gameObject, "ob_cruise", "se_booster", 13,
                playerControlled && !AC4GarageUI.IsOpen && isOveredBoosting && obChargeTimer <= 0f,
                targetVolume: 0.62f, pitch: 0.98f + Mathf.Clamp01(spdRatio) * 0.10f, fadeSpeed: 10f, is2D: true, dopplerLevel: 0f);
            AC4SfxBank.SetLoop(
                gameObject, "ground_drive", "se_ac", isTank ? 28 : 34,
                playerControlled && !AC4GarageUI.IsOpen && isGrounded && !boostActive && !jumpHeld && horizSpd > 3f && (isTank || isQuad),
                targetVolume: isTank ? 0.48f : 0.22f,
                pitch: 0.88f + Mathf.Clamp01(spdRatio) * 0.24f,
                fadeSpeed: 8f,
                is2D: playerControlled,
                dopplerLevel: 0f);
            AC4SfxBank.SetLoop(
                gameObject, "reactor_idle", "se_ac", 34,
                playerControlled && !AC4GarageUI.IsOpen && !isOveredBoosting,
                targetVolume: 0.13f,
                pitch: 0.94f + Mathf.Clamp01(spdRatio) * 0.08f,
                fadeSpeed: 5f,
                is2D: playerControlled,
                dopplerLevel: 0f);

            _res.Tick(dt, isOveredBoosting, drainingEn);

            if (_anim != null)
            {
                _anim.aimPitchDeg = aimPitchDeg;
                _anim.aimYawOffsetDeg = Mathf.DeltaAngle(yawDeg, aimYawDeg);
                Vector3 localVel = transform.InverseTransformDirection(velocity);
                _anim.UpdateMovementAndParts(localVel, spdRatio, isGrounded, isQuickBoosting, qbDir, isOveredBoosting, aaTrigger, boostInputDirLocal, dt, TurnDeltaDeg, JustLanded, qbTriggerSeq, boostActive);
            }
        }

        private void ApplyAssaultArmorDamage(float power, float radius)
        {
            Vector3 center = transform.position + Vector3.up * 5f;
            PersistentID dealerId = AC4Session.PlayerUnitId;
            _aaUnits.Clear();
            if (NetworkSceneSingleton<LevelInfo>.i != null)
                BattlefieldGrid.GetUnitsInRangeNonAlloc(center.ToGlobalPosition(), radius + 20f, _aaUnits);
            else if (UnitRegistry.allUnits != null)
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
            AC4Weapons.ApplyExplosionToAfSubParts(center, radius, 0f, Mathf.Clamp(power * 0.06f, 140f, 480f), 120f, 180f, dealerId, null);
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
            => FindSurfaceY(pos, stepUpHeight, out _);

        private float FindSurfaceY(Vector3 pos, float stepUpHeight, out Collider surfaceCol)
        {
            Vector3 rayOrigin = pos + Vector3.up * stepUpHeight;
            int hitCount = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, _rayHits, 2500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float surfaceY = Datum.LocalSeaY;
            surfaceCol = null;
            for (int i = 0; i < hitCount; i++)
            {
                var h = _rayHits[i];
                if (h.collider != null && !h.collider.transform.IsChildOf(transform))
                {
                    if (h.point.y > surfaceY)
                    {
                        surfaceY = h.point.y;
                        surfaceCol = h.collider;
                    }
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
                int steps = Mathf.Clamp(Mathf.CeilToInt(move.magnitude / 1.4f), 1, 20);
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

        private bool IsNearBounceSurface(out Vector3 bounceNormal)
        {
            bounceNormal = Vector3.up;
            int cnt = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 4.5f, 5.2f, _overlapCols, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cnt; i++)
            {
                var c = _overlapCols[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                Vector3 closest = c.ClosestPoint(transform.position + Vector3.up * 4.5f);
                Vector3 diff = (transform.position + Vector3.up * 4.5f) - closest;
                if (diff.sqrMagnitude > 0.01f && diff.sqrMagnitude < 25f)
                {
                    bounceNormal = diff.normalized;
                    return true;
                }
            }
            return false;
        }

        public void TriggerQuickTurn(float angleDeg, bool playerControlled)
        {
            if (quickTurnCooldown > 0f || _res == null) return;
            if (!_res.ConsumeEN(2600f * AC4RegulationDB.Current.qbEnCostMult)) return;
            yawDeg += angleDeg;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            if (playerControlled && AC4Camera.Active)
                AC4Camera.AddYawOffset(angleDeg);
            quickTurnCooldown = 0.45f;
            qbTriggerSeq++;
            AC4VfxBank.SpawnQuickBoostBurst(transform.position + Vector3.up * 5.0f, -transform.forward, new Color(0.55f, 0.90f, 1.0f), 1.35f);
            AC4SfxBank.PlayCue("se_booster", 6, transform.position, 0.8f, 1.15f, 25f, 700f, 0f, is2D: playerControlled);
            if (playerControlled)
                AC4Session.SetToast(Mathf.Abs(angleDeg) > 120f ? "QUICK TURN 180°" : (angleDeg < 0 ? "QUICK TURN LEFT" : "QUICK TURN RIGHT"), 0.8f);
        }

        public void ToggleOrJettisonVob()
        {
            if (isVobActive)
            {
                JettisonVob(auto: false);
                return;
            }
            if (_vobSpent)
            {
                AC4Session.SetToast("VOB already jettisoned for this sortie.", 2.0f);
                return;
            }
            ActivateVob(7.5f);
        }

        public void ActivateVob(float duration = 7.5f)
        {
            if (isVobActive || _vobSpent) return;
            AttachVobMesh();
            isVobActive = true;
            isOveredBoosting = false;
            vobTimer = duration;
            vobMaxDuration = duration;
            AC4SfxBank.PlayCue("se_booster", 13, transform.position, 1.0f, 0.88f, 35f, 1200f, 0f, is2D: true);
            AC4VoiceManager.Play("overed_boost", 10f, highPriority: true);
            AC4Session.SetToast("VANGUARD OVERED BOOST ENGAGED [J: Jettison]", 3.2f);
            AC4Multiplayer.BroadcastEvent(AC4NetEventKind.VobStart, transform.position, transform.forward);
        }

        public void JettisonVob(bool auto)
        {
            isVobActive = false;
            _vobSpent = true;
            if (_vobRig != null)
            {
                var debris = _vobRig;
                _vobRig = null;
                debris.transform.SetParent(null, true);
                var td = debris.AddComponent<AC4DebrisProp>();
                td.velocity = velocity * 0.35f - transform.forward * 35f + Vector3.up * 18f;
                td.angularVel = new Vector3(45f, 90f, 32f);
                td.life = 14f;
                AC4VfxBank.SpawnExplosion(debris.transform.position, 1.4f, new Color(1f, 0.65f, 0.25f), Vector3.up, false);
            }
            AC4SfxBank.PlayCue("se_bombs", 2, transform.position, 0.78f);
            AC4Session.SetToast(auto ? "VOB AUTO-JETTISONED" : "VOB PACK JETTISONED", 2.2f);
            AC4Multiplayer.BroadcastEvent(AC4NetEventKind.VobJettison, transform.position, -transform.forward);
        }

        public void UpdateSpecs(AC4Specs specs)
        {
            if (specs == null) return;
            _specs = specs;
            if (_rb != null) _rb.mass = Mathf.Max(8f, specs.totalWeight * 0.001f);
        }

        private void AttachVobMesh()
        {
            if (_vobRig != null) return;
            var data = AC4BinaryLoader.LoadMesh("br9100");
            if (data == null || data.submeshes.Count == 0) return;
            _vobRig = new GameObject("AC4_VOB_Rig");
            Transform parent = (_h != null && _h.parts.TryGetValue("core", out var cInst) && cInst?.rootTransform != null)
                ? cInst.rootTransform : transform;
            _vobRig.transform.SetParent(parent, false);
            _vobRig.transform.localPosition = new Vector3(0f, 0.45f, -2.85f);
            _vobRig.transform.localRotation = Quaternion.identity;
            var sh = AC4Colorizer.GetMeshShader();
            var mat = new Material(sh);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.24f, 0.27f, 0.30f));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.55f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.48f);
            for (int i = 0; i < data.submeshes.Count; i++)
            {
                var sub = data.submeshes[i];
                if (sub?.mesh == null) continue;
                var go = new GameObject($"VOB_Sub_{i}");
                go.transform.SetParent(_vobRig.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = sub.mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }
    }

    public class AC4DebrisProp : MonoBehaviour
    {
        public Vector3 velocity;
        public Vector3 angularVel;
        public float life = 12f;

        private void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f) { Destroy(gameObject); return; }
            velocity.y -= 18f * dt;
            transform.position += velocity * dt;
            transform.Rotate(angularVel * dt, Space.Self);
            float floor = Datum.LocalSeaY + 0.5f;
            if (transform.position.y < floor)
            {
                transform.position = new Vector3(transform.position.x, floor, transform.position.z);
                velocity *= 0.2f;
                angularVel *= 0.35f;
            }
        }
    }
}
