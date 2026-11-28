using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4SfxBank
    {
        private static string _sfxDir;
        private static readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        public static void Init(string assetsDir)
        {
            _sfxDir = Path.Combine(assetsDir, "sfx");
            _clipCache.Clear();
        }

        public static AudioClip GetCueClip(string bank, int cueId)
        {
            if (cueId < 0) return null;
            if (AC4Catalog.SfxCues.TryGetValue(bank, out var cues) && cues.TryGetValue(cueId.ToString(), out string wavFile))
                return LoadWav(wavFile);
            return null;
        }

        public static AudioClip GetWaveClip(string bank, int trackIdx)
        {
            return LoadWav($"{bank}_{trackIdx:000}.wav");
        }

        public static AudioClip LoadWav(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || string.IsNullOrEmpty(_sfxDir)) return null;
            if (_clipCache.TryGetValue(fileName, out var cached)) return cached;

            string path = Path.Combine(_sfxDir, fileName);
            if (!File.Exists(path)) return null;

            try
            {
                byte[] wav = File.ReadAllBytes(path);
                if (wav.Length < 44) return null;
                int sr = BitConverter.ToInt32(wav, 24);
                int dataOffset = 44;
                int dataLen = wav.Length - dataOffset;
                for (int p = 12; p + 8 < wav.Length;)
                {
                    string chunkId = System.Text.Encoding.ASCII.GetString(wav, p, 4);
                    int chunkSz = BitConverter.ToInt32(wav, p + 4);
                    if (chunkId == "data")
                    {
                        dataOffset = p + 8;
                        dataLen = Mathf.Min(chunkSz, wav.Length - dataOffset);
                        break;
                    }
                    p += 8 + chunkSz + (chunkSz & 1);
                }
                int sampleCount = dataLen / 2;
                if (sampleCount <= 0) return null;
                float[] pcm = new float[sampleCount];
                for (int i = 0; i < sampleCount; i++)
                {
                    short s = BitConverter.ToInt16(wav, dataOffset + i * 2);
                    pcm[i] = s / 32768f;
                }
                var clip = AudioClip.Create(fileName, sampleCount, 1, Mathf.Max(8000, sr), false);
                clip.SetData(pcm, 0);
                _clipCache[fileName] = clip;
                return clip;
            }
            catch (Exception ex)
            {
                AC4Plugin.Log.LogWarning($"WAV load failed ({fileName}): {ex.Message}");
                return null;
            }
        }

        public static void PlayCue(string bank, int cueId, Vector3 worldPos, float volume = 0.8f, float pitch = 1.0f, float minDist = 35f, float maxDist = 900f)
        {
            var clip = GetCueClip(bank, cueId) ?? GetWaveClip(bank, Mathf.Max(1, cueId % 12 + 1));
            if (clip == null) return;

            var go = new GameObject($"AC4Sfx_{bank}_{cueId}");
            go.transform.position = worldPos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume * 0.85f;
            src.pitch = Mathf.Clamp(pitch, 0.5f, 1.8f);
            src.spatialBlend = 1.0f;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.Play();
            UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.4f, src.pitch) + 0.1f);
        }

        public static void Play2D(string bank, int cueId, float volume = 0.5f)
        {
            var clip = GetCueClip(bank, cueId) ?? GetWaveClip(bank, Mathf.Max(1, cueId));
            if (clip == null) return;
            var go = new GameObject($"AC4Sfx2D_{bank}_{cueId}");
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 0f;
            src.Play();
            UnityEngine.Object.Destroy(go, clip.length + 0.1f);
        }
    }
}
