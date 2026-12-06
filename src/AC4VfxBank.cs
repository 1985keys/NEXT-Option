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
                string tex = string.IsNullOrEmpty(texOverride) ? sm.texPrefix : texOverride;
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
            bool worldSpace = true)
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
            pr.renderMode = ParticleSystemRenderMode.Billboard;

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

            Color hdrOuter = flameColor * 3.1f;
            Color hdrInner = Color.Lerp(flameColor, Color.white, 0.80f) * 3.6f;

            // AC4 thruster cones extend along -Z, so rotate 180Y to exhaust along +Z (localDir)
            if (scale >= 1.25f)
            {
                var outer = SpawnSfxMesh("sfx_s1011", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.62f * scale, 0.62f * scale, 0.90f * scale), hdrOuter, 3150, sharedMat: true)
                    ?? SpawnSfxMesh("sfx_s0075", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.70f * scale, 0.70f * scale, 0.95f * scale), hdrOuter, 3150, sharedMat: true);
                if (outer != null)
                {
                    SpawnSfxMesh("sfx_s0075", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                        new Vector3(0.42f * scale, 0.42f * scale, 0.68f * scale), hdrInner, 3155, sharedMat: true);
                }
            }
            else if (scale < 0.72f)
            {
                SpawnSfxMesh("sfx_s0076", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.95f * scale, 0.95f * scale, 1.35f * scale), hdrOuter, 3150, texOverride: "s0080", sharedMat: true);
                SpawnSfxMesh("sfx_s0076", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.50f * scale, 0.50f * scale, 0.78f * scale), hdrInner, 3155, texOverride: "s0080", sharedMat: true);
            }
            else
            {
                SpawnSfxMesh("sfx_s0075", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.55f * scale, 0.55f * scale, 0.74f * scale), hdrOuter, 3150, sharedMat: true);
                SpawnSfxMesh("sfx_s0076", root.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.75f * scale, 0.75f * scale, 1.15f * scale), hdrInner, 3155, texOverride: "s0080", sharedMat: true);
            }

            // Exhaust glow sparks using AC4 s1038 sprite texture
            var pGo = new GameObject("AC4_NozzleSparks");
            pGo.transform.SetParent(root.transform, false);
            var ps = pGo.AddComponent<ParticleSystem>();
            var pr = pGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1038", hdrOuter, 3160);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.22f;
            main.startSpeed = 18f * scale;
            main.startSize = 0.52f * scale;
            main.startColor = Color.Lerp(flameColor, Color.white, 0.45f);
            main.maxParticles = 28;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 34f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.14f * scale;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            root.SetActive(false);
            return root;
        }

        public static void SpawnQuickBoostBurst(Vector3 pos, Vector3 exhaustDir, Color tint, float scale = 1.0f)
        {
            EnsureProbed();
            var go = new GameObject("AC4_QBWave");
            go.transform.position = pos;
            go.transform.rotation = SafeLookRotation(exhaustDir);

            var rends = new List<Renderer>(4);
            Color hdr = tint * 3.1f;
            Color hdrCore = Color.Lerp(tint, Color.white, 0.62f) * 3.4f;

            // AC4 QuickBoost bell & dual XZ shock ring
            SpawnSfxMesh("sfx_s1020", go.transform, Vector3.zero, Quaternion.Euler(0f, 180f, 0f),
                Vector3.one * 1.12f, hdr, 3154, rends);
            SpawnSfxMesh("sfx_s1069", go.transform, Vector3.zero, Quaternion.Euler(90f, 0f, 0f),
                Vector3.one * 0.58f, hdrCore, 3150, rends);

            var ps = AddAc4ParticleBurst(go.transform, "s1038", true, hdrCore, 18, 0.32f, 12f * scale, 32f * scale,
                0.95f * scale, 0.08f, 0.35f * scale, coneAngle: 26f);

            var lgt = TryAttachTransientLight(go, tint, 12f * scale, 46f * scale, highPriority: true);
            var anim = go.AddComponent<AC4TempExpandFade>();
            anim.SetupRenderers(rends, lgt, Vector3.one * (0.95f * scale), Vector3.one * (3.45f * scale), 0.30f, ps);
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

        public static void SpawnPaHitSpark(Vector3 pos, Color kojimaColor)
        {
            EnsureProbed();
            var go = new GameObject("AC4_PAHitRipple");
            go.transform.position = pos;

            var rends = new List<Renderer>(2);
            Color hdr = kojimaColor * 2.4f;
            var ripple = SpawnSfxMesh("sfx_s0600", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one, hdr, 3165, rends)
                ?? SpawnSfxMesh("sfx_s1220", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one, hdr, 3165, rends);

            var ps = AddAc4ParticleBurst(go.transform, "s1038", true, hdr, 8, 0.24f, 6f, 18f, 0.8f, 0.05f, 0.4f);
            var lgt = TryAttachTransientLight(go, kojimaColor, 6.5f, 18f, highPriority: false);

            var anim = go.AddComponent<AC4TempExpandFade>();
            anim.SetupRenderers(rends, lgt, Vector3.one * 0.9f, Vector3.one * 4.4f, 0.24f, ps);
        }

        public static void SpawnLaserBeam(Vector3 start, Vector3 end, Color beamCol, float width, float duration = 0.24f)
        {
            EnsureProbed();
            var go = new GameObject("AC4_LaserBeam");

            Color hdrCore = Color.Lerp(beamCol, Color.white, 0.75f) * 2.8f;
            Color hdrOuter = beamCol * 2.2f;

            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = width;
            lr.endWidth = width * 0.72f;
            lr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1100", hdrCore, 3205);
            lr.startColor = Color.white;
            lr.endColor = hdrCore;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var outer = new GameObject("AC4_LaserGlow");
            outer.transform.SetParent(go.transform, false);
            var olr = outer.AddComponent<LineRenderer>();
            olr.positionCount = 2;
            olr.SetPosition(0, start);
            olr.SetPosition(1, end);
            olr.startWidth = width * 2.6f;
            olr.endWidth = width * 2.0f;
            olr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial("s1004", hdrOuter, 3200);
            olr.startColor = new Color(beamCol.r, beamCol.g, beamCol.b, 0.7f);
            olr.endColor = new Color(beamCol.r, beamCol.g, beamCol.b, 0.15f);
            olr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            SpawnMuzzleFlash(start, SafeLookRotation(end - start), beamCol, Mathf.Clamp(width * 1.4f, 0.75f, 2.2f), isEnergy: true);

            var fader = go.AddComponent<AC4BeamFade>();
            fader.Setup(lr, olr, duration);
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
            bool isEnergy = sub.Contains("LASER") || sub.Contains("PLASMA") || sub.Contains("KOJIMA") || sub.Contains("RAILGUN");

            Color hdr = Color.Lerp(tint, Color.white, 0.35f) * 2.8f;
            GameObject vis;
            if (isHeavyShell && !isEnergy)
            {
                vis = SpawnSfxMesh("sfx_s1275", hostProj, Vector3.zero, Quaternion.identity,
                    Vector3.one * 0.65f, hdr, 3155, sharedMat: true)
                    ?? SpawnSfxMesh("sfx_s1005", hostProj, Vector3.zero, Quaternion.identity,
                    Vector3.one, hdr, 3155, sharedMat: true);
            }
            else if (isEnergy || sub.Contains("RAILGUN"))
            {
                vis = SpawnSfxMesh("sfx_s1142", hostProj, Vector3.zero, Quaternion.identity,
                    Vector3.one * 0.85f, hdr, 3160, sharedMat: true)
                    ?? SpawnSfxMesh("sfx_s1005", hostProj, Vector3.zero, Quaternion.identity,
                    Vector3.one, hdr, 3160, sharedMat: true);
            }
            else
            {
                vis = SpawnSfxMesh("sfx_s1005", hostProj, Vector3.zero, Quaternion.identity,
                    new Vector3(0.42f, 0.42f, 1.35f), hdr, 3160, sharedMat: true);
            }

            var tr = hostProj.gameObject.AddComponent<TrailRenderer>();
            tr.time = isHeavyShell ? 0.38f : 0.16f;
            tr.startWidth = isHeavyShell ? 0.42f : (isEnergy ? 0.36f : 0.20f);
            tr.endWidth = 0.02f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!isEnergy && !isHeavyShell && _noTracerMaterial != null)
            {
                if (_sharedNoTracerMat == null)
                {
                    _sharedNoTracerMat = new Material(_noTracerMaterial);
                    _sharedNoTracerMat.color = Color.white * 2.4f;
                    if (_sharedNoTracerMat.HasProperty("_EmissionColor"))
                        _sharedNoTracerMat.SetColor("_EmissionColor", Color.white * 2.4f);
                }
                tr.sharedMaterial = _sharedNoTracerMat;
            }
            else
            {
                tr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial(isEnergy ? "s1100" : "s1004", hdr, 3190);
            }
            tr.startColor = Color.Lerp(tint, Color.white, 0.45f);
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

        public static void DetachAndFadeTrails(List<ParticleSystem> trails, TrailRenderer tr, GameObject visualObj)
        {
            if (trails != null)
            {
                foreach (var ps in trails)
                {
                    if (ps == null) continue;
                    ps.transform.SetParent(null, true);
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    UnityEngine.Object.Destroy(ps.gameObject, 4.5f);
                }
            }
            if (tr != null)
            {
                tr.emitting = false;
                tr.transform.SetParent(null, true);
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

    public class AC4BeamFade : MonoBehaviour
    {
        private LineRenderer _a, _b;
        private float _dur, _t, _wA0, _wB0;

        public void Setup(LineRenderer a, LineRenderer b, float dur)
        {
            _a = a; _b = b; _dur = Mathf.Max(0.05f, dur);
            _wA0 = a.startWidth; _wB0 = b.startWidth;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float u = Mathf.Clamp01(_t / _dur);
            float k = 1f - u;
            if (_a != null) { _a.startWidth = _wA0 * k; _a.endWidth = _wA0 * k * 0.7f; }
            if (_b != null) { _b.startWidth = _wB0 * k; _b.endWidth = _wB0 * k * 0.7f; }
            if (_t >= _dur) Destroy(gameObject);
        }
    }
}
