using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4Catalog
    {
        public static AC4CatalogData Data { get; private set; }
        public static Dictionary<string, Dictionary<string, string>> SfxCues { get; private set; }
            = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Dictionary<int, AC4PartDef>> _byCatId
            = new Dictionary<string, Dictionary<int, AC4PartDef>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, AC4PaletteDef> _palettes = new Dictionary<int, AC4PaletteDef>();
        private static readonly Dictionary<int, AC4MotionMeta> _motions = new Dictionary<int, AC4MotionMeta>();

        public static void Load(string assetsDir)
        {
            string catPath = Path.Combine(assetsDir, "catalog.json");
            if (!File.Exists(catPath))
            {
                AC4Plugin.Log.LogError($"Missing catalog.json at {catPath}");
                Data = new AC4CatalogData();
                return;
            }
            Data = JsonConvert.DeserializeObject<AC4CatalogData>(File.ReadAllText(catPath)) ?? new AC4CatalogData();
            _byCatId.Clear();
            foreach (var kv in Data.parts)
            {
                var d = new Dictionary<int, AC4PartDef>();
                foreach (var p in kv.Value)
                    d[p.id] = p;
                _byCatId[kv.Key] = d;
            }
            _palettes.Clear();
            foreach (var p in Data.palettes) _palettes[p.id] = p;
            _motions.Clear();
            foreach (var m in Data.motions) _motions[m.id] = m;

            string sfxMapPath = Path.Combine(assetsDir, "sfx_map.json");
            SfxCues.Clear();
            if (File.Exists(sfxMapPath))
            {
                try
                {
                    var raw = JsonConvert.DeserializeObject<Dictionary<string, SfxBankJson>>(File.ReadAllText(sfxMapPath));
                    if (raw != null)
                    {
                        foreach (var kv in raw)
                            SfxCues[kv.Key] = kv.Value?.cues ?? new Dictionary<string, string>();
                    }
                }
                catch (Exception ex) { AC4Plugin.Log.LogWarning($"Failed reading sfx_map.json: {ex.Message}"); }
            }
            AC4Plugin.Log.LogInfo($"AC4 Catalog loaded: {_byCatId.Values.Sum(x => x.Count)} parts, {Data.presets.Count} presets, {Data.palettes.Count} palettes.");
        }

        private class SfxBankJson
        {
            public Dictionary<string, string> tracks = new Dictionary<string, string>();
            public Dictionary<string, string> cues = new Dictionary<string, string>();
        }

        public static List<AC4PartDef> GetParts(string cat)
        {
            if (Data?.parts != null && Data.parts.TryGetValue(cat, out var list)) return list;
            return new List<AC4PartDef>();
        }

        public static AC4PartDef GetPart(string cat, int id)
        {
            if (id <= 0) return null;
            if (_byCatId.TryGetValue(cat, out var d) && d.TryGetValue(id, out var part)) return part;
            return null;
        }

        public static AC4PartDef GetPartOrDefault(string cat, int id)
        {
            var p = GetPart(cat, id);
            if (p != null) return p;
            var list = GetParts(cat);
            return list.Count > 0 ? list[0] : null;
        }

        public static AC4PaletteDef GetPalette(int id) => _palettes.TryGetValue(id, out var p) ? p : null;
        public static AC4MotionMeta GetMotionMeta(int id) => _motions.TryGetValue(id, out var m) ? m : null;

        public static AC4Loadout LoadoutFromPreset(AC4PresetDef pr)
        {
            var lo = new AC4Loadout
            {
                name = pr.name,
                headId = pr.head,
                coreId = pr.core,
                armsId = pr.arms,
                legsId = pr.legs,
                fcsId = pr.fcs,
                generatorId = pr.generator,
                boosterId = pr.booster,
                backBoosterId = pr.backBooster,
                sideBoosterId = pr.sideBooster,
                overedBoosterId = pr.overedBooster,
                armUnitRId = pr.armUnitR,
                armUnitLId = pr.armUnitL,
                backUnitRId = pr.backUnitR,
                backUnitLId = pr.backUnitL,
                shoulderId = pr.shoulder,
                hangerRId = pr.hangerR,
                hangerLId = pr.hangerL,
                stabilizers = new Dictionary<string, int>(pr.stabilizers ?? new Dictionary<string, int>()),
            };
            if (pr.tunings != null)
            {
                for (int i = 0; i < Math.Min(32, pr.tunings.Count); i++)
                    lo.frsTuning[i] = pr.tunings[i];
            }
            var pal = GetPalette(pr.colorId);
            if (pal != null)
            {
                lo.colors.baseHex = pal.@base;
                lo.colors.aidHex = pal.aid;
                lo.colors.supportHex = pal.support;
                lo.colors.optionalHex = pal.optional;
                lo.colors.jointHex = pal.joint;
                lo.colors.eyeHex = pal.eye;
            }
            return lo;
        }

        public static AC4Specs ComputeSpecs(AC4Loadout lo)
        {
            var s = new AC4Specs();
            var hd = GetPartOrDefault("head", lo.headId);
            var cr = GetPartOrDefault("core", lo.coreId);
            var am = GetPartOrDefault("arms", lo.armsId);
            var lg = GetPartOrDefault("legs", lo.legsId);
            var fc = GetPartOrDefault("fcs", lo.fcsId);
            var gn = GetPartOrDefault("generator", lo.generatorId);
            var bs = GetPartOrDefault("booster", lo.boosterId);
            var bb = GetPartOrDefault("backbooster", lo.backBoosterId);
            var sb = GetPartOrDefault("sidebooster", lo.sideBoosterId);
            var ob = GetPartOrDefault("overedbooster", lo.overedBoosterId);
            var rArm = GetPart("arm_unit", lo.armUnitRId);
            var lArm = GetPart("arm_unit", lo.armUnitLId);
            var rBack = GetPart("back_unit", lo.backUnitRId);
            var lBack = GetPart("back_unit", lo.backUnitLId);
            var sh = GetPart("shoulder", lo.shoulderId);

            AC4PartDef[] all = { hd, cr, am, lg, fc, gn, bs, bb, sb, ob, rArm, lArm, rBack, lBack, sh };
            int bodyWeight = 0;
            foreach (var p in all)
            {
                if (p == null) continue;
                s.totalAP += p.ap;
                s.totalWeight += p.weight;
                s.totalEnDrain += p.enDrain;
                s.shellDef += p.shellDef;
                s.energyDef += p.energyDef;
                s.paRectification += p.paRect;
                s.paAntiDiffuse += p.paAntiDiff;
                if (p != lg) bodyWeight += p.weight;
            }

            // Tune helpers (0..50 points -> +0%..+12% scaled)
            float T(int idx) => lo.frsTuning != null && idx < lo.frsTuning.Length ? lo.frsTuning[idx] / 50f : 0f;

            s.maxPayload = (int)((lg?.maxPayload ?? 16000) * (1f + 0.12f * T(3)));
            s.overweight = bodyWeight > s.maxPayload;

            s.enOutput = (int)((gn?.enOutput ?? 30000) * (1f + 0.12f * T(0)));
            s.enCapacity = (int)((gn?.enCapacity ?? 85000) * (1f + 0.12f * T(1)));
            s.enRecovery = Mathf.Max(3500, s.enOutput - s.totalEnDrain);
            s.enDeficit = s.enOutput <= s.totalEnDrain;

            // AC4 thruster/Primal Armor/mobility scaling into playable Nuclear Option meters/sec
            float wtRatio = Mathf.Clamp(19000f / Mathf.Max(10000f, s.totalWeight), 0.72f, 1.45f);
            float obStab = 1f + 0.15f * T(2);
            s.paRectification = s.paRectification * obStab;
            s.paMax = Mathf.Max(1800f, s.paRectification * 0.42f + 1200f);
            s.paRegenPerSec = (gn?.paRecover ?? 500) * 0.65f * (1f + 0.15f * T(2));

            // Boosters (supports Tank built-in booster values if Booster == null)
            float mH = bs?.horizPower ?? (lg?.horizPower ?? 9000);
            float mV = bs?.vertPower ?? (lg?.vertPower ?? 7500);
            float mQ = bs?.qbPower ?? (lg?.qbPower ?? 35000);
            float sH = sb?.horizPower ?? 3500;
            float sQ = sb?.qbPower ?? 42000;
            float bH = bb?.horizPower ?? 4500;
            float bQ = bb?.qbPower ?? 25000;

            s.mainHorizThrust = mH * (1f + 0.12f * T(16));
            s.mainVertThrust = mV * (1f + 0.12f * T(17));
            s.sideThrust = sH * (1f + 0.12f * T(18));
            s.backThrust = bH * (1f + 0.12f * T(19));

            s.mainQbThrust = mQ * (1f + 0.12f * T(20));
            s.sideQbThrust = sQ * (1f + 0.12f * T(21));
            s.backQbThrust = bQ * (1f + 0.12f * T(22));

            s.obCruiseThrust = (ob?.flyPower ?? 25000) * (1f + 0.15f * T(23));
            s.obBurstThrust = ob?.firstPower ?? 45000;

            float legSpd = lg?.movePerf ?? 2500;
            s.maxMoveSpeed = Mathf.Clamp((legSpd * 0.011f + s.mainHorizThrust * 0.0042f) * wtRatio, 38f, 145f);
            s.turnSpeedDeg = Mathf.Clamp((lg?.turnPerf ?? 1600) * 0.085f * wtRatio * (1f + 0.15f * T(26)), 75f, 290f);
            s.jumpSpeed = Mathf.Clamp((lg?.jumpPerf ?? 900) * 0.048f * wtRatio, 20f, 65f);

            s.lockMax = Mathf.Clamp(fc?.lockMax ?? 8, 2, 16);
            s.lockRange = Mathf.Clamp(fc?.lockDist ?? 1000, 500f, 2200f);
            s.lockTime = Mathf.Clamp((fc?.secondLockTime ?? 40) / 60f, 0.18f, 1.5f);
            return s;
        }
    }
}
