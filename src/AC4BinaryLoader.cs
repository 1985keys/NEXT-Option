using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace ArmoredCore4NO
{
    public class AC4ParsedSubmesh
    {
        public int boneIdx;
        public string matName;
        public string texPrefix;
        public bool alphaBlend;
        public Vector3[] verts;
        public Vector3[] norms;
        public Vector2[] uvs;
        public int[] tris;
    }

    public class AC4ParsedMesh
    {
        public string id;
        public List<AC4BoneDef> bones = new List<AC4BoneDef>();
        public List<AC4ParsedSubmesh> submeshes = new List<AC4ParsedSubmesh>();
        public List<AC4DummyDef> dummies = new List<AC4DummyDef>();
    }

    public static class AC4BinaryLoader
    {
        private static string _assetsDir;
        private static readonly Dictionary<string, AC4ModelData> _meshCache = new Dictionary<string, AC4ModelData>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, AC4ParsedMesh> _parsedMeshCache = new ConcurrentDictionary<string, AC4ParsedMesh>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, byte[]> _pngBytesCache = new ConcurrentDictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, bool> _texExistsCache = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public static void Init(string assetsDir)
        {
            _assetsDir = assetsDir;
            _meshCache.Clear();
            _parsedMeshCache.Clear();
            _texCache.Clear();
            _pngBytesCache.Clear();
            _texExistsCache.Clear();
        }

        public static bool HasCachedMesh(string meshId)
            => !string.IsNullOrEmpty(meshId) && _meshCache.ContainsKey(meshId);

        public static bool HasTextureFile(string fileNameWithoutExt, string suffix)
        {
            if (string.IsNullOrEmpty(fileNameWithoutExt)) return false;
            string key = $"{fileNameWithoutExt}{suffix}";
            if (_texExistsCache.TryGetValue(key, out bool ex)) return ex;
            string path = Path.Combine(_assetsDir, "textures", key + ".png");
            ex = File.Exists(path);
            _texExistsCache[key] = ex;
            return ex;
        }

        public static Task PreloadMeshBytesAsync(IEnumerable<string> meshIds)
        {
            var list = new List<string>();
            if (meshIds != null)
            {
                foreach (var id in meshIds)
                {
                    if (!string.IsNullOrEmpty(id) && !_meshCache.ContainsKey(id) && !_parsedMeshCache.ContainsKey(id) && !list.Contains(id))
                        list.Add(id);
                }
            }
            if (list.Count == 0) return Task.CompletedTask;

            return Task.Run(() =>
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var parsed = ParseMeshFile(list[i]);
                    if (parsed == null) continue;
                    for (int s = 0; s < parsed.submeshes.Count; s++)
                    {
                        string tp = parsed.submeshes[s].texPrefix;
                        if (string.IsNullOrEmpty(tp)) continue;
                        PreloadPngBytesSync(tp, "_diff");
                        PreloadPngBytesSync(tp, "_mask");
                        PreloadPngBytesSync(tp, "_n");
                    }
                }
            });
        }

        private static byte[] PreloadPngBytesSync(string fileNameWithoutExt, string suffix)
        {
            string key = $"{fileNameWithoutExt}{suffix}";
            if (_pngBytesCache.TryGetValue(key, out var cached)) return cached;
            string path = Path.Combine(_assetsDir, "textures", key + ".png");
            if (!File.Exists(path))
            {
                _texExistsCache[key] = false;
                return null;
            }
            _texExistsCache[key] = true;
            byte[] bytes = File.ReadAllBytes(path);
            _pngBytesCache[key] = bytes;
            return bytes;
        }

        public static AC4ParsedMesh ParseMeshFile(string meshId)
        {
            if (string.IsNullOrEmpty(meshId)) return null;
            if (_parsedMeshCache.TryGetValue(meshId, out var cached)) return cached;

            string path = Path.Combine(_assetsDir, "meshes", meshId + ".acmesh");
            if (!File.Exists(path))
                return null;

            using var br = new BinaryReader(File.OpenRead(path), Encoding.UTF8);
            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != "AC4M") return null;
            int ver = br.ReadInt32();
            int boneCnt = br.ReadInt32();

            var pm = new AC4ParsedMesh { id = meshId };
            for (int i = 0; i < boneCnt; i++)
            {
                string bn = ReadStr(br);
                int par = br.ReadInt32();
                Vector3 rp = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                Quaternion rr = ver >= 3
                    ? new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle())
                    : Quaternion.identity;
                pm.bones.Add(new AC4BoneDef { name = bn, parentIdx = par, restPos = rp, restRot = rr });
            }

            int subCnt = br.ReadInt32();
            for (int i = 0; i < subCnt; i++)
            {
                int boneIdx = br.ReadInt32();
                string matName = ReadStr(br);
                string texPrefix = ReadStr(br);
                bool ablend = br.ReadByte() != 0;
                int vCnt = br.ReadInt32();
                int tCnt = br.ReadInt32();

                var verts = new Vector3[vCnt];
                var norms = new Vector3[vCnt];
                var uvs = new Vector2[vCnt];
                for (int v = 0; v < vCnt; v++)
                {
                    verts[v] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    norms[v] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    uvs[v] = new Vector2(br.ReadSingle(), br.ReadSingle());
                }
                var tris = new int[tCnt];
                for (int t = 0; t < tCnt; t++)
                    tris[t] = br.ReadInt32();

                pm.submeshes.Add(new AC4ParsedSubmesh
                {
                    boneIdx = boneIdx,
                    matName = matName,
                    texPrefix = texPrefix,
                    alphaBlend = ablend,
                    verts = verts,
                    norms = norms,
                    uvs = uvs,
                    tris = tris
                });
            }

            int dumCnt = br.ReadInt32();
            for (int i = 0; i < dumCnt; i++)
            {
                int refId = br.ReadInt32();
                int subId = br.ReadInt32();
                int parB = br.ReadInt32();
                Vector3 pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                Vector3 dir = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                pm.dummies.Add(new AC4DummyDef { refId = refId, subId = subId, parentBone = parB, localPos = pos, localDir = dir });
            }

            _parsedMeshCache[meshId] = pm;
            return pm;
        }

        public static AC4ModelData LoadMesh(string meshId)
        {
            if (string.IsNullOrEmpty(meshId)) return null;
            if (_meshCache.TryGetValue(meshId, out var cached)) return cached;

            var pm = ParseMeshFile(meshId);
            if (pm == null) return null;

            var mdl = new AC4ModelData { id = pm.id };
            mdl.bones.AddRange(pm.bones);
            mdl.dummies.AddRange(pm.dummies);

            for (int i = 0; i < pm.submeshes.Count; i++)
            {
                var psm = pm.submeshes[i];
                var m = new Mesh { name = $"{meshId}_{i}_{psm.matName}" };
                if (psm.verts.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.vertices = psm.verts;
                m.normals = psm.norms;
                m.uv = psm.uvs;
                m.triangles = psm.tris;
                m.RecalculateTangents();
                m.RecalculateBounds();

                mdl.submeshes.Add(new AC4MeshSub
                {
                    boneIdx = psm.boneIdx,
                    matName = psm.matName,
                    texPrefix = psm.texPrefix,
                    alphaBlend = psm.alphaBlend,
                    mesh = m
                });
            }

            _parsedMeshCache.TryRemove(meshId, out _);
            _meshCache[meshId] = mdl;
            return mdl;
        }

        public static Texture2D LoadTexture(string fileNameWithoutExt, string suffix, bool linear = false, bool mipChain = true)
        {
            if (string.IsNullOrEmpty(fileNameWithoutExt)) return null;
            if (string.Equals(suffix, "_mask", StringComparison.OrdinalIgnoreCase))
                mipChain = false;

            string key = $"{fileNameWithoutExt}{suffix}_{(linear ? "L" : "S")}_{(mipChain ? "M" : "N")}";
            if (_texCache.TryGetValue(key, out var cached) && cached != null) return cached;

            byte[] bytes = PreloadPngBytesSync(fileNameWithoutExt, suffix);
            if (bytes == null) return null;

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain, linear);
            if (!tex.LoadImage(bytes, false))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.name = key;
            _texCache[key] = tex;
            _pngBytesCache.TryRemove($"{fileNameWithoutExt}{suffix}", out _);
            return tex;
        }

        public static Dictionary<string, AC4AnimClip> LoadAnimBank(string binPath, string expectedMagic)
        {
            var result = new Dictionary<string, AC4AnimClip>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(binPath)) return result;

            using var br = new BinaryReader(File.OpenRead(binPath), Encoding.UTF8);
            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != expectedMagic)
            {
                AC4Plugin.Log.LogError($"AnimBank magic mismatch {magic} != {expectedMagic}");
                return result;
            }
            int ver = br.ReadInt32();
            int clipCnt = br.ReadInt32();

            for (int ci = 0; ci < clipCnt; ci++)
            {
                string ename = ReadStr(br);
                int clipId = br.ReadInt32();
                int nf = br.ReadInt32();
                float fps = br.ReadSingle();
                int bCnt = br.ReadInt32();

                var clip = new AC4AnimClip { key = ename, clipId = clipId, frameCount = nf, fps = fps };
                for (int bi = 0; bi < bCnt; bi++)
                {
                    string bn = ReadStr(br);
                    int par = br.ReadInt32();
                    Vector3 rp = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    Quaternion rq = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    bool hasAnim = br.ReadByte() != 0;
                    int smpCnt = br.ReadInt32();

                    var tr = new AC4AnimTrack { boneName = bn, parentIdx = par, restPos = rp, restRot = rq, hasAnim = hasAnim };
                    tr.samples = new AC4BonePose[smpCnt];
                    for (int si = 0; si < smpCnt; si++)
                    {
                        tr.samples[si].pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        tr.samples[si].rot = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    }
                    clip.tracks.Add(tr);
                    clip.byBone[bn] = tr;
                }
                result[ename] = clip;
            }
            return result;
        }

        private static string ReadStr(BinaryReader br)
        {
            ushort len = br.ReadUInt16();
            if (len == 0) return "";
            return Encoding.UTF8.GetString(br.ReadBytes(len));
        }
    }
}
