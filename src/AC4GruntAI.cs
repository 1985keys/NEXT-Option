using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Mirage;
using Newtonsoft.Json;
using NuclearOption.Networking;
using UnityEngine;

namespace ArmoredCore4NO
{
    [Serializable]
    public class AC4GruntDummySpec
    {
        public int refId;
        public int subId;
        public int parentBone;
        public float[] pos;
        public float[] dir;
    }

    [Serializable]
    public class AC4GruntSpec
    {
        public string id;
        public string name;
        public string role;
        public string moveKind;
        public float hp;
        public float speed;
        public float engageRange;
        public float fireRate;
        public float missileRate;
        public float damage;
        public string meshId;
        public float height;
        public float radius;
        public List<List<object>> muzzles = new List<List<object>>();
        public List<List<object>> missiles = new List<List<object>>();
        public List<List<object>> thrusters = new List<List<object>>();
    }

    public static class AC4GruntCatalog
    {
        public static List<AC4GruntSpec> Grunts { get; private set; } = new List<AC4GruntSpec>();

        public static void Load(string assetsDir)
        {
            Grunts.Clear();
            string path = Path.Combine(assetsDir, "grunt_catalog.json");
            if (!File.Exists(path))
            {
                AC4Plugin.Log?.LogWarning($"AC4 grunt_catalog.json missing at {path}");
                return;
            }
            try
            {
                Grunts = JsonConvert.DeserializeObject<List<AC4GruntSpec>>(File.ReadAllText(path)) ?? new List<AC4GruntSpec>();
                AC4Plugin.Log?.LogInfo($"AC4 GruntCatalog loaded: {Grunts.Count} AC4 Normal/MT classes.");
            }
            catch (Exception ex)
            {
                AC4Plugin.Log?.LogWarning($"AC4GruntCatalog parse error: {ex.Message}");
            }
        }
    }

    public class AC4GruntUnit : Unit, IRadarReturn
    {
        public static readonly List<AC4GruntUnit> ActiveGrunts = new List<AC4GruntUnit>(24);
        private static UnitDefinition _cachedGruntDef;

        public FactionHQ RecordedHQ { get; private set; }
        public Vector3 CurrentVelocity { get; private set; }
        public ArmorProperties GruntArmor { get; private set; }

        private GridSquare _gridSquare;
        private float _gridTimer;
        private bool _cleanedUp;

        public override void Awake() { }
        public override void OnEnable() { }

        private static UnitDefinition GetOrCreateDefinition()
        {
            if (_cachedGruntDef == null)
            {
                UnitDefinition donor = null;
                if (Encyclopedia.i?.vehicles != null)
                {
                    foreach (var v in Encyclopedia.i.vehicles)
                    {
                        if (v != null && v.mapIcon != null && v.mapIconSize > 0.1f)
                        {
                            donor = v;
                            if (v.captureStrength <= 0f) break;
                        }
                    }
                }
                _cachedGruntDef = ScriptableObject.CreateInstance<UnitDefinition>();
                _cachedGruntDef.name = "AC4_NORMAL_Definition";
                _cachedGruntDef.hideFlags = HideFlags.DontUnloadUnusedAsset;
                _cachedGruntDef.unitName = "AC4 NORMAL";
                _cachedGruntDef.bogeyName = "UNIDENTIFIED NORMAL";
                _cachedGruntDef.code = "NRML";
                _cachedGruntDef.jsonKey = "AC4_NORMAL";
                _cachedGruntDef.width = 5f;
                _cachedGruntDef.length = 5f;
                _cachedGruntDef.height = 7.5f;
                _cachedGruntDef.radarSize = 14f;
                _cachedGruntDef.visibleRange = 22000f;
                _cachedGruntDef.iconRange = 22000f;
                _cachedGruntDef.mapIconSize = 0.85f;
                _cachedGruntDef.mapOrient = true;
                _cachedGruntDef.captureStrength = 1.0f;
                _cachedGruntDef.captureDefense = 1.0f;
                _cachedGruntDef.value = 38f;
                _cachedGruntDef.armorTier = 1f;
                _cachedGruntDef.damageTolerance = 2f;
                _cachedGruntDef.mass = 9500f;
                _cachedGruntDef.typeIdentity = new TypeIdentity(0.85f, 0.75f, 0f, 0.25f, 0.1f);
                _cachedGruntDef.roleIdentity = new RoleIdentity { antiSurface = 0.75f, antiAir = 0.65f, antiMissile = 0.1f, antiRadar = 0.25f };
                if (donor != null)
                {
                    _cachedGruntDef.unitPrefab = donor.unitPrefab;
                    _cachedGruntDef.mapIcon = donor.mapIcon;
                    _cachedGruntDef.friendlyIcon = donor.friendlyIcon;
                    _cachedGruntDef.hostileIcon = donor.hostileIcon;
                }
            }
            if (Encyclopedia.i != null)
            {
                if (Encyclopedia.i.IndexLookup != null)
                {
                    var netDef = (INetworkDefinition)_cachedGruntDef;
                    int? curIdx = netDef.LookupIndex;
                    bool alreadyAtIdx = curIdx.HasValue
                        && curIdx.Value >= 0
                        && curIdx.Value < Encyclopedia.i.IndexLookup.Count
                        && ReferenceEquals(Encyclopedia.i.IndexLookup[curIdx.Value], _cachedGruntDef);
                    if (!alreadyAtIdx)
                    {
                        int existing = Encyclopedia.i.IndexLookup.IndexOf(_cachedGruntDef);
                        if (existing >= 0)
                        {
                            netDef.LookupIndex = existing;
                        }
                        else
                        {
                            int newIdx = Encyclopedia.i.IndexLookup.Count;
                            Encyclopedia.i.IndexLookup.Add(_cachedGruntDef);
                            netDef.LookupIndex = newIdx;
                        }
                    }
                }
                if (Encyclopedia.Lookup != null)
                {
                    Encyclopedia.Lookup["AC4_NORMAL"] = _cachedGruntDef;
                    Encyclopedia.Lookup[_cachedGruntDef.name] = _cachedGruntDef;
                }
                if (Encyclopedia.i.otherUnits != null && !Encyclopedia.i.otherUnits.Contains(_cachedGruntDef))
                    Encyclopedia.i.otherUnits.Add(_cachedGruntDef);
            }

            return _cachedGruntDef;
        }

        public void InitGrunt(string displayName, FactionHQ hq, float height, float radius)
        {
            var def = GetOrCreateDefinition();
            definition = def;
            unitName = displayName;
            UniqueName = "";
            persistentID = UnitRegistry.GetNextIndex();
            RecordedHQ = hq;
            MapHQ = hq;
            HQ = new NetworkBehaviorSyncvar(hq);
            var rbComp = GetComponent<Rigidbody>();
            if (rbComp != null)
                typeof(Unit).GetField("<rb>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(this, rbComp);

            disabled = false;
            unitState = UnitState.Active;
            RCS = def.radarSize;
            visibility = def.visibleRange;
            maxRadius = Mathf.Max(3.5f, radius);
            obstacleTop = Mathf.Max(5f, height);
            radarAlt = 10f;
            networked = false;
            GruntArmor = new ArmorProperties
            {
                pierceArmor = 28f,
                blastArmor = 240f,
                fireArmor = 18f,
                pierceTolerance = 6f,
                blastTolerance = 140f,
                fireTolerance = 6f
            };

            if (partLookup == null) partLookup = new List<UnitPart>(2);
            partLookup.Clear();
            var torsoProxy = new GameObject("AC4_GruntCore");
            torsoProxy.transform.SetParent(transform, false);
            torsoProxy.transform.localPosition = new Vector3(0f, Mathf.Max(2f, height * 0.55f), 0f);
            var up = torsoProxy.AddComponent<UnitPart>();
            up.parentUnit = this;
            up.rb = rbComp;
            up.hitPoints = 45f;
            partLookup.Add(up);

            try { AddIRSource(new IRSource(torsoProxy.transform, 1.8f, false)); } catch { }

            if (UnitRegistry.allUnits != null && persistentID.IsValid)
            {
                UnitRegistry.RegisterUnit(this, persistentID);
                if (UnitRegistry.TryGetPersistentUnit(persistentID, out var pu))
                {
                    pu.SetHQ(hq);
                    pu.unitName = displayName;
                }
                if (hq != null && NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active)
                    hq.RegisterFactionUnit(this);
                try
                {
                    if (DynamicMap.i != null)
                    {
                        if (hq != null && DynamicMap.i.HQ == hq)
                            hq.DisplayFactionUnit(persistentID);
                        else if (DynamicMap.i.HQ == null)
                            DynamicMap.i.AddIcon(persistentID);
                    }
                }
                catch { }
            }

            if (!ActiveGrunts.Contains(this))
                ActiveGrunts.Add(this);

            UpdatePresence();
        }

        public void SetVelAndAlt(Vector3 vel, float alt)
        {
            CurrentVelocity = vel;
            speed = vel.magnitude;
            radarAlt = Mathf.Max(alt + 4f, 6f);
        }

        private void UpdatePresence()
        {
            if (_cleanedUp || disabled || unitState != UnitState.Active) return;
            if (NetworkSceneSingleton<LevelInfo>.i != null)
                BattlefieldGrid.UpdateUnit(this, ref _gridSquare);
            // Friendly or spectator grunts show immediately; hostile grunts appear on map after detection.
            if (DynamicMap.i != null && persistentID.IsValid && !DynamicMap.TryGetMapIcon(this, out _))
            {
                if ((RecordedHQ != null && DynamicMap.i.HQ == RecordedHQ) || DynamicMap.i.HQ == null)
                    try { DynamicMap.i.AddIcon(persistentID); } catch { }
            }
        }

        private void Update()
        {
            if (_cleanedUp || disabled || Time.timeScale <= 0.001f) return;
            float dt = Time.deltaTime;
            _gridTimer -= dt;
            if (_gridTimer <= 0f)
            {
                _gridTimer = 0.35f;
                UpdatePresence();
            }
        }

        public float GetECMIntensity() => 0f;

        public float GetRadarReturn(Vector3 source, Radar radar, Unit emitter, float dist, float clutter, RadarParams radarParams, bool triggerWarning)
        {
            float baseSig = Mathf.Min(radarParams.maxRange / Mathf.Max(dist, 1f) * Mathf.Pow(Mathf.Max(RCS, 8f), 0.25f), radarParams.maxSignal);
            float net = baseSig - Mathf.Min(clutter, 6f) * radarParams.clutterFactor;
            return Mathf.Max(0f, net);
        }

        public void MarkRemoved()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;
            ActiveGrunts.Remove(this);
            try
            {
                _gridSquare?.units.Remove(this);
                _gridSquare = null;
                if (NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active && NetworkHQ != null)
                    NetworkHQ.RemoveFactionUnit(this);
                disabled = true;
                unitState = UnitState.Destroyed;
                UnitRegistry.UnregisterUnit(this);
                if (DynamicMap.TryGetMapIcon(this, out var mapIcon) && mapIcon != null && DynamicMap.i != null)
                    DynamicMap.i.RemoveIcon(mapIcon);
            }
            catch { }
        }

        protected override void OnDestroy()
        {
            MarkRemoved();
            try { base.OnDestroy(); } catch { }
        }
    }

    public class AC4GruntDamageReceiver : MonoBehaviour, IDamageable
    {
        public AC4GruntAI ai;
        public AC4GruntUnit unit;

        public void TakeDamage(float pierceDamage, float blastDamage, float amountAffected, float fireDamage, float impactDamage, PersistentID dealerID)
        {
            if (ai == null || unit == null || unit.disabled) return;
            var ap = unit.GruntArmor ?? new ArmorProperties { pierceArmor = 28f, blastArmor = 240f, fireArmor = 18f, pierceTolerance = 6f, blastTolerance = 140f, fireTolerance = 6f };
            float aff = Mathf.Clamp01(amountAffected);
            float pNet = pierceDamage > 0f ? Mathf.Max(pierceDamage - ap.pierceArmor, 0f) / Mathf.Max(ap.pierceTolerance, 1f) : 0f;
            float pChip = pierceDamage > 1f ? Mathf.Min(pierceDamage, ap.pierceArmor) * 0.04f : 0f;
            float bNet = blastDamage > 0f && aff > 0f ? Mathf.Max(blastDamage - ap.blastArmor, 0f) * aff / Mathf.Max(ap.blastTolerance, 1f) : 0f;
            float bChip = blastDamage > 3f && aff > 0f ? Mathf.Min(blastDamage, ap.blastArmor) * aff * 0.008f : 0f;
            float total = (pNet + pChip + bNet + bChip + fireDamage * 0.25f + impactDamage * 0.25f) * 32f;
            if (total <= 0.1f) return;

            if (dealerID.IsValid && dealerID != unit.persistentID)
                unit.RecordDamage(dealerID, total);
            ai.ApplyDamage(total);
        }

        public void ApplyDamage(float pierceDamage, float blastDamage, float fireDamage, float impactDamage)
            => TakeDamage(pierceDamage, blastDamage, 1f, fireDamage, impactDamage, PersistentID.None);

        public void TakeShockwave(Vector3 origin, float overpressure, float blastPower)
        {
            if (ai == null || overpressure < 40f) return;
            ai.ApplyDamage(Mathf.Clamp(overpressure * 0.18f, 0f, 600f));
        }

        public void Break(Vector3 velocity, Vector3 relativePos) { }
        public ArmorProperties GetArmorProperties() => unit?.GruntArmor ?? new ArmorProperties();
        public Unit GetUnit() => unit;
        public float GetMass() => 9.5f;
        public Transform GetTransform() => transform;
    }

    public static class AC4GruntManager
    {
        private static float _waveTimer = 18f;
        private static bool _spawningSquad;
        private static readonly List<AC4GruntSpec> _squadQueue = new List<AC4GruntSpec>(8);

        public static void ClearQueue() => _squadQueue.Clear();

        public static int MaxGruntsForDifficulty(AC4Difficulty diff) => diff switch
        {
            AC4Difficulty.Easy => 5,
            AC4Difficulty.Normal => 8,
            AC4Difficulty.Hard => 10,
            AC4Difficulty.Raven => 12,
            AC4Difficulty.HeIsHim => 14,
            _ => 8
        };

        public static void TickGruntRoll(float dt)
        {
            if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
            {
                _squadQueue.Clear();
                return;
            }
            if (!AC4Session.IsPiloting || AC4GarageUI.IsOpen || AC4Session.PlayerNext == null)
                return;
            if (AC4GruntCatalog.Grunts.Count == 0)
                return;

            _waveTimer -= dt;
            if (_waveTimer > 0f) return;

            AC4Difficulty diff = AC4EnemyManager.CurrentDifficulty;
            _waveTimer = diff switch
            {
                AC4Difficulty.Easy => 48f,
                AC4Difficulty.Normal => 36f,
                AC4Difficulty.Hard => 28f,
                AC4Difficulty.Raven => 24f,
                AC4Difficulty.HeIsHim => 20f,
                _ => 36f
            };

            if (_spawningSquad) return;
            int active = LiveGruntCount();
            int cap = MaxGruntsForDifficulty(diff);
            if (active >= cap) return;

            int want = Mathf.Min(cap - active, UnityEngine.Random.Range(3, diff >= AC4Difficulty.Hard ? 6 : 5));
            if (want <= 0) return;

            var co = AC4Plugin.StartManagedCoroutine(SpawnSquadCoroutine(want, diff));
            if (co != null)
                _spawningSquad = true;
        }

        private static int LiveGruntCount()
        {
            AC4GruntUnit.ActiveGrunts.RemoveAll(g => g == null || g.disabled || !g.gameObject.activeInHierarchy);
            return AC4GruntUnit.ActiveGrunts.Count;
        }

        private static IEnumerator SpawnSquadCoroutine(int count, AC4Difficulty diff)
        {
            _spawningSquad = true;
            try
            {
                if (AC4Session.PlayerNext == null || AC4GruntCatalog.Grunts.Count == 0) yield break;
                FactionHQ enemyHq = FindEnemyHQ();
                Vector3 center = AC4Session.PlayerNext.transform.position;
                float baseAng = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float baseDist = UnityEngine.Random.Range(3600f, 5800f);

                // Pick mixed authentic squad (e.g. lead Normal/Artillery + wingman Hover/Flyer/Scout)
                var leaderSpec = AC4GruntCatalog.Grunts[UnityEngine.Random.Range(0, AC4GruntCatalog.Grunts.Count)];
                int spawned = 0;

                for (int i = 0; i < count; i++)
                {
                    if (GameManager.gameState == GameState.Menu || AC4Session.PlayerNext == null)
                        yield break;

                    var spec = (i == 0 || UnityEngine.Random.value < 0.55f)
                        ? leaderSpec
                        : AC4GruntCatalog.Grunts[UnityEngine.Random.Range(0, AC4GruntCatalog.Grunts.Count)];

                    // Preload mesh bytes async so zero spawn frame freeze
                    var preload = AC4BinaryLoader.PreloadMeshBytesAsync(new[] { spec.meshId });
                    while (!preload.IsCompleted) yield return null;

                    float ang = baseAng + (i - count * 0.5f) * 0.08f;
                    float dist = baseDist + (i % 3) * 140f;
                    Vector3 spawnPos = center + new Vector3(Mathf.Cos(ang) * dist, 120f, Mathf.Sin(ang) * dist);
                    SpawnSingleGrunt(spec, enemyHq, spawnPos, center, diff);
                    spawned++;
                    yield return null;
                }

                if (spawned > 0)
                {
                    AC4VoiceManager.Play("enemy_grunt", 24f);
                    AC4Session.SetToast($"NORMAL SQUADRON DETECTED ({spawned}x {leaderSpec.name.ToUpperInvariant()})", 3.4f);
                }
            }
            finally
            {
                _spawningSquad = false;
            }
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

        private static void SpawnSingleGrunt(AC4GruntSpec spec, FactionHQ hq, Vector3 pos, Vector3 faceTarget, AC4Difficulty diff)
        {
            var mdl = AC4BinaryLoader.LoadMesh(spec.meshId);
            if (mdl == null) return;

            if (Physics.Raycast(pos + Vector3.up * 600f, Vector3.down, out RaycastHit hit, 2500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                pos.y = Mathf.Max(Datum.LocalSeaY + 1f, hit.point.y);
            else
                pos.y = Datum.LocalSeaY + 4f;

            if (spec.moveKind == "air") pos.y += UnityEngine.Random.Range(38f, 82f);
            else if (spec.moveKind == "hover") pos.y += 4.5f;

            var root = new GameObject($"AC4_GRUNT_{spec.id}");
            root.transform.position = pos;
            root.transform.LookAt(new Vector3(faceTarget.x, pos.y, faceTarget.z));

            var boneObjs = new Transform[mdl.bones.Count];
            var boneMap = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < mdl.bones.Count; i++)
            {
                var bd = mdl.bones[i];
                var bgo = new GameObject(bd.name);
                Transform par = (bd.parentIdx >= 0 && bd.parentIdx < i && boneObjs[bd.parentIdx] != null)
                    ? boneObjs[bd.parentIdx]
                    : root.transform;
                bgo.transform.SetParent(par, false);
                bgo.transform.localPosition = bd.restPos;
                bgo.transform.localRotation = bd.restRot;
                boneObjs[i] = bgo.transform;
                boneMap[bd.name] = bgo.transform;
            }

            foreach (var sm in mdl.submeshes)
            {
                Transform bPar = (sm.boneIdx >= 0 && sm.boneIdx < boneObjs.Length && boneObjs[sm.boneIdx] != null)
                    ? boneObjs[sm.boneIdx]
                    : root.transform;
                var smGo = new GameObject($"Sub_{sm.matName}");
                smGo.transform.SetParent(bPar, false);
                var mf = smGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sm.mesh;
                var mr = smGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = AC4Colorizer.GetMaterial(sm.texPrefix, sm.alphaBlend, null);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            var muzzles = new List<Transform>();
            var misPorts = new List<Transform>();
            var thrusters = new List<GameObject>();
            foreach (var d in mdl.dummies)
            {
                Transform bPar = (d.parentBone >= 0 && d.parentBone < boneObjs.Length && boneObjs[d.parentBone] != null)
                    ? boneObjs[d.parentBone]
                    : root.transform;
                if (d.refId >= 101 && d.refId <= 104)
                {
                    var mgo = new GameObject($"GruntMuzzle_{d.refId}");
                    mgo.transform.SetParent(bPar, false);
                    mgo.transform.localPosition = d.localPos;
                    mgo.transform.localRotation = d.localDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d.localDir) : Quaternion.identity;
                    muzzles.Add(mgo.transform);
                }
                else if (d.refId == 111 || d.refId == 112)
                {
                    var mgo = new GameObject($"GruntMissile_{d.refId}");
                    mgo.transform.SetParent(bPar, false);
                    mgo.transform.localPosition = d.localPos;
                    misPorts.Add(mgo.transform);
                }
                else if (d.refId == 31 || d.refId == 32 || d.refId == 33 || d.refId == 34 || d.refId == 51 || d.refId == 53)
                {
                    var plume = AC4VfxBank.CreateThrusterPlume(bPar, d.localPos, d.localDir.sqrMagnitude > 0.01f ? d.localDir : Vector3.back, new Color(1f, 0.62f, 0.25f), 0.65f);
                    if (plume != null)
                        thrusters.Add(plume);
                }
            }
            if (muzzles.Count == 0) muzzles.Add(root.transform);

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var bc = root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, Mathf.Max(2.2f, spec.height * 0.5f), 0f);
            bc.size = new Vector3(Mathf.Max(3.2f, spec.radius * 0.85f), Mathf.Max(4.2f, spec.height), Mathf.Max(3.2f, spec.radius * 0.85f));

            root.AddComponent<Mirage.NetworkIdentity>();
            var unit = root.AddComponent<AC4GruntUnit>();
            unit.InitGrunt(spec.name, hq, spec.height, spec.radius);

            var ai = root.AddComponent<AC4GruntAI>();
            ai.Init(spec, unit, boneMap, muzzles, misPorts, thrusters, diff);

            var recv = root.AddComponent<AC4GruntDamageReceiver>();
            recv.ai = ai;
            recv.unit = unit;
            unit.RegisterDamageable(recv);
        }
    }

    public class AC4GruntAI : MonoBehaviour
    {
        private AC4GruntSpec _spec;
        private AC4GruntUnit _unit;
        private Dictionary<string, Transform> _bones;
        private List<Transform> _muzzles;
        private List<Transform> _misPorts;
        private List<GameObject> _thrusters;
        private AC4Difficulty _diff;

        private float _hp;
        private float _yawDeg;
        private Vector3 _vel;
        private float _strafeSign = 1f;
        private float _strafeTimer = 3.5f;
        private float _gunCd;
        private float _misCd;
        private float _scanTimer;
        private Unit _target;
        private float _animTime;
        private int _muzzleIdx;
        private AC4AnimClip _clipIdle, _clipMove, _clipBoost;
        private static readonly List<Unit> _scanGrid = new List<Unit>(64);
        private static readonly RaycastHit[] _groundHits = new RaycastHit[12];

        public void Init(
            AC4GruntSpec spec, AC4GruntUnit unit, Dictionary<string, Transform> boneMap,
            List<Transform> muzzles, List<Transform> misPorts, List<GameObject> thrusters, AC4Difficulty diff)
        {
            _spec = spec;
            _unit = unit;
            _bones = boneMap;
            _muzzles = muzzles;
            _misPorts = misPorts;
            _thrusters = thrusters;
            _diff = diff;

            float hpScale = diff >= AC4Difficulty.Raven ? 1.35f : (diff == AC4Difficulty.Easy ? 0.75f : 1.0f);
            _hp = spec.hp * hpScale;
            _yawDeg = transform.eulerAngles.y;
            _gunCd = UnityEngine.Random.Range(0.8f, 2.2f);
            _misCd = spec.missileRate > 0f ? UnityEngine.Random.Range(3.5f, 8.5f) : 999f;

            _clipIdle = AC4AnimBank.GetGruntClip(spec.meshId, 0);
            _clipMove = AC4AnimBank.GetGruntClip(spec.meshId, 1) ?? _clipIdle;
            _clipBoost = AC4AnimBank.GetGruntClip(spec.meshId, 2) ?? _clipMove;
        }

        public void ApplyDamage(float dmg)
        {
            if (_hp <= 0f || _unit == null || _unit.disabled) return;
            _hp -= dmg;
        }

        private void Update()
        {
            if (_unit == null || _unit.disabled || Time.timeScale <= 0.001f) return;
            if (_hp <= 0f)
            {
                try { _unit.ReportKilled(); } catch { }
                _unit.MarkRemoved();
                AC4VfxBank.SpawnExplosion(transform.position + Vector3.up * (_spec.height * 0.5f), 2.1f, new Color(1f, 0.52f, 0.18f));
                AC4SfxBank.PlayCue("se_bombs", 4, transform.position, 0.75f);
                AC4SaveData.Current.credits += 18000;
                AC4SaveData.MarkDirty();
                AC4VoiceManager.Play("kill_grunt", 14f);
                Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;
            _scanTimer -= dt;
            if (_target == null || _target.disabled || _target.Networkdisabled || _scanTimer <= 0f)
            {
                _scanTimer = 1.2f;
                _target = PickHostileTarget();
            }

            _strafeTimer -= dt;
            if (_strafeTimer <= 0f)
            {
                _strafeSign = -_strafeSign;
                _strafeTimer = UnityEngine.Random.Range(2.4f, 4.8f);
            }

            Vector3 toTgt = _target != null ? (_target.transform.position - transform.position) : transform.forward * 400f;
            float dist = toTgt.magnitude;
            float wantYaw = Mathf.Atan2(toTgt.x, toTgt.z) * Mathf.Rad2Deg;
            float turnRate = _spec.moveKind == "air" ? 135f : 95f;
            _yawDeg = Mathf.MoveTowardsAngle(_yawDeg, wantYaw, turnRate * dt);
            transform.rotation = Quaternion.Euler(0f, _yawDeg, 0f);

            float prefDist = Mathf.Clamp(_spec.engageRange * 0.58f, 320f, 1100f);
            float fwdIn = dist > prefDist ? 1f : (dist < prefDist * 0.55f ? -0.4f : 0.25f);
            float strIn = _strafeSign * (_spec.moveKind == "air" ? 0.85f : 0.45f);
            Vector3 wish = transform.TransformDirection(new Vector3(strIn, 0f, fwdIn)).normalized * _spec.speed;
            _vel.x = Mathf.Lerp(_vel.x, wish.x, dt * 3.0f);
            _vel.z = Mathf.Lerp(_vel.z, wish.z, dt * 3.0f);

            float groundY = SampleGroundY(transform.position);
            if (_spec.moveKind == "air")
            {
                float wantY = Mathf.Max(groundY + 42f, (_target != null ? _target.transform.position.y + 18f : groundY + 48f));
                wantY = Mathf.Clamp(wantY, groundY + 28f, groundY + 115f);
                _vel.y = Mathf.Clamp((wantY - transform.position.y) * 1.4f, -24f, 28f);
            }
            else if (_spec.moveKind == "hover")
            {
                float wantY = groundY + 4.5f;
                _vel.y = Mathf.Clamp((wantY - transform.position.y) * 4.5f, -18f, 22f);
            }
            else
            {
                transform.position = new Vector3(transform.position.x, Mathf.Lerp(transform.position.y, groundY, Mathf.Min(1f, dt * 10f)), transform.position.z);
                _vel.y = 0f;
            }

            transform.position += _vel * dt;
            if (_spec.moveKind == "ground")
                transform.position = new Vector3(transform.position.x, SampleGroundY(transform.position), transform.position.z);
            else if (transform.position.y < groundY + 1.5f)
                transform.position = new Vector3(transform.position.x, groundY + 1.5f, transform.position.z);

            float curAlt = Mathf.Max(0f, transform.position.y - groundY);
            _unit.SetVelAndAlt(_vel, curAlt);

            bool moving = new Vector2(_vel.x, _vel.z).sqrMagnitude > 16f;
            bool boosting = _spec.moveKind != "ground" && moving;
            if (_thrusters != null)
            {
                for (int i = 0; i < _thrusters.Count; i++)
                    if (_thrusters[i] != null && _thrusters[i].activeSelf != boosting) _thrusters[i].SetActive(boosting);
            }

            AC4AnimClip clip = boosting ? _clipBoost : (moving ? _clipMove : _clipIdle);
            if (clip != null && _bones != null)
            {
                _animTime += dt * (moving ? 1.25f : 0.85f);
                foreach (var kv in _bones)
                {
                    if (kv.Value == null) continue;
                    clip.EvaluateBone(kv.Key, _animTime, true, out _, out Quaternion rot);
                    kv.Value.localRotation = rot;
                }
            }

            if (_target != null && dist <= _spec.engageRange)
            {
                _gunCd -= dt;
                if (_gunCd <= 0f)
                {
                    _gunCd = Mathf.Max(0.28f, 1f / Mathf.Max(0.2f, _spec.fireRate)) * (_diff == AC4Difficulty.Easy ? 1.5f : 1.0f);
                    FireGruntGun(_target);
                }

                if (_spec.missileRate > 0f && _misPorts.Count > 0 && dist > 220f)
                {
                    _misCd -= dt;
                    if (_misCd <= 0f)
                    {
                        _misCd = _spec.missileRate * (_diff >= AC4Difficulty.Hard ? 0.8f : 1.1f);
                        FireGruntMissile(_target);
                    }
                }
            }
        }

        private Unit PickHostileTarget()
        {
            if (AC4Session.PlayerUnit != null && AC4Session.IsTargetableHostile(AC4Session.PlayerUnit, _unit.RecordedHQ))
            {
                float dPlayer = (AC4Session.PlayerUnit.transform.position - transform.position).sqrMagnitude;
                if (dPlayer < 4500f * 4500f) return AC4Session.PlayerUnit;
            }
            List<Unit> pool = UnitRegistry.allUnits;
            if (NetworkSceneSingleton<LevelInfo>.i != null)
            {
                BattlefieldGrid.GetUnitsInRangeNonAlloc(transform.position.ToGlobalPosition(), 3600f, _scanGrid);
                pool = _scanGrid;
            }
            if (pool == null) return null;
            Unit best = null;
            float bestD = 3600f * 3600f;
            for (int i = 0; i < pool.Count; i++)
            {
                var u = pool[i];
                if (u == _unit || !AC4Session.IsTargetableHostile(u, _unit.RecordedHQ)) continue;
                float d = (u.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = u; }
            }
            if (pool == _scanGrid) _scanGrid.Clear();
            return best;
        }

        private void FireGruntGun(Unit target)
        {
            Transform muz = _muzzles[_muzzleIdx % _muzzles.Count];
            _muzzleIdx++;
            Vector3 mPos = muz != null ? muz.position : (transform.position + Vector3.up * (_spec.height * 0.6f));
            Vector3 tgtPos = AC4FCS.GetTargetAimPoint(target);
            Vector3 tgtVel = AC4FCS.GetUnitVelocity(target);
            float spd = _spec.role == "quad" || _spec.role == "artillery" ? 950f : 650f;
            float lead = Mathf.Clamp(Vector3.Distance(mPos, tgtPos) / spd, 0f, 1.8f);
            Vector3 dir = ((tgtPos + tgtVel * lead) - mPos).normalized;
            float spread = _diff >= AC4Difficulty.Hard ? 1.8f : 3.2f;
            dir = Quaternion.Euler(UnityEngine.Random.Range(-spread, spread), UnityEngine.Random.Range(-spread, spread), 0f) * dir;

            Color col = _spec.role == "artillery" ? new Color(0.55f, 0.85f, 1f) : new Color(1f, 0.72f, 0.28f);
            AC4VfxBank.SpawnMuzzleFlash(mPos, Quaternion.LookRotation(dir), col, 0.75f, false);
            var pGo = new GameObject("AC4_GruntProj");
            pGo.transform.position = mPos + dir * 1.4f;
            pGo.transform.rotation = Quaternion.LookRotation(dir);
            var proj = pGo.AddComponent<AC4Projectile>();
            proj.InitKinetic(transform, dir * spd, _spec.damage, 6f, _spec.role == "tread" ? 12f : 0f, col, _spec.role == "tread", 2.8f, null, _unit.persistentID);
            AC4SfxBank.PlayCue("se_weapon", 39, mPos, 0.45f, 1.0f, 25f, 650f);
        }

        private void FireGruntMissile(Unit target)
        {
            if (AC4Projectile.LiveEnemyMissileCount >= 14) return;
            Transform port = _misPorts[UnityEngine.Random.Range(0, _misPorts.Count)];
            Vector3 mPos = port != null ? port.position : (transform.position + Vector3.up * (_spec.height * 0.8f));
            Vector3 initDir = (transform.forward * 0.65f + Vector3.up * 0.75f).normalized;
            var mGo = new GameObject("AC4_GruntMissile");
            mGo.transform.position = mPos + initDir * 0.8f;
            mGo.transform.rotation = Quaternion.LookRotation(initDir);
            var mis = mGo.AddComponent<AC4Projectile>();
            mis.InitMissile(transform, target, initDir * 165f, 260f, 110f, 55f, 16f, new Color(1f, 0.55f, 0.2f), _unit.persistentID, flareable: true, countAsEnemyMissile: true);
            AC4SfxBank.PlayCue("se_weapon", 5, mPos, 0.55f, 1.0f, 25f, 700f);
        }

        private float SampleGroundY(Vector3 pos)
        {
            int c = Physics.RaycastNonAlloc(pos + Vector3.up * 12f, Vector3.down, _groundHits, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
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
