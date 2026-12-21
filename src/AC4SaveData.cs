using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace ArmoredCore4NO
{
    [Serializable]
    public class AC4SaveState
    {
        public long credits = 450000;
        public bool unlockAllParts = false;
        public AC4Difficulty difficulty = AC4Difficulty.Normal;
        public AC4Regulation regulation = AC4Regulation.Reg140;
        public AC4GarageLighting garageLighting = AC4GarageLighting.LineArkDaylight;
        public bool vobOnDeploy = true;
        public bool allowWallKick = true;
        public bool bgmEnabled = true;
        public float bgmVolume = 0.45f;
        public bool killRecoveryEnabled = true;
        public int orderMatchRank = 10;
        public int orderMatchWins = 0;
        public AC4Loadout activeLoadout = new AC4Loadout();
        public HashSet<string> unlockedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public List<AC4Loadout> customBlueprints = new List<AC4Loadout>();
    }

    public static class AC4SaveData
    {
        private static string _savePath;
        private static bool _dirty;
        private static float _dirtyTimer;
        public static AC4SaveState Current { get; private set; } = new AC4SaveState();

        public static void MarkDirty()
        {
            _dirty = true;
        }

        public static void TickSaveFlush(float dt)
        {
            if (!_dirty) return;
            _dirtyTimer += dt;
            if (_dirtyTimer >= 8.0f)
                Save();
        }

        public static void FlushNowIfDirty()
        {
            if (_dirty) Save();
        }

        public static void Load(string pluginDir)
        {
            _savePath = Path.Combine(pluginDir, "save.json");
            if (File.Exists(_savePath))
            {
                try
                {
                    Current = JsonConvert.DeserializeObject<AC4SaveState>(File.ReadAllText(_savePath)) ?? new AC4SaveState();
                    if (Current.customBlueprints == null) Current.customBlueprints = new List<AC4Loadout>();
                }
                catch
                {
                    Current = new AC4SaveState();
                }
            }
            else
            {
                // Default to flagship NEXT preset from catalog if present (e.g. SUPPLICE / AALIYAH / SUNSHINE)
                if (AC4Catalog.Data?.presets != null && AC4Catalog.Data.presets.Count > 0)
                {
                    var starter = AC4Catalog.Data.presets.Find(p => p.name.IndexOf("SUPPLICE", StringComparison.OrdinalIgnoreCase) >= 0)
                                  ?? AC4Catalog.Data.presets.Find(p => p.name.IndexOf("AALIYAH", StringComparison.OrdinalIgnoreCase) >= 0)
                                  ?? AC4Catalog.Data.presets[0];
                    Current.activeLoadout = AC4Catalog.LoadoutFromPreset(starter);
                }
                Save();
            }
            if (Current.activeLoadout.frsTuning == null || Current.activeLoadout.frsTuning.Length < 32)
                Current.activeLoadout.frsTuning = new int[32];
            if (Current.activeLoadout.stabilizers == null)
                Current.activeLoadout.stabilizers = new Dictionary<string, int>();
            UnlockLoadoutParts(Current.activeLoadout);
        }

        public static void UnlockLoadoutParts(AC4Loadout lo)
        {
            if (lo == null) return;
            void AddKey(string cat, int id) { if (id > 0) Current.unlockedKeys.Add($"{cat}:{id}"); }
            AddKey("head", lo.headId);
            AddKey("core", lo.coreId);
            AddKey("arms", lo.armsId);
            AddKey("legs", lo.legsId);
            AddKey("fcs", lo.fcsId);
            AddKey("generator", lo.generatorId);
            AddKey("booster", lo.boosterId);
            AddKey("backbooster", lo.backBoosterId);
            AddKey("sidebooster", lo.sideBoosterId);
            AddKey("overedbooster", lo.overedBoosterId);
            AddKey("arm_unit", lo.armUnitRId);
            AddKey("arm_unit", lo.armUnitLId);
            AddKey("back_unit", lo.backUnitRId);
            AddKey("back_unit", lo.backUnitLId);
            AddKey("shoulder", lo.shoulderId);
        }

        public static void Save()
        {
            _dirty = false;
            _dirtyTimer = 0f;
            if (string.IsNullOrEmpty(_savePath)) return;
            try
            {
                File.WriteAllText(_savePath, JsonConvert.SerializeObject(Current, Formatting.Indented));
            }
            catch (Exception ex)
            {
                AC4Plugin.Log.LogWarning($"Save failed: {ex.Message}");
            }
        }

        public static bool IsOwned(string cat, int id)
        {
            if (id <= 0) return true;
            if (Current.unlockAllParts) return true;
            return Current.unlockedKeys.Contains($"{cat}:{id}");
        }

        public static bool TryBuyOrEquip(AC4PartDef part, out string msg)
        {
            if (part == null) { msg = "Invalid part."; return false; }
            if (!IsOwned(part.category, part.id))
            {
                int price = Mathf.Max(0, part.price);
                if (Current.credits < price)
                {
                    msg = $"Insufficient COAM ({Current.credits:N0} / {price:N0})";
                    AC4Session.SetToast(msg, 2.8f);
                    return false;
                }
                Current.credits -= price;
                Current.unlockedKeys.Add($"{part.category}:{part.id}");
                msg = $"Purchased {part.name} (-{price:N0} COAM)";
                AC4Session.SetToast(msg, 2.4f);
            }
            else
            {
                msg = $"Equipped {part.name}";
            }
            Save();
            return true;
        }

        public static int ComputePresetMissingCost(AC4PresetDef pr)
        {
            if (pr == null || Current.unlockAllParts) return 0;
            var lo = AC4Catalog.LoadoutFromPreset(pr);
            int total = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Check(string cat, int id)
            {
                if (id <= 0 || IsOwned(cat, id)) return;
                string k = $"{cat}:{id}";
                if (!seen.Add(k)) return;
                var p = AC4Catalog.GetPart(cat, id);
                if (p != null) total += Mathf.Max(0, p.price);
            }
            Check("head", lo.headId); Check("core", lo.coreId); Check("arms", lo.armsId); Check("legs", lo.legsId);
            Check("fcs", lo.fcsId); Check("generator", lo.generatorId); Check("booster", lo.boosterId);
            Check("backbooster", lo.backBoosterId); Check("sidebooster", lo.sideBoosterId); Check("overedbooster", lo.overedBoosterId);
            Check("arm_unit", lo.armUnitRId); Check("arm_unit", lo.armUnitLId);
            Check("back_unit", lo.backUnitRId); Check("back_unit", lo.backUnitLId);
            Check("shoulder", lo.shoulderId);
            return total;
        }

        public static AC4Loadout CloneLoadout(AC4Loadout src)
        {
            if (src == null) return new AC4Loadout();
            try
            {
                var copy = JsonConvert.DeserializeObject<AC4Loadout>(JsonConvert.SerializeObject(src));
                if (copy != null)
                {
                    if (copy.stabilizers == null) copy.stabilizers = new Dictionary<string, int>();
                    if (copy.frsTuning == null || copy.frsTuning.Length != 32) copy.frsTuning = new int[32];
                    if (copy.colors == null) copy.colors = new AC4ColorConfig();
                    return copy;
                }
            }
            catch { }
            return new AC4Loadout();
        }

        public static bool TryBuyAndEquipPreset(AC4PresetDef pr)
        {
            if (pr == null) return false;
            int cost = ComputePresetMissingCost(pr);
            if (cost > 0 && Current.credits < cost)
            {
                AC4Session.SetToast($"Need {cost:N0} COAM for {pr.name} (have {Current.credits:N0})", 3.0f);
                return false;
            }
            if (cost > 0) Current.credits -= cost;
            var lo = AC4Catalog.LoadoutFromPreset(pr);
            UnlockLoadoutParts(lo);
            Current.activeLoadout = lo;
            Save();
            if (cost > 0) AC4Session.SetToast($"Purchased {pr.name} (-{cost:N0} COAM)", 2.6f);
            return true;
        }
    }
}
