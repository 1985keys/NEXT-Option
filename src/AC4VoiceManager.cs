using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace ArmoredCore4NO
{
    public static class AC4VoiceManager
    {
        [Serializable]
        private class VoiceEntryJson
        {
            public int cue;
            public string file;
            public string text;
            public float dur;
        }

        [Serializable]
        private class VoiceMapJson
        {
            public Dictionary<string, List<VoiceEntryJson>> categories = new Dictionary<string, List<VoiceEntryJson>>(StringComparer.OrdinalIgnoreCase);
        }

        private static string _voicesDir;
        private static VoiceMapJson _map = new VoiceMapJson();
        private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, float> _catCooldowns = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, int> _lastPick = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private static AudioSource _radioSrc;
        private static float _globalBusyUntil;
        private static float _subtitleTimer;
        private static string _currentSubtitle;

        public static string CurrentSubtitle => _subtitleTimer > 0f ? _currentSubtitle : null;
        public static bool Enabled { get; set; } = true;
        public static float Volume { get; set; } = 0.85f;

        public static void Init(string assetsDir)
        {
            _voicesDir = Path.Combine(assetsDir, "voices");
            _clips.Clear();
            _catCooldowns.Clear();
            _lastPick.Clear();
            _currentSubtitle = null;
            _subtitleTimer = 0f;
            _globalBusyUntil = 0f;

            string mapPath = Path.Combine(assetsDir, "voice_map.json");
            if (!File.Exists(mapPath))
            {
                AC4Plugin.Log?.LogWarning($"AC4 voice_map.json not found at {mapPath}");
                _map = new VoiceMapJson();
                return;
            }
            try
            {
                _map = JsonConvert.DeserializeObject<VoiceMapJson>(File.ReadAllText(mapPath)) ?? new VoiceMapJson();
                int count = 0;
                foreach (var kv in _map.categories)
                    count += kv.Value != null ? kv.Value.Count : 0;
                AC4Plugin.Log?.LogInfo($"AC4 VoiceManager ready: {count} English voice cues across {_map.categories.Count} categories.");
            }
            catch (Exception ex)
            {
                AC4Plugin.Log?.LogWarning($"AC4VoiceManager parse error: {ex.Message}");
                _map = new VoiceMapJson();
            }
        }

        public static void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
                _subtitleTimer = Mathf.Max(0f, _subtitleTimer - dt);
        }

        public static void StopCurrent()
        {
            if (_radioSrc != null && _radioSrc.isPlaying)
                _radioSrc.Stop();
            _subtitleTimer = 0f;
            _currentSubtitle = null;
            _globalBusyUntil = 0f;
        }

        public static void Play(string category, float categoryCooldownSec = 8.0f, bool highPriority = false, string overridePrefix = "OPR")
        {
            if (!Enabled || string.IsNullOrEmpty(category) || _map?.categories == null) return;
            if (!AC4Session.IsPiloting && category != "combat_start") return;
            if (AC4Session.IsGamePausedNow() || AC4GarageUI.IsOpen) return;

            if (!_map.categories.TryGetValue(category, out var entries) || entries == null || entries.Count == 0)
                return;

            float now = Time.unscaledTime;
            if (_catCooldowns.TryGetValue(category, out float catUntil) && now < catUntil)
                return;
            if (!highPriority && now < _globalBusyUntil)
                return;

            int pick = 0;
            if (entries.Count > 1)
            {
                int prev = _lastPick.TryGetValue(category, out int p) ? p : -1;
                pick = UnityEngine.Random.Range(0, entries.Count);
                if (pick == prev) pick = (pick + 1) % entries.Count;
            }
            _lastPick[category] = pick;
            var e = entries[pick];
            if (e == null || string.IsNullOrEmpty(e.file)) return;

            AudioClip clip = LoadWav(e.file);
            if (clip == null) return;

            EnsureAudioSource();
            if (_radioSrc == null) return;

            if (highPriority && _radioSrc.isPlaying)
                _radioSrc.Stop();

            _radioSrc.clip = clip;
            _radioSrc.volume = Mathf.Clamp01(Volume);
            _radioSrc.Play();

            float dur = Mathf.Max(clip.length, e.dur);
            _catCooldowns[category] = now + Mathf.Max(1.0f, categoryCooldownSec);
            _globalBusyUntil = now + Mathf.Min(dur + 0.35f, highPriority ? 1.8f : dur + 0.55f);
            _currentSubtitle = $"[{overridePrefix}] \"{e.text}\"";
            _subtitleTimer = dur + 1.1f;

            try { AC4HudPlus.Push($"COM: {e.text}"); } catch { }
        }

        private static void EnsureAudioSource()
        {
            if (_radioSrc != null) return;
            var host = GameObject.Find("AC4_RuntimeHost");
            if (host == null)
            {
                host = new GameObject("AC4_VoiceRadioHost");
                UnityEngine.Object.DontDestroyOnLoad(host);
            }
            var child = new GameObject("AC4_VoiceSource");
            child.transform.SetParent(host.transform, false);
            _radioSrc = child.AddComponent<AudioSource>();
            _radioSrc.playOnAwake = false;
            _radioSrc.loop = false;
            _radioSrc.spatialBlend = 0f;
            _radioSrc.dopplerLevel = 0f;
        }

        private static AudioClip LoadWav(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || string.IsNullOrEmpty(_voicesDir)) return null;
            if (_clips.TryGetValue(fileName, out var cached) && cached != null) return cached;

            string path = Path.Combine(_voicesDir, fileName);
            if (!File.Exists(path)) return null;

            try
            {
                byte[] wav = File.ReadAllBytes(path);
                if (wav.Length < 44) return null;
                int channels = Math.Max(1, (int)BitConverter.ToInt16(wav, 22));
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
                int sampleCount = dataLen / (2 * channels);
                if (sampleCount <= 0) return null;
                float[] pcm = new float[sampleCount * channels];
                for (int i = 0; i < pcm.Length; i++)
                    pcm[i] = BitConverter.ToInt16(wav, dataOffset + i * 2) / 32768f;

                var clip = AudioClip.Create($"AC4V_{fileName}", sampleCount, channels, Mathf.Max(8000, sr), false);
                clip.SetData(pcm, 0);
                _clips[fileName] = clip;
                return clip;
            }
            catch (Exception ex)
            {
                AC4Plugin.Log?.LogWarning($"Voice WAV load failed ({fileName}): {ex.Message}");
                return null;
            }
        }
    }
}
