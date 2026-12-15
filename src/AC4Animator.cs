using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    public enum AC4PartDoorState
    {
        Closed,
        Opening,
        OpenHold,
        Closing
    }

    internal enum AC4MotionCat
    {
        Idle = 0,
        FirstStep = 1,
        Walk = 2,
        Turn = 3,
        Dash = 4,
        DashBrake = 5,
        DashCutback = 6,
        SideBoost = 7,
        DriftTurn = 8,
        Jump = 12,
        Ascend = 22,
        Fall = 23,
        Land = 15,
        OBStart = 9,
        OBCruise = 10,
        Blade = 18
    }

    public class AC4PartAnimChannel
    {
        public string slot;
        public AC4PartInstance part;
        public AC4AnimClip clipIdle;
        public AC4AnimClip clipOpen;
        public AC4AnimClip clipLoop;
        public AC4AnimClip clipClose;
        public int sideFilter; // 0 = all bones, -1 = left only, 1 = right only
        public AC4PartDoorState state = AC4PartDoorState.Closed;
        public float timer;
        public float holdTimer;
        public bool triggerHeld;
        public bool continuousMode;
        public bool firePulseActive;
        public float firePulseTimer;
        public float fireStartSec;
        public float fireEndSec;
        public float pulseRate = 1f;

        // Specialized weapon mechanism modes detected straight from the base-game .ani tracks
        public bool isContinuousIdleLoop; // e.g. hr2080 AXIS coils spinning in idle + overdrive on fire
        public bool isStepIndexer;        // e.g. hr0040/hr0050 cylinder rotating -60deg per shot without snapping back
        public bool isContinuousSpinner;  // e.g. hr0010 gatling barrel spinning with spool-down inertia
        public float spinVelocity;
        public int stepIndex;
        public float stepVisualIdx;

        private readonly Dictionary<string, (Vector3 pos, Quaternion rot)> _rootDeltaRest
            = new Dictionary<string, (Vector3, Quaternion)>(StringComparer.OrdinalIgnoreCase);

        public bool NeedsDeploy => clipOpen != null && !isContinuousIdleLoop && state != AC4PartDoorState.OpenHold;
        public bool IsOpenReady => clipOpen == null || isContinuousIdleLoop || state == AC4PartDoorState.OpenHold;

        internal static bool IsRootContainerName(string bn) =>
            bn == "1" || bn == "2" || bn == "3" || bn == "4" || bn == "5" || bn == "6";

        internal static bool IsBoneExcludedBySide(string bn, int sideFilter)
        {
            if (sideFilter == 0 || string.IsNullOrEmpty(bn)) return false;
            string nl = bn.ToLowerInvariant();
            if (sideFilter < 0) // want LEFT only -> skip RIGHT bones
                return nl.StartsWith("r_") || nl.StartsWith("r0") || nl.EndsWith("_r") || nl == "2" || nl == "4" || nl == "6";
            else                // want RIGHT only -> skip LEFT bones
                return nl.StartsWith("l_") || nl.StartsWith("l0") || nl.EndsWith("_l") || nl == "1" || nl == "3" || nl == "5";
        }

        internal static bool ClipHasActualMotion(AC4AnimClip clip, int sideFilter, HashSet<string> motionBoneNames)
        {
            if (clip == null || clip.frameCount <= 2) return false;
            foreach (var tr in clip.tracks)
            {
                if (motionBoneNames != null && motionBoneNames.Contains(tr.boneName)) continue;
                if (IsBoneExcludedBySide(tr.boneName, sideFilter)) continue;
                if (tr.samples == null || tr.samples.Length < 2) continue;
                var s0 = tr.samples[0];
                for (int i = 1; i < tr.samples.Length; i++)
                {
                    var s = tr.samples[i];
                    if (Vector3.SqrMagnitude(s.pos - s0.pos) > 1e-5f || Quaternion.Angle(s.rot, s0.rot) > 0.25f)
                        return true;
                }
            }
            return false;
        }

        public void CacheRestTransforms(HashSet<string> motionBoneNames)
        {
            _rootDeltaRest.Clear();
            if (part?.boneMap == null) return;
            foreach (var kv in part.boneMap)
            {
                if (kv.Value == null) continue;
                if (IsRootContainerName(kv.Key) && (motionBoneNames == null || !motionBoneNames.Contains(kv.Key)))
                    _rootDeltaRest[kv.Key] = (kv.Value.localPosition, kv.Value.localRotation);
            }
        }

        public void ComputeClipActiveSpan(HashSet<string> motionBoneNames)
        {
            fireStartSec = 0f;
            fireEndSec = clipLoop != null ? clipLoop.Duration : 0.42f;
            isContinuousIdleLoop = false;
            isStepIndexer = false;
            isContinuousSpinner = false;

            string mid = part?.meshId?.ToLowerInvariant() ?? "";
            if (mid == "hr0040" || mid == "hl0040" || mid == "hr0050" || mid == "hl0050")
                isStepIndexer = true;
            else if (mid == "hr0010" || mid == "hl0010")
                isContinuousSpinner = true;

            if (clipOpen != null && clipIdle != null && ClipHasActualMotion(clipIdle, sideFilter, motionBoneNames) && clipIdle.frameCount >= 90)
                isContinuousIdleLoop = true;

            if (clipLoop == null || clipLoop.frameCount <= 2) return;

            int minIdx = int.MaxValue;
            int maxIdx = -1;
            foreach (var tr in clipLoop.tracks)
            {
                if (motionBoneNames != null && motionBoneNames.Contains(tr.boneName)) continue;
                if (IsBoneExcludedBySide(tr.boneName, sideFilter)) continue;
                if (tr.samples == null || tr.samples.Length < 2) continue;

                var s0 = tr.samples[0];
                for (int i = 1; i < tr.samples.Length; i++)
                {
                    var s = tr.samples[i];
                    if (Vector3.SqrMagnitude(s.pos - s0.pos) > 1e-5f || Quaternion.Angle(s.rot, s0.rot) > 0.25f)
                    {
                        if (i < minIdx) minIdx = i;
                        if (i > maxIdx) maxIdx = i;
                    }
                }
            }

            if (maxIdx > minIdx)
            {
                float fps = Mathf.Max(1f, clipLoop.fps);
                // Jump past dead leading frames (e.g. hr5030 Shaitan f0..58, hr5040 Iblis f0..54 before pump slide!)
                if (minIdx > 6 && (clipOpen == null || isContinuousIdleLoop))
                    fireStartSec = Mathf.Max(0f, (minIdx - 2) / fps);
                fireEndSec = Mathf.Min(clipLoop.Duration, (maxIdx + 2) / fps);
            }
        }

        public void TriggerOpen(float holdSeconds = 1.6f)
        {
            if (isContinuousIdleLoop) return;
            holdTimer = Mathf.Max(holdTimer, holdSeconds);
            if (state == AC4PartDoorState.OpenHold || state == AC4PartDoorState.Opening) return;
            state = clipOpen != null ? AC4PartDoorState.Opening : AC4PartDoorState.OpenHold;
            timer = (state == AC4PartDoorState.OpenHold) ? fireStartSec : 0f;
        }

        public void TriggerFirePulse(float holdSeconds = 1.8f, float pulseSeconds = 0.42f, bool isContinuous = false)
        {
            continuousMode = isContinuous;
            holdTimer = Mathf.Max(holdTimer, holdSeconds);
            if (isStepIndexer)
            {
                stepIndex++;
                firePulseActive = true;
                firePulseTimer = Mathf.Max(0.28f, pulseSeconds);
                return;
            }
            if (isContinuousSpinner || isContinuousIdleLoop)
            {
                spinVelocity = isContinuousIdleLoop ? 2.8f : 1.35f;
                firePulseActive = true;
                firePulseTimer = Mathf.Max(0.35f, pulseSeconds);
                if (state != AC4PartDoorState.OpenHold)
                    state = AC4PartDoorState.OpenHold;
                return;
            }

            float spanDur = Mathf.Max(0.22f, fireEndSec - fireStartSec);
            if (isContinuous)
            {
                pulseRate = 1.0f;
            }
            else
            {
                float targetWindow = Mathf.Max(0.55f, pulseSeconds);
                pulseRate = (spanDur > targetWindow * 1.12f)
                    ? Mathf.Clamp(spanDur / targetWindow, 1.0f, 2.35f)
                    : 1.0f;
            }
            float nextPulse = isContinuous ? Mathf.Max(0.35f, pulseSeconds) : (spanDur / pulseRate);

            if (state == AC4PartDoorState.OpenHold || isContinuousIdleLoop)
            {
                if (!isContinuous || !firePulseActive)
                    timer = fireStartSec;
                firePulseActive = true;
                firePulseTimer = nextPulse;
                return;
            }

            firePulseActive = true;
            firePulseTimer = nextPulse;
            if (state == AC4PartDoorState.Opening) return;
            state = clipOpen != null ? AC4PartDoorState.Opening : AC4PartDoorState.OpenHold;
            timer = (state == AC4PartDoorState.OpenHold) ? fireStartSec : 0f;
        }

        public void Update(float dt, HashSet<string> motionBoneNames)
        {
            if (part == null) return;

            if (triggerHeld)
            {
                holdTimer = Mathf.Max(holdTimer, 0.22f);
                if ((isContinuousSpinner || isContinuousIdleLoop || continuousMode)
                    && (state == AC4PartDoorState.OpenHold || clipOpen == null))
                {
                    firePulseActive = true;
                    firePulseTimer = Mathf.Max(firePulseTimer, 0.18f);
                }
            }

            if (isStepIndexer && clipLoop != null)
            {
                stepVisualIdx = Mathf.MoveTowards(stepVisualIdx, stepIndex, dt * 8.5f);
                int wholeSteps = Mathf.FloorToInt(stepVisualIdx);
                float frac = Mathf.Clamp01(stepVisualIdx - wholeSteps);
                float tCyl = Mathf.Clamp(frac * clipLoop.Duration, 0f, clipLoop.Duration);
                ApplyStepIndexer(tCyl, wholeSteps, motionBoneNames);
                if (holdTimer > 0f) holdTimer -= dt;
                if (firePulseActive)
                {
                    firePulseTimer -= dt;
                    if (firePulseTimer <= 0f) firePulseActive = false;
                }
                return;
            }

            if (isContinuousSpinner && clipLoop != null)
            {
                if (firePulseActive)
                {
                    firePulseTimer -= dt;
                    if (firePulseTimer <= 0f) firePulseActive = false;
                }
                float targetSpd = firePulseActive ? 1.45f : 0f;
                spinVelocity = Mathf.MoveTowards(spinVelocity, targetSpd, dt * (firePulseActive ? 8f : 1.9f));
                timer += dt * spinVelocity;
                ApplyClipAtTime(clipLoop, timer, true, motionBoneNames);
                return;
            }

            if (isContinuousIdleLoop && (clipLoop != null || clipIdle != null))
            {
                if (firePulseActive)
                {
                    firePulseTimer -= dt;
                    if (firePulseTimer <= 0f) firePulseActive = false;
                }
                float targetSpd = firePulseActive ? 2.9f : 1.0f;
                spinVelocity = Mathf.MoveTowards(spinVelocity, targetSpd, dt * (firePulseActive ? 7.5f : 2.2f));
                timer += dt * spinVelocity;
                ApplyClipAtTime(clipLoop ?? clipIdle, timer, true, motionBoneNames);
                return;
            }

            AC4AnimClip active = clipIdle;
            bool loop = true;
            float tEval = timer;

            switch (state)
            {
                case AC4PartDoorState.Opening:
                    active = clipOpen ?? clipIdle;
                    loop = false;
                    float openRate = active != null && active.Duration > 0.65f
                        ? Mathf.Clamp(active.Duration / 0.45f, 1.0f, 3.8f)
                        : 1.0f;
                    timer += dt * openRate;
                    tEval = active != null ? Mathf.Min(timer, active.Duration) : timer;
                    if (active == null || timer >= active.Duration)
                    {
                        state = AC4PartDoorState.OpenHold;
                        timer = fireStartSec;
                        tEval = fireStartSec;
                    }
                    break;

                case AC4PartDoorState.OpenHold:
                    if (holdTimer > 0f) holdTimer -= dt;
                    if (firePulseActive)
                    {
                        firePulseTimer -= dt;
                        if (firePulseTimer <= 0f) firePulseActive = false;
                    }

                    if (clipLoop != null && (firePulseActive || clipOpen == null))
                    {
                        active = clipLoop;
                        float spanDur = Mathf.Max(0.1f, fireEndSec - fireStartSec);
                        timer += dt * pulseRate;
                        loop = false;
                        tEval = firePulseActive
                            ? (fireStartSec + Mathf.Repeat(timer - fireStartSec, spanDur))
                            : fireStartSec;
                    }
                    else if (clipOpen != null)
                    {
                        timer += dt;
                        active = clipOpen;
                        loop = false;
                        tEval = clipOpen.Duration;
                    }
                    else
                    {
                        timer += dt;
                        active = clipIdle;
                        loop = true;
                        tEval = timer;
                    }

                    if (holdTimer <= 0f && !firePulseActive)
                    {
                        state = clipClose != null ? AC4PartDoorState.Closing : AC4PartDoorState.Closed;
                        timer = 0f;
                    }
                    break;

                case AC4PartDoorState.Closing:
                    bool reverseOpen = clipClose == null && clipOpen != null;
                    active = clipClose ?? clipOpen ?? clipIdle;
                    loop = false;
                    float closeRate = active != null && active.Duration > 0.65f
                        ? Mathf.Clamp(active.Duration / 0.45f, 1.0f, 3.8f)
                        : 1.0f;
                    timer += dt * closeRate;
                    tEval = active != null
                        ? (reverseOpen ? Mathf.Max(0f, active.Duration - timer) : Mathf.Min(timer, active.Duration))
                        : timer;
                    if (active == null || timer >= active.Duration)
                    {
                        state = AC4PartDoorState.Closed;
                        timer = 0f;
                        tEval = 0f;
                    }
                    break;

                case AC4PartDoorState.Closed:
                default:
                    timer += dt;
                    active = clipIdle;
                    loop = true;
                    tEval = timer;
                    break;
            }

            if (active != null)
                ApplyClipAtTime(active, tEval, loop, motionBoneNames);
        }

        private void ApplyStepIndexer(float tCyl, int wholeSteps, HashSet<string> motionBoneNames)
        {
            foreach (var tr in clipLoop.tracks)
            {
                if (motionBoneNames != null && motionBoneNames.Contains(tr.boneName)) continue;
                if (IsBoneExcludedBySide(tr.boneName, sideFilter)) continue;
                if (tr.samples == null || tr.samples.Length < 2) continue;
                if (!part.boneMap.TryGetValue(tr.boneName, out var bT) || bT == null) continue;

                clipLoop.EvaluateBone(tr.boneName, tCyl, false, out Vector3 p, out Quaternion r);
                clipLoop.EvaluateBone(tr.boneName, 0f, false, out _, out Quaternion r0);
                clipLoop.EvaluateBone(tr.boneName, clipLoop.Duration, false, out _, out Quaternion rEnd);
                Quaternion stepQ = rEnd * Quaternion.Inverse(r0);
                Quaternion accumQ = Quaternion.identity;
                int modSteps = ((wholeSteps % 6) + 6) % 6;
                for (int k = 0; k < modSteps; k++) accumQ = stepQ * accumQ;
                bT.localRotation = accumQ * r;
                bT.localPosition = p;
            }
        }

        private void ApplyClipAtTime(AC4AnimClip active, float tEval, bool loop, HashSet<string> motionBoneNames)
        {
            foreach (var tr in active.tracks)
            {
                if (motionBoneNames != null && motionBoneNames.Contains(tr.boneName)) continue;
                if (IsBoneExcludedBySide(tr.boneName, sideFilter)) continue;
                if (!part.boneMap.TryGetValue(tr.boneName, out var bT) || bT == null) continue;

                if (IsRootContainerName(tr.boneName) && _rootDeltaRest.TryGetValue(tr.boneName, out var baseRt))
                {
                    active.EvaluateBone(tr.boneName, tEval, loop, out Vector3 p, out Quaternion r);
                    active.EvaluateBone(tr.boneName, 0f, false, out Vector3 p0, out Quaternion r0);
                    bT.localPosition = baseRt.pos + (p - p0);
                    bT.localRotation = baseRt.rot * (Quaternion.Inverse(r0) * r);
                    continue;
                }

                if (tr.parentIdx < 0) continue;
                active.EvaluateBone(tr.boneName, tEval, loop, out Vector3 pos, out Quaternion rot);
                bT.localRotation = rot;
                bT.localPosition = pos;
            }
        }
    }

    public class AC4Animator : MonoBehaviour
    {
        private AC4AssemblyHandles _h;
        private readonly HashSet<string> _motionBoneSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Full-body movement & chaining state
        private AC4AnimClip _curClip;
        private AC4AnimClip _prevClip;
        private float _curTime;
        private float _prevTime;
        private bool _curLoop = true;
        private bool _prevLoop = true;
        private float _blend = 1f;
        private float _blendSpeed = 6.0f;
        private int _curAp2Id = -1;
        private AC4MotionCat _curCat = AC4MotionCat.Idle;

        // Smooth chaining & anti-repeat state
        private float _glideDirAngleDeg;
        private float _walkPhaseTime;
        private float _firstStepTimer;
        private float _dashCutbackTimer;
        private float _dashCutbackCooldown;
        private int _dashCutbackAp2;
        private float _dashBrakeTimer;
        private int _dashBrakeAp2;
        private bool _wasDashing;
        private Vector2 _lastDashDir2 = Vector2.up;
        private float _qbHoldTimer;
        private int _lastQbDir;
        private int _lastQbSeq;
        private float _jumpStartTimer;
        private bool _wasGrounded = true;
        private bool _inAscendState;
        private bool _inFallState;
        private float _landTimer;
        private float _obIgniteTimer;
        private bool _wasOb;
        private float _airVelYSmooth;
        private float _fallConfirmTimer;
        private float _airBlendDamp;
        private float _airLeanPitchSmooth;
        private readonly Dictionary<string, Quaternion> _smoothBoneRots
            = new Dictionary<string, Quaternion>(StringComparer.OrdinalIgnoreCase);

        // Quadruped procedural boost/QB/OB jet articulation
        private float _quadBoostBlend;
        private float _quadAscendBlend;
        private float _quadObBlend;
        private Vector2 _quadGlideDirSmooth = Vector2.up;
        private float _glideInputXSmooth;
        private float _qbBankSmooth;

        public float aimPitchDeg;
        public float aimYawOffsetDeg;
        public float bladeTimer;
        public bool bladeIsRight;
        public bool bladeIsPile;

        // Upper-body weapon stance, firing recoil & mag-reload layer (from armweaponaiminfo.bin + ac_2 upper-body clips)
        private AC4WeaponAnimKind _armKindR = AC4WeaponAnimKind.RifleSemi;
        private AC4WeaponAnimKind _armKindL = AC4WeaponAnimKind.RifleSemi;
        private bool _isWeaponArm;
        private bool _reloadingR;
        private bool _reloadingL;
        private float _reloadTimerR;
        private float _reloadTimerL;
        private float _aimWeightR;
        private float _aimWeightL;
        private bool _triggerHeldR;
        private bool _triggerHeldL;
        private bool _continuousR;
        private bool _continuousL;
        private float _sustainFireR;
        private float _sustainFireL;
        private float _fireActiveTimerR;
        private float _fireActiveTimerL;
        private float _recoilArmR;
        private float _recoilArmL;
        private float _decayArmR = 3.6f;
        private float _decayArmL = 3.6f;
        private float _shotPhaseR;
        private float _shotPhaseL;
        private float _recoilBackR;
        private float _recoilBackL;
        private float _recoilShoulder;
        private float _recoilCore;
        private float _recoilCoreYaw;

        private AC4AnimClip _aimClipNeutral;
        private AC4AnimClip _aimClipMedium;
        private AC4AnimClip _aimClipHeavy;
        private AC4AnimClip _aimClipBrace;
        private AC4AnimClip _reloadClipLower;
        private AC4AnimClip _reloadClipRack;

        private readonly Dictionary<string, AC4PartAnimChannel> _partChannels
            = new Dictionary<string, AC4PartAnimChannel>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Transform, Vector3> _recoilPivotRestPos
            = new Dictionary<Transform, Vector3>();

        private static bool IsUpperBodyBone(string bn, out int armSide)
        {
            armSide = 0;
            if (string.IsNullOrEmpty(bn)) return false;
            string n = bn.ToLowerInvariant();
            if (n == "r_kata" || n == "r_2ude" || n == "r_ude" || n == "r_te") { armSide = 1; return true; }
            if (n == "l_kata" || n == "l_2ude" || n == "l_ude" || n == "l_te") { armSide = -1; return true; }
            if (n == "core" || n == "head") { armSide = 0; return true; }
            return false;
        }

        public static void ApplyIdlePoseImmediate(AC4AssemblyHandles h)
        {
            var idle = AC4AnimBank.GetMotionClip(h.motionBank, 0);
            if (idle == null) return;
            foreach (var kv in h.motionBones)
            {
                if (kv.Value == null) continue;
                idle.EvaluateBone(kv.Key, 0f, true, out Vector3 p, out Quaternion r);
                if (kv.Key == "center" || kv.Key == "c_center" || kv.Key == "k_center")
                    kv.Value.localPosition = p;
                kv.Value.localRotation = r;
            }
        }

        private static AC4AnimClip FindPartClip(string meshId, int slotFallback, params string[] names)
        {
            foreach (string nm in names)
            {
                var c = AC4AnimBank.GetPartClip(meshId, nm, -1);
                if (c != null) return c;
            }
            return slotFallback >= 0 ? AC4AnimBank.GetPartClip(meshId, null, slotFallback) : null;
        }

        private void RegisterPartChannel(string key, AC4PartInstance p, AC4AnimClip c0, AC4AnimClip c1, AC4AnimClip c2, AC4AnimClip c3, int sideFilter)
        {
            if (c1 == null && c2 == null && c3 == null) return;
            bool hasOwnBone = false;
            foreach (var checkClip in new[] { c2, c1, c3, c0 })
            {
                if (checkClip == null) continue;
                foreach (var tr in checkClip.tracks)
                {
                    if (_motionBoneSet.Contains(tr.boneName)) continue;
                    if (AC4PartAnimChannel.IsBoneExcludedBySide(tr.boneName, sideFilter)) continue;
                    if (tr.parentIdx >= 0 || AC4PartAnimChannel.IsRootContainerName(tr.boneName))
                    {
                        hasOwnBone = true;
                        break;
                    }
                }
                if (hasOwnBone) break;
            }
            if (!hasOwnBone) return;

            var ch = new AC4PartAnimChannel
            {
                slot = key,
                part = p,
                clipIdle = c0,
                clipOpen = c1,
                clipLoop = c2,
                clipClose = c3,
                sideFilter = sideFilter,
            };
            if (ch.clipClose == null && c2 != null && c1 != null && (key == "core" || key == "overedbooster"))
                ch.clipClose = c2; // cr* cores use a0000=idle, a0001=open, a0002=close

            ch.CacheRestTransforms(_motionBoneSet);
            ch.ComputeClipActiveSpan(_motionBoneSet);
            _partChannels[key] = ch;
            ch.Update(0f, _motionBoneSet); // Apply closed frame-0 rest pose immediately
        }

        public void Init(AC4AssemblyHandles handles)
        {
            _h = handles;
            _motionBoneSet.Clear();
            foreach (var k in handles.motionBones.Keys) _motionBoneSet.Add(k);

            _partChannels.Clear();
            _recoilPivotRestPos.Clear();
            _smoothBoneRots.Clear();

            // Cache base-game AC4 upper-body weapon stance & magazine reload clips (armweaponaiminfo / ac_2)
            _aimClipNeutral = AC4AnimBank.GetMotionClip(handles.motionBank, 120) ?? AC4AnimBank.GetMotionClip(handles.motionBank, 0);
            _aimClipMedium = AC4AnimBank.GetMotionClip(handles.motionBank, 81) ?? _aimClipNeutral;
            _aimClipHeavy = AC4AnimBank.GetMotionClip(handles.motionBank, 82) ?? _aimClipMedium;
            _aimClipBrace = AC4AnimBank.GetMotionClip(handles.motionBank, 86) ?? _aimClipHeavy;
            _reloadClipLower = AC4AnimBank.GetMotionClip(handles.motionBank, 92);
            _reloadClipRack = AC4AnimBank.GetMotionClip(handles.motionBank, 93) ?? AC4AnimBank.GetMotionClip(handles.motionBank, 91);

            foreach (var p in handles.parts.Values)
            {
                if (p?.recoilPivots == null) continue;
                foreach (var piv in p.recoilPivots)
                    if (piv != null) _recoilPivotRestPos[piv] = piv.localPosition;
            }

            // Bind per-part open/close/fire channels
            foreach (var kv in handles.parts)
            {
                var p = kv.Value;
                if (p == null) continue;
                if (string.Equals(kv.Key, "legs", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(kv.Key, "head", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!AC4AnimBank.PartClipsBySlot.TryGetValue(p.meshId, out var slots) || slots.Count == 0)
                    continue;

                bool hasDistinctL = AC4AnimBank.GetPartClip(p.meshId, "l001", -1) != null || AC4AnimBank.GetPartClip(p.meshId, "l002", -1) != null;
                bool hasDistinctR = AC4AnimBank.GetPartClip(p.meshId, "r001", -1) != null || AC4AnimBank.GetPartClip(p.meshId, "r002", -1) != null;

                if (kv.Key == "arms" || (hasDistinctL && hasDistinctR && kv.Key == "shoulder"))
                {
                    RegisterPartChannel($"{kv.Key}_l", p,
                        FindPartClip(p.meshId, 0, "l000", "a000", "a0000", "a00_000"),
                        FindPartClip(p.meshId, 1, "l001", "a001", "a0001", "a00_001"),
                        FindPartClip(p.meshId, 2, "l002", "a002", "a0002", "a00_002"),
                        FindPartClip(p.meshId, 3, "l003", "a003", "a0003", "a00_003"), -1);
                    RegisterPartChannel($"{kv.Key}_r", p,
                        FindPartClip(p.meshId, 0, "r000", "a000", "a0000", "a00_000"),
                        FindPartClip(p.meshId, 1, "r001", "a001", "a0001", "a00_001"),
                        FindPartClip(p.meshId, 2, "r002", "a002", "a0002", "a00_002"),
                        FindPartClip(p.meshId, 3, "r003", "a003", "a0003", "a00_003"), 1);
                    if (kv.Key == "arms") continue; // L & R arms own independent barrels/shrouds!
                }

                var c0 = FindPartClip(p.meshId, 0, "a000", "a0000", "a00_000", "s000", "r000", "l000");
                var c1 = FindPartClip(p.meshId, 1, "a001", "a0001", "a00_001", "s001", "r001", "l001");
                var c2 = FindPartClip(p.meshId, 2, "a002", "a0002", "a00_002", "s002", "r002", "l002");
                var c3 = FindPartClip(p.meshId, 3, "a003", "a0003", "a00_003", "s003", "r003", "l003");
                RegisterPartChannel(kv.Key, p, c0, c1, c2, c3, 0);
            }

            PlayState(0, AC4MotionCat.Idle, true, 0f, false);
            ApplyIdlePoseImmediate(_h);
        }

        public void UpdateArmWeaponStates(AC4WeaponAnimKind kindR, AC4WeaponAnimKind kindL, bool reloadR, bool reloadL, bool isWeaponArm, bool triggerHeldR = false, bool triggerHeldL = false)
        {
            _armKindR = kindR;
            _armKindL = kindL;
            _isWeaponArm = isWeaponArm;
            _triggerHeldR = triggerHeldR && !reloadR;
            _triggerHeldL = triggerHeldL && !reloadL;
            if (reloadR && !_reloadingR) _reloadTimerR = 0f;
            if (reloadL && !_reloadingL) _reloadTimerL = 0f;
            _reloadingR = reloadR;
            _reloadingL = reloadL;
        }

        public void SetSlotTriggerHeld(string slot, bool isRight, bool held)
        {
            var ch = ResolveChannel(slot, isRight);
            if (ch != null) ch.triggerHeld = held;
            if (slot.StartsWith("shoulder", StringComparison.OrdinalIgnoreCase))
            {
                if (_partChannels.TryGetValue("shoulder_l", out var sl)) sl.triggerHeld = held;
                if (_partChannels.TryGetValue("shoulder_r", out var sr)) sr.triggerHeld = held;
            }
        }

        private AC4PartAnimChannel ResolveChannel(string slot, bool isRight = true)
        {
            if (_partChannels.TryGetValue(slot, out var ch)) return ch;
            if (slot.StartsWith("shoulder", StringComparison.OrdinalIgnoreCase))
            {
                if (_partChannels.TryGetValue(isRight ? "shoulder_r" : "shoulder_l", out var schS)) return schS;
                if (_partChannels.TryGetValue("shoulder", out var sch)) return sch;
            }
            if (slot.StartsWith("arm_", StringComparison.OrdinalIgnoreCase))
            {
                if (_partChannels.TryGetValue(isRight ? "arms_r" : "arms_l", out var achS)) return achS;
                if (_partChannels.TryGetValue("arms", out var ach)) return ach;
            }
            return null;
        }

        public bool NeedsDeployBeforeFire(string slot, bool isRight = true)
        {
            var ch = ResolveChannel(slot, isRight);
            return ch != null && ch.NeedsDeploy;
        }

        public bool IsPartOpenReady(string slot, bool isRight = true)
        {
            var ch = ResolveChannel(slot, isRight);
            return ch == null || ch.IsOpenReady;
        }

        public void OpenPart(string slot, float holdSeconds = 1.6f)
        {
            if (_partChannels.TryGetValue(slot, out var ch))
                ch.TriggerOpen(holdSeconds);
            else if (slot.StartsWith("shoulder", StringComparison.OrdinalIgnoreCase))
            {
                if (_partChannels.TryGetValue("shoulder_l", out var sl)) sl.TriggerOpen(holdSeconds);
                if (_partChannels.TryGetValue("shoulder_r", out var sr)) sr.TriggerOpen(holdSeconds);
                if (_partChannels.TryGetValue("shoulder", out var sch)) sch.TriggerOpen(holdSeconds);
            }
            else if (slot.StartsWith("arm_", StringComparison.OrdinalIgnoreCase))
            {
                bool isR = slot.EndsWith("_r", StringComparison.OrdinalIgnoreCase);
                if (_partChannels.TryGetValue(isR ? "arms_r" : "arms_l", out var achS)) achS.TriggerOpen(holdSeconds);
                if (_partChannels.TryGetValue("arms", out var ach)) ach.TriggerOpen(holdSeconds);
            }
        }

        private void ApplyArmShot(
            ref AC4WeaponAnimKind armKind, ref bool continuousFlag, ref float activeTimer,
            ref float shotPhase, ref float decayArm, ref float recoilArm, float sustainFire,
            AC4WeaponAnimKind kind, bool isContinuous, float cooldownSec, float kick, float armDecay, float yawSign)
        {
            armKind = kind;
            continuousFlag = isContinuous;
            activeTimer = isContinuous
                ? Mathf.Clamp(cooldownSec + 0.14f, 0.18f, 0.45f)
                : Mathf.Clamp(cooldownSec + 0.55f, 0.75f, 1.9f);
            decayArm = armDecay;

            if (isContinuous)
            {
                // Keep cyclic phase continuous across rapid shots; hold steady braced recoil floor
                if (sustainFire < 0.15f && recoilArm < 0.08f)
                    shotPhase = 0f;
                float sustainFloor = Mathf.Lerp(0.34f, 0.44f, sustainFire);
                float nextRec = Mathf.Max(sustainFloor, recoilArm * 0.65f + kick * 0.42f);
                recoilArm = Mathf.Clamp(nextRec, sustainFloor, 0.64f);
                _recoilCore = Mathf.Clamp(Mathf.Max(_recoilCore, 0.20f + kick * 0.20f), 0f, 0.65f);
                _recoilCoreYaw = Mathf.Clamp(Mathf.Lerp(_recoilCoreYaw, yawSign * 0.26f, 0.45f) + yawSign * kick * 0.12f, -0.75f, 0.75f);
            }
            else
            {
                shotPhase = 0f;
                recoilArm = Mathf.Clamp(recoilArm * 0.25f + kick, 0.3f, 1.25f);
                _recoilCore = Mathf.Clamp01(_recoilCore + kick * 0.42f);
                _recoilCoreYaw = Mathf.Clamp(_recoilCoreYaw + yawSign * kick * 0.62f, -1f, 1f);
            }
        }

        public void TriggerWeaponFire(string slot, bool isRight, bool isHeavy, bool isEnergy, float cooldownSec, AC4WeaponAnimKind kind = AC4WeaponAnimKind.RifleSemi)
        {
            bool isContinuous = !isHeavy && (kind == AC4WeaponAnimKind.RifleAuto || cooldownSec <= 0.30f);
            float holdSec = isContinuous ? Mathf.Clamp(cooldownSec + 0.38f, 0.50f, 1.0f) : Mathf.Clamp(cooldownSec + 1.25f, 1.45f, 2.8f);
            float pulseSec = isContinuous ? Mathf.Clamp(cooldownSec * 1.45f, 0.35f, 1.45f) : Mathf.Clamp(cooldownSec * 0.94f, 0.28f, 1.45f);

            var ch = ResolveChannel(slot, isRight);
            ch?.TriggerFirePulse(holdSec, pulseSec, isContinuous);
            if (slot.StartsWith("shoulder", StringComparison.OrdinalIgnoreCase))
            {
                if (_partChannels.TryGetValue("shoulder_l", out var sl)) sl.TriggerFirePulse(holdSec, pulseSec, isContinuous);
                if (_partChannels.TryGetValue("shoulder_r", out var sr)) sr.TriggerFirePulse(holdSec, pulseSec, isContinuous);
            }

            float kick = 0.72f;
            float armDecay = 3.8f;
            switch (kind)
            {
                case AC4WeaponAnimKind.Handgun:      kick = 0.86f; armDecay = 6.2f; break;
                case AC4WeaponAnimKind.RifleAuto:    kick = 0.56f; armDecay = 6.5f; break;
                case AC4WeaponAnimKind.RifleSemi:    kick = 0.78f; armDecay = 4.2f; break;
                case AC4WeaponAnimKind.Shotgun:      kick = 1.05f; armDecay = 3.2f; break;
                case AC4WeaponAnimKind.HeavyCannon:  kick = 1.22f; armDecay = 2.0f; break;
                case AC4WeaponAnimKind.LaserRifle:   kick = 0.72f; armDecay = 3.4f; break;
                case AC4WeaponAnimKind.MissilePod:   kick = 0.42f; armDecay = 4.0f; break;
                case AC4WeaponAnimKind.BackCannon:   kick = 1.15f; armDecay = 2.4f; break;
                case AC4WeaponAnimKind.Flare:        kick = 0.55f; armDecay = 4.5f; break;
            }

            if (slot.Equals("arm_r", StringComparison.OrdinalIgnoreCase))
            {
                ApplyArmShot(ref _armKindR, ref _continuousR, ref _fireActiveTimerR, ref _shotPhaseR, ref _decayArmR, ref _recoilArmR,
                    _sustainFireR, kind, isContinuous, cooldownSec, kick, armDecay, 1f);
            }
            else if (slot.Equals("arm_l", StringComparison.OrdinalIgnoreCase))
            {
                ApplyArmShot(ref _armKindL, ref _continuousL, ref _fireActiveTimerL, ref _shotPhaseL, ref _decayArmL, ref _recoilArmL,
                    _sustainFireL, kind, isContinuous, cooldownSec, kick, armDecay, -1f);
            }
            else if (slot.Equals("back_r", StringComparison.OrdinalIgnoreCase))
            {
                _recoilBackR = Mathf.Clamp(_recoilBackR * 0.3f + kick, 0.3f, 1.25f);
                _recoilCore = Mathf.Clamp01(_recoilCore + kick * 0.60f);
                _recoilCoreYaw = Mathf.Clamp(_recoilCoreYaw + kick * 0.72f, -1f, 1f);
            }
            else if (slot.Equals("back_l", StringComparison.OrdinalIgnoreCase))
            {
                _recoilBackL = Mathf.Clamp(_recoilBackL * 0.3f + kick, 0.3f, 1.25f);
                _recoilCore = Mathf.Clamp01(_recoilCore + kick * 0.60f);
                _recoilCoreYaw = Mathf.Clamp(_recoilCoreYaw - kick * 0.72f, -1f, 1f);
            }
            else if (slot.StartsWith("shoulder", StringComparison.OrdinalIgnoreCase))
            {
                _recoilShoulder = Mathf.Clamp01(_recoilShoulder * 0.3f + kick * 0.85f);
                _recoilCore = Mathf.Clamp01(_recoilCore + kick * 0.30f);
            }
        }

        public void TriggerBlade(bool isRight, bool isPile = false)
        {
            bladeIsRight = isRight;
            bladeIsPile = isPile;
            bladeTimer = isPile ? 0.72f : 0.82f;
            string slot = isRight ? "arm_r" : "arm_l";
            OpenPart(slot, 1.05f);
            ResolveChannel(slot, isRight)?.TriggerFirePulse(1.05f, bladeTimer, false);
        }

        private static int DirectionToOctantAp2(Vector2 dirLocal, int[] table8)
        {
            float ang = Mathf.Atan2(dirLocal.x, dirLocal.y) * Mathf.Rad2Deg;
            if (ang >= -22.5f && ang < 22.5f) return table8[0];
            if (ang >= 22.5f && ang < 67.5f) return table8[1];
            if (ang >= 67.5f && ang < 112.5f) return table8[2];
            if (ang >= 112.5f && ang < 157.5f) return table8[3];
            if (ang >= 157.5f || ang < -157.5f) return table8[4];
            if (ang >= -157.5f && ang < -112.5f) return table8[5];
            if (ang >= -112.5f && ang < -67.5f) return table8[6];
            return table8[7];
        }

        // Exact acmotion.bin tables: F, RF, R, RB, B, LB, L, LF
        private static readonly int[] OctantFirstStep  = { 1, 5, 9, 15, 11, 13, 7, 3 };
        private static readonly int[] OctantWalk       = { 2, 6, 10, 16, 12, 14, 8, 4 };
        private static readonly int[] OctantDashBrake  = { 25, 28, 30, 32, 26, 31, 29, 27 };
        private static readonly int[] OctantDashCutback= { 26, 31, 29, 27, 25, 28, 30, 32 };

        private Quaternion ApplyQuadLegBoostOffset(string bn, Quaternion rot, float hSpd, float speedRatio)
        {
            float w = _quadBoostBlend;
            if (w <= 0.005f) return rot;

            string nl = bn.ToLowerInvariant();
            bool isLeft = nl.StartsWith("l_") || nl.StartsWith("fl_") || nl.StartsWith("bl_");
            bool isRight = nl.StartsWith("r_") || nl.StartsWith("fr_") || nl.StartsWith("br_");
            if (!isLeft && !isRight) return rot;

            float sideSign = isLeft ? -1f : 1f;
            bool isFront = nl.StartsWith("fl_") || nl.StartsWith("fr_") || (!nl.EndsWith("2") && !nl.StartsWith("bl_") && !nl.StartsWith("br_"));
            bool isRear = !isFront;
            bool isMomo = nl.Contains("momo");
            bool isSune = nl.Contains("sune");
            bool isTuma = nl.Contains("tuma") || nl.Contains("kakato");
            if (!isMomo && !isSune && !isTuma) return rot;

            float spdK = Mathf.Clamp01(Mathf.Max(speedRatio, hSpd / 45f));
            float fwdK = Mathf.Clamp(_quadGlideDirSmooth.y, -1f, 1f);
            float latK = _glideInputXSmooth;
            // Outer stabilizer dips & flares while leading legs tuck when strafing
            float sideLead = Mathf.Clamp(-latK * sideSign, -1f, 1f);

            float qbEnv = 0f;
            float qbDirLat = 0f;
            float qbDirFwd = 0f;
            if (_qbHoldTimer > 0f)
            {
                float maxDur = (_lastQbDir == 2 || _lastQbDir == 3) ? 0.68f : 0.36f;
                qbEnv = Mathf.Sin(Mathf.Clamp01(_qbHoldTimer / maxDur) * Mathf.PI);
                if (_lastQbDir == 2) qbDirLat = -1f;
                else if (_lastQbDir == 3) qbDirLat = 1f;
                else if (_lastQbDir == 0) qbDirFwd = 1f;
                else qbDirFwd = -1f;
            }

            float ob = _quadObBlend;
            float asc = _quadAscendBlend;
            float glideW = Mathf.Clamp01(1f - asc * 0.75f);
            float vibFreq = ob > 0.25f ? 26f : 15f;
            float vibAmp = ob > 0.25f ? 2.6f : (0.9f + 1.1f * spdK);
            float phaseOff = (isFront ? 0f : 1.7f) + (isLeft ? 0f : 0.9f);
            float jitter = Mathf.Sin(Time.time * vibFreq + phaseOff) * vibAmp;

            float rx = 0f, ry = 0f, rz = 0f;
            if (isMomo)
            {
                if (isFront)
                {
                    // Front thighs sweep up/forward & flare outward during glide/OB, drop down when ascending
                    float glidePitch = -17f - 10f * Mathf.Max(0f, fwdK) + 9f * Mathf.Max(0f, -fwdK) - 7f * sideLead - 10f * qbDirFwd * qbEnv;
                    float ascPitch = 16f;
                    float obPitch = -24f;
                    rx = Mathf.Lerp(glidePitch, ascPitch, asc) * (1f - ob) + obPitch * ob;
                    ry = sideSign * (14f * glideW + 20f * asc + 8f * ob) - latK * 8f - qbDirLat * 14f * qbEnv;
                    rz = -sideSign * (6f + 6f * ob) + latK * 8f + qbDirLat * 14f * qbEnv;
                }
                else
                {
                    // Rear thighs kick sharply backward & sweep up like stabilizer fins
                    float glidePitch = 21f + 11f * Mathf.Max(0f, fwdK) - 8f * Mathf.Max(0f, -fwdK) + 6f * sideLead + 11f * qbDirFwd * qbEnv;
                    float ascPitch = -16f;
                    float obPitch = 30f;
                    rx = Mathf.Lerp(glidePitch, ascPitch, asc) * (1f - ob) + obPitch * ob;
                    // On rear legs (-Z), +Y swings left outward (-X), -Y swings right outward (+X)
                    ry = -sideSign * (15f * glideW + 20f * asc + 10f * ob) + latK * 7f + qbDirLat * 12f * qbEnv;
                    rz = -sideSign * (5f + 5f * ob) + latK * 7f + qbDirLat * 12f * qbEnv;
                }
                rx += jitter;
            }
            else if (isSune)
            {
                if (isFront)
                {
                    float glideKnee = 30f + 12f * Mathf.Max(0f, fwdK) + 10f * sideLead;
                    float ascKnee = -16f;
                    float obKnee = 50f;
                    rx = (Mathf.Lerp(glideKnee, ascKnee, asc) * (1f - ob) + obKnee * ob) + jitter * 0.8f;
                }
                else
                {
                    float glideKnee = -26f - 14f * Mathf.Max(0f, fwdK) - 8f * sideLead;
                    float ascKnee = 16f;
                    float obKnee = -42f;
                    rx = (Mathf.Lerp(glideKnee, ascKnee, asc) * (1f - ob) + obKnee * ob) + jitter * 0.8f;
                }
            }
            else // tuma / kakato toes streamline aft
            {
                rx = isFront ? (20f * glideW + 24f * ob - 12f * asc) : (-22f * glideW - 26f * ob + 12f * asc);
            }

            Quaternion offQ = Quaternion.Euler(rx, ry, rz);
            return Quaternion.Slerp(rot, offQ * rot, w);
        }

        public void UpdateMovementAndParts(
            Vector3 localVel, float speedRatio, bool grounded,
            bool quickBoost, int qbDir, bool overedBoost, bool assaultArmor,
            Vector3 boostInputDir, float dt, float yawDeltaDeg = 0f, bool justLanded = false,
            int qbTriggerSeq = 0, bool boostActive = true)
        {
            if (_h == null) return;

            // Smoothly track directional boost-glide angle (ac_2:55 & ac_2:56 use CCW azimuth: 90=Left/+Z lean, 270=Right/-Z lean!)
            Vector2 hVel2 = new Vector2(localVel.x, localVel.z);
            float hSpd = hVel2.magnitude;
            Vector2 hIn2 = new Vector2(boostInputDir.x, boostInputDir.z);
            Vector2 glideDir2 = hIn2.sqrMagnitude > 0.04f ? hIn2.normalized
                              : (hVel2.sqrMagnitude > 0.25f ? hVel2.normalized : Vector2.up);
            float targetGlideAngle = Mathf.Atan2(-glideDir2.x, glideDir2.y) * Mathf.Rad2Deg;
            _glideDirAngleDeg = Mathf.MoveTowardsAngle(_glideDirAngleDeg, targetGlideAngle, dt * 420f);
            _quadGlideDirSmooth = Vector2.MoveTowards(_quadGlideDirSmooth, glideDir2, dt * 6.5f);
            float targetGlideInX = hIn2.sqrMagnitude > 0.04f ? glideDir2.x : Mathf.Clamp(localVel.x / 35f, -1f, 1f);
            _glideInputXSmooth = Mathf.MoveTowards(_glideInputXSmooth, targetGlideInX, dt * 7.5f);
            _walkPhaseTime = Mathf.Repeat(_walkPhaseTime + dt * Mathf.Clamp(0.85f + speedRatio * 1.4f, 0.9f, 2.2f), 1.6667f);

            // Detect new QuickBoost burst (even same-direction chains like Left -> Left, or Left -> Right!)
            bool newQbPulse = (qbTriggerSeq != _lastQbSeq) || (quickBoost && _qbHoldTimer <= 0f);
            _lastQbSeq = qbTriggerSeq;
            if (newQbPulse && (quickBoost || qbTriggerSeq > 0))
            {
                _lastQbDir = qbDir;
                bool isSideDodge = (qbDir == 2 || qbDir == 3);
                _qbHoldTimer = isSideDodge ? 0.68f : 0.36f;
                _dashCutbackTimer = 0f;
                _dashBrakeTimer = 0f;
                _firstStepTimer = 0f;
                OpenPart("core", 0.38f);
            }
            else if (_qbHoldTimer > 0f)
            {
                _qbHoldTimer -= dt;
            }

            if (_firstStepTimer > 0f) _firstStepTimer -= dt;
            if (_dashCutbackTimer > 0f) _dashCutbackTimer -= dt;
            if (_dashCutbackCooldown > 0f) _dashCutbackCooldown -= dt;
            if (_dashBrakeTimer > 0f) _dashBrakeTimer -= dt;
            if (_jumpStartTimer > 0f) _jumpStartTimer -= dt;
            if (_landTimer > 0f) _landTimer -= dt;

            if (_wasGrounded && !grounded && localVel.y > 3.5f)
                _jumpStartTimer = 0.28f;
            if (justLanded)
                _landTimer = 0.42f;
            _wasGrounded = grounded;

            if (overedBoost && !_wasOb) _obIgniteTimer = 0.52f;
            else if (_obIgniteTimer > 0f) _obIgniteTimer -= dt;
            _wasOb = overedBoost;

            // Update upper-body weapon aim weights (using armweaponaiminfo.bin responsiveness), reload & recoil timers
            if (_fireActiveTimerR > 0f) _fireActiveTimerR -= dt;
            if (_fireActiveTimerL > 0f) _fireActiveTimerL -= dt;
            _shotPhaseR += dt;
            _shotPhaseL += dt;
            if (_reloadingR) _reloadTimerR += dt; else _reloadTimerR = 0f;
            if (_reloadingL) _reloadTimerL += dt; else _reloadTimerL = 0f;

            float aimBlendRateR = GetAimBlendSpeed(_armKindR);
            float aimBlendRateL = GetAimBlendSpeed(_armKindL);
            bool sustainingR = _triggerHeldR && (_continuousR || _fireActiveTimerR > 0f);
            bool sustainingL = _triggerHeldL && (_continuousL || _fireActiveTimerL > 0f);
            _sustainFireR = Mathf.MoveTowards(_sustainFireR, sustainingR ? 1f : 0f, dt * (sustainingR ? 11.0f : 5.5f));
            _sustainFireL = Mathf.MoveTowards(_sustainFireL, sustainingL ? 1f : 0f, dt * (sustainingL ? 11.0f : 5.5f));

            bool keepAimReady = overedBoost || (AC4Session.PlayerNext == gameObject && AC4Session.PlayerFCS != null && AC4Session.PlayerFCS.primaryTarget != null);
            float targetAimR = (_triggerHeldR || _fireActiveTimerR > 0f || _reloadingR) ? 1f : (keepAimReady ? 0.85f : 0f);
            float targetAimL = (_triggerHeldL || _fireActiveTimerL > 0f || _reloadingL) ? 1f : (keepAimReady ? 0.85f : 0f);
            _aimWeightR = Mathf.MoveTowards(_aimWeightR, targetAimR, dt * (targetAimR > _aimWeightR ? Mathf.Max(aimBlendRateR, 10.5f) : aimBlendRateR * 0.55f));
            _aimWeightL = Mathf.MoveTowards(_aimWeightL, targetAimL, dt * (targetAimL > _aimWeightL ? Mathf.Max(aimBlendRateL, 10.5f) : aimBlendRateL * 0.55f));

            float armFloorR = sustainingR ? (_sustainFireR * 0.42f) : 0f;
            float armFloorL = sustainingL ? (_sustainFireL * 0.42f) : 0f;
            _recoilArmR = Mathf.MoveTowards(_recoilArmR, armFloorR, dt * (sustainingR ? 2.4f : _decayArmR));
            _recoilArmL = Mathf.MoveTowards(_recoilArmL, armFloorL, dt * (sustainingL ? 2.4f : _decayArmL));
            _recoilBackR = Mathf.MoveTowards(_recoilBackR, 0f, dt * 2.6f);
            _recoilBackL = Mathf.MoveTowards(_recoilBackL, 0f, dt * 2.6f);
            _recoilShoulder = Mathf.MoveTowards(_recoilShoulder, 0f, dt * 3.2f);
            float coreFloor = (sustainingR || sustainingL) ? 0.22f * Mathf.Max(_sustainFireR, _sustainFireL) : 0f;
            _recoilCore = Mathf.MoveTowards(_recoilCore, coreFloor, dt * ((sustainingR || sustainingL) ? 1.8f : 2.8f));
            _recoilCoreYaw = Mathf.MoveTowards(_recoilCoreYaw, 0f, dt * ((sustainingR || sustainingL) ? 1.6f : 2.8f));

            // Detect dash direction cutback & dash braking
            bool dashingNow = grounded && !overedBoost && !quickBoost && boostActive && (boostInputDir.sqrMagnitude > 0.05f || hSpd > 3.5f);

            if (dashingNow && hVel2.sqrMagnitude > 4f && hIn2.sqrMagnitude > 0.1f && _dashCutbackCooldown <= 0f)
            {
                Vector2 vNorm = hVel2.normalized;
                Vector2 iNorm = hIn2.normalized;
                if (Vector2.Dot(vNorm, iNorm) < -0.35f)
                {
                    _dashCutbackAp2 = DirectionToOctantAp2(iNorm, OctantDashCutback);
                    _dashCutbackTimer = 0.42f;
                    _dashCutbackCooldown = 0.55f;
                }
            }
            if (_wasDashing && grounded && boostInputDir.sqrMagnitude < 0.04f && hSpd < 22f && hSpd > 0.5f && _qbHoldTimer <= 0f)
            {
                _dashBrakeAp2 = DirectionToOctantAp2(_lastDashDir2, OctantDashBrake);
                _dashBrakeTimer = 0.46f;
            }
            if (dashingNow && hVel2.sqrMagnitude > 4f)
                _lastDashDir2 = hVel2.normalized;
            _wasDashing = dashingNow;

            // Smoothed vertical & freefall state hysteresis (prevents chop/snap across ascend <-> glide <-> freefall <-> land)
            _airVelYSmooth = Mathf.Lerp(_airVelYSmooth, localVel.y, 1f - Mathf.Exp(-dt * 8.5f));
            if (_airVelYSmooth > 10.5f || (boostInputDir.y > 0.25f && _airVelYSmooth > 3.5f)) _inAscendState = true;
            else if (_airVelYSmooth < 3.0f) _inAscendState = false;

            bool wantFall = !grounded && _airVelYSmooth < -9.5f && hIn2.sqrMagnitude < 0.08f && !overedBoost;
            if (wantFall)
            {
                _fallConfirmTimer += dt;
                if (_fallConfirmTimer >= 0.14f) _inFallState = true;
            }
            else
            {
                _fallConfirmTimer = 0f;
                if (_airVelYSmooth > -3.5f || hIn2.sqrMagnitude > 0.16f || grounded)
                    _inFallState = false;
            }

            // 1. Resolve AC4 AcMotion ap2Id & category + blend time
            int targetAp2 = 0;
            AC4MotionCat targetCat = AC4MotionCat.Idle;
            bool loop = true;
            float animRate = 1.0f;
            float startPhase = -1f; // -1 = start at 0, >=0 = resume phase

            if (bladeTimer > 0f)
            {
                bladeTimer -= dt;
                targetCat = AC4MotionCat.Blade;
                if (bladeIsPile)
                    targetAp2 = bladeIsRight ? (grounded ? 68 : 69) : (grounded ? 66 : 67);
                else
                    targetAp2 = bladeIsRight ? (grounded ? 99 : 100) : (grounded ? 49 : 50);
                loop = false;
                animRate = bladeIsPile ? 1.85f : 2.15f;
            }
            else if (overedBoost || assaultArmor)
            {
                if (_obIgniteTimer > 0f || assaultArmor)
                {
                    targetCat = AC4MotionCat.OBStart;
                    targetAp2 = 62;
                    loop = false;
                    animRate = 2.0f;
                }
                else
                {
                    targetCat = AC4MotionCat.OBCruise;
                    targetAp2 = hIn2.x < -0.3f ? 64 : (hIn2.x > 0.3f ? 65 : 63);
                    loop = true;
                }
                OpenPart("core", 0.35f);
                OpenPart("overedbooster", 0.35f);
            }
            else if (_qbHoldTimer > 0f)
            {
                targetCat = AC4MotionCat.SideBoost;
                int activeDir = quickBoost ? qbDir : _lastQbDir;
                if (activeDir == 0) targetAp2 = grounded ? 17 : 39;
                else if (activeDir == 1) targetAp2 = grounded ? 18 : 44;
                else if (activeDir == 2) targetAp2 = grounded ? 131 : 133;
                else targetAp2 = grounded ? 132 : 134;
                // Fallback when non-biped bank (e.g. quad ac_4_n) omits clip 17/18/39/44/131..134
                if (!AC4AnimBank.MotionClips.ContainsKey($"{_h.motionBank}:{targetAp2}"))
                {
                    if (activeDir == 2) targetAp2 = AC4AnimBank.MotionClips.ContainsKey($"{_h.motionBank}:29") ? 29 : (grounded ? 55 : 56);
                    else if (activeDir == 3) targetAp2 = AC4AnimBank.MotionClips.ContainsKey($"{_h.motionBank}:30") ? 30 : (grounded ? 55 : 56);
                    else if (activeDir == 0) targetAp2 = AC4AnimBank.MotionClips.ContainsKey($"{_h.motionBank}:25") ? 25 : (grounded ? 55 : 56);
                    else targetAp2 = AC4AnimBank.MotionClips.ContainsKey($"{_h.motionBank}:26") ? 26 : (grounded ? 55 : 56);
                }
                loop = false;
                animRate = (activeDir == 2 || activeDir == 3) ? 1.95f : 1.0f;
            }
            else if (grounded && _landTimer > 0f)
            {
                targetCat = AC4MotionCat.Land;
                targetAp2 = 51;
                loop = false;
                animRate = 1.95f;
            }
            else if (!grounded && _jumpStartTimer > 0f)
            {
                targetCat = AC4MotionCat.Jump;
                targetAp2 = 35;
                loop = false;
                animRate = 2.2f;
            }
            else if (!grounded)
            {
                if (_inAscendState)
                {
                    targetCat = AC4MotionCat.Ascend;
                    targetAp2 = 36;
                    loop = true;
                }
                else if (_inFallState)
                {
                    targetCat = AC4MotionCat.Fall;
                    targetAp2 = AC4AnimBank.MotionClips.ContainsKey($"{_h.motionBank}:37") ? 37 : 36;
                    loop = true;
                }
                else
                {
                    targetCat = AC4MotionCat.Dash;
                    targetAp2 = 56;
                    loop = true;
                    animRate = 0f;
                    startPhase = (Mathf.Repeat(_glideDirAngleDeg, 360f) / 360f) * 12f;
                }
            }
            else if (hSpd > 8f && Mathf.Abs(yawDeltaDeg) > 105f && boostActive)
            {
                targetCat = AC4MotionCat.DriftTurn;
                targetAp2 = yawDeltaDeg < 0f ? 141 : 142;
                loop = false;
                animRate = 1.6f;
            }
            else if (_dashCutbackTimer > 0f && _dashCutbackAp2 > 0)
            {
                targetCat = AC4MotionCat.DashCutback;
                targetAp2 = _dashCutbackAp2;
                loop = false;
                animRate = 1.75f;
            }
            else if (dashingNow)
            {
                targetCat = AC4MotionCat.Dash;
                targetAp2 = 55;
                loop = true;
                animRate = 0f;
                startPhase = (Mathf.Repeat(_glideDirAngleDeg, 360f) / 360f) * 12f;
            }
            else if (_dashBrakeTimer > 0f && _dashBrakeAp2 > 0 && hSpd < 15f)
            {
                targetCat = AC4MotionCat.DashBrake;
                targetAp2 = _dashBrakeAp2;
                loop = false;
                animRate = 1.45f;
            }
            else if (hSpd < 1.8f)
            {
                if (Mathf.Abs(yawDeltaDeg) > 15f)
                {
                    targetCat = AC4MotionCat.Turn;
                    targetAp2 = yawDeltaDeg < 0f ? 33 : 34;
                }
                else
                {
                    targetCat = AC4MotionCat.Idle;
                    targetAp2 = 0;
                }
                loop = true;
            }
            else
            {
                // Walk state with authentic AC4 First-Step (20f) -> Walk (50f) chaining (skip FirstStep on Quad/Tank banks without ap2:1)
                Vector2 dirNorm = hVel2.normalized;
                bool hasFirstStep = AC4AnimBank.MotionClips.ContainsKey($"{_h.motionBank}:1");
                if (hasFirstStep && (_curCat == AC4MotionCat.Idle || _curCat == AC4MotionCat.Turn || _curCat == AC4MotionCat.Land))
                {
                    targetCat = AC4MotionCat.FirstStep;
                    targetAp2 = DirectionToOctantAp2(dirNorm, OctantFirstStep);
                    _firstStepTimer = 0.42f;
                    loop = false;
                    animRate = 1.45f;
                }
                else if (hasFirstStep && _curCat == AC4MotionCat.FirstStep && _firstStepTimer > 0f)
                {
                    targetCat = AC4MotionCat.FirstStep;
                    targetAp2 = _curAp2Id;
                    loop = false;
                    animRate = 1.45f;
                }
                else
                {
                    targetCat = AC4MotionCat.Walk;
                    targetAp2 = DirectionToOctantAp2(dirNorm, OctantWalk);
                    loop = true;
                    animRate = Mathf.Clamp(0.85f + speedRatio * 1.4f, 0.9f, 2.2f);
                    startPhase = _walkPhaseTime;
                }
            }

            if (newQbPulse || targetAp2 != _curAp2Id)
            {
                float blendDur = ComputeBlendSeconds(_curCat, targetCat);
                PlayState(targetAp2, targetCat, loop, blendDur, forceRestart: newQbPulse, resumePhase: startPhase);
            }

            // 2. Advance clip clocks cleanly & blend full-body + AC4 upper-body weapon layers
            if (targetCat == AC4MotionCat.Dash && _curClip != null)
            {
                _curTime = (Mathf.Repeat(_glideDirAngleDeg, 360f) / 360f) * _curClip.Duration;
            }
            else
            {
                _curTime += dt * animRate;
                if (_curLoop && _curClip != null && _curClip.Duration > 0.01f)
                    _curTime = Mathf.Repeat(_curTime, _curClip.Duration);
                else if (!_curLoop && _curClip != null)
                    _curTime = Mathf.Min(_curTime, _curClip.Duration);
            }

            // Compute actual target aim angles (follow FCS locked target or screen center aim point even in Overed Boost!)
            float targetAimPitch = aimPitchDeg;
            float targetAimYaw = aimYawOffsetDeg;
            var fcs = AC4Session.PlayerNext == gameObject ? AC4Session.PlayerFCS : null;
            if (fcs != null && (fcs.primaryTarget != null || _triggerHeldR || _triggerHeldL || overedBoost))
            {
                Vector3 chestPos = transform.position + Vector3.up * 6f;
                Vector3 aimPt = fcs.GetAimPoint(chestPos, 1000f, AC4Session.PlayerMotor != null ? AC4Session.PlayerMotor.velocity : Vector3.zero, fcs.primaryTarget != null);
                Vector3 toAim = aimPt - chestPos;
                if (toAim.sqrMagnitude > 1f)
                {
                    Vector3 localAim = transform.InverseTransformDirection(toAim.normalized);
                    targetAimYaw = Mathf.Atan2(localAim.x, localAim.z) * Mathf.Rad2Deg;
                    targetAimPitch = -Mathf.Asin(Mathf.Clamp(localAim.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
                }
            }
            if (overedBoost) targetAimPitch -= 8f; // counteract forward aero crouch pitch during OBCruise so arms point clean ahead
            float coreAimPitch = Mathf.Clamp(targetAimPitch * 0.42f, -28f, 28f);
            float coreAimYaw = Mathf.Clamp(targetAimYaw * 0.65f, -45f, 45f);
            float armRemPitch = Mathf.Clamp(targetAimPitch - coreAimPitch, -58f, 58f);
            float armRemYaw = Mathf.Clamp(targetAimYaw - coreAimYaw, -42f, 42f);

            if (_prevClip != null)
            {
                _prevTime += dt;
                if (!_prevLoop)
                    _prevTime = Mathf.Min(_prevTime, _prevClip.Duration);
            }
            _blend = Mathf.MoveTowards(_blend, 1f, dt * _blendSpeed);

            float rawLeanPitch = Mathf.Clamp(localVel.z * 0.11f + boostInputDir.z * 5.0f - (!grounded ? Mathf.Clamp(-_airVelYSmooth * 0.28f, -4f, 10f) : 0f), -16f, 18f);
            _airLeanPitchSmooth = Mathf.Lerp(_airLeanPitchSmooth, rawLeanPitch, 1f - Mathf.Exp(-dt * 11f));
            float leanPitch = _airLeanPitchSmooth;
            float leanRoll = Mathf.Clamp(-localVel.x * 0.11f - boostInputDir.x * 6.5f, -16f, 16f);

            // Crisp banking during SideBoost (Left QB banks +Z Left, Right QB banks -Z Right; especially ac_2:133/134 air QB!)
            float targetQbBank = 0f;
            float targetQbPitch = 0f;
            if (_qbHoldTimer > 0f)
            {
                float maxDur = (_lastQbDir == 2 || _lastQbDir == 3) ? 0.68f : 0.36f;
                float env = Mathf.Sin(Mathf.Clamp01(_qbHoldTimer / maxDur) * Mathf.PI);
                if (_lastQbDir == 2) targetQbBank = (grounded ? 7f : 17f) * env;
                else if (_lastQbDir == 3) targetQbBank = (grounded ? -7f : -17f) * env;
                else if (_lastQbDir == 0) targetQbPitch = 10f * env;
                else if (_lastQbDir == 1) targetQbPitch = -10f * env;
            }
            _qbBankSmooth = Mathf.MoveTowards(_qbBankSmooth, targetQbBank, dt * 160f);

            // Quadruped (ac_4_n / ac_4h_n) dynamic boost / ascend / OB / QB leg reactivity (source clips 55/56 are static)
            bool isQuad = _h.motionBank.StartsWith("ac_4", StringComparison.OrdinalIgnoreCase);
            bool quadBoosting = isQuad && (!grounded || dashingNow || overedBoost || assaultArmor || _qbHoldTimer > 0f);
            bool quadAscending = isQuad && !grounded && (_inAscendState || _jumpStartTimer > 0f || localVel.y > 4f);
            bool quadOb = isQuad && (overedBoost || assaultArmor);
            _quadBoostBlend = Mathf.MoveTowards(_quadBoostBlend, quadBoosting ? 1f : 0f, dt * (quadBoosting ? 7.5f : 5.0f));
            _quadAscendBlend = Mathf.MoveTowards(_quadAscendBlend, quadAscending ? 1f : 0f, dt * (quadAscending ? 7.5f : 5.5f));
            _quadObBlend = Mathf.MoveTowards(_quadObBlend, quadOb ? 1f : 0f, dt * (quadOb ? 8.5f : 4.5f));

            // Evaluate upper-body reload clip time when magazine reloading
            AC4AnimClip reloadClip = null;
            float reloadTime = 0f;
            if (_reloadingR || _reloadingL)
            {
                float rt = _reloadingR ? _reloadTimerR : _reloadTimerL;
                if (rt < 0.35f && _reloadClipLower != null)
                {
                    reloadClip = _reloadClipLower;
                    reloadTime = Mathf.Clamp((rt / 0.35f) * _reloadClipLower.Duration, 0.08f, _reloadClipLower.Duration);
                }
                else if (_reloadClipRack != null)
                {
                    reloadClip = _reloadClipRack;
                    reloadTime = Mathf.Clamp((rt - 0.35f) * 1.55f, 0.08f, _reloadClipRack.Duration);
                }
            }

            foreach (var kv in _h.motionBones)
            {
                string bn = kv.Key;
                Transform tr = kv.Value;
                if (tr == null) continue;

                Vector3 rp = _h.boneRestPos.TryGetValue(bn, out var stored) ? stored : Vector3.zero;
                Quaternion rot = Quaternion.identity;

                if (_curClip != null)
                {
                    _curClip.EvaluateBone(bn, _curTime, _curLoop, out Vector3 cPos, out Quaternion cRot);
                    if (_prevClip != null && _blend < 0.999f)
                    {
                        float smoothBlend = Mathf.SmoothStep(0f, 1f, _blend);
                        _prevClip.EvaluateBone(bn, _prevTime, _prevLoop, out Vector3 pPos, out Quaternion pRot);
                        rot = Quaternion.Slerp(pRot, cRot, smoothBlend);
                        if (bn == "center" || bn == "c_center" || bn == "k_center")
                            rp = Vector3.Lerp(pPos, cPos, smoothBlend);
                    }
                    else
                    {
                        rot = cRot;
                        if (bn == "center" || bn == "c_center" || bn == "k_center")
                            rp = cPos;
                    }
                }

                // Smoothly layer AC4 upper-body weapon stance / reload / aim / recoil without disturbing legs!
                if (bladeTimer <= 0f && IsUpperBodyBone(bn, out int armSide))
                {
                    if (armSide == 1 && _aimWeightR > 0.01f)
                    {
                        if (_reloadingR && reloadClip != null)
                        {
                            reloadClip.EvaluateBone(bn, reloadTime, false, out _, out Quaternion relR);
                            rot = Quaternion.Slerp(rot, relR, _aimWeightR * 0.85f);
                        }
                        else
                        {
                            var aimClip = SelectAimClip(_armKindR);
                            if (aimClip != null)
                            {
                                aimClip.EvaluateBone(bn, 0f, true, out _, out Quaternion stanceR);
                                rot = Quaternion.Slerp(rot, stanceR, _aimWeightR * 0.92f);
                            }
                        }
                    }
                    else if (armSide == -1 && _aimWeightL > 0.01f)
                    {
                        if (_reloadingL && reloadClip != null)
                        {
                            reloadClip.EvaluateBone(bn, reloadTime, false, out _, out Quaternion relL);
                            rot = Quaternion.Slerp(rot, relL, _aimWeightL * 0.85f);
                        }
                        else
                        {
                            var aimClip = SelectAimClip(_armKindL);
                            if (aimClip != null)
                            {
                                aimClip.EvaluateBone(bn, 0f, true, out _, out Quaternion stanceL);
                                rot = Quaternion.Slerp(rot, stanceL, _aimWeightL * 0.92f);
                            }
                        }
                    }

                    // Apply base-game-matched per-weapon recoil / pump / snap motion
                    if (bn.Equals("core", StringComparison.OrdinalIgnoreCase))
                    {
                        rot = Quaternion.Euler(
                            coreAimPitch - _recoilCore * 9.5f,
                            coreAimYaw + _recoilCoreYaw * 8.5f,
                            0f) * rot;
                    }
                    else if (bn.Equals("head", StringComparison.OrdinalIgnoreCase))
                    {
                        float hPitch = Mathf.Clamp(targetAimPitch * 0.25f, -16f, 16f);
                        float hYaw = Mathf.Clamp(targetAimYaw * 0.28f, -24f, 24f);
                        rot = Quaternion.Euler(hPitch, hYaw, 0f) * rot;
                    }
                    else if (bn.Equals("r_kata", StringComparison.OrdinalIgnoreCase))
                    {
                        float pAim = armRemPitch * Mathf.Max(_aimWeightR, 0.35f);
                        float yAim = armRemYaw * _aimWeightR;
                        rot = ComputeArmKickEuler(_armKindR, _recoilArmR, _shotPhaseR, _sustainFireR, _continuousR, isRight: true, _recoilShoulder, pAim, yAim) * rot;
                    }
                    else if (bn.Equals("l_kata", StringComparison.OrdinalIgnoreCase))
                    {
                        float pAim = armRemPitch * Mathf.Max(_aimWeightL, 0.35f);
                        float yAim = armRemYaw * _aimWeightL;
                        rot = ComputeArmKickEuler(_armKindL, _recoilArmL, _shotPhaseL, _sustainFireL, _continuousL, isRight: false, _recoilShoulder, pAim, yAim) * rot;
                    }
                    else if (bn.Equals("r_ude", StringComparison.OrdinalIgnoreCase))
                    {
                        rot = ComputeForearmEuler(_armKindR, _recoilArmR, _shotPhaseR, _sustainFireR, _continuousR) * rot;
                    }
                    else if (bn.Equals("l_ude", StringComparison.OrdinalIgnoreCase))
                    {
                        rot = ComputeForearmEuler(_armKindL, _recoilArmL, _shotPhaseL, _sustainFireL, _continuousL) * rot;
                    }
                    else if (bn.Equals("r_te", StringComparison.OrdinalIgnoreCase))
                    {
                        float wrist = (_armKindR == AC4WeaponAnimKind.Handgun ? 22f : 12f) * _recoilArmR;
                        rot = Quaternion.Euler(-wrist, 0f, 0f) * rot;
                    }
                    else if (bn.Equals("l_te", StringComparison.OrdinalIgnoreCase))
                    {
                        float wrist = (_armKindL == AC4WeaponAnimKind.Handgun ? 22f : 12f) * _recoilArmL;
                        rot = Quaternion.Euler(-wrist, 0f, 0f) * rot;
                    }
                }

                if (bn.Equals("c_center", StringComparison.OrdinalIgnoreCase))
                {
                    rot = Quaternion.Euler((leanPitch + targetQbPitch) * 0.55f, 0f, leanRoll * 0.65f + _qbBankSmooth) * rot;
                    if (_quadBoostBlend > 0.01f && _landTimer <= 0f)
                        rp += new Vector3(0f, -0.22f * _quadBoostBlend - 0.18f * _quadObBlend + 0.14f * _quadAscendBlend, 0f);
                }
                else if (isQuad && _quadBoostBlend > 0.01f)
                {
                    rot = ApplyQuadLegBoostOffset(bn, rot, hSpd, speedRatio);
                }

                if (_airBlendDamp > 0f)
                {
                    float boneSmoothRate = (_curCat == AC4MotionCat.Fall || _curCat == AC4MotionCat.Ascend || _curCat == AC4MotionCat.Land) ? 13.5f : 18.0f;
                    if (_smoothBoneRots.TryGetValue(bn, out var prevSmoothRot) && bladeTimer <= 0f)
                        rot = Quaternion.Slerp(prevSmoothRot, rot, 1f - Mathf.Exp(-dt * boneSmoothRate));
                }
                _smoothBoneRots[bn] = rot;

                tr.localPosition = rp;
                tr.localRotation = rot;
            }
            if (_airBlendDamp > 0f) _airBlendDamp = Mathf.Max(0f, _airBlendDamp - dt);

            // Apply weapon-class-calibrated barrel/pivot blowback
            ApplyPivotKick("arm_r", _recoilArmR * GetPivotKickScale(_armKindR));
            ApplyPivotKick("arm_l", _recoilArmL * GetPivotKickScale(_armKindL));
            ApplyPivotKick("back_r", _recoilBackR * 1.25f);
            ApplyPivotKick("back_l", _recoilBackL * 1.25f);
            ApplyPivotKick("shoulder", _recoilShoulder * 0.70f);
            ApplyWeaponArmPivotKick();

            // 3. Update all open/close/fire/cylinder/spinner/pump part animations
            foreach (var ch in _partChannels.Values)
                ch.Update(dt, _motionBoneSet);

            // 4. Update directional booster plumes based on thrust vector
            float fwdInput = Vector3.Dot(boostInputDir, Vector3.forward);
            float rightInput = Vector3.Dot(boostInputDir, Vector3.right);
            bool mainActive = overedBoost || boostInputDir.y > 0.1f || fwdInput > 0.15f || (quickBoost && qbDir == 0);
            bool backActive = fwdInput < -0.15f || (quickBoost && qbDir == 1);
            bool sideLActive = rightInput > 0.15f || (quickBoost && qbDir == 3);
            bool sideRActive = rightInput < -0.15f || (quickBoost && qbDir == 2);

            SetPlumes(_h.mainPlumes, mainActive && !overedBoost, quickBoost ? 1.8f : 1.0f);
            SetPlumes(_h.backPlumes, backActive, quickBoost ? 1.8f : 1.0f);
            SetPlumes(_h.sidePlumesL, sideLActive, quickBoost ? 1.7f : 1.0f);
            SetPlumes(_h.sidePlumesR, sideRActive, quickBoost ? 1.7f : 1.0f);
            SetPlumes(_h.obPlumes, overedBoost, 1.35f + Mathf.Sin(Time.time * 24f) * 0.15f);
        }

        private static float GetAimBlendSpeed(AC4WeaponAnimKind kind)
        {
            switch (kind)
            {
                case AC4WeaponAnimKind.Handgun:     return 12.0f; // armweaponaiminfo blend = 1.000
                case AC4WeaponAnimKind.HeavyCannon: return 2.8f;  // armweaponaiminfo blend = 0.020
                case AC4WeaponAnimKind.BackCannon:  return 3.2f;
                default:                            return 6.5f;  // armweaponaiminfo blend = 0.080
            }
        }

        private AC4AnimClip SelectAimClip(AC4WeaponAnimKind kind)
        {
            if (_isWeaponArm) return _aimClipMedium ?? _aimClipNeutral;
            switch (kind)
            {
                case AC4WeaponAnimKind.HeavyCannon:
                case AC4WeaponAnimKind.BackCannon:  return _aimClipHeavy ?? _aimClipNeutral;
                case AC4WeaponAnimKind.Handgun:     return _aimClipNeutral;
                default:                            return _aimClipMedium ?? _aimClipNeutral;
            }
        }

        private static Quaternion ComputeArmKickEuler(AC4WeaponAnimKind kind, float recoil, float phase, float sustain, bool continuous, bool isRight, float shoulderRecoil, float pitchAim, float yawAim)
        {
            float yawSway = isRight ? (recoil * 6f + shoulderRecoil * 4f) : -(recoil * 6f + shoulderRecoil * 4f);
            float kickPitch;
            if (continuous || kind == AC4WeaponAnimKind.RifleAuto)
            {
                float vib = Mathf.Sin(phase * 42f) * (1.8f + sustain * 0.7f);
                kickPitch = recoil * 11f + (recoil > 0.05f ? vib : 0f);
            }
            else
            {
                kickPitch = recoil * (kind == AC4WeaponAnimKind.HeavyCannon ? 28f
                                  : kind == AC4WeaponAnimKind.Shotgun ? 24f
                                  : kind == AC4WeaponAnimKind.Handgun ? 20f
                                  : 17f);
            }
            return Quaternion.Euler(pitchAim - kickPitch, yawAim + yawSway, 0f);
        }

        private static Quaternion ComputeForearmEuler(AC4WeaponAnimKind kind, float recoil, float phase, float sustain, bool continuous)
        {
            if (kind == AC4WeaponAnimKind.Shotgun)
            {
                // Distinct shotgun pump tug slightly after recoil impulse (0.25s..0.65s)
                float pump = (phase > 0.18f && phase < 0.62f) ? Mathf.Sin(((phase - 0.18f) / 0.44f) * Mathf.PI) * 16f : 0f;
                return Quaternion.Euler(-recoil * 20f - pump, 0f, 0f);
            }
            if (continuous || kind == AC4WeaponAnimKind.RifleAuto)
            {
                float buzz = recoil > 0.05f ? Mathf.Sin(phase * 48f) * (1.6f + sustain * 0.6f) : 0f;
                return Quaternion.Euler(-recoil * 12f - buzz, 0f, 0f);
            }
            float bend = kind == AC4WeaponAnimKind.HeavyCannon ? 25f
                       : kind == AC4WeaponAnimKind.Handgun ? 14f
                       : 17f;
            return Quaternion.Euler(-recoil * bend, 0f, 0f);
        }

        private static float GetPivotKickScale(AC4WeaponAnimKind kind)
        {
            switch (kind)
            {
                case AC4WeaponAnimKind.HeavyCannon: return 1.25f;
                case AC4WeaponAnimKind.Shotgun:     return 1.05f;
                case AC4WeaponAnimKind.Handgun:     return 0.65f;
                case AC4WeaponAnimKind.RifleAuto:   return 0.42f;
                case AC4WeaponAnimKind.LaserRifle:  return 0.55f;
                default:                            return 0.85f;
            }
        }

        private float ComputeBlendSeconds(AC4MotionCat fromCat, AC4MotionCat toCat)
        {
            // Faithful to AC4 param/acanimhokan.bin (60Hz frame table):
            // 18:Blade=0s, 7:SideBoost=10f(0.14s), 4:Dash=5..15f after SB/Brake(0.16..0.28s),
            // 14:Flight=15..30f(0.22..0.32s), 2:Walk from FirstStep=10f(0.16s), 5/6:Brake/Cutback=20f(0.20s)
            switch (toCat)
            {
                case AC4MotionCat.Blade:       return 0.04f;
                case AC4MotionCat.SideBoost:   return 0.14f; // Smooth crossfade between left/right/air steps (never instant pop!)
                case AC4MotionCat.DriftTurn:   return 0.14f;
                case AC4MotionCat.OBStart:     return 0.14f;
                case AC4MotionCat.OBCruise:    return 0.18f;
                case AC4MotionCat.Jump:        return 0.16f;
                case AC4MotionCat.Land:        return fromCat == AC4MotionCat.Fall ? 0.24f : (fromCat == AC4MotionCat.Dash || fromCat == AC4MotionCat.SideBoost ? 0.16f : 0.22f);
                case AC4MotionCat.DashCutback: return 0.18f;
                case AC4MotionCat.DashBrake:   return 0.20f;
                case AC4MotionCat.FirstStep:   return 0.18f;
                case AC4MotionCat.Walk:        return fromCat == AC4MotionCat.FirstStep ? 0.15f : 0.24f;
                case AC4MotionCat.Dash:
                    if (fromCat == AC4MotionCat.Fall || fromCat == AC4MotionCat.Ascend) return 0.34f;
                    if (fromCat == AC4MotionCat.SideBoost) return 0.24f;
                    if (fromCat == AC4MotionCat.DashBrake || fromCat == AC4MotionCat.DashCutback) return 0.22f;
                    if (fromCat == AC4MotionCat.Dash) return 0.20f;
                    return 0.30f;
                case AC4MotionCat.Ascend:
                    return fromCat == AC4MotionCat.Fall ? 0.38f : 0.30f;
                case AC4MotionCat.Fall:
                    return fromCat == AC4MotionCat.SideBoost ? 0.32f : 0.40f;
                case AC4MotionCat.Idle:
                default:
                    if (fromCat == AC4MotionCat.Land || fromCat == AC4MotionCat.DashBrake) return 0.32f;
                    return 0.24f;
            }
        }

        private void PlayState(int ap2Id, AC4MotionCat cat, bool loop, float blendSeconds, bool forceRestart = false, float resumePhase = -1f)
        {
            var clip = AC4AnimBank.GetMotionClip(_h.motionBank, ap2Id);
            if (clip == null) return;
            if (!forceRestart && _curAp2Id == ap2Id && _curClip == clip) return;

            if (cat == AC4MotionCat.Fall || cat == AC4MotionCat.Ascend || cat == AC4MotionCat.Land || cat == AC4MotionCat.Jump
                || _curCat == AC4MotionCat.Fall || _curCat == AC4MotionCat.Ascend || !loop)
            {
                _airBlendDamp = Mathf.Max(_airBlendDamp, 0.42f);
            }

            _prevClip = blendSeconds > 0.005f ? _curClip : null;
            _prevTime = _curTime;
            _prevLoop = _curLoop;

            _curClip = clip;
            _curLoop = loop;
            _curAp2Id = ap2Id;
            _curCat = cat;

            if (!forceRestart && resumePhase >= 0f && clip.Duration > 0.01f)
                _curTime = Mathf.Repeat(resumePhase, clip.Duration);
            else
                _curTime = 0f;

            if (blendSeconds <= 0.005f || _prevClip == null)
            {
                _blend = 1f;
                _blendSpeed = 100f;
            }
            else
            {
                _blend = 0f;
                _blendSpeed = 1f / Mathf.Max(0.05f, blendSeconds);
            }
        }

        private void ApplyPivotKick(string slot, float kickZ)
        {
            if (!_h.parts.TryGetValue(slot, out var inst) || inst?.recoilPivots == null) return;
            foreach (var piv in inst.recoilPivots)
            {
                if (piv == null || !_recoilPivotRestPos.TryGetValue(piv, out var rest)) continue;
                piv.localPosition = rest + Vector3.back * kickZ;
            }
        }

        private void ApplyWeaponArmPivotKick()
        {
            if (!_h.parts.TryGetValue("arms", out var inst) || inst?.recoilPivots == null || inst.recoilPivots.Count == 0) return;
            _h.motionBones.TryGetValue("r_kata", out var rKataT);
            foreach (var piv in inst.recoilPivots)
            {
                if (piv == null || !_recoilPivotRestPos.TryGetValue(piv, out var rest)) continue;
                bool isR = rKataT != null && piv.IsChildOf(rKataT);
                float k = (isR ? _recoilArmR : _recoilArmL) * 0.80f;
                piv.localPosition = rest + Vector3.back * k;
            }
        }

        public void DisableAllPlumes()
        {
            if (_h == null) return;
            SetPlumes(_h.mainPlumes, false, 1f);
            SetPlumes(_h.backPlumes, false, 1f);
            SetPlumes(_h.sidePlumesL, false, 1f);
            SetPlumes(_h.sidePlumesR, false, 1f);
            SetPlumes(_h.obPlumes, false, 1f);
        }

        private static void SetPlumes(List<GameObject> plumes, bool active, float scaleMul)
        {
            if (plumes == null) return;
            for (int i = 0; i < plumes.Count; i++)
            {
                var p = plumes[i];
                if (p == null) continue;
                if (p.activeSelf != active) p.SetActive(active);
                if (active)
                {
                    p.transform.localScale = Vector3.one * scaleMul;
                }
                else
                {
                    var pss = p.GetComponentsInChildren<ParticleSystem>(true);
                    for (int k = 0; k < pss.Length; k++)
                    {
                        if (pss[k] != null) pss[k].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
            }
        }
    }
}
