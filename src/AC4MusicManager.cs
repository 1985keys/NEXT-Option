using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace ArmoredCore4NO
{
    public enum AC4MusicState
    {
        None = 0,
        Title = 1,
        Idle = 2,
        Combat = 3,
        NextDuel = 4,
        BossAf = 5,
        Critical = 6
    }

    /// <summary>
    /// Dynamic soundtrack player loading user/extracted .wav/.ogg/.mp3 tracks from Assets/bgm/.
    /// Note: PS3 AC4FA bgm.mwb contains Sony ATRAC3plus RIFF streams (fmt 0xFFFE); convert them to
    /// .wav/.ogg with vgmstream-cli or ffmpeg and place them in Assets/bgm/ to enable playback.
    /// </summary>
    public static class AC4MusicManager
    {
        private static GameObject _go;
        private static AudioSource _srcA;
        private static AudioSource _srcB;
        private static bool _useA = true;
        private static bool _scanned;
        private static AC4MusicState _currentState = AC4MusicState.None;
        private static float _stateEvalTimer;
        private static readonly Dictionary<AC4MusicState, List<string>> _playlists = new Dictionary<AC4MusicState, List<string>>();
        private static readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _loading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static float _fadeT = 1f;
        private static string _activeTrackPath = "";

        public static string BgmDir => Path.Combine(AC4Plugin.AssetsDir ?? "", "bgm");
        public static bool HasAnyTracks
        {
            get
            {
                EnsureScanned();
                foreach (var kv in _playlists) if (kv.Value.Count > 0) return true;
                return false;
            }
        }
        public static AC4MusicState CurrentState => _currentState;
        public static string CurrentTrackName => string.IsNullOrEmpty(_activeTrackPath) ? "" : Path.GetFileNameWithoutExtension(_activeTrackPath);

        private static void EnsureSources()
        {
            if (_go != null) return;
            _go = new GameObject("AC4_MusicPlayer") { hideFlags = HideFlags.DontSave };
            UnityEngine.Object.DontDestroyOnLoad(_go);
            _srcA = _go.AddComponent<AudioSource>();
            _srcB = _go.AddComponent<AudioSource>();
            foreach (var s in new[] { _srcA, _srcB })
            {
                s.spatialBlend = 0f;
                s.loop = true;
                s.playOnAwake = false;
                s.volume = 0f;
            }
        }

        public static void EnsureScanned(bool force = false)
        {
            if (_scanned && !force) return;
            _scanned = true;
            _playlists.Clear();
            foreach (AC4MusicState st in Enum.GetValues(typeof(AC4MusicState)))
                _playlists[st] = new List<string>();

            string dir = BgmDir;
            if (!Directory.Exists(dir)) return;

            var all = new List<string>();
            foreach (var ext in new[] { "*.wav", "*.ogg", "*.mp3" })
                all.AddRange(Directory.GetFiles(dir, ext, SearchOption.AllDirectories));

            foreach (var p in all)
            {
                string nm = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                if (nm.StartsWith("title") || nm.Contains("menu") || nm.Contains("garage")) _playlists[AC4MusicState.Title].Add(p);
                else if (nm.StartsWith("boss") || nm.Contains("af") || nm.Contains("motherwill") || nm.Contains("answerer")) _playlists[AC4MusicState.BossAf].Add(p);
                else if (nm.StartsWith("next") || nm.Contains("duel") || nm.Contains("arena") || nm.Contains("lynx")) _playlists[AC4MusicState.NextDuel].Add(p);
                else if (nm.StartsWith("crit") || nm.Contains("low_ap") || nm.Contains("danger")) _playlists[AC4MusicState.Critical].Add(p);
                else if (nm.StartsWith("idle") || nm.Contains("calm") || nm.Contains("patrol")) _playlists[AC4MusicState.Idle].Add(p);
                else _playlists[AC4MusicState.Combat].Add(p);
            }
        }

        public static void Tick(float dt)
        {
            EnsureSources();
            bool enabled = AC4SaveData.Current?.bgmEnabled ?? true;
            float vol = enabled ? Mathf.Clamp01(AC4SaveData.Current?.bgmVolume ?? 0.45f) : 0f;

            if (!enabled || !HasAnyTracks)
            {
                _srcA.volume = Mathf.MoveTowards(_srcA.volume, 0f, dt * 1.5f);
                _srcB.volume = Mathf.MoveTowards(_srcB.volume, 0f, dt * 1.5f);
                return;
            }

            _stateEvalTimer -= dt;
            if (_stateEvalTimer <= 0f)
            {
                _stateEvalTimer = 1.25f;
                AC4MusicState desired = EvaluateState();
                if (desired != _currentState)
                {
                    _currentState = desired;
                    PlayState(desired);
                }
            }

            _fadeT = Mathf.Clamp01(_fadeT + dt * 0.65f);
            AudioSource active = _useA ? _srcA : _srcB;
            AudioSource prev = _useA ? _srcB : _srcA;
            active.volume = Mathf.Lerp(active.volume, vol, dt * 3f);
            prev.volume = Mathf.MoveTowards(prev.volume, 0f, dt * 1.2f);
            if (prev.volume <= 0.005f && prev.isPlaying) prev.Stop();
        }

        private static AC4MusicState EvaluateState()
        {
            if (GameManager.gameState == GameState.Menu || AC4GarageUI.IsOpen)
                return AC4MusicState.Title;
            if (AC4Session.IsPiloting && AC4Session.PlayerResources != null && AC4Session.PlayerResources.maxAP > 0f
                && (AC4Session.PlayerResources.currentAP / AC4Session.PlayerResources.maxAP) < 0.25f)
                return AC4MusicState.Critical;
            if (AC4ArmsFortUnit.ActiveAFs.Count > 0)
            {
                for (int i = 0; i < AC4ArmsFortUnit.ActiveAFs.Count; i++)
                {
                    var af = AC4ArmsFortUnit.ActiveAFs[i];
                    if (af != null && !af.disabled) return AC4MusicState.BossAf;
                }
            }
            if (AC4OrderMatchManager.IsActive) return AC4MusicState.NextDuel;
            for (int i = 0; i < AC4NextUnit.ActiveNextUnits.Count; i++)
            {
                var u = AC4NextUnit.ActiveNextUnits[i];
                if (u != null && !u.disabled && u != AC4Session.PlayerUnit) return AC4MusicState.NextDuel;
            }
            if (AC4Session.IsPiloting) return AC4MusicState.Combat;
            return AC4MusicState.Idle;
        }

        private static void PlayState(AC4MusicState state)
        {
            EnsureScanned();
            if (!_playlists.TryGetValue(state, out var list) || list.Count == 0)
            {
                if (!_playlists.TryGetValue(AC4MusicState.Combat, out list) || list.Count == 0)
                    return;
            }
            string path = list[UnityEngine.Random.Range(0, list.Count)];
            if (path == _activeTrackPath) return;
            _activeTrackPath = path;

            if (_clipCache.TryGetValue(path, out var clip) && clip != null)
            {
                CrossfadeTo(clip);
                return;
            }
            if (_loading.Add(path))
                AC4Plugin.StartManagedCoroutine(LoadAndPlay(path));
        }

        private static void CrossfadeTo(AudioClip clip)
        {
            _useA = !_useA;
            AudioSource target = _useA ? _srcA : _srcB;
            target.clip = clip;
            target.time = 0f;
            target.Play();
            _fadeT = 0f;
        }

        private static IEnumerator LoadAndPlay(string path)
        {
            AudioType type = AudioType.WAV;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".ogg") type = AudioType.OGGVORBIS;
            else if (ext == ".mp3") type = AudioType.MPEG;

            string uri = "file:///" + path.Replace("\\", "/");
            using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, type))
            {
                yield return req.SendWebRequest();
                _loading.Remove(path);
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var clip = DownloadHandlerAudioClip.GetContent(req);
                    if (clip != null)
                    {
                        clip.name = Path.GetFileNameWithoutExtension(path);
                        _clipCache[path] = clip;
                        if (_activeTrackPath == path)
                            CrossfadeTo(clip);
                    }
                }
            }
        }
    }
}
