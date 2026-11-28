using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace ArmoredCore4NO
{
    [Serializable]
    public class AC4SaveState
    {
        public long credits = 10000000;
        public bool unlockAllParts = true;
        public HashSet<string> unlockedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public AC4Loadout activeLoadout = new AC4Loadout();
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
                if (Current.credits < part.price)
                {
                    msg = $"Insufficient COAM ({Current.credits:N0} / {part.price:N0}).";
                    return false;
                }
                Current.credits -= part.price;
                Current.unlockedKeys.Add($"{part.category}:{part.id}");
            }
            msg = $"Equipped {part.name}";
            Save();
            return true;
        }
    }
}
