using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace ArmoredCore4NO
{
    [Serializable]
    public class AC4CatalogData
    {
        public string version;
        public string game;
        public Dictionary<string, List<AC4PartDef>> parts = new Dictionary<string, List<AC4PartDef>>();
        public List<AC4PresetDef> presets = new List<AC4PresetDef>();
        public List<AC4PaletteDef> palettes = new List<AC4PaletteDef>();
        public List<AC4MotionMeta> motions = new List<AC4MotionMeta>();
        public List<AC4SoundParam> acSounds = new List<AC4SoundParam>();
    }

    [Serializable]
    public class AC4PartDef
    {
        public int id;
        public string name;
        public string maker;
        public string category;
        public string subCategory;
        public string description;
        public int weight;
        public int enDrain;
        public int price;
        public int ap;
        public int shellDef;
        public int energyDef;
        public int paRect;
        public int paAntiDiff;
        public string meshId;
        public string meshIdR;
        public string meshIdL;
        public string meshIdRB;
        public string meshIdLB;
        public List<string> animClips = new List<string>();

        // Legs
        public string legClass;
        public string motionBank;
        public int motionId;
        public int allowedPayload;
        public int maxPayload;
        public int movePerf;
        public int turnPerf;
        public int brakePerf;
        public int jumpPerf;
        public int landStab;
        public int hitStab;
        public int shootStab;

        // Head / Core / Arms
        public int stability;
        public int monoeyeSfx;
        public bool isWeaponArm;
        public int enSupply;
        public int manip;
        public int recoilCtrl;
        public int aiming;

        // FCS
        public int multiLock;
        public int lockMax;
        public int secondLockTime;
        public int missileLockSpd;
        public int lockDist;
        public int bladeRange;
        public int radarRange;
        public int antiEcm;

        // Generator
        public int enCapacity;
        public int enOutput;
        public int paRecover;
        public int allowedEpWaste;
        public int activeSe;

        // Boosters
        public int horizPower;
        public int vertPower;
        public int horizEn;
        public int vertEn;
        public int qbPower;
        public int qbEn;
        public int qbAccelFrames;
        public int fuelDrainDelay;

        // Overed Booster
        public int flyPower;
        public int flyEn;
        public int paWaste;
        public int prepareEn;
        public int prepareKp;
        public int firstPower;
        public int firstEn;
        public int firstKp;
        public int firstTime;

        // Weapon (null for non-weapons)
        public AC4WeaponDef weapon;
    }

    [Serializable]
    public class AC4WeaponDef
    {
        public string dispType;
        public string prog;
        public int effectiveRange;
        public bool lockEnable;
        public int missileLockTime;
        public int bulletId;
        public AC4BulletDef bullet;
        public int sfxId;
        public int hitEffectId;
        public string damageType;
        public int damagePower;
        public int damageRadial;
        public int damageRecoil;
        public int damageDiff;
        public int damagePen;
        public float initSpeed;
        public int onceCnt;
        public int autoCnt;
        public int autoInterval;
        public int reloadFrames;
        public int recoil;
        public int precision;
        public int epDrain;
        public int ammoCost;
        public int magCartridges;
        public int magBullets;
        public int magReloadFrames;
        public int kojiRefill;
        public int kojiDrain;
        public int kojiMaxRate;
        public int shootSe;
        public int reloadSe;
        public int chargeSe;
        public int radarRange;
        public int antiEcm;
    }

    [Serializable]
    public class AC4BulletDef
    {
        public string kind;
        public int prog;
        public float hitRadius;
        public float proxFuse;
        public float accel;
        public float homing;
        public float lockRange;
        public int initSpeed;
        public float aero;
        public float gravity;
    }

    [Serializable]
    public class AC4PresetDef
    {
        public int id;
        public string name;
        public string pilot;
        public string org;
        public int rank;
        public int head;
        public int core;
        public int arms;
        public int legs;
        public int fcs;
        public int generator;
        public int booster;
        public int backBooster;
        public int sideBooster;
        public int overedBooster;
        public int armUnitR;
        public int armUnitL;
        public int backUnitR;
        public int backUnitL;
        public int shoulder;
        public int hangerR;
        public int hangerL;
        public Dictionary<string, int> stabilizers = new Dictionary<string, int>();
        public List<int> tunings = new List<int>();
        public int colorId;
        public int emblemId;
    }

    [Serializable]
    public class AC4PaletteDef
    {
        public int id;
        public string @base;
        public string aid;
        public string support;
        public string optional;
        public string joint;
        public string eye;
    }

    [Serializable]
    public class AC4MotionMeta
    {
        public int id;
        public string name;
        public int ap2Id;
        public bool loop;
        public int bstId;
    }

    [Serializable]
    public class AC4SoundParam
    {
        public int id;
        public int firstStep;
        public int walk;
        public int turn;
        public int land;
        public int brake;
        public int jump;
        public int death;
    }

    [Serializable]
    public class AC4ColorConfig
    {
        public string baseHex = "#485258";
        public string aidHex = "#8E99A2";
        public string supportHex = "#B43E2E";
        public string optionalHex = "#D2A84B";
        public string jointHex = "#24282C";
        public string eyeHex = "#34FFAA";

        [JsonIgnore] public Color BaseColor => ParseHex(baseHex, new Color(0.28f, 0.32f, 0.35f));
        [JsonIgnore] public Color AidColor => ParseHex(aidHex, new Color(0.56f, 0.60f, 0.64f));
        [JsonIgnore] public Color SupportColor => ParseHex(supportHex, new Color(0.70f, 0.24f, 0.18f));
        [JsonIgnore] public Color OptionalColor => ParseHex(optionalHex, new Color(0.82f, 0.66f, 0.30f));
        [JsonIgnore] public Color JointColor => ParseHex(jointHex, new Color(0.14f, 0.16f, 0.18f));
        [JsonIgnore] public Color EyeColor => ParseHex(eyeHex, new Color(0.20f, 1.0f, 0.68f));

        [JsonIgnore] public string HashKey => $"{baseHex}_{aidHex}_{supportHex}_{optionalHex}_{jointHex}_{eyeHex}";

        public static Color ParseHex(string h, Color fb)
        {
            if (!string.IsNullOrEmpty(h) && ColorUtility.TryParseHtmlString(h, out var c)) return c;
            return fb;
        }
    }

    [Serializable]
    public class AC4Loadout
    {
        public string name = "WHITE-GLINT / NEXT";
        public int headId = 10;
        public int coreId = 10;
        public int armsId = 10;
        public int legsId = 10;
        public int fcsId = 10;
        public int generatorId = 10;
        public int boosterId = 10;
        public int backBoosterId = 10;
        public int sideBoosterId = 10;
        public int overedBoosterId = 10;
        public int armUnitRId = 1010;
        public int armUnitLId = 1040;
        public int backUnitRId = 30;
        public int backUnitLId = 1020;
        public int shoulderId = 10;
        public int hangerRId = 0;
        public int hangerLId = 0;
        public Dictionary<string, int> stabilizers = new Dictionary<string, int>();
        public int[] frsTuning = new int[32];
        public AC4ColorConfig colors = new AC4ColorConfig();
        public string emblemName = "";
    }

    public enum AC4Regulation
    {
        Reg100 = 0,
        Reg115 = 1,
        Reg120 = 2,
        Reg140 = 3,
        ForAnswer = 4
    }

    public enum AC4GarageLighting
    {
        LineArkDaylight = 0,
        CradleOvercast = 1,
        RedHangar = 2
    }

    public enum AC4Difficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
        Raven = 3,
        HeIsHim = 4
    }

    public class AC4Specs
    {
        public int totalAP;
        public int totalWeight;
        public int bodyWeight;
        public int stabilizerWeight;
        public int maxPayload;
        public int totalEnDrain;
        public int enOutput;
        public int enRecovery;
        public int enCapacity;
        public int shellDef;
        public int energyDef;
        public float paMax;
        public float paRectification;
        public float paAntiDiffuse;
        public float paRegenPerSec;
        public float maxMoveSpeed;
        public float turnSpeedDeg;
        public float mainHorizThrust;
        public float mainVertThrust;
        public float sideThrust;
        public float backThrust;
        public float mainQbThrust;
        public float sideQbThrust;
        public float backQbThrust;
        public float obCruiseThrust;
        public float obBurstThrust;
        public float obMaxSpeed;
        public float obBurstSpeed;
        public float weightRatio;
        public float enLoadRatio;
        public float enEfficiency;
        public float cogRawX;
        public float cogRawZ;
        public float cogX;
        public float cogZ;
        public float cogOffset;
        public float stabilityFactor;
        public float weaponStability;
        public int lockMax;
        public float lockRange;
        public float lockTime;
        public float jumpSpeed;
        public bool overweight;
        public bool enDeficit;
    }

    // =========================================================================
    // 3D MESH & DUMMY STRUCTURES
    // =========================================================================
    public class AC4MeshSub
    {
        public int boneIdx;
        public string matName;
        public string texPrefix;
        public bool alphaBlend;
        public Mesh mesh;
    }

    public class AC4BoneDef
    {
        public string name;
        public int parentIdx;
        public Vector3 restPos;
        public Quaternion restRot = Quaternion.identity;
    }

    public class AC4DummyDef
    {
        public int refId;
        public int subId;
        public int parentBone;
        public Vector3 localPos;
        public Vector3 localDir;
    }

    public class AC4ModelData
    {
        public string id;
        public List<AC4BoneDef> bones = new List<AC4BoneDef>();
        public List<AC4MeshSub> submeshes = new List<AC4MeshSub>();
        public List<AC4DummyDef> dummies = new List<AC4DummyDef>();
    }

    // =========================================================================
    // ARMS FORTS (AC: FOR ANSWER BOSS SYSTEMS)
    // =========================================================================
    public enum AC4ArmsFortKind
    {
        SpiritOfMotherwill = 0,
        Answerer = 1,
        Stigro = 2,
        Cabracan = 3,
        LandCrab = 4,
        SolDiosOrbit = 5,
        GreatWall = 6,
        Eclipse = 7,
        Jet = 8,
        GigaBase = 9
    }

    public enum AC4AfFactionRole
    {
        Boscali = 0,
        Primeva = 1,
        NeutralEvil = 2
    }

    [Serializable]
    public class AC4AfApGroupDef
    {
        public int groupId;
        public float apRate;
        public List<string> objs = new List<string>();
    }

    [Serializable]
    public class AC4AfModelCatalogEntry
    {
        public List<string> bones = new List<string>();
        public float[] bbox;
        public float[] bmin;
        public float[] bmax;
        public int submeshCount;
        public int tris;
        public List<AC4AfApGroupDef> apGroups = new List<AC4AfApGroupDef>();
    }
}
