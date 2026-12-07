using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    public class AC4FCS : MonoBehaviour
    {
        public readonly List<Unit> lockedTargets = new List<Unit>();
        public Unit primaryTarget;
        public float primaryDist;
        public float lockProgress;

        private AC4Specs _specs;
        private Camera _cam;
        private readonly List<(Unit unit, float score, float dist)> _candidates = new List<(Unit, float, float)>(64);
        private static readonly RaycastHit[] _aimHits = new RaycastHit[32];

        public void Init(AC4Specs specs)
        {
            _specs = specs;
        }

        public void UpdateFCS(float dt, Camera cam)
        {
            _cam = cam;
            if (_specs == null || cam == null || UnitRegistry.allUnits == null) return;

            AC4Session.RefreshAllyCacheIfStale();

            float maxRng = Mathf.Max(3200f, _specs.lockRange * 3.4f); // generous Nuclear Option combat range scaling
            float maxRngSqr = maxRng * maxRng;
            int maxLocks = Mathf.Max(2, _specs.lockMax);

            _candidates.Clear();
            Vector3 acPos = transform.position + Vector3.up * 5f;
            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;

            foreach (var u in UnitRegistry.allUnits)
            {
                if (u == null || !u.gameObject.activeInHierarchy || u.Networkdisabled || u.unitState == Unit.UnitState.Destroyed) continue;

                Vector3 uPos = u.transform.position;
                Vector3 delta = uPos - acPos;
                float dSqr = delta.sqrMagnitude;
                if (dSqr > maxRngSqr || dSqr < 9f) continue;

                Vector3 toU = uPos - camPos;
                float distCam = toU.magnitude;
                if (distCam < 0.01f) continue;
                float dot = Vector3.Dot(camFwd, toU / distCam);
                if (dot < 0.70f) continue; // inside FCS lock box (~45 deg half angle)

                if (AC4Session.IsSelfOrAlly(u)) continue;

                float d = Mathf.Sqrt(dSqr);
                // Rank closest to reticle center
                float score = (1f - dot) * 800f + d * 0.12f;
                _candidates.Add((u, score, d));
            }

            _candidates.Sort((a, b) => a.score.CompareTo(b.score));

            primaryTarget = _candidates.Count > 0 ? _candidates[0].unit : null;
            primaryDist = _candidates.Count > 0 ? _candidates[0].dist : 0f;

            if (_candidates.Count > 0)
            {
                lockProgress = Mathf.Min(1f, lockProgress + dt / Mathf.Max(0.15f, _specs.lockTime));
            }
            else
            {
                lockProgress = Mathf.Max(0f, lockProgress - dt * 2f);
            }

            lockedTargets.Clear();
            if (lockProgress > 0.25f)
            {
                int count = Mathf.Min(maxLocks, _candidates.Count);
                for (int i = 0; i < count; i++)
                    lockedTargets.Add(_candidates[i].unit);
            }
        }

        public static Vector3 GetTargetAimPoint(Unit u)
        {
            if (u == null) return Vector3.zero;
            if (u is AC4NextUnit) return u.transform.position + Vector3.up * 5.2f;
            if (u.rb != null) return u.rb.worldCenterOfMass;
            if (u.partLookup != null)
            {
                for (int i = 0; i < u.partLookup.Count; i++)
                {
                    var p = u.partLookup[i];
                    if (p != null && p.hitPoints > 0f) return p.transform.position;
                }
            }
            return u.transform.position + Vector3.up * Mathf.Clamp(u.maxRadius * 0.35f, 1.0f, 4.5f);
        }

        public static Vector3 GetUnitVelocity(Unit u)
        {
            if (u == null) return Vector3.zero;
            if (u is AC4NextUnit nextU) return nextU.CurrentVelocity;
            return u.rb != null ? u.rb.velocity : Vector3.zero;
        }

        public static float SolveInterceptTime(Vector3 toTarget, Vector3 relVel, float projSpeed, float maxTime = 3.5f)
        {
            float spd = Mathf.Max(80f, projSpeed);
            float distSqr = toTarget.sqrMagnitude;
            if (distSqr < 1e-2f) return 0f;

            float a = Vector3.Dot(relVel, relVel) - spd * spd;
            float b = 2f * Vector3.Dot(toTarget, relVel);
            float c = distSqr;

            float t = -1f;
            if (Mathf.Abs(a) < 1e-3f)
            {
                if (b < -1e-3f) t = -c / b;
            }
            else
            {
                float disc = b * b - 4f * a * c;
                if (disc >= 0f)
                {
                    float sqrtD = Mathf.Sqrt(disc);
                    float t1 = (-b - sqrtD) / (2f * a);
                    float t2 = (-b + sqrtD) / (2f * a);
                    if (t1 > 0f && t2 > 0f) t = Mathf.Min(t1, t2);
                    else if (t1 > 0f) t = t1;
                    else if (t2 > 0f) t = t2;
                }
            }
            if (t <= 0f)
                t = Mathf.Sqrt(distSqr) / spd;
            return Mathf.Clamp(t, 0f, maxTime);
        }

        public Vector3 GetAimPoint(Vector3 muzzlePos, float projectileSpeed, Vector3 shooterVel = default, bool inheritShooterVel = false)
        {
            if (primaryTarget != null)
            {
                Vector3 tgtPos = GetTargetAimPoint(primaryTarget);
                Vector3 tgtVel = GetUnitVelocity(primaryTarget);
                Vector3 relVel = inheritShooterVel ? (tgtVel - shooterVel) : tgtVel;
                float t = SolveInterceptTime(tgtPos - muzzlePos, relVel, projectileSpeed, 3.5f);
                return tgtPos + relVel * t;
            }
            if (_cam != null)
            {
                Ray ray = _cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                int hitCount = Physics.RaycastNonAlloc(ray, _aimHits, 4200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                Vector3 bestPt = Vector3.zero;
                bool found = false;
                for (int i = 0; i < hitCount; i++)
                {
                    var h = _aimHits[i];
                    if (h.collider != null && !h.collider.transform.IsChildOf(transform) && h.distance > 12f && h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        bestPt = h.point;
                        found = true;
                    }
                }
                Vector3 screenPt = found ? bestPt : (ray.origin + ray.direction * 1800f);
                if (inheritShooterVel && shooterVel.sqrMagnitude > 1f)
                {
                    // Cancel lateral drift cleanly while letting forward velocity stack onto muzzle speed
                    Vector3 aimDir = (screenPt - muzzlePos).normalized;
                    Vector3 latVel = Vector3.ProjectOnPlane(shooterVel, aimDir);
                    float range = Vector3.Distance(muzzlePos, screenPt);
                    float effFwd = Mathf.Max(180f, projectileSpeed + Vector3.Dot(shooterVel, aimDir));
                    float t = Mathf.Clamp(range / effFwd, 0f, 1.8f);
                    screenPt -= Vector3.ClampMagnitude(latVel * t, range * 0.45f);
                }
                return screenPt;
            }
            return transform.position + transform.forward * 1000f;
        }

        public Unit FindCrosshairMagnetTarget(Vector3 origin, Vector3 dir, float maxRange, float minDot = 0.88f)
        {
            if (primaryTarget != null && primaryTarget.gameObject.activeInHierarchy && !primaryTarget.disabled && !primaryTarget.Networkdisabled)
            {
                Vector3 toPri = GetTargetAimPoint(primaryTarget) - origin;
                float dPri = toPri.magnitude;
                if (dPri > 1f && dPri <= maxRange && Vector3.Dot(dir.normalized, toPri / dPri) >= minDot)
                    return primaryTarget;
            }
            if (UnitRegistry.allUnits == null) return primaryTarget;
            Unit best = null;
            float bestScore = float.MinValue;
            Vector3 nd = dir.normalized;
            float maxRSqr = maxRange * maxRange;
            for (int i = 0; i < UnitRegistry.allUnits.Count; i++)
            {
                var u = UnitRegistry.allUnits[i];
                if (u == null || !u.gameObject.activeInHierarchy || u.disabled || u.Networkdisabled || u.unitState == Unit.UnitState.Destroyed) continue;
                if (AC4Session.IsSelfOrAlly(u)) continue;
                Vector3 toU = GetTargetAimPoint(u) - origin;
                float dSqr = toU.sqrMagnitude;
                if (dSqr < 9f || dSqr > maxRSqr) continue;
                float d = Mathf.Sqrt(dSqr);
                float dot = Vector3.Dot(nd, toU / d);
                if (dot < minDot) continue;
                if (dot > bestScore)
                {
                    bestScore = dot;
                    best = u;
                }
            }
            return best ?? primaryTarget;
        }
    }
}
