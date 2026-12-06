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

            float maxRng = Mathf.Max(600f, _specs.lockRange * 2.2f); // generous Nuclear Option combat range scaling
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
                if (dot < 0.72f) continue; // inside FCS lock box (~44 deg half angle)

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

        public Vector3 GetAimPoint(Vector3 muzzlePos, float projectileSpeed)
        {
            if (primaryTarget != null)
            {
                Vector3 tgtPos = GetTargetAimPoint(primaryTarget);
                Vector3 tgtVel = Vector3.zero;
                if (primaryTarget.rb != null) tgtVel = primaryTarget.rb.velocity;
                float t = Mathf.Clamp(Vector3.Distance(muzzlePos, tgtPos) / Mathf.Max(60f, projectileSpeed), 0f, 3.0f);
                return tgtPos + tgtVel * t;
            }
            if (_cam != null)
            {
                Ray ray = new Ray(_cam.transform.position, _cam.transform.forward);
                int hitCount = Physics.RaycastNonAlloc(ray, _aimHits, 3500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                Vector3 bestPt = Vector3.zero;
                bool found = false;
                for (int i = 0; i < hitCount; i++)
                {
                    var h = _aimHits[i];
                    if (h.collider != null && !h.collider.transform.IsChildOf(transform) && h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        bestPt = h.point;
                        found = true;
                    }
                }
                if (found) return bestPt;
                return _cam.transform.position + _cam.transform.forward * 1400f;
            }
            return transform.position + transform.forward * 1000f;
        }
    }
}
