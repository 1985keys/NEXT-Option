using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;

namespace ArmoredCore4NO
{
    public class AC4RegProfile
    {
        public AC4Regulation id;
        public string label;
        public string summary;
        public float apMult = 1f;
        public float enOutputMult = 1f;
        public float enCapMult = 1f;
        public float enRegenMult = 1f;
        public float qbThrustMult = 1f;
        public float qbEnCostMult = 1f;
        public float obSpeedMult = 1f;
        public float moveSpeedMult = 1f;
        public float turnSpeedMult = 1f;
        public float reloadMult = 1f;
        public float paMult = 1f;
        public float bladeMult = 1f;
        public float killRecoveryMult = 1f;
    }

    public static class AC4RegulationDB
    {
        public static readonly AC4RegProfile[] All =
        {
            new AC4RegProfile
            {
                id = AC4Regulation.Reg100, label = "REG 1.00", summary = "Launch balance — heavy EN drain, punchy AP",
                apMult = 1.08f, enOutputMult = 0.94f, enCapMult = 0.95f, enRegenMult = 0.90f,
                qbThrustMult = 0.96f, qbEnCostMult = 1.15f, obSpeedMult = 0.96f, moveSpeedMult = 0.95f,
                turnSpeedMult = 0.95f, reloadMult = 1.06f, paMult = 1.05f, bladeMult = 1.0f, killRecoveryMult = 1.0f
            },
            new AC4RegProfile
            {
                id = AC4Regulation.Reg115, label = "REG 1.15", summary = "Hyper-fast blistering QB meta, high drain",
                apMult = 0.96f, enOutputMult = 1.16f, enCapMult = 1.10f, enRegenMult = 1.24f,
                qbThrustMult = 1.22f, qbEnCostMult = 0.88f, obSpeedMult = 1.12f, moveSpeedMult = 1.14f,
                turnSpeedMult = 1.14f, reloadMult = 0.92f, paMult = 1.18f, bladeMult = 1.15f, killRecoveryMult = 1.1f
            },
            new AC4RegProfile
            {
                id = AC4Regulation.Reg120, label = "REG 1.20", summary = "Blade & speed tournament meta",
                apMult = 0.98f, enOutputMult = 1.10f, enCapMult = 1.06f, enRegenMult = 1.14f,
                qbThrustMult = 1.14f, qbEnCostMult = 0.92f, obSpeedMult = 1.06f, moveSpeedMult = 1.08f,
                turnSpeedMult = 1.10f, reloadMult = 0.96f, paMult = 1.05f, bladeMult = 1.38f, killRecoveryMult = 1.05f
            },
            new AC4RegProfile
            {
                id = AC4Regulation.Reg140, label = "REG 1.40", summary = "Classic balanced competitive tuning",
                apMult = 1.0f, enOutputMult = 1.0f, enCapMult = 1.0f, enRegenMult = 1.0f,
                qbThrustMult = 1.0f, qbEnCostMult = 1.0f, obSpeedMult = 1.0f, moveSpeedMult = 1.0f,
                turnSpeedMult = 1.0f, reloadMult = 1.0f, paMult = 1.0f, bladeMult = 1.0f, killRecoveryMult = 1.0f
            },
            new AC4RegProfile
            {
                id = AC4Regulation.ForAnswer, label = "FOR ANSWER", summary = "Infinite-flight anime speed & strong regen",
                apMult = 1.18f, enOutputMult = 1.32f, enCapMult = 1.30f, enRegenMult = 1.45f,
                qbThrustMult = 1.26f, qbEnCostMult = 0.65f, obSpeedMult = 1.18f, moveSpeedMult = 1.18f,
                turnSpeedMult = 1.20f, reloadMult = 0.86f, paMult = 1.25f, bladeMult = 1.28f, killRecoveryMult = 1.25f
            }
        };

        public static AC4RegProfile Get(AC4Regulation reg)
        {
            int idx = Mathf.Clamp((int)reg, 0, All.Length - 1);
            return All[idx];
        }

        public static AC4RegProfile Current => Get(AC4SaveData.Current?.regulation ?? AC4Regulation.Reg140);
    }

    public static class AC4FrsDB
    {
        public struct Slot
        {
            public int index;
            public string label;
            public int coamPerPoint;
        }

        public static readonly Slot[] Slots =
        {
            new Slot { index = 0,  label = "EN Output",       coamPerPoint = 3000 },
            new Slot { index = 1,  label = "EN Capacity",     coamPerPoint = 2500 },
            new Slot { index = 2,  label = "KP / PA Output",  coamPerPoint = 3000 },
            new Slot { index = 3,  label = "Load Capacity",   coamPerPoint = 2000 },
            new Slot { index = 16, label = "Main Boost",      coamPerPoint = 2500 },
            new Slot { index = 17, label = "Vertical Boost",  coamPerPoint = 2000 },
            new Slot { index = 18, label = "Side Boost",      coamPerPoint = 2000 },
            new Slot { index = 19, label = "Back Boost",      coamPerPoint = 2000 },
            new Slot { index = 20, label = "Main QB Thrust",  coamPerPoint = 3000 },
            new Slot { index = 21, label = "Side QB Thrust",  coamPerPoint = 3000 },
            new Slot { index = 22, label = "Back QB Thrust",  coamPerPoint = 2500 },
            new Slot { index = 23, label = "OB Thrust",       coamPerPoint = 3000 },
            new Slot { index = 24, label = "Rectification",   coamPerPoint = 2500 },
            new Slot { index = 26, label = "Turning Ability", coamPerPoint = 2500 },
            new Slot { index = 27, label = "Lock Speed",      coamPerPoint = 2500 },
            new Slot { index = 28, label = "Reload Handling", coamPerPoint = 2500 },
        };

        public static bool TrySetPoint(int slotIdx, int newValue, out string status)
        {
            status = "";
            var lo = AC4SaveData.Current?.activeLoadout;
            if (lo == null) return false;
            if (lo.frsTuning == null || lo.frsTuning.Length < 32)
                lo.frsTuning = new int[32];

            Slot meta = default;
            bool found = false;
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].index == slotIdx) { meta = Slots[i]; found = true; break; }
            }
            if (!found) return false;

            newValue = Mathf.Clamp(newValue, 0, 50);
            int cur = Mathf.Clamp(lo.frsTuning[slotIdx], 0, 50);
            int delta = newValue - cur;
            if (delta == 0) return false;

            if (delta > 0 && !AC4SaveData.Current.unlockAllParts)
            {
                long cost = (long)delta * meta.coamPerPoint;
                if (AC4SaveData.Current.credits < cost)
                {
                    status = $"Need {cost:N0} COAM";
                    AC4Session.SetToast(status, 2.0f);
                    return false;
                }
                AC4SaveData.Current.credits -= cost;
            }
            else if (delta < 0 && !AC4SaveData.Current.unlockAllParts)
            {
                AC4SaveData.Current.credits += (long)(-delta) * meta.coamPerPoint;
            }

            lo.frsTuning[slotIdx] = newValue;
            AC4SaveData.MarkDirty();
            status = $"{meta.label}: {newValue}/50";
            return true;
        }
    }

    public static class AC4ShareCode
    {
        private const string Prefix = "AC4NO:";

        public static string Export(AC4Loadout lo)
        {
            if (lo == null) return "";
            try
            {
                string json = JsonConvert.SerializeObject(lo, Formatting.None);
                return Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
            }
            catch { return ""; }
        }

        public static bool TryImport(string code, out AC4Loadout loadout, out string error)
        {
            loadout = null;
            error = "";
            if (string.IsNullOrWhiteSpace(code)) { error = "Empty share code."; return false; }
            code = code.Trim();
            if (code.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                code = code.Substring(Prefix.Length);
            try
            {
                byte[] raw = Convert.FromBase64String(code);
                string json = Encoding.UTF8.GetString(raw);
                var parsed = JsonConvert.DeserializeObject<AC4Loadout>(json);
                if (parsed == null || parsed.headId <= 0 || parsed.coreId <= 0)
                {
                    error = "Invalid NEXT loadout payload.";
                    return false;
                }
                if (parsed.frsTuning == null || parsed.frsTuning.Length < 32) parsed.frsTuning = new int[32];
                if (parsed.stabilizers == null) parsed.stabilizers = new Dictionary<string, int>();
                if (parsed.colors == null) parsed.colors = new AC4ColorConfig();
                loadout = parsed;
                return true;
            }
            catch (Exception ex)
            {
                error = $"Import failed: {ex.Message}";
                return false;
            }
        }
    }

    public static class AC4EmblemManager
    {
        private static bool _scanned;
        private static readonly List<string> _names = new List<string>();
        private static readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public static string EmblemsDir => Path.Combine(AC4Plugin.AssetsDir ?? "", "emblems");

        public static IReadOnlyList<string> AvailableNames
        {
            get
            {
                EnsureScanned();
                return _names;
            }
        }

        public static void EnsureScanned(bool force = false)
        {
            if (_scanned && !force) return;
            _scanned = true;
            _names.Clear();
            string dir = EmblemsDir;
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir, "*.png"))
            {
                _names.Add(Path.GetFileNameWithoutExtension(f));
            }
            _names.Sort(StringComparer.OrdinalIgnoreCase);
        }

        public static Texture2D GetTexture(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_cache.TryGetValue(name, out var cached) && cached != null) return cached;
            string p = Path.Combine(EmblemsDir, name + ".png");
            if (!File.Exists(p)) return null;
            try
            {
                byte[] bytes = File.ReadAllBytes(p);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (tex.LoadImage(bytes))
                {
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Bilinear;
                    _cache[name] = tex;
                    return tex;
                }
                UnityEngine.Object.Destroy(tex);
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Projects the chosen emblem/decal onto core chest and shoulder plates using clean quad meshes (no primitives).
        /// </summary>
        public static void ApplyToAssembly(AC4AssemblyHandles h, string emblemName)
        {
            if (h?.root == null) return;
            var old = h.root.GetComponentsInChildren<Transform>(true);
            for (int i = old.Length - 1; i >= 0; i--)
            {
                if (old[i] != null && old[i].name.StartsWith("AC4_EmblemQuad_", StringComparison.Ordinal))
                    UnityEngine.Object.Destroy(old[i].gameObject);
            }
            if (string.IsNullOrEmpty(emblemName)) return;
            Texture2D tex = GetTexture(emblemName);
            if (tex == null) return;

            Transform coreT = (h.parts.TryGetValue("core", out var coreInst) && coreInst?.rootTransform != null)
                ? coreInst.rootTransform : h.root.transform;
            AttachQuad(coreT, "AC4_EmblemQuad_Core", new Vector3(0f, 0.95f, 1.38f), Quaternion.Euler(0f, 180f, 0f), 1.15f, tex);
            if (h.parts.TryGetValue("arms", out var armInst) && armInst?.rootTransform != null)
            {
                AttachQuad(armInst.rootTransform, "AC4_EmblemQuad_ShR", new Vector3(1.85f, 0.72f, 0.05f), Quaternion.Euler(0f, -90f, 0f), 0.78f, tex);
                AttachQuad(armInst.rootTransform, "AC4_EmblemQuad_ShL", new Vector3(-1.85f, 0.72f, 0.05f), Quaternion.Euler(0f, 90f, 0f), 0.78f, tex);
            }
        }

        private static void AttachQuad(Transform parent, string name, Vector3 localPos, Quaternion localRot, float size, Texture2D tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();

            float hs = size * 0.5f;
            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.vertices = new[]
            {
                new Vector3(-hs, -hs, 0f),
                new Vector3( hs, -hs, 0f),
                new Vector3( hs,  hs, 0f),
                new Vector3(-hs,  hs, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mf.sharedMesh = mesh;

            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? AC4Colorizer.GetMeshShader();
            var mat = new Material(sh);
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3050;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
