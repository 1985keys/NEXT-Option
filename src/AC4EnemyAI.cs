using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArmoredCore4NO
{
    public enum AC4AiCombatStyle
    {
        MissileSkirmisher,
        CqbBlader,
        AerialFlanker,
        QuadKite,
        HeavyBrawler
    }

    public static class AC4EnemyManager
    {
        public const int MaxActiveEnemyACs = 3;
        public static readonly List<AC4EnemyAI> ActiveEnemies = new List<AC4EnemyAI>();
        private static readonly Queue<(int waveIdx, int waveTotal, bool isAce)> _spawnQueue = new Queue<(int, int, bool)>();
        private static bool _spawnWorkerRunning;
        private static int _inFlightSpawns;
        private static float _encounterCheckTimer = 30f;

        public static int EffectiveMaxActiveEnemyACs(AC4Difficulty diff)
            => diff == AC4Difficulty.HeIsHim ? int.MaxValue : MaxActiveEnemyACs;

        public static int ActiveCount
        {
            get
            {
                ActiveEnemies.RemoveAll(e => e == null || !e.gameObject.activeInHierarchy);
                return ActiveEnemies.Count;
            }
        }

        public static int EffectiveActiveCount => ActiveCount + _spawnQueue.Count + _inFlightSpawns;

        public static AC4Difficulty CurrentDifficulty => AC4SaveData.Current != null ? AC4SaveData.Current.difficulty : AC4Difficulty.Normal;

        public static void ClearPendingSpawns()
        {
            _spawnQueue.Clear();
        }

        public static void GetDifficultySpawnParams(AC4Difficulty diff, out int maxActive, out int maxPerWave, out float rollChance, out float intervalSec)
        {
            switch (diff)
            {
                case AC4Difficulty.Easy:
                    maxActive = 1;
                    maxPerWave = 1;
                    rollChance = 0.12f;
                    intervalSec = 68f;
                    break;
                case AC4Difficulty.Hard:
                    maxActive = 3;
                    maxPerWave = 2;
                    rollChance = 0.30f;
                    intervalSec = 42f;
                    break;
                case AC4Difficulty.Raven:
                    maxActive = 3;
                    maxPerWave = 2;
                    rollChance = 0.48f;
                    intervalSec = 30f;
                    break;
                case AC4Difficulty.HeIsHim:
                    maxActive = int.MaxValue;
                    maxPerWave = 3;
                    rollChance = 0.68f;
                    intervalSec = 24f;
                    break;
                default: // Normal
                    maxActive = 2;
                    maxPerWave = 1;
                    rollChance = 0.18f;
                    intervalSec = 52f;
                    break;
            }
            if (diff != AC4Difficulty.HeIsHim)
                maxActive = Mathf.Min(maxActive, MaxActiveEnemyACs);
        }

        public static void TickEncounterRoll(float dt)
        {
            if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
            {
                _spawnQueue.Clear();
                return;
            }
            if (!AC4Session.IsPiloting || AC4GarageUI.IsOpen || AC4Session.PlayerNext == null)
                return;

            _encounterCheckTimer -= dt;
            if (_encounterCheckTimer > 0f) return;

            GetDifficultySpawnParams(CurrentDifficulty, out _, out _, out _, out float interval);
            _encounterCheckTimer = interval;

            TryRollSpawnEnemyAC();
        }

        public static void TryRollSpawnEnemyAC()
        {
            if (!AC4Session.IsPiloting || AC4Session.PlayerNext == null) return;
            AC4Difficulty diff = CurrentDifficulty;
            GetDifficultySpawnParams(diff, out int maxActive, out int maxWave, out float chance, out _);
            int cur = EffectiveActiveCount;
            if (cur >= maxActive) return;
            if (UnityEngine.Random.value >= chance) return;

            int capRoom = diff == AC4Difficulty.HeIsHim ? maxWave : Mathf.Max(1, maxActive - cur);
            int count = Mathf.Clamp(UnityEngine.Random.Range(1, maxWave + 1), 1, capRoom);
            for (int i = 0; i < count; i++)
                _spawnQueue.Enqueue((i, count, false));

            StartQueueWorker(diff);
        }

        public static void SpawnAceSquadron(FactionHQ overrideHq = null, int squadSize = 3)
        {
            if (AC4Session.PlayerNext == null) return;
            int n = Mathf.Clamp(squadSize, 2, 4);
            for (int i = 0; i < n; i++)
                _spawnQueue.Enqueue((i, n, true));
            StartQueueWorker(CurrentDifficulty);
        }

        private static void StartQueueWorker(AC4Difficulty diff)
        {
            if (!_spawnWorkerRunning && _spawnQueue.Count > 0)
            {
                var co = AC4Plugin.StartManagedCoroutine(ProcessSpawnQueueCoroutine());
                if (co != null)
                {
                    _spawnWorkerRunning = true;
                }
                else
                {
                    int cap = EffectiveMaxActiveEnemyACs(diff);
                    while (_spawnQueue.Count > 0)
                    {
                        var item = _spawnQueue.Dequeue();
                        if (!item.isAce && ActiveCount >= cap) continue;
                        SpawnEnemyACNearby(item.waveIdx, item.waveTotal, item.isAce);
                    }
                }
            }
        }

        private static IEnumerator ProcessSpawnQueueCoroutine()
        {
            _spawnWorkerRunning = true;
            try
            {
                while (_spawnQueue.Count > 0)
                {
                    var req = _spawnQueue.Dequeue();
                    AC4Difficulty diff = CurrentDifficulty;
                    int cap = req.isAce ? int.MaxValue : EffectiveMaxActiveEnemyACs(diff);
                    if (GameManager.gameState == GameState.Menu || AC4Session.PlayerNext == null || ActiveCount >= cap)
                        continue;

                    var presets = AC4Catalog.Data?.presets;
                    if (presets == null || presets.Count == 0) continue;

                    AC4Difficulty effDiff = req.isAce && diff < AC4Difficulty.Raven ? AC4Difficulty.Raven : diff;
                    int pickIdx = effDiff switch
                    {
                        AC4Difficulty.HeIsHim => UnityEngine.Random.Range(0, Mathf.Min(presets.Count, 18)),
                        AC4Difficulty.Raven => UnityEngine.Random.Range(0, Mathf.Min(presets.Count, 24)),
                        AC4Difficulty.Hard => UnityEngine.Random.Range(0, Mathf.Min(presets.Count, 42)),
                        _ => UnityEngine.Random.Range(0, presets.Count)
                    };
                    var pr = presets[pickIdx];
                    var lo = AC4Catalog.LoadoutFromPreset(pr);
                    var specs = AC4Catalog.ComputeSpecs(lo);

                    _inFlightSpawns++;
                    AC4AssemblyHandles handles = null;
                    yield return AC4Assembler.AssembleAsync(lo, withColliders: true, h => handles = h, frameBudgetMs: 1.8f);
                    _inFlightSpawns = Mathf.Max(0, _inFlightSpawns - 1);

                    if (handles == null) continue;
                    if (GameManager.gameState == GameState.Menu || AC4Session.PlayerNext == null || (!req.isAce && ActiveCount >= EffectiveMaxActiveEnemyACs(CurrentDifficulty)))
                    {
                        if (handles.root != null) UnityEngine.Object.Destroy(handles.root);
                        continue;
                    }

                    FinalizeSpawnedEnemyAC(pr, lo, specs, effDiff, handles, req.waveIdx, req.waveTotal, req.isAce);
                    // Space consecutive spawns in a multi-AC wave by a couple frames
                    yield return null;
                    yield return null;
                }
            }
            finally
            {
                _spawnWorkerRunning = false;
                _inFlightSpawns = 0;
            }
        }

        public static AC4EnemyAI SpawnEnemyACNearby(int waveIdx = 0, int waveTotal = 1, bool isAce = false)
        {
            var presets = AC4Catalog.Data?.presets;
            AC4Difficulty diff = CurrentDifficulty;
            if (presets == null || presets.Count == 0 || AC4Session.PlayerNext == null || (!isAce && ActiveCount >= EffectiveMaxActiveEnemyACs(diff))) return null;

            AC4Difficulty effDiff = isAce && diff < AC4Difficulty.Raven ? AC4Difficulty.Raven : diff;
            int pickIdx = effDiff switch
            {
                AC4Difficulty.HeIsHim => UnityEngine.Random.Range(0, Mathf.Min(presets.Count, 18)),
                AC4Difficulty.Raven => UnityEngine.Random.Range(0, Mathf.Min(presets.Count, 24)),
                AC4Difficulty.Hard => UnityEngine.Random.Range(0, Mathf.Min(presets.Count, 42)),
                _ => UnityEngine.Random.Range(0, presets.Count)
            };
            var pr = presets[pickIdx];
            var lo = AC4Catalog.LoadoutFromPreset(pr);
            var specs = AC4Catalog.ComputeSpecs(lo);
            var handles = AC4Assembler.Assemble(lo, withColliders: true);
            return FinalizeSpawnedEnemyAC(pr, lo, specs, effDiff, handles, waveIdx, waveTotal, isAce);
        }

        public static AC4EnemyAI SpawnNamedLynx(AC4PresetDef pr, string overrideName, AC4Difficulty diff, float customDist = 3800f, bool isAce = true)
        {
            if (pr == null || AC4Session.PlayerNext == null) return null;
            var lo = AC4Catalog.LoadoutFromPreset(pr);
            if (!string.IsNullOrEmpty(overrideName)) lo.name = overrideName;
            var specs = AC4Catalog.ComputeSpecs(lo);
            var handles = AC4Assembler.Assemble(lo, withColliders: true);
            var ai = FinalizeSpawnedEnemyAC(pr, lo, specs, diff, handles, 0, 1, isAce);
            if (ai != null && customDist > 500f && AC4Session.PlayerNext != null)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                Vector3 p = AC4Session.PlayerNext.transform.position + new Vector3(Mathf.Cos(ang) * customDist, 140f, Mathf.Sin(ang) * customDist);
                if (Physics.Raycast(p + Vector3.up * 600f, Vector3.down, out RaycastHit hit, 3000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    p.y = Mathf.Max(Datum.LocalSeaY + 18f, hit.point.y + 18f);
                ai.transform.position = p;
                ai.transform.LookAt(new Vector3(AC4Session.PlayerNext.transform.position.x, p.y, AC4Session.PlayerNext.transform.position.z));
            }
            return ai;
        }

        private static AC4EnemyAI FinalizeSpawnedEnemyAC(AC4PresetDef pr, AC4Loadout lo, AC4Specs specs, AC4Difficulty diff, AC4AssemblyHandles handles, int waveIdx, int waveTotal, bool isAce = false)
        {
            if (handles == null || handles.root == null || AC4Session.PlayerNext == null || (!isAce && ActiveCount >= EffectiveMaxActiveEnemyACs(CurrentDifficulty)))
            {
                if (handles?.root != null) UnityEngine.Object.Destroy(handles.root);
                return null;
            }

            FactionHQ enemyHq = FindEnemyHQ();
            Vector3 playerPos = AC4Session.PlayerNext.transform.position;
            float baseAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float angle = baseAngle + waveIdx * (Mathf.PI * 0.45f);
            float dist = UnityEngine.Random.Range(8200f, 10200f) + waveIdx * 650f;
            Vector3 spawnPos = playerPos + new Vector3(Mathf.Cos(angle) * dist, 180f, Mathf.Sin(angle) * dist);
            if (Physics.Raycast(spawnPos + Vector3.up * 600f, Vector3.down, out RaycastHit hit, 3000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                spawnPos.y = Mathf.Max(Datum.LocalSeaY + 12f, hit.point.y + 12f);
            else
                spawnPos.y = Mathf.Max(Datum.LocalSeaY + 18f, playerPos.y + 24f);

            var root = handles.root;
            root.name = $"AC4_ENEMY_{lo.name}";
            root.transform.position = spawnPos;
            root.transform.LookAt(new Vector3(playerPos.x, spawnPos.y, playerPos.z));

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            root.AddComponent<Mirage.NetworkIdentity>();
            var unit = root.AddComponent<AC4NextUnit>();
            var anim = root.AddComponent<AC4Animator>();
            anim.Init(handles);

            var res = root.AddComponent<AC4Resources>();
            res.Init(specs, lo.colors.EyeColor);

            string baseName = string.IsNullOrEmpty(pr.pilot) ? $"HOSTILE NEXT {lo.name}" : $"{pr.pilot} // {lo.name}";
            string unitName = isAce ? $"ACE LYNX {baseName}" : baseName;
            unit.InitNextUnit(unitName, enemyHq, null, specs, isPlayerOwned: false);

            var armorProps = AC4NextUnit.BuildNextArmorProperties(specs);
            var recv = root.AddComponent<AC4DamageReceiver>();
            recv.resources = res;
            recv.unit = unit;
            recv.armorProps = AC4NextUnit.CloneArmorProperties(armorProps);
            unit.RegisterDamageable(recv);
            if (handles.hitboxes != null)
            {
                foreach (var hb in handles.hitboxes)
                {
                    if (hb != null && hb.gameObject != root && hb.gameObject.GetComponent<AC4DamageReceiver>() == null)
                    {
                        var sub = hb.gameObject.AddComponent<AC4DamageReceiver>();
                        sub.resources = res;
                        sub.unit = unit;
                        sub.armorProps = AC4NextUnit.CloneArmorProperties(armorProps);
                    }
                }
            }

            var ai = root.AddComponent<AC4EnemyAI>();
            ai.Init(handles, anim, res, specs, lo, unit, diff);
            ActiveEnemies.Add(ai);

            if (waveIdx == 0)
            {
                string waveTag = isAce
                    ? $" ({waveTotal}x ACE LYNX SQUADRON)"
                    : (waveTotal > 1 ? $" ({waveTotal}x [{diff.ToString().ToUpperInvariant()}])" : $" [{diff.ToString().ToUpperInvariant()}]");
                AC4Session.SetToast($"WARNING: HOSTILE NEXT [{unitName}]{waveTag} INBOUND ({dist * 0.001f:F1} km)!", 5.0f);
                AC4SfxBank.Play2D("se_fe", 3, 0.75f);
                AC4VoiceManager.Play(isAce ? "ace_squadron" : "enemy_next", 14f, highPriority: isAce);
            }
            AC4Plugin.Log?.LogInfo($"Spawned Enemy AI NEXT '{unitName}' ({diff}) at {spawnPos} (dist={dist:F0}m)");
            return ai;
        }

        private static FactionHQ FindEnemyHQ()
        {
            FactionHQ myHq = AC4Session.PlayerFaction;
            var allHqs = FactionRegistry.GetAllHQs();
            if (allHqs != null)
            {
                foreach (var hq in allHqs)
                {
                    if (hq != null && hq != myHq && (myHq == null || hq.faction != myHq.faction))
                        return hq;
                }
            }
            return null;
        }
    }

    public class AC4EnemyAI : MonoBehaviour
    {
        private AC4AssemblyHandles _h;
        private AC4Animator _anim;
        private AC4Resources _res;
        private AC4Specs _specs;
        private AC4Loadout _lo;
        private AC4NextUnit _unit;
        private AC4Difficulty _diff;
        private AC4AiCombatStyle _style = AC4AiCombatStyle.MissileSkirmisher;
        private float _preferredAlt;

        private Vector3 _vel;
        private float _yawDeg;
        private float _strafeSign = 1f;
        private float _strafeTimer = 3f;
        private float _qbTimer;
        private float _qbCooldown = 2.0f;
        private int _qbDir;
        private int _qbSeq;
        private bool _wasGrounded = true;
        private bool _usingOb;
        private float _aaCooldown = 8f;
        private float _flareCooldown;

        // Per-slot cooldowns & salvo timers so AI actively cycles ALL weapons with proper delays (no spawn spam)
        private float _cdArmR = 1.6f;
        private float _cdArmL = 2.0f;
        private float _cdBackR = 3.4f;
        private float _cdBackL = 4.2f;
        private float _cdShoulder = 5.2f;

        private int _salvoBackR;
        private float _salvoBackRTimer;
        private int _salvoBackL;
        private float _salvoBackLTimer;
        private int _salvoShoulder;
        private float _salvoShoulderTimer;

        private Unit _fallbackTarget;
        private float _fallbackScanTimer;
        private static readonly List<Unit> _fallbackGridUnits = new List<Unit>(64);
        private AC4PartDef _armR;
        private AC4PartDef _armL;
        private AC4PartDef _backR;
        private AC4PartDef _backL;
        private AC4PartDef _shoulder;
        private static readonly RaycastHit[] _groundHits = new RaycastHit[16];

        public void Init(AC4AssemblyHandles handles, AC4Animator anim, AC4Resources res, AC4Specs specs, AC4Loadout lo, AC4NextUnit unit, AC4Difficulty diff = AC4Difficulty.Normal)
        {
            _h = handles;
            _anim = anim;
            _res = res;
            _specs = specs;
            _lo = lo;
            _unit = unit;
            _diff = diff;
            _yawDeg = transform.eulerAngles.y;
            _armR = AC4Catalog.GetPart("arm_unit", lo.armUnitRId);
            _armL = AC4Catalog.GetPart("arm_unit", lo.armUnitLId);
            _backR = AC4Catalog.GetPart("back_unit", lo.backUnitRId);
            _backL = AC4Catalog.GetPart("back_unit", lo.backUnitLId);
            _shoulder = AC4Catalog.GetPart("shoulder", lo.shoulderId);

            // Stagger initial weapon delays by difficulty
            float mul = GetCooldownMultiplier();
            _cdArmR = UnityEngine.Random.Range(0.4f, 1.0f) * mul;
            _cdArmL = UnityEngine.Random.Range(0.7f, 1.4f) * mul;
            _cdBackR = UnityEngine.Random.Range(1.6f, 3.2f) * mul;
            _cdBackL = UnityEngine.Random.Range(2.8f, 4.8f) * mul;
            _cdShoulder = UnityEngine.Random.Range(3.4f, 5.6f) * mul;

            _style = ClassifyCombatStyle(lo);
            _preferredAlt = _style == AC4AiCombatStyle.AerialFlanker ? UnityEngine.Random.Range(42f, 95f)
                          : (_style == AC4AiCombatStyle.QuadKite ? UnityEngine.Random.Range(12f, 38f) : 0f);
        }

        private AC4AiCombatStyle ClassifyCombatStyle(AC4Loadout lo)
        {
            var legs = AC4Catalog.GetPart("legs", lo.legsId);
            string legCls = (legs?.legClass ?? legs?.subCategory ?? "").ToUpperInvariant();
            if (IsBladePart(_armL) || IsBladePart(_armR))
                return AC4AiCombatStyle.CqbBlader;
            if (legCls.Contains("QUAD") || _lo.backUnitRId > 0 && (_backR?.subCategory ?? "").Contains("CANNON") || (_armR?.subCategory ?? "").Contains("SNIPER"))
                return AC4AiCombatStyle.QuadKite;
            if (legCls.Contains("TANK"))
                return AC4AiCombatStyle.HeavyBrawler;
            if (legCls.Contains("REVERSE") || _specs.jumpSpeed > 38f)
                return AC4AiCombatStyle.AerialFlanker;
            return AC4AiCombatStyle.MissileSkirmisher;
        }

        private AC4WeaponProfile _profArmR, _profArmL, _profBackR, _profBackL, _profShoulder;
        private readonly List<AC4Projectile> _liveMissiles = new List<AC4Projectile>(8);
        private static float _nextGlobalEnemyMissileAt;

        private int MaxGlobalEnemyMissiles() => _diff switch
        {
            AC4Difficulty.Easy => 4,
            AC4Difficulty.Normal => 6,
            AC4Difficulty.Hard => 8,
            AC4Difficulty.Raven => 10,
            AC4Difficulty.HeIsHim => 14,
            _ => 6
        };

        private int MaxSelfLiveMissiles() => _diff switch
        {
            AC4Difficulty.Easy => 2,
            AC4Difficulty.Normal => 2,
            AC4Difficulty.HeIsHim => 4,
            _ => 3
        };

        private int CountSelfLiveMissiles()
        {
            for (int i = _liveMissiles.Count - 1; i >= 0; i--)
                if (_liveMissiles[i] == null) _liveMissiles.RemoveAt(i);
            return _liveMissiles.Count;
        }

        private bool CanLaunchAiMissileNow()
        {
            return Time.unscaledTime >= _nextGlobalEnemyMissileAt
                && CountSelfLiveMissiles() < MaxSelfLiveMissiles()
                && AC4Projectile.LiveEnemyMissileCount < MaxGlobalEnemyMissiles();
        }

        private bool HasActiveMissileSalvo() => _salvoBackR > 0 || _salvoBackL > 0 || _salvoShoulder > 0;

        private float GetDamageMultiplier() => _diff switch
        {
            AC4Difficulty.Easy => 0.45f,
            AC4Difficulty.Normal => 0.68f,
            AC4Difficulty.Hard => 0.86f,
            AC4Difficulty.Raven => 1.00f,
            AC4Difficulty.HeIsHim => 1.15f,
            _ => 0.68f
        };

        private float GetCooldownMultiplier() => _diff switch
        {
            AC4Difficulty.Easy => 1.85f,
            AC4Difficulty.Hard => 0.95f,
            AC4Difficulty.Raven => 0.82f,
            AC4Difficulty.HeIsHim => 0.68f,
            _ => 1.20f
        };

        private float GetLeadSkill() => _diff switch
        {
            AC4Difficulty.Easy => 0.45f,
            AC4Difficulty.Hard => 0.90f,
            AC4Difficulty.Raven => 1.00f,
            AC4Difficulty.HeIsHim => 1.00f,
            _ => 0.72f
        };

        private float GetSpreadDeg() => _diff switch
        {
            AC4Difficulty.Easy => 2.8f,
            AC4Difficulty.Hard => 0.85f,
            AC4Difficulty.Raven => 0.35f,
            AC4Difficulty.HeIsHim => 0.22f,
            _ => 1.45f
        };

        private float GetAggroSpeedMult() => _diff switch
        {
            AC4Difficulty.Easy => 0.58f,
            AC4Difficulty.Hard => 1.08f,
            AC4Difficulty.Raven => 1.32f,
            AC4Difficulty.HeIsHim => 1.46f,
            _ => 0.85f
        };

        private (float minCd, float maxCd) GetQbInterval() => _diff switch
        {
            AC4Difficulty.Easy => (4.2f, 7.0f),
            AC4Difficulty.Hard => (1.4f, 2.7f),
            AC4Difficulty.Raven => (0.85f, 1.85f),
            AC4Difficulty.HeIsHim => (0.62f, 1.35f),
            _ => (2.3f, 4.1f)
        };

        public bool TryPopCountermeasureFlare(Vector3 missilePos, float cooldownSec)
        {
            if (_flareCooldown > 0f || _res == null) return false;
            _flareCooldown = Mathf.Max(2.5f, cooldownSec);

            if (!AC4VfxBank.SpawnNativeFlares(_unit, transform, transform.position + Vector3.up * 6f, _vel, 6))
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector3 side = ((i & 1) == 0 ? transform.right : -transform.right) * 0.9f
                                 + transform.up * UnityEngine.Random.Range(0.25f, 0.75f)
                                 - transform.forward * 0.3f;
                    var flGo = new GameObject("AC4_AI_Flare");
                    flGo.transform.position = transform.position + Vector3.up * 6f;
                    var p = flGo.AddComponent<AC4Projectile>();
                    p.InitKinetic(transform, side.normalized * UnityEngine.Random.Range(26f, 48f), 0f, 0f, 0f, new Color(1f, 0.88f, 0.42f), false, 2.2f, null, _unit.persistentID);
                }
            }
            AC4SfxBank.PlayCue("se_weapon", 1, transform.position, 0.72f);
            return true;
        }

        private void Update()
        {
            if (_res == null || _unit == null || _unit.Networkdisabled) return;
            if (_res.currentAP <= 0f)
            {
                try { _unit.ReportKilled(); } catch { }
                _unit.MarkKilledOrRemoved();
                AC4VfxBank.SpawnExplosion(transform.position + Vector3.up * 6f, 2.8f, new Color(1f, 0.45f, 0.15f));
                AC4SfxBank.PlayCue("se_bombs", 5, transform.position, 0.9f);
                int bounty = _diff switch
                {
                    AC4Difficulty.Easy => 80000,
                    AC4Difficulty.Hard => 180000,
                    AC4Difficulty.Raven => 300000,
                    AC4Difficulty.HeIsHim => 500000,
                    _ => 120000
                };
                AC4SaveData.Current.credits += bounty;
                AC4SaveData.MarkDirty();
                AC4ArmsFortManager.NotifyNextKill(AC4Session.IsPiloting || (AC4Session.PlayerUnit != null && !AC4Session.PlayerUnit.disabled));
                AC4VoiceManager.Play("kill_next", 6f, highPriority: true);
                AC4Session.SetToast($"TARGET DESTROYED: {_unit.unitName} (+{bounty:N0} COAM)", 4.0f);
                Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;
            if (_flareCooldown > 0f) _flareCooldown -= dt;
            if (_aaCooldown > 0f) _aaCooldown -= dt;

            Unit target = AC4Session.PlayerUnit != null && !AC4Session.PlayerUnit.Networkdisabled ? AC4Session.PlayerUnit : null;
            if (target == null)
            {
                _fallbackScanTimer -= dt;
                if (_fallbackTarget != null && (_fallbackTarget.disabled || _fallbackTarget.Networkdisabled))
                    _fallbackTarget = null;
                if (_fallbackTarget == null && _fallbackScanTimer <= 0f)
                {
                    _fallbackScanTimer = 0.5f;
                    List<Unit> pool = UnitRegistry.allUnits;
                    if (NetworkSceneSingleton<LevelInfo>.i != null)
                    {
                        BattlefieldGrid.GetUnitsInRangeNonAlloc(transform.position.ToGlobalPosition(), 5000f, _fallbackGridUnits);
                        pool = _fallbackGridUnits;
                    }
                    if (pool != null)
                    {
                        float bestD = 5000f * 5000f;
                        FactionHQ myHq = _unit.NetworkHQ ?? _unit.RecordedHQ;
                        for (int i = 0; i < pool.Count; i++)
                        {
                            var u = pool[i];
                            if (u == null || u == _unit || !AC4Session.IsTargetableHostile(u, myHq, _unit.IsNeutralEvil)) continue;
                            float d = (u.transform.position - transform.position).sqrMagnitude;
                            if (d < bestD) { bestD = d; _fallbackTarget = u; }
                        }
                        if (pool == _fallbackGridUnits) _fallbackGridUnits.Clear();
                    }
                }
                target = _fallbackTarget;
            }

            float surfaceY = SampleGroundY(transform.position);
            float alt = transform.position.y - surfaceY;
            bool grounded = alt <= 0.8f && _vel.y <= 3f;
            bool justLanded = grounded && !_wasGrounded && _vel.y < -6f;
            _wasGrounded = grounded;

            _strafeTimer -= dt;
            if (_strafeTimer <= 0f)
            {
                _strafeSign = -_strafeSign;
                _strafeTimer = _diff == AC4Difficulty.Raven
                    ? UnityEngine.Random.Range(1.2f, 2.6f)
                    : UnityEngine.Random.Range(2.2f, 4.5f);
            }

            Vector3 toTarget = target != null ? (target.transform.position - transform.position) : transform.forward * 300f;
            float dist = toTarget.magnitude;
            float desiredYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            float turnMax = _diff >= AC4Difficulty.Raven ? 280f : (_diff == AC4Difficulty.Hard ? 215f : 165f);
            float turnDiff = Mathf.DeltaAngle(_yawDeg, desiredYaw);
            float yawStep = Mathf.Clamp(turnDiff, -turnMax * dt, turnMax * dt);
            _yawDeg += yawStep;
            transform.rotation = Quaternion.Euler(0f, _yawDeg, 0f);

            float prefClose, prefFar;
            switch (_style)
            {
                case AC4AiCombatStyle.CqbBlader:
                    prefClose = 70f; prefFar = 190f;
                    break;
                case AC4AiCombatStyle.QuadKite:
                    prefClose = 560f; prefFar = 1150f;
                    break;
                case AC4AiCombatStyle.AerialFlanker:
                    prefClose = 240f; prefFar = 580f;
                    break;
                case AC4AiCombatStyle.HeavyBrawler:
                    prefClose = 220f; prefFar = 460f;
                    break;
                default:
                    prefClose = _diff >= AC4Difficulty.Raven ? 340f : 420f;
                    prefFar = _diff >= AC4Difficulty.Raven ? 640f : 780f;
                    break;
            }
            float fwdIn = dist > prefFar ? 1f : (dist < prefClose ? (_style == AC4AiCombatStyle.QuadKite ? -0.95f : -0.65f) : (_style == AC4AiCombatStyle.CqbBlader ? 0.65f : 0.30f));
            float strafeIn = dist > 2000f ? _strafeSign * 0.25f : _strafeSign * (_diff == AC4Difficulty.Easy ? 0.65f : (_style == AC4AiCombatStyle.AerialFlanker ? 1.15f : 0.95f));

            // Long-range Overed Boost approach from 8+ km, plus aggressive CQB / Quad kite bursts
            bool longApproach = target != null && dist > 2100f;
            _usingOb = longApproach || ((_diff >= AC4Difficulty.Hard) && target != null && (dist > (_style == AC4AiCombatStyle.CqbBlader ? 650f : 1200f)) && _res.currentEN > _res.maxEN * 0.35f);

            _qbCooldown -= dt;
            _qbTimer -= dt;
            bool isQb = _qbTimer > 0f;
            bool threatClose = _diff >= AC4Difficulty.Normal && AC4Projectile.HasHostileMissileNear(transform.position + Vector3.up * 5f, _unit.persistentID, 220f * 220f);
            if (!_usingOb && _qbCooldown <= 0f && (dist < 1800f || threatClose) && _res.ConsumeEN(3200f))
            {
                var (minQb, maxQb) = GetQbInterval();
                if (threatClose)
                    _qbDir = _strafeSign > 0f ? 3 : 2;
                else if (_style == AC4AiCombatStyle.QuadKite && dist < prefClose)
                    _qbDir = 1; // Back QB kite away from rusher
                else if (_style == AC4AiCombatStyle.CqbBlader && dist > 180f)
                    _qbDir = 0; // Forward QB gap close
                else
                    _qbDir = fwdIn > 0.7f && _diff >= AC4Difficulty.Hard ? 0 : (_strafeSign > 0f ? 3 : 2);

                Vector3 qbLocal = _qbDir == 0 ? new Vector3(_strafeSign * 0.28f, 0.14f, 1f)
                                : _qbDir == 1 ? new Vector3(_strafeSign * 0.32f, 0.16f, -1f)
                                : new Vector3(_strafeSign, _style == AC4AiCombatStyle.AerialFlanker ? 0.38f : 0.16f, fwdIn * 0.45f);
                Vector3 qbVec = transform.TransformDirection(qbLocal).normalized;
                float qbPow = _diff >= AC4Difficulty.Raven ? UnityEngine.Random.Range(110f, 165f) : UnityEngine.Random.Range(75f, 125f);
                _vel = qbVec * qbPow;
                _qbTimer = 0.24f;
                _qbCooldown = threatClose ? Mathf.Min(minQb, 1.1f) : UnityEngine.Random.Range(minQb, maxQb);
                _qbSeq++;
                isQb = true;
                AC4VfxBank.SpawnQuickBoostBurst(transform.position + Vector3.up * 5f, -qbVec, _lo.colors.EyeColor, 1.15f);
                AC4SfxBank.PlayCue("se_booster", 3, transform.position, 0.72f, 1.0f, 35f, 900f, 0.1f);
            }
            else if (!isQb)
            {
                float obSpd = Mathf.Clamp((_specs != null ? _specs.obMaxSpeed : 420f) * (_diff >= AC4Difficulty.Raven ? 0.94f : (_diff == AC4Difficulty.Hard ? 0.80f : 0.65f)), 240f, 590f);
                float moveSpd = _usingOb
                    ? obSpd
                    : (_specs != null ? Mathf.Clamp(_specs.maxMoveSpeed * GetAggroSpeedMult(), 36f, 155f) : 60f * GetAggroSpeedMult());
                Vector3 wish = transform.TransformDirection(new Vector3(_usingOb ? strafeIn * 0.22f : strafeIn, 0f, _usingOb ? 1f : fwdIn)).normalized * moveSpd;
                _vel.x = Mathf.Lerp(_vel.x, wish.x, dt * (_diff >= AC4Difficulty.Raven ? 5.8f : 3.8f));
                _vel.z = Mathf.Lerp(_vel.z, wish.z, dt * (_diff >= AC4Difficulty.Raven ? 5.8f : 3.8f));
            }

            float wantRelY = target != null ? (target.transform.position.y + _preferredAlt - transform.position.y) : (_preferredAlt - alt);
            if (target != null && wantRelY > 10f && _res.ConsumeEN(2400f * dt))
                _vel.y = Mathf.MoveTowards(_vel.y, _diff >= AC4Difficulty.Raven ? 42f : 30f, dt * 60f);
            else if (grounded && _preferredAlt <= 1f)
                _vel.y = 0f;
            else
                _vel.y -= 24f * dt;

            transform.position += _vel * dt;
            float postY = SampleGroundY(transform.position);
            if (transform.position.y < postY)
            {
                transform.position = new Vector3(transform.position.x, postY, transform.position.z);
                _vel.y = 0f;
            }
            float curAlt = Mathf.Max(transform.position.y - postY, 0f);
            _unit.SetVelocityAndAlt(_vel, curAlt);

            _res.Tick(dt, false, !longApproach);

            // Keep EN topped up during long 8+ km cruise so enemy NEXT arrives with combat energy
            if (longApproach)
                _res.currentEN = Mathf.Max(_res.currentEN, _res.maxEN * 0.75f);

            // Assault Armor defense if player closes in aggressively on Hard/Raven
            if (_diff >= AC4Difficulty.Hard && target != null && dist < 95f && _aaCooldown <= 0f && _res.TryDischargeAssaultArmor(out float aaPow))
            {
                _aaCooldown = 14f;
                AC4VfxBank.SpawnAssaultArmorBlast(transform.position + Vector3.up * 5f, _lo.colors.EyeColor, 105f);
                AC4SfxBank.PlayCue("se_bombs", 5, transform.position, 0.9f, 1.0f, 35f, 900f, 0.1f);
                float falloff = Mathf.Clamp01(1f - dist / 105f * 0.6f);
                AC4Weapons.ApplyUnitAreaDamage(target, 0f, Mathf.Clamp(aaPow * 0.04f * falloff, 65f, 220f), 40f, 90f, _unit.persistentID);
            }

            if (_anim != null)
            {
                Vector3 localDir = transform.InverseTransformDirection(toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : transform.forward);
                _anim.aimPitchDeg = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.95f, 0.95f)) * Mathf.Rad2Deg;
                _anim.aimYawOffsetDeg = Mathf.DeltaAngle(_yawDeg, desiredYaw);
                Vector3 lv = transform.InverseTransformDirection(_vel);
                _anim.UpdateMovementAndParts(lv, new Vector2(_vel.x, _vel.z).magnitude / 60f, grounded, isQb, _qbDir, _usingOb, false, new Vector3(strafeIn, 0f, fwdIn), dt, yawStep / Mathf.Max(1e-4f, dt), justLanded, _qbSeq, true);
            }

            AC4SfxBank.SetLoop(
                gameObject, "ai_boost", "se_booster", _usingOb ? 13 : 10,
                !isQb && _vel.sqrMagnitude > 25f,
                targetVolume: _usingOb ? 0.62f : 0.45f, pitch: _usingOb ? 1.04f : 1.00f, fadeSpeed: 8f, is2D: false, minDist: 25f, maxDist: 650f, dopplerLevel: 0.12f);

            float maxCombatDist = _diff >= AC4Difficulty.Raven ? 3400f : 2700f;
            if (target != null && dist < maxCombatDist)
                TickAICombat(dt, target, dist);
        }

        private static bool IsBladePart(AC4PartDef p)
        {
            if (p?.subCategory == null) return false;
            string s = p.subCategory.ToUpperInvariant();
            return s.Contains("BLADE") || s.Contains("PILE") || p.weapon?.prog == "BLADE";
        }

        private static bool IsMissilePart(AC4PartDef p)
        {
            if (p?.weapon == null) return false;
            string s = (p.subCategory ?? "").ToUpperInvariant();
            return p.weapon.prog == "MIS" || s.Contains("MISSILE");
        }

        private static bool IsFlarePart(AC4PartDef p)
        {
            if (p?.weapon == null) return false;
            string s = (p.subCategory ?? "").ToUpperInvariant();
            return s.Contains("FLARE") || p.weapon.dispType == "FLARE";
        }

        private void EnsureWeaponProfilesCached()
        {
            if (_armR != null && _profArmR.Archetype == AC4WeaponArchetype.Unknown)
                _profArmR = AC4WeaponProfiles.Resolve(_armR, "arm_r");
            if (_armL != null && _profArmL.Archetype == AC4WeaponArchetype.Unknown)
                _profArmL = AC4WeaponProfiles.Resolve(_armL, "arm_l");
            if (_backR != null && _profBackR.Archetype == AC4WeaponArchetype.Unknown)
                _profBackR = AC4WeaponProfiles.Resolve(_backR, "back_r");
            if (_backL != null && _profBackL.Archetype == AC4WeaponArchetype.Unknown)
                _profBackL = AC4WeaponProfiles.Resolve(_backL, "back_l");
            if (_shoulder != null && _profShoulder.Archetype == AC4WeaponArchetype.Unknown)
                _profShoulder = AC4WeaponProfiles.Resolve(_shoulder, "shoulder");
        }

        private void TickAICombat(float dt, Unit target, float dist)
        {
            EnsureWeaponProfilesCached();
            Vector3 tgtPos = AC4FCS.GetTargetAimPoint(target);
            Vector3 tgtVel = AC4FCS.GetUnitVelocity(target) * GetLeadSkill();
            float mul = GetCooldownMultiplier();

            // 1. Continue active Back / Shoulder missile salvos (capped against global & per-AC live limits)
            TickMissileSalvo(ref _salvoBackR, ref _salvoBackRTimer, _backR, _profBackR, _h.backMuzzlesR, "back_r", true, target, dt);
            TickMissileSalvo(ref _salvoBackL, ref _salvoBackLTimer, _backL, _profBackL, _h.backMuzzlesL, "back_l", false, target, dt);
            TickMissileSalvo(ref _salvoShoulder, ref _salvoShoulderTimer, _shoulder, _profShoulder, _h.shoulderMuzzles, "shoulder", true, target, dt);

            // 2. Right Arm & Left Arm weapons with archetype cooldowns, ranges & damage
            TickArmSlot(ref _cdArmR, _armR, _profArmR, _h.muzzleR, "arm_r", true, target, dist, mul, tgtPos, tgtVel, dt);
            TickArmSlot(ref _cdArmL, _armL, _profArmL, _h.muzzleL, "arm_l", false, target, dist, mul, tgtPos, tgtVel, dt);

            // 3. Right Back & Left Back units (Missile cap + unique weapon cooldowns)
            TickBackOrShoulderSlot(ref _cdBackR, ref _salvoBackR, ref _salvoBackRTimer, _backR, _profBackR, _h.backMuzzlesR, "back_r", true, target, dist, mul, tgtPos, tgtVel, dt);
            TickBackOrShoulderSlot(ref _cdBackL, ref _salvoBackL, ref _salvoBackLTimer, _backL, _profBackL, _h.backMuzzlesL, "back_l", false, target, dist, mul, tgtPos, tgtVel, dt);

            // 4. Shoulder unit (Relation/AS missiles, Shock/Flash rockets, Buckshot, Mines)
            TickBackOrShoulderSlot(ref _cdShoulder, ref _salvoShoulder, ref _salvoShoulderTimer, _shoulder, _profShoulder, _h.shoulderMuzzles, "shoulder", true, target, dist, mul, tgtPos, tgtVel, dt);
        }

        private void TickArmSlot(
            ref float cd, AC4PartDef part, AC4WeaponProfile prof, List<Transform> muzzles,
            string slot, bool isRight, Unit target, float dist, float mul, Vector3 tgtPos, Vector3 tgtVel, float dt)
        {
            cd -= dt;
            if (cd > 0f || part?.weapon == null || prof.IsUtility || prof.IsFlare) return;

            if (prof.IsBlade || IsBladePart(part))
            {
                if (dist < 115f)
                {
                    cd = Mathf.Max(prof.AiCooldownMinSec, prof.CooldownSec) * mul;
                    ExecuteAIBlade(part, prof, isRight, target, dist);
                }
                else
                {
                    cd = 0.25f;
                }
                return;
            }

            if (prof.IsMissile)
            {
                if (!CanLaunchAiMissileNow() || HasActiveMissileSalvo() || dist < 140f)
                {
                    cd = 0.65f + UnityEngine.Random.Range(0f, 0.4f);
                    return;
                }
                cd = Mathf.Clamp(Mathf.Max(prof.CooldownSec, prof.AiCooldownMinSec) * mul, 3.2f, 9.0f);
                LaunchAIMissile(part, prof, muzzles, slot, isRight, target);
                return;
            }

            if (dist > prof.AiRangeMax + 450f)
            {
                cd = 0.35f;
                return;
            }

            float baseCd = prof.AiCooldownMinSec > 0f ? prof.AiCooldownMinSec : prof.CooldownSec;
            cd = Mathf.Clamp(baseCd * mul, 0.08f, 6.2f);
            FireAIWeapon(part, prof, muzzles, slot, isRight, tgtPos, tgtVel);
        }

        private void TickBackOrShoulderSlot(
            ref float cd, ref int salvoRem, ref float salvoTimer, AC4PartDef part, AC4WeaponProfile prof, List<Transform> muzzles,
            string slot, bool isRight, Unit target, float dist, float mul, Vector3 tgtPos, Vector3 tgtVel, float dt)
        {
            if (salvoRem > 0 || part?.weapon == null) return;
            cd -= dt;
            if (cd > 0f) return;

            if (prof.IsUtility || prof.IsFlare || IsFlarePart(part) || (part.subCategory ?? "").Contains("RADAR"))
            {
                cd = 6.0f;
                return;
            }

            if (prof.IsMissile || IsMissilePart(part))
            {
                if (HasActiveMissileSalvo() || !CanLaunchAiMissileNow() || dist < 180f || dist > prof.AiRangeMax)
                {
                    cd = 0.60f + UnityEngine.Random.Range(0f, 0.5f);
                    return;
                }

                int wantSalvo = _diff >= AC4Difficulty.Raven ? prof.AiSalvoCountRaven : prof.AiSalvoCountStandard;
                int roomGlobal = Mathf.Max(0, MaxGlobalEnemyMissiles() - AC4Projectile.LiveEnemyMissileCount);
                int roomSelf = Mathf.Max(0, MaxSelfLiveMissiles() - CountSelfLiveMissiles());
                int salvo = Mathf.Clamp(Mathf.Min(wantSalvo, Mathf.Min(roomGlobal, roomSelf)), 1, prof.IsHeavyMissile ? 1 : 2);

                salvoRem = salvo - 1;
                salvoTimer = Mathf.Clamp(prof.BurstIntervalSec > 0.05f ? prof.BurstIntervalSec : 0.22f, 0.14f, 0.30f);
                bool isShoulder = string.Equals(slot, "shoulder", StringComparison.OrdinalIgnoreCase);
                float minSlotCd = isShoulder ? Mathf.Max(prof.AiCooldownMinSec, 5.2f) : Mathf.Max(prof.AiCooldownMinSec, 4.2f);
                cd = Mathf.Clamp(Mathf.Max(prof.CooldownSec, minSlotCd) * mul, 3.8f, 11.5f);
                LaunchAIMissile(part, prof, muzzles, slot, isRight, target);
                return;
            }

            if (dist > prof.AiRangeMax + 450f)
            {
                cd = 0.45f;
                return;
            }

            float fireCd = prof.AiCooldownMinSec > 0f ? prof.AiCooldownMinSec : prof.CooldownSec;
            cd = Mathf.Clamp(fireCd * mul, 0.12f, 7.5f);
            FireAIWeapon(part, prof, muzzles, slot, isRight, tgtPos, tgtVel);
        }

        private void TickMissileSalvo(ref int remaining, ref float timer, AC4PartDef part, AC4WeaponProfile prof, List<Transform> muzzles, string slot, bool isRight, Unit target, float dt)
        {
            if (remaining <= 0 || part == null) return;
            timer -= dt;
            if (timer <= 0f)
            {
                if (CountSelfLiveMissiles() >= MaxSelfLiveMissiles() || AC4Projectile.LiveEnemyMissileCount >= MaxGlobalEnemyMissiles())
                {
                    remaining = 0;
                    return;
                }
                remaining--;
                timer = Mathf.Clamp(prof.BurstIntervalSec > 0.05f ? prof.BurstIntervalSec : 0.22f, 0.14f, 0.30f);
                LaunchAIMissile(part, prof, muzzles, slot, isRight, target);
            }
        }

        private void LaunchAIMissile(AC4PartDef part, AC4WeaponProfile prof, List<Transform> muzzles, string slot, bool isRight, Unit target)
        {
            if (target == null) return;
            if (AC4Projectile.LiveEnemyMissileCount >= MaxGlobalEnemyMissiles() || CountSelfLiveMissiles() >= MaxSelfLiveMissiles())
                return;

            _nextGlobalEnemyMissileAt = Time.unscaledTime + (_diff == AC4Difficulty.HeIsHim ? 0.18f : (_diff == AC4Difficulty.Raven ? 0.24f : (_diff == AC4Difficulty.Hard ? 0.30f : 0.42f)));

            Vector3 mPos = (muzzles != null && muzzles.Count > 0 && muzzles[0] != null)
                ? muzzles[UnityEngine.Random.Range(0, muzzles.Count)].position
                : (transform.position + Vector3.up * 7.5f + transform.right * (isRight ? 1.2f : -1.2f));
            Vector3 tgtPos = AC4FCS.GetTargetAimPoint(target);
            Vector3 toTgt = (tgtPos - mPos).normalized;
            Vector3 dir = prof.IsVerticalMissile
                ? (Vector3.up * 0.85f + toTgt * 0.35f).normalized
                : (toTgt + Vector3.up * 0.22f).normalized;
            var mGo = new GameObject($"AC4_AI_Missile_{part.name}");
            mGo.transform.position = mPos + dir;
            mGo.transform.rotation = Quaternion.LookRotation(dir);
            var mis = mGo.AddComponent<AC4Projectile>();
            float baseDmg = Mathf.Clamp(prof.Damage * GetDamageMultiplier() * 0.72f, 22f, 240f);
            float spd = Mathf.Clamp(prof.ProjectileSpeed > 1f ? prof.ProjectileSpeed * 0.90f : 185f, 130f, 340f);
            float maxSpd = Mathf.Clamp(prof.MissileMaxSpeed > spd ? prof.MissileMaxSpeed * 0.95f : spd * 1.35f, spd * 1.2f, 440f);
            float turnDeg = Mathf.Clamp(prof.HomingTurnDeg * (_diff >= AC4Difficulty.Raven ? 0.94f : 0.75f), 95f, 235f);
            float blastR = Mathf.Clamp(prof.BlastRadius, 14f, 44f);
            Color col = prof.IsKojima ? new Color(0.25f, 1f, 0.72f) : (prof.IsPlasma ? new Color(0.45f, 0.75f, 1f) : new Color(1f, 0.4f, 0.2f));
            mis.InitMissile(transform, target, dir * spd, maxSpd, turnDeg, baseDmg, blastR, col, _unit.persistentID, flareable: true, countAsEnemyMissile: true);
            _liveMissiles.Add(mis);
            _anim?.TriggerWeaponFire(slot, isRight, true, prof.IsKojima, 0.8f, AC4WeaponAnimKind.MissilePod);
            AC4SfxBank.PlayCue("se_weapon", part.weapon.shootSe > 0 ? part.weapon.shootSe : 5, mPos, 0.65f);
        }

        private void ExecuteAIBlade(AC4PartDef part, AC4WeaponProfile prof, bool isRight, Unit target, float dist)
        {
            Color c = (prof.IsKojima) ? new Color(0.25f, 1f, 0.72f) : _lo.colors.EyeColor;
            _anim?.TriggerBlade(isRight, prof.IsPileBunker);
            AC4VfxBank.SpawnBladeSlash(transform, Vector3.up * 5.2f + Vector3.forward * 2.5f, c, Mathf.Max(36f, prof.MaxRange), isRight);
            AC4SfxBank.PlayCue("se_weapon", 30, transform.position, 0.85f);
            if (target != null && dist < 56f)
            {
                float dmg = Mathf.Clamp(prof.Damage * GetDamageMultiplier() * 0.48f, 65f, 280f);
                AC4Weapons.ApplyUnitAreaDamage(target, 0f, dmg, dmg * 0.2f, Mathf.Max(45f, dmg * 0.45f), _unit.persistentID);
                AC4VfxBank.SpawnExplosion(target.transform.position + Vector3.up * 5f, 1.3f, c, Vector3.up, true);
            }
        }

        private void FireAIWeapon(AC4PartDef part, AC4WeaponProfile prof, List<Transform> muzzles, string slot, bool isRight, Vector3 tgtPos, Vector3 tgtVel)
        {
            var w = part.weapon;
            Vector3 mPos = (muzzles != null && muzzles.Count > 0 && muzzles[0] != null)
                ? muzzles[UnityEngine.Random.Range(0, muzzles.Count)].position
                : transform.position + Vector3.up * 5.5f + transform.right * (isRight ? 1.5f : -1.5f);

            bool isKoji = prof.IsKojima;
            bool isPlasma = prof.IsPlasma;
            bool isLaser = prof.IsLaserBeam;
            bool isRail = prof.IsRailgun;
            bool isExplosive = prof.IsExplosive;
            Color col = isKoji ? new Color(0.25f, 1f, 0.72f)
                      : (isPlasma ? new Color(0.45f, 0.75f, 1f)
                      : (isLaser ? new Color(1f, 0.35f, 0.45f)
                      : (isRail ? new Color(0.55f, 0.88f, 1f) : new Color(1f, 0.72f, 0.25f))));

            float dmgScale = GetDamageMultiplier() * 0.42f;
            float projSpd = Mathf.Clamp(prof.ProjectileSpeed > 1f ? prof.ProjectileSpeed : 750f, 360f, 2400f);
            float tLead = Mathf.Clamp(Vector3.Distance(mPos, tgtPos) / Mathf.Max(140f, projSpd), 0f, 2.0f);
            Vector3 leadPos = tgtPos + tgtVel * tLead;
            Vector3 baseDir = (leadPos - mPos).normalized;
            float spread = GetSpreadDeg();

            if (isKoji || isLaser)
            {
                float rng = Mathf.Max(1300f, prof.MaxRange * 0.85f);
                int beams = Mathf.Clamp(prof.PelletOrBeamCount, 1, 3);
                float dmg = Mathf.Clamp(prof.Damage * dmgScale, 16f, isKoji ? 220f : (isPlasma ? 175f : 155f));
                for (int b = 0; b < beams; b++)
                {
                    float fanDeg = beams == 1 ? 0f : (b - (beams - 1) * 0.5f) * 1.1f;
                    Vector3 dir = Quaternion.Euler(UnityEngine.Random.Range(-spread, spread), UnityEngine.Random.Range(-spread, spread) + fanDeg, 0f) * baseDir;
                    Vector3 end = mPos + dir * rng;
                    bool didHit = false;
                    Vector3 hitNorm = Vector3.up;
                    bool hitArmor = false;
                    if (Physics.Raycast(mPos + dir * 2f, dir, out RaycastHit hit, rng, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && !hit.collider.transform.IsChildOf(transform))
                    {
                        didHit = true;
                        end = hit.point;
                        hitNorm = hit.normal;
                        hitArmor = hit.collider.GetComponentInParent<IDamageable>() != null;
                        AC4Weapons.ApplyDamageToHit(hit.collider, end, dmg, isKoji ? dmg * 0.65f : (isPlasma ? dmg * 0.40f : 0f), 12f, _unit.persistentID);
                    }
                    if (isKoji)
                        AC4VfxBank.SpawnKojimaBlast(mPos, end, col, (part.subCategory ?? "").Contains("CANNON") || slot.StartsWith("back_", StringComparison.OrdinalIgnoreCase), didHit, hitNorm, hitArmor);
                    else if (isPlasma)
                        AC4VfxBank.SpawnPlasmaBlast(mPos, end, col, (part.subCategory ?? "").Contains("CANNON"), didHit, hitNorm, hitArmor);
                    else
                        AC4VfxBank.SpawnEnergyBeam(mPos, end, col, (part.subCategory ?? "").Contains("CANNON") ? 0.85f : 0.45f, 0.24f, didHit, hitNorm, hitArmor);
                }
            }
            else
            {
                int pellets = Mathf.Clamp(prof.PelletOrBeamCount, 1, 6);
                AC4VfxBank.SpawnMuzzleFlash(mPos, Quaternion.LookRotation(baseDir), col, isExplosive ? 1.25f : 0.85f, isRail);
                float dmg = Mathf.Clamp(prof.Damage * dmgScale, 8f, isExplosive || isRail ? 175f : 90f);
                float blastR = isExplosive ? Mathf.Clamp(prof.BlastRadius, 12f, 44f) : 0f;
                for (int i = 0; i < pellets; i++)
                {
                    float pSp = pellets > 1 ? spread + 1.8f : spread;
                    Vector3 dir = Quaternion.Euler(UnityEngine.Random.Range(-pSp, pSp), UnityEngine.Random.Range(-pSp, pSp), 0f) * baseDir;
                    var pGo = new GameObject("AC4_AI_Proj");
                    pGo.transform.position = mPos + dir * 1.5f;
                    pGo.transform.rotation = Quaternion.LookRotation(dir);
                    var proj = pGo.AddComponent<AC4Projectile>();
                    proj.InitKinetic(transform, dir * projSpd, dmg, 10f, blastR, col, isExplosive, 2.8f, part, _unit.persistentID);
                }
            }

            AC4WeaponAnimKind kind = slot.StartsWith("back_", StringComparison.OrdinalIgnoreCase)
                ? AC4WeaponAnimKind.BackCannon
                : (isRail || isExplosive ? AC4WeaponAnimKind.HeavyCannon : AC4WeaponAnimKind.RifleAuto);
            _anim?.TriggerWeaponFire(slot, isRight, isExplosive || isRail, isLaser, Mathf.Clamp(prof.CooldownSec, 0.12f, 1.5f), kind);
        }

        private float SampleGroundY(Vector3 pos)
        {
            int c = Physics.RaycastNonAlloc(pos + Vector3.up * 8f, Vector3.down, _groundHits, 1200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float y = Datum.LocalSeaY;
            for (int i = 0; i < c; i++)
            {
                var h = _groundHits[i];
                if (h.collider != null && !h.collider.transform.IsChildOf(transform) && h.point.y > y)
                    y = h.point.y;
            }
            return y;
        }
    }
}
