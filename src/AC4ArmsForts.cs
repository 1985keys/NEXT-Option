using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Mirage;
using Newtonsoft.Json;
using NuclearOption.Networking;
using RoadPathfinding;
using UnityEngine;

namespace ArmoredCore4NO
{
    public enum AC4AfMoveMode
    {
        Walker,
        AerialHover,
        AerialCruise,
        NavalSkim,
        GroundTrack,
        RoadTrain
    }

    public enum AC4AfWeaponKind
    {
        HeavyRailCannon,
        KojimaBeam,
        HeavyLaser,
        ArtilleryShell,
        VlsMissile,
        RotaryCiws,
        AssaultArmorPulse
    }

    public class AC4ArmsFortDef
    {
        public AC4ArmsFortKind Kind;
        public string Code;
        public string DisplayName;
        public string RootModelId;
        public float Scale;
        public float BaseTotalAP;
        public float MoveSpeed;
        public float CruiseAlt;
        public AC4AfMoveMode MoveMode;
        public AC4AfFactionRole DefaultFaction;
        public bool CannotSpawnAsPrimeva;
        public bool CannotSpawnAsBoscali;
        public bool GreatWallNextNukeOnly;
        public long CoamCost;
        public int KillBounty;
        public string SpawnVoiceKey;
        public string SubtitleText;
        public float RadarRadius;
        public string[] PreloadModels;
    }

    public static class AC4ArmsFortCatalog
    {
        public static Dictionary<string, AC4AfModelCatalogEntry> Models { get; private set; }
            = new Dictionary<string, AC4AfModelCatalogEntry>(StringComparer.OrdinalIgnoreCase);

        public static readonly AC4ArmsFortDef[] AllDefs =
        {
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.SpiritOfMotherwill,
                Code = "MOTHERWILL",
                DisplayName = "AF SPIRIT OF MOTHERWILL",
                RootModelId = "e4240",
                Scale = 0.62f,
                BaseTotalAP = 1550000f,
                MoveSpeed = 12f,
                CruiseAlt = 0f,
                MoveMode = AC4AfMoveMode.Walker,
                DefaultFaction = AC4AfFactionRole.Primeva,
                CannotSpawnAsBoscali = true,
                CoamCost = 38000000L,
                KillBounty = 5500000,
                SpawnVoiceKey = "af_spawn_generic",
                SubtitleText = "ARMS FORT SPIRIT OF MOTHERWILL CONFIRMED",
                RadarRadius = 260f,
                PreloadModels = new[] { "e4240", "e4241", "e4242", "e4245", "e4246", "e4247", "e4248", "e4249", "e4250", "e4259" }
            },
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.Answerer,
                Code = "ANSWERER",
                DisplayName = "AF ANSWERER",
                RootModelId = "e4140",
                Scale = 0.58f,
                BaseTotalAP = 1250000f,
                MoveSpeed = 24f,
                CruiseAlt = 520f,
                MoveMode = AC4AfMoveMode.AerialHover,
                DefaultFaction = AC4AfFactionRole.Boscali,
                CannotSpawnAsPrimeva = true,
                CoamCost = 42000000L,
                KillBounty = 5200000,
                SpawnVoiceKey = "af_spawn_aerial",
                SubtitleText = "ARMS FORT ANSWERER DEPLOYED AT HIGH ALTITUDE",
                RadarRadius = 240f,
                PreloadModels = new[] { "e4140", "e4141", "e4142", "e4145", "e4147", "e4148" }
            },
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.Stigro,
                Code = "STIGRO",
                DisplayName = "AF STIGRO",
                RootModelId = "e4220",
                Scale = 0.90f,
                BaseTotalAP = 680000f,
                MoveSpeed = 88f,
                CruiseAlt = 6f,
                MoveMode = AC4AfMoveMode.NavalSkim,
                DefaultFaction = AC4AfFactionRole.Boscali,
                CannotSpawnAsPrimeva = true,
                CoamCost = 28000000L,
                KillBounty = 3200000,
                SpawnVoiceKey = "af_spawn_generic",
                SubtitleText = "HIGH-SPEED ARMS FORT STIGRO CLOSING RAPIDLY",
                RadarRadius = 170f,
                PreloadModels = new[] { "e4220", "e4221", "e4223", "e4224", "e4225", "e4226", "e4227", "e4228", "e4229" }
            },
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.Cabracan,
                Code = "CABRACAN",
                DisplayName = "AF CABRACAN",
                RootModelId = "e4160",
                Scale = 0.72f,
                BaseTotalAP = 920000f,
                MoveSpeed = 16f,
                CruiseAlt = 0f,
                MoveMode = AC4AfMoveMode.GroundTrack,
                DefaultFaction = AC4AfFactionRole.NeutralEvil,
                CoamCost = 30000000L,
                KillBounty = 3800000,
                SpawnVoiceKey = "af_spawn_generic",
                SubtitleText = "HEAVY BASTION ARMS FORT CABRACAN DETECTED",
                RadarRadius = 185f,
                PreloadModels = new[] { "e4160", "e4161", "e4162", "e4163" }
            },
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.LandCrab,
                Code = "LAND CRAB",
                DisplayName = "AF LAND CRAB",
                RootModelId = "e4180",
                Scale = 0.85f,
                BaseTotalAP = 740000f,
                MoveSpeed = 20f,
                CruiseAlt = 0f,
                MoveMode = AC4AfMoveMode.Walker,
                DefaultFaction = AC4AfFactionRole.NeutralEvil,
                CoamCost = 25000000L,
                KillBounty = 2900000,
                SpawnVoiceKey = "af_spawn_generic",
                SubtitleText = "MOBILE CRAWLER ARMS FORT LAND CRAB SPOTTED",
                RadarRadius = 165f,
                PreloadModels = new[] { "e4180", "e4182", "e4183", "e4184" }
            },
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.SolDiosOrbit,
                Code = "SOL DIOS",
                DisplayName = "AF SOL DIOS ORBIT",
                RootModelId = "e4185",
                Scale = 0.85f,
                BaseTotalAP = 1020000f,
                MoveSpeed = 18f,
                CruiseAlt = 0f,
                MoveMode = AC4AfMoveMode.Walker,
                DefaultFaction = AC4AfFactionRole.Primeva,
                CannotSpawnAsBoscali = true,
                CoamCost = 34000000L,
                KillBounty = 4500000,
                SpawnVoiceKey = "af_spawn_sol_dios",
                SubtitleText = "SOL DIOS ORBIT CARRIER & KOJIMA ORBIT UNITS DETECTED",
                RadarRadius = 190f,
                PreloadModels = new[] { "e4185", "e4181", "e4182", "e4183", "e4184" }
            },
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.GreatWall,
                Code = "GREAT WALL",
                DisplayName = "AF GREAT WALL",
                RootModelId = "e4080",
                Scale = 0.28f,
                BaseTotalAP = 1350000f,
                MoveSpeed = 36f,
                CruiseAlt = 0f,
                MoveMode = AC4AfMoveMode.RoadTrain,
                DefaultFaction = AC4AfFactionRole.NeutralEvil,
                GreatWallNextNukeOnly = true,
                CoamCost = 45000000L,
                KillBounty = 5800000,
                SpawnVoiceKey = "af_spawn_wandering",
                SubtitleText = "WANDERING // ARMS FORT GREAT WALL ADVANCING ON ROAD NETWORK",
                RadarRadius = 210f,
                PreloadModels = new[] { "e4080", "e4081", "e4082", "e4083", "e4084", "e4085", "e4086" }
            },
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.Eclipse,
                Code = "ECLIPSE",
                DisplayName = "AF ECLIPSE",
                RootModelId = "e4200",
                Scale = 0.95f,
                BaseTotalAP = 640000f,
                MoveSpeed = 62f,
                CruiseAlt = 390f,
                MoveMode = AC4AfMoveMode.AerialCruise,
                DefaultFaction = AC4AfFactionRole.NeutralEvil,
                CoamCost = 26000000L,
                KillBounty = 3000000,
                SpawnVoiceKey = "af_spawn_aerial",
                SubtitleText = "AERIAL ARMS FORT ECLIPSE ENTERING AIRSPACE",
                RadarRadius = 160f,
                PreloadModels = new[] { "e4200" }
            },
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.Jet,
                Code = "JET",
                DisplayName = "AF JET",
                RootModelId = "e4100",
                Scale = 1.0f,
                BaseTotalAP = 580000f,
                MoveSpeed = 84f,
                CruiseAlt = 240f,
                MoveMode = AC4AfMoveMode.AerialCruise,
                DefaultFaction = AC4AfFactionRole.NeutralEvil,
                CoamCost = 25000000L,
                KillBounty = 2700000,
                SpawnVoiceKey = "af_spawn_aerial",
                SubtitleText = "ARMS FORT JET HIGH-SPEED BLADE CRUISER INBOUND",
                RadarRadius = 140f,
                PreloadModels = new[] { "e4100", "e4102", "e4105" }
            },
            new AC4ArmsFortDef
            {
                Kind = AC4ArmsFortKind.GigaBase,
                Code = "GIGA BASE",
                DisplayName = "AF GIGA BASE",
                RootModelId = "e4070",
                Scale = 0.95f,
                BaseTotalAP = 860000f,
                MoveSpeed = 14f,
                CruiseAlt = 0f,
                MoveMode = AC4AfMoveMode.GroundTrack,
                DefaultFaction = AC4AfFactionRole.NeutralEvil,
                CoamCost = 27000000L,
                KillBounty = 3600000,
                SpawnVoiceKey = "af_spawn_generic",
                SubtitleText = "ARMS FORT GIGA BASE HEAVY ARTILLERY FORTRESS DETECTED",
                RadarRadius = 175f,
                PreloadModels = new[] { "e4070", "e4071", "e4072", "e4073", "e4074", "e4075", "e4076" }
            }
        };

        public static AC4ArmsFortDef GetDef(AC4ArmsFortKind kind)
        {
            for (int i = 0; i < AllDefs.Length; i++)
                if (AllDefs[i].Kind == kind) return AllDefs[i];
            return AllDefs[0];
        }

        public static void Load(string assetsDir)
        {
            Models.Clear();
            string path = Path.Combine(assetsDir, "af_catalog.json");
            if (!File.Exists(path))
            {
                AC4Plugin.Log?.LogWarning($"AC4 af_catalog.json missing at {path}");
                return;
            }
            try
            {
                Models = JsonConvert.DeserializeObject<Dictionary<string, AC4AfModelCatalogEntry>>(File.ReadAllText(path))
                      ?? new Dictionary<string, AC4AfModelCatalogEntry>(StringComparer.OrdinalIgnoreCase);
                AC4Plugin.Log?.LogInfo($"AC4 ArmsFortCatalog loaded: {Models.Count} AF structural models & {AllDefs.Length} boss definitions.");
            }
            catch (Exception ex)
            {
                AC4Plugin.Log?.LogWarning($"AC4ArmsFortCatalog load error: {ex.Message}");
            }
        }
    }

    public class AC4AfSubPart
    {
        public string Id;
        public string DisplayName;
        public Transform Pivot;
        public Transform AimAnchor;
        public Vector3 LocalCenterOffset;
        public float HP;
        public float MaxHP;
        public float CoreShare;
        public bool IsVitalCore;
        public bool IsWeakpoint;
        public bool IsImmuneToConventional;
        public bool IsGreatWallReactor;
        public bool IsSolDiosOrbit;
        public bool OrbitOpen;
        public bool Destroyed;
        public float TargetPriorityBias = 1.0f;
        public readonly List<Renderer> BreakRenderers = new List<Renderer>();
        public readonly List<Collider> Colliders = new List<Collider>();
        public readonly List<AC4AfTurret> LinkedTurrets = new List<AC4AfTurret>();
        public UnitPart ProxyUnitPart;

        public Vector3 WorldAimPos => AimAnchor != null
            ? AimAnchor.position
            : (Pivot != null ? Pivot.TransformPoint(LocalCenterOffset) : Vector3.zero);
    }

    public class AC4AfTurret
    {
        public AC4AfSubPart SubPart;
        public Transform PivotY;
        public Transform PivotX;
        public readonly List<Transform> Muzzles = new List<Transform>();
        public AC4AfWeaponKind Kind;
        public float Cooldown;
        public float FireInterval = 3.2f;
        public float Range = 3500f;
        public float Damage = 42f;
        public float ProjSpeed = 680f;
        public float BlastRadius = 24f;
        public int BurstCount = 1;
        public int BurstRemaining;
        public float BurstTimer;
        public float BurstGap = 0.22f;
        public bool IsAntiAir = true;
        public bool AllowYawRotation = true;
        public bool Disabled => SubPart != null && SubPart.Destroyed;
    }

    public class AC4AfOrbitDrone
    {
        public GameObject Root;
        public AC4AfSubPart SubPart;
        public AC4AfTurret CannonTurret;
        public AC4AnimClip ClipIdle;
        public AC4AnimClip ClipOpen;
        public AC4AnimClip ClipFire;
        public Dictionary<string, Transform> Bones;
        public float AngleOffset;
        public float OrbitRadius = 260f;
        public float OrbitHeight = 145f;
        public float CycleTimer;
        public float AnimTime;
        public bool IsOpeningOrOpen;
        public bool VoicePlayedForCycle;
    }

    /// <summary>
    /// IDamageable collider receiver mounted directly on destructible AF subparts and hull sections.
    /// Enforces Great Wall Reactor conventional immunity (NEXT weapons &amp; nukes only) and Sol Dios shield multipliers.
    /// </summary>
    public class AC4AfDamageReceiver : MonoBehaviour, IDamageable
    {
        public AC4ArmsFortUnit AfUnit;
        public AC4AfSubPart SubPart;
        private static ArmorProperties _sharedAfArmor;
        private static float _lastImmuneVoiceAt = -100f;

        private static ArmorProperties GetSharedAfArmor()
        {
            return _sharedAfArmor ??= new ArmorProperties
            {
                pierceArmor = 28f,
                blastArmor = 260f,
                fireArmor = 22f,
                pierceTolerance = 10f,
                blastTolerance = 220f,
                fireTolerance = 10f
            };
        }

        public static bool IsNextGradeDealer(PersistentID dealerId)
        {
            if (!dealerId.IsValid)
                return AC4Session.IsPiloting && AC4Session.PlayerUnit != null;
            if (AC4Session.PlayerUnit != null && dealerId == AC4Session.PlayerUnitId)
                return true;
            for (int i = 0; i < AC4NextUnit.ActiveNextUnits.Count; i++)
            {
                var u = AC4NextUnit.ActiveNextUnits[i];
                if (u != null && u.persistentID == dealerId)
                    return true;
            }
            return false;
        }

        public void TakeAC4NextDamage(float nextDmg, float shred, Vector3 hitPos, PersistentID dealerId, bool hitMarker = true)
        {
            if (AfUnit == null || AfUnit.Networkdisabled || SubPart == null) return;
            if (SubPart.IsImmuneToConventional && !SubPart.IsGreatWallReactor)
            {
                // Armored train cars only absorb non-reactor hits lightly; direct hits on Reactor e4085 shred Great Wall!
                nextDmg *= 0.20f;
            }
            if (SubPart.IsSolDiosOrbit)
                nextDmg *= SubPart.OrbitOpen ? 2.6f : 0.24f;

            AfUnit.ApplySubPartDamage(SubPart, nextDmg, shred, hitPos, dealerId, isNextDamage: true, isNuclear: false, hitMarker);
        }

        public void TakeDamage(float pierceDamage, float blastDamage, float amountAffected, float fireDamage, float impactDamage, PersistentID dealerID)
        {
            if (AfUnit == null || AfUnit.Networkdisabled || SubPart == null) return;

            bool isNext = IsNextGradeDealer(dealerID);
            bool isNuclear = blastDamage >= 35000f;

            if (SubPart.IsImmuneToConventional && !isNext && !isNuclear)
            {
                NotifyConventionalDeflection(dealerID, transform.position);
                return;
            }

            float mult = isNext ? 1.0f : (isNuclear ? 1.0f : 0.72f);
            float noDmg = (pierceDamage * 1.10f + blastDamage * Mathf.Clamp01(amountAffected) * 0.42f + fireDamage * 0.80f + impactDamage * 0.60f) * mult;
            if (isNext)
                noDmg = Mathf.Max(noDmg, (pierceDamage + blastDamage + fireDamage * 0.5f) * 30f);
            else if (isNuclear)
                noDmg = Mathf.Clamp(blastDamage * 4.5f, 125000f, 520000f);
            else
                noDmg = Mathf.Clamp(noDmg * 11f, 16f, 16000f);

            if (SubPart.IsImmuneToConventional && !SubPart.IsGreatWallReactor && !isNuclear)
                noDmg *= 0.18f;

            if (SubPart.IsSolDiosOrbit)
                noDmg *= SubPart.OrbitOpen ? 2.5f : 0.22f;

            if (noDmg <= 0.1f) return;

            Vector3 hitPos = SubPart.WorldAimPos;
            AfUnit.ApplySubPartDamage(SubPart, noDmg, impactDamage * 8f, hitPos, dealerID, isNext, isNuclear, isNext && dealerID == AC4Session.PlayerUnitId);
        }

        public void ApplyDamage(float pierceDamage, float blastDamage, float fireDamage, float impactDamage)
        {
            TakeDamage(pierceDamage, blastDamage, 1f, fireDamage, impactDamage, PersistentID.None);
        }

        public void TakeShockwave(Vector3 origin, float overpressure, float blastPower)
        {
            if (AfUnit == null || AfUnit.Networkdisabled || SubPart == null) return;
            bool isNuclear = blastPower >= 35f || overpressure >= 35000f;
            if (SubPart.IsImmuneToConventional && !isNuclear)
                return;

            if (isNuclear)
            {
                float nucDmg = Mathf.Clamp(Mathf.Max(blastPower * blastPower * 65f, overpressure * 1.2f), 45000f, 340000f);
                AfUnit.ApplySubPartDamage(SubPart, nucDmg, overpressure, SubPart.WorldAimPos, PersistentID.None, false, isNuclear: true, hitMarker: true);
            }
        }

        private static void NotifyConventionalDeflection(PersistentID dealerID, Vector3 pos)
        {
            if (Time.unscaledTime - _lastImmuneVoiceAt > 12f)
            {
                _lastImmuneVoiceAt = Time.unscaledTime;
                AC4VfxBank.SpawnPaHitSpark(pos, new Color(0.28f, 1.0f, 0.75f), Vector3.up, false);
                AC4VoiceManager.Play("af_armor_immune", 12f, highPriority: true);
                if (AC4Session.IsPiloting)
                    AC4Session.SetToast("GREAT WALL ARMOR IMMUNE — ATTACK REACTOR CAR WITH NEXT WEAPONS OR NUKES!", 4.2f);
            }
        }

        public void Detach(Vector3 velocity, Vector3 angularVelocity) { }
        public ArmorProperties GetArmorProperties() => GetSharedAfArmor();
        public Unit GetUnit() => AfUnit;
        public Transform GetTransform() => transform;
        public float GetMass() => 4500f;
    }

    public class AC4ArmsFortUnit : Unit, IRadarReturn
    {
        public static readonly List<AC4ArmsFortUnit> ActiveAFs = new List<AC4ArmsFortUnit>(6);
        private static readonly Dictionary<AC4ArmsFortKind, UnitDefinition> _cachedAfDefs = new Dictionary<AC4ArmsFortKind, UnitDefinition>();

        public AC4ArmsFortDef Def { get; private set; }
        public AC4AfFactionRole FactionRole { get; private set; }
        public FactionHQ RecordedHQ { get; private set; }
        public Vector3 CurrentVelocity { get; private set; }
        public float CoreAP { get; private set; }
        public float MaxCoreAP { get; private set; }

        public readonly List<AC4AfSubPart> SubParts = new List<AC4AfSubPart>(32);
        public readonly List<AC4AfTurret> Turrets = new List<AC4AfTurret>(32);
        public readonly List<AC4AfOrbitDrone> OrbitDrones = new List<AC4AfOrbitDrone>(6);

        private GridSquare _gridSquare;
        private float _gridTimer;
        private bool _cleanedUp;

        public bool IsNeutralEvil => FactionRole == AC4AfFactionRole.NeutralEvil;
        public Airbase LinkedCarrierAirbase { get; set; }
        public Ship LinkedCarrierHost { get; set; }
        public override Airbase GetAirbase() => LinkedCarrierAirbase;

        public override void Awake() { }
        public override void OnEnable() { }

        public void InitArmsFort(AC4ArmsFortDef def, AC4AfFactionRole role, FactionHQ hq)
        {
            Def = def;
            FactionRole = role;
            RecordedHQ = role == AC4AfFactionRole.NeutralEvil ? null : hq;
            MapHQ = RecordedHQ;
            MaxCoreAP = def.BaseTotalAP;
            CoreAP = def.BaseTotalAP;

            var uDef = GetOrRegisterDef(def);
            definition = uDef;
            unitName = $"{def.DisplayName} [{RoleTag(role)}]";
            UniqueName = unitName;
            persistentID = UnitRegistry.GetNextIndex();
            HQ = role == AC4AfFactionRole.NeutralEvil ? default : new NetworkBehaviorSyncvar(RecordedHQ);

            var rbComp = GetComponent<Rigidbody>();
            if (rbComp != null)
            {
                typeof(Unit).GetField("<rb>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(this, rbComp);
            }

            disabled = false;
            unitState = UnitState.Active;
            RCS = 95f;
            visibility = 45000f;
            maxRadius = def.RadarRadius;
            obstacleTop = def.CruiseAlt > 10f ? def.CruiseAlt + 80f : 160f;
            radarAlt = Mathf.Max(def.CruiseAlt + 25f, 35f);
            networked = false;
            if (partLookup == null) partLookup = new List<UnitPart>(16);
            partLookup.Clear();

            try { AddIRSource(new IRSource(transform, 8.5f, false)); } catch { }

            if (UnitRegistry.allUnits != null && persistentID.IsValid)
            {
                UnitRegistry.RegisterUnit(this, persistentID);
                if (UnitRegistry.TryGetPersistentUnit(persistentID, out var pu))
                {
                    if (RecordedHQ != null) pu.SetHQ(RecordedHQ);
                    pu.unitName = unitName;
                }
                if (RecordedHQ != null && NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active)
                    RecordedHQ.RegisterFactionUnit(this);
                try
                {
                    if (DynamicMap.i != null)
                    {
                        if (RecordedHQ != null && DynamicMap.i.HQ == RecordedHQ)
                            RecordedHQ.DisplayFactionUnit(persistentID);
                        else if (DynamicMap.i.HQ == null)
                            DynamicMap.i.AddIcon(persistentID);
                    }
                }
                catch { }
            }

            if (!ActiveAFs.Contains(this))
                ActiveAFs.Add(this);
            UpdatePresence();
        }

        private static string RoleTag(AC4AfFactionRole r) => r switch
        {
            AC4AfFactionRole.Boscali => "BOSCALI",
            AC4AfFactionRole.Primeva => "PRIMEVA",
            _ => "ROGUE/WANDERING"
        };

        private static UnitDefinition GetOrRegisterDef(AC4ArmsFortDef def)
        {
            if (_cachedAfDefs.TryGetValue(def.Kind, out var cached) && cached != null)
                return cached;

            var ud = ScriptableObject.CreateInstance<UnitDefinition>();
            ud.name = $"AC4_AF_{def.Kind}";
            ud.hideFlags = HideFlags.DontUnloadUnusedAsset;
            ud.unitName = def.DisplayName;
            ud.bogeyName = $"UNIDENTIFIED {def.Code}";
            ud.code = def.Code;
            ud.jsonKey = $"AC4_AF_{def.Kind}";
            ud.width = def.RadarRadius * 0.7f;
            ud.length = def.RadarRadius;
            ud.height = def.CruiseAlt > 10f ? 85f : 110f;
            ud.mass = 950000f;
            ud.radarSize = 95f;
            ud.visibleRange = 45000f;
            ud.iconRange = 45000f;
            ud.iconSize = 2.4f;
            ud.mapIconSize = 2.6f;
            ud.mapOrient = true;
            ud.captureStrength = 8f;
            ud.captureDefense = 8f;
            ud.value = 1800f;
            // armorTier <= 1.2 ensures Nuclear Option AI jets, SAMs, tanks and ships actively engage Arms Forts!
            ud.armorTier = 1f;
            ud.damageTolerance = 12f;

            bool isAir = def.MoveMode == AC4AfMoveMode.AerialHover || def.MoveMode == AC4AfMoveMode.AerialCruise;
            ud.typeIdentity = new TypeIdentity(isAir ? 1f : 0.35f, isAir ? 0.35f : 1f, 0f, 0.9f, 1.0f);
            ud.roleIdentity = new RoleIdentity { antiSurface = 1f, antiAir = 0.95f, antiMissile = 0.75f, antiRadar = 0.85f };

            if (Encyclopedia.i != null)
            {
                if (Encyclopedia.i.vehicles != null)
                {
                    foreach (var v in Encyclopedia.i.vehicles)
                    {
                        if (v != null && v.mapIcon != null && v.mapIconSize > 0.1f)
                        {
                            ud.unitPrefab = v.unitPrefab;
                            ud.mapIcon = v.mapIcon;
                            ud.friendlyIcon = v.friendlyIcon;
                            ud.hostileIcon = v.hostileIcon;
                            break;
                        }
                    }
                    if (ud.mapIcon == null)
                    {
                        foreach (var v in Encyclopedia.i.vehicles)
                        {
                            if (v != null && v.mapIcon != null)
                            {
                                ud.unitPrefab = v.unitPrefab;
                                ud.mapIcon = v.mapIcon;
                                ud.friendlyIcon = v.friendlyIcon;
                                ud.hostileIcon = v.hostileIcon;
                                break;
                            }
                        }
                    }
                }
                if (Encyclopedia.i.IndexLookup != null)
                {
                    var netDef = (INetworkDefinition)ud;
                    int idx = Encyclopedia.i.IndexLookup.Count;
                    Encyclopedia.i.IndexLookup.Add(ud);
                    netDef.LookupIndex = idx;
                }
                if (Encyclopedia.Lookup != null)
                {
                    Encyclopedia.Lookup[ud.jsonKey] = ud;
                    Encyclopedia.Lookup[ud.name] = ud;
                }
                if (Encyclopedia.i.otherUnits != null && !Encyclopedia.i.otherUnits.Contains(ud))
                    Encyclopedia.i.otherUnits.Add(ud);
            }

            _cachedAfDefs[def.Kind] = ud;
            return ud;
        }

        public void SetVelAndAlt(Vector3 vel, float alt)
        {
            CurrentVelocity = vel;
            speed = vel.magnitude;
            radarAlt = Mathf.Max(alt + 12f, 18f);
        }

        public Vector3 GetBestSubPartAimPoint(Vector3 fromPos, bool playerFriendlyHint = false)
        {
            AC4AfSubPart best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < SubParts.Count; i++)
            {
                var sp = SubParts[i];
                if (sp == null || sp.Destroyed) continue;
                Vector3 wp = sp.WorldAimPos;
                float dist = Mathf.Max(40f, Vector3.Distance(fromPos, wp));
                float bias = sp.TargetPriorityBias;
                if (sp.IsGreatWallReactor) bias *= 6.5f;
                else if (sp.IsSolDiosOrbit) bias *= (sp.OrbitOpen ? 4.2f : 0.75f);
                else if (sp.IsWeakpoint) bias *= 2.4f;
                else if (sp.IsVitalCore) bias *= 1.8f;

                float sc = (bias * 1800f) / dist;
                if (sc > bestScore)
                {
                    bestScore = sc;
                    best = sp;
                }
            }
            if (best != null) return best.WorldAimPos;
            return transform.position + Vector3.up * (Def != null && Def.CruiseAlt > 10f ? 22f : 42f);
        }

        public AC4AfDamageReceiver GetBestDamageReceiverNear(Vector3 pos)
        {
            AC4AfDamageReceiver best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < SubParts.Count; i++)
            {
                var sp = SubParts[i];
                if (sp == null || sp.Destroyed || sp.Colliders.Count == 0) continue;
                float d = (sp.WorldAimPos - pos).sqrMagnitude;
                if (d < bestD)
                {
                    var r = sp.Colliders[0].GetComponent<AC4AfDamageReceiver>();
                    if (r != null) { bestD = d; best = r; }
                }
            }
            return best ?? GetComponentInChildren<AC4AfDamageReceiver>();
        }

        public void ApplySubPartDamage(AC4AfSubPart sp, float dmg, float shred, Vector3 hitPos, PersistentID dealerId, bool isNextDamage, bool isNuclear, bool hitMarker)
        {
            if (disabled || _cleanedUp || sp == null || sp.Destroyed) return;
            if (dealerId.IsValid)
                RecordDamage(dealerId, Mathf.Clamp(dmg * 0.01f, 0.1f, 120f));

            float applied = Mathf.Max(0f, dmg);
            sp.HP -= applied;
            float coreLeak = sp.IsVitalCore ? applied * 0.58f : applied * Mathf.Clamp(sp.CoreShare, 0.06f, 0.36f);
            CoreAP = Mathf.Max(1f, CoreAP - coreLeak);

            if (hitMarker)
                AC4HUD.NotifyHitMarker(applied >= 450f || sp.HP <= 0f);

            if (sp.HP <= 0f && !sp.Destroyed)
            {
                OnSubPartDestroyed(sp, hitPos);
            }
        }

        private void OnSubPartDestroyed(AC4AfSubPart sp, Vector3 hitPos)
        {
            sp.Destroyed = true;
            sp.HP = 0f;

            for (int i = 0; i < sp.BreakRenderers.Count; i++)
            {
                if (sp.BreakRenderers[i] != null)
                    sp.BreakRenderers[i].enabled = false;
            }
            for (int i = 0; i < sp.LinkedTurrets.Count; i++)
            {
                var t = sp.LinkedTurrets[i];
                if (t != null) t.BurstRemaining = 0;
            }

            Vector3 blastPos = sp.WorldAimPos != Vector3.zero ? sp.WorldAimPos : hitPos;
            AC4VfxBank.SpawnExplosion(blastPos, 3.6f, new Color(1f, 0.48f, 0.16f), Vector3.up, true);
            AC4SfxBank.PlayCue("se_bombs", 5, blastPos, 0.95f);

            float pctDrop = Mathf.Min(MaxCoreAP * 0.18f, Mathf.Max(MaxCoreAP * Mathf.Clamp(sp.CoreShare, 0.04f, 0.20f), sp.MaxHP * 0.42f));
            CoreAP = Mathf.Max(0f, CoreAP - pctDrop);

            bool allCriticalDown = CheckAllSubPartsDown();
            if (sp.IsGreatWallReactor || (sp.IsVitalCore && CoreAP <= MaxCoreAP * 0.04f) || allCriticalDown)
            {
                CoreAP = 0f;
                AC4ArmsFortManager.LastDestroyedPartHud = $"{Def?.Code}: {sp.DisplayName} CRITICAL BREACH";
                return;
            }

            long partBounty = sp.IsVitalCore || sp.IsSolDiosOrbit ? 180000L : 65000L;
            if (!AC4Session.IsSelfOrAlly(this))
            {
                AC4SaveData.Current.credits += partBounty;
                AC4SaveData.MarkDirty();
            }

            AC4VoiceManager.Play(sp.IsWeakpoint || sp.IsSolDiosOrbit ? "af_weakpoint" : "af_part_break", 10f, highPriority: true);
            AC4Session.SetToast($"PART DESTROYED: {sp.DisplayName} (+{partBounty:N0} COAM)", 3.2f);
            AC4ArmsFortManager.LastDestroyedPartHud = $"{sp.DisplayName} DESTROYED";
        }

        private bool CheckAllSubPartsDown()
        {
            if (Def != null && Def.Kind == AC4ArmsFortKind.SolDiosOrbit)
            {
                int aliveOrbits = 0;
                int aliveCarrierParts = 0;
                for (int i = 0; i < SubParts.Count; i++)
                {
                    var p = SubParts[i];
                    if (p == null || p.Destroyed) continue;
                    if (p.IsSolDiosOrbit) aliveOrbits++;
                    else aliveCarrierParts++;
                }
                return aliveOrbits == 0 && aliveCarrierParts == 0;
            }

            int vitalAlive = 0;
            int totalAlive = 0;
            bool hasVitalDefined = false;
            for (int i = 0; i < SubParts.Count; i++)
            {
                var p = SubParts[i];
                if (p == null) continue;
                if (p.IsVitalCore) hasVitalDefined = true;
                if (!p.Destroyed)
                {
                    totalAlive++;
                    if (p.IsVitalCore) vitalAlive++;
                }
            }
            if (totalAlive == 0) return true;
            return hasVitalDefined && vitalAlive == 0 && CoreAP <= MaxCoreAP * 0.25f;
        }

        private void UpdatePresence()
        {
            if (_cleanedUp || disabled || unitState != UnitState.Active) return;
            if (NetworkSceneSingleton<LevelInfo>.i != null)
                BattlefieldGrid.UpdateUnit(this, ref _gridSquare);
            // Friendly or spectator units are shown immediately; hostile AFs appear after detection via TargetDetector / Radar.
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
                _gridTimer = 0.4f;
                UpdatePresence();
            }
            // Drain any damage dealt to non-collider UnitPart proxies (e.g. vanilla missile proximity fuse)
            for (int i = 0; i < SubParts.Count; i++)
            {
                var sp = SubParts[i];
                if (sp == null || sp.Destroyed || sp.ProxyUnitPart == null) continue;
                float delta = 999999f - sp.ProxyUnitPart.hitPoints;
                if (delta > 0.1f)
                {
                    sp.ProxyUnitPart.hitPoints = 999999f;
                    if (!sp.IsImmuneToConventional)
                        ApplySubPartDamage(sp, delta * 24f, delta * 8f, sp.WorldAimPos, PersistentID.None, false, false, false);
                }
            }
        }

        public float GetECMIntensity() => (Def != null && (Def.Kind == AC4ArmsFortKind.Eclipse || Def.Kind == AC4ArmsFortKind.Answerer)) ? 0.35f : 0f;

        public float GetRadarReturn(Vector3 source, Radar radar, Unit emitter, float dist, float clutter, RadarParams radarParams, bool triggerWarning)
        {
            float baseSig = Mathf.Min(radarParams.maxRange / Mathf.Max(dist, 1f) * Mathf.Pow(Mathf.Max(RCS, 45f), 0.25f), radarParams.maxSignal);
            float net = baseSig - Mathf.Min(clutter, 6f) * radarParams.clutterFactor;
            return Mathf.Max(0f, net - GetECMIntensity());
        }

        public void MarkKilledOrRemoved()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;
            ActiveAFs.Remove(this);
            try
            {
                _gridSquare?.units.Remove(this);
                _gridSquare = null;
                if (LinkedCarrierAirbase != null)
                {
                    try { RecordedHQ?.RemoveAirbase(LinkedCarrierAirbase); } catch { }
                    try { LinkedCarrierAirbase.SetDisabled(true); } catch { }
                }
                if (LinkedCarrierHost != null)
                {
                    try
                    {
                        if (NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active)
                            LinkedCarrierHost.Networkdisabled = true;
                    }
                    catch { }
                    try { Destroy(LinkedCarrierHost.gameObject, 0.25f); } catch { }
                }
                LinkedCarrierAirbase = null;
                LinkedCarrierHost = null;
                try { SceneSingleton<DynamicMap>.i?.RefreshAirbases(); } catch { }
                if (NetworkManagerNuclearOption.i != null && NetworkManagerNuclearOption.i.Server.Active && RecordedHQ != null)
                    RecordedHQ.RemoveFactionUnit(this);
                disabled = true;
                unitState = UnitState.Destroyed;
                UnitRegistry.UnregisterUnit(this);
                if (DynamicMap.TryGetMapIcon(this, out var icon) && icon != null && DynamicMap.i != null)
                    DynamicMap.i.RemoveIcon(icon);
            }
            catch { }
        }

        protected override void OnDestroy()
        {
            MarkKilledOrRemoved();
            try { base.OnDestroy(); } catch { }
        }
    }

    public class AC4ArmsFortAI : MonoBehaviour
    {
        private AC4ArmsFortDef _def;
        private AC4ArmsFortUnit _unit;
        private AC4AfFactionRole _role;
        private readonly Dictionary<string, Transform> _rootBones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        private AC4AnimClip _mainAnim;
        private AC4AnimClip _runwayAnimOpen;
        private AC4AnimClip _runwayAnimSpread;
        private float _mainAnimT;
        private float _runwayDeployT;

        // Great Wall articulated train state (exact 1100.0 FLVER unit car-to-car spacing from m360.msb)
        private static readonly float[] GwCarModelOffsets = { 0f, 1100f, 2200f, 3300f, 4400f, 5500f };
        private readonly List<Transform> _trainCarRoots = new List<Transform>(8);
        private readonly List<(Transform frontBogie, Transform couplerBogie)> _trainCarBogies = new List<(Transform, Transform)>(8);
        private readonly List<Vector3> _roadWaypoints = new List<Vector3>(256);
        private readonly List<Vector3> _trainTrail = new List<Vector3>(1024);
        private int _roadIdx;
        private Vector3 _vel;
        private float _yawDeg;

        private Unit _primaryTarget;
        private float _scanTimer;
        private float _maulTimer;
        private float _aaWaveTimer = 18f;
        private float _aaTelegraphTimer;
        private float _introHoldFireTimer = 5.6f;
        private float _smokeTimer;
        private readonly List<Unit> _scanPool = new List<Unit>(128);
        private readonly RaycastHit[] _groundHits = new RaycastHit[16];
        private static readonly Collider[] _splashHits = new Collider[48];
        private static readonly HashSet<Unit> _splashUnitDedup = new HashSet<Unit>();

        public Vector3 GetTrainMidPoint()
        {
            if (_trainCarRoots.Count == 0) return transform.position;
            Transform midCar = _trainCarRoots[Mathf.Min(2, _trainCarRoots.Count - 1)];
            return midCar != null ? midCar.position : transform.position;
        }

        public Vector3 GetTrainHeadPoint()
        {
            if (_trainCarRoots.Count == 0) return transform.position;
            return _trainCarRoots[0] != null ? _trainCarRoots[0].position : transform.position;
        }

        public void Init(AC4ArmsFortDef def, AC4ArmsFortUnit unit, AC4AfFactionRole role, Vector3 startPos, float startYawDeg, List<Vector3> roadPath = null)
        {
            _def = def;
            _unit = unit;
            _role = role;
            _yawDeg = startYawDeg;

            if (roadPath != null && roadPath.Count >= 4)
            {
                _roadWaypoints.AddRange(roadPath);
                BuildInitialTrainTrail();
            }

            if (def.MoveMode == AC4AfMoveMode.RoadTrain)
                BuildGreatWallTrain(startPos, startYawDeg);
            else
                BuildStandardArmsFort(startPos, startYawDeg);
        }

        private void BuildInitialTrainTrail()
        {
            _trainTrail.Clear();
            // Lay out dense breadcrumb samples behind waypoint 0 covering the full 1.8km 6-car train
            Vector3 p0 = _roadWaypoints[0];
            Vector3 fwd = (_roadWaypoints[1] - p0).normalized;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            for (int k = 140; k >= 0; k--)
                _trainTrail.Add(p0 - fwd * (k * 16f));
            _roadIdx = 1;
        }

        private float GetGreatWallCarDistance(int carIndex)
        {
            int clamped = Mathf.Clamp(carIndex, 0, GwCarModelOffsets.Length - 1);
            return GwCarModelOffsets[clamped] * _def.Scale;
        }

        private void BuildStandardArmsFort(Vector3 pos, float yawDeg)
        {
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            float s = _def.Scale;

            var modelHolder = new GameObject($"AF_Hull_{_def.RootModelId}");
            modelHolder.transform.SetParent(transform, false);
            modelHolder.transform.localScale = Vector3.one * s;

            var rootSubs = SpawnFlverModel($"af_{_def.RootModelId}", modelHolder.transform, _rootBones, out var rootDummies, out _, addSurfaceColliders: true);
            _mainAnim = AC4AnimBank.GetAFClipByOrdinal($"af_{_def.RootModelId}", 1)
                     ?? AC4AnimBank.GetAFClipByOrdinal($"af_{_def.RootModelId}", 0);
            if (_def.Kind == AC4ArmsFortKind.SpiritOfMotherwill)
            {
                _mainAnim = AC4AnimBank.GetAFClip("af_e4240", 2) ?? _mainAnim;
                _runwayAnimOpen = AC4AnimBank.GetAFClip("af_e4240", 225);
                _runwayAnimSpread = AC4AnimBank.GetAFClip("af_e4240", 226);
                _runwayDeployT = 0f;
            }

            BuildSubPartsAndTurretsForAF(modelHolder.transform, rootDummies, s);

            // Spawn autonomous Sol Dios Orbit spheres if carrier is SolDiosOrbit
            if (_def.Kind == AC4ArmsFortKind.SolDiosOrbit)
                SpawnSolDiosOrbitDrones(pos);

            // Fallback guarantee: always ensure at least 1 destructible hull/core subpart exists
            if (_unit.SubParts.Count == 0)
            {
                CreateFallbackHullPart(modelHolder.transform, $"{_def.Code} MAIN HULL", _def.BaseTotalAP, true, false);
            }

            if (_def.Kind == AC4ArmsFortKind.SpiritOfMotherwill && _unit.RecordedHQ != null)
                SetupMotherwillCarrierAirbase(modelHolder.transform);
        }

        private static void SetFieldValue(object target, string fieldName, object value)
        {
            if (target == null) return;
            var fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            fi?.SetValue(target, value);
        }

        private static Vector3 SnapLocalToShipDeck(Transform boneT, float localX, float localZ, float fallbackY)
        {
            if (boneT == null) return new Vector3(localX, fallbackY, localZ);
            Vector3 hi = boneT.TransformPoint(new Vector3(localX, 28f, localZ));
            Vector3 lo = boneT.TransformPoint(new Vector3(localX, -28f, localZ));
            if (Physics.Linecast(hi, lo, out RaycastHit hit, (int)PhysicsLayers.ShipsMask))
                return boneT.InverseTransformPoint(hit.point) + new Vector3(0f, 0.25f, 0f);
            return new Vector3(localX, fallbackY, localZ);
        }

        private void SetupMotherwillCarrierAirbase(Transform hullT)
        {
            if (NetworkManagerNuclearOption.i == null || !NetworkManagerNuclearOption.i.Server.Active)
                return;
            if (Encyclopedia.i == null || Encyclopedia.i.ships == null || _unit.RecordedHQ == null)
                return;

            ShipDefinition carrierDef = null;
            foreach (var sd in Encyclopedia.i.ships)
            {
                if (sd != null && sd.unitPrefab != null && sd.unitPrefab.GetComponent<Airbase>() != null)
                {
                    carrierDef = sd;
                    if (sd.unitName != null && (sd.unitName.IndexOf("Hyperion", StringComparison.OrdinalIgnoreCase) >= 0
                                             || sd.unitName.IndexOf("Annex", StringComparison.OrdinalIgnoreCase) >= 0))
                        break;
                }
            }
            if (carrierDef == null || carrierDef.unitPrefab == null)
                return;

            _rootBones.TryGetValue("kanpan_01", out var kan1);
            _rootBones.TryGetValue("kanpan_06", out var kan6);
            Transform bowDeck = kan1 != null ? kan1 : hullT;
            Transform sternDeck = kan6 != null ? kan6 : hullT;

            Vector3 selLocal = SnapLocalToShipDeck(bowDeck, 82f, kan1 != null ? 410f : 650f, kan1 != null ? 5.0f : 388.6f);
            var anchorGo = new GameObject("Motherwill_CarrierAnchor");
            anchorGo.transform.SetParent(bowDeck, false);
            anchorGo.transform.localPosition = selLocal;
            anchorGo.transform.localRotation = Quaternion.identity;

            GameObject carrierGo = UnityEngine.Object.Instantiate(carrierDef.unitPrefab, anchorGo.transform.position, anchorGo.transform.rotation);
            var carrierShip = carrierGo.GetComponent<Ship>();
            var ab = carrierGo.GetComponent<Airbase>();
            if (carrierShip == null || ab == null)
            {
                Destroy(carrierGo);
                return;
            }

            foreach (var r in carrierGo.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var c in carrierGo.GetComponentsInChildren<Collider>(true)) c.enabled = false;

            var cRb = carrierGo.GetComponent<Rigidbody>();
            if (cRb != null)
            {
                cRb.isKinematic = true;
                cRb.useGravity = false;
                cRb.detectCollisions = false;
            }

            carrierShip.NetworkHQ = _unit.RecordedHQ;
            carrierShip.NetworkUniqueName = $"AC4_MOTHERWILL_CARRIER_{_unit.persistentID}";
            carrierShip.NetworkstartPosition = anchorGo.transform.GlobalPosition();
            carrierShip.NetworkstartRotation = anchorGo.transform.rotation;
            carrierShip.NetworkunitName = _def.DisplayName;
            carrierShip.skill = 1f;

            var host = carrierGo.AddComponent<AC4MotherwillCarrierHost>();
            host.OwnerAf = _unit;
            host.DeckAnchor = anchorGo.transform;
            host.HostRb = cRb;

            ab.SetupAttachedAirbase(carrierShip);
            var spawner = NetworkSceneSingleton<Spawner>.i;
            if (spawner != null && spawner.ServerObjectManager != null)
                spawner.ServerObjectManager.Spawn(carrierGo);
            else
                _unit.Identity.ServerObjectManager?.Spawn(carrierGo);

            foreach (var r in carrierGo.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var c in carrierGo.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var a in carrierGo.GetComponentsInChildren<AudioSource>(true)) { a.Stop(); a.enabled = false; }
            foreach (var ps in carrierGo.GetComponentsInChildren<ParticleSystem>(true)) { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
            foreach (var l in carrierGo.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var td in carrierGo.GetComponentsInChildren<TargetDetector>(true)) td.enabled = false;
            foreach (var t in carrierGo.GetComponentsInChildren<Turret>(true)) t.enabled = false;
            foreach (var fc in carrierGo.GetComponentsInChildren<FireControl>(true)) fc.enabled = false;

            try { _unit.RecordedHQ.RemoveFactionUnit(carrierShip); } catch { }
            try
            {
                if (DynamicMap.TryGetMapIcon(carrierShip, out var shipIcon) && shipIcon != null)
                    DynamicMap.i?.RemoveIcon(shipIcon);
            }
            catch { }

            ab.SavedAirbase.DisplayName = "AF SPIRIT OF MOTHERWILL";
            ab.SavedAirbase.Capturable = false;
            ab.SavedAirbase.CaptureRange = 650f;

            var centerGo = new GameObject("Motherwill_AirbaseCenter");
            centerGo.transform.SetParent(hullT, false);
            centerGo.transform.localPosition = new Vector3(0f, 389f, 0f);
            ab.center = centerGo.transform;

            var selGo = new GameObject("Motherwill_SelectionPoint");
            selGo.transform.SetParent(bowDeck, false);
            selGo.transform.localPosition = selLocal;
            selGo.transform.localRotation = Quaternion.identity;
            ab.aircraftSelectionTransform = selGo.transform;

            var camGo = new GameObject("Motherwill_PreviewCamera");
            camGo.transform.SetParent(bowDeck, false);
            Vector3 camLoc = selLocal + new Vector3(-36f, 20f, 58f);
            camGo.transform.localPosition = camLoc;
            camGo.transform.localRotation = Quaternion.LookRotation((selLocal + new Vector3(0f, 3f, 0f)) - camLoc, Vector3.up);
            ab.fixedCameraTransform = camGo.transform;

            Airbase.Runway MakeDeckRunway(int rwIdx, string rwName, Transform boneT, Vector3 locA, Vector3 locB)
            {
                var sGo = new GameObject($"Motherwill_RW{rwIdx}_Start");
                sGo.transform.SetParent(boneT, false);
                sGo.transform.localPosition = locA;
                sGo.transform.localRotation = Quaternion.LookRotation((locB - locA).normalized, Vector3.up);

                var eGo = new GameObject($"Motherwill_RW{rwIdx}_End");
                eGo.transform.SetParent(boneT, false);
                eGo.transform.localPosition = locB;
                eGo.transform.localRotation = sGo.transform.localRotation;

                var rw = new Airbase.Runway
                {
                    Start = sGo.transform,
                    End = eGo.transform,
                    entryPoints = new[] { sGo.transform, eGo.transform },
                    exitPoints = new[] { sGo.transform, eGo.transform },
                    Reversable = true,
                    Takeoff = true,
                    Landing = true,
                    Arrestor = true,
                    SkiJump = false,
                    AllowSimultaneousTakeoff = true
                };
                SetFieldValue(rw, "name", rwName);
                SetFieldValue(rw, "width", 42f);
                SetFieldValue(rw, "rb", cRb);
                rw.Setup(ab, rwIdx);
                return rw;
            }

            Vector3 bowA = SnapLocalToShipDeck(bowDeck, 82f, kan1 != null ? 130f : 370f, kan1 != null ? 5.0f : 388.6f);
            Vector3 bowB = SnapLocalToShipDeck(bowDeck, 82f, kan1 != null ? 740f : 980f, kan1 != null ? 5.0f : 388.6f);
            Vector3 sternA = SnapLocalToShipDeck(sternDeck, 82f, kan6 != null ? -130f : -370f, kan6 != null ? 5.0f : 388.6f);
            Vector3 sternB = SnapLocalToShipDeck(sternDeck, 82f, kan6 != null ? -740f : -980f, kan6 != null ? 5.0f : 388.6f);

            ab.runways = new[]
            {
                MakeDeckRunway(0, "KANPAN-01 BOW", bowDeck, bowA, bowB),
                MakeDeckRunway(1, "KANPAN-06 STERN", sternDeck, sternA, sternB)
            };

            Airbase.VerticalLandingPoint MakePad(string padName, Transform boneT, Vector3 locPos, Quaternion locRot)
            {
                var pGo = new GameObject(padName);
                pGo.transform.SetParent(boneT, false);
                pGo.transform.localPosition = locPos;
                pGo.transform.localRotation = locRot;
                return new Airbase.VerticalLandingPoint
                {
                    point = pGo.transform,
                    approachAngleRange = 180f,
                    size = 45f,
                    unitPart = null
                };
            }

            Vector3 bowPadLoc = SnapLocalToShipDeck(bowDeck, 82f, kan1 != null ? 240f : 480f, kan1 != null ? 5.0f : 388.6f);
            Vector3 midPadLoc = SnapLocalToShipDeck(hullT, 0f, 0f, 384.5f);
            Vector3 sternPadLoc = SnapLocalToShipDeck(sternDeck, 82f, kan6 != null ? -240f : -480f, kan6 != null ? 5.0f : 388.6f);

            ab.verticalLandingPoints = new[]
            {
                MakePad("Motherwill_VLP_Bow", bowDeck, bowPadLoc, Quaternion.identity),
                MakePad("Motherwill_VLP_Center", hullT, midPadLoc, Quaternion.identity),
                MakePad("Motherwill_VLP_Stern", sternDeck, sternPadLoc, Quaternion.Euler(0f, 180f, 0f))
            };

            SetFieldValue(ab, "servicePoints", new[]
            {
                ab.verticalLandingPoints[0].point,
                ab.verticalLandingPoints[1].point,
                ab.verticalLandingPoints[2].point
            });

            for (int i = 0; i < ab.runways.Length; i++)
                ab.runways[i].FindCrossingRunways();
            for (int i = 0; i < ab.verticalLandingPoints.Length; i++)
                ab.verticalLandingPoints[i].FindCrossingRunways(ab);

            var allAir = new List<AircraftDefinition>(16);
            if (Encyclopedia.i.aircraft != null)
            {
                foreach (var a in Encyclopedia.i.aircraft)
                    if (a != null && a.unitPrefab != null)
                        allAir.Add(a);
            }
            AircraftDefinition[] airArray = allAir.ToArray();

            for (int i = 0; i < ab.hangars.Count; i++)
            {
                Hangar h = ab.hangars[i];
                if (h == null) continue;
                h.attachedUnit = carrierShip;
                h.parentAirbase = ab;
                if (i >= 2)
                {
                    h.Networkavailable = false;
                    continue;
                }
                SetFieldValue(h, "availableAircraft", airArray);
                SetFieldValue(h, "waitForOpenBeforeSpawn", false);
                SetFieldValue(h, "doors", Array.Empty<HangarDoor>());
                SetFieldValue(h, "lights", Array.Empty<HangarLighting>());
                SetFieldValue(h, "criticalPart", null);
                SetFieldValue(h, "priority", i == 0 ? 10f : 6f);
                SetFieldValue(h, "spawnTransform", i == 0 ? ab.verticalLandingPoints[0].point : ab.verticalLandingPoints[2].point);
                h.Networkavailable = true;
            }

            _unit.LinkedCarrierAirbase = ab;
            _unit.LinkedCarrierHost = carrierShip;
            try { SceneSingleton<DynamicMap>.i?.RefreshAirbases(); } catch { }
            AC4Plugin.Log?.LogInfo($"Motherwill Carrier Airbase initialized ({airArray.Length} aircraft/helicopters enabled).");
        }

        private void BuildGreatWallTrain(Vector3 startPos, float startYawDeg)
        {
            float s = _def.Scale;
            // FromSoftware m360.msb exact 6-car armored train: lead e4080 + 5 coupled e4081/e4082 cars
            // spaced 1100.0 model units apart so each +454..+645.9 forward coupler/bogie locks flush into the car ahead.
            string[] carModels = { "e4080", "e4081", "e4082", "e4082", "e4081", "e4081" };
            string[] carLabels =
            {
                "CAR 1 // LOCOMOTIVE SHIELD",
                "CAR 2 // FORWARD RAIL CANNON",
                "CAR 3 // VLS BATTERY A",
                "CAR 4 // VLS BATTERY B",
                "CAR 5 // AFT HEAVY CANNON",
                "CAR 6 // REACTOR ENGINE CAR"
            };

            transform.position = startPos;
            transform.rotation = Quaternion.Euler(0f, startYawDeg, 0f);
            _trainCarRoots.Clear();
            _trainCarBogies.Clear();

            Vector3 back = Quaternion.Euler(0f, startYawDeg, 0f) * Vector3.back;
            for (int c = 0; c < carModels.Length; c++)
            {
                string mid = carModels[c];
                var carGo = new GameObject($"GW_Car_{c}_{mid}");
                carGo.transform.SetParent(transform, false);
                carGo.transform.localScale = Vector3.one * s;
                _trainCarRoots.Add(carGo.transform);

                var carBones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
                SpawnFlverModel($"af_{mid}", carGo.transform, carBones, out _, out _, addSurfaceColliders: true);

                carBones.TryGetValue("koshi02", out var bogieFwd);
                carBones.TryGetValue("koshi03", out var bogieCoupler);
                _trainCarBogies.Add((bogieFwd, bogieCoupler));

                var spHull = CreateSubPartBox(
                    $"gw_car_{c}_{mid}", carLabels[c], carGo.transform, new Vector3(0f, 160f, 0f), new Vector3(240f, 260f, 880f),
                    185000f, 0.08f, isVital: false, isWeakpoint: false,
                    immuneConv: true, isGwReactor: true, priorityBias: 0.55f);

                if (c == 0)
                {
                    // Lead locomotive shield: mount forward defense CIWS embrasure on armored upper deck
                    var nosePiv = new GameObject("GW_Car0_DeckEmbrasure");
                    nosePiv.transform.SetParent(carGo.transform, false);
                    nosePiv.transform.localPosition = new Vector3(0f, 318f, 220f);
                    AddTurretFromDummies(spHull, nosePiv.transform, nosePiv.transform, null,
                        AC4AfWeaponKind.RotaryCiws, 1.35f, 3600f, 44f, 950f, 14f, 2, true, fixedYaw: true);
                }
                else if (c == 1)
                {
                    AttachChildModule(carGo.transform, "e4083", "HEAVY RAIL CANNON",
                        new Vector3(0f, 212.74f, 0f), Vector3.zero, 115000f, 0.14f, false,
                        AC4AfWeaponKind.HeavyRailCannon, 4.8f, 5200f, 210f, 1140f, 52f, 2,
                        fixedYaw: false, isWeakpoint: false, immuneConv: false, maxMuzzles: 2);
                }
                else if (c == 2 || c == 3)
                {
                    string tag = c == 2 ? "VLS MISSILE DECK A" : "VLS MISSILE DECK B";
                    AttachChildModule(carGo.transform, "e4085", tag,
                        new Vector3(0f, 212.74f, 0f), Vector3.zero, 88000f, 0.12f, false,
                        AC4AfWeaponKind.VlsMissile, 5.4f, 5600f, 118f, 370f, 42f, 4,
                        fixedYaw: true, isWeakpoint: false, immuneConv: false, maxMuzzles: 8);
                }
                else if (c == 4)
                {
                    AttachChildModule(carGo.transform, "e4084", "AFT ARTILLERY CANNON",
                        new Vector3(0f, 212.74f, 0f), new Vector3(0f, 180f, 0f), 110000f, 0.14f, false,
                        AC4AfWeaponKind.ArtilleryShell, 5.0f, 5000f, 225f, 880f, 76f, 2,
                        fixedYaw: false, isWeakpoint: false, immuneConv: false, maxMuzzles: 2);
                }
                else if (c == 5)
                {
                    // Car 6 exposed reactor core seated centered inside the lowered mid-deck bay (z = [-261..+261])
                    var rxGo = new GameObject("AF_GW_ReactorCore_e4086");
                    rxGo.transform.SetParent(carGo.transform, false);
                    rxGo.transform.localPosition = new Vector3(0f, 225f, -83f);
                    SpawnFlverModel("af_e4086", rxGo.transform, new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase), out _, out _);

                    var spReactor = CreateSubPartBox(
                        "e4086", "REACTOR CORE (WEAKPOINT)", rxGo.transform, new Vector3(0f, 4f, 83f), new Vector3(135f, 105f, 490f),
                        195000f, 1.0f, isVital: true, isWeakpoint: true,
                        immuneConv: true, isGwReactor: true, priorityBias: 10.0f);
                    foreach (var r in rxGo.GetComponentsInChildren<Renderer>(true))
                        if (r != null && !spReactor.BreakRenderers.Contains(r)) spReactor.BreakRenderers.Add(r);

                    var glowGo = new GameObject("GW_ReactorBeacon");
                    glowGo.transform.SetParent(rxGo.transform, false);
                    glowGo.transform.localPosition = new Vector3(0f, 18f, 83f);
                    var gl = glowGo.AddComponent<Light>();
                    gl.color = new Color(0.22f, 1.0f, 0.72f);
                    gl.range = 85f;
                    gl.intensity = 5.5f;
                }

                // Initial placement aligned behind startPos at exact coupled interval
                carGo.transform.position = startPos + back * GetGreatWallCarDistance(c);
                carGo.transform.rotation = Quaternion.Euler(0f, startYawDeg, 0f);
            }
        }

        private void BuildSubPartsAndTurretsForAF(Transform hullT, List<AC4DummyDef> dummies, float scale)
        {
            string mid = _def.RootModelId;
            AC4ArmsFortCatalog.Models.TryGetValue(mid, out var cat);

            // 1. Generate destructible APGroup subparts directly from extracted _ap.xml definitions!
            if (cat != null && cat.apGroups != null && cat.apGroups.Count > 0)
            {
                int limit = Mathf.Min(cat.apGroups.Count, 12);
                for (int i = 0; i < limit; i++)
                {
                    var ag = cat.apGroups[i];
                    if (ag.objs == null || ag.objs.Count == 0) continue;
                    Transform anchor = FindFirstBone(ag.objs, _rootBones) ?? hullT;
                    string label = CleanPartLabel(ag.objs[0], i);
                    bool isVital = ag.apRate >= 0.45f || label.Contains("CONTROL") || label.Contains("WEAKPOINT") || label.Contains("HEAD") || label.Contains("BODY");
                    float share = Mathf.Clamp(ag.apRate, 0.08f, 0.55f);
                    float hp = Mathf.Clamp(_def.BaseTotalAP * Mathf.Max(0.08f, share * 0.36f), 42000f, 290000f);
                    Vector3 boxSz = isVital ? new Vector3(95f, 75f, 110f) : new Vector3(68f, 52f, 76f);

                    var sp = CreateSubPartBox(
                        $"ap_{ag.groupId}", label, anchor, Vector3.zero, boxSz,
                        hp, share, isVital, isWeakpoint: label.Contains("WEAKPOINT") || label.Contains("TANK") || label.Contains("OVER") || label.Contains("CATAPULT"),
                        immuneConv: false, isGwReactor: false, priorityBias: isVital ? 2.4f : 1.1f);

                    foreach (var objName in ag.objs)
                    {
                        if (_rootBones.TryGetValue(objName, out var bt) && bt != null)
                        {
                            var rends = bt.GetComponentsInChildren<Renderer>(true);
                            for (int r = 0; r < rends.Length; r++)
                                if (rends[r] != null && !sp.BreakRenderers.Contains(rends[r])) sp.BreakRenderers.Add(rends[r]);
                        }
                    }
                }
            }

            // 2. Attach submodel turrets & batteries using verified FromSoftware MSB/FLVER hardpoints
            switch (_def.Kind)
            {
                case AC4ArmsFortKind.SpiritOfMotherwill:
                {
                    _rootBones.TryGetValue("weak_point_F", out var wpF);
                    _rootBones.TryGetValue("weak_point_B", out var wpB);
                    _rootBones.TryGetValue("kanpan_01", out var kan1);
                    _rootBones.TryGetValue("kanpan_06", out var kan6);
                    _rootBones.TryGetValue("break_l_dek", out var brLDek);
                    _rootBones.TryGetValue("break_r_dek", out var brRDek);
                    _rootBones.TryGetValue("break_l_deck", out var brLDeck);
                    _rootBones.TryGetValue("break_r_deck", out var brRDeck);

                    AttachChildModule(wpF ?? hullT, "e4241", "MAIN ARTILLERY TURRET FORE",
                        wpF != null ? new Vector3(0f, 143.9f, 0f) : new Vector3(0f, 483.5f, 185.4f),
                        Vector3.zero, 115000f, 0.22f, false, AC4AfWeaponKind.ArtilleryShell, 5.2f, 5800f, 245f, 840f, 90f, 3, fixedYaw: true, maxMuzzles: 3);
                    AttachChildModule(wpB ?? hullT, "e4241", "MAIN ARTILLERY TURRET AFT",
                        wpB != null ? new Vector3(0f, 143.9f, 0f) : new Vector3(0f, 483.5f, -185.4f),
                        new Vector3(0f, 180f, 0f), 115000f, 0.22f, false, AC4AfWeaponKind.ArtilleryShell, 5.2f, 5800f, 245f, 840f, 90f, 3, fixedYaw: true, maxMuzzles: 3);
                    AttachChildModule(kan1 ?? hullT, "e4242", "BOW FLIGHT DECK CANNON",
                        kan1 != null ? new Vector3(112.0f, 16.2f, 881.9f) : new Vector3(112.0f, 399.8f, 1122.9f),
                        Vector3.zero, 96000f, 0.25f, true, AC4AfWeaponKind.HeavyLaser, 4.0f, 4900f, 165f, 1100f, 36f, 2, fixedYaw: true);
                    AttachChildModule(kan6 ?? hullT, "e4242", "STERN FLIGHT DECK CANNON",
                        kan6 != null ? new Vector3(112.0f, 16.2f, -881.9f) : new Vector3(112.0f, 399.8f, -1122.9f),
                        new Vector3(0f, 180f, 0f), 96000f, 0.25f, true, AC4AfWeaponKind.HeavyLaser, 4.0f, 4900f, 165f, 1100f, 36f, 2, fixedYaw: true);
                    AttachChildModule(brLDek ?? hullT, "e4242", "PORT BRIDGE CANNON",
                        brLDek != null ? new Vector3(-79.8f, 54.8f, 0f) : new Vector3(-307.6f, 488.2f, 0f),
                        new Vector3(0f, -90f, 0f), 78000f, 0.16f, false, AC4AfWeaponKind.RotaryCiws, 1.15f, 3600f, 44f, 960f, 14f, 2, fixedYaw: true);
                    AttachChildModule(brRDek ?? hullT, "e4242", "STARBOARD BRIDGE CANNON",
                        brRDek != null ? new Vector3(79.8f, 54.8f, 0f) : new Vector3(307.6f, 488.2f, 0f),
                        new Vector3(0f, 90f, 0f), 78000f, 0.16f, false, AC4AfWeaponKind.RotaryCiws, 1.15f, 3600f, 44f, 960f, 14f, 2, fixedYaw: true);
                    AttachChildModule(brLDeck ?? hullT, "e4246", "VLS DECK FORE L",
                        new Vector3(-82.0f, brLDeck != null ? -19.5f : 333.5f, 116.1f),
                        new Vector3(0f, -45f, 0f), 62000f, 0.14f, false, AC4AfWeaponKind.VlsMissile, 5.8f, 5800f, 120f, 370f, 44f, 4, fixedYaw: true);
                    AttachChildModule(brRDeck ?? hullT, "e4246", "VLS DECK FORE R",
                        new Vector3(82.0f, brRDeck != null ? -19.5f : 333.5f, 116.1f),
                        new Vector3(0f, 45f, 0f), 62000f, 0.14f, false, AC4AfWeaponKind.VlsMissile, 5.8f, 5800f, 120f, 370f, 44f, 4, fixedYaw: true);
                    AttachChildModule(brLDeck ?? hullT, "e4246", "VLS DECK AFT L",
                        new Vector3(-82.0f, brLDeck != null ? -19.5f : 333.5f, -116.1f),
                        new Vector3(0f, -135f, 0f), 62000f, 0.14f, false, AC4AfWeaponKind.VlsMissile, 5.8f, 5800f, 120f, 370f, 44f, 4, fixedYaw: true);
                    AttachChildModule(brRDeck ?? hullT, "e4246", "VLS DECK AFT R",
                        new Vector3(82.0f, brRDeck != null ? -19.5f : 333.5f, -116.1f),
                        new Vector3(0f, 135f, 0f), 62000f, 0.14f, false, AC4AfWeaponKind.VlsMissile, 5.8f, 5800f, 120f, 370f, 44f, 4, fixedYaw: true);
                    AttachChildModule(hullT, "e4248", "CITADEL MISSILE TOWER L", new Vector3(-145.9f, 586.8f, 0f), Vector3.zero, 68000f, 0.16f, false, AC4AfWeaponKind.VlsMissile, 5.6f, 5800f, 125f, 370f, 44f, 4, fixedYaw: true);
                    AttachChildModule(hullT, "e4248", "CITADEL MISSILE TOWER R", new Vector3(145.9f, 586.8f, 0f), new Vector3(0f, 180f, 0f), 68000f, 0.16f, false, AC4AfWeaponKind.VlsMissile, 5.6f, 5800f, 125f, 370f, 44f, 4, fixedYaw: true);
                    AttachChildModule(hullT, "e4245", "VENTRAL BELLY AA FORE", new Vector3(0f, 150.4f, 156.8f), new Vector3(180f, 0f, 0f), 48000f, 0.10f, false, AC4AfWeaponKind.RotaryCiws, 1.15f, 3400f, 40f, 940f, 12f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4245", "VENTRAL BELLY AA AFT", new Vector3(0f, 150.4f, -156.8f), new Vector3(180f, 180f, 0f), 48000f, 0.10f, false, AC4AfWeaponKind.RotaryCiws, 1.15f, 3400f, 40f, 940f, 12f, 2, fixedYaw: true);
                    break;
                }
                case AC4ArmsFortKind.Answerer:
                {
                    _rootBones.TryGetValue("r4_wing", out var rWing);
                    _rootBones.TryGetValue("l4_wing", out var lWing);
                    _rootBones.TryGetValue("core", out var coreBone);

                    var spCoreHull = CreateSubPartBox("core_wings", "KOJIMA WING ARRAY", coreBone ?? hullT, coreBone != null ? new Vector3(0f, -540.6f, 0f) : new Vector3(0f, -680f, 0f), new Vector3(240f, 220f, 240f), 115000f, 0.28f, false, false, false, false, 1.8f);
                    AddTurretFromDummies(spCoreHull, hullT, hullT, dummies, AC4AfWeaponKind.KojimaBeam, 4.4f, 6200f, 240f, 1400f, 62f, 2, true, fixedYaw: true, maxMuzzles: 8);
                    AttachChildModule(rWing ?? hullT, "e4141", "KOJIMA WING BATTERY L",
                        rWing != null ? new Vector3(-351.4f, 108.5f, 62.0f) : new Vector3(-662.5f, 313.2f, 62.0f),
                        Vector3.zero, 108000f, 0.25f, false, AC4AfWeaponKind.KojimaBeam, 4.6f, 6000f, 255f, 1400f, 66f, 2, fixedYaw: true);
                    AttachChildModule(lWing ?? hullT, "e4141", "KOJIMA WING BATTERY R",
                        lWing != null ? new Vector3(351.4f, 108.5f, 62.0f) : new Vector3(662.5f, 313.2f, 62.0f),
                        Vector3.zero, 108000f, 0.25f, false, AC4AfWeaponKind.KojimaBeam, 4.6f, 6000f, 255f, 1400f, 66f, 2, fixedYaw: true);
                    AttachChildModule(coreBone ?? hullT, "e4145", "VERTICAL MISSILE CORE",
                        coreBone != null ? new Vector3(0f, -540.6f, 0f) : new Vector3(0f, -680f, 0f),
                        Vector3.zero, 155000f, 0.40f, true, AC4AfWeaponKind.VlsMissile, 5.0f, 6400f, 130f, 390f, 46f, 4, fixedYaw: true, maxMuzzles: 8);
                    break;
                }
                case AC4ArmsFortKind.Stigro:
                {
                    AttachChildModule(hullT, "e4221", "PROW BLADE GENERATOR", Vector3.zero, Vector3.zero, 125000f, 0.45f, true, AC4AfWeaponKind.HeavyLaser, 3.2f, 5000f, 185f, 1200f, 38f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4223", "PORT LASER CANNON", new Vector3(-67.7f, 92.4f, 60.4f), Vector3.zero, 78000f, 0.25f, false, AC4AfWeaponKind.HeavyLaser, 3.4f, 5000f, 165f, 1200f, 34f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4225", "STARBOARD LASER CANNON", new Vector3(67.7f, 92.4f, 60.4f), Vector3.zero, 78000f, 0.25f, false, AC4AfWeaponKind.HeavyLaser, 3.4f, 5000f, 165f, 1200f, 34f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4227", "MISSILE SPONSON L", new Vector3(-94.4f, 113.7f, -134.0f), Vector3.zero, 58000f, 0.15f, false, AC4AfWeaponKind.VlsMissile, 5.2f, 5200f, 115f, 360f, 40f, 3, fixedYaw: true);
                    AttachChildModule(hullT, "e4228", "MISSILE SPONSON R", new Vector3(94.4f, 113.7f, -134.0f), Vector3.zero, 58000f, 0.15f, false, AC4AfWeaponKind.VlsMissile, 5.2f, 5200f, 115f, 360f, 40f, 3, fixedYaw: true);
                    break;
                }
                case AC4ArmsFortKind.Cabracan:
                {
                    AttachChildModule(hullT, "e4161", "FORE RAIL CANNON L", new Vector3(-138.6f, 151.9f, 131.1f), new Vector3(0f, -120f, 0f), 96000f, 0.25f, true, AC4AfWeaponKind.HeavyRailCannon, 4.4f, 5600f, 195f, 1140f, 50f, 2, fixedYaw: false);
                    AttachChildModule(hullT, "e4161", "FORE RAIL CANNON R", new Vector3(138.6f, 151.9f, 131.1f), new Vector3(0f, 120f, 0f), 96000f, 0.25f, true, AC4AfWeaponKind.HeavyRailCannon, 4.4f, 5600f, 195f, 1140f, 50f, 2, fixedYaw: false);
                    AttachChildModule(hullT, "e4161", "MID RAIL CANNON L", new Vector3(-156.1f, 151.9f, 0f), new Vector3(0f, -90f, 0f), 84000f, 0.20f, false, AC4AfWeaponKind.HeavyRailCannon, 4.6f, 5600f, 185f, 1140f, 46f, 2, fixedYaw: false);
                    AttachChildModule(hullT, "e4161", "MID RAIL CANNON R", new Vector3(156.1f, 151.9f, 0f), new Vector3(0f, 90f, 0f), 84000f, 0.20f, false, AC4AfWeaponKind.HeavyRailCannon, 4.6f, 5600f, 185f, 1140f, 46f, 2, fixedYaw: false);
                    AttachChildModule(hullT, "e4161", "AFT RAIL CANNON L", new Vector3(-151.6f, 150.9f, -106.1f), new Vector3(0f, -60f, 0f), 88000f, 0.20f, false, AC4AfWeaponKind.HeavyRailCannon, 4.6f, 5600f, 185f, 1140f, 46f, 2, fixedYaw: false);
                    AttachChildModule(hullT, "e4161", "AFT RAIL CANNON R", new Vector3(151.6f, 150.9f, -106.1f), new Vector3(0f, 60f, 0f), 88000f, 0.20f, false, AC4AfWeaponKind.HeavyRailCannon, 4.6f, 5600f, 185f, 1140f, 46f, 2, fixedYaw: false);
                    break;
                }
                case AC4ArmsFortKind.LandCrab:
                case AC4ArmsFortKind.SolDiosOrbit:
                {
                    AttachChildModule(hullT, "e4183", "CARAPACE TRIPLE CANNON", new Vector3(0f, 167.0f, -161.4f), new Vector3(0f, 180f, 0f), 118000f, 0.35f, true, AC4AfWeaponKind.ArtilleryShell, 4.4f, 5200f, 215f, 880f, 72f, 3, fixedYaw: false);
                    AttachChildModule(hullT, "e4182", "VENTRAL HANGAR GATE", new Vector3(0f, 136.0f, -60.9f), new Vector3(180f, 0f, 0f), 76000f, 0.20f, false, AC4AfWeaponKind.VlsMissile, 5.4f, 4800f, 112f, 360f, 40f, 3, fixedYaw: true);
                    AttachChildModule(hullT, "e4184", "CARAPACE MISSILE POD FL", new Vector3(-95.0f, 184.9f, 55.0f), Vector3.zero, 54000f, 0.14f, false, AC4AfWeaponKind.VlsMissile, 5.2f, 4800f, 110f, 360f, 40f, 3, fixedYaw: true);
                    AttachChildModule(hullT, "e4184", "CARAPACE MISSILE POD FR", new Vector3(95.0f, 184.9f, 55.0f), Vector3.zero, 54000f, 0.14f, false, AC4AfWeaponKind.VlsMissile, 5.2f, 4800f, 110f, 360f, 40f, 3, fixedYaw: true);
                    AttachChildModule(hullT, "e4184", "CARAPACE MISSILE POD RL", new Vector3(-95.0f, 184.9f, -75.0f), Vector3.zero, 54000f, 0.14f, false, AC4AfWeaponKind.VlsMissile, 5.2f, 4800f, 110f, 360f, 40f, 3, fixedYaw: true);
                    AttachChildModule(hullT, "e4184", "CARAPACE MISSILE POD RR", new Vector3(95.0f, 184.9f, -75.0f), Vector3.zero, 54000f, 0.14f, false, AC4AfWeaponKind.VlsMissile, 5.2f, 4800f, 110f, 360f, 40f, 3, fixedYaw: true);
                    break;
                }
                case AC4ArmsFortKind.GigaBase:
                {
                    AttachChildModule(hullT, "e4071", "COMMAND TOWER E4071", new Vector3(0f, 183.89f, -108.7f), Vector3.zero, 155000f, 0.45f, true, AC4AfWeaponKind.HeavyLaser, 3.8f, 5200f, 185f, 1150f, 38f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4072", "BOW TWIN CANNON L", new Vector3(-89.25f, 187.84f, 220.64f), Vector3.zero, 68000f, 0.12f, false, AC4AfWeaponKind.ArtilleryShell, 4.6f, 5200f, 210f, 880f, 74f, 2, fixedYaw: false);
                    AttachChildModule(hullT, "e4072", "BOW TWIN CANNON R", new Vector3(89.25f, 187.84f, 220.64f), Vector3.zero, 68000f, 0.12f, false, AC4AfWeaponKind.ArtilleryShell, 4.6f, 5200f, 210f, 880f, 74f, 2, fixedYaw: false);
                    AttachChildModule(hullT, "e4072", "STERN TWIN CANNON L", new Vector3(-89.25f, 187.84f, -216.64f), new Vector3(0f, 180f, 0f), 68000f, 0.12f, false, AC4AfWeaponKind.ArtilleryShell, 4.6f, 5200f, 210f, 880f, 74f, 2, fixedYaw: false);
                    AttachChildModule(hullT, "e4072", "STERN TWIN CANNON R", new Vector3(89.25f, 187.84f, -216.64f), new Vector3(0f, 180f, 0f), 68000f, 0.12f, false, AC4AfWeaponKind.ArtilleryShell, 4.6f, 5200f, 210f, 880f, 74f, 2, fixedYaw: false);
                    AttachChildModule(hullT, "e4073", "QUAD RAIL BATTERY PORT", new Vector3(-108.9f, 191.78f, -63.83f), new Vector3(0f, -90f, 0f), 74000f, 0.15f, false, AC4AfWeaponKind.HeavyRailCannon, 4.2f, 5200f, 185f, 1120f, 48f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4073", "QUAD RAIL BATTERY STBD", new Vector3(108.9f, 191.78f, -63.83f), new Vector3(0f, 90f, 0f), 74000f, 0.15f, false, AC4AfWeaponKind.HeavyRailCannon, 4.2f, 5200f, 185f, 1120f, 48f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4074", "GATLING SPONSON PORT FORE", new Vector3(-142.8f, 58.13f, 123.23f), new Vector3(0f, -90f, 0f), 42000f, 0.08f, false, AC4AfWeaponKind.RotaryCiws, 1.05f, 3400f, 44f, 940f, 12f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4074", "GATLING SPONSON STBD FORE", new Vector3(142.8f, 58.13f, 123.23f), new Vector3(0f, 90f, 0f), 42000f, 0.08f, false, AC4AfWeaponKind.RotaryCiws, 1.05f, 3400f, 44f, 940f, 12f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4074", "GATLING SPONSON PORT AFT", new Vector3(-142.8f, 58.13f, -128.27f), new Vector3(0f, -90f, 0f), 42000f, 0.08f, false, AC4AfWeaponKind.RotaryCiws, 1.05f, 3400f, 44f, 940f, 12f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4074", "GATLING SPONSON STBD AFT", new Vector3(142.8f, 58.13f, -128.27f), new Vector3(0f, 90f, 0f), 42000f, 0.08f, false, AC4AfWeaponKind.RotaryCiws, 1.05f, 3400f, 44f, 940f, 12f, 2, fixedYaw: true);
                    AttachChildModule(hullT, "e4075", "VLS BATTERY FL", new Vector3(-89.25f, 181.58f, 227.0f), Vector3.zero, 54000f, 0.10f, false, AC4AfWeaponKind.VlsMissile, 5.4f, 5600f, 118f, 370f, 42f, 4, fixedYaw: true);
                    AttachChildModule(hullT, "e4075", "VLS BATTERY FR", new Vector3(89.25f, 181.58f, 227.0f), Vector3.zero, 54000f, 0.10f, false, AC4AfWeaponKind.VlsMissile, 5.4f, 5600f, 118f, 370f, 42f, 4, fixedYaw: true);
                    AttachChildModule(hullT, "e4075", "VLS BATTERY RL", new Vector3(-89.25f, 181.58f, -227.0f), new Vector3(0f, 180f, 0f), 54000f, 0.10f, false, AC4AfWeaponKind.VlsMissile, 5.4f, 5600f, 118f, 370f, 42f, 4, fixedYaw: true);
                    AttachChildModule(hullT, "e4075", "VLS BATTERY RR", new Vector3(89.25f, 181.58f, -227.0f), new Vector3(0f, 180f, 0f), 54000f, 0.10f, false, AC4AfWeaponKind.VlsMissile, 5.4f, 5600f, 118f, 370f, 42f, 4, fixedYaw: true);
                    break;
                }
                case AC4ArmsFortKind.Jet:
                {
                    var spCore = CreateSubPartBox("core", "REACTOR NACELLE", hullT, new Vector3(0f, 55f, 0f), new Vector3(90f, 65f, 140f), 165000f, 0.45f, true, true, false, false, 2.5f);
                    AddTurretFromDummies(spCore, hullT, hullT, dummies, AC4AfWeaponKind.HeavyLaser, 3.2f, 5000f, 175f, 1200f, 36f, 2, true, fixedYaw: true);
                    AttachChildModule(hullT, "e4102", "VLS WING POD L", new Vector3(-51.3f, 81.3f, 30.1f), Vector3.zero, 68000f, 0.25f, false, AC4AfWeaponKind.VlsMissile, 5.0f, 5200f, 115f, 370f, 40f, 3, fixedYaw: true);
                    AttachChildModule(hullT, "e4102", "VLS WING POD R", new Vector3(51.3f, 81.3f, 30.1f), Vector3.zero, 68000f, 0.25f, false, AC4AfWeaponKind.RotaryCiws, 1.0f, 3600f, 42f, 960f, 12f, 2, fixedYaw: true);
                    break;
                }
                case AC4ArmsFortKind.Eclipse:
                {
                    var spMain = CreateSubPartBox("wing_core", "KOJIMA FLIGHT CORE", hullT, new Vector3(0f, 25f, 0f), new Vector3(240f, 80f, 160f), 210000f, 0.55f, true, true, false, false, 2.6f);
                    AddTurretFromDummies(spMain, hullT, hullT, dummies, AC4AfWeaponKind.KojimaBeam, 4.2f, 5600f, 235f, 1300f, 62f, 2, true, fixedYaw: true);
                    var spL = CreateSubPartBox("wing_l", "PORT MISSILE BAY", hullT, new Vector3(-143.5f, 15f, -77.4f), new Vector3(130f, 65f, 120f), 130000f, 0.22f, false, false, false, false, 1.4f);
                    AddTurretFromDummies(spL, hullT, hullT, null, AC4AfWeaponKind.VlsMissile, 5.0f, 5600f, 120f, 360f, 42f, 3, true, fixedYaw: true);
                    var spR = CreateSubPartBox("wing_r", "STARBOARD LASER POD", hullT, new Vector3(143.5f, 15f, -77.4f), new Vector3(130f, 65f, 120f), 130000f, 0.22f, false, false, false, false, 1.4f);
                    AddTurretFromDummies(spR, hullT, hullT, null, AC4AfWeaponKind.HeavyLaser, 3.0f, 5000f, 165f, 1200f, 34f, 2, true, fixedYaw: true);
                    break;
                }
            }
        }

        private void SpawnSolDiosOrbitDrones(Vector3 carrierPos)
        {
            for (int i = 0; i < 4; i++)
            {
                float ang = i * Mathf.PI * 0.5f;
                var go = new GameObject($"AF_SolDios_Orbit_{i}");
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * 1.15f;
                go.transform.position = carrierPos + new Vector3(Mathf.Cos(ang) * 260f, 145f, Mathf.Sin(ang) * 260f);

                var boneMap = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
                SpawnFlverModel("af_e4181", go.transform, boneMap, out var dummies);

                var sp = CreateSubPartBox(
                    $"orbit_{i}", $"SOL DIOS ORBIT #{i + 1}", go.transform, Vector3.zero, new Vector3(48f, 48f, 48f),
                    115000f, 0.22f, isVital: true, isWeakpoint: true, immuneConv: false, isGwReactor: false, priorityBias: 3.5f);
                sp.IsSolDiosOrbit = true;

                Transform eyeT = boneMap.TryGetValue("eye", out var eT) ? eT : go.transform;
                var cannonT = new AC4AfTurret
                {
                    SubPart = sp,
                    PivotY = go.transform,
                    PivotX = eyeT,
                    Kind = AC4AfWeaponKind.KojimaBeam,
                    FireInterval = 3.8f,
                    Cooldown = 2.0f + i * 0.9f,
                    Range = 5800f,
                    Damage = 230f,
                    ProjSpeed = 1400f,
                    BlastRadius = 56f,
                    BurstCount = 1,
                    IsAntiAir = true
                };
                cannonT.Muzzles.Add(eyeT);
                _unit.Turrets.Add(cannonT);
                sp.LinkedTurrets.Add(cannonT);

                _unit.OrbitDrones.Add(new AC4AfOrbitDrone
                {
                    Root = go,
                    SubPart = sp,
                    CannonTurret = cannonT,
                    ClipIdle = AC4AnimBank.GetAFClip("af_e4181", 0),
                    ClipOpen = AC4AnimBank.GetAFClip("af_e4181", 200),
                    ClipFire = AC4AnimBank.GetAFClip("af_e4181", 204),
                    Bones = boneMap,
                    AngleOffset = ang,
                    OrbitRadius = 250f + (i % 2) * 55f,
                    OrbitHeight = 125f + (i % 2) * 45f,
                    CycleTimer = i * 2.1f
                });
            }
        }

        private void AttachChildModule(
            Transform hullT, string modelId, string label, Vector3 localPos, Vector3 localEuler,
            float hp, float share, bool isVital,
            AC4AfWeaponKind weaponKind, float fireInterval, float range, float dmg, float speed, float blastR, int burst,
            bool fixedYaw = false, bool isWeakpoint = false, bool immuneConv = false, int maxMuzzles = 4)
        {
            var modGo = new GameObject($"AF_Mod_{modelId}_{label}");
            modGo.transform.SetParent(hullT, false);
            modGo.transform.localPosition = localPos;
            modGo.transform.localRotation = Quaternion.Euler(localEuler);

            var bones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            SpawnFlverModel($"af_{modelId}", modGo.transform, bones, out var dummies, out var orderedBones);

            AC4ArmsFortCatalog.Models.TryGetValue(modelId, out var cat);
            Vector3 sz = cat != null && cat.bbox != null && cat.bbox.Length >= 3
                ? new Vector3(Mathf.Clamp(cat.bbox[0], 32f, 220f), Mathf.Clamp(cat.bbox[1], 32f, 220f), Mathf.Clamp(cat.bbox[2], 32f, 220f))
                : new Vector3(64f, 64f, 64f);

            var sp = CreateSubPartBox(
                modelId, label, modGo.transform, Vector3.zero, sz,
                hp, share, isVital, isWeakpoint: isVital || isWeakpoint, immuneConv: immuneConv, isGwReactor: false, priorityBias: isVital ? 2.8f : 1.7f);

            foreach (var r in modGo.GetComponentsInChildren<Renderer>(true))
                if (r != null && !sp.BreakRenderers.Contains(r)) sp.BreakRenderers.Add(r);

            Transform yPiv = fixedYaw ? modGo.transform : FindBonePrefix(bones, new[] { "y", "koshi" });
            bool canYaw = !fixedYaw && yPiv != null && yPiv != modGo.transform;
            if (yPiv == null) yPiv = modGo.transform;
            Transform xPiv = FindBonePrefix(bones, new[] { "x", "x_01", "x00", "houshin", "balel" }) ?? yPiv;
            AddTurretFromDummies(sp, yPiv, xPiv, dummies, weaponKind, fireInterval, range, dmg, speed, blastR, burst, true, fixedYaw: !canYaw, maxMuzzles: maxMuzzles, orderedBones: orderedBones);
        }

        private void CreateFallbackHullPart(Transform parent, string label, float hp, bool isVital, bool immuneConv)
        {
            CreateSubPartBox("hull", label, parent, new Vector3(0f, 65f, 0f), new Vector3(140f, 110f, 180f), hp, 1.0f, isVital, isVital, immuneConv, false, 1.5f);
        }

        private AC4AfSubPart CreateSubPartBox(
            string id, string label, Transform pivot, Vector3 localCenter, Vector3 size,
            float hp, float coreShare, bool isVital, bool isWeakpoint, bool immuneConv, bool isGwReactor, float priorityBias)
        {
            var sp = new AC4AfSubPart
            {
                Id = id,
                DisplayName = label,
                Pivot = pivot,
                LocalCenterOffset = localCenter,
                HP = hp,
                MaxHP = hp,
                CoreShare = coreShare,
                IsVitalCore = isVital,
                IsWeakpoint = isWeakpoint,
                IsImmuneToConventional = immuneConv,
                IsGreatWallReactor = isGwReactor,
                TargetPriorityBias = priorityBias
            };

            var colGo = new GameObject($"AF_Hitbox_{id}");
            colGo.transform.SetParent(pivot, false);
            colGo.transform.localPosition = localCenter;
            sp.AimAnchor = colGo.transform;

            var bc = colGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(Mathf.Max(14f, size.x), Mathf.Max(14f, size.y), Mathf.Max(14f, size.z));
            bc.isTrigger = false;
            sp.Colliders.Add(bc);

            var recv = colGo.AddComponent<AC4AfDamageReceiver>();
            recv.AfUnit = _unit;
            recv.SubPart = sp;
            _unit.RegisterDamageable(recv);

            if (!immuneConv && _unit.partLookup.Count < 10)
            {
                var upProxyGo = new GameObject($"AF_UnitPart_{id}");
                upProxyGo.transform.SetParent(colGo.transform, false);
                var up = upProxyGo.AddComponent<UnitPart>();
                up.parentUnit = _unit;
                up.rb = _unit.rb;
                up.hitPoints = 999999f;
                _unit.partLookup.Add(up);
                sp.ProxyUnitPart = up;
            }

            _unit.SubParts.Add(sp);
            return sp;
        }

        private void AddTurretFromDummies(
            AC4AfSubPart sp, Transform pivY, Transform pivX, List<AC4DummyDef> dummies,
            AC4AfWeaponKind kind, float interval, float range, float dmg, float spd, float blastR, int burst, bool antiAir,
            bool fixedYaw = false, int maxMuzzles = 4, Transform[] orderedBones = null)
        {
            var t = new AC4AfTurret
            {
                SubPart = sp,
                PivotY = pivY,
                PivotX = pivX,
                Kind = kind,
                FireInterval = interval,
                Cooldown = UnityEngine.Random.Range(0.6f, interval),
                Range = range,
                Damage = dmg,
                ProjSpeed = spd,
                BlastRadius = blastR,
                BurstCount = burst,
                IsAntiAir = antiAir,
                AllowYawRotation = !fixedYaw
            };

            if (dummies != null)
            {
                foreach (var dm in dummies)
                {
                    if (dm.refId >= 100 && t.Muzzles.Count < maxMuzzles)
                    {
                        Transform dmParent = (orderedBones != null && dm.parentBone >= 0 && dm.parentBone < orderedBones.Length && orderedBones[dm.parentBone] != null)
                            ? orderedBones[dm.parentBone]
                            : pivX;
                        Vector3 mPos = dm.localPos;
                        if (dmParent != null && dmParent.name.IndexOf("barrel", StringComparison.OrdinalIgnoreCase) >= 0 && mPos.z > 320f)
                            mPos = new Vector3(mPos.x, mPos.y, 95f);
                        var mg = new GameObject($"Muz_{dm.refId}");
                        mg.transform.SetParent(dmParent, false);
                        mg.transform.localPosition = mPos;
                        if (dm.localDir.sqrMagnitude > 0.01f)
                            mg.transform.localRotation = Quaternion.LookRotation(dm.localDir.normalized);
                        t.Muzzles.Add(mg.transform);
                    }
                }
            }
            if (t.Muzzles.Count == 0)
            {
                var mg = new GameObject("Muz_Default");
                mg.transform.SetParent(pivX, false);
                mg.transform.localPosition = new Vector3(0f, 10f, 18f);
                t.Muzzles.Add(mg.transform);
            }

            _unit.Turrets.Add(t);
            sp?.LinkedTurrets.Add(t);
        }

        private static AC4ModelData SpawnFlverModel(string meshId, Transform parent, Dictionary<string, Transform> boneMap, out List<AC4DummyDef> dummies)
            => SpawnFlverModel(meshId, parent, boneMap, out dummies, out _, addSurfaceColliders: false);

        private static AC4ModelData SpawnFlverModel(string meshId, Transform parent, Dictionary<string, Transform> boneMap, out List<AC4DummyDef> dummies, out Transform[] orderedBones, bool addSurfaceColliders = false)
        {
            var mdl = AC4BinaryLoader.LoadMesh(meshId);
            if (mdl == null)
            {
                dummies = new List<AC4DummyDef>();
                orderedBones = Array.Empty<Transform>();
                return null;
            }

            dummies = mdl.dummies;
            var boneObjs = new Transform[mdl.bones.Count];
            orderedBones = boneObjs;
            for (int i = 0; i < mdl.bones.Count; i++)
            {
                var bd = mdl.bones[i];
                Transform bPar = (bd.parentIdx >= 0 && bd.parentIdx < i && boneObjs[bd.parentIdx] != null) ? boneObjs[bd.parentIdx] : parent;
                var bgo = new GameObject(bd.name);
                bgo.transform.SetParent(bPar, false);
                bgo.transform.localPosition = bd.restPos;
                bgo.transform.localRotation = bd.restRot;
                boneObjs[i] = bgo.transform;
                if (!boneMap.ContainsKey(bd.name))
                    boneMap[bd.name] = bgo.transform;
            }

            Dictionary<int, (Vector3 min, Vector3 max, float topY, bool valid)> kanpanDeckBounds = null;
            if (addSurfaceColliders && string.Equals(meshId, "af_e4240", StringComparison.OrdinalIgnoreCase))
                kanpanDeckBounds = new Dictionary<int, (Vector3, Vector3, float, bool)>();

            for (int i = 0; i < mdl.submeshes.Count; i++)
            {
                var sm = mdl.submeshes[i];
                Transform bPar = (sm.boneIdx >= 0 && sm.boneIdx < boneObjs.Length && boneObjs[sm.boneIdx] != null) ? boneObjs[sm.boneIdx] : parent;
                var smGo = new GameObject($"AfSub_{sm.matName}");
                smGo.transform.SetParent(bPar, false);
                var mf = smGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sm.mesh;
                var mr = smGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = AC4Colorizer.GetMaterial(sm.texPrefix, sm.alphaBlend, null);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

                if (kanpanDeckBounds != null && sm.boneIdx >= 0 && sm.boneIdx < boneObjs.Length
                    && boneObjs[sm.boneIdx] != null
                    && boneObjs[sm.boneIdx].name.StartsWith("kanpan", StringComparison.OrdinalIgnoreCase)
                    && sm.mesh != null)
                {
                    Bounds b = sm.mesh.bounds;
                    // Focus on flat horizontal flight deck slabs (ignore small raised tower rails)
                    if (b.size.z > 50f && b.size.x > 40f && b.size.y < 32f && b.max.y <= 8.5f)
                    {
                        if (!kanpanDeckBounds.TryGetValue(sm.boneIdx, out var acc) || !acc.valid)
                            kanpanDeckBounds[sm.boneIdx] = (b.min, b.max, b.max.y, true);
                        else
                            kanpanDeckBounds[sm.boneIdx] = (
                                Vector3.Min(acc.min, b.min),
                                Vector3.Max(acc.max, b.max),
                                Mathf.Max(acc.topY, b.max.y),
                                true);
                    }
                }
            }

            if (addSurfaceColliders)
                AddSurfaceColliders(meshId, parent, boneObjs, kanpanDeckBounds);

            return mdl;
        }

        private static void AddSurfaceColliders(
            string meshId, Transform hullT, Transform[] boneObjs,
            Dictionary<int, (Vector3 min, Vector3 max, float topY, bool valid)> kanpanDeckBounds)
        {
            PhysicMaterial surfMat = GameAssets.i != null ? GameAssets.i.terrainMaterial : null;
            void MakeDeckBox(Transform p, string name, Vector3 center, Vector3 size)
            {
                var go = new GameObject($"AF_DeckCol_{name}");
                go.layer = PhysicsLayers.Ships;
                go.transform.SetParent(p, false);
                go.transform.localPosition = center;
                var bc = go.AddComponent<BoxCollider>();
                bc.size = size;
                bc.isTrigger = false;
                if (surfMat != null) bc.sharedMaterial = surfMat;
            }

            if (kanpanDeckBounds != null)
            {
                foreach (var kv in kanpanDeckBounds)
                {
                    if (!kv.Value.valid || kv.Key < 0 || kv.Key >= boneObjs.Length || boneObjs[kv.Key] == null) continue;
                    Vector3 mn = kv.Value.min;
                    Vector3 mx = kv.Value.max;
                    float topY = kv.Value.topY;
                    Vector3 size = new Vector3(Mathf.Max(40f, mx.x - mn.x), 16f, Mathf.Max(80f, mx.z - mn.z));
                    Vector3 center = new Vector3((mn.x + mx.x) * 0.5f, topY - 8f, (mn.z + mx.z) * 0.5f);
                    MakeDeckBox(boneObjs[kv.Key], boneObjs[kv.Key].name, center, size);
                }
                // Central bridge runway connecting fore & aft spread strips cleanly
                MakeDeckBox(hullT, "Motherwill_CenterDeck", new Vector3(0f, 366f, 0f), new Vector3(185f, 36f, 490f));
                return;
            }

            switch (meshId.ToLowerInvariant())
            {
                case "af_e4070":
                    MakeDeckBox(hullT, "GigaBase_MainDeck", new Vector3(0f, 174f, 0f), new Vector3(210f, 24f, 490f));
                    break;
                case "af_e4080":
                    MakeDeckBox(hullT, "GreatWall_LocomotiveRoof", new Vector3(0f, 314f, 0f), new Vector3(240f, 22f, 920f));
                    break;
                case "af_e4081":
                case "af_e4082":
                    // Fore/aft armored roofs & side catwalks (central trench stays open for reactor core targeting!)
                    MakeDeckBox(hullT, "GreatWall_ForeDeck", new Vector3(0f, 310f, 342f), new Vector3(240f, 22f, 285f));
                    MakeDeckBox(hullT, "GreatWall_AftDeck", new Vector3(0f, 310f, -342f), new Vector3(240f, 22f, 285f));
                    MakeDeckBox(hullT, "GreatWall_WallL", new Vector3(-115f, 244f, 0f), new Vector3(36f, 20f, 400f));
                    MakeDeckBox(hullT, "GreatWall_WallR", new Vector3(115f, 244f, 0f), new Vector3(36f, 20f, 400f));
                    break;
                case "af_e4140":
                    MakeDeckBox(hullT, "Answerer_Wings", new Vector3(0f, 298f, 0f), new Vector3(1320f, 18f, 170f));
                    MakeDeckBox(hullT, "Answerer_Saucer", new Vector3(0f, 212f, 0f), new Vector3(340f, 20f, 340f));
                    break;
                case "af_e4180":
                case "af_e4185":
                    MakeDeckBox(hullT, "Crab_UpperDeck", new Vector3(0f, 175f, 0f), new Vector3(210f, 20f, 360f));
                    break;
                case "af_e4220":
                    MakeDeckBox(hullT, "Stigro_Deck", new Vector3(0f, 92f, 0f), new Vector3(160f, 18f, 450f));
                    break;
                case "af_e4100":
                    MakeDeckBox(hullT, "Jet_Deck", new Vector3(0f, 75f, 0f), new Vector3(120f, 16f, 260f));
                    break;
                case "af_e4200":
                    MakeDeckBox(hullT, "Eclipse_WingDeck", new Vector3(0f, 32f, 0f), new Vector3(520f, 18f, 230f));
                    break;
            }
        }

        private static Transform FindFirstBone(List<string> names, Dictionary<string, Transform> map)
        {
            for (int i = 0; i < names.Count; i++)
                if (map.TryGetValue(names[i], out var t) && t != null) return t;
            return null;
        }

        private static Transform FindBonePrefix(Dictionary<string, Transform> map, string[] names)
        {
            for (int i = 0; i < names.Length; i++)
                if (map.TryGetValue(names[i], out var t) && t != null) return t;
            return null;
        }

        private static string CleanPartLabel(string rawBone, int idx)
        {
            string s = (rawBone ?? $"PART_{idx + 1}").ToUpperInvariant().Replace("_", " ");
            return s.Length > 24 ? s.Substring(0, 24) : s;
        }

        private void Update()
        {
            if (_unit == null || _unit.disabled || _unit.Networkdisabled || Time.timeScale <= 0.001f)
                return;

            float dt = Time.deltaTime;
            if (_introHoldFireTimer > 0f)
                _introHoldFireTimer = Mathf.Max(0f, _introHoldFireTimer - dt);

            if (_unit.CoreAP <= 0f)
            {
                HandleArmsFortDestroyed();
                return;
            }

            // Acquire hostile target (respecting Boscali/Primeva/NeutralEvil)
            _scanTimer -= dt;
            if (_primaryTarget == null || _primaryTarget.disabled || _primaryTarget.Networkdisabled || _scanTimer <= 0f)
            {
                _scanTimer = 1.4f;
                _primaryTarget = AcquireBestTarget();
            }

            StepMovement(dt);
            StepMainAnimation(dt);
            StepSolDiosOrbitDrones(dt);
            StepTurrets(dt);
            StepSpecialAttacks(dt);
            StepDamagedPartSmoke(dt);
        }

        private void HandleArmsFortDestroyed()
        {
            Vector3 blastOrigin = transform.position + Vector3.up * (_def.CruiseAlt > 10f ? 25f : 55f);
            for (int k = 0; k < 5; k++)
            {
                Vector3 off = UnityEngine.Random.insideUnitSphere * (_def.RadarRadius * 0.45f);
                AC4VfxBank.SpawnExplosion(blastOrigin + off, 5.2f, new Color(1f, 0.55f, 0.18f), Vector3.up, true);
            }
            AC4SfxBank.PlayCue("se_bombs", 5, blastOrigin, 1.0f);
            try { _unit.ReportKilled(); } catch { }
            _unit.MarkKilledOrRemoved();

            if (!AC4Session.IsSelfOrAlly(_unit))
            {
                AC4SaveData.Current.credits += _def.KillBounty;
                AC4SaveData.MarkDirty();
                AC4Session.SetToast($"ARMS FORT DESTROYED: {_def.DisplayName} (+{_def.KillBounty:N0} COAM)", 5.5f);
            }
            else
            {
                AC4Session.SetToast($"ALLIED {_def.DisplayName} LOST IN ACTION!", 4.5f);
            }
            AC4VoiceManager.Play("af_destroyed", 10f, highPriority: true);
            Destroy(gameObject);
        }

        private Unit AcquireBestTarget()
        {
            List<Unit> pool = UnitRegistry.allUnits;
            if (NetworkSceneSingleton<LevelInfo>.i != null)
            {
                BattlefieldGrid.GetUnitsInRangeNonAlloc(transform.position.ToGlobalPosition(), 8500f, _scanPool);
                pool = _scanPool;
            }

            Unit best = null;
            float bestScore = float.MinValue;
            bool neutralEvil = _role == AC4AfFactionRole.NeutralEvil;
            FactionHQ myHq = _unit.RecordedHQ;

            if (pool != null)
            {
                for (int i = 0; i < pool.Count; i++)
                {
                    var u = pool[i];
                    if (u == null || u == _unit || !AC4Session.IsTargetableHostile(u, myHq, neutralEvil)) continue;
                    float d = Mathf.Max(80f, Vector3.Distance(transform.position, u.transform.position));
                    if (d > 8500f) continue;
                    float bias = (u == AC4Session.PlayerUnit) ? 3.2f : (u is AC4NextUnit ? 2.1f : (u is Aircraft ? 1.4f : 1.0f));
                    float sc = (bias * 4000f) / d;
                    if (sc > bestScore)
                    {
                        bestScore = sc;
                        best = u;
                    }
                }
                if (pool == _scanPool) _scanPool.Clear();
            }
            return best;
        }

        private void StepMovement(float dt)
        {
            if (_def.MoveMode == AC4AfMoveMode.RoadTrain)
            {
                StepGreatWallRoadTrain(dt);
                return;
            }

            Vector3 tgtPos = _primaryTarget != null ? _primaryTarget.transform.position : transform.position + transform.forward * 1500f;
            Vector3 toTgt = tgtPos - transform.position;
            toTgt.y = 0f;
            float flatDist = toTgt.magnitude;
            float desiredYaw = _yawDeg;

            if (toTgt.sqrMagnitude > 16f)
            {
                if (_def.MoveMode == AC4AfMoveMode.AerialCruise || _def.MoveMode == AC4AfMoveMode.NavalSkim)
                {
                    // Broadside/circle when closer than 1200m, close in when far
                    float lookYaw = Mathf.Atan2(toTgt.x, toTgt.z) * Mathf.Rad2Deg;
                    desiredYaw = flatDist < 1200f ? lookYaw + 72f : lookYaw;
                }
                else if (flatDist > 900f)
                {
                    desiredYaw = Mathf.Atan2(toTgt.x, toTgt.z) * Mathf.Rad2Deg;
                }
            }

            float turnDegPerSec = _def.MoveMode == AC4AfMoveMode.NavalSkim || _def.MoveMode == AC4AfMoveMode.AerialCruise ? 24f : 8f;
            _yawDeg = Mathf.MoveTowardsAngle(_yawDeg, desiredYaw, turnDegPerSec * dt);
            transform.rotation = Quaternion.Euler(0f, _yawDeg, 0f);

            float moveFactor = (_def.MoveMode == AC4AfMoveMode.Walker || _def.MoveMode == AC4AfMoveMode.GroundTrack) && flatDist < 950f ? 0.35f : 1.0f;
            Vector3 horizVel = transform.forward * (_def.MoveSpeed * moveFactor);
            Vector3 nextPos = transform.position + horizVel * dt;

            float gY = SampleTerrainY(nextPos);
            if (_def.MoveMode == AC4AfMoveMode.AerialHover || _def.MoveMode == AC4AfMoveMode.AerialCruise)
            {
                float wantY = Mathf.Max(Datum.LocalSeaY + _def.CruiseAlt, gY + _def.CruiseAlt);
                nextPos.y = Mathf.Lerp(transform.position.y, wantY, Mathf.Min(1f, dt * 1.2f));
            }
            else if (_def.MoveMode == AC4AfMoveMode.NavalSkim)
            {
                nextPos.y = Mathf.Lerp(transform.position.y, Mathf.Max(Datum.LocalSeaY, gY) + _def.CruiseAlt, Mathf.Min(1f, dt * 4f));
            }
            else
            {
                nextPos.y = Mathf.Lerp(transform.position.y, gY, Mathf.Min(1f, dt * 6f));
            }

            _vel = (nextPos - transform.position) / Mathf.Max(dt, 0.001f);
            transform.position = nextPos;
            _unit.SetVelAndAlt(_vel, Mathf.Max(0f, transform.position.y - gY));
        }

        private void StepGreatWallRoadTrain(float dt)
        {
            if (_roadWaypoints.Count < 2)
                return;

            Vector3 wp = _roadWaypoints[_roadIdx];
            Vector3 toWp = wp - transform.position;
            toWp.y = 0f;
            if (toWp.magnitude < 110f)
            {
                _roadIdx++;
                if (_roadIdx >= _roadWaypoints.Count)
                {
                    _roadWaypoints.Reverse();
                    _roadIdx = 1;
                }
                wp = _roadWaypoints[_roadIdx];
                toWp = wp - transform.position;
                toWp.y = 0f;
            }

            if (toWp.sqrMagnitude > 1f)
            {
                float targetYaw = Mathf.Atan2(toWp.x, toWp.z) * Mathf.Rad2Deg;
                _yawDeg = Mathf.MoveTowardsAngle(_yawDeg, targetYaw, 38f * dt);
            }

            Vector3 fwd = Quaternion.Euler(0f, _yawDeg, 0f) * Vector3.forward;
            Vector3 nextPos = transform.position + fwd * (_def.MoveSpeed * dt);
            float gY = SampleTerrainY(nextPos);
            nextPos.y = Mathf.Lerp(transform.position.y, gY, Mathf.Min(1f, dt * 10f));
            _vel = (nextPos - transform.position) / Mathf.Max(dt, 0.001f);
            transform.position = nextPos;
            transform.rotation = Quaternion.Euler(0f, _yawDeg, 0f);
            _unit.SetVelAndAlt(_vel, 4f);

            // Append breadcrumb every ~16m and snap each articulated car smoothly along the road trail!
            if (_trainTrail.Count == 0 || Vector3.Distance(_trainTrail[_trainTrail.Count - 1], nextPos) >= 16f)
            {
                _trainTrail.Add(nextPos);
                if (_trainTrail.Count > 520) _trainTrail.RemoveAt(0);
            }

            float s = _def.Scale;
            float halfAxle = 105f * s;
            for (int c = 0; c < _trainCarRoots.Count && c < GwCarModelOffsets.Length; c++)
            {
                var car = _trainCarRoots[c];
                if (car == null) continue;
                float carDist = GetGreatWallCarDistance(c);
                SampleTrailAtDistance(carDist, out Vector3 cPos, out Vector3 cFwd);
                SampleTrailAtDistance(Mathf.Max(0f, carDist - halfAxle), out Vector3 forePos, out _);
                SampleTrailAtDistance(carDist + halfAxle, out Vector3 aftPos, out _);

                float yMid = SampleTerrainY(cPos);
                float yFore = SampleTerrainY(forePos);
                float yAft = SampleTerrainY(aftPos);
                cPos.y = yMid - 1.5f;
                car.position = cPos;

                Vector3 chord = forePos - aftPos;
                chord.y = Mathf.Clamp(yFore - yAft, -48f, 48f);
                Vector3 useDir = chord.sqrMagnitude > 1f ? chord.normalized : cFwd.normalized;
                if (useDir.sqrMagnitude > 0.01f)
                    car.rotation = Quaternion.LookRotation(useDir, Vector3.up);

                // Articulate forward coupler bogies (koshi02/koshi03/renketu) onto the ahead car's -485 rear hitch on road curves
                if (c > 0 && c < _trainCarBogies.Count && _trainCarRoots[c - 1] != null)
                {
                    Vector3 aheadRearWorld = _trainCarRoots[c - 1].TransformPoint(new Vector3(0f, 0f, -485f));
                    var (bogieFwd, bogieCoupler) = _trainCarBogies[c];
                    ArticulateCouplerBogie(bogieFwd, aheadRearWorld, dt);
                    ArticulateCouplerBogie(bogieCoupler, aheadRearWorld, dt);
                }
            }

            // Maul any ground vehicles or units foolishly parked on the highway in front of Great Wall
            _maulTimer -= dt;
            if (_maulTimer <= 0f && NetworkSceneSingleton<LevelInfo>.i != null)
            {
                _maulTimer = 0.25f;
                _scanPool.Clear();
                BattlefieldGrid.GetUnitsInRangeNonAlloc(nextPos.ToGlobalPosition(), 95f, _scanPool);
                for (int i = 0; i < _scanPool.Count; i++)
                {
                    var u = _scanPool[i];
                    if (u != null && u != _unit && !(u is Aircraft) && u != AC4Session.PlayerUnit && AC4Session.IsTargetableHostile(u, _unit.RecordedHQ, true))
                        AC4Weapons.ApplyUnitAreaDamage(u, 0f, 240f, 50f, 400f, _unit.persistentID);
                }
                _scanPool.Clear();
            }
        }

        private static void ArticulateCouplerBogie(Transform bogie, Vector3 aheadRearWorld, float dt)
        {
            if (bogie == null || bogie.parent == null) return;
            Vector3 localDir = bogie.parent.InverseTransformDirection(aheadRearWorld - bogie.position);
            localDir.y = 0f;
            if (localDir.sqrMagnitude < 1f) return;
            float yaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -28f, 28f);
            bogie.localRotation = Quaternion.Slerp(bogie.localRotation, Quaternion.Euler(0f, yaw, 0f), Mathf.Min(1f, dt * 8f));
        }

        private void SampleTrailAtDistance(float distBack, out Vector3 pos, out Vector3 fwd)
        {
            if (_trainTrail.Count < 2 || distBack <= 1f)
            {
                pos = transform.position;
                fwd = transform.forward;
                return;
            }
            float rem = distBack;
            for (int i = _trainTrail.Count - 1; i > 0; i--)
            {
                Vector3 a = _trainTrail[i];
                Vector3 b = _trainTrail[i - 1];
                float seg = Vector3.Distance(a, b);
                if (seg <= 0.01f) continue;
                if (rem <= seg)
                {
                    float t = rem / seg;
                    pos = Vector3.Lerp(a, b, t);
                    fwd = (a - b).normalized;
                    return;
                }
                rem -= seg;
            }
            pos = _trainTrail[0];
            fwd = (_trainTrail[1] - _trainTrail[0]).normalized;
        }

        private void StepMainAnimation(float dt)
        {
            if (_mainAnim != null && _rootBones.Count > 0)
            {
                float animRate = _mainAnim.fps > 0.01f && _mainAnim.fps < 4f
                    ? Mathf.Clamp(6.5f / _mainAnim.fps, 0.85f, 14f)
                    : 0.85f;
                _mainAnimT += dt * animRate;
                bool separateRunways = _runwayAnimOpen != null || _runwayAnimSpread != null;
                foreach (var kv in _rootBones)
                {
                    if (kv.Value == null) continue;
                    if (separateRunways && kv.Key.StartsWith("kanpan", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!_mainAnim.byBone.TryGetValue(kv.Key, out var tr) || !tr.hasAnim) continue;
                    _mainAnim.EvaluateBone(kv.Key, _mainAnimT, true, out _, out Quaternion rot);
                    kv.Value.localRotation = rot;
                }
            }

            if ((_runwayAnimOpen != null || _runwayAnimSpread != null) && _rootBones.Count > 0)
            {
                const float openDur = 2.6f;
                const float spreadDur = 4.2f;
                _runwayDeployT = Mathf.Min(openDur + spreadDur, _runwayDeployT + dt);
                AC4AnimClip activeClip;
                float evalTime;
                if (_runwayAnimOpen != null && _runwayDeployT < openDur)
                {
                    activeClip = _runwayAnimOpen;
                    evalTime = (_runwayDeployT / openDur) * _runwayAnimOpen.Duration;
                }
                else
                {
                    activeClip = _runwayAnimSpread ?? _runwayAnimOpen;
                    float u = _runwayAnimOpen != null
                        ? Mathf.Clamp01((_runwayDeployT - openDur) / spreadDur)
                        : Mathf.Clamp01(_runwayDeployT / spreadDur);
                    evalTime = u * (activeClip != null ? activeClip.Duration : 1f);
                }
                if (activeClip != null)
                {
                    foreach (var kv in _rootBones)
                    {
                        if (kv.Value == null || !kv.Key.StartsWith("kanpan", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!activeClip.byBone.TryGetValue(kv.Key, out var tr) || !tr.hasAnim) continue;
                        activeClip.EvaluateBone(kv.Key, evalTime, false, out _, out Quaternion rot);
                        kv.Value.localRotation = rot;
                    }
                }
            }
        }

        private void StepSolDiosOrbitDrones(float dt)
        {
            if (_unit.OrbitDrones.Count == 0) return;
            Vector3 carrierPos = transform.position;
            Vector3 tgtPos = _primaryTarget != null ? AC4FCS.GetTargetAimPoint(_primaryTarget) : carrierPos + transform.forward * 600f;

            for (int i = 0; i < _unit.OrbitDrones.Count; i++)
            {
                var d = _unit.OrbitDrones[i];
                if (d == null || d.Root == null || d.SubPart == null || d.SubPart.Destroyed)
                {
                    if (d?.Root != null && d.Root.activeSelf) d.Root.SetActive(false);
                    continue;
                }

                d.AngleOffset += dt * 0.24f;
                Vector3 wantPos = carrierPos + new Vector3(
                    Mathf.Cos(d.AngleOffset) * d.OrbitRadius,
                    d.OrbitHeight + Mathf.Sin(Time.time * 0.9f + i) * 28f,
                    Mathf.Sin(d.AngleOffset) * d.OrbitRadius);
                d.Root.transform.position = Vector3.Lerp(d.Root.transform.position, wantPos, Mathf.Min(1f, dt * 1.8f));

                Vector3 lookDir = (tgtPos - d.Root.transform.position).normalized;
                if (lookDir.sqrMagnitude > 0.01f)
                    d.Root.transform.rotation = Quaternion.Slerp(d.Root.transform.rotation, Quaternion.LookRotation(lookDir), dt * 2.5f);

                // Cycle Sol Dios Orbit petals: 4.5s closed shielded -> 3.5s OPEN (exposing Kojima cannon!)
                d.CycleTimer = (d.CycleTimer + dt) % 8.0f;
                bool open = d.CycleTimer >= 4.5f;
                d.IsOpeningOrOpen = open;
                d.SubPart.OrbitOpen = open;
                if (open && !d.VoicePlayedForCycle && _primaryTarget == AC4Session.PlayerUnit)
                {
                    d.VoicePlayedForCycle = true;
                    AC4VoiceManager.Play("af_sol_dios_open", 20f, highPriority: true);
                }
                else if (!open)
                {
                    d.VoicePlayedForCycle = false;
                }

                var clip = open ? (d.ClipFire ?? d.ClipOpen) : d.ClipIdle;
                if (clip != null)
                {
                    d.AnimTime += dt;
                    foreach (var kv in d.Bones)
                    {
                        if (kv.Value == null || !clip.byBone.TryGetValue(kv.Key, out var tr) || !tr.hasAnim) continue;
                        clip.EvaluateBone(kv.Key, d.AnimTime, open, out _, out Quaternion rot);
                        kv.Value.localRotation = rot;
                    }
                }
            }
        }

        private void StepTurrets(float dt)
        {
            if (_introHoldFireTimer > 0f)
                return;
            if (_primaryTarget == null || _primaryTarget.disabled || _primaryTarget.Networkdisabled)
                return;

            Vector3 tgtPos = AC4FCS.GetTargetAimPoint(_primaryTarget);
            Vector3 tgtVel = AC4FCS.GetUnitVelocity(_primaryTarget);
            float mul = AC4EnemyManager.CurrentDifficulty switch
            {
                AC4Difficulty.Easy => 1.50f,
                AC4Difficulty.Hard => 0.88f,
                AC4Difficulty.Raven => 0.74f,
                AC4Difficulty.HeIsHim => 0.62f,
                _ => 1.05f
            };

            for (int i = 0; i < _unit.Turrets.Count; i++)
            {
                var t = _unit.Turrets[i];
                if (t == null || t.Disabled) continue;
                if (t.SubPart != null && t.SubPart.IsSolDiosOrbit && !t.SubPart.OrbitOpen)
                    continue;

                Vector3 origin = t.Muzzles.Count > 0 && t.Muzzles[0] != null ? t.Muzzles[0].position : (t.PivotX != null ? t.PivotX.position : transform.position);
                float dist = Vector3.Distance(origin, tgtPos);
                if (dist > t.Range) continue;

                // Deliberate heavy-fortress azimuth traverse so agile boosting out-turns turrets
                if (t.AllowYawRotation && t.PivotY != null && t.PivotY != transform && t.PivotY.parent != null && t.SubPart != null && !t.SubPart.IsSolDiosOrbit)
                {
                    Vector3 localDir = t.PivotY.parent.InverseTransformDirection(tgtPos - t.PivotY.position);
                    localDir.y = 0f;
                    if (localDir.sqrMagnitude > 1f)
                        t.PivotY.localRotation = Quaternion.Slerp(t.PivotY.localRotation, Quaternion.LookRotation(localDir.normalized, Vector3.up), dt * 0.92f);
                }

                if (t.BurstRemaining > 0)
                {
                    t.BurstTimer -= dt;
                    if (t.BurstTimer <= 0f)
                    {
                        t.BurstRemaining--;
                        t.BurstTimer = t.BurstGap;
                        FireTurretShot(t, tgtPos, tgtVel);
                    }
                    continue;
                }

                t.Cooldown -= dt;
                if (t.Cooldown <= 0f)
                {
                    t.Cooldown = Mathf.Max(0.45f, t.FireInterval * mul);
                    t.BurstRemaining = Mathf.Max(0, t.BurstCount - 1);
                    t.BurstTimer = t.BurstGap;
                    FireTurretShot(t, tgtPos, tgtVel);
                }
            }
        }

        private void FireTurretShot(AC4AfTurret t, Vector3 tgtPos, Vector3 tgtVel)
        {
            Transform muz = t.Muzzles[UnityEngine.Random.Range(0, t.Muzzles.Count)] ?? t.PivotX ?? transform;
            Vector3 mPos = muz.position;
            float distToTgt = Vector3.Distance(mPos, tgtPos);
            float leadT = Mathf.Clamp(distToTgt / Mathf.Max(140f, t.ProjSpeed), 0f, 1.8f);
            // Worsen tracking: under-lead unpredictably + range-proportional aim jitter so fast boosting dodges volleys!
            float leadErr = UnityEngine.Random.Range(0.48f, 0.92f);
            Vector3 aimErr = UnityEngine.Random.insideUnitSphere * Mathf.Clamp(distToTgt * 0.024f, 8f, 68f);
            Vector3 aimPt = tgtPos + tgtVel * (leadT * leadErr) + aimErr;
            Vector3 rawDir = (aimPt - mPos).normalized;
            Vector3 dir = t.Kind == AC4AfWeaponKind.VlsMissile
                ? rawDir
                : Vector3.RotateTowards(muz.forward, rawDir, (t.AllowYawRotation ? 36f : 48f) * Mathf.Deg2Rad, 0f);

            if (t.Kind == AC4AfWeaponKind.KojimaBeam || t.Kind == AC4AfWeaponKind.HeavyLaser)
            {
                bool isKoji = t.Kind == AC4AfWeaponKind.KojimaBeam;
                Color c = isKoji ? new Color(0.25f, 1.0f, 0.72f) : new Color(1.0f, 0.34f, 0.42f);
                float spr = isKoji ? 5.2f : 4.8f;
                Vector3 rayDir = Quaternion.Euler(UnityEngine.Random.Range(-spr, spr), UnityEngine.Random.Range(-spr, spr), 0f) * dir;
                float rng = t.Range;
                Vector3 end = mPos + rayDir * rng;
                bool didHit = false;
                Vector3 hitNorm = Vector3.up;
                if (Physics.Raycast(mPos + rayDir * 6f, rayDir, out RaycastHit hit, rng, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(transform))
                {
                    didHit = true;
                    end = hit.point;
                    hitNorm = hit.normal;
                    AC4Weapons.ApplyDamageToHit(hit.collider, end, t.Damage, t.Damage * (isKoji ? 0.85f : 0.45f), t.Damage * 0.55f, _unit.persistentID);
                    ApplyBeamSplashDamage(end, t.BlastRadius, t.Damage * 0.75f, hit.collider.GetComponentInParent<Unit>());
                }
                if (isKoji)
                    AC4VfxBank.SpawnKojimaBlast(mPos, end, c, true, didHit, hitNorm, didHit);
                else
                    AC4VfxBank.SpawnEnergyBeam(mPos, end, c, 2.25f, 0.44f, didHit, hitNorm, didHit);
                AC4SfxBank.PlayCue("se_weapon", 14, mPos, 0.92f);
                if (_primaryTarget == AC4Session.PlayerUnit)
                    AC4VoiceManager.Play("af_cannon_warning", 16f);
            }
            else if (t.Kind == AC4AfWeaponKind.VlsMissile)
            {
                Vector3 vlsDir = (Vector3.up * 0.85f + rawDir * 0.35f).normalized;
                var mGo = new GameObject("AC4_AF_Missile");
                mGo.transform.position = mPos + vlsDir * 4f;
                mGo.transform.rotation = Quaternion.LookRotation(vlsDir);
                var mis = mGo.AddComponent<AC4Projectile>();
                // Lower turnDeg (68 deg/s) rewards Quick Boost / OB / flares while impacts deal massive boss damage
                mis.InitMissile(transform, _primaryTarget, vlsDir * 220f, Mathf.Max(340f, t.ProjSpeed), 68f, t.Damage, t.BlastRadius, new Color(1f, 0.52f, 0.22f), _unit.persistentID, flareable: true, countAsEnemyMissile: true);
                AC4SfxBank.PlayCue("se_weapon", 5, mPos, 0.78f);
            }
            else
            {
                bool explosive = t.Kind == AC4AfWeaponKind.ArtilleryShell || t.Kind == AC4AfWeaponKind.HeavyRailCannon;
                Color c = t.Kind == AC4AfWeaponKind.HeavyRailCannon ? new Color(0.45f, 0.92f, 1f) : new Color(1f, 0.65f, 0.25f);
                float spr = t.Kind == AC4AfWeaponKind.RotaryCiws ? 6.2f : 4.8f;
                Vector3 shotDir = Quaternion.Euler(UnityEngine.Random.Range(-spr, spr), UnityEngine.Random.Range(-spr, spr), 0f) * dir;
                AC4VfxBank.SpawnMuzzleFlash(mPos, Quaternion.LookRotation(shotDir), c, t.Kind == AC4AfWeaponKind.ArtilleryShell ? 3.2f : 1.9f, t.Kind == AC4AfWeaponKind.HeavyRailCannon);
                var pGo = new GameObject("AC4_AF_Proj");
                pGo.transform.position = mPos + shotDir * 8f;
                pGo.transform.rotation = Quaternion.LookRotation(shotDir);
                var proj = pGo.AddComponent<AC4Projectile>();
                proj.InitKinetic(transform, shotDir * t.ProjSpeed, t.Damage, t.Damage * 0.65f, explosive ? t.BlastRadius : 0f, c, explosive, 6.5f, null, _unit.persistentID);
                AC4SfxBank.PlayCue("se_weapon", explosive ? 40 : 39, mPos, 0.84f);
            }
        }

        private void ApplyBeamSplashDamage(Vector3 center, float radius, float dmg, Unit alreadyHitUnit)
        {
            if (radius <= 1f) return;
            int cnt = Physics.OverlapSphereNonAlloc(center, radius, _splashHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            _splashUnitDedup.Clear();
            bool neutralEvil = _role == AC4AfFactionRole.NeutralEvil;
            for (int i = 0; i < cnt; i++)
            {
                var c = _splashHits[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                var u = c.GetComponentInParent<Unit>();
                if (u == null || u == _unit || u == alreadyHitUnit || !_splashUnitDedup.Add(u)) continue;
                if (!AC4Session.IsTargetableHostile(u, _unit.RecordedHQ, neutralEvil)) continue;
                float d = Vector3.Distance(center, u.transform.position);
                float fall = Mathf.Clamp(1f - (d / radius) * 0.65f, 0.25f, 1f);
                AC4Weapons.ApplyUnitAreaDamage(u, dmg * fall * 0.35f, dmg * fall * 0.75f, dmg * fall * 0.25f, dmg * fall * 0.5f, _unit.persistentID);
            }
            _splashUnitDedup.Clear();
        }

        private void StepSpecialAttacks(float dt)
        {
            // Answerer releases periodic colossal Kojima Assault Armor discharge when targets get close (with 2.4s warning telegraph!)
            if (_def.Kind != AC4ArmsFortKind.Answerer || _introHoldFireTimer > 0f) return;
            if (_aaTelegraphTimer > 0f)
            {
                _aaTelegraphTimer -= dt;
                if (_aaTelegraphTimer <= 0f)
                {
                    Vector3 blastCenter = transform.position;
                    AC4VfxBank.SpawnAssaultArmorBlast(blastCenter, new Color(0.25f, 1.0f, 0.75f), 540f);
                    AC4SfxBank.PlayCue("se_bombs", 5, blastCenter, 1.0f);
                    BattlefieldGrid.GetUnitsInRangeNonAlloc(blastCenter.ToGlobalPosition(), 560f, _scanPool);
                    for (int i = 0; i < _scanPool.Count; i++)
                    {
                        var u = _scanPool[i];
                        if (u != null && u != _unit && AC4Session.IsTargetableHostile(u, _unit.RecordedHQ, _role == AC4AfFactionRole.NeutralEvil))
                            AC4Weapons.ApplyUnitAreaDamage(u, 0f, 520f, 180f, 360f, _unit.persistentID, blastCenter, 280f, 240f);
                    }
                    _scanPool.Clear();
                }
                return;
            }

            _aaWaveTimer -= dt;
            if (_aaWaveTimer > 0f) return;

            if (_primaryTarget != null && Vector3.Distance(transform.position, _primaryTarget.transform.position) < 620f)
            {
                _aaWaveTimer = 24f;
                _aaTelegraphTimer = 2.4f;
                if (_primaryTarget == AC4Session.PlayerUnit)
                {
                    AC4VoiceManager.Play("af_cannon_warning", 14f, highPriority: true);
                    AC4Session.SetToast("ANSWERER CHARGING KOJIMA ASSAULT ARMOR — PULL CLEAR!", 2.4f);
                }
            }
            else
            {
                _aaWaveTimer = 2.0f;
            }
        }

        private void StepDamagedPartSmoke(float dt)
        {
            _smokeTimer -= dt;
            if (_smokeTimer > 0f) return;
            _smokeTimer = 2.2f;
            int emitted = 0;
            for (int i = 0; i < _unit.SubParts.Count && emitted < 2; i++)
            {
                var sp = _unit.SubParts[i];
                if (sp != null && sp.Destroyed && sp.AimAnchor != null && UnityEngine.Random.value < 0.45f)
                {
                    AC4VfxBank.SpawnExplosion(sp.AimAnchor.position + UnityEngine.Random.insideUnitSphere * 8f, 1.25f, new Color(1f, 0.45f, 0.14f), Vector3.up, false);
                    emitted++;
                }
            }
        }

        private float SampleTerrainY(Vector3 pos)
        {
            int c = Physics.RaycastNonAlloc(pos + Vector3.up * 600f, Vector3.down, _groundHits, 2400f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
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

    /// <summary>
    /// Controls Arms Fort progression spawns, Wandering rolls, faction caps, COAM requisition, and Cheat Menu spawning.
    /// Rules enforced:
    /// - Boscali player + Hard+ + 50 NEXT kills (no grunts) + 10 deathless NEXT kills => 60% Sol Dios / 40% Motherwill (Primeva).
    /// - Primeva player + Hard+ + 50 NEXT kills + 10 deathless NEXT kills => Answerer / Stigro (permanently Boscali; NEVER Primeva).
    /// - Every 10 min (600s) Wandering roll: 7.77% Great Wall + slight chance for other bosses (total <= 40%).
    /// - Max 1 unique natural AF spawn per match, and max 1 active AF per faction (1 Boscali + 1 Primeva + 1 NeutralEvil = max 3 active).
    /// </summary>
    public static class AC4ArmsFortManager
    {
        public static int MatchNextKills { get; private set; }
        public static int DeathlessNextKills { get; private set; }
        public static float WanderingTimerSec { get; private set; } = 600f;
        public static float WanderingBannerTimer { get; set; }
        public static string LastDestroyedPartHud { get; set; }
        public static bool BypassUniqueCapCheat { get; set; }
        public static bool CheatMenuOpen { get; set; }

        private static readonly HashSet<AC4ArmsFortKind> _spawnedThisMatch = new HashSet<AC4ArmsFortKind>();
        private static bool _spawningAf;

        public static void OnMissionReset()
        {
            MatchNextKills = 0;
            DeathlessNextKills = 0;
            WanderingTimerSec = 600f;
            WanderingBannerTimer = 0f;
            LastDestroyedPartHud = null;
            _spawnedThisMatch.Clear();
            _spawningAf = false;
        }

        public static void NotifyPlayerDeathOrEject()
        {
            if (DeathlessNextKills > 0)
            {
                DeathlessNextKills = 0;
                AC4Session.SetToast("DEATHLESS NEXT STREAK RESET (0 / 10)", 2.8f);
            }
        }

        public static void NotifyNextKill(bool byPlayer)
        {
            if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
                return;

            MatchNextKills++;
            if (byPlayer)
                DeathlessNextKills++;

            TryTriggerProgressionAf();
        }

        public static void CheatCompleteKillReq()
        {
            MatchNextKills = Math.Max(MatchNextKills, 50);
            DeathlessNextKills = Math.Max(DeathlessNextKills, 10);
            AC4Session.SetToast("CHEAT: NEXT KILLS SET TO 50 / DEATHLESS 10!", 2.5f);
            TryTriggerProgressionAf();
        }

        public static void Tick(float dt)
        {
            if (WanderingBannerTimer > 0f)
                WanderingBannerTimer = Mathf.Max(0f, WanderingBannerTimer - dt);

            if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
                return;

            WanderingTimerSec -= dt;
            if (WanderingTimerSec <= 0f)
            {
                WanderingTimerSec = 600f;
                RollWanderingEncounter();
            }
        }

        public static void ResolveHQs(out FactionHQ boscali, out FactionHQ primeva)
        {
            boscali = null;
            primeva = null;
            try
            {
                var hqs = FactionRegistry.GetAllHQs();
                if (hqs == null) return;
                foreach (var h in hqs)
                {
                    if (h?.faction?.factionName == null) continue;
                    string fn = h.faction.factionName;
                    if (fn.IndexOf("Boscali", StringComparison.OrdinalIgnoreCase) >= 0) boscali = h;
                    else if (fn.IndexOf("Primeva", StringComparison.OrdinalIgnoreCase) >= 0) primeva = h;
                }
            }
            catch { }
        }

        public static AC4AfFactionRole GetPlayerFactionRole()
        {
            ResolveHQs(out var bos, out var pri);
            var phq = AC4Session.PlayerFaction;
            if (phq != null && phq == pri) return AC4AfFactionRole.Primeva;
            if (phq != null && phq == bos) return AC4AfFactionRole.Boscali;
            string pName = phq?.faction?.factionName ?? "";
            return pName.IndexOf("Primeva", StringComparison.OrdinalIgnoreCase) >= 0
                ? AC4AfFactionRole.Primeva
                : AC4AfFactionRole.Boscali;
        }

        public static int CountActiveForRole(AC4AfFactionRole role)
        {
            AC4ArmsFortUnit.ActiveAFs.RemoveAll(a => a == null || a.disabled || !a.gameObject.activeInHierarchy);
            int c = 0;
            for (int i = 0; i < AC4ArmsFortUnit.ActiveAFs.Count; i++)
                if (AC4ArmsFortUnit.ActiveAFs[i].FactionRole == role) c++;
            return c;
        }

        public static bool IsAlreadySpawnedThisMatch(AC4ArmsFortKind kind) => _spawnedThisMatch.Contains(kind);

        private static void TryTriggerProgressionAf()
        {
            if (AC4EnemyManager.CurrentDifficulty < AC4Difficulty.Hard) return;
            if (MatchNextKills < 50 || DeathlessNextKills < 10) return;

            var playerRole = GetPlayerFactionRole();
            if (playerRole == AC4AfFactionRole.Boscali)
            {
                if (CountActiveForRole(AC4AfFactionRole.Primeva) >= 1) return;
                // 60% Sol Dios Orbit, 40% Spirit of Motherwill
                AC4ArmsFortKind first = UnityEngine.Random.value < 0.60f ? AC4ArmsFortKind.SolDiosOrbit : AC4ArmsFortKind.SpiritOfMotherwill;
                AC4ArmsFortKind second = first == AC4ArmsFortKind.SolDiosOrbit ? AC4ArmsFortKind.SpiritOfMotherwill : AC4ArmsFortKind.SolDiosOrbit;
                if (!_spawnedThisMatch.Contains(first))
                    TrySpawnArmsFort(first, AC4AfFactionRole.Primeva, false, out _);
                else if (!_spawnedThisMatch.Contains(second))
                    TrySpawnArmsFort(second, AC4AfFactionRole.Primeva, false, out _);
            }
            else
            {
                // Player is Primeva -> opposing permanently-Boscali Answerer / Stigro!
                if (CountActiveForRole(AC4AfFactionRole.Boscali) >= 1) return;
                AC4ArmsFortKind first = UnityEngine.Random.value < 0.50f ? AC4ArmsFortKind.Answerer : AC4ArmsFortKind.Stigro;
                AC4ArmsFortKind second = first == AC4ArmsFortKind.Answerer ? AC4ArmsFortKind.Stigro : AC4ArmsFortKind.Answerer;
                if (!_spawnedThisMatch.Contains(first))
                    TrySpawnArmsFort(first, AC4AfFactionRole.Boscali, false, out _);
                else if (!_spawnedThisMatch.Contains(second))
                    TrySpawnArmsFort(second, AC4AfFactionRole.Boscali, false, out _);
            }
        }

        public static void RollWanderingEncounter()
        {
            float roll = UnityEngine.Random.Range(0f, 100f);
            // Total spawn probability per 10-min check is strictly 39.77% <= 40%!
            if (roll < 7.77f)
            {
                WanderingBannerTimer = 8.5f;
                AC4VoiceManager.Play("af_spawn_wandering", 12f, highPriority: true);
                if (!TrySpawnArmsFort(AC4ArmsFortKind.GreatWall, AC4AfFactionRole.NeutralEvil, false, out _))
                    AC4Session.SetToast("WANDERING...", 5.0f);
                return;
            }

            if (roll >= 39.77f)
                return;

            // Remaining 32.0% chance distributed across other unspawned bosses whose faction slot is free
            var cands = new List<(AC4ArmsFortKind k, AC4AfFactionRole r)>(10);
            foreach (var d in AC4ArmsFortCatalog.AllDefs)
            {
                if (d.Kind == AC4ArmsFortKind.GreatWall) continue;
                if (_spawnedThisMatch.Contains(d.Kind)) continue;
                AC4AfFactionRole r = d.DefaultFaction;
                if (d.CannotSpawnAsPrimeva && r == AC4AfFactionRole.Primeva) r = AC4AfFactionRole.Boscali;
                if (d.CannotSpawnAsBoscali && r == AC4AfFactionRole.Boscali) r = AC4AfFactionRole.Primeva;
                if (CountActiveForRole(r) < 1)
                    cands.Add((d.Kind, r));
            }
            if (cands.Count == 0) return;

            var pick = cands[UnityEngine.Random.Range(0, cands.Count)];
            WanderingBannerTimer = 7.0f;
            TrySpawnArmsFort(pick.k, pick.r, false, out _);
        }

        public static bool CanRequisitionForPlayerFaction(AC4ArmsFortDef def, AC4AfFactionRole playerRole, out string reason)
        {
            if (def.CannotSpawnAsPrimeva && playerRole == AC4AfFactionRole.Primeva)
            {
                reason = "BOSCALI ONLY (CANNOT SPAWN AS PRIMEVA)";
                return false;
            }
            if (def.CannotSpawnAsBoscali && playerRole == AC4AfFactionRole.Boscali)
            {
                reason = "PRIMEVA ONLY";
                return false;
            }
            if (AC4SaveData.Current.credits < def.CoamCost)
            {
                reason = $"NEED {def.CoamCost:N0} COAM";
                return false;
            }
            if (CountActiveForRole(playerRole) >= 1)
            {
                reason = "1 ACTIVE AF PER FACTION LIMIT";
                return false;
            }
            if (!BypassUniqueCapCheat && _spawnedThisMatch.Contains(def.Kind))
            {
                reason = "ALREADY SPAWNED THIS MATCH";
                return false;
            }
            reason = "READY";
            return true;
        }

        public static bool TryRequisitionAllied(AC4ArmsFortKind kind, out string statusMsg)
        {
            var def = AC4ArmsFortCatalog.GetDef(kind);
            var role = GetPlayerFactionRole();
            if (!CanRequisitionForPlayerFaction(def, role, out string reason))
            {
                statusMsg = reason;
                AC4Session.SetToast(reason, 3.0f);
                return false;
            }
            if (!TrySpawnArmsFort(kind, role, false, out statusMsg))
                return false;

            AC4SaveData.Current.credits -= def.CoamCost;
            AC4SaveData.Save();
            return true;
        }

        public static bool TrySpawnArmsFort(AC4ArmsFortKind kind, AC4AfFactionRole role, bool isCheat, out string statusMsg)
        {
            if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
            {
                statusMsg = "START A MISSION FIRST TO DEPLOY ARMS FORTS!";
                AC4Session.SetToast(statusMsg, 3.0f);
                return false;
            }

            var def = AC4ArmsFortCatalog.GetDef(kind);
            if (def.CannotSpawnAsPrimeva && role == AC4AfFactionRole.Primeva)
            {
                statusMsg = $"{def.Code} IS PERMANENTLY BOSCALI (CANNOT SPAWN AS PRIMEVA)!";
                AC4Session.SetToast(statusMsg, 3.5f);
                return false;
            }
            if (!isCheat && !BypassUniqueCapCheat && _spawnedThisMatch.Contains(kind))
            {
                statusMsg = $"{def.Code} UNIQUE SPAWN CAP (1 PER MATCH) REACHED.";
                return false;
            }
            if (CountActiveForRole(role) >= 1)
            {
                statusMsg = $"FACTION {role} ALREADY HAS 1 ACTIVE ARMS FORT!";
                if (isCheat) AC4Session.SetToast(statusMsg, 3.0f);
                return false;
            }
            if (_spawningAf)
            {
                statusMsg = "ARMS FORT DEPLOYMENT IN PROGRESS...";
                return false;
            }

            _spawningAf = true;
            var co = AC4Plugin.StartManagedCoroutine(SpawnArmsFortCoroutine(def, role, isCheat));
            if (co == null)
            {
                _spawningAf = false;
                statusMsg = "COULD NOT START AF COROUTINE.";
                return false;
            }
            statusMsg = $"DEPLOYING {def.DisplayName} [{role}]...";
            return true;
        }

        public static void DespawnAllArmsForts()
        {
            for (int i = AC4ArmsFortUnit.ActiveAFs.Count - 1; i >= 0; i--)
            {
                var u = AC4ArmsFortUnit.ActiveAFs[i];
                if (u == null) continue;
                u.MarkKilledOrRemoved();
                UnityEngine.Object.Destroy(u.gameObject);
            }
            AC4ArmsFortUnit.ActiveAFs.Clear();
            AC4Session.SetToast("ALL ACTIVE ARMS FORTS CLEARED.", 2.5f);
        }

        private static IEnumerator SpawnArmsFortCoroutine(AC4ArmsFortDef def, AC4AfFactionRole role, bool isCheat)
        {
            var preloadIds = new List<string>(def.PreloadModels.Length);
            for (int i = 0; i < def.PreloadModels.Length; i++)
                preloadIds.Add($"af_{def.PreloadModels[i]}");

            var task = AC4BinaryLoader.PreloadMeshBytesAsync(preloadIds.ToArray());
            while (!task.IsCompleted)
            {
                if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
                {
                    _spawningAf = false;
                    yield break;
                }
                yield return null;
            }

            try
            {
                if (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
                    yield break;

                ResolveHQs(out var boscaliHq, out var primevaHq);
                FactionHQ targetHq = role == AC4AfFactionRole.Boscali ? boscaliHq : (role == AC4AfFactionRole.Primeva ? primevaHq : null);

                Vector3 anchor = AC4Session.PlayerNext != null
                    ? AC4Session.PlayerNext.transform.position
                    : (AC4Camera.MainCam != null ? AC4Camera.MainCam.transform.position : Vector3.zero);

                List<Vector3> gwRoad = null;
                Vector3 spawnPos;
                float spawnYaw;

                if (def.MoveMode == AC4AfMoveMode.RoadTrain)
                {
                    gwRoad = BuildRoadPathNear(anchor);
                    spawnPos = gwRoad[0];
                    Vector3 d0 = gwRoad[1] - gwRoad[0];
                    d0.y = 0f;
                    spawnYaw = d0.sqrMagnitude > 0.01f ? Mathf.Atan2(d0.x, d0.z) * Mathf.Rad2Deg : 0f;
                }
                else
                {
                    float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float dist = isCheat ? UnityEngine.Random.Range(3200f, 4400f) : UnityEngine.Random.Range(5500f, 8200f);
                    spawnPos = anchor + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                    float surf = Datum.LocalSeaY;
                    if (Physics.Raycast(spawnPos + Vector3.up * 800f, Vector3.down, out RaycastHit hit, 3000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        surf = Mathf.Max(Datum.LocalSeaY, hit.point.y);
                    spawnPos.y = surf + def.CruiseAlt;
                    Vector3 toAnchor = anchor - spawnPos;
                    toAnchor.y = 0f;
                    spawnYaw = toAnchor.sqrMagnitude > 1f ? Mathf.Atan2(toAnchor.x, toAnchor.z) * Mathf.Rad2Deg : 0f;
                }

                var root = new GameObject($"AC4_AF_{def.Kind}_{role}");
                root.transform.SetPositionAndRotation(spawnPos, Quaternion.Euler(0f, spawnYaw, 0f));
                var rb = root.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                root.AddComponent<NetworkIdentity>();

                var unit = root.AddComponent<AC4ArmsFortUnit>();
                unit.InitArmsFort(def, role, targetHq);

                var ai = root.AddComponent<AC4ArmsFortAI>();
                ai.Init(def, unit, role, spawnPos, spawnYaw, gwRoad);

                _spawnedThisMatch.Add(def.Kind);
                AC4VoiceManager.Play(def.SpawnVoiceKey, 6f, highPriority: true);
                AC4Session.SetToast(def.SubtitleText, 5.5f);
                if (def.Kind == AC4ArmsFortKind.GreatWall)
                    WanderingBannerTimer = 8.5f;
                AC4BossIntro.Trigger(unit);

                AC4Plugin.Log?.LogInfo($"Spawned Arms Fort {def.DisplayName} [{role}] at {spawnPos}");
            }
            catch (Exception ex)
            {
                AC4Plugin.Log?.LogError($"Arms Fort spawn failed ({def.Kind}): {ex}");
            }
            finally
            {
                _spawningAf = false;
            }
        }

        private static List<Vector3> BuildRoadPathNear(Vector3 anchor)
        {
            var pts = new List<Vector3>(128);
            var net = NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.roadNetwork : null;
            if (net != null && net.roads != null && net.roads.Count > 0)
            {
                // Pick best long road segment reasonably near the combat zone (1.5km - 9km)
                Road bestRoad = null;
                float bestScore = float.MaxValue;
                for (int i = 0; i < net.roads.Count; i++)
                {
                    var r = net.roads[i];
                    if (r == null || r.points == null || r.points.Count < 3) continue;
                    Vector3 mid = r.points[r.points.Count / 2].ToLocalPosition();
                    float d = Vector3.Distance(mid, anchor);
                    float score = Mathf.Abs(d - 3600f) - r.points.Count * 20f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestRoad = r;
                    }
                }

                if (bestRoad != null)
                {
                    var visited = new HashSet<Road> { bestRoad };
                    for (int p = 0; p < bestRoad.points.Count; p++)
                        pts.Add(bestRoad.points[p].ToLocalPosition());

                    Node curNode = bestRoad.endNode;
                    Road curRoad = bestRoad;
                    for (int chain = 0; chain < 10 && curNode != null && curNode.connectionsLookup != null; chain++)
                    {
                        Road nextR = null;
                        foreach (var kv in curNode.connectionsLookup)
                        {
                            var cand = kv.Key;
                            if (cand != null && cand != curRoad && !visited.Contains(cand) && cand.points != null && cand.points.Count >= 2)
                            {
                                nextR = cand;
                                break;
                            }
                        }
                        if (nextR == null) break;
                        visited.Add(nextR);
                        bool fromStart = Vector3.Distance(nextR.points[0].ToLocalPosition(), pts[pts.Count - 1])
                                      <= Vector3.Distance(nextR.points[nextR.points.Count - 1].ToLocalPosition(), pts[pts.Count - 1]);
                        if (fromStart)
                        {
                            for (int k = 1; k < nextR.points.Count; k++)
                                pts.Add(nextR.points[k].ToLocalPosition());
                            curNode = nextR.endNode;
                        }
                        else
                        {
                            for (int k = nextR.points.Count - 2; k >= 0; k--)
                                pts.Add(nextR.points[k].ToLocalPosition());
                            curNode = nextR.startNode;
                        }
                        curRoad = nextR;
                    }
                }
            }

            if (pts.Count < 4)
            {
                pts.Clear();
                for (int i = 0; i < 16; i++)
                {
                    float a = i * (Mathf.PI * 2f / 16f);
                    pts.Add(anchor + new Vector3(Mathf.Cos(a) * 3200f, 0f, Mathf.Sin(a) * 3200f));
                }
            }
            return pts;
        }
    }

    /// <summary>
    /// Shared IMGUI renderer for the Arms Forts Requisition &amp; Cheat Spawner UI (used in Garage ARMS FORTS tab and Shift+9 quick menu).
    /// </summary>
    public class AC4AfCheatWindow : MonoBehaviour
    {
        private Vector2 _scroll;

        private void OnGUI()
        {
            if (!AC4ArmsFortManager.CheatMenuOpen || AC4GarageUI.IsOpen)
                return;

            float w = Mathf.Min(780f, Screen.width - 60f);
            float h = Mathf.Min(640f, Screen.height - 60f);
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            GUI.Box(r, "");
            GUILayout.BeginArea(new Rect(r.x + 12f, r.y + 10f, r.width - 24f, r.height - 20f));
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>ARMS FORT CHEAT &amp; REQUISITION MENU  [Shift+9]</b>   |   COAM: {AC4SaveData.Current.credits:N0}");
            GUILayout.FlexibleSpace();
            GUI.backgroundColor = new Color(0.92f, 0.32f, 0.28f);
            if (GUILayout.Button("CLOSE", GUILayout.Width(72), GUILayout.Height(24)))
                AC4ArmsFortManager.CheatMenuOpen = false;
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            _scroll = GUILayout.BeginScrollView(_scroll);
            DrawArmsFortPanelContents();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        public static void DrawArmsFortPanelContents()
        {
            var playerRole = AC4ArmsFortManager.GetPlayerFactionRole();
            int bCnt = AC4ArmsFortManager.CountActiveForRole(AC4AfFactionRole.Boscali);
            int pCnt = AC4ArmsFortManager.CountActiveForRole(AC4AfFactionRole.Primeva);
            int nCnt = AC4ArmsFortManager.CountActiveForRole(AC4AfFactionRole.NeutralEvil);

            GUILayout.Box(
                $"PLAYER FACTION: {playerRole}  |  NEXT KILLS: {AC4ArmsFortManager.MatchNextKills}/50 (NO GRUNTS)  |  DEATHLESS: {AC4ArmsFortManager.DeathlessNextKills}/10  |  DIFFICULTY: {AC4EnemyManager.CurrentDifficulty}\n" +
                $"ACTIVE AFs (MAX 1/FACTION): BOSCALI {bCnt}/1   PRIMEVA {pCnt}/1   NEUTRAL EVIL {nCnt}/1   |   WANDERING ROLL IN {AC4ArmsFortManager.WanderingTimerSec:F0}s (7.77% GREAT WALL, <=40% TOTAL)");

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(1f, 0.72f, 0.22f);
            if (GUILayout.Button("CHEAT: +50M COAM", GUILayout.Height(24)))
            {
                AC4SaveData.Current.credits += 50000000L;
                AC4SaveData.Save();
            }
            if (GUILayout.Button("CHEAT: ROLL WANDERING", GUILayout.Height(24)))
                AC4ArmsFortManager.RollWanderingEncounter();
            if (GUILayout.Button("CHEAT: SET 50/10 KILLS", GUILayout.Height(24)))
                AC4ArmsFortManager.CheatCompleteKillReq();
            GUI.backgroundColor = AC4ArmsFortManager.BypassUniqueCapCheat ? new Color(0.32f, 0.92f, 0.62f) : Color.white;
            if (GUILayout.Button($"BYPASS 1/MATCH: {(AC4ArmsFortManager.BypassUniqueCapCheat ? "ON" : "OFF")}", GUILayout.Height(24)))
                AC4ArmsFortManager.BypassUniqueCapCheat = !AC4ArmsFortManager.BypassUniqueCapCheat;
            GUI.backgroundColor = new Color(0.92f, 0.34f, 0.32f);
            if (GUILayout.Button("DESPAWN ALL AFs", GUILayout.Height(24)))
                AC4ArmsFortManager.DespawnAllArmsForts();
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label("<b>ALL 10 ARMS FORTS — LEGIT COAM REQUISITION &amp; INSTANT CHEAT SPAWNER:</b>");

            foreach (var d in AC4ArmsFortCatalog.AllDefs)
            {
                bool used = AC4ArmsFortManager.IsAlreadySpawnedThisMatch(d.Kind);
                GUILayout.BeginVertical("box");
                GUILayout.BeginHorizontal();
                string note = d.CannotSpawnAsPrimeva ? " [PERMA BOSCALI]"
                            : d.GreatWallNextNukeOnly ? " [NEXT/NUKE REACTOR ONLY]"
                            : d.CannotSpawnAsBoscali ? " [PRIMEVA BOSS]"
                            : " [WANDERING / MERC]";
                GUILayout.Label($"<b>{d.DisplayName}</b><size=10>{note}{(used ? "  [SPAWNED]" : "")}</size>");
                GUILayout.FlexibleSpace();

                bool canBuy = AC4ArmsFortManager.CanRequisitionForPlayerFaction(d, playerRole, out string buyReason);
                GUI.backgroundColor = canBuy ? new Color(0.28f, 0.85f, 0.62f) : new Color(0.55f, 0.55f, 0.58f);
                if (GUILayout.Button($"BUY {d.CoamCost / 1000000}M ({playerRole})", GUILayout.Width(175), GUILayout.Height(24)))
                    AC4ArmsFortManager.TryRequisitionAllied(d.Kind, out _);

                GUI.backgroundColor = d.CannotSpawnAsBoscali ? new Color(0.42f, 0.42f, 0.42f) : new Color(0.26f, 0.68f, 1.0f);
                if (GUILayout.Button("CHEAT: BOSCALI", GUILayout.Width(112), GUILayout.Height(24)))
                    AC4ArmsFortManager.TrySpawnArmsFort(d.Kind, AC4AfFactionRole.Boscali, true, out _);

                GUI.backgroundColor = d.CannotSpawnAsPrimeva ? new Color(0.45f, 0.25f, 0.25f) : new Color(0.95f, 0.52f, 0.22f);
                string priLbl = d.CannotSpawnAsPrimeva ? "NO PRIMEVA" : "CHEAT: PRIMEVA";
                if (GUILayout.Button(priLbl, GUILayout.Width(112), GUILayout.Height(24)))
                    AC4ArmsFortManager.TrySpawnArmsFort(d.Kind, AC4AfFactionRole.Primeva, true, out _);

                GUI.backgroundColor = new Color(0.92f, 0.24f, 0.42f);
                if (GUILayout.Button("CHEAT: ROGUE", GUILayout.Width(100), GUILayout.Height(24)))
                    AC4ArmsFortManager.TrySpawnArmsFort(d.Kind, AC4AfFactionRole.NeutralEvil, true, out _);

                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }

            if (AC4ArmsFortUnit.ActiveAFs.Count > 0)
            {
                GUILayout.Space(4);
                GUILayout.Label("<b>LIVE ARMS FORTS STATUS:</b>");
                for (int i = 0; i < AC4ArmsFortUnit.ActiveAFs.Count; i++)
                {
                    var af = AC4ArmsFortUnit.ActiveAFs[i];
                    if (af == null) continue;
                    int aliveP = 0;
                    for (int k = 0; k < af.SubParts.Count; k++)
                        if (af.SubParts[k] != null && !af.SubParts[k].Destroyed) aliveP++;
                    GUILayout.Label($"- {af.unitName}: CORE AP {(af.CoreAP / Mathf.Max(1f, af.MaxCoreAP)) * 100f:F0}% | ACTIVE PARTS {aliveP}/{af.SubParts.Count}");
                }
            }
        }
    }

    /// <summary>
    /// Aces High / AC4FA-style multi-cut cinematic intro camera and operator warning card triggered on Arms Fort deployment.
    /// </summary>
    public static class AC4BossIntro
    {
        private const float Cut1Dur = 2.35f;
        private const float TotalDur = 5.35f;

        private static bool _active;
        private static AC4ArmsFortUnit _target;
        private static AC4ArmsFortAI _targetAi;
        private static float _timer;
        private static int _lastStepFrame = -1;
        private static float _baseYawDeg;
        private static readonly RaycastHit[] _groundHits = new RaycastHit[8];
        private static GUIStyle _tagStyle;
        private static GUIStyle _titleStyle;
        private static GUIStyle _subStyle;
        private static GUIStyle _metaStyle;

        public static bool IsActive
        {
            get
            {
                if (!_active) return false;
                if (_target == null || _target.disabled || _target.Networkdisabled || AC4GarageUI.IsOpen ||
                    GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
                {
                    End();
                    return false;
                }
                return true;
            }
        }

        public static void Trigger(AC4ArmsFortUnit af)
        {
            if (af == null || AC4GarageUI.IsOpen || GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Uninitialized)
                return;
            _target = af;
            _targetAi = af.GetComponent<AC4ArmsFortAI>();
            _timer = 0f;
            _baseYawDeg = af.transform.eulerAngles.y;
            _active = true;
            AC4SfxBank.Play2D("se_fe", 10, 0.58f);
        }

        public static void End()
        {
            _active = false;
            _target = null;
            _targetAi = null;
        }

        public static void UpdateAndApplyCamera(Camera cam)
        {
            if (!IsActive || cam == null) return;
            if (_lastStepFrame != Time.frameCount)
            {
                _lastStepFrame = Time.frameCount;
                _timer += Time.unscaledDeltaTime;
            }

            if (_timer >= 0.45f && (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape)))
            {
                End();
                return;
            }
            if (_timer >= TotalDur)
            {
                End();
                return;
            }

            var def = _target.Def;
            bool isAerial = def != null && def.CruiseAlt > 30f;
            bool isTrain = def != null && def.MoveMode == AC4AfMoveMode.RoadTrain;
            float rScale = def != null ? Mathf.Clamp(def.RadarRadius, 120f, 280f) : 200f;

            Vector3 focus;
            Vector3 camOffset;
            float fov;

            if (_timer < Cut1Dur)
            {
                // Shot 1: dramatic low front-quarter hero reveal sweeping across the bow
                float u = Mathf.Clamp01(_timer / Cut1Dur);
                focus = isTrain && _targetAi != null ? _targetAi.GetTrainHeadPoint() : _target.transform.position;
                focus += Vector3.up * (isAerial ? 8f : rScale * 0.22f);

                float angDeg = _baseYawDeg + Mathf.Lerp(-36f, 18f, u);
                float dist = rScale * Mathf.Lerp(1.65f, 1.38f, u);
                float hOff = isAerial ? Mathf.Lerp(-48f, -12f, u) : Mathf.Lerp(18f, rScale * 0.34f, u);
                Vector3 dir = Quaternion.Euler(0f, angDeg, 0f) * Vector3.forward;
                camOffset = dir * dist + Vector3.up * hOff;
                fov = Mathf.Lerp(45f, 50f, u);
            }
            else
            {
                // Shot 2: high opposing oblique panorama showing unfolding runways / full armored train spine
                float u = Mathf.Clamp01((_timer - Cut1Dur) / (TotalDur - Cut1Dur));
                focus = isTrain && _targetAi != null ? _targetAi.GetTrainMidPoint() : _target.transform.position;
                focus += Vector3.up * (isAerial ? 14f : rScale * 0.32f);

                float angDeg = _baseYawDeg + Mathf.Lerp(134f, 68f, u);
                float dist = isTrain ? rScale * Mathf.Lerp(2.35f, 1.95f, u) : rScale * Mathf.Lerp(2.15f, 1.75f, u);
                float hOff = isAerial ? Mathf.Lerp(65f, 95f, u) : Mathf.Lerp(rScale * 0.58f, rScale * 0.72f, u);
                Vector3 dir = Quaternion.Euler(0f, angDeg, 0f) * Vector3.forward;
                camOffset = dir * dist + Vector3.up * hOff;
                fov = Mathf.Lerp(54f, 49f, u);
            }

            Vector3 camPos = focus + camOffset;
            float minY = SampleTerrainY(camPos) + 12f;
            if (camPos.y < minY) camPos.y = minY;

            cam.transform.position = camPos;
            cam.transform.LookAt(focus);
            cam.fieldOfView = fov;
        }

        private static float SampleTerrainY(Vector3 pos)
        {
            int c = Physics.RaycastNonAlloc(pos + Vector3.up * 600f, Vector3.down, _groundHits, 2400f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float y = Datum.LocalSeaY;
            for (int i = 0; i < c; i++)
            {
                var h = _groundHits[i];
                if (h.collider != null && h.point.y > y)
                    y = h.point.y;
            }
            return y;
        }

        public static void DrawBannerGUI()
        {
            if (!IsActive || _target == null) return;
            var def = _target.Def;
            if (def == null) return;

            if (_tagStyle == null)
            {
                _tagStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 36, fontStyle = FontStyle.Bold };
                _subStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
                _metaStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
            }

            float inAlpha = Mathf.Clamp01(_timer / 0.32f);
            float outAlpha = Mathf.Clamp01((TotalDur - _timer) / 0.32f);
            float a = Mathf.Min(inAlpha, outAlpha);

            float sw = Screen.width;
            float sh = Screen.height;
            float barH = Mathf.Round(sh * 0.115f * a);

            GUI.color = new Color(0.01f, 0.02f, 0.03f, 0.96f * a);
            GUI.DrawTexture(new Rect(0f, 0f, sw, barH), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, sh - barH, sw, barH), Texture2D.whiteTexture);

            bool hostile = !AC4Session.IsSelfOrAlly(_target);
            Color accent = hostile ? new Color(1f, 0.28f, 0.24f, a) : new Color(0.28f, 0.95f, 0.75f, a);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(0f, barH, sw, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, sh - barH - 2f, sw, 2f), Texture2D.whiteTexture);

            float cardX = 54f;
            float cardY = sh - barH - 122f;
            GUI.color = new Color(0.02f, 0.04f, 0.06f, 0.78f * a);
            GUI.DrawTexture(new Rect(cardX, cardY, 720f, 106f), Texture2D.whiteTexture);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(cardX, cardY, 5f, 106f), Texture2D.whiteTexture);

            GUI.color = Color.white;
            _tagStyle.normal.textColor = accent;
            _titleStyle.normal.textColor = new Color(0.96f, 0.98f, 1f, a);
            _subStyle.normal.textColor = new Color(1f, 0.80f, 0.34f, a);
            _metaStyle.normal.textColor = new Color(0.75f, 0.88f, 0.92f, 0.9f * a);

            GUI.Label(new Rect(cardX + 18f, cardY + 8f, 680f, 22f),
                hostile ? "// WARNING : ARMS FORT DEPLOYMENT CONFIRMED //" : "// ALLIED ARMS FORT ON STATION //", _tagStyle);
            GUI.Label(new Rect(cardX + 18f, cardY + 26f, 680f, 44f), def.DisplayName, _titleStyle);
            GUI.Label(new Rect(cardX + 18f, cardY + 68f, 680f, 22f), def.SubtitleText, _subStyle);
            string cls = def.MoveMode.ToString().ToUpperInvariant();
            GUI.Label(new Rect(cardX + 18f, cardY + 86f, 680f, 18f),
                $"FACTION: {_target.FactionRole}   //   AP: {_target.MaxCoreAP:N0}   //   MOBILITY: {cls}", _metaStyle);

            _metaStyle.alignment = TextAnchor.MiddleRight;
            GUI.Label(new Rect(sw - 340f, sh - barH + 6f, 300f, 24f), "[SPACE / BACKSPACE] SKIP", _metaStyle);
            _metaStyle.alignment = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }
    }

    public class AC4MotherwillCarrierHost : MonoBehaviour
    {
        public AC4ArmsFortUnit OwnerAf;
        public Transform DeckAnchor;
        public Rigidbody HostRb;

        private void FixedUpdate() => SyncPose();
        private void LateUpdate() => SyncPose();

        private void SyncPose()
        {
            if (OwnerAf == null || OwnerAf.disabled || DeckAnchor == null)
                return;
            transform.SetPositionAndRotation(DeckAnchor.position, DeckAnchor.rotation);
            if (HostRb != null)
                HostRb.velocity = OwnerAf.CurrentVelocity;
        }
    }
}
