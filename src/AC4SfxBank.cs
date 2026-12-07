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
        private static readonly Dictionary<string, AudioClip> _loopClipCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        public static void Init(string assetsDir)
        {
            _sfxDir = Path.Combine(assetsDir, "sfx");
            _clipCache.Clear();
            _loopClipCache.Clear();
        }

        public static string ResolveCueWavFile(string bank, int cueId)
        {
            if (cueId >= 0 && AC4Catalog.SfxCues.TryGetValue(bank, out var cues) && cues.TryGetValue(cueId.ToString(), out string wavFile))
                return wavFile;
            return $"{bank}_{Mathf.Max(1, cueId):000}.wav";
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

        public static void PlayCue(string bank, int cueId, Vector3 worldPos, float volume = 0.8f, float pitch = 1.0f, float minDist = 35f, float maxDist = 900f, float dopplerLevel = 0f, bool is2D = false)
        {
            var clip = GetCueClip(bank, cueId) ?? GetWaveClip(bank, Mathf.Max(1, cueId % 12 + 1));
            if (clip == null) return;

            var go = new GameObject($"AC4Sfx_{bank}_{cueId}");
            go.transform.position = worldPos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume * 0.85f;
            src.pitch = Mathf.Clamp(pitch, 0.72f, 1.35f);
            src.spatialBlend = is2D ? 0f : 1.0f;
            src.dopplerLevel = is2D ? 0f : Mathf.Clamp(dopplerLevel, 0f, 0.35f);
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.Play();
            UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.4f, src.pitch) + 0.1f);
        }

        public static AudioClip GetLoopCueClip(string bank, int cueId)
        {
            string wavFile = ResolveCueWavFile(bank, cueId);
            if (!string.IsNullOrEmpty(wavFile) && _loopClipCache.TryGetValue(wavFile, out var cachedLoop) && cachedLoop != null)
                return cachedLoop;

            var baseClip = GetCueClip(bank, cueId) ?? GetWaveClip(bank, Mathf.Max(1, cueId % 12 + 1));
            if (baseClip == null) return null;

            string key = string.IsNullOrEmpty(baseClip.name) ? wavFile : baseClip.name;
            if (_loopClipCache.TryGetValue(key, out var cachedByName) && cachedByName != null)
                return cachedByName;

            AudioClip loopClip = BuildSeamlessLoopClip(baseClip);
            _loopClipCache[key] = loopClip;
            if (!string.IsNullOrEmpty(wavFile))
                _loopClipCache[wavFile] = loopClip;
            return loopClip;
        }

        private static AudioClip BuildSeamlessLoopClip(AudioClip src)
        {
            int n = src.samples;
            if (n < 256 || src.channels != 1) return src;

            float[] data = new float[n];
            if (!src.GetData(data, 0)) return src;

            int q = Mathf.Max(1, n / 5);
            float midRms = ComputeRms(data, q * 2, q);
            float endRms = ComputeRms(data, n - q, q);

            // Already a sustained loopable waveform (e.g. se_booster_012, se_booster_009, se_ac_003, se_ac_212, se_fe_007)
            if (midRms > 0.02f && endRms >= midRms * 0.42f)
                return src;

            // Burst/decay clip (e.g. gatling/MG/charge SFX): extract steady active body with brief edge crossfade
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Abs(data[i]);
                if (a > peak) peak = a;
            }
            if (peak < 0.01f) return src;

            int start = 0;
            while (start < n - 1 && Mathf.Abs(data[start]) < peak * 0.14f) start++;
            int end = n - 1;
            while (end > start + 256 && Mathf.Abs(data[end]) < peak * 0.22f) end--;

            int minSamples = Mathf.Max(256, Mathf.RoundToInt(src.frequency * 0.075f));
            int maxSamples = Mathf.RoundToInt(src.frequency * 0.45f);
            int len = end - start + 1;
            if (len < minSamples)
                len = Mathf.Min(n - start, minSamples);
            if (len > maxSamples)
                len = maxSamples;
            if (len < 256) return src;

            float[] loopData = new float[len];
            Array.Copy(data, start, loopData, 0, len);

            int xf = Mathf.Min(len / 8, Mathf.Max(32, Mathf.RoundToInt(src.frequency * 0.008f)));
            for (int i = 0; i < xf; i++)
            {
                float t = (float)i / xf;
                int tailIdx = len - xf + i;
                float blended = loopData[i] * t + loopData[tailIdx] * (1f - t);
                loopData[tailIdx] = blended;
            }

            var clip = AudioClip.Create($"{src.name}_loop", len, 1, src.frequency, false);
            clip.SetData(loopData, 0);
            return clip;
        }

        private static float ComputeRms(float[] buf, int offset, int count)
        {
            if (count <= 0) return 0f;
            int end = Mathf.Min(buf.Length, offset + count);
            double sum = 0.0;
            int cnt = 0;
            for (int i = Mathf.Max(0, offset); i < end; i++)
            {
                double v = buf[i];
                sum += v * v;
                cnt++;
            }
            return cnt > 0 ? Mathf.Sqrt((float)(sum / cnt)) : 0f;
        }

        public static void SetLoop(
            GameObject owner,
            string channelKey,
            string bank,
            int cueId,
            bool active,
            float targetVolume = 0.7f,
            float pitch = 1.0f,
            float fadeSpeed = 8f,
            bool is2D = false,
            float minDist = 30f,
            float maxDist = 750f,
            float dopplerLevel = 0f)
        {
            if (owner == null) return;
            var host = owner.GetComponent<AC4LoopAudioHost>();
            if (host == null)
            {
                if (!active) return;
                host = owner.AddComponent<AC4LoopAudioHost>();
            }
            host.SetChannel(channelKey, bank, cueId, active, targetVolume, pitch, fadeSpeed, is2D, minDist, maxDist, dopplerLevel);
        }

        public static void StopAllLoops(GameObject owner)
        {
            if (owner == null) return;
            var host = owner.GetComponent<AC4LoopAudioHost>();
            host?.StopAll();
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
            src.dopplerLevel = 0f;
            src.Play();
            UnityEngine.Object.Destroy(go, clip.length + 0.1f);
        }
    }

    internal class AC4LoopAudioHost : MonoBehaviour
    {
        private class ChannelState
        {
            public AudioSource src;
            public string bank;
            public int cueId = int.MinValue;
            public bool active;
            public float targetVolume;
            public float pitch = 1f;
            public float fadeSpeed = 8f;
            public bool is2D;
            public float minDist = 30f;
            public float maxDist = 750f;
            public float curVolume;
            public float lastTouchTime;
        }

        private readonly Dictionary<string, ChannelState> _channels = new Dictionary<string, ChannelState>(StringComparer.OrdinalIgnoreCase);

        public void SetChannel(
            string key,
            string bank,
            int cueId,
            bool active,
            float targetVolume,
            float pitch,
            float fadeSpeed,
            bool is2D,
            float minDist,
            float maxDist,
            float dopplerLevel = 0f)
        {
            if (!_channels.TryGetValue(key, out var ch))
            {
                if (!active) return;
                var childGo = new GameObject($"AC4Loop_{key}");
                childGo.transform.SetParent(transform, false);
                var src = childGo.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = true;
                src.dopplerLevel = 0f;
                src.rolloffMode = AudioRolloffMode.Linear;
                ch = new ChannelState { src = src };
                _channels[key] = ch;
            }

            if (ch.src == null) return;

            if (ch.bank != bank || ch.cueId != cueId || ch.src.clip == null)
            {
                ch.bank = bank;
                ch.cueId = cueId;
                ch.src.clip = AC4SfxBank.GetLoopCueClip(bank, cueId);
            }

            ch.active = active;
            ch.is2D = is2D;
            ch.targetVolume = active ? (is2D ? targetVolume : targetVolume * 0.85f) : 0f;
            ch.pitch = Mathf.Clamp(pitch, 0.76f, 1.24f);
            ch.fadeSpeed = Mathf.Max(1f, fadeSpeed);
            ch.minDist = minDist;
            ch.maxDist = maxDist;
            ch.lastTouchTime = Time.unscaledTime;

            ch.src.spatialBlend = is2D ? 0f : 1f;
            ch.src.dopplerLevel = is2D ? 0f : Mathf.Clamp(dopplerLevel, 0f, 0.25f);
            if (!is2D)
            {
                ch.src.minDistance = minDist;
                ch.src.maxDistance = maxDist;
            }
            ch.src.pitch = Mathf.MoveTowards(ch.src.pitch, ch.pitch, Time.unscaledDeltaTime * 4.5f);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool blocked = !gameObject.activeInHierarchy || Time.timeScale <= 0.001f || AC4GarageUI.IsOpen;
            float now = Time.unscaledTime;

            foreach (var ch in _channels.Values)
            {
                var src = ch.src;
                if (src == null || src.clip == null) continue;

                // Safety auto-mute if caller stopped updating this channel for >0.35s
                bool wantActive = ch.active && !blocked && (now - ch.lastTouchTime) < 0.35f;
                float wantVol = wantActive ? ch.targetVolume : 0f;
                ch.curVolume = Mathf.MoveTowards(ch.curVolume, wantVol, ch.fadeSpeed * dt);
                src.volume = ch.curVolume;

                if (wantActive && ch.curVolume > 0.002f)
                {
                    if (!src.isPlaying && src.enabled && src.gameObject.activeInHierarchy)
                        src.Play();
                }
                else if (ch.curVolume <= 0.002f && src.isPlaying)
                {
                    src.Stop();
                }
            }
        }

        public void StopAll()
        {
            foreach (var ch in _channels.Values)
            {
                ch.active = false;
                ch.curVolume = 0f;
                if (ch.src != null && ch.src.isPlaying)
                    ch.src.Stop();
            }
        }

        private void OnDisable() => StopAll();
        private void OnDestroy() => StopAll();
    }
}
