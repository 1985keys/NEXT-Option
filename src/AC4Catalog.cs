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

        private static readonly Dictionary<string, (string cat, float ax, float az)> _stabMeta
            = new Dictionary<string, (string, float, float)>(StringComparer.OrdinalIgnoreCase)
        {
            { "headTop",     ("sub_head_top",    0.0f,  +2.4f) },
            { "headSideR",   ("sub_head_side",  +2.2f,  +1.5f) },
            { "headSideL",   ("sub_head_side",  -2.2f,  +1.5f) },
            { "coreUpperR",  ("sub_core_upper", +2.8f,  -2.2f) },
            { "coreUpperL",  ("sub_core_upper", -2.8f,  -2.2f) },
            { "coreLowerR",  ("sub_core_lower", +2.4f,  -1.6f) },
            { "coreLowerL",  ("sub_core_lower", -2.4f,  -1.6f) },
            { "armsR",       ("sub_arms",       +3.6f,  +1.2f) },
            { "armsL",       ("sub_arms",       -3.6f,  +1.2f) },
            { "legsBack",    ("sub_legs_back",   0.0f,  -4.0f) },
            { "legsUpperR",  ("sub_legs_upper", +2.6f,  +0.6f) },
            { "legsUpperL",  ("sub_legs_upper", -2.6f,  +0.6f) },
            { "legsUpperRB", ("sub_legs_upper", +2.6f,  -1.8f) },
            { "legsUpperLB", ("sub_legs_upper", -2.6f,  -1.8f) },
            { "legsMidR",    ("sub_legs_middle",+2.4f,  +0.4f) },
            { "legsMidL",    ("sub_legs_middle",-2.4f,  +0.4f) },
            { "legsMidRB",   ("sub_legs_middle",+2.4f,  -1.6f) },
            { "legsMidLB",   ("sub_legs_middle",-2.4f,  -1.6f) },
            { "legsLowR",    ("sub_legs_lower", +2.0f,  +0.5f) },
            { "legsLowL",    ("sub_legs_lower", -2.0f,  +0.5f) },
            { "legsLowRB",   ("sub_legs_lower", +2.0f,  -1.5f) },
            { "legsLowLB",   ("sub_legs_lower", -2.0f,  -1.5f) },
        };

        public static bool GetStabilizerContribution(string slotKey, AC4PartDef p, out float dX, out float dZ)
        {
            dX = 0f;
            dZ = 0f;
            if (string.IsNullOrEmpty(slotKey) || p == null || !_stabMeta.TryGetValue(slotKey, out var meta))
                return false;
            float w = Mathf.Max(8f, p.weight);
            // Aerodynamic / counterbalance moment per stabilizer fin
            dX = w * meta.ax * 13.5f;
            dZ = w * meta.az * 13.5f;
            return true;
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

            int stabWeight = 0;
            float stabTorX = 0f;
            float stabTorZ = 0f;
            if (lo.stabilizers != null)
            {
                foreach (var kv in lo.stabilizers)
                {
                    if (kv.Value <= 0 || !_stabMeta.TryGetValue(kv.Key, out var meta)) continue;
                    var sp = GetPart(meta.cat, kv.Value);
                    if (sp == null) continue;
                    stabWeight += sp.weight;
                    s.totalWeight += sp.weight;
                    s.totalEnDrain += sp.enDrain;
                    bodyWeight += sp.weight;
                    GetStabilizerContribution(kv.Key, sp, out float dx, out float dz);
                    stabTorX += dx;
                    stabTorZ += dz;
                }
            }
            s.bodyWeight = bodyWeight;
            s.stabilizerWeight = stabWeight;

            // Tune helpers (0..50 points -> +0%..+12% scaled) + Regulation preset
            float T(int idx) => lo.frsTuning != null && idx < lo.frsTuning.Length ? lo.frsTuning[idx] / 50f : 0f;
            var reg = AC4RegulationDB.Get(AC4SaveData.Current?.regulation ?? AC4Regulation.Reg140);
            s.totalAP = Mathf.RoundToInt(s.totalAP * reg.apMult);

            // 2D Center of Gravity (cgX: -Left/+Right, cgZ: -Back/+Front)
            float rawTorX = 0f;
            float rawTorZ = 0f;
            if (hd != null) rawTorZ += hd.weight * 0.28f;
            if (am != null) rawTorZ += am.weight * 0.16f;
            if (bs != null) rawTorZ -= bs.weight * 0.55f;
            if (ob != null) rawTorZ -= ob.weight * 0.85f;
            if (bb != null) rawTorZ += bb.weight * 0.45f;
            if (rArm != null) { rawTorX += rArm.weight * 1.18f; rawTorZ += rArm.weight * 1.05f; }
            if (lArm != null) { rawTorX -= lArm.weight * 1.18f; rawTorZ += lArm.weight * 1.05f; }
            if (rBack != null) { rawTorX += rBack.weight * 0.85f; rawTorZ -= rBack.weight * 1.25f; }
            if (lBack != null) { rawTorX -= lBack.weight * 0.85f; rawTorZ -= lBack.weight * 1.25f; }
            if (sh != null) { rawTorZ += sh.weight * 0.25f; }

            float massNorm = Mathf.Max(8500f, s.totalWeight);
            s.cogRawX = Mathf.Clamp((rawTorX / massNorm) * 185f, -100f, 100f);
            s.cogRawZ = Mathf.Clamp((rawTorZ / massNorm) * 185f, -100f, 100f);
            s.cogX = Mathf.Clamp(((rawTorX + stabTorX) / massNorm) * 185f, -100f, 100f);
            s.cogZ = Mathf.Clamp(((rawTorZ + stabTorZ) / massNorm) * 185f, -100f, 100f);
            s.cogOffset = Mathf.Sqrt(s.cogX * s.cogX + s.cogZ * s.cogZ);

            // Stability factor (0.50..1.05): unstabilized CoG noticeably degrades turn/aim/boost control
            float stabBase = 1.04f - Mathf.Clamp01(s.cogOffset / 65f) * 0.46f;
            s.stabilityFactor = Mathf.Clamp(stabBase + 0.06f * T(24), 0.50f, 1.08f);
            float armAimNorm = am != null ? Mathf.Clamp(am.aiming / 65f, 0.75f, 1.22f) : 1.0f;
            s.weaponStability = Mathf.Clamp(armAimNorm * (0.78f + 0.24f * s.stabilityFactor), 0.62f, 1.24f);

            s.maxPayload = (int)((lg?.maxPayload ?? 16000) * (1f + 0.12f * T(3)));
            s.overweight = bodyWeight > s.maxPayload;

            // EN Output, EN Load ratio, and real recovery impact
            s.enOutput = (int)((gn?.enOutput ?? 30000) * (1f + 0.14f * T(0)) * reg.enOutputMult);
            s.enCapacity = (int)((gn?.enCapacity ?? 85000) * (1f + 0.14f * T(1)) * reg.enCapMult);
            s.enDeficit = s.enOutput <= s.totalEnDrain;
            s.enLoadRatio = s.totalEnDrain / Mathf.Max(1f, s.enOutput);
            int netEn = s.enOutput - s.totalEnDrain;
            s.enRecovery = (int)((s.enDeficit
                ? Mathf.Max(600, 1400 + netEn / 4)
                : Mathf.Max(1600, netEn)) * reg.enRegenMult);
            s.enEfficiency = s.enDeficit
                ? Mathf.Clamp(0.72f - (s.enLoadRatio - 1f) * 1.15f, 0.42f, 0.72f)
                : Mathf.Clamp(1.16f - s.enLoadRatio * 0.44f, 0.72f, 1.14f);

            // Weight & Overweight mobility scaling
            float wtRatio = Mathf.Clamp(18500f / Mathf.Max(8500f, s.totalWeight), 0.56f, 1.48f);
            if (s.overweight)
            {
                float overFrac = Mathf.Clamp01((bodyWeight - s.maxPayload) / (float)Mathf.Max(1, s.maxPayload));
                wtRatio *= (0.68f - 0.28f * overFrac);
            }
            s.weightRatio = wtRatio;

            float obStab = 1f + 0.15f * T(2);
            s.paRectification = s.paRectification * obStab * Mathf.Clamp(s.enEfficiency, 0.75f, 1.08f);
            s.paMax = Mathf.Max(1800f, s.paRectification * 0.42f + 1200f);
            s.paRegenPerSec = (gn?.paRecover ?? 500) * 0.65f * (1f + 0.15f * T(2)) * Mathf.Clamp(s.enEfficiency, 0.65f, 1.10f);

            // Boosters (supports Tank built-in booster values if Booster == null)
            float mH = bs?.horizPower ?? (lg?.horizPower ?? 9000);
            float mV = bs?.vertPower ?? (lg?.vertPower ?? 7500);
            float mQ = bs?.qbPower ?? (lg?.qbPower ?? 35000);
            float sH = sb?.horizPower ?? 3500;
            float sQ = sb?.qbPower ?? 42000;
            float bH = bb?.horizPower ?? 4500;
            float bQ = bb?.qbPower ?? 25000;

            float mobScale = Mathf.Clamp(wtRatio * (0.80f + 0.22f * s.enEfficiency) * (0.82f + 0.20f * s.stabilityFactor), 0.45f, 1.55f);
            s.mainHorizThrust = mH * (1f + 0.12f * T(16)) * mobScale;
            s.mainVertThrust = mV * (1f + 0.12f * T(17)) * mobScale;
            s.sideThrust = sH * (1f + 0.12f * T(18)) * mobScale;
            s.backThrust = bH * (1f + 0.12f * T(19)) * mobScale;

            s.mainQbThrust = mQ * (1f + 0.12f * T(20)) * Mathf.Clamp(wtRatio * 0.85f + 0.2f * s.enEfficiency, 0.55f, 1.45f) * reg.qbThrustMult;
            s.sideQbThrust = sQ * (1f + 0.12f * T(21)) * Mathf.Clamp(wtRatio * 0.85f + 0.2f * s.enEfficiency, 0.55f, 1.45f) * reg.qbThrustMult;
            s.backQbThrust = bQ * (1f + 0.12f * T(22)) * Mathf.Clamp(wtRatio * 0.85f + 0.2f * s.enEfficiency, 0.55f, 1.45f) * reg.qbThrustMult;

            s.obCruiseThrust = (ob?.flyPower ?? 25000) * (1f + 0.15f * T(23)) * reg.obSpeedMult;
            s.obBurstThrust = (ob?.firstPower ?? 45000) * (1f + 0.12f * T(23)) * reg.obSpeedMult;

            float legSpd = lg?.movePerf ?? 2500;
            s.maxMoveSpeed = Mathf.Clamp(
                (legSpd * 0.011f + s.mainHorizThrust * 0.0044f) * (0.82f + 0.20f * T(24)) * reg.moveSpeedMult,
                34f, 225f);
            s.turnSpeedDeg = Mathf.Clamp(
                (lg?.turnPerf ?? 1600) * 0.088f * wtRatio * s.stabilityFactor * (0.80f + 0.22f * s.enEfficiency) * (1f + 0.15f * T(26)) * reg.turnSpeedMult,
                62f, 360f);
            s.jumpSpeed = Mathf.Clamp((lg?.jumpPerf ?? 900) * 0.048f * wtRatio * Mathf.Clamp(s.enEfficiency, 0.72f, 1.12f), 16f, 72f);

            // Mach 1..2 Overed Boost curve: best ultra-lightweight/balanced/high-OB builds cap cleanly at Mach 2 (680.6 m/s)
            float obPowerNorm = Mathf.Clamp(s.obCruiseThrust / 94645f, 0.24f, 1.05f);
            float wtNorm = Mathf.Clamp01((wtRatio - 0.56f) / (1.42f - 0.56f));
            float rawObSpeed = Mathf.Lerp(345f, 705f, Mathf.Pow(obPowerNorm, 0.72f) * Mathf.Lerp(0.46f, 1.04f, wtNorm));
            rawObSpeed *= (0.76f + 0.26f * Mathf.Clamp(s.stabilityFactor, 0.5f, 1.08f));
            rawObSpeed *= (0.72f + 0.28f * Mathf.Clamp(s.enEfficiency, 0.5f, 1.12f));
            if (s.overweight) rawObSpeed *= 0.72f;
            s.obMaxSpeed = Mathf.Clamp(rawObSpeed, 340f, 680.6f);
            s.obBurstSpeed = Mathf.Clamp(Mathf.Max(s.obMaxSpeed * 1.08f, 390f), 380f, 680.6f);

            s.lockMax = Mathf.Clamp(fc?.lockMax ?? 8, 2, 16);
            s.lockRange = Mathf.Clamp(fc?.lockDist ?? 1000, 500f, 2200f);
            s.lockTime = Mathf.Clamp(((fc?.secondLockTime ?? 40) / 60f) / Mathf.Clamp(s.weaponStability * (0.85f + 0.18f * s.enEfficiency) * (1f + 0.18f * T(27)), 0.65f, 1.45f), 0.10f, 1.6f);
            return s;
        }
    }
}
