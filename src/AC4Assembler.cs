using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace ArmoredCore4NO
{
    public class AC4PartInstance
    {
        public string slot;
        public string meshId;
        public Transform rootTransform;
        public List<Transform> recoilPivots = new List<Transform>();
        public Dictionary<string, Transform> boneMap = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        public List<AC4DummyWorld> dummies = new List<AC4DummyWorld>();
        public List<Renderer> renderers = new List<Renderer>();
    }

    public struct AC4DummyWorld
    {
        public int refId;
        public int subId;
        public Transform boneTransform;
        public Vector3 localPos;
        public Vector3 localDir;
    }

    public class AC4AssemblyHandles
    {
        public GameObject root;
        public string motionBank = "ac_2";
        public Dictionary<string, Transform> motionBones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Vector3> boneRestPos = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Quaternion> boneRestRot = new Dictionary<string, Quaternion>(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, AC4PartInstance> parts = new Dictionary<string, AC4PartInstance>(StringComparer.OrdinalIgnoreCase);
        public List<Transform> muzzleR = new List<Transform>();
        public List<Transform> muzzleL = new List<Transform>();
        public List<Transform> backMuzzlesR = new List<Transform>();
        public List<Transform> backMuzzlesL = new List<Transform>();
        public List<Transform> shoulderMuzzles = new List<Transform>();

        public List<GameObject> mainPlumes = new List<GameObject>();
        public List<GameObject> backPlumes = new List<GameObject>();
        public List<GameObject> sidePlumesL = new List<GameObject>();
        public List<GameObject> sidePlumesR = new List<GameObject>();
        public List<GameObject> obPlumes = new List<GameObject>();
        public List<GameObject> eyeObjs = new List<GameObject>();
        public List<BoxCollider> hitboxes = new List<BoxCollider>();
        public float totalHeight = 11.5f;
    }

    public static class AC4Assembler
    {
        public static IEnumerator AssembleAsync(AC4Loadout lo, bool withColliders, Action<AC4AssemblyHandles> onComplete, float frameBudgetMs = 2.0f)
        {
            if (lo == null)
            {
                onComplete?.Invoke(null);
                yield break;
            }

            var meshIds = CollectLoadoutMeshIds(lo);
            var diskTask = AC4BinaryLoader.PreloadMeshBytesAsync(meshIds);
            while (!diskTask.IsCompleted)
                yield return null;

            var sw = Stopwatch.StartNew();
            var texPrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < meshIds.Count; i++)
            {
                var mdl = AC4BinaryLoader.LoadMesh(meshIds[i]);
                if (mdl != null)
                {
                    for (int s = 0; s < mdl.submeshes.Count; s++)
                    {
                        if (!string.IsNullOrEmpty(mdl.submeshes[s].texPrefix))
                            texPrefixes.Add(mdl.submeshes[s].texPrefix);
                    }
                }
                if (sw.Elapsed.TotalMilliseconds >= frameBudgetMs && i + 1 < meshIds.Count)
                {
                    yield return null;
                    sw.Restart();
                }
            }

            yield return AC4Colorizer.PrewarmPaintedTexturesCoroutine(texPrefixes, lo.colors, frameBudgetMs);

            yield return null;
            var handles = Assemble(lo, withColliders);
            onComplete?.Invoke(handles);
        }

        private static List<string> CollectLoadoutMeshIds(AC4Loadout lo)
        {
            var list = new List<string>(24);
            void Add(string id)
            {
                if (!string.IsNullOrEmpty(id) && !list.Contains(id)) list.Add(id);
            }

            var hd = AC4Catalog.GetPartOrDefault("head", lo.headId);
            var cr = AC4Catalog.GetPartOrDefault("core", lo.coreId);
            var am = AC4Catalog.GetPartOrDefault("arms", lo.armsId);
            var lg = AC4Catalog.GetPartOrDefault("legs", lo.legsId);
            var bs = AC4Catalog.GetPartOrDefault("booster", lo.boosterId);
            var armR = AC4Catalog.GetPart("arm_unit", lo.armUnitRId);
            var armL = AC4Catalog.GetPart("arm_unit", lo.armUnitLId);
            var backR = AC4Catalog.GetPart("back_unit", lo.backUnitRId);
            var backL = AC4Catalog.GetPart("back_unit", lo.backUnitLId);
            var sh = AC4Catalog.GetPart("shoulder", lo.shoulderId);

            Add(lg?.meshId);
            Add(cr?.meshId);
            Add(hd?.meshId);
            if (hd != null)
            {
                int eyeId = string.Equals(hd.meshId, "hd1010", StringComparison.OrdinalIgnoreCase)
                    ? 352
                    : (hd.monoeyeSfx > 0 ? hd.monoeyeSfx : 350);
                Add($"sfx_s{eyeId:D4}");
            }
            Add(am?.meshId);
            if (!am?.isWeaponArm ?? true)
            {
                Add(armR?.meshIdR);
                Add(armL?.meshIdL);
            }
            Add(backR?.meshIdR);
            Add(backL?.meshIdL);
            Add(sh?.meshId);
            Add(bs?.meshId);

            if (lo.stabilizers != null)
            {
                AddStabMesh(lo.stabilizers, "headTop", "sub_head_top", false, false, false, list);
                AddStabMesh(lo.stabilizers, "headSideR", "sub_head_side", false, true, false, list);
                AddStabMesh(lo.stabilizers, "headSideL", "sub_head_side", true, false, false, list);
                AddStabMesh(lo.stabilizers, "coreUpperR", "sub_core_upper", false, true, false, list);
                AddStabMesh(lo.stabilizers, "coreUpperL", "sub_core_upper", true, false, false, list);
                AddStabMesh(lo.stabilizers, "coreLowerR", "sub_core_lower", false, true, false, list);
                AddStabMesh(lo.stabilizers, "coreLowerL", "sub_core_lower", true, false, false, list);
                AddStabMesh(lo.stabilizers, "armsR", "sub_arms", false, true, false, list);
                AddStabMesh(lo.stabilizers, "armsL", "sub_arms", true, false, false, list);
                AddStabMesh(lo.stabilizers, "legsBack", "sub_legs_back", false, false, false, list);
                AddStabMesh(lo.stabilizers, "legsUpperR", "sub_legs_upper", false, true, false, list);
                AddStabMesh(lo.stabilizers, "legsUpperL", "sub_legs_upper", true, false, false, list);
                AddStabMesh(lo.stabilizers, "legsMidR", "sub_legs_middle", false, true, false, list);
                AddStabMesh(lo.stabilizers, "legsMidL", "sub_legs_middle", true, false, false, list);
            }
            return list;
        }

        private static void AddStabMesh(Dictionary<string, int> stabs, string key, string cat, bool useL, bool useR, bool backVar, List<string> dst)
        {
            if (!stabs.TryGetValue(key, out int pid) || pid <= 0) return;
            var def = AC4Catalog.GetPart(cat, pid);
            if (def == null) return;
            string mid = backVar ? (useR ? def.meshIdRB : def.meshIdLB) : (useR ? def.meshIdR : (useL ? def.meshIdL : def.meshId));
            if (!string.IsNullOrEmpty(mid) && !dst.Contains(mid)) dst.Add(mid);
        }

        public static AC4AssemblyHandles Assemble(AC4Loadout lo, bool withColliders = true)
        {
            var h = new AC4AssemblyHandles();
            h.root = new GameObject($"AC4_NEXT_{lo.name}");

            var hd = AC4Catalog.GetPartOrDefault("head", lo.headId);
            var cr = AC4Catalog.GetPartOrDefault("core", lo.coreId);
            var am = AC4Catalog.GetPartOrDefault("arms", lo.armsId);
            var lg = AC4Catalog.GetPartOrDefault("legs", lo.legsId);
            var bs = AC4Catalog.GetPartOrDefault("booster", lo.boosterId);
            var bb = AC4Catalog.GetPartOrDefault("backbooster", lo.backBoosterId);
            var sb = AC4Catalog.GetPartOrDefault("sidebooster", lo.sideBoosterId);
            var ob = AC4Catalog.GetPartOrDefault("overedbooster", lo.overedBoosterId);
            var armR = AC4Catalog.GetPart("arm_unit", lo.armUnitRId);
            var armL = AC4Catalog.GetPart("arm_unit", lo.armUnitLId);
            var backR = AC4Catalog.GetPart("back_unit", lo.backUnitRId);
            var backL = AC4Catalog.GetPart("back_unit", lo.backUnitLId);
            var sh = AC4Catalog.GetPart("shoulder", lo.shoulderId);

            h.motionBank = string.IsNullOrEmpty(lg?.motionBank) ? "ac_2" : lg.motionBank;

            // 1. Build base AC4 skeleton hierarchy from motion bank idle clip (or default biped skeleton)
            BuildSkeletonFromMotion(h);

            // 2. Mount Legs onto kosi bone with full leg bone binding to motion skeleton
            Transform kosiT = GetBone(h, "kosi", h.root.transform);
            AC4PartInstance legInst = null;
            if (lg != null)
            {
                legInst = SpawnPartModel("legs", lg.meshId, kosiT, Vector3.zero, Quaternion.identity, lo.colors, true, false, handles: h);
                if (legInst != null) h.parts["legs"] = legInst;
            }

            // 3. Mount Core onto core bone (above kosi)
            Transform coreBoneT = GetBone(h, "core", h.root.transform);
            AC4PartInstance coreInst = null;
            if (cr != null)
            {
                coreInst = SpawnPartModel("core", cr.meshId, coreBoneT, Vector3.zero, Quaternion.identity, lo.colors, true, false, handles: h);
                if (coreInst != null) h.parts["core"] = coreInst;
            }

            // 4. Mount Head onto Head bone (aligned with Core's head dummy refId=4 when available)
            if (!h.motionBones.TryGetValue("head", out Transform headBoneT) || headBoneT == null)
            {
                var hGo = new GameObject("head");
                hGo.transform.SetParent(coreBoneT, false);
                hGo.transform.localPosition = new Vector3(0f, 1.78f, 0f);
                h.motionBones["head"] = headBoneT = hGo.transform;
            }
            if (coreInst != null && TryFindDummyLocal(coreInst, 4, out Vector3 headSock, out _))
                headBoneT.localPosition = headSock;
            headBoneT.localScale = Vector3.one;
            h.boneRestPos["head"] = headBoneT.localPosition;
            if (hd != null)
            {
                var hdInst = SpawnPartModel("head", hd.meshId, headBoneT, Vector3.zero, Quaternion.identity, lo.colors, true, false, handles: h);
                if (hdInst != null)
                {
                    foreach (var r in hdInst.renderers)
                    {
                        if (r != null)
                        {
                            r.enabled = true;
                            r.forceRenderingOff = false;
                            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                            r.gameObject.layer = 0;
                        }
                    }
                    h.parts["head"] = hdInst;
                    MountHeadMonoeye(h, hd, hdInst, headBoneT, lo.colors);
                    if (hdInst.renderers.Count == 0)
                        AC4Plugin.Log?.LogWarning($"AC4Assembler: head '{hd.meshId}' spawned with 0 renderers!");
                    else if (withColliders && hdInst.renderers[0] != null)
                    {
                        var r0 = hdInst.renderers[0];
                        var mf0 = r0.GetComponent<MeshFilter>();
                        var mat0 = r0.sharedMaterial;
                        AC4Plugin.Log?.LogInfo($"AC4Assembler: head '{hd.meshId}' rends={hdInst.renderers.Count} verts={(mf0?.sharedMesh != null ? mf0.sharedMesh.vertexCount : 0)} shader='{(mat0?.shader != null ? mat0.shader.name : "null")}' pass={mat0?.shader?.passCount ?? -1} q={(mat0 != null ? mat0.renderQueue : -1)} bounds={r0.bounds.size}");
                    }
                }
                else
                {
                    AC4Plugin.Log?.LogWarning($"AC4Assembler: failed to load head mesh '{hd.meshId}'!");
                }
            }

            // 5. Mount Arms onto l_kata & r_kata (aligned with Core arm dummies refId=5 Left, refId=6 Right)
            Transform lKataT = GetBone(h, "l_kata", coreBoneT);
            Transform rKataT = GetBone(h, "r_kata", coreBoneT);
            if (coreInst != null)
            {
                if (TryFindDummyLocal(coreInst, 5, out Vector3 lArmSock, out _)) lKataT.localPosition = lArmSock;
                if (TryFindDummyLocal(coreInst, 6, out Vector3 rArmSock, out _)) rKataT.localPosition = rArmSock;
                h.boneRestPos["l_kata"] = lKataT.localPosition;
                h.boneRestPos["r_kata"] = rKataT.localPosition;
            }
            AC4PartInstance amInst = null;
            if (am != null)
            {
                amInst = SpawnArmsPart(am.meshId, h, lKataT, rKataT, lo.colors);
                if (amInst != null)
                {
                    h.parts["arms"] = amInst;
                    if (am.isWeaponArm)
                    {
                        ExtractMuzzles(amInst, h.muzzleR, isRightFilter: true);
                        ExtractMuzzles(amInst, h.muzzleL, isRightFilter: false);
                    }
                }
            }

            // 6. Mount Arm Units (R -> r_te @ refId=3 grip, L -> l_te @ refId=1 grip)
            if (!am?.isWeaponArm ?? true)
            {
                Transform rHandT = GetBone(h, "r_te", rKataT);
                Transform lHandT = GetBone(h, "l_te", lKataT);
                Vector3 rGrip = new Vector3(-0.18f, 0.12f, 0.42f);
                Vector3 lGrip = new Vector3(0.18f, 0.12f, 0.42f);
                if (amInst != null)
                {
                    if (TryFindDummyLocal(amInst, 3, out Vector3 gdR, out _)) rGrip = gdR;
                    if (TryFindDummyLocal(amInst, 1, out Vector3 gdL, out _)) lGrip = gdL;
                }
                if (armR != null)
                {
                    var arInst = SpawnPartModel("arm_r", armR.meshIdR, rHandT, rGrip, Quaternion.identity, lo.colors, true, false);
                    if (arInst != null) { h.parts["arm_r"] = arInst; ExtractMuzzles(arInst, h.muzzleR, null); }
                }
                if (armL != null)
                {
                    bool mirror = string.Equals(armL.meshIdL, armL.meshIdR, StringComparison.OrdinalIgnoreCase) && armL.meshIdL.StartsWith("hr", StringComparison.OrdinalIgnoreCase);
                    var alInst = SpawnPartModel("arm_l", armL.meshIdL, lHandT, lGrip, Quaternion.identity, lo.colors, true, mirror);
                    if (alInst != null) { h.parts["arm_l"] = alInst; ExtractMuzzles(alInst, h.muzzleL, null); }
                }
            }

            // 7. Mount Back Units (L -> core dummy 1 x<0, R -> core dummy 2 x>0; exact bl/br meshes)
            Vector3 backPosR = new Vector3(1.15f, 2.15f, -1.75f);
            Vector3 backPosL = new Vector3(-1.15f, 2.15f, -1.75f);
            if (coreInst != null)
            {
                if (TryFindDummyLateral(coreInst, 1, xIsLeft: true, out var dpL) || TryFindDummyByPos(coreInst, xIsLeft: true, minY: 1.4f, out dpL))
                    backPosL = dpL;
                if (TryFindDummyLateral(coreInst, 2, xIsLeft: false, out var dpR) || TryFindDummyByPos(coreInst, xIsLeft: false, minY: 1.4f, out dpR))
                    backPosR = dpR;
            }
            if (backR != null)
            {
                var brInst = SpawnPartModel("back_r", backR.meshIdR, coreBoneT, backPosR, Quaternion.identity, lo.colors, true, false);
                if (brInst != null) { h.parts["back_r"] = brInst; ExtractMuzzles(brInst, h.backMuzzlesR, null); }
            }
            if (backL != null)
            {
                bool mirrorB = string.Equals(backL.meshIdL, backL.meshIdR, StringComparison.OrdinalIgnoreCase) && backL.meshIdL.StartsWith("br", StringComparison.OrdinalIgnoreCase);
                var blInst = SpawnPartModel("back_l", backL.meshIdL, coreBoneT, backPosL, Quaternion.identity, lo.colors, true, mirrorB);
                if (blInst != null) { h.parts["back_l"] = blInst; ExtractMuzzles(blInst, h.backMuzzlesL, null); }
            }

            // 8. Mount Shoulder Unit ONCE (AC4 sh* .acmesh contains both Left '5' and Right '6' pods!)
            if (sh != null)
            {
                var shInst = SpawnShoulderPart(sh.meshId, h, amInst, lKataT, rKataT, lo.colors);
                if (shInst != null)
                {
                    h.parts["shoulder"] = shInst;
                    ExtractMuzzles(shInst, h.shoulderMuzzles, null);
                }
            }

            // 9. Mount Main Booster Pods (bs* -> core sockets refId 8 L & 9 R) + authentic chassis thruster plumes
            // Note: bb*/sb*/ob* meshes in AC4 are 4-5m garage inspection props; on a NEXT those thrusters are built into Core/Arms/Legs/OB vents!
            Color boostCol = Color.Lerp(lo.colors.EyeColor, new Color(0.35f, 0.78f, 1.0f), 0.55f);
            Color obCol = Color.Lerp(lo.colors.EyeColor, new Color(0.25f, 1.0f, 0.75f), 0.7f);

            if (bs != null)
            {
                var bsInst = SpawnMainBoosterPart(bs.meshId, coreInst, coreBoneT, lo.colors, h, boostCol);
                if (bsInst != null) h.parts["booster"] = bsInst;
            }

            // Back-thrust plumes (braking / reverse): from Legs forward thigh vents (ref 25/27/40/41) or fallback
            if (legInst != null)
            {
                foreach (var dm in legInst.dummies)
                {
                    if ((dm.refId == 25 || dm.refId == 27 || dm.refId == 40 || dm.refId == 41) && dm.localDir.z > 0.4f)
                        h.backPlumes.Add(AC4VfxBank.CreateThrusterPlume(kosiT, dm.localPos, dm.localDir, boostCol, 0.75f));
                }
            }

            // Side-thrust plumes (strafe L/R): from Arms shoulder side nozzles (ref 11/12 Left, 13/14 Right) or Legs (30/31)
            if (amInst != null)
            {
                foreach (var dm in amInst.dummies)
                {
                    if ((dm.refId == 11 || dm.refId == 12) && dm.localDir.x < -0.45f)
                        h.sidePlumesL.Add(AC4VfxBank.CreateThrusterPlume(lKataT, dm.localPos, dm.localDir, boostCol, 0.78f));
                    else if ((dm.refId == 13 || dm.refId == 14) && dm.localDir.x > 0.45f)
                        h.sidePlumesR.Add(AC4VfxBank.CreateThrusterPlume(rKataT, dm.localPos, dm.localDir, boostCol, 0.78f));
                }
            }

            // Overed Boost plumes: directly from Core's animated ob_* hatch bones + rear OB vents
            if (coreInst != null)
            {
                foreach (var kv in coreInst.boneMap)
                {
                    if (kv.Key.IndexOf("ob", StringComparison.OrdinalIgnoreCase) >= 0 && kv.Value != null)
                        h.obPlumes.Add(AC4VfxBank.CreateThrusterPlume(kv.Value, new Vector3(0f, 0f, -0.15f), Vector3.back, obCol, 1.35f));
                }
                foreach (var dm in coreInst.dummies)
                {
                    if (dm.refId == 8 || dm.refId == 9)
                        h.obPlumes.Add(AC4VfxBank.CreateThrusterPlume(coreBoneT, dm.localPos, dm.localDir, obCol, 1.45f));
                }
            }

            // Guarantee directional plumes exist even on donor parts missing nozzle dummies
            EnsureFallbackPlume(h.mainPlumes, coreBoneT, new Vector3(-0.6f, 0.9f, -1.3f), new Vector3(0f, -0.7f, -0.7f), boostCol, 1.0f);
            EnsureFallbackPlume(h.backPlumes, coreBoneT, new Vector3(0f, 1.1f, 1.4f), Vector3.forward, boostCol, 0.85f);
            EnsureFallbackPlume(h.sidePlumesR, rKataT, new Vector3(1.5f, 0f, -0.4f), Vector3.right, boostCol, 0.85f);
            EnsureFallbackPlume(h.sidePlumesL, lKataT, new Vector3(-1.5f, 0f, -0.4f), Vector3.left, boostCol, 0.85f);
            EnsureFallbackPlume(h.obPlumes, coreBoneT, new Vector3(0f, 1.2f, -1.8f), Vector3.back, obCol, 1.45f);

            // 10. Mount AC4 Stabilizers using exact part socket dummies when available
            MountStabilizers(h, lo, headBoneT, coreBoneT, lKataT, rKataT, coreInst, amInst);

            // 11. Evaluate Idle (ap2=0) pose FIRST, then measure posed foot minY so feet sit flush on local y = 0!
            AC4Animator.ApplyIdlePoseImmediate(h);

            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in h.parts.Values)
            {
                foreach (var r in p.renderers)
                {
                    if (r == null) continue;
                    minY = Mathf.Min(minY, r.bounds.min.y);
                    maxY = Mathf.Max(maxY, r.bounds.max.y);
                }
            }
            if (minY < float.MaxValue)
            {
                h.totalHeight = Mathf.Clamp(maxY - minY, 6f, 18f);
                if (Mathf.Abs(minY) > 0.02f && h.motionBones.TryGetValue("master", out var mst))
                {
                    mst.localPosition -= new Vector3(0f, minY, 0f);
                    h.boneRestPos["master"] = mst.localPosition;
                }
            }

            if (withColliders)
            {
                AttachBodyHitboxes(h);
            }

            return h;
        }

        private static void AttachBodyHitboxes(AC4AssemblyHandles h)
        {
            if (h == null || h.root == null) return;

            Transform headBoneT = GetBone(h, "head", null);
            Transform coreBoneT = GetBone(h, "core", h.root.transform);
            Transform kosiT = GetBone(h, "kosi", h.root.transform);

            if (headBoneT != null)
            {
                var headRends = h.parts.TryGetValue("head", out var hp) ? hp.renderers : null;
                var hc = AddFittedBoxCollider(
                    headBoneT,
                    headRends,
                    new Vector3(0f, 0.55f, 0f),
                    new Vector3(1.3f, 1.1f, 1.4f),
                    new Vector3(0.75f, 0.7f, 0.75f),
                    new Vector3(3.0f, 2.8f, 3.2f));
                if (hc != null) h.hitboxes.Add(hc);
            }

            if (coreBoneT != null)
            {
                var coreRends = h.parts.TryGetValue("core", out var cp) ? cp.renderers : null;
                var cc = AddFittedBoxCollider(
                    coreBoneT,
                    coreRends,
                    new Vector3(0f, 1.4f, 0f),
                    new Vector3(3.0f, 2.8f, 2.6f),
                    new Vector3(1.6f, 1.6f, 1.5f),
                    new Vector3(5.6f, 4.6f, 5.2f));
                if (cc != null) h.hitboxes.Add(cc);
            }

            bool addedKosi = false;
            if (h.parts.TryGetValue("legs", out var legInst) && legInst.renderers.Count > 0)
            {
                var byBone = new Dictionary<Transform, List<Renderer>>();
                foreach (var r in legInst.renderers)
                {
                    if (r == null) continue;
                    Transform boneT = r.transform.parent;
                    if (boneT == null || boneT == h.root.transform || string.Equals(boneT.name, "master", StringComparison.OrdinalIgnoreCase))
                        boneT = kosiT;
                    if (boneT == null) continue;
                    if (!byBone.TryGetValue(boneT, out var list))
                    {
                        list = new List<Renderer>();
                        byBone[boneT] = list;
                    }
                    list.Add(r);
                }

                foreach (var kv in byBone)
                {
                    if (kv.Key == kosiT) addedKosi = true;
                    var lc = AddFittedBoxCollider(
                        kv.Key,
                        kv.Value,
                        new Vector3(0f, 0f, 0f),
                        new Vector3(1.4f, 1.8f, 1.6f),
                        new Vector3(0.6f, 0.55f, 0.6f),
                        new Vector3(4.8f, 5.2f, 5.2f));
                    if (lc != null) h.hitboxes.Add(lc);
                }
            }

            if (!addedKosi && kosiT != null)
            {
                var kc = AddFittedBoxCollider(
                    kosiT,
                    null,
                    new Vector3(0f, -0.4f, 0f),
                    new Vector3(2.8f, 2.2f, 2.2f),
                    new Vector3(1.4f, 1.2f, 1.2f),
                    new Vector3(4.5f, 4.0f, 4.0f));
                if (kc != null) h.hitboxes.Add(kc);
            }
        }

        private static BoxCollider AddFittedBoxCollider(
            Transform bone,
            List<Renderer> renderers,
            Vector3 fallbackCenter,
            Vector3 fallbackSize,
            Vector3 minSize,
            Vector3 maxSize)
        {
            if (bone == null) return null;

            bool hasBounds = false;
            Bounds localBounds = default;

            if (renderers != null)
            {
                for (int i = 0; i < renderers.Count; i++)
                {
                    var r = renderers[i];
                    if (r == null) continue;

                    Bounds srcBounds;
                    Transform srcT;
                    if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                    {
                        srcBounds = mf.sharedMesh.bounds;
                        srcT = r.transform;
                    }
                    else
                    {
                        srcBounds = r.bounds;
                        srcT = null;
                    }

                    Vector3 c = srcBounds.center;
                    Vector3 e = srcBounds.extents;
                    for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 pt = new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz);
                        Vector3 localPt = srcT != null
                            ? bone.InverseTransformPoint(srcT.TransformPoint(pt))
                            : bone.InverseTransformPoint(pt);
                        if (!hasBounds)
                        {
                            localBounds = new Bounds(localPt, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(localPt);
                        }
                    }
                }
            }

            Vector3 center = hasBounds ? localBounds.center : fallbackCenter;
            Vector3 size = hasBounds ? localBounds.size : fallbackSize;
            size = new Vector3(
                Mathf.Clamp(size.x, minSize.x, maxSize.x),
                Mathf.Clamp(size.y, minSize.y, maxSize.y),
                Mathf.Clamp(size.z, minSize.z, maxSize.z));

            var bc = bone.gameObject.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
            return bc;
        }

        private static void BuildSkeletonFromMotion(AC4AssemblyHandles h)
        {
            var idle = AC4AnimBank.GetMotionClip(h.motionBank, 0);
            if (idle == null || idle.tracks.Count == 0)
            {
                string[] fallbackNames = { "master", "center", "c_center", "core", "head", "l_kata", "l_2ude", "l_ude", "l_te", "r_kata", "r_2ude", "r_ude", "r_te", "k_center", "kosi" };
                Transform cur = h.root.transform;
                foreach (string bn in fallbackNames)
                {
                    var go = new GameObject(bn);
                    go.transform.SetParent(cur, false);
                    h.motionBones[bn] = go.transform;
                    h.boneRestPos[bn] = Vector3.zero;
                    h.boneRestRot[bn] = Quaternion.identity;
                    if (bn == "master" || bn == "center" || bn == "c_center" || bn == "core") cur = go.transform;
                }
                return;
            }

            var created = new Transform[idle.tracks.Count];
            for (int i = 0; i < idle.tracks.Count; i++)
            {
                var tr = idle.tracks[i];
                var go = new GameObject(tr.boneName);
                Transform parentT = (tr.parentIdx >= 0 && tr.parentIdx < i && created[tr.parentIdx] != null)
                    ? created[tr.parentIdx]
                    : h.root.transform;
                go.transform.SetParent(parentT, false);
                go.transform.localPosition = tr.restPos;
                go.transform.localRotation = Quaternion.identity;
                created[i] = go.transform;
                h.motionBones[tr.boneName] = go.transform;
                h.boneRestPos[tr.boneName] = tr.restPos;
                h.boneRestRot[tr.boneName] = Quaternion.identity;
            }
        }

        private static void MountHeadMonoeye(AC4AssemblyHandles h, AC4PartDef hd, AC4PartInstance hdInst, Transform headBoneT, AC4ColorConfig colors)
        {
            if (hd == null || hdInst == null) return;
            int eyeId = string.Equals(hd.meshId, "hd1010", StringComparison.OrdinalIgnoreCase)
                ? 352
                : (hd.monoeyeSfx > 0 ? hd.monoeyeSfx : 350);
            string eyeMeshId = $"sfx_s{eyeId:D4}";

            Transform eyeParent = headBoneT;
            Vector3 eyePos = new Vector3(0f, 0.35f, 0.45f);
            foreach (var d in hdInst.dummies)
            {
                if (d.refId == 61)
                {
                    if (d.boneTransform != null) eyeParent = d.boneTransform;
                    eyePos = d.localPos;
                    break;
                }
            }

            Color eyeHdr = colors.EyeColor;
            if (eyeHdr.maxColorComponent < 0.1f) eyeHdr = new Color(1.0f, 0.35f, 0.1f, 1f);
            eyeHdr *= 2.8f;

            var eyeInst = SpawnPartModelInternal("head_eye", eyeMeshId, eyeParent, eyePos, Quaternion.identity,
                colors, resetRootBone: false, mirrorX: false, bindToMotionBones: false, handles: null,
                additiveTint: eyeHdr, additiveQueue: 3160);
            if (eyeInst == null && eyeMeshId != "sfx_s0350")
            {
                eyeInst = SpawnPartModelInternal("head_eye", "sfx_s0350", eyeParent, eyePos, Quaternion.identity,
                    colors, resetRootBone: false, mirrorX: false, bindToMotionBones: false, handles: null,
                    additiveTint: eyeHdr, additiveQueue: 3160);
            }
            if (eyeInst != null && eyeInst.rootTransform != null)
                h.eyeObjs.Add(eyeInst.rootTransform.gameObject);
        }

        private static AC4PartInstance SpawnPartModel(string slot, string meshId, Transform parentBone, Vector3 localOffset, Quaternion localRot, AC4ColorConfig colors, bool resetRootBone, bool mirrorX, AC4AssemblyHandles handles = null)
        {
            return SpawnPartModelInternal(slot, meshId, parentBone, localOffset, localRot, colors, resetRootBone, mirrorX, handles != null, handles);
        }

        private static AC4PartInstance SpawnPartModelInternal(string slot, string meshId, Transform parentBone, Vector3 localOffset, Quaternion localRot, AC4ColorConfig colors, bool resetRootBone, bool mirrorX, bool bindToMotionBones, AC4AssemblyHandles handles, Color? additiveTint = null, int additiveQueue = 3150)
        {
            var mdl = AC4BinaryLoader.LoadMesh(meshId);
            if (mdl == null) return null;

            var inst = new AC4PartInstance { slot = slot, meshId = meshId };
            var rootGo = new GameObject($"Part_{slot}_{meshId}");
            rootGo.transform.SetParent(parentBone, false);
            rootGo.transform.localPosition = localOffset;
            rootGo.transform.localRotation = localRot;
            if (mirrorX) rootGo.transform.localScale = new Vector3(-1f, 1f, 1f);
            inst.rootTransform = rootGo.transform;
            inst.recoilPivots.Add(rootGo.transform);

            var boneObjs = new Transform[mdl.bones.Count];
            for (int i = 0; i < mdl.bones.Count; i++)
            {
                var bd = mdl.bones[i];
                Transform bPar = (bd.parentIdx >= 0 && bd.parentIdx < i && boneObjs[bd.parentIdx] != null)
                    ? boneObjs[bd.parentIdx]
                    : rootGo.transform;

                Transform targetT = null;
                if (bindToMotionBones && handles != null && handles.motionBones.TryGetValue(bd.name, out var skelT) && skelT != null)
                {
                    targetT = skelT;
                    string nl = bd.name.ToLowerInvariant();
                    if (i > 0 && nl != "kosi" && nl != "core" && nl != "head")
                    {
                        targetT.localPosition = bd.restPos;
                        handles.boneRestPos[bd.name] = bd.restPos;
                    }
                }
                else
                {
                    var bgo = new GameObject(bd.name);
                    bgo.transform.SetParent(bPar, false);
                    bgo.transform.localPosition = (i == 0 && resetRootBone) ? Vector3.zero : bd.restPos;
                    bgo.transform.localRotation = bd.restRot;
                    targetT = bgo.transform;
                }
                boneObjs[i] = targetT;
                inst.boneMap[bd.name] = targetT;
            }

            foreach (var sm in mdl.submeshes)
            {
                Transform bPar = (sm.boneIdx >= 0 && sm.boneIdx < boneObjs.Length) ? boneObjs[sm.boneIdx] : rootGo.transform;
                var smGo = new GameObject($"Sub_{sm.matName}");
                smGo.transform.SetParent(bPar, false);
                var mf = smGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sm.mesh;
                var mr = smGo.AddComponent<MeshRenderer>();
                if (additiveTint.HasValue)
                {
                    mr.sharedMaterial = AC4Colorizer.GetCachedAdditiveVfxMaterial(sm.texPrefix, additiveTint.Value, additiveQueue);
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else
                {
                    mr.sharedMaterial = AC4Colorizer.GetMaterial(
                        sm.texPrefix,
                        sm.alphaBlend,
                        colors,
                        doubleSided: string.Equals(slot, "head", StringComparison.OrdinalIgnoreCase));
                }
                inst.renderers.Add(mr);
            }

            foreach (var d in mdl.dummies)
            {
                Transform bPar = (d.parentBone >= 0 && d.parentBone < boneObjs.Length) ? boneObjs[d.parentBone] : rootGo.transform;
                inst.dummies.Add(new AC4DummyWorld
                {
                    refId = d.refId,
                    subId = d.subId,
                    boneTransform = bPar,
                    localPos = d.localPos,
                    localDir = d.localDir
                });
            }

            return inst;
        }

        private static AC4PartInstance SpawnArmsPart(string meshId, AC4AssemblyHandles h, Transform lKataT, Transform rKataT, AC4ColorConfig colors)
        {
            var mdl = AC4BinaryLoader.LoadMesh(meshId);
            if (mdl == null) return null;

            var inst = new AC4PartInstance { slot = "arms", meshId = meshId, rootTransform = h.root.transform };
            var boneObjs = new Transform[mdl.bones.Count];
            var boneIsMotion = new bool[mdl.bones.Count];

            for (int i = 0; i < mdl.bones.Count; i++)
            {
                var bd = mdl.bones[i];
                // Attach l_kata -> skeleton l_kata, r_kata -> skeleton r_kata, child bones under respective limb bone!
                string nl = bd.name.ToLowerInvariant();
                Transform skelTarget = h.motionBones.TryGetValue(bd.name, out var existing) ? existing : null;
                if (skelTarget != null)
                {
                    boneObjs[i] = skelTarget;
                    boneIsMotion[i] = true;
                    if (nl != "l_kata" && nl != "r_kata")
                    {
                        // Preserve exact part bone rest length so heavy/slender arms connect cleanly!
                        skelTarget.localPosition = bd.restPos;
                        h.boneRestPos[bd.name] = bd.restPos;
                    }
                    inst.boneMap[bd.name] = skelTarget;
                }
                else
                {
                    var bgo = new GameObject(bd.name);
                    bool parentKnown = bd.parentIdx >= 0 && bd.parentIdx < i && boneObjs[bd.parentIdx] != null;
                    bool isRightRoot = bd.name == "2" || bd.name == "3" || bd.name == "6" || nl.StartsWith("r") || nl.EndsWith("_r") || bd.restPos.x > 0.05f;
                    Transform par = parentKnown ? boneObjs[bd.parentIdx] : (isRightRoot ? rKataT : lKataT);
                    bgo.transform.SetParent(par, false);
                    bgo.transform.localPosition = bd.restPos;
                    bgo.transform.localRotation = bd.restRot;
                    boneObjs[i] = bgo.transform;
                    inst.boneMap[bd.name] = bgo.transform;
                    if (!parentKnown || boneIsMotion[bd.parentIdx])
                        inst.recoilPivots.Add(bgo.transform);
                }
            }

            foreach (var sm in mdl.submeshes)
            {
                Transform bPar = (sm.boneIdx >= 0 && sm.boneIdx < boneObjs.Length && boneObjs[sm.boneIdx] != null) ? boneObjs[sm.boneIdx] : lKataT;
                var smGo = new GameObject($"ArmSub_{sm.matName}");
                smGo.transform.SetParent(bPar, false);
                var mf = smGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sm.mesh;
                var mr = smGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = AC4Colorizer.GetMaterial(sm.texPrefix, sm.alphaBlend, colors);
                inst.renderers.Add(mr);
            }

            foreach (var d in mdl.dummies)
            {
                Transform bPar = (d.parentBone >= 0 && d.parentBone < boneObjs.Length && boneObjs[d.parentBone] != null) ? boneObjs[d.parentBone] : lKataT;
                inst.dummies.Add(new AC4DummyWorld { refId = d.refId, subId = d.subId, boneTransform = bPar, localPos = d.localPos, localDir = d.localDir });
            }
            return inst;
        }

        private static AC4PartInstance SpawnShoulderPart(string meshId, AC4AssemblyHandles h, AC4PartInstance armsInst, Transform lKataT, Transform rKataT, AC4ColorConfig colors)
        {
            var mdl = AC4BinaryLoader.LoadMesh(meshId);
            if (mdl == null) return null;

            Vector3 lShPos = new Vector3(-1.7f, 0f, -0.45f);
            Vector3 rShPos = new Vector3(1.7f, 0f, -0.45f);
            if (armsInst != null)
            {
                if (TryFindDummyLateral(armsInst, 5, xIsLeft: true, out var dpL)) lShPos = dpL;
                if (TryFindDummyLateral(armsInst, 6, xIsLeft: false, out var dpR)) rShPos = dpR;
            }

            var mountL = new GameObject($"Part_shoulderL_{meshId}");
            mountL.transform.SetParent(lKataT, false);
            mountL.transform.localPosition = lShPos;

            var mountR = new GameObject($"Part_shoulderR_{meshId}");
            mountR.transform.SetParent(rKataT, false);
            mountR.transform.localPosition = rShPos;

            var inst = new AC4PartInstance { slot = "shoulder", meshId = meshId, rootTransform = mountR.transform };
            inst.recoilPivots.Add(mountL.transform);
            inst.recoilPivots.Add(mountR.transform);
            var boneObjs = new Transform[mdl.bones.Count];

            for (int i = 0; i < mdl.bones.Count; i++)
            {
                var bd = mdl.bones[i];
                var bgo = new GameObject(bd.name);
                if (bd.parentIdx >= 0 && bd.parentIdx < i && boneObjs[bd.parentIdx] != null)
                {
                    bgo.transform.SetParent(boneObjs[bd.parentIdx], false);
                    bgo.transform.localPosition = bd.restPos;
                    bgo.transform.localRotation = bd.restRot;
                }
                else
                {
                    bool isRight = bd.name == "6" || (bd.name != "5" && bd.restPos.x > 0f);
                    bgo.transform.SetParent(isRight ? mountR.transform : mountL.transform, false);
                    bgo.transform.localPosition = Vector3.zero;
                    bgo.transform.localRotation = bd.restRot;
                }
                boneObjs[i] = bgo.transform;
                inst.boneMap[bd.name] = bgo.transform;
            }

            foreach (var sm in mdl.submeshes)
            {
                Transform bPar = (sm.boneIdx >= 0 && sm.boneIdx < boneObjs.Length && boneObjs[sm.boneIdx] != null) ? boneObjs[sm.boneIdx] : mountL.transform;
                var smGo = new GameObject($"ShoulderSub_{sm.matName}");
                smGo.transform.SetParent(bPar, false);
                var mf = smGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sm.mesh;
                var mr = smGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = AC4Colorizer.GetMaterial(sm.texPrefix, sm.alphaBlend, colors);
                inst.renderers.Add(mr);
            }

            foreach (var d in mdl.dummies)
            {
                Transform bPar = (d.parentBone >= 0 && d.parentBone < boneObjs.Length && boneObjs[d.parentBone] != null)
                    ? boneObjs[d.parentBone]
                    : (d.localPos.x >= 0f ? mountR.transform : mountL.transform);
                inst.dummies.Add(new AC4DummyWorld { refId = d.refId, subId = d.subId, boneTransform = bPar, localPos = d.localPos, localDir = d.localDir });
            }
            return inst;
        }

        private static AC4PartInstance SpawnMainBoosterPart(string meshId, AC4PartInstance coreInst, Transform coreBoneT, AC4ColorConfig colors, AC4AssemblyHandles h, Color boostCol)
        {
            var mdl = AC4BinaryLoader.LoadMesh(meshId);
            if (mdl == null) return null;

            Vector3 lPos = new Vector3(-0.75f, 0.95f, -1.35f);
            Vector3 lDir = new Vector3(0f, -0.7f, -0.7f).normalized;
            Vector3 rPos = new Vector3(0.75f, 0.95f, -1.35f);
            Vector3 rDir = new Vector3(0f, -0.7f, -0.7f).normalized;

            if (coreInst != null)
            {
                if (TryFindDummyLocal(coreInst, 8, out var dpL, out var ddL)) { lPos = dpL; if (ddL.sqrMagnitude > 0.01f) lDir = ddL.normalized; }
                if (TryFindDummyLocal(coreInst, 9, out var dpR, out var ddR)) { rPos = dpR; if (ddR.sqrMagnitude > 0.01f) rDir = ddR.normalized; }
            }

            var mountL = new GameObject($"Part_boosterL_{meshId}");
            mountL.transform.SetParent(coreBoneT, false);
            mountL.transform.localPosition = lPos;
            mountL.transform.localRotation = Quaternion.FromToRotation(Vector3.down, lDir);

            var mountR = new GameObject($"Part_boosterR_{meshId}");
            mountR.transform.SetParent(coreBoneT, false);
            mountR.transform.localPosition = rPos;
            mountR.transform.localRotation = Quaternion.FromToRotation(Vector3.down, rDir);

            var inst = new AC4PartInstance { slot = "booster", meshId = meshId, rootTransform = mountL.transform };
            var boneObjs = new Transform[mdl.bones.Count];

            for (int i = 0; i < mdl.bones.Count; i++)
            {
                var bd = mdl.bones[i];
                var bgo = new GameObject(bd.name);
                if (bd.parentIdx >= 0 && bd.parentIdx < i && boneObjs[bd.parentIdx] != null)
                {
                    bgo.transform.SetParent(boneObjs[bd.parentIdx], false);
                    bgo.transform.localPosition = bd.restPos;
                    bgo.transform.localRotation = bd.restRot;
                }
                else
                {
                    bool isRight = bd.name.StartsWith("r_", StringComparison.OrdinalIgnoreCase) || (bd.name != "l_boost" && bd.restPos.x > 0f);
                    bgo.transform.SetParent(isRight ? mountR.transform : mountL.transform, false);
                    bgo.transform.localPosition = Vector3.zero;
                    bgo.transform.localRotation = bd.restRot;
                }
                boneObjs[i] = bgo.transform;
                inst.boneMap[bd.name] = bgo.transform;
            }

            foreach (var sm in mdl.submeshes)
            {
                Transform bPar = (sm.boneIdx >= 0 && sm.boneIdx < boneObjs.Length && boneObjs[sm.boneIdx] != null) ? boneObjs[sm.boneIdx] : mountL.transform;
                var smGo = new GameObject($"BoosterSub_{sm.matName}");
                smGo.transform.SetParent(bPar, false);
                var mf = smGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sm.mesh;
                var mr = smGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = AC4Colorizer.GetMaterial(sm.texPrefix, sm.alphaBlend, colors);
                inst.renderers.Add(mr);
            }

            h.mainPlumes.Add(AC4VfxBank.CreateThrusterPlume(mountL.transform, new Vector3(0f, -0.22f, 0f), Vector3.down, boostCol, 0.85f));
            h.mainPlumes.Add(AC4VfxBank.CreateThrusterPlume(mountR.transform, new Vector3(0f, -0.22f, 0f), Vector3.down, boostCol, 0.85f));
            return inst;
        }

        private static void MountStabilizers(AC4AssemblyHandles h, AC4Loadout lo, Transform headT, Transform coreT, Transform lKataT, Transform rKataT, AC4PartInstance coreInst, AC4PartInstance amInst)
        {
            if (lo.stabilizers == null || lo.stabilizers.Count == 0) return;
            var kosiT = GetBone(h, "kosi", h.root.transform);
            h.parts.TryGetValue("head", out var headInst);
            h.parts.TryGetValue("legs", out var legsInst);

            void TryMount(string slotKey, string cat, Transform parent, Vector3 off, bool useL, bool useR, bool backVariant = false, bool mirror = false)
            {
                if (!lo.stabilizers.TryGetValue(slotKey, out int pid) || pid <= 0) return;
                var def = AC4Catalog.GetPart(cat, pid);
                if (def == null) return;
                string mid = backVariant ? (useR ? def.meshIdRB : def.meshIdLB) : (useR ? def.meshIdR : (useL ? def.meshIdL : def.meshId));
                var st = SpawnPartModel($"stab_{slotKey}", mid, parent, off, Quaternion.identity, lo.colors, true, mirror);
                if (st != null) h.parts[st.slot] = st;
            }

            Vector3 Sock(AC4PartInstance p, int refId, Vector3 fb) => (p != null && TryFindDummyLocal(p, refId, out var dp, out _)) ? dp : fb;
            Vector3 SockLat(AC4PartInstance p, int refId, bool left, Vector3 fb) => (p != null && TryFindDummyLateral(p, refId, left, out var dp)) ? dp : fb;

            TryMount("headTop", "sub_head_top", headT, Sock(headInst, 10, new Vector3(0f, 0.85f, 0f)), false, false);
            TryMount("headSideR", "sub_head_side", headT, SockLat(headInst, 21, false, new Vector3(0.32f, 0.50f, 0f)), false, true);
            TryMount("headSideL", "sub_head_side", headT, SockLat(headInst, 20, true, new Vector3(-0.32f, 0.50f, 0f)), true, false);
            TryMount("coreUpperR", "sub_core_upper", coreT, SockLat(coreInst, 11, false, new Vector3(0.95f, 1.9f, -1.2f)), false, true);
            TryMount("coreUpperL", "sub_core_upper", coreT, SockLat(coreInst, 10, true, new Vector3(-0.95f, 1.9f, -1.2f)), true, false);
            TryMount("coreLowerR", "sub_core_lower", coreT, SockLat(coreInst, 21, false, new Vector3(0.6f, 0.1f, -0.4f)), false, true);
            TryMount("coreLowerL", "sub_core_lower", coreT, SockLat(coreInst, 20, true, new Vector3(-0.6f, 0.1f, -0.4f)), true, false);
            TryMount("armsR", "sub_arms", rKataT, SockLat(amInst, 43, false, new Vector3(1.5f, 0f, -0.45f)), false, true);
            TryMount("armsL", "sub_arms", lKataT, SockLat(amInst, 42, true, new Vector3(-1.5f, 0f, -0.45f)), true, false);
            TryMount("legsBack", "sub_legs_back", kosiT, Sock(legsInst, 10, new Vector3(0f, -0.68f, -1.25f)), false, false);
            TryMount("legsUpperR", "sub_legs_upper", GetBone(h, "r_momo", kosiT), Vector3.zero, false, true);
            TryMount("legsUpperL", "sub_legs_upper", GetBone(h, "l_momo", kosiT), Vector3.zero, true, false);
            TryMount("legsMidR", "sub_legs_middle", GetBone(h, "r_sune", kosiT), Vector3.zero, false, true);
            TryMount("legsMidL", "sub_legs_middle", GetBone(h, "l_sune", kosiT), Vector3.zero, true, false);
        }

        private static bool TryFindDummyLateral(AC4PartInstance inst, int refId, bool xIsLeft, out Vector3 pos)
        {
            foreach (var d in inst.dummies)
            {
                if (d.refId == refId && (xIsLeft ? d.localPos.x < -0.05f : d.localPos.x > 0.05f))
                {
                    pos = d.localPos;
                    return true;
                }
            }
            pos = Vector3.zero;
            return false;
        }

        private static Transform GetBone(AC4AssemblyHandles h, string name, Transform fb)
        {
            return h.motionBones.TryGetValue(name, out var t) && t != null ? t : fb;
        }

        private static bool TryFindDummyLocal(AC4PartInstance inst, int refId, out Vector3 pos, out Vector3 dir)
        {
            foreach (var d in inst.dummies)
            {
                if (d.refId == refId)
                {
                    pos = d.localPos;
                    dir = d.localDir;
                    return true;
                }
            }
            pos = Vector3.zero;
            dir = Vector3.forward;
            return false;
        }

        private static bool TryFindDummyByPos(AC4PartInstance inst, bool xIsLeft, float minY, out Vector3 pos)
        {
            foreach (var d in inst.dummies)
            {
                if (d.localPos.y >= minY && (xIsLeft ? d.localPos.x < -0.4f : d.localPos.x > 0.4f))
                {
                    pos = d.localPos;
                    return true;
                }
            }
            pos = Vector3.zero;
            return false;
        }

        private static void ExtractMuzzles(AC4PartInstance inst, List<Transform> targetList, bool? isRightFilter)
        {
            foreach (var d in inst.dummies)
            {
                if (d.refId < 100 || d.refId > 120) continue; // 101..115 = weapon muzzles / missile tubes
                if (isRightFilter.HasValue && isRightFilter.Value && !d.boneTransform.name.StartsWith("r", StringComparison.OrdinalIgnoreCase)) continue;
                if (isRightFilter.HasValue && !isRightFilter.Value && !d.boneTransform.name.StartsWith("l", StringComparison.OrdinalIgnoreCase)) continue;
                var mGo = new GameObject($"Muzzle_{inst.meshId}_{d.refId}");
                mGo.transform.SetParent(d.boneTransform, false);
                mGo.transform.localPosition = d.localPos;
                mGo.transform.localRotation = d.localDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d.localDir) : Quaternion.identity;
                targetList.Add(mGo.transform);
            }
            if (targetList.Count == 0 && inst.rootTransform != null)
            {
                var fb = new GameObject($"MuzzleFB_{inst.meshId}");
                fb.transform.SetParent(inst.rootTransform, false);
                fb.transform.localPosition = new Vector3(0f, 0.25f, 3.2f);
                targetList.Add(fb.transform);
            }
        }

        private static void EnsureFallbackPlume(List<GameObject> list, Transform par, Vector3 lpos, Vector3 ldir, Color col, float scale)
        {
            if (list.Count == 0)
                list.Add(AC4VfxBank.CreateThrusterPlume(par, lpos, ldir, col, scale));
        }
    }
}
