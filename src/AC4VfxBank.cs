using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ArmoredCore4NO
{
    /// <summary>
    /// Renders all Armored Core 4 VFX using converted AC4 sfx_mdl meshes + sfx textures
    /// paired with Unity ParticleSystems and native Nuclear Option Warhead/Missile/Gun prefabs.
    /// Zero Unity primitive meshes (no spheres/cubes/cylinders) are used.
    /// </summary>
    public static class AC4VfxBank
    {
        private static bool _encyclopediaProbed;

        // Native Nuclear Option visual prefabs extracted from Encyclopedia.i
        private static GameObject _noNozzleGlowTemplate;
        private static GameObject _noMissileVisualTemplate;
        private static GameObject _noWarheadAirEffect;
        private static GameObject _noWarheadArmorEffect;
        private static GameObject _noWarheadTerrainEffect;
        private static GameObject _noWarheadWaterEffect;
        private static GameObject _noGunArmorImpact;
        private static GameObject _noGunGroundImpact;
        private static GameObject _noGunWaterImpact;
        private static GameObject _noGunMuzzleFlashTemplate;
        private static GameObject _noFlarePrefab;
        private static Material _noTracerMaterial;

        private static readonly BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly List<Collider> _tmpCols = new List<Collider>(16);
        private static readonly List<Rigidbody> _tmpRbs = new List<Rigidbody>(8);
        private static readonly List<MonoBehaviour> _tmpMbs = new List<MonoBehaviour>(24);
        private static Material _sharedNoTracerMat;
        private static int _activeTransientLights;
        private static float _lastNoMuzzleTime = -99f;
        private static float _lastNoSmallImpactTime = -99f;
        private const int MaxTransientLights = 4;

        internal static Light TryAttachTransientLight(GameObject go, Color col, float intensity, float range, bool highPriority)
        {
            int limit = highPriority ? MaxTransientLights : 2;
            if (_activeTransientLights >= limit) return null;
            var lgt = go.AddComponent<Light>();
            lgt.color = col;
            lgt.intensity = intensity;
            lgt.range = range;
            _activeTransientLights++;
            return lgt;
        }

        internal static void ReleaseTransientLight()
        {
            if (_activeTransientLights > 0) _activeTransientLights--;
        }

        public static void EnsureProbed()
        {
            if (_encyclopediaProbed || Encyclopedia.i == null) return;
            _encyclopediaProbed = true;

            try { CacheAircraftNozzleVfx(); }
            catch (Exception ex) { AC4Plugin.Log?.LogWarning($"AC4 VFX Nozzle probe: {ex.Message}"); }

            try { CacheMissileAndWarheadVfx(); }
            catch (Exception ex) { AC4Plugin.Log?.LogWarning($"AC4 VFX Warhead probe: {ex.Message}"); }

            try { CacheGunImpactAndTracerVfx(); }
            catch (Exception ex) { AC4Plugin.Log?.LogWarning($"AC4 VFX Gun probe: {ex.Message}"); }

            try { CacheFlarePrefab(); }
            catch (Exception ex) { AC4Plugin.Log?.LogWarning($"AC4 VFX Flare probe: {ex.Message}"); }
        }

        private static void CacheFlarePrefab()
        {
            if (_noFlarePrefab != null || Encyclopedia.i?.aircraft == null) return;
            foreach (var acDef in Encyclopedia.i.aircraft)
            {
                if (acDef?.unitPrefab == null) continue;
                var fe = acDef.unitPrefab.GetComponentInChildren<FlareEjector>(true);
                if (fe == null) continue;
                var fp = ReadField<GameObject>(fe, "flarePrefab");
                if (fp != null && fp.GetComponent<IRFlare>() != null)
                {
                    _noFlarePrefab = fp;
                    return;
                }
            }
        }

        public static bool SpawnNativeFlares(Unit ownerUnit, Transform emitterPivot, Vector3 originWorld, Vector3 carrierVel, int count)
        {
            EnsureProbed();
            if (_noFlarePrefab == null) return false;
            Transform launchT = emitterPivot != null ? emitterPivot : ownerUnit?.transform;
            Vector3 right = launchT != null ? launchT.right : Vector3.right;
            Vector3 up = launchT != null ? launchT.up : Vector3.up;
            Vector3 fwd = launchT != null ? launchT.forward : Vector3.forward;

            for (int i = 0; i < count; i++)
            {
                float lr = (i & 1) == 0 ? 1f : -1f;
                Vector3 side = (right * lr + up * UnityEngine.Random.Range(0.28f, 0.72f) - fwd * UnityEngine.Random.Range(0.25f, 0.55f)).normalized;
                Vector3 ejectVel = carrierVel * 0.72f + side * UnityEngine.Random.Range(34f, 56f);

                GameObject flGo = UnityEngine.Object.Instantiate(_noFlarePrefab, originWorld, Quaternion.LookRotation(side));
                flGo.transform.position = originWorld;
                var ir = flGo.GetComponent<IRFlare>();
                if (ir != null)
                {
                    var tmpAnchor = new GameObject("AC4_FlareLaunchPt");
                    if (ownerUnit != null) tmpAnchor.transform.SetParent(ownerUnit.transform, true);
                    tmpAnchor.transform.position = originWorld;
                    ir.LaunchFlare(null, tmpAnchor.transform, ejectVel);
                    UnityEngine.Object.Destroy(tmpAnchor, 0.05f);
                }
            }
            return true;
        }

        public static void SpawnEmpHackPulse(Vector3 pos, Color col, float radius = 120f)
        {
            SpawnAssaultArmorBlast(pos, new Color(0.25f, 0.85f, 1.0f), Mathf.Clamp(radius, 35f, 160f));
        }

        private static T ReadField<T>(object obj, string name) where T : class
        {
            if (obj == null) return null;
            var f = obj.GetType().GetField(name, BF);
            return f?.GetValue(obj) as T;
        }

        private static void CacheAircraftNozzleVfx()
        {
            if (Encyclopedia.i.aircraft == null) return;
            foreach (var acDef in Encyclopedia.i.aircraft)
            {
                if (acDef == null || acDef.unitPrefab == null) continue;
                var nozzles = acDef.unitPrefab.GetComponentsInChildren<JetNozzle>(true);
                if (nozzles == null || nozzles.Length == 0) continue;

                foreach (var jn in nozzles)
                {
                    if (jn == null) continue;
                    var glowPs = ReadField<ParticleSystem>(jn, "glow");
                    if (glowPs != null && _noNozzleGlowTemplate == null)
                    {
                        _noNozzleGlowTemplate = glowPs.gameObject;
                        return;
                    }
                }
            }
        }

        private static void CacheMissileAndWarheadVfx()
        {
            if (Encyclopedia.i.missiles == null) return;
            MissileDefinition bestVisual = null;
            float bestYield = -1f;

            foreach (var mDef in Encyclopedia.i.missiles)
            {
                if (mDef == null || mDef.unitPrefab == null) continue;
                var m = mDef.unitPrefab.GetComponent<Missile>();
                if (m == null) continue;

                string k = (mDef.jsonKey ?? mDef.unitName ?? "").ToUpperInvariant();
                if ((bestVisual == null || k.Contains("IRM") || k.Contains("AGM-48") || k.Contains("AAM") || k.Contains("MMR"))
                    && !k.Contains("NUK") && !k.Contains("CRUISE"))
                {
                    bestVisual = mDef;
                }

                float yield = m.GetYield();
                if (yield > 5f && yield < 450f && yield > bestYield)
                {
                    var warhead = m.GetType().GetField("warhead", BF)?.GetValue(m);
                    if (warhead != null)
                    {
                        var air = ReadField<GameObject>(warhead, "airEffect");
                        var arm = ReadField<GameObject>(warhead, "armorEffect");
                        var ter = ReadField<GameObject>(warhead, "terrainEffect");
                        var wat = ReadField<GameObject>(warhead, "waterSurfaceEffect");
                        if (arm != null || ter != null || air != null)
                        {
                            bestYield = yield;
                            _noWarheadAirEffect = air ?? ter ?? arm;
                            _noWarheadArmorEffect = arm ?? ter ?? air;
                            _noWarheadTerrainEffect = ter ?? arm ?? air;
                            _noWarheadWaterEffect = wat ?? ter ?? air;
                        }
                    }
                }
            }

            if (bestVisual != null)
                _noMissileVisualTemplate = bestVisual.unitPrefab;
        }

        private static void CacheGunImpactAndTracerVfx()
        {
            var mounts = Encyclopedia.i.weaponMounts;
            if (mounts != null)
            {
                foreach (var wm in mounts)
                {
                    if (wm == null) continue;
                    GameObject go = wm.prefab != null ? wm.prefab : wm.info?.weaponPrefab;
                    if (go == null) continue;
                    var gun = go.GetComponentInChildren<Gun>(true);
                    if (gun == null) continue;

                    _noGunArmorImpact ??= ReadField<GameObject>(gun, "impactEffectArmor");
                    _noGunGroundImpact ??= ReadField<GameObject>(gun, "impactEffectGround");
                    _noGunWaterImpact ??= ReadField<GameObject>(gun, "impactEffectWater");

                    var mp = ReadField<ParticleSystem[]>(gun, "muzzleParticles");
                    if (mp != null && mp.Length > 0 && mp[0] != null && _noGunMuzzleFlashTemplate == null)
                        _noGunMuzzleFlashTemplate = mp[0].gameObject;

                    if (_noGunArmorImpact != null && _noGunGroundImpact != null && _noGunMuzzleFlashTemplate != null)
                        break;
                }
            }

            try
            {
                var tv = BulletSim.GetTracer();
                if (tv != null)
                {
                    var rend = ReadField<Renderer>(tv, "rend");
                    if (rend != null && rend.sharedMaterial != null)
                        _noTracerMaterial = rend.sharedMaterial;
                    BulletSim.ReleaseTracer(tv);
                }
            }
            catch { }
        }

        private static void StripGameLogicComponents(GameObject root)
        {
            if (root == null) return;
            _tmpCols.Clear();
            root.GetComponentsInChildren(true, _tmpCols);
            for (int i = 0; i < _tmpCols.Count; i++)
                if (_tmpCols[i] != null) UnityEngine.Object.Destroy(_tmpCols[i]);
            _tmpCols.Clear();

            _tmpRbs.Clear();
            root.GetComponentsInChildren(true, _tmpRbs);
            for (int i = 0; i < _tmpRbs.Count; i++)
                if (_tmpRbs[i] != null) UnityEngine.Object.Destroy(_tmpRbs[i]);
            _tmpRbs.Clear();

            _tmpMbs.Clear();
            root.GetComponentsInChildren(true, _tmpMbs);
            for (int i = 0; i < _tmpMbs.Count; i++)
                if (_tmpMbs[i] != null) UnityEngine.Object.Destroy(_tmpMbs[i]);
            _tmpMbs.Clear();
        }

        private static Quaternion SafeLookRotation(Vector3 forward)
        {
            if (forward.sqrMagnitude < 1e-6f) return Quaternion.identity;
            Vector3 d = forward.normalized;
            Vector3 upRef = Mathf.Abs(Vector3.Dot(d, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(d, upRef);
        }

        public static Material GetAdditiveMaterial(Color col)
        {
            return AC4Colorizer.CreateAdditiveVfxMaterial("s1038", col, 3200, clampWrap: true);
        }

        private static GameObject SpawnSfxMesh(
            string meshId,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Color hdrTint,
            int renderQueue,
            List<Renderer> collectRends = null,
            string texOverride = null,
            bool sharedMat = true,
            bool clampWrap = false)
        {
            var mdl = AC4BinaryLoader.LoadMesh(meshId);
            if (mdl == null || mdl.submeshes.Count == 0) return null;

            var root = new GameObject($"SFX_{meshId}");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;
            root.transform.localScale = localScale;

            var boneObjs = new Transform[mdl.bones.Count];
            for (int i = 0; i < mdl.bones.Count; i++)
            {
                var bd = mdl.bones[i];
                Transform bPar = (bd.parentIdx >= 0 && bd.parentIdx < i && boneObjs[bd.parentIdx] != null)
                    ? boneObjs[bd.parentIdx]
                    : root.transform;
                var bgo = new GameObject(bd.name);
                bgo.transform.SetParent(bPar, false);
                bgo.transform.localPosition = bd.restPos;
                boneObjs[i] = bgo.transform;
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
                string tex = !string.IsNullOrEmpty(texOverride) ? texOverride : sm.texPrefix;
                if (string.IsNullOrEmpty(tex)
                    || string.Equals(tex, "g_diffuse", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(tex, "flver", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(tex, "lver", StringComparison.OrdinalIgnoreCase))
                {
                    tex = meshId.StartsWith("sfx_", StringComparison.OrdinalIgnoreCase) && meshId.Length > 4
                        ? meshId.Substring(4)
                        : "s1038";
                }
                if (AC4Colorizer.LoadAdditiveVfxTexture(tex) == null)
                    tex = "s1038";
                Material mat = sharedMat
                    ? AC4Colorizer.GetCachedAdditiveVfxMaterial(tex, hdrTint, renderQueue)
                    : AC4Colorizer.CreateAdditiveVfxMaterial(tex, hdrTint, renderQueue, clampWrap);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (collectRends != null) collectRends.Add(mr);
            }

            return root;
        }

        private static ParticleSystem AddAc4ParticleBurst(
            Transform parent,
            string texPrefix,
            bool additive,
            Color tint,
            int count,
            float lifetime,
            float speedMin,
            float speedMax,
            float sizeStart,
            float sizeEnd,
            float shapeRadius,
            float coneAngle = 0f,
            float gravity = 0f,
            bool worldSpace = true,
            bool stretch = false)
        {
            var pGo = new GameObject($"PS_{texPrefix}");
            pGo.transform.SetParent(parent, false);
            pGo.transform.localPosition = Vector3.zero;
            pGo.transform.localRotation = Quaternion.identity;

            var ps = pGo.AddComponent<ParticleSystem>();
            var pr = pGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = additive
                ? AC4Colorizer.GetCachedAdditiveVfxMaterial(texPrefix, tint, 3170)
                : AC4Colorizer.GetCachedAlphaParticleMaterial(texPrefix, tint, 3110);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (stretch)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.075f;
                pr.lengthScale = 2.4f;
            }
            else
            {
                pr.renderMode = ParticleSystemRenderMode.Billboard;
            }

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = lifetime + 0.1f;
            main.startLifetime = lifetime;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = sizeStart;
            main.startColor = Color.white;
            main.maxParticles = Mathf.Max(8, count);
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.gravityModifier = gravity;

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = coneAngle > 1f ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Sphere;
            if (coneAngle > 1f) shape.angle = coneAngle;
            shape.radius = Mathf.Max(0.05f, shapeRadius);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.55f, 0.45f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, Mathf.Max(0.02f, sizeEnd / Mathf.Max(0.05f, sizeStart))));

            ps.Emit(count);
            return ps;
        }

        public static GameObject CreateThrusterPlume(Transform parent, Vector3 localPos, Vector3 localDir, Color flameColor, float scale)
        {
            EnsureProbed();
            var root = new GameObject("AC4_Plume");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = SafeLookRotation(localDir);

            Color hdrOuter = flameColor * 3.2f;
            Color hdrInner = Color.Lerp(flameColor, Color.white, 0.82f) * 3.8f;
            bool isOb = scale >= 1.25f;

            // AC4 thruster cones extend along -Z, so rotate 180Y to exhaust along +Z (localDir)
            if (isOb)
            {
                SpawnSfxMesh("sfx_s0075", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.82f * scale, 0.82f * scale, 1.38f * scale), hdrOuter, 3150, texOverride: "s1020", sharedMat: true);
                SpawnSfxMesh("sfx_s0075", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.56f * scale, 0.56f * scale, 1.05f * scale), hdrInner, 3155, texOverride: "s0075", sharedMat: true);
                SpawnSfxMesh("sfx_s0076", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.58f * scale, 0.58f * scale, 0.92f * scale), hdrInner, 3158, texOverride: "s0080", sharedMat: true);
                SpawnSfxMesh("sfx_s0023", root.transform, new Vector3(0f, 0f, 0.45f * scale), Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.85f * scale, 0.85f * scale, 1.15f * scale), hdrOuter * 0.9f, 3152, texOverride: "s0023", sharedMat: true);
            }
            else if (scale < 0.72f)
            {
                SpawnSfxMesh("sfx_s0075", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.75f * scale, 0.75f * scale, 1.15f * scale), hdrOuter, 3150, texOverride: "s0075", sharedMat: true);
                SpawnSfxMesh("sfx_s0076", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.68f * scale, 0.68f * scale, 0.98f * scale), hdrInner, 3155, texOverride: "s0080", sharedMat: true);
            }
            else
            {
                SpawnSfxMesh("sfx_s0075", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.66f * scale, 0.66f * scale, 1.02f * scale), hdrOuter, 3150, texOverride: "s0075", sharedMat: true);
                SpawnSfxMesh("sfx_s0076", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.84f * scale, 0.84f * scale, 1.32f * scale), hdrInner, 3155, texOverride: "s0080", sharedMat: true);
            }

            // Nozzle mouth corona glow (s0340) + subtle turbine flame flicker
            SpawnSfxMesh("sfx_s0350", root.transform, new Vector3(0f, 0f, 0.08f * scale), Quaternion.identity,
                Vector3.one * (2.6f * scale), hdrInner * 0.85f, 3156, texOverride: "s0340", sharedMat: true);
            var flicker = root.AddComponent<AC4PlumeFlicker>();
            flicker.Setup(scale, isOb);

            // High-speed stretched exhaust streaks using AC4 s1004 streak texture
            var pGo = new GameObject("AC4_NozzleSparks");
            pGo.transform.SetParent(root.transform, false);
            var ps = pGo.AddComponent<ParticleSystem>();
            var pr = pGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1004", hdrInner, 3160);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = isOb ? 0.085f : 0.055f;
            pr.lengthScale = isOb ? 2.8f : 1.9f;

            var main = ps.main;
            main.loop = true;
            main.startLifetime = isOb ? 0.28f : 0.20f;
            main.startSpeed = (isOb ? 28f : 21f) * scale;
            main.startSize = (isOb ? 0.48f : 0.34f) * scale;
            main.startColor = Color.Lerp(flameColor, Color.white, 0.45f);
            main.maxParticles = isOb ? 56 : 36;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = isOb ? 72f : 44f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = isOb ? 12f : 8f;
            shape.radius = 0.16f * scale;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(flameColor, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.55f, 0.45f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.05f));

            root.SetActive(false);
            return root;
        }

        public static void SpawnQuickBoostBurst(Vector3 pos, Vector3 exhaustDir, Color tint, float scale = 1.0f)
        {
            EnsureProbed();
            var go = new GameObject("AC4_QBWave");
            go.transform.position = pos;
            go.transform.rotation = SafeLookRotation(exhaustDir);

            var rends = new List<Renderer>(6);
            Color hdr = tint * 3.2f;
            Color hdrCore = Color.Lerp(tint, Color.white, 0.68f) * 3.7f;

            // Layered AC4 QuickBoost exhaust bell, hot core lance & dual perpendicular shockwave rings
            SpawnSfxMesh("sfx_s1020", go.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                new Vector3(1.18f, 1.18f, 1.95f), hdr, 3154, rends, texOverride: "s1020");
            SpawnSfxMesh("sfx_s0075", go.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                new Vector3(0.68f, 0.68f, 0.92f), hdrCore, 3156, rends, texOverride: "s0080");
            SpawnSfxMesh("sfx_s0023", go.transform, new Vector3(0f, 0f, 0.25f), Quaternion.Euler(0f, 180f, 0f),
                Vector3.one * 0.95f, hdr, 3152, rends, texOverride: "s0023");
            SpawnSfxMesh("sfx_s0600", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one * 0.28f, hdrCore, 3158, rends, texOverride: "s1069");

            var ps = AddAc4ParticleBurst(go.transform, "s1004", true, hdrCore, 26, 0.34f, 18f * scale, 48f * scale,
                0.78f * scale, 0.06f, 0.42f * scale, coneAngle: 22f, stretch: true);

            var lgt = TryAttachTransientLight(go, tint, 15f * scale, 52f * scale, highPriority: true);
            var anim = go.AddComponent<AC4TempExpandFade>();
            anim.SetupRenderers(rends, lgt, Vector3.one * (0.85f * scale), Vector3.one * (4.10f * scale), 0.34f, ps);
        }

        public static void SpawnAssaultArmorBlast(Vector3 center, Color kojimaColor, float radius = 115f)
        {
            EnsureProbed();
            var go = new GameObject("AC4_AssaultArmor");
            go.transform.position = center;

            var rends = new List<Renderer>(6);
            Color hdrOuter = kojimaColor * 2.8f;
            Color hdrInner = Color.Lerp(kojimaColor, Color.white, 0.65f) * 3.2f;

            SpawnSfxMesh("sfx_s1220", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one, hdrOuter, 3160, rends);
            SpawnSfxMesh("sfx_s0050", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one * 0.45f, hdrInner, 3164, rends);
            SpawnSfxMesh("sfx_s1050", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one * 0.16f, hdrOuter, 3158, rends);

            var ps1 = AddAc4ParticleBurst(go.transform, "s1201", true, hdrInner, 24, 0.72f, 22f, 65f, 8.5f, 18f, 3.0f);
            var ps2 = AddAc4ParticleBurst(go.transform, "s1038", true, hdrOuter, 30, 0.65f, 35f, 95f, 2.2f, 0.2f, 2.0f);

            if (_noWarheadAirEffect != null)
            {
                var noFx = UnityEngine.Object.Instantiate(_noWarheadAirEffect, center, Quaternion.identity);
                StripGameLogicComponents(noFx);
                noFx.transform.localScale = Vector3.one * Mathf.Clamp(radius / 55f, 0.9f, 2.2f);
                foreach (var ps in noFx.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(true);
                UnityEngine.Object.Destroy(noFx, 5.5f);
            }

            var lgt = TryAttachTransientLight(go, kojimaColor, 28f, radius * 1.4f, highPriority: true);
            var anim = go.AddComponent<AC4TempExpandFade>();
            anim.SetupRenderers(rends, lgt, Vector3.one * 4f, Vector3.one * (radius * 0.96f), 0.72f, ps1, ps2);
        }

        public static void SpawnPaHitSpark(Vector3 pos, Color kojimaColor, Vector3 hitNormal = default, bool isPaBreak = false)
        {
            EnsureProbed();
            var go = new GameObject(isPaBreak ? "AC4_PABreakWave" : "AC4_PAHitRipple");
            go.transform.position = pos;

            Vector3 faceDir = hitNormal.sqrMagnitude > 0.01f
                ? hitNormal.normalized
                : (AC4Camera.MainCam != null ? (AC4Camera.MainCam.transform.position - pos).normalized : Vector3.up);
            Quaternion faceRot = SafeLookRotation(faceDir);

            var rends = new List<Renderer>(4);
            Color hdr = kojimaColor * (isPaBreak ? 3.2f : 2.7f);
            Color hdrCore = Color.Lerp(kojimaColor, Color.white, 0.58f) * (isPaBreak ? 3.8f : 3.2f);

            // 1. 3D Kojima Barrier Dome / Shell Ripple (s1220 smooth dome + s1224 faceted PA hex shell)
            SpawnSfxMesh("sfx_s1220", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one * (isPaBreak ? 1.8f : 1.05f), hdr * 0.85f, 3162, rends, texOverride: "s0600");
            SpawnSfxMesh("sfx_s1224", go.transform, Vector3.zero, faceRot,
                Vector3.one * (isPaBreak ? 0.24f : 0.14f), hdrCore * 0.85f, 3164, rends, texOverride: "s1224");

            // 2. Facing Shield Impact Ripple & Shock Ring
            SpawnSfxMesh("sfx_s0600", go.transform, Vector3.zero, faceRot,
                Vector3.one * (isPaBreak ? 0.55f : 0.28f), hdrCore, 3166, rends, texOverride: "s0600");
            SpawnSfxMesh("sfx_s0600", go.transform, Vector3.zero, faceRot * Quaternion.Euler(0f, 0f, 35f),
                Vector3.one * (isPaBreak ? 0.48f : 0.24f), hdr, 3168, rends, texOverride: "s1069");

            var psSparks = AddAc4ParticleBurst(go.transform, "s1004", true, hdrCore,
                isPaBreak ? 34 : 18, isPaBreak ? 0.48f : 0.28f,
                isPaBreak ? 18f : 9f, isPaBreak ? 52f : 28f,
                isPaBreak ? 1.15f : 0.72f, 0.06f,
                isPaBreak ? 2.2f : 0.75f, stretch: true);
            var psKoji = AddAc4ParticleBurst(go.transform, "s1038", true, hdr,
                isPaBreak ? 20 : 10, isPaBreak ? 0.55f : 0.30f,
                3f, isPaBreak ? 18f : 9f,
                isPaBreak ? 2.6f : 1.4f, 0.15f,
                isPaBreak ? 2.6f : 0.9f);
            var lgt = TryAttachTransientLight(go, kojimaColor, isPaBreak ? 22f : 11f, isPaBreak ? 65f : 26f, highPriority: isPaBreak);

            var anim = go.AddComponent<AC4TempExpandFade>();
            anim.SetupRenderers(rends, lgt, Vector3.one * (isPaBreak ? 1.4f : 0.85f), Vector3.one * (isPaBreak ? 11.5f : 4.2f), isPaBreak ? 0.48f : 0.28f, psSparks, psKoji);
        }

        public static void SpawnLaserBeam(Vector3 start, Vector3 end, Color beamCol, float width, float duration = 0.24f)
        {
            SpawnEnergyBeam(start, end, beamCol, width, duration, didHit: false, hitNormal: Vector3.up, hitArmor: false);
        }

        public static void SpawnEnergyBeam(Vector3 start, Vector3 end, Color beamCol, float width, float duration, bool didHit, Vector3 hitNormal, bool hitArmor)
        {
            EnsureProbed();
            Vector3 span = end - start;
            float len = Mathf.Max(1f, span.magnitude);
            Vector3 dir = span / len;
            Quaternion beamRot = SafeLookRotation(dir);

            var go = new GameObject("AC4_EnergyBeam");
            Color hdrCore = Color.Lerp(beamCol, Color.white, 0.80f) * 3.4f;
            Color hdrOuter = beamCol * 2.5f;

            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = width;
            lr.endWidth = width * 0.78f;
            lr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1100", hdrCore, 3205);
            lr.startColor = Color.white;
            lr.endColor = hdrCore;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var outer = new GameObject("AC4_EnergyOuter");
            outer.transform.SetParent(go.transform, false);
            var olr = outer.AddComponent<LineRenderer>();
            olr.positionCount = 2;
            olr.SetPosition(0, start);
            olr.SetPosition(1, end);
            olr.startWidth = width * 3.1f;
            olr.endWidth = width * 2.3f;
            olr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1004", hdrOuter, 3200);
            olr.startColor = new Color(beamCol.r, beamCol.g, beamCol.b, 0.78f);
            olr.endColor = new Color(beamCol.r, beamCol.g, beamCol.b, 0.18f);
            olr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Ionized aperture rings along the barrel & early beam + bright diffraction flash
            var muzGo = new GameObject("AC4_EnergyMuzzle");
            muzGo.transform.position = start;
            muzGo.transform.rotation = beamRot;
            var mRends = new List<Renderer>(4);
            SpawnSfxMesh("sfx_s1170", muzGo.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                Vector3.one * Mathf.Clamp(width * 1.85f, 0.85f, 2.8f), hdrCore, 3172, mRends);
            SpawnSfxMesh("sfx_s0600", muzGo.transform, Vector3.forward * Mathf.Min(12f, len * 0.15f), Quaternion.identity,
                Vector3.one * Mathf.Clamp(width * 0.35f, 0.2f, 0.9f), hdrOuter, 3168, mRends, texOverride: "s0600");
            if (len > 45f)
            {
                SpawnSfxMesh("sfx_s0023", muzGo.transform, Vector3.forward * Mathf.Min(42f, len * 0.35f), Quaternion.identity,
                    Vector3.one * Mathf.Clamp(width * 0.55f, 0.3f, 1.4f), hdrOuter, 3166, mRends, texOverride: "s0023");
            }
            var mPs = AddAc4ParticleBurst(muzGo.transform, "s1004", true, hdrCore, 12, 0.24f, 14f, 38f, 0.55f, 0.05f, 0.35f, coneAngle: 18f, stretch: true);
            var mLgt = TryAttachTransientLight(muzGo, beamCol, 9f, 24f, highPriority: true);
            muzGo.AddComponent<AC4TempExpandFade>().SetupRenderers(mRends, mLgt, Vector3.one * 0.7f, Vector3.one * 1.9f, duration * 0.85f, mPs);

            if (didHit)
            {
                var impGo = new GameObject("AC4_EnergyImpact");
                impGo.transform.position = end;
                impGo.transform.rotation = SafeLookRotation(hitNormal.sqrMagnitude > 0.01f ? hitNormal : -dir);
                var iRends = new List<Renderer>(3);
                SpawnSfxMesh("sfx_s0600", impGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * Mathf.Clamp(width * 0.45f, 0.22f, 1.0f), hdrCore, 3170, iRends, texOverride: "s0600");
                SpawnSfxMesh("sfx_s1220", impGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * Mathf.Clamp(width * 0.9f, 0.4f, 2.0f), hdrOuter, 3164, iRends);
                var iPs = AddAc4ParticleBurst(impGo.transform, "s1004", true, hdrCore, hitArmor ? 18 : 12, 0.34f, 8f, 28f, 0.72f, 0.04f, 0.4f, coneAngle: 68f, stretch: true);
                impGo.AddComponent<AC4TempExpandFade>().SetupRenderers(iRends, null, Vector3.one * 0.65f, Vector3.one * 2.8f, 0.32f, iPs);
            }

            go.AddComponent<AC4BeamFade>().Setup(lr, olr, duration);
        }

        public static void SpawnPlasmaBlast(Vector3 start, Vector3 end, Color plasmaCol, bool isHeavyCannon, bool didHit, Vector3 hitNormal, bool hitArmor)
        {
            EnsureProbed();
            Vector3 span = end - start;
            float len = Mathf.Max(1f, span.magnitude);
            Vector3 dir = span / len;
            Quaternion beamRot = SafeLookRotation(dir);
            float dur = isHeavyCannon ? 0.38f : 0.26f;

            var go = new GameObject("AC4_PlasmaBeam");
            Color hdrCore = Color.Lerp(plasmaCol, Color.white, 0.76f) * 3.4f;
            Color hdrOuter = plasmaCol * 2.6f;

            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = isHeavyCannon ? 1.15f : 0.58f;
            lr.endWidth = isHeavyCannon ? 0.95f : 0.48f;
            lr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1100", hdrCore, 3206);
            lr.startColor = Color.white;
            lr.endColor = hdrCore;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Turbulent sinuous plasma shroud around core beam
            var outer = new GameObject("AC4_PlasmaArc");
            outer.transform.SetParent(go.transform, false);
            var olr = CreateHelicalBeamRenderer(outer, start, end, 22, isHeavyCannon ? 1.55f : 0.85f, 2.5f, 0f, isHeavyCannon ? 3.2f : 1.8f, hdrOuter, "s1038", 3201);

            var muzGo = new GameObject("AC4_PlasmaMuzzle");
            muzGo.transform.position = start;
            muzGo.transform.rotation = beamRot;
            var mRends = new List<Renderer>(3);
            SpawnSfxMesh("sfx_s1220", muzGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * (isHeavyCannon ? 1.1f : 0.65f), hdrOuter, 3168, mRends, texOverride: "s0600");
            SpawnSfxMesh("sfx_s1020", muzGo.transform, Vector3.forward * 1.2f, Quaternion.Euler(0f, 180f, 0f), Vector3.one * (isHeavyCannon ? 1.5f : 0.95f), hdrCore, 3172, mRends, texOverride: "s1020");
            var mPs = AddAc4ParticleBurst(muzGo.transform, "s1038", true, hdrOuter, isHeavyCannon ? 18 : 10, 0.36f, 6f, 22f, 1.35f, 0.1f, 0.8f, coneAngle: 28f);
            var mLgt = TryAttachTransientLight(muzGo, plasmaCol, isHeavyCannon ? 16f : 10f, isHeavyCannon ? 42f : 24f, highPriority: true);
            muzGo.AddComponent<AC4TempExpandFade>().SetupRenderers(mRends, mLgt, Vector3.one * 0.7f, Vector3.one * 2.1f, dur * 0.85f, mPs);

            if (didHit)
            {
                var impGo = new GameObject("AC4_PlasmaImpact");
                impGo.transform.position = end;
                Quaternion nRot = SafeLookRotation(hitNormal.sqrMagnitude > 0.01f ? hitNormal : -dir);
                var iRends = new List<Renderer>(4);
                SpawnSfxMesh("sfx_s1220", impGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * (isHeavyCannon ? 1.8f : 1.0f), hdrOuter, 3165, iRends);
                SpawnSfxMesh("sfx_s0050", impGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * (isHeavyCannon ? 0.9f : 0.5f), hdrCore, 3169, iRends);
                SpawnSfxMesh("sfx_s0600", impGo.transform, Vector3.zero, nRot, Vector3.one * (isHeavyCannon ? 0.85f : 0.45f), hdrCore, 3171, iRends, texOverride: "s0600");
                var pVort = AddAc4ParticleBurst(impGo.transform, "s1038", true, hdrOuter, isHeavyCannon ? 26 : 16, 0.55f, 8f, isHeavyCannon ? 36f : 22f, isHeavyCannon ? 3.2f : 1.8f, 0.25f, 1.8f);
                var pSpk = AddAc4ParticleBurst(impGo.transform, "s1004", true, hdrCore, 18, 0.40f, 16f, 44f, 0.95f, 0.05f, 0.55f, stretch: true);
                var iLgt = TryAttachTransientLight(impGo, plasmaCol, isHeavyCannon ? 22f : 13f, isHeavyCannon ? 55f : 32f, highPriority: true);
                impGo.AddComponent<AC4TempExpandFade>().SetupRenderers(iRends, iLgt, Vector3.one * 1.0f, Vector3.one * (isHeavyCannon ? 7.5f : 4.2f), 0.50f, pVort, pSpk);
            }

            go.AddComponent<AC4BeamFade>().Setup(lr, olr, dur);
        }

        public static void SpawnKojimaBlast(Vector3 start, Vector3 end, Color kojimaCol, bool isHeavyCannon, bool didHit, Vector3 hitNormal, bool hitArmor)
        {
            EnsureProbed();
            Vector3 span = end - start;
            float len = Mathf.Max(1f, span.magnitude);
            Vector3 dir = span / len;
            Quaternion beamRot = SafeLookRotation(dir);
            float dur = isHeavyCannon ? 0.58f : 0.36f;

            var go = new GameObject("AC4_KojimaBeam");
            Color hdrCore = Color.Lerp(kojimaCol, Color.white, 0.78f) * 3.8f;
            Color hdrKoji = kojimaCol * 3.0f;
            Color hdrEmerald = new Color(0.16f, 1.0f, 0.64f) * 2.8f;

            // 1. Razor white-jade Kojima core + massive emerald containment shroud
            var lrCore = go.AddComponent<LineRenderer>();
            lrCore.positionCount = 2;
            lrCore.SetPosition(0, start);
            lrCore.SetPosition(1, end);
            lrCore.startWidth = isHeavyCannon ? 1.55f : 0.72f;
            lrCore.endWidth = isHeavyCannon ? 1.25f : 0.58f;
            lrCore.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1100", hdrCore, 3210);
            lrCore.startColor = Color.white;
            lrCore.endColor = hdrCore;
            lrCore.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var shroudObj = new GameObject("AC4_KojimaShroud");
            shroudObj.transform.SetParent(go.transform, false);
            var lrShroud = shroudObj.AddComponent<LineRenderer>();
            lrShroud.positionCount = 2;
            lrShroud.SetPosition(0, start);
            lrShroud.SetPosition(1, end);
            lrShroud.startWidth = isHeavyCannon ? 4.4f : 2.1f;
            lrShroud.endWidth = isHeavyCannon ? 3.5f : 1.7f;
            lrShroud.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1004", hdrKoji, 3204);
            lrShroud.startColor = new Color(kojimaCol.r, kojimaCol.g, kojimaCol.b, 0.85f);
            lrShroud.endColor = new Color(kojimaCol.r, kojimaCol.g, kojimaCol.b, 0.25f);
            lrShroud.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2. Counter-rotating helical KP ribbons twisting down the Kojima beam
            var helixA = new GameObject("AC4_KojimaHelixA");
            helixA.transform.SetParent(go.transform, false);
            var lrHelixA = CreateHelicalBeamRenderer(helixA, start, end, 28, isHeavyCannon ? 2.6f : 1.3f, 4.2f, 0f, isHeavyCannon ? 0.65f : 0.34f, hdrCore, "s1038", 3207);

            var helixB = new GameObject("AC4_KojimaHelixB");
            helixB.transform.SetParent(go.transform, false);
            var lrHelixB = CreateHelicalBeamRenderer(helixB, start, end, 28, isHeavyCannon ? 2.6f : 1.3f, -4.2f, Mathf.PI, isHeavyCannon ? 0.55f : 0.28f, hdrEmerald, "s1100", 3208);

            // 3. Kojima muzzle ignition dome, PA hex aperture, and shock-rings spaced along barrel axis
            var muzGo = new GameObject("AC4_KojimaMuzzle");
            muzGo.transform.position = start;
            muzGo.transform.rotation = beamRot;
            var mRends = new List<Renderer>(8);
            SpawnSfxMesh("sfx_s1220", muzGo.transform, Vector3.zero, Quaternion.identity,
                Vector3.one * (isHeavyCannon ? 2.1f : 1.1f), hdrKoji, 3164, mRends, texOverride: "s0600");
            SpawnSfxMesh("sfx_s1224", muzGo.transform, Vector3.zero, Quaternion.identity,
                Vector3.one * (isHeavyCannon ? 0.34f : 0.18f), hdrCore, 3168, mRends, texOverride: "s1224");
            SpawnSfxMesh("sfx_s1170", muzGo.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                Vector3.one * (isHeavyCannon ? 3.2f : 1.8f), hdrCore, 3172, mRends);
            int ringCnt = isHeavyCannon ? 4 : 2;
            for (int r = 0; r < ringCnt; r++)
            {
                float zOff = 6f + r * (isHeavyCannon ? 28f : 18f);
                if (zOff >= len * 0.8f) break;
                float rScl = (isHeavyCannon ? 0.72f : 0.42f) * (1f - r * 0.14f);
                SpawnSfxMesh("sfx_s0600", muzGo.transform, Vector3.forward * zOff, Quaternion.Euler(0f, 0f, r * 35f),
                    Vector3.one * rScl, hdrKoji, 3166 + r, mRends, texOverride: "s0600");
            }
            var mPs = AddAc4ParticleBurst(muzGo.transform, "s1038", true, hdrEmerald, isHeavyCannon ? 30 : 16, 0.48f, 10f, 34f, isHeavyCannon ? 2.2f : 1.3f, 0.15f, 1.4f, coneAngle: 35f);
            var mLgt = TryAttachTransientLight(muzGo, kojimaCol, isHeavyCannon ? 24f : 14f, isHeavyCannon ? 72f : 38f, highPriority: true);
            muzGo.AddComponent<AC4TempExpandFade>().SetupRenderers(mRends, mLgt, Vector3.one * 0.85f, Vector3.one * (isHeavyCannon ? 2.9f : 1.9f), dur * 0.82f, mPs);

            // 4. Cataclysmic Kojima Particle blast dome at impact
            if (didHit)
            {
                if (isHeavyCannon && _noWarheadAirEffect != null)
                {
                    var noFx = UnityEngine.Object.Instantiate(_noWarheadAirEffect, end, Quaternion.identity);
                    StripGameLogicComponents(noFx);
                    RegisterTransientFx(noFx);
                    noFx.transform.localScale = Vector3.one * 1.45f;
                    foreach (var ps in noFx.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(true);
                    UnityEngine.Object.Destroy(noFx, 5.5f);
                }

                var impGo = new GameObject("AC4_KojimaImpact");
                impGo.transform.position = end;
                Quaternion nRot = SafeLookRotation(hitNormal.sqrMagnitude > 0.01f ? hitNormal : -dir);
                var iRends = new List<Renderer>(6);
                SpawnSfxMesh("sfx_s1220", impGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * (isHeavyCannon ? 2.4f : 1.2f), hdrKoji, 3160, iRends, texOverride: "s0600");
                SpawnSfxMesh("sfx_s1224", impGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * (isHeavyCannon ? 0.45f : 0.22f), hdrCore, 3164, iRends, texOverride: "s1224");
                SpawnSfxMesh("sfx_s0600", impGo.transform, Vector3.zero, nRot, Vector3.one * (isHeavyCannon ? 1.15f : 0.55f), hdrCore, 3168, iRends, texOverride: "s0600");
                SpawnSfxMesh("sfx_s0050", impGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * (isHeavyCannon ? 1.1f : 0.55f), hdrEmerald, 3170, iRends);

                var kpCloud = AddAc4ParticleBurst(impGo.transform, "s1201", true, hdrEmerald, isHeavyCannon ? 26 : 14, 0.72f, 14f, isHeavyCannon ? 55f : 28f, isHeavyCannon ? 6.5f : 3.2f, isHeavyCannon ? 11f : 5f, 2.4f);
                var kpSparks = AddAc4ParticleBurst(impGo.transform, "s1004", true, hdrCore, isHeavyCannon ? 34 : 18, 0.50f, 22f, isHeavyCannon ? 68f : 36f, 1.3f, 0.06f, 1.2f, stretch: true);
                var iLgt = TryAttachTransientLight(impGo, kojimaCol, isHeavyCannon ? 30f : 18f, isHeavyCannon ? 95f : 48f, highPriority: true);
                impGo.AddComponent<AC4TempExpandFade>().SetupRenderers(iRends, iLgt, Vector3.one * (isHeavyCannon ? 2.2f : 1.0f), Vector3.one * (isHeavyCannon ? 18f : 7.5f), isHeavyCannon ? 0.70f : 0.46f, kpCloud, kpSparks);
            }

            go.AddComponent<AC4BeamFade>().SetupMulti(new[] { lrCore, lrShroud, lrHelixA, lrHelixB }, dur);
        }

        private static LineRenderer CreateHelicalBeamRenderer(
            GameObject host, Vector3 start, Vector3 end, int segments,
            float radius, float turns, float phaseOffset, float lineWidth, Color col, string texKey, int rq)
        {
            var lr = host.AddComponent<LineRenderer>();
            lr.positionCount = segments + 1;
            Vector3 span = end - start;
            float len = Mathf.Max(1f, span.magnitude);
            Vector3 fwd = span / len;
            Vector3 right = Vector3.Cross(fwd, Mathf.Abs(fwd.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 up = Vector3.Cross(right, fwd).normalized;

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float env = Mathf.Sin(t * Mathf.PI);
                float ang = t * turns * Mathf.PI * 2f + phaseOffset;
                Vector3 pt = Vector3.Lerp(start, end, t) + (right * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * (radius * env);
                lr.SetPosition(i, pt);
            }

            lr.startWidth = lineWidth;
            lr.endWidth = lineWidth * 0.65f;
            lr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial(texKey, col, rq);
            lr.startColor = col;
            lr.endColor = new Color(col.r, col.g, col.b, 0.22f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return lr;
        }

        public static void SpawnBladeSlash(Transform origin, Vector3 localDir, Color bladeCol, float range, bool isRight)
        {
            EnsureProbed();
            var go = new GameObject("AC4_BladeSlash");
            go.transform.position = origin.position + origin.TransformDirection(localDir) * (range * 0.25f);
            go.transform.rotation = Quaternion.LookRotation(origin.forward, origin.up) * Quaternion.Euler(0f, 0f, isRight ? -24f : 24f);

            var rends = new List<Renderer>(4);
            Color hdrArc = bladeCol * 2.7f;
            Color hdrCore = Color.Lerp(bladeCol, Color.white, 0.7f) * 3.0f;

            // AC4 swept laser blade slash arc (sfx_s0432) + blade core (sfx_s1827)
            float s = Mathf.Clamp(range / 12f, 1.4f, 4.2f);
            SpawnSfxMesh("sfx_s0432", go.transform, Vector3.zero, Quaternion.Euler(0f, isRight ? -15f : 195f, 0f),
                new Vector3(s, s * 0.75f, s), hdrArc, 3165, rends);
            SpawnSfxMesh("sfx_s1827", go.transform, new Vector3(0f, 0f, 0.4f), Quaternion.identity,
                new Vector3(s * 0.55f, s * 0.55f, s * 1.15f), hdrCore, 3170, rends);

            var ps = AddAc4ParticleBurst(go.transform, "s1038", true, hdrCore, 16, 0.30f, 8f, 24f, 0.9f, 0.08f, 1.2f, coneAngle: 55f);
            var lgt = TryAttachTransientLight(go, bladeCol, 14f, range, highPriority: true);

            var anim = go.AddComponent<AC4TempExpandFade>();
            anim.SetupRenderers(rends, lgt, Vector3.one * 0.65f, Vector3.one * 1.38f, 0.30f, ps);
        }

        public static void SpawnMuzzleFlash(Vector3 pos, Quaternion rot, Color col, float scale = 1.0f, bool isEnergy = false)
        {
            EnsureProbed();
            float now = Time.unscaledTime;
            if (_noGunMuzzleFlashTemplate != null && !isEnergy && (scale >= 1.25f || now - _lastNoMuzzleTime >= 0.065f))
            {
                _lastNoMuzzleTime = now;
                var noFx = UnityEngine.Object.Instantiate(_noGunMuzzleFlashTemplate, pos, rot);
                StripGameLogicComponents(noFx);
                RegisterTransientFx(noFx);
                noFx.transform.localScale = Vector3.one * Mathf.Clamp(scale, 0.5f, 2.2f);
                foreach (var ps in noFx.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(true);
                UnityEngine.Object.Destroy(noFx, 1.2f);
            }

            var go = new GameObject("AC4_MuzzleFlash");
            go.transform.position = pos;
            go.transform.rotation = rot;

            var rends = new List<Renderer>(2);
            string meshId = isEnergy ? "sfx_s1170" : (scale > 1.35f ? "sfx_s1066" : "sfx_s1063");
            Color hdr = Color.Lerp(col, Color.white, 0.45f) * 2.8f;

            SpawnSfxMesh(meshId, go.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                Vector3.one * Mathf.Clamp(scale, 0.65f, 2.4f), hdr, 3168, rends);

            var lgt = TryAttachTransientLight(go, col, 7f * scale, 16f * scale, highPriority: isEnergy || scale >= 1.25f);
            var anim = go.AddComponent<AC4TempExpandFade>();
            anim.SetupRenderers(rends, lgt, Vector3.one * 0.6f, Vector3.one * 1.35f, 0.12f);
        }

        public static void SpawnExplosion(Vector3 pos, float powerScale = 1f, Color? overrideCol = null, Vector3 normal = default, bool hitArmor = false)
        {
            EnsureProbed();
            bool nearWater = pos.y <= Datum.LocalSeaY + 1.5f;
            Quaternion surfRot = normal.sqrMagnitude > 0.01f ? Quaternion.LookRotation(normal) : Quaternion.identity;

            if (powerScale >= 0.72f)
            {
                GameObject tmpl = nearWater
                    ? (_noWarheadWaterEffect ?? _noWarheadTerrainEffect)
                    : (hitArmor ? (_noWarheadArmorEffect ?? _noWarheadTerrainEffect) : (_noWarheadTerrainEffect ?? _noWarheadAirEffect));
                if (tmpl != null)
                {
                    var noFx = UnityEngine.Object.Instantiate(tmpl, pos, surfRot);
                    StripGameLogicComponents(noFx);
                    noFx.transform.localScale = Vector3.one * Mathf.Clamp(powerScale * 0.75f, 0.55f, 1.85f);
                    foreach (var ps in noFx.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(true);
                    UnityEngine.Object.Destroy(noFx, 6.0f);
                }
            }
            else if (Time.unscaledTime - _lastNoSmallImpactTime >= 0.06f)
            {
                _lastNoSmallImpactTime = Time.unscaledTime;
                GameObject impTmpl = nearWater ? _noGunWaterImpact : (hitArmor ? _noGunArmorImpact : _noGunGroundImpact);
                if (impTmpl != null)
                {
                    var noFx = UnityEngine.Object.Instantiate(impTmpl, pos, surfRot);
                    StripGameLogicComponents(noFx);
                    noFx.transform.localScale = Vector3.one * Mathf.Clamp(powerScale * 1.5f, 0.6f, 1.5f);
                    foreach (var ps in noFx.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(true);
                    UnityEngine.Object.Destroy(noFx, 3.0f);
                }
            }

            var go = new GameObject("AC4_Explosion");
            go.transform.position = pos;

            Color c = overrideCol ?? new Color(1f, 0.58f, 0.18f, 1f);
            Color hdrFire = c * 2.7f;
            var rends = new List<Renderer>(4);

            SpawnSfxMesh("sfx_s1220", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one, hdrFire, 3162, rends);

            ParticleSystem ps1 = null, ps2 = null;
            if (powerScale >= 0.65f)
            {
                SpawnSfxMesh("sfx_s1209", go.transform, Vector3.zero, Quaternion.identity,
                    Vector3.one * 0.55f, hdrFire, 3158, rends, texOverride: "s1221");
                ps1 = AddAc4ParticleBurst(go.transform, "s1201", true, hdrFire, 12, 0.55f, 4f * powerScale, 15f * powerScale,
                    2.6f * powerScale, 5.5f * powerScale, 0.9f * powerScale);
                ps2 = AddAc4ParticleBurst(go.transform, "s1204", false, new Color(0.28f, 0.26f, 0.25f, 0.65f), 10, 1.4f,
                    2f * powerScale, 10f * powerScale, 3.5f * powerScale, 9.0f * powerScale, 1.2f * powerScale, gravity: -0.15f);
            }
            else
            {
                ps1 = AddAc4ParticleBurst(go.transform, "s1038", true, hdrFire, 8, 0.25f, 5f, 18f, 0.8f, 0.1f, 0.35f);
            }

            var lgt = TryAttachTransientLight(go, c, 14f * powerScale, 45f * powerScale, highPriority: powerScale >= 0.65f);
            var anim = go.AddComponent<AC4TempExpandFade>();
            anim.SetupRenderers(rends, lgt, Vector3.one * (0.9f * powerScale), Vector3.one * (7.5f * powerScale), Mathf.Clamp(0.36f * powerScale, 0.22f, 0.65f), ps1, ps2);
        }

        public static GameObject AttachKineticProjectileVisual(Transform hostProj, AC4PartDef part, Color tint)
        {
            EnsureProbed();
            string sub = (part?.subCategory ?? "").ToUpperInvariant();
            bool isHeavyShell = sub.Contains("GRENADE") || sub.Contains("BAZOOKA") || sub.Contains("ROCKET") || sub.Contains("CANNON");
            bool isEnergy = sub.Contains("LASER") || sub.Contains("PLASMA") || sub.Contains("KOJIMA") || sub.Contains("RAIL") || sub.Contains("PULSE");

            Color hdr = Color.Lerp(tint, Color.white, 0.55f) * 3.8f;
            GameObject vis;
            if (isHeavyShell && !isEnergy)
            {
                vis = SpawnSfxMesh("sfx_s1275", hostProj, Vector3.zero, Quaternion.identity,
                    new Vector3(1.15f, 1.15f, 4.0f), hdr, 3155, sharedMat: true)
                    ?? SpawnSfxMesh("sfx_s1005", hostProj, Vector3.zero, Quaternion.identity,
                    new Vector3(1.15f, 1.15f, 4.2f), hdr, 3155, sharedMat: true);
            }
            else if (isEnergy || sub.Contains("RAIL"))
            {
                vis = SpawnSfxMesh("sfx_s1142", hostProj, Vector3.zero, Quaternion.identity,
                    new Vector3(1.25f, 1.25f, 5.2f), hdr, 3160, sharedMat: true)
                    ?? SpawnSfxMesh("sfx_s1005", hostProj, Vector3.zero, Quaternion.identity,
                    new Vector3(1.25f, 1.25f, 5.2f), hdr, 3160, sharedMat: true);
            }
            else
            {
                vis = SpawnSfxMesh("sfx_s1005", hostProj, Vector3.zero, Quaternion.identity,
                    new Vector3(0.90f, 0.90f, 5.2f), hdr, 3160, sharedMat: true);
            }

            var tr = hostProj.gameObject.AddComponent<TrailRenderer>();
            tr.time = isHeavyShell ? 0.44f : (isEnergy ? 0.34f : 0.28f);
            tr.startWidth = isHeavyShell ? 1.15f : (isEnergy ? 1.05f : 0.65f);
            tr.endWidth = 0.08f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!isEnergy && !isHeavyShell && _noTracerMaterial != null)
            {
                if (_sharedNoTracerMat == null)
                {
                    _sharedNoTracerMat = new Material(_noTracerMaterial);
                    _sharedNoTracerMat.color = Color.white * 3.8f;
                    if (_sharedNoTracerMat.HasProperty("_EmissionColor"))
                        _sharedNoTracerMat.SetColor("_EmissionColor", Color.white * 3.8f);
                }
                tr.sharedMaterial = _sharedNoTracerMat;
            }
            else
            {
                tr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial(isEnergy ? "s1100" : "s1004", hdr, 3190);
            }
            tr.startColor = Color.Lerp(tint, Color.white, 0.60f);
            tr.endColor = new Color(tint.r, tint.g, tint.b, 0f);
            return vis;
        }

        public static GameObject AttachMissileVisual(Transform parent, Color trailCol, out List<ParticleSystem> trails, out TrailRenderer trailRend)
        {
            EnsureProbed();
            trails = new List<ParticleSystem>();
            trailRend = null;

            GameObject visRoot = null;
            if (_noMissileVisualTemplate != null)
            {
                visRoot = UnityEngine.Object.Instantiate(_noMissileVisualTemplate, parent, false);
                visRoot.name = "NO_MissileVisual";
                visRoot.transform.localPosition = Vector3.zero;
                visRoot.transform.localRotation = Quaternion.identity;
                visRoot.transform.localScale = Vector3.one * 1.35f;
                StripGameLogicComponents(visRoot);

                foreach (var ps in visRoot.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.gameObject.SetActive(true);
                    var main = ps.main;
                    main.simulationSpace = ParticleSystemSimulationSpace.World;
                    main.playOnAwake = true;
                    var em = ps.emission;
                    em.enabled = true;
                    if (em.rateOverTimeMultiplier < 14f) em.rateOverTime = 36f;
                    ps.Play(true);
                    trails.Add(ps);
                }
                foreach (var l in visRoot.GetComponentsInChildren<Light>(true))
                    l.enabled = false;
            }
            else
            {
                visRoot = SpawnSfxMesh("sfx_s1275", parent, Vector3.zero, Quaternion.identity,
                    Vector3.one * 0.75f, trailCol * 2.2f, 3155, sharedMat: true);
                trailRend = AttachTrailComponent(parent.gameObject, trailCol, 0.75f, 0.55f);
            }

            // Always layer AC4 tail flare at nozzle
            if (SpawnSfxMesh("sfx_s1256", parent, new Vector3(0f, 0f, -1.1f), Quaternion.Euler(0f, 180f, 0f),
                Vector3.one * 0.7f, Color.Lerp(trailCol, Color.white, 0.4f) * 2.5f, 3162, sharedMat: true) == null)
            {
                SpawnSfxMesh("sfx_s0026", parent, new Vector3(0f, 0f, -1.1f), Quaternion.Euler(0f, 180f, 0f),
                    Vector3.one * 0.6f, Color.Lerp(trailCol, Color.white, 0.4f) * 2.5f, 3162, sharedMat: true);
            }

            return visRoot;
        }

        public static GameObject AttachMissileTrail(Transform parent, Color trailCol)
        {
            AttachMissileVisual(parent, trailCol, out _, out _);
            return parent.gameObject;
        }

        private static TrailRenderer AttachTrailComponent(GameObject target, Color trailCol, float time, float width)
        {
            var tr = target.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.startWidth = width;
            tr.endWidth = 0.05f;
            tr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1004", trailCol * 2.2f, 3155);
            tr.startColor = trailCol;
            tr.endColor = new Color(trailCol.r, trailCol.g, trailCol.b, 0f);
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tr;
        }

        private static readonly List<GameObject> _transientFx = new List<GameObject>(256);

        public static void RegisterTransientFx(GameObject go)
        {
            if (go == null) return;
            if (_transientFx.Count > 220)
            {
                for (int i = _transientFx.Count - 1; i >= 0; i--)
                {
                    if (_transientFx[i] == null) _transientFx.RemoveAt(i);
                }
            }
            if (!_transientFx.Contains(go))
                _transientFx.Add(go);
        }

        public static void ClearHandlesParticlesAndPlumes(AC4AssemblyHandles h)
        {
            if (h == null) return;
            DisablePlumeList(h.mainPlumes);
            DisablePlumeList(h.backPlumes);
            DisablePlumeList(h.sidePlumesL);
            DisablePlumeList(h.sidePlumesR);
            DisablePlumeList(h.obPlumes);

            if (h.root != null)
            {
                var pss = h.root.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < pss.Length; i++)
                {
                    if (pss[i] != null) pss[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                var trs = h.root.GetComponentsInChildren<TrailRenderer>(true);
                for (int i = 0; i < trs.Length; i++)
                {
                    if (trs[i] != null) trs[i].Clear();
                }
            }
        }

        private static void DisablePlumeList(List<GameObject> plumes)
        {
            if (plumes == null) return;
            for (int i = 0; i < plumes.Count; i++)
            {
                var p = plumes[i];
                if (p == null) continue;
                var pss = p.GetComponentsInChildren<ParticleSystem>(true);
                for (int k = 0; k < pss.Length; k++)
                {
                    if (pss[k] != null) pss[k].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                if (p.activeSelf) p.SetActive(false);
            }
        }

        public static void DespawnAllTransientParticles(bool clearAllUnitPlumes = true)
        {
            AC4Projectile.ClearPausedParticlesAndTrails();

            for (int i = _transientFx.Count - 1; i >= 0; i--)
            {
                var fx = _transientFx[i];
                _transientFx.RemoveAt(i);
                if (fx == null) continue;
                var pss = fx.GetComponentsInChildren<ParticleSystem>(true);
                for (int k = 0; k < pss.Length; k++)
                {
                    if (pss[k] != null) pss[k].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                var trs = fx.GetComponentsInChildren<TrailRenderer>(true);
                for (int k = 0; k < trs.Length; k++)
                {
                    if (trs[k] != null) trs[k].Clear();
                }
                UnityEngine.Object.Destroy(fx);
            }

            if (AC4Session.PlayerHandles != null)
                ClearHandlesParticlesAndPlumes(AC4Session.PlayerHandles);

            if (clearAllUnitPlumes && UnitRegistry.allUnits != null)
            {
                for (int i = 0; i < UnitRegistry.allUnits.Count; i++)
                {
                    if (UnitRegistry.allUnits[i] is AC4NextUnit nextU && nextU != null)
                    {
                        var pss = nextU.GetComponentsInChildren<ParticleSystem>(true);
                        for (int k = 0; k < pss.Length; k++)
                        {
                            if (pss[k] != null) pss[k].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        }
                        var trs = nextU.GetComponentsInChildren<TrailRenderer>(true);
                        for (int k = 0; k < trs.Length; k++)
                        {
                            if (trs[k] != null) trs[k].Clear();
                        }
                        foreach (var tr in nextU.GetComponentsInChildren<Transform>(true))
                        {
                            if (tr != null && tr.name == "AC4_Plume" && tr.gameObject.activeSelf)
                                tr.gameObject.SetActive(false);
                        }
                    }
                }
            }
        }

        public static void DetachAndFadeTrails(List<ParticleSystem> trails, TrailRenderer tr, GameObject visualObj)
        {
            if (trails != null)
            {
                foreach (var ps in trails)
                {
                    if (ps == null) continue;
                    ps.transform.SetParent(null, true);
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    RegisterTransientFx(ps.gameObject);
                    UnityEngine.Object.Destroy(ps.gameObject, 4.5f);
                }
            }
            if (tr != null)
            {
                tr.emitting = false;
                tr.transform.SetParent(null, true);
                RegisterTransientFx(tr.gameObject);
                UnityEngine.Object.Destroy(tr.gameObject, tr.time + 0.25f);
            }
            if (visualObj != null)
                UnityEngine.Object.Destroy(visualObj);
        }
    }

    public class AC4TempExpandFade : MonoBehaviour
    {
        private static MaterialPropertyBlock _mpb;

        private List<Renderer> _rends;
        private readonly List<Color> _c0s = new List<Color>();
        private ParticleSystem _ps1;
        private ParticleSystem _ps2;
        private Light _lgt;
        private bool _hasTrackedLight;
        private Vector3 _s0, _s1;
        private float _dur, _t;
        private float _lgt0;

        public void SetupRenderers(List<Renderer> rends, Light lgt, Vector3 s0, Vector3 s1, float dur, ParticleSystem ps1 = null, ParticleSystem ps2 = null)
        {
            AC4VfxBank.RegisterTransientFx(gameObject);
            _rends = rends;
            _lgt = lgt;
            _hasTrackedLight = lgt != null;
            _lgt0 = lgt != null ? lgt.intensity : 0f;
            _s0 = s0;
            _s1 = s1;
            _dur = Mathf.Max(0.05f, dur);
            _ps1 = ps1;
            _ps2 = ps2;

            _c0s.Clear();
            if (_rends != null)
            {
                for (int i = 0; i < _rends.Count; i++)
                {
                    var r = _rends[i];
                    var m = r != null ? r.sharedMaterial : null;
                    Color c = Color.white;
                    if (m != null)
                    {
                        if (m.HasProperty("_BaseColor")) c = m.GetColor("_BaseColor");
                        else if (m.HasProperty("_Color")) c = m.GetColor("_Color");
                    }
                    _c0s.Add(c);
                }
            }
            transform.localScale = _s0;
        }

        private void ReleaseLight()
        {
            if (_hasTrackedLight)
            {
                _hasTrackedLight = false;
                AC4VfxBank.ReleaseTransientLight();
            }
            if (_lgt != null) _lgt.enabled = false;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float u = Mathf.Clamp01(_t / _dur);
            float ease = 1f - (1f - u) * (1f - u);
            transform.localScale = Vector3.Lerp(_s0, _s1, ease);

            float fade = 1f - u;
            if (_rends != null && _rends.Count > 0)
            {
                _mpb ??= new MaterialPropertyBlock();
                for (int i = 0; i < _rends.Count; i++)
                {
                    var r = _rends[i];
                    if (r == null) continue;
                    Color c = _c0s[i] * fade;
                    _mpb.Clear();
                    _mpb.SetColor("_Color", c);
                    _mpb.SetColor("_BaseColor", c);
                    _mpb.SetColor("_TintColor", c);
                    _mpb.SetColor("_EmissionColor", c);
                    r.SetPropertyBlock(_mpb);
                }
            }
            if (_lgt != null) _lgt.intensity = _lgt0 * (1f - u * u);

            if (_t >= _dur)
            {
                ReleaseLight();
                bool hasLivePs = (_ps1 != null && _ps1.IsAlive(true)) || (_ps2 != null && _ps2.IsAlive(true));
                if (hasLivePs)
                {
                    if (_rends != null)
                    {
                        for (int i = 0; i < _rends.Count; i++)
                            if (_rends[i] != null) _rends[i].enabled = false;
                    }
                    Destroy(gameObject, 1.8f);
                    enabled = false;
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }

        private void OnDestroy()
        {
            ReleaseLight();
        }
    }

    public class AC4PlumeFlicker : MonoBehaviour
    {
        private Vector3 _baseScale = Vector3.one;
        private float _freqA;
        private float _freqB;
        private float _ampRad;
        private float _ampLen;
        private float _phase;
        private bool _hasScale;

        public void Setup(float scale, bool isOb)
        {
            _freqA = isOb ? 32f : 24f;
            _freqB = isOb ? 49f : 37f;
            _ampRad = isOb ? 0.11f : 0.08f;
            _ampLen = isOb ? 0.24f : 0.16f;
            _phase = UnityEngine.Random.Range(0f, 6.283f);
            _hasScale = false;
        }

        private void OnEnable()
        {
            if (!_hasScale)
            {
                _baseScale = transform.localScale;
                if (_baseScale.sqrMagnitude < 1e-4f) _baseScale = Vector3.one;
                _hasScale = true;
            }
        }

        private void Update()
        {
            if (!_hasScale || Time.timeScale <= 0.001f) return;
            float t = Time.unscaledTime + _phase;
            float p1 = Mathf.Sin(t * _freqA);
            float p2 = Mathf.Cos(t * _freqB);
            float rMul = 1f + p1 * _ampRad;
            float zMul = 1f + (p1 * 0.6f + p2 * 0.4f) * _ampLen;
            transform.localScale = new Vector3(_baseScale.x * rMul, _baseScale.y * rMul, _baseScale.z * zMul);
        }
    }

    public class AC4BeamFade : MonoBehaviour
    {
        private LineRenderer[] _lines;
        private float[] _w0s;
        private float _dur, _t;

        public void Setup(LineRenderer a, LineRenderer b, float dur)
        {
            SetupMulti(new[] { a, b }, dur);
        }

        public void SetupMulti(LineRenderer[] lines, float dur)
        {
            AC4VfxBank.RegisterTransientFx(gameObject);
            _lines = lines;
            _dur = Mathf.Max(0.05f, dur);
            if (lines != null)
            {
                _w0s = new float[lines.Length];
                for (int i = 0; i < lines.Length; i++)
                    _w0s[i] = lines[i] != null ? lines[i].startWidth : 0f;
            }
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float u = Mathf.Clamp01(_t / _dur);
            float k = 1f - u;
            if (_lines != null)
            {
                for (int i = 0; i < _lines.Length; i++)
                {
                    var lr = _lines[i];
                    if (lr == null) continue;
                    lr.startWidth = _w0s[i] * k;
                    lr.endWidth = _w0s[i] * k * 0.72f;
                }
            }
            if (_t >= _dur) Destroy(gameObject);
        }
    }
}
