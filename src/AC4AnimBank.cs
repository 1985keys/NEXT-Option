using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    public struct AC4BonePose
    {
        public Vector3 pos;
        public Quaternion rot;
    }

    public class AC4AnimTrack
    {
        public string boneName;
        public int parentIdx;
        public Vector3 restPos;
        public Quaternion restRot;
        public bool hasAnim;
        public AC4BonePose[] samples; // length = frameCount + 1, or 1 if constant pose
    }

    public class AC4AnimClip
    {
        public string key;     // e.g. "ac_2:2" or "bl0020:a001"
        public int clipId;
        public int frameCount;
        public float fps;
        public float Duration => Mathf.Max(0.03f, frameCount / Mathf.Max(1f, fps));
        public List<AC4AnimTrack> tracks = new List<AC4AnimTrack>();
        public Dictionary<string, AC4AnimTrack> byBone = new Dictionary<string, AC4AnimTrack>(StringComparer.OrdinalIgnoreCase);

        public void EvaluateBone(string boneName, float timeSec, bool loop, out Vector3 pos, out Quaternion rot)
        {
            if (!byBone.TryGetValue(boneName, out var tr) || tr.samples == null || tr.samples.Length == 0)
            {
                pos = Vector3.zero;
                rot = Quaternion.identity;
                return;
            }
            if (tr.samples.Length == 1 || frameCount <= 0)
            {
                pos = tr.samples[0].pos;
                rot = tr.samples[0].rot;
                return;
            }

            float f = timeSec * fps;
            if (loop)
            {
                f = Mathf.Repeat(f, frameCount);
            }
            else
            {
                f = Mathf.Clamp(f, 0f, frameCount);
            }
            int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, tr.samples.Length - 1);
            int i1 = loop ? (i0 + 1) % tr.samples.Length : Mathf.Min(i0 + 1, tr.samples.Length - 1);
            float t = f - i0;
            pos = Vector3.Lerp(tr.samples[i0].pos, tr.samples[i1].pos, t);
            rot = Quaternion.Slerp(tr.samples[i0].rot, tr.samples[i1].rot, t);
        }
    }

    public static class AC4AnimBank
    {
        public static Dictionary<string, AC4AnimClip> MotionClips { get; private set; }
            = new Dictionary<string, AC4AnimClip>(StringComparer.OrdinalIgnoreCase);
        public static Dictionary<string, AC4AnimClip> PartClips { get; private set; }
            = new Dictionary<string, AC4AnimClip>(StringComparer.OrdinalIgnoreCase);
        public static Dictionary<string, AC4AnimClip> GruntClips { get; private set; }
            = new Dictionary<string, AC4AnimClip>(StringComparer.OrdinalIgnoreCase);
        public static Dictionary<string, AC4AnimClip> AFClips { get; private set; }
            = new Dictionary<string, AC4AnimClip>(StringComparer.OrdinalIgnoreCase);

        // Also index part clips by meshId for fast open/close lookup
        public static Dictionary<string, Dictionary<int, AC4AnimClip>> PartClipsBySlot { get; private set; }
            = new Dictionary<string, Dictionary<int, AC4AnimClip>>(StringComparer.OrdinalIgnoreCase);
        public static Dictionary<string, List<AC4AnimClip>> AFClipsByModel { get; private set; }
            = new Dictionary<string, List<AC4AnimClip>>(StringComparer.OrdinalIgnoreCase);

        public static void LoadAll(string assetsDir)
        {
            MotionClips = AC4BinaryLoader.LoadAnimBank(System.IO.Path.Combine(assetsDir, "ac4_motions.bin"), "AC4A");
            PartClips = AC4BinaryLoader.LoadAnimBank(System.IO.Path.Combine(assetsDir, "part_anims.bin"), "AC4P");
            GruntClips = AC4BinaryLoader.LoadAnimBank(System.IO.Path.Combine(assetsDir, "grunt_anims.bin"), "AC4G");
            AFClips = AC4BinaryLoader.LoadAnimBank(System.IO.Path.Combine(assetsDir, "af_anims.bin"), "AC4F");

            PartClipsBySlot.Clear();
            foreach (var kv in PartClips)
            {
                int sep = kv.Key.IndexOf(':');
                if (sep <= 0) continue;
                string mid = kv.Key.Substring(0, sep);
                if (!PartClipsBySlot.TryGetValue(mid, out var slotMap))
                    PartClipsBySlot[mid] = slotMap = new Dictionary<int, AC4AnimClip>();
                slotMap[kv.Value.clipId] = kv.Value;
            }

            AFClipsByModel.Clear();
            foreach (var kv in AFClips)
            {
                int sep = kv.Key.IndexOf(':');
                if (sep <= 0) continue;
                string mid = kv.Key.Substring(0, sep);
                if (!AFClipsByModel.TryGetValue(mid, out var lst))
                    AFClipsByModel[mid] = lst = new List<AC4AnimClip>();
                lst.Add(kv.Value);
            }
            AC4Plugin.Log.LogInfo($"AC4 AnimBank loaded: {MotionClips.Count} full-body motions, {PartClips.Count} part open/close clips ({PartClipsBySlot.Count} animated parts), {GruntClips.Count} grunt clips, {AFClips.Count} AF clips.");
        }

        public static AC4AnimClip GetAFClip(string meshId, int clipId)
        {
            if (string.IsNullOrEmpty(meshId)) return null;
            if (AFClips.TryGetValue($"{meshId}:{clipId}", out var c)) return c;
            if (AFClips.TryGetValue($"{meshId}:0", out var idle)) return idle;
            if (AFClipsByModel.TryGetValue(meshId, out var lst) && lst.Count > 0) return lst[0];
            return null;
        }

        public static AC4AnimClip GetAFClipByOrdinal(string meshId, int ordinal)
        {
            if (string.IsNullOrEmpty(meshId) || !AFClipsByModel.TryGetValue(meshId, out var lst) || lst.Count == 0)
                return null;
            return lst[Mathf.Clamp(ordinal, 0, lst.Count - 1)];
        }

        public static AC4AnimClip GetGruntClip(string meshId, int clipId)
        {
            if (string.IsNullOrEmpty(meshId)) return null;
            if (GruntClips.TryGetValue($"{meshId}:{clipId}", out var c)) return c;
            if (GruntClips.TryGetValue($"{meshId}:0", out var idle)) return idle;
            return null;
        }

        public static AC4AnimClip GetMotionClip(string motionBank, int ap2Id)
        {
            string key = $"{motionBank}:{ap2Id}";
            if (MotionClips.TryGetValue(key, out var c)) return c;
            // For non-standard legs (Quad / RevJoint / Tank), map missing clips within the SAME bank before crossing to ac_2!
            if ((ap2Id == 1 || ap2Id == 3 || ap2Id == 5 || ap2Id == 7 || ap2Id == 9 || ap2Id == 11 || ap2Id == 13 || ap2Id == 15)
                && MotionClips.TryGetValue($"{motionBank}:{ap2Id + 1}", out var walkSame))
                return walkSame;
            if (ap2Id >= 131 && ap2Id <= 134 && MotionClips.TryGetValue($"{motionBank}:56", out var m56)) return m56;
            if ((ap2Id == 17 || ap2Id == 18 || ap2Id == 39 || ap2Id == 44) && MotionClips.TryGetValue($"{motionBank}:55", out var m55)) return m55;
            if ((ap2Id == 62 || ap2Id == 64 || ap2Id == 65) && MotionClips.TryGetValue($"{motionBank}:63", out var m63)) return m63;
            if (MotionClips.TryGetValue($"ac_2:{ap2Id}", out var fb)) return fb;
            MotionClips.TryGetValue($"{motionBank}:0", out var idle);
            return idle;
        }

        public static AC4AnimClip GetPartClip(string meshId, string clipSuffixOrNull, int slotFallback)
        {
            if (string.IsNullOrEmpty(meshId)) return null;
            if (!string.IsNullOrEmpty(clipSuffixOrNull) && PartClips.TryGetValue($"{meshId}:{clipSuffixOrNull}", out var c))
                return c;
            if (slotFallback >= 0 && PartClipsBySlot.TryGetValue(meshId, out var slots) && slots.TryGetValue(slotFallback, out var cs))
                return cs;
            return null;
        }
    }
}
