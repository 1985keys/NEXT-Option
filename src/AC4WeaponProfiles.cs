using System;
using UnityEngine;

namespace ArmoredCore4NO
{
    public enum AC4WeaponArchetype
    {
        Unknown,
        MachineGun,
        Gatling,
        ChainGun,
        AssaultCannon,
        Handgun,
        AssaultRifle,
        Rifle,
        SniperRifle,
        SniperCannon,
        Railgun,
        Shotgun,
        SlugGun,
        Buckshot,
        ShotMine,
        Bazooka,
        SpreadBazooka,
        Grenade,
        GrenadeCannon,
        HeavyGrenadeCannon,
        Rocket,
        LargeRocket,
        FlashRocket,
        ShockRocket,
        PulseWeapon,
        LaserRifle,
        HiLaserRifle,
        LaserCannon,
        HiLaserCannon,
        PlasmaRifle,
        PlasmaCannon,
        KojimaRifle,
        KojimaCannon,
        LaserBlade,
        KojimaBlade,
        PileBunker,
        Dozar,
        MissileStandard,
        MissileHand,
        MissilePM,
        MissileAS,
        MissileHighSpeed,
        MissileHighAct,
        MissileVertical,
        MissileScatter,
        MissileSpread,
        MissileVTF,
        MissileLarge,
        MissileKojima,
        MissileRelation,
        Flare,
        Utility
    }

    public struct AC4WeaponProfile
    {
        public AC4WeaponArchetype Archetype;
        public float CooldownSec;
        public float AiCooldownMinSec;
        public float BurstIntervalSec;
        public float MagReloadSec;
        public int PelletOrBeamCount;
        public int PlayerSalvoCount;
        public int AiSalvoCountRaven;
        public int AiSalvoCountStandard;
        public float Damage;
        public float PaBonusDamage;
        public float Penetration;
        public float BlastRadius;
        public float ProjectileSpeed;
        public float MissileMaxSpeed;
        public float HomingTurnDeg;
        public float MaxRange;
        public float AiRangeMin;
        public float AiRangeMax;
        public float EnergyCost;
        public bool IsRapidLoop;
        public bool IsExplosive;
        public bool IsMissile;
        public bool IsRocket;
        public bool IsLaserBeam;
        public bool IsPlasma;
        public bool IsKojima;
        public bool IsRailgun;
        public bool IsBlade;
        public bool IsPileBunker;
        public bool IsFlare;
        public bool IsUtility;
        public bool IsVerticalMissile;
        public bool IsHeavyMissile;
    }

    public static class AC4WeaponProfiles
    {
        /// <summary>
        /// AC4 catalog binary packs bit 256 (0x100) into onceCnt/autoCnt (e.g. 257=1, 260=4, 264=8, 272=16, 288=32).
        /// </summary>
        public static int UnpackCount(int raw)
        {
            if (raw <= 0) return 0;
            return raw >= 256 ? (raw & 0xFF) : raw;
        }

        public static AC4WeaponArchetype Classify(AC4PartDef part)
        {
            if (part?.weapon == null) return AC4WeaponArchetype.Unknown;
            string sc = (part.subCategory ?? "").Trim().ToUpperInvariant();
            string prog = (part.weapon.prog ?? "").Trim().ToUpperInvariant();
            string disp = (part.weapon.dispType ?? "").Trim().ToUpperInvariant();

            if (sc.Contains("FLARE") || disp == "FLARE") return AC4WeaponArchetype.Flare;
            if (sc.Contains("RADAR") || sc.Contains("BOOSTER") || sc.Contains("MOLDER") || sc.Contains("CHARGER") || sc.Contains("AMPLIFIER") || sc.Contains("VOB") || sc.Contains("ECM"))
                return AC4WeaponArchetype.Utility;

            // Melee
            if (sc.Contains("KOJIMA BLADE")) return AC4WeaponArchetype.KojimaBlade;
            if (sc.Contains("DOZAR")) return AC4WeaponArchetype.Dozar;
            if (prog == "PILE" || sc.Contains("BUNKER") || sc == "BLADE") return AC4WeaponArchetype.PileBunker;
            if (sc.Contains("BLADE") || prog == "BLD") return AC4WeaponArchetype.LaserBlade;

            // Missiles (specific variants before generic)
            if (sc.Contains("RELATION")) return AC4WeaponArchetype.MissileRelation;
            if (sc.Contains("KOJIMA MISSILE")) return AC4WeaponArchetype.MissileKojima;
            if (sc.Contains("LARGE MISSILE")) return AC4WeaponArchetype.MissileLarge;
            if (sc.Contains("HIGH SPEED")) return AC4WeaponArchetype.MissileHighSpeed;
            if (sc.Contains("HIGH ACT")) return AC4WeaponArchetype.MissileHighAct;
            if (sc.Contains("VERTICAL")) return AC4WeaponArchetype.MissileVertical;
            if (sc.Contains("SCATTER")) return AC4WeaponArchetype.MissileScatter;
            if (sc.Contains("SPREAD MISSILE")) return AC4WeaponArchetype.MissileSpread;
            if (sc.Contains("PM MISSILE")) return AC4WeaponArchetype.MissilePM;
            if (sc.Contains("AS MISSILE")) return AC4WeaponArchetype.MissileAS;
            if (sc.Contains("VTF MISSILE")) return AC4WeaponArchetype.MissileVTF;
            if (sc.Contains("HAND MISSILE")) return AC4WeaponArchetype.MissileHand;
            if (sc.Contains("MISSILE") || prog == "MIS")
            {
                if (sc.Contains("FLASH ROCKET")) return AC4WeaponArchetype.FlashRocket;
                if (sc.Contains("SHOCK ROCKET")) return AC4WeaponArchetype.ShockRocket;
                if (sc.Contains("LARGE ROCKET")) return AC4WeaponArchetype.LargeRocket;
                if (sc.Contains("ROCKET")) return AC4WeaponArchetype.Rocket;
                return AC4WeaponArchetype.MissileStandard;
            }

            // Special Rockets & Mines
            if (sc.Contains("FLASH ROCKET")) return AC4WeaponArchetype.FlashRocket;
            if (sc.Contains("SHOCK ROCKET")) return AC4WeaponArchetype.ShockRocket;
            if (sc.Contains("LARGE ROCKET")) return AC4WeaponArchetype.LargeRocket;
            if (sc.Contains("ROCKET")) return AC4WeaponArchetype.Rocket;
            if (sc.Contains("SHOT MINE")) return AC4WeaponArchetype.ShotMine;

            // Energy / Kojima
            if (sc.Contains("KOJIMA CANNON")) return AC4WeaponArchetype.KojimaCannon;
            if (sc.Contains("KOJIMA")) return AC4WeaponArchetype.KojimaRifle;
            if (sc.Contains("PLASMA CANNON")) return AC4WeaponArchetype.PlasmaCannon;
            if (sc.Contains("PLASMA")) return AC4WeaponArchetype.PlasmaRifle;
            if (sc.Contains("HI LASER CANNON") || sc.Contains("HI-LASER CANNON")) return AC4WeaponArchetype.HiLaserCannon;
            if (sc.Contains("HI LASER") || sc.Contains("HI-LASER")) return AC4WeaponArchetype.HiLaserRifle;
            if (sc.Contains("LASER CANNON")) return AC4WeaponArchetype.LaserCannon;
            if (sc.Contains("LASER")) return AC4WeaponArchetype.LaserRifle;
            if (sc.Contains("PULSE")) return AC4WeaponArchetype.PulseWeapon;

            // Ballistics & Explosives
            if (sc.Contains("RAIL")) return AC4WeaponArchetype.Railgun;
            if (sc.Contains("SNIPER CANNON")) return AC4WeaponArchetype.SniperCannon;
            if (sc.Contains("SNIPER")) return AC4WeaponArchetype.SniperRifle;
            if (sc.Contains("L GRENADE")) return AC4WeaponArchetype.HeavyGrenadeCannon;
            if (sc.Contains("GRENADE CANNON") || (sc.Contains("GRENADE") && prog == "CAN")) return AC4WeaponArchetype.GrenadeCannon;
            if (sc.Contains("GRENADE")) return AC4WeaponArchetype.Grenade;
            if (sc.Contains("SPREAD BAZOOKA")) return AC4WeaponArchetype.SpreadBazooka;
            if (sc.Contains("BAZOOKA")) return AC4WeaponArchetype.Bazooka;
            if (sc.Contains("SLUG GUN")) return AC4WeaponArchetype.SlugGun;
            if (sc.Contains("BUCKSHOT")) return AC4WeaponArchetype.Buckshot;
            if (sc.Contains("SHOTGUN")) return AC4WeaponArchetype.Shotgun;
            if (sc.Contains("ASSAULT CANNON")) return AC4WeaponArchetype.AssaultCannon;
            if (sc.Contains("CHAIN GUN")) return AC4WeaponArchetype.ChainGun;
            if (sc.Contains("GATLING")) return AC4WeaponArchetype.Gatling;
            if (sc.Contains("MACHINE GUN")) return AC4WeaponArchetype.MachineGun;
            if (sc.Contains("HANDGUN")) return AC4WeaponArchetype.Handgun;
            if (sc.Contains("ASSAULT RIFLE")) return AC4WeaponArchetype.AssaultRifle;
            if (sc.Contains("RIFLE")) return AC4WeaponArchetype.Rifle;

            return AC4WeaponArchetype.Rifle;
        }

        public static AC4WeaponProfile Resolve(AC4PartDef part, string slotName = "")
        {
            var p = new AC4WeaponProfile();
            if (part?.weapon == null) return p;

            var w = part.weapon;
            var arch = Classify(part);
            p.Archetype = arch;

            int rawOnce = UnpackCount(w.onceCnt);
            int rawAuto = UnpackCount(w.autoCnt);
            float relSec = Mathf.Max(0.03f, w.reloadFrames / 60f);
            float autoInt = w.autoInterval > 0 ? Mathf.Clamp(w.autoInterval / 60f, 0.04f, 0.25f) : 0.12f;
            float basePower = w.damagePower;
            float basePen = w.damagePen;
            float baseRad = w.damageRadial;
            float baseVel = w.initSpeed;
            float baseRng = w.effectiveRange;
            bool isBack = !string.IsNullOrEmpty(slotName) && slotName.StartsWith("back_", StringComparison.OrdinalIgnoreCase);

            // Base defaults
            p.PelletOrBeamCount = 1;
            p.PlayerSalvoCount = 1;
            p.AiSalvoCountRaven = 1;
            p.AiSalvoCountStandard = 1;
            p.BurstIntervalSec = autoInt;
            p.MagReloadSec = w.magReloadFrames > 0 ? Mathf.Clamp(w.magReloadFrames / 60f, 0.45f, 2.8f) : 0f;
            p.EnergyCost = w.epDrain > 0 ? w.epDrain * 0.28f : 0f;
            p.AiRangeMin = 60f;
            p.AiRangeMax = 1600f;

            switch (arch)
            {
                case AC4WeaponArchetype.Utility:
                    p.IsUtility = true;
                    p.CooldownSec = 6.0f;
                    p.AiCooldownMinSec = 6.0f;
                    return p;

                case AC4WeaponArchetype.Flare:
                    p.IsFlare = true;
                    p.PelletOrBeamCount = Mathf.Clamp(rawOnce > 0 ? rawOnce : 12, 6, 18);
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 4.0f), 4.0f, 7.5f);
                    p.AiCooldownMinSec = 5.5f;
                    return p;

                case AC4WeaponArchetype.MachineGun:
                    p.IsRapidLoop = true;
                    p.CooldownSec = Mathf.Clamp(relSec * 1.15f, 0.055f, 0.11f);
                    p.AiCooldownMinSec = Mathf.Clamp(relSec * 1.8f, 0.09f, 0.16f);
                    p.Damage = Mathf.Clamp(basePower * 0.052f, 18f, 34f);
                    p.PaBonusDamage = 18f;
                    p.Penetration = Mathf.Max(24f, basePen * 0.045f);
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.75f, 1200f, 1600f);
                    p.MaxRange = Mathf.Clamp(baseRng * 5.8f, 1800f, 2400f);
                    p.AiRangeMax = 1150f;
                    if (p.MagReloadSec <= 0f) p.MagReloadSec = 0.75f;
                    break;

                case AC4WeaponArchetype.Gatling:
                case AC4WeaponArchetype.ChainGun:
                    p.IsRapidLoop = true;
                    p.PelletOrBeamCount = arch == AC4WeaponArchetype.ChainGun && rawOnce > 1 ? Mathf.Clamp(rawOnce, 1, 2) : 1;
                    p.CooldownSec = Mathf.Clamp(relSec * (isBack ? 1.15f : 1.0f), 0.065f, 0.16f);
                    p.AiCooldownMinSec = Mathf.Clamp(relSec * 1.75f, 0.10f, 0.22f);
                    float rawGatDmg = basePower * 0.052f / Mathf.Sqrt(p.PelletOrBeamCount);
                    p.Damage = Mathf.Clamp(rawGatDmg, 20f, arch == AC4WeaponArchetype.ChainGun ? 32f : 42f);
                    p.PaBonusDamage = 20f;
                    p.Penetration = Mathf.Max(28f, basePen * 0.045f);
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.65f, 1250f, 1650f);
                    p.MaxRange = Mathf.Clamp(baseRng * 5.8f, 2000f, 2600f);
                    p.AiRangeMax = 1250f;
                    p.MagReloadSec = p.MagReloadSec > 0f ? p.MagReloadSec : (isBack ? 1.85f : 1.15f);
                    break;

                case AC4WeaponArchetype.AssaultCannon:
                    // Note: LETHALDOSE has damagePower=0 in catalog.json -> assign authentic heavy autocannon damage & cooldown!
                    p.IsRapidLoop = false;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 0.28f), 0.26f, 0.48f);
                    p.AiCooldownMinSec = 0.42f;
                    float effAcPower = basePower > 100f ? basePower : 2400f;
                    p.Damage = Mathf.Clamp(effAcPower * 0.056f, 120f, 175f);
                    p.PaBonusDamage = 55f;
                    p.Penetration = Mathf.Max(160f, basePen > 50f ? basePen * 0.055f : 185f);
                    p.ProjectileSpeed = Mathf.Clamp(Mathf.Max(baseVel * 1.35f, 1650f), 1600f, 2100f);
                    p.MaxRange = Mathf.Clamp(Mathf.Max(baseRng, 1100f) * 2.8f, 2800f, 3800f);
                    p.AiRangeMax = 2100f;
                    p.MagReloadSec = 1.6f;
                    break;

                case AC4WeaponArchetype.Handgun:
                    p.CooldownSec = Mathf.Clamp(relSec * 1.25f, 0.14f, 0.24f);
                    p.AiCooldownMinSec = 0.24f;
                    p.Damage = Mathf.Clamp(basePower * 0.072f, 52f, 78f);
                    p.PaBonusDamage = 34f;
                    p.Penetration = Mathf.Max(85f, basePen * 0.055f);
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.95f, 1100f, 1450f);
                    p.MaxRange = Mathf.Clamp(baseRng * 7.2f, 1500f, 2000f);
                    p.AiRangeMax = 950f;
                    if (p.MagReloadSec <= 0f) p.MagReloadSec = 1.1f;
                    break;

                case AC4WeaponArchetype.AssaultRifle:
                    p.CooldownSec = Mathf.Clamp(relSec * 0.92f, 0.24f, 0.42f);
                    p.AiCooldownMinSec = Mathf.Clamp(relSec * 1.25f, 0.36f, 0.62f);
                    p.Damage = Mathf.Clamp(basePower * 0.058f, 68f, 105f);
                    p.PaBonusDamage = 36f;
                    p.Penetration = Mathf.Max(120f, basePen * 0.055f);
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.55f, 1550f, 2150f);
                    p.MaxRange = Mathf.Clamp(baseRng * 6.0f, 2500f, 3400f);
                    p.AiRangeMax = 1800f;
                    if (p.MagReloadSec <= 0f) p.MagReloadSec = 1.0f;
                    break;

                case AC4WeaponArchetype.Rifle:
                    p.CooldownSec = Mathf.Clamp(relSec * 1.02f, 0.38f, 0.64f);
                    p.AiCooldownMinSec = Mathf.Clamp(relSec * 1.30f, 0.54f, 0.88f);
                    p.Damage = Mathf.Clamp(basePower * 0.064f, 95f, 140f);
                    p.PaBonusDamage = 48f;
                    p.Penetration = Mathf.Max(140f, basePen * 0.055f);
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.55f, 1650f, 2250f);
                    p.MaxRange = Mathf.Clamp(baseRng * 6.2f, 2900f, 3800f);
                    p.AiRangeMax = 2100f;
                    if (p.MagReloadSec <= 0f) p.MagReloadSec = 1.25f;
                    break;

                case AC4WeaponArchetype.SniperRifle:
                    p.CooldownSec = Mathf.Clamp(relSec * 1.0f, 1.15f, 2.05f);
                    p.AiCooldownMinSec = Mathf.Clamp(relSec * 1.30f, 1.65f, 2.60f);
                    p.Damage = Mathf.Clamp(basePower * 0.072f, 230f, 340f);
                    p.PaBonusDamage = 95f;
                    p.Penetration = Mathf.Max(260f, basePen * 0.065f);
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.25f, 2400f, 3200f);
                    p.MaxRange = Mathf.Clamp(baseRng * 3.6f, 4200f, 5600f);
                    p.AiRangeMax = 3600f;
                    break;

                case AC4WeaponArchetype.SniperCannon:
                    p.IsExplosive = baseRad > 0;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 3.1f), 3.1f, 4.7f);
                    p.AiCooldownMinSec = Mathf.Clamp(Mathf.Max(relSec * 1.20f, 3.6f), 3.6f, 5.8f);
                    p.Damage = Mathf.Clamp(basePower * 0.048f, 340f, 520f);
                    p.PaBonusDamage = 135f;
                    p.Penetration = Mathf.Max(310f, basePen * 0.07f);
                    p.BlastRadius = baseRad > 0 ? Mathf.Clamp(baseRad * 0.55f, 10f, 18f) : 0f;
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.30f, 2500f, 3250f);
                    p.MaxRange = Mathf.Clamp(baseRng * 3.8f, 4600f, 6000f);
                    p.AiRangeMax = 4000f;
                    break;

                case AC4WeaponArchetype.Railgun:
                    p.IsRailgun = true;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 1.75f), 1.75f, 3.25f);
                    p.AiCooldownMinSec = Mathf.Clamp(Mathf.Max(relSec * 1.25f, 2.4f), 2.4f, 4.2f);
                    p.Damage = Mathf.Clamp(basePower * 0.056f, 290f, 460f);
                    p.PaBonusDamage = 120f;
                    p.Penetration = Mathf.Max(320f, basePen * 0.075f);
                    p.ProjectileSpeed = Mathf.Clamp(Mathf.Max(baseVel * 1.15f, 2650f), 2600f, 3300f);
                    p.MaxRange = Mathf.Clamp(baseRng * 3.8f, 4500f, 5800f);
                    p.AiRangeMax = 3500f;
                    break;

                case AC4WeaponArchetype.Shotgun:
                case AC4WeaponArchetype.SlugGun:
                case AC4WeaponArchetype.Buckshot:
                    p.PelletOrBeamCount = Mathf.Clamp(rawOnce > 1 ? rawOnce : 12, 8, 16);
                    p.CooldownSec = Mathf.Clamp(relSec * 1.05f, 0.54f, 1.55f);
                    p.AiCooldownMinSec = Mathf.Clamp(relSec * 1.40f, 0.90f, 2.20f);
                    float pelDmg = Mathf.Clamp(basePower * 0.068f, 22f, arch == AC4WeaponArchetype.Shotgun ? 38f : 44f);
                    p.Damage = pelDmg;
                    p.PaBonusDamage = arch == AC4WeaponArchetype.SlugGun ? 24f : 18f;
                    p.Penetration = Mathf.Max(42f, basePen * 0.055f);
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.75f, 1150f, 1500f);
                    p.MaxRange = Mathf.Clamp(baseRng * 5.8f, 1400f, 1950f);
                    p.AiRangeMax = 1050f;
                    break;

                case AC4WeaponArchetype.ShotMine:
                    p.IsExplosive = true;
                    p.PelletOrBeamCount = Mathf.Clamp(rawOnce > 0 ? rawOnce : 4, 2, 6);
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 2.4f), 2.4f, 4.2f);
                    p.AiCooldownMinSec = 3.2f;
                    p.Damage = Mathf.Clamp(Mathf.Max(basePower, 550f) * 0.08f, 52f, 95f);
                    p.BlastRadius = 22f;
                    p.ProjectileSpeed = Mathf.Clamp(Mathf.Max(baseVel * 1.4f, 260f), 260f, 520f);
                    p.MaxRange = 1100f;
                    p.AiRangeMax = 450f;
                    break;

                case AC4WeaponArchetype.Bazooka:
                case AC4WeaponArchetype.SpreadBazooka:
                    p.IsExplosive = true;
                    p.PelletOrBeamCount = arch == AC4WeaponArchetype.SpreadBazooka ? Mathf.Clamp(rawOnce > 1 ? rawOnce : 4, 2, 6) : 1;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 0.95f), 0.95f, 1.65f);
                    p.AiCooldownMinSec = Mathf.Clamp(Mathf.Max(relSec * 1.35f, 1.45f), 1.45f, 2.5f);
                    p.Damage = Mathf.Clamp(basePower * 0.036f, 165f, 340f);
                    p.PaBonusDamage = 85f;
                    p.BlastRadius = Mathf.Clamp(baseRad * 0.72f + 12f, 20f, 34f);
                    p.Penetration = Mathf.Max(140f, basePen * 0.055f);
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.45f, 950f, 1280f);
                    p.MaxRange = Mathf.Clamp(baseRng * 4.5f, 2300f, 3100f);
                    p.AiRangeMax = 1850f;
                    break;

                case AC4WeaponArchetype.Grenade:
                case AC4WeaponArchetype.GrenadeCannon:
                case AC4WeaponArchetype.HeavyGrenadeCannon:
                    p.IsExplosive = true;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, arch == AC4WeaponArchetype.HeavyGrenadeCannon ? 4.4f : 1.8f), 1.8f, 5.2f);
                    p.AiCooldownMinSec = Mathf.Clamp(Mathf.Max(relSec * 1.30f, 2.6f), 2.6f, 6.2f);
                    p.Damage = Mathf.Clamp(basePower * 0.115f, 220f, arch == AC4WeaponArchetype.HeavyGrenadeCannon ? 460f : 330f);
                    p.PaBonusDamage = arch == AC4WeaponArchetype.HeavyGrenadeCannon ? 150f : 95f;
                    p.BlastRadius = Mathf.Clamp(baseRad * 0.48f + 14f, 30f, 62f);
                    p.Penetration = 155f;
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.45f, 900f, 1450f);
                    p.MaxRange = Mathf.Clamp(baseRng * 4.5f, 2500f, 3800f);
                    p.AiRangeMax = 2400f;
                    break;

                case AC4WeaponArchetype.Rocket:
                case AC4WeaponArchetype.LargeRocket:
                case AC4WeaponArchetype.FlashRocket:
                case AC4WeaponArchetype.ShockRocket:
                    p.IsExplosive = true;
                    p.IsRocket = true;
                    p.PelletOrBeamCount = Mathf.Clamp(rawOnce > 0 ? rawOnce : 1, 1, 5);
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 0.36f), 0.36f, 2.8f);
                    p.AiCooldownMinSec = Mathf.Clamp(Mathf.Max(relSec * 1.5f, 1.25f), 1.25f, 3.6f);
                    if (arch == AC4WeaponArchetype.FlashRocket || arch == AC4WeaponArchetype.ShockRocket)
                    {
                        p.Damage = arch == AC4WeaponArchetype.ShockRocket ? 65f : 38f;
                        p.PaBonusDamage = arch == AC4WeaponArchetype.ShockRocket ? 165f : 105f;
                        p.BlastRadius = 28f;
                        p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.25f, 700f, 1050f);
                    }
                    else
                    {
                        float rocketPower = basePower > 100f ? basePower : 765f;
                        p.Damage = Mathf.Clamp(rocketPower * 0.135f, 92f, arch == AC4WeaponArchetype.LargeRocket ? 225f : 155f);
                        p.PaBonusDamage = 55f;
                        p.BlastRadius = Mathf.Clamp(baseRad * 0.52f + 10f, 20f, 32f);
                        p.ProjectileSpeed = Mathf.Clamp(baseVel * 2.8f, 720f, 1050f);
                    }
                    p.MaxRange = 2800f;
                    p.AiRangeMax = 1750f;
                    break;

                case AC4WeaponArchetype.PulseWeapon:
                    p.IsRapidLoop = true;
                    p.CooldownSec = Mathf.Clamp(relSec * 1.15f, 0.095f, 0.16f);
                    p.AiCooldownMinSec = 0.18f;
                    p.Damage = Mathf.Clamp(basePower * 0.068f, 42f, 76f);
                    p.PaBonusDamage = 48f;
                    p.Penetration = Mathf.Max(85f, basePen * 0.055f);
                    p.ProjectileSpeed = Mathf.Clamp(baseVel * 1.65f, 1100f, 1450f);
                    p.MaxRange = Mathf.Clamp(baseRng * 4.8f, 1600f, 2100f);
                    p.AiRangeMax = 1050f;
                    break;

                case AC4WeaponArchetype.LaserRifle:
                case AC4WeaponArchetype.HiLaserRifle:
                case AC4WeaponArchetype.LaserCannon:
                case AC4WeaponArchetype.HiLaserCannon:
                    p.IsLaserBeam = true;
                    p.PelletOrBeamCount = Mathf.Clamp(rawOnce > 1 ? rawOnce : 1, 1, 3);
                    bool hiL = arch == AC4WeaponArchetype.HiLaserRifle || arch == AC4WeaponArchetype.HiLaserCannon;
                    bool canL = arch == AC4WeaponArchetype.LaserCannon || arch == AC4WeaponArchetype.HiLaserCannon;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, canL ? 2.6f : (hiL ? 1.8f : 0.68f)), 0.68f, 4.9f);
                    p.AiCooldownMinSec = Mathf.Clamp(p.CooldownSec * 1.25f, 1.05f, 6.0f);
                    float laserScale = (canL || hiL) ? 0.025f : 0.032f;
                    float laserMax = arch == AC4WeaponArchetype.HiLaserCannon ? 340f : (canL || hiL ? 290f : 145f);
                    p.Damage = Mathf.Clamp((basePower * laserScale) / Mathf.Sqrt(p.PelletOrBeamCount), 55f, laserMax);
                    p.Penetration = Mathf.Max(220f, basePen * 0.045f);
                    p.MaxRange = Mathf.Clamp(baseRng * 2.5f, 1500f, 2500f);
                    p.AiRangeMax = 2100f;
                    break;

                case AC4WeaponArchetype.PlasmaRifle:
                case AC4WeaponArchetype.PlasmaCannon:
                    p.IsLaserBeam = true;
                    p.IsPlasma = true;
                    bool canP = arch == AC4WeaponArchetype.PlasmaCannon;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, canP ? 2.0f : 1.65f), 1.65f, 3.25f);
                    p.AiCooldownMinSec = Mathf.Clamp(p.CooldownSec * 1.30f, 2.2f, 4.4f);
                    p.Damage = Mathf.Clamp(basePower * 0.022f, 185f, canP ? 325f : 275f);
                    p.PaBonusDamage = p.Damage * 0.65f;
                    p.BlastRadius = canP ? 28f : 18f;
                    p.Penetration = Mathf.Max(140f, basePen * 0.05f);
                    p.MaxRange = Mathf.Clamp(baseRng * 2.4f, 1400f, 2100f);
                    p.AiRangeMax = 1850f;
                    break;

                case AC4WeaponArchetype.KojimaRifle:
                case AC4WeaponArchetype.KojimaCannon:
                    p.IsLaserBeam = true;
                    p.IsKojima = true;
                    bool canK = arch == AC4WeaponArchetype.KojimaCannon;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, canK ? 2.4f : 2.1f), 2.1f, 3.4f);
                    p.AiCooldownMinSec = Mathf.Clamp(p.CooldownSec * 1.40f, 3.0f, 5.2f);
                    p.Damage = Mathf.Clamp(basePower * (canK ? 0.048f : 0.052f), 220f, canK ? 460f : 380f);
                    p.PaBonusDamage = p.Damage * 1.10f;
                    p.BlastRadius = canK ? 38f : 22f;
                    p.Penetration = Mathf.Max(220f, basePen * 0.06f);
                    p.MaxRange = Mathf.Clamp(baseRng * 2.8f, 1750f, 2600f);
                    p.AiRangeMax = 2100f;
                    break;

                case AC4WeaponArchetype.LaserBlade:
                case AC4WeaponArchetype.KojimaBlade:
                case AC4WeaponArchetype.PileBunker:
                case AC4WeaponArchetype.Dozar:
                    p.IsBlade = true;
                    p.IsPileBunker = arch == AC4WeaponArchetype.PileBunker;
                    p.IsKojima = arch == AC4WeaponArchetype.KojimaBlade;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, arch == AC4WeaponArchetype.Dozar ? 0.45f : 0.65f), 0.45f, 2.75f);
                    p.AiCooldownMinSec = Mathf.Max(p.CooldownSec * 1.4f, 1.8f);
                    p.Damage = Mathf.Clamp(Mathf.Max(basePower, 8000f) * 0.028f, 240f, arch == AC4WeaponArchetype.PileBunker ? 680f : 580f);
                    p.PaBonusDamage = p.IsKojima ? p.Damage * 0.9f : p.Damage * 0.45f;
                    p.MaxRange = Mathf.Max(34f, baseRng * 0.45f);
                    p.AiRangeMax = 110f;
                    break;

                default:
                    // Missiles resolved cleanly per sub-archetype
                    ResolveMissileProfile(arch, part, relSec, autoInt, rawOnce, rawAuto, isBack, ref p);
                    break;
            }

            return p;
        }

        private static void ResolveMissileProfile(
            AC4WeaponArchetype arch, AC4PartDef part,
            float relSec, float autoInt, int rawOnce, int rawAuto, bool isBack,
            ref AC4WeaponProfile p)
        {
            var w = part.weapon;
            p.IsMissile = true;
            p.IsExplosive = true;
            p.AiRangeMin = 240f;
            p.AiRangeMax = 5500f;

            string sc = (part.subCategory ?? "").ToUpperInvariant();
            string mName = (part.name ?? "").ToUpperInvariant();
            p.IsVerticalMissile = arch == AC4WeaponArchetype.MissileVertical
                || sc.Contains("VERTICAL")
                || mName.StartsWith("ZINC");

            float effPower = w.damagePower > 25 ? w.damagePower : 450f;
            float baseSalvo = Mathf.Max(1, Mathf.Max(rawOnce, rawAuto));

            switch (arch)
            {
                case AC4WeaponArchetype.MissileKojima:
                    p.IsKojima = true;
                    p.IsHeavyMissile = true;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 4.2f), 4.2f, 6.2f);
                    p.AiCooldownMinSec = 6.2f;
                    p.PlayerSalvoCount = 1;
                    p.AiSalvoCountRaven = 1;
                    p.AiSalvoCountStandard = 1;
                    p.Damage = Mathf.Clamp(effPower * 0.11f, 290f, 360f);
                    p.PaBonusDamage = 320f;
                    p.BlastRadius = 46f;
                    p.ProjectileSpeed = 165f;
                    p.MissileMaxSpeed = 295f;
                    p.HomingTurnDeg = 125f;
                    break;

                case AC4WeaponArchetype.MissileLarge:
                    p.IsHeavyMissile = true;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 4.0f), 4.0f, 5.8f);
                    p.AiCooldownMinSec = 5.8f;
                    p.PlayerSalvoCount = 1;
                    p.AiSalvoCountRaven = 1;
                    p.AiSalvoCountStandard = 1;
                    p.Damage = Mathf.Clamp(effPower * 0.10f, 260f, 330f);
                    p.PaBonusDamage = 95f;
                    p.BlastRadius = Mathf.Clamp(w.damageRadial * 0.38f, 34f, 48f);
                    p.ProjectileSpeed = 175f;
                    p.MissileMaxSpeed = 310f;
                    p.HomingTurnDeg = 120f;
                    break;

                case AC4WeaponArchetype.MissileHighSpeed:
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 2.4f), 2.4f, 3.8f);
                    p.AiCooldownMinSec = 4.2f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 2, 6);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.BurstIntervalSec = Mathf.Clamp(autoInt, 0.08f, 0.16f);
                    p.Damage = Mathf.Clamp(effPower * 0.135f, 58f, 82f);
                    p.BlastRadius = 18f;
                    p.ProjectileSpeed = 290f;
                    p.MissileMaxSpeed = 480f;
                    p.HomingTurnDeg = 185f;
                    break;

                case AC4WeaponArchetype.MissileHighAct:
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 2.3f), 2.3f, 3.6f);
                    p.AiCooldownMinSec = 4.0f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 2, 4);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.BurstIntervalSec = Mathf.Clamp(autoInt, 0.09f, 0.18f);
                    p.Damage = Mathf.Clamp(effPower * 0.15f, 60f, 88f);
                    p.BlastRadius = 18f;
                    p.ProjectileSpeed = 215f;
                    p.MissileMaxSpeed = 365f;
                    p.HomingTurnDeg = 275f;
                    break;

                case AC4WeaponArchetype.MissilePM:
                    p.IsPlasma = true;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 2.0f), 2.0f, 3.2f);
                    p.AiCooldownMinSec = 3.8f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 2, 4);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.Damage = Mathf.Clamp(effPower * 0.15f, 60f, 85f);
                    p.PaBonusDamage = 48f;
                    p.BlastRadius = 24f;
                    p.ProjectileSpeed = 230f;
                    p.MissileMaxSpeed = 385f;
                    p.HomingTurnDeg = 195f;
                    break;

                case AC4WeaponArchetype.MissileAS:
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 2.2f), 2.2f, 3.6f);
                    p.AiCooldownMinSec = 4.2f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 1, 4);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.Damage = Mathf.Clamp(Mathf.Max(effPower, 550f) * 0.17f, 88f, 120f);
                    p.PaBonusDamage = 30f;
                    p.BlastRadius = 24f;
                    p.ProjectileSpeed = 245f;
                    p.MissileMaxSpeed = 410f;
                    p.HomingTurnDeg = 165f;
                    break;

                case AC4WeaponArchetype.MissileVTF:
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 2.1f), 2.1f, 3.5f);
                    p.AiCooldownMinSec = 4.0f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 2, 4);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.Damage = Mathf.Clamp(effPower * 0.13f, 78f, 105f);
                    p.BlastRadius = 28f;
                    p.ProjectileSpeed = 210f;
                    p.MissileMaxSpeed = 355f;
                    p.HomingTurnDeg = 180f;
                    break;

                case AC4WeaponArchetype.MissileScatter:
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 2.8f), 2.8f, 4.2f);
                    p.AiCooldownMinSec = 4.6f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 4, 8);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.BurstIntervalSec = 0.06f;
                    p.Damage = Mathf.Clamp(effPower * 0.095f, 36f, 54f);
                    p.BlastRadius = 14f;
                    p.ProjectileSpeed = 225f;
                    p.MissileMaxSpeed = 380f;
                    p.HomingTurnDeg = 205f;
                    break;

                case AC4WeaponArchetype.MissileSpread:
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 2.2f), 2.2f, 3.6f);
                    p.AiCooldownMinSec = 4.2f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 1, 3);
                    p.AiSalvoCountRaven = 1;
                    p.AiSalvoCountStandard = 1;
                    p.Damage = Mathf.Clamp(effPower * 0.17f, 75f, 96f);
                    p.BlastRadius = 22f;
                    p.ProjectileSpeed = 225f;
                    p.MissileMaxSpeed = 375f;
                    p.HomingTurnDeg = 185f;
                    break;

                case AC4WeaponArchetype.MissileVertical:
                    p.IsVerticalMissile = true;
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 3.2f), 3.2f, 4.8f);
                    p.AiCooldownMinSec = 5.0f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 3, 8);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.BurstIntervalSec = Mathf.Clamp(autoInt, 0.08f, 0.16f);
                    p.Damage = Mathf.Clamp(effPower * 0.145f, 62f, 88f);
                    p.BlastRadius = 20f;
                    p.ProjectileSpeed = 205f;
                    p.MissileMaxSpeed = 355f;
                    p.HomingTurnDeg = 195f;
                    break;

                case AC4WeaponArchetype.MissileHand:
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 2.1f), 2.1f, 3.2f);
                    p.AiCooldownMinSec = 3.8f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 2, 6);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.BurstIntervalSec = Mathf.Clamp(autoInt, 0.08f, 0.15f);
                    p.Damage = Mathf.Clamp(effPower * 0.14f, 54f, 78f);
                    p.BlastRadius = 17f;
                    p.ProjectileSpeed = 215f;
                    p.MissileMaxSpeed = 365f;
                    p.HomingTurnDeg = 180f;
                    break;

                case AC4WeaponArchetype.MissileRelation:
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, 4.2f), 4.2f, 6.4f);
                    p.AiCooldownMinSec = 5.6f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 4, 8);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.BurstIntervalSec = 0.07f;
                    // Catalog has damagePower=10 on BeltCreek03/Nemaha01/Musselshell -> assign clean support warhead damage!
                    p.Damage = Mathf.Clamp(Mathf.Max(w.damagePower, 380) * 0.145f, 54f, 72f);
                    p.BlastRadius = 16f;
                    p.ProjectileSpeed = 230f;
                    p.MissileMaxSpeed = 390f;
                    p.HomingTurnDeg = 195f;
                    break;

                default: // MissileStandard
                    p.CooldownSec = Mathf.Clamp(Mathf.Max(relSec, isBack ? 3.2f : 2.6f), 2.6f, 4.8f);
                    p.AiCooldownMinSec = 4.6f;
                    p.PlayerSalvoCount = Mathf.Clamp(Mathf.RoundToInt(baseSalvo), 2, 8);
                    p.AiSalvoCountRaven = 2;
                    p.AiSalvoCountStandard = 1;
                    p.BurstIntervalSec = Mathf.Clamp(autoInt, 0.08f, 0.18f);
                    p.Damage = Mathf.Clamp(effPower * 0.145f, 58f, 84f);
                    p.BlastRadius = 18f;
                    p.ProjectileSpeed = 215f;
                    p.MissileMaxSpeed = 365f;
                    p.HomingTurnDeg = 175f;
                    break;
            }
        }
    }
}
