import io
import os
import re
import sys
import json
import wave
import math
import zlib
import struct
import numpy as np
from PIL import Image

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ASSETS_DIR = os.path.join(REPO_ROOT, "Assets")
AC4FA_USR = r"C:\Users\1985k\Desktop\AC4FA\PS3_GAME\USRDIR"
AC4_USR = r"C:\Users\1985k\Desktop\AC4\PS3_GAME\USRDIR"

sys.path.insert(0, os.path.dirname(__file__))
import export_ac4_pack as eap

# All models needed across the 10 Arms Forts (hulls, turrets, cars, orbit pods, blades)
AF_MODELS = [
    # Giga Base (m070, m220)
    "e4070", "e4071", "e4072", "e4073", "e4074", "e4075", "e4076",
    # Great Wall (m360)
    "e4080", "e4081", "e4082", "e4083", "e4084", "e4085", "e4086",
    # Jet (m470, m480)
    "e4100", "e4102", "e4105",
    # Answerer (m490)
    "e4140", "e4141", "e4142", "e4145", "e4147", "e4148",
    # Cabracan (m080)
    "e4160", "e4161", "e4162", "e4163",
    # Land Crab (m280, m530) & Sol Dios Orbit (m400)
    "e4180", "e4181", "e4182", "e4183", "e4184", "e4185",
    # Eclipse (m290, m340, m520)
    "e4200",
    # Stigro (m090, m240)
    "e4220", "e4221", "e4223", "e4224", "e4225", "e4226", "e4227", "e4228", "e4229",
    # Spirit of Motherwill (m410)
    "e4240", "e4241", "e4242", "e4245", "e4246", "e4247", "e4248", "e4249", "e4250", "e4259",
]

# Shared texture fallback parents for subparts that lack their own _t.bnd
TEX_FALLBACK_PARENT = {
    "e4081": "e4080", "e4082": "e4080", "e4083": "e4080", "e4084": "e4080", "e4085": "e4080", "e4086": "e4080",
    "e4141": "e4140", "e4142": "e4140", "e4145": "e4140", "e4147": "e4140", "e4148": "e4140",
    "e4161": "e4160", "e4162": "e4160", "e4163": "e4160",
    "e4182": "e4180", "e4183": "e4180", "e4184": "e4180", "e4185": "e4180",
    "e4221": "e4220", "e4223": "e4220", "e4224": "e4220", "e4225": "e4220",
    "e4226": "e4220", "e4227": "e4220", "e4228": "e4220", "e4229": "e4220",
    "e4242": "e4240", "e4245": "e4240", "e4246": "e4240", "e4247": "e4240",
    "e4248": "e4240", "e4249": "e4240", "e4250": "e4240", "e4259": "e4240",
}

AF_ENGLISH_VOICES = {
    "af_spawn_sol_dios": [
        (400000, "Enemy behemoth Sol Dios sighted."),
        (400031, "Take down those Sol Dios, pronto!"),
        (1400092, "Multiple Fermi aerial fortresses confirmed. Be careful."),
    ],
    "af_sol_dios_open": [
        (400060, "Energy spike detected! Opening shields to use the Sol Dios cannon!"),
        (400062, "Take out the exposed cannon before it fires!"),
    ],
    "af_spawn_aerial": [
        (1405001, "Your objective is the Fermi aerial fortress."),
        (2400112, "Interior aerial fortresses?!"),
        (1100100, "Enemy signature confirmed... it's huge!"),
    ],
    "af_spawn_generic": [
        (1100101, "Mobile fortress--no, fortresses!"),
        (2100150, "That's your target... It's HUGE!"),
        (2400111, "It's...it's huge!"),
        (3500000, "Massive weapon closing rapidly."),
    ],
    "af_spawn_wandering": [
        (1300112, "This... This isn't right. Exercise extreme caution."),
        (2100501, "Its capabilities are unknown. Exercise extreme caution."),
        (1900501, "Enemy reinforcements confirmed--a large pack of mobile fortresses!"),
    ],
    "af_cannon_warning": [
        (1000010, "Cannon fire incoming."),
        (1000250, "Cannon fire from up ahead. Multiple shots!"),
        (1400041, "Watch out for the large-model laser cannon."),
        (1100102, "Look out for high-powered weaponry."),
        (510031, "The enemy's energy cannon is extremely powerful!"),
    ],
    "af_armor_immune": [
        (3500190, "That weapon's Primal Armor is extremely high-output."),
        (1500031, "Massive Kojima reaction detected in its subterranean core!"),
    ],
    "af_weakpoint": [
        (2100160, "The objective's core is in the chest."),
        (3000060, "Shock detected within Exavil's core facility!"),
        (3500180, "The massive weapon is slowing!"),
    ],
    "af_part_break": [
        (1000030, "All fortress fixed cannons silenced."),
        (1500060, "Core Primal Armor weakened."),
        (2100020, "Massive weapon destroyed."),
    ],
    "af_destroyed": [
        (3500120, "Massive weapon destroyed!"),
        (400080, "Sol Dios destroyed."),
        (400050, "All Sol Dios units defeated."),
        (1405010, "The Fermi aerial fortress has gone silent."),
    ],
}


def unpack_bnd3_ac4fa(path):
    if not os.path.exists(path):
        return []
    with open(path, "rb") as f:
        d = f.read()
    if d[:4] != b"BND3":
        return []
    fmt = d[0x0C]
    cnt = struct.unpack_from(">I", d, 0x10)[0]
    has_id = bool(fmt & 0x02)
    has_name = bool(fmt & 0x0C)
    has_comp = bool(fmt & 0x20)
    stride = 12 + (4 if has_id else 0) + (4 if has_name else 0) + (4 if has_comp else 0)
    out = []
    for i in range(cnt):
        ep = 0x20 + i * stride
        ef, sz, off = struct.unpack_from(">III", d, ep)
        cur = ep + 12
        eid = i
        if has_id:
            eid = struct.unpack_from(">I", d, cur)[0]
            cur += 4
        nm = f"ent_{i}"
        if has_name:
            noff = struct.unpack_from(">I", d, cur)[0]
            if 0 < noff < len(d):
                e2 = d.find(b"\x00", noff)
                if e2 > noff:
                    nm = d[noff:e2].decode("shift_jis", errors="replace")
        blob = d[off : off + sz]
        if len(blob) >= 2 and blob[:2] in (b"\x78\x9c", b"\x78\xda", b"\x78\x01"):
            try:
                blob = zlib.decompress(blob)
            except Exception:
                pass
        out.append((eid, nm, blob))
    return out


def read_cstr(buf, off):
    if off <= 0 or off >= len(buf):
        return ""
    e = buf.find(b"\x00", off)
    if e < 0:
        e = len(buf)
    return buf[off:e].decode("shift_jis", errors="replace")


def decode_flver0_tpf(tpf_bytes, bnd_name, out_prefix, exported_tex_set):
    if len(tpf_bytes) < 0x30 or tpf_bytes[:4] != b"TPF\x00":
        return []
    arr = eap.decode_tpf_rgba(tpf_bytes)
    if arr is None:
        return []
    noff = struct.unpack_from(">I", tpf_bytes, 0x28)[0]
    raw_nm = read_cstr(tpf_bytes, noff) if 0 < noff < len(tpf_bytes) else bnd_name
    base = os.path.basename(raw_nm or bnd_name).lower()
    for ext in (".tpf", ".tga", ".dds", ".png"):
        if base.endswith(ext):
            base = base[: -len(ext)]

    out_dir = os.path.join(ASSETS_DIR, "textures")
    if base.endswith("_n"):
        stem = base[:-2]
        out_name = f"{out_prefix}{stem}_n.png"
        if out_name not in exported_tex_set:
            Image.fromarray(arr[:, :, :3], "RGB").save(os.path.join(out_dir, out_name), optimize=False)
            exported_tex_set.add(out_name)
        return [out_name]
    elif base.endswith("_s"):
        return []
    else:
        out_name = f"{out_prefix}{base}_diff.png"
        if out_name not in exported_tex_set:
            Image.fromarray(arr, "RGBA").save(os.path.join(out_dir, out_name), optimize=False)
            exported_tex_set.add(out_name)
        return [out_name]


def convert_flver0_to_acmesh(en_id, flv_bytes, tex_prefix, avail_tex_keys, out_path):
    if len(flv_bytes) < 0x80 or not flv_bytes.startswith(b"FLVER\x00"):
        return None
    ver, doff, dsz, dcnt, mcnt, bcnt, meshcnt, vc = struct.unpack_from(">8I", flv_bytes, 8)
    bmin = struct.unpack_from(">3f", flv_bytes, 40)
    bmax = struct.unpack_from(">3f", flv_bytes, 52)
    bbox_size = (
        round(abs(bmax[0] - bmin[0]), 2),
        round(abs(bmax[1] - bmin[1]), 2),
        round(abs(bmax[2] - bmin[2]), 2),
    )

    # 1. Dummies (0x40 bytes each @ 0x80)
    dummies = []
    for di in range(dcnt):
        dp = 0x80 + di * 0x40
        px, py, pz = struct.unpack_from(">3f", flv_bytes, dp)
        b0, b1, b2, b3 = flv_bytes[dp + 12 : dp + 16]
        fx, fy, fz = struct.unpack_from(">3f", flv_bytes, dp + 16)
        ref_id = b1 if b1 != 0 else (b2 if b2 != 0 else b3)
        sub_id = b2 if b1 != 0 else b3
        par_b = struct.unpack_from(">h", flv_bytes, dp + 0x1E)[0]
        if par_b < -1 or par_b >= bcnt:
            par_b = -1
        fl = math.sqrt(fx * fx + fy * fy + fz * fz) or 1.0
        dummies.append((
            ref_id,
            sub_id,
            par_b,
            (-px, py, -pz),
            (-fx / fl, fy / fl, -fz / fl),
        ))

    # 2. Materials (0x20 bytes each @ 0x80 + dcnt * 0x40)
    pos_mat = 0x80 + dcnt * 0x40
    materials = []
    for mi in range(mcnt):
        mp = pos_mat + mi * 0x20
        m = struct.unpack_from(">8I", flv_bytes, mp)
        mname = read_cstr(flv_bytes, m[0]) or f"mat_{mi}"
        mtd = read_cstr(flv_bytes, m[1]).lower()
        tx_off = m[2]
        lay_off = m[3]
        # Find g_Diffuse texture string starting inside [tx_off .. lay_off]
        diff_stem = ""
        if 0 < tx_off < lay_off:
            seg = flv_bytes[tx_off:lay_off]
            # Strings separated by null bytes: texpath\0paramName\0...
            strs = [s.decode("shift_jis", errors="replace") for s in seg.split(b"\x00") if s]
            for idx_s, s_val in enumerate(strs):
                sl = s_val.lower()
                if ".tga" in sl or ".dds" in sl or ".bmp" in sl or ".png" in sl:
                    bn = os.path.basename(sl.replace("\\", "/")).rsplit(".", 1)[0]
                    if not bn.endswith("_n") and not bn.endswith("_s"):
                        if not diff_stem:
                            diff_stem = bn
        alpha_blend = 1 if ("alpha" in mtd or "translucent" in mtd or "add" in mtd) else 0
        # Resolve exact tex key prefix matching extracted PNG!
        chosen_tex = ""
        if diff_stem:
            cand = f"{tex_prefix}{diff_stem}"
            if f"{cand}_diff.png" in avail_tex_keys:
                chosen_tex = cand
            else:
                fb_p = TEX_FALLBACK_PARENT.get(en_id)
                if fb_p and f"af_{fb_p}_{diff_stem}_diff.png" in avail_tex_keys:
                    chosen_tex = f"af_{fb_p}_{diff_stem}"
                else:
                    chosen_tex = cand
        materials.append((mname, chosen_tex, alpha_blend))

    # 3. Bones (0x80 bytes each @ pos_mat + mcnt * 0x20)
    pos_b = pos_mat + mcnt * 0x20
    bones = []
    for bi in range(bcnt):
        bp = pos_b + bi * 0x80
        tx, ty, tz, noff, rx, ry, rz, par = struct.unpack_from(">3fI3fh", flv_bytes, bp)
        bnm = read_cstr(flv_bytes, noff) or f"bone_{bi}"
        if par < -1 or par >= bcnt:
            par = -1
        q = eap.ac4_euler_to_unity_quat(rx, ry, rz)
        bones.append((bnm, par, (-tx, ty, -tz), q))

    # 4. Meshes (0x64 bytes each @ pos_b + bcnt * 0x80)
    pos_m = pos_b + bcnt * 0x80
    submeshes = []
    for msi in range(meshcnt):
        mp = pos_m + msi * 0x64
        if mp + 0x64 > len(flv_bytes):
            break
        dyn = flv_bytes[mp]
        mat_i = flv_bytes[mp + 1]
        ic, vcnt = struct.unpack_from(">II", flv_bytes, mp + 4)
        def_b = struct.unpack_from(">h", flv_bytes, mp + 0x0C)[0]
        bmap = struct.unpack_from(">28h", flv_bytes, mp + 0x0E)
        ib_sz, ib_off, vb_sz, vb_off = struct.unpack_from(">4I", flv_bytes, mp + 0x48)
        if vcnt == 0 or ic < 3 or doff + vb_off + vb_sz > len(flv_bytes) or doff + ib_off + ib_sz > len(flv_bytes):
            continue

        vstr = vb_sz // vcnt
        if vstr < 24:
            continue
        vb = flv_bytes[doff + vb_off : doff + vb_off + vb_sz]
        ib = flv_bytes[doff + ib_off : doff + ib_off + ib_sz]

        mname, chosen_tex, ablend = materials[mat_i] if 0 <= mat_i < len(materials) else ("mat0", "", 0)

        # Decode vertex array fast using numpy structured dtype (big endian)
        uv_off = vstr - 4
        if vstr == 24:
            dt = np.dtype([
                ("x", ">f4"), ("y", ">f4"), ("z", ">f4"),
                ("bi", "u1"), ("nz", "i1"), ("ny", "i1"), ("nx", "i1"),
                ("col", "u4"),
                ("u", ">i2"), ("v", ">i2"),
            ])
        elif vstr == 28:
            dt = np.dtype([
                ("x", ">f4"), ("y", ">f4"), ("z", ">f4"),
                ("bi", "u1"), ("nz", "i1"), ("ny", "i1"), ("nx", "i1"),
                ("tan", "u4"), ("col", "u4"),
                ("u", ">i2"), ("v", ">i2"),
            ])
        else:
            pad_len = vstr - 20
            dt = np.dtype([
                ("x", ">f4"), ("y", ">f4"), ("z", ">f4"),
                ("bi", "u1"), ("nz", "i1"), ("ny", "i1"), ("nx", "i1"),
                ("pad", f"V{pad_len}"),
                ("u", ">i2"), ("v", ">i2"),
            ])

        va = np.frombuffer(vb, dtype=dt, count=vcnt)
        vx = (-va["x"]).astype(np.float32)
        vy = va["y"].astype(np.float32)
        vz = (-va["z"]).astype(np.float32)

        nx = (-va["nx"]).astype(np.float32)
        ny = va["ny"].astype(np.float32)
        nz = (-va["nz"]).astype(np.float32)
        nl = np.sqrt(nx * nx + ny * ny + nz * nz)
        nl = np.where(nl > 1e-4, nl, 1.0)
        nx /= nl
        ny /= nl
        nz /= nl

        vu = (va["u"].astype(np.float32) / 2048.0)
        vv = (1.0 - va["v"].astype(np.float32) / 2048.0)

        bi_raw = va["bi"]
        bmap_arr = np.array(bmap, dtype=np.int32)
        fallback_b = def_b if 0 <= def_b < bcnt else 0
        # Map 0..27 -> bone idx
        bi_safe = np.clip(bi_raw, 0, 27)
        mapped = bmap_arr[bi_safe]
        mapped = np.where((bi_raw < 28) & (mapped >= 0) & (mapped < bcnt), mapped, fallback_b)

        vbuf = np.column_stack([vx, vy, vz, nx, ny, nz, vu, vv]).astype("<f4")

        # Decode BE u16 strip indices to triangle list vectorized!
        idx_arr = np.frombuffer(ib, dtype=">u2", count=ib_sz // 2)
        # Split on 0xFFFF cleanly
        splits = np.where(idx_arr == 0xFFFF)[0]
        tri_i0, tri_i1, tri_i2 = [], [], []
        prev = 0
        for sp in np.append(splits, len(idx_arr)):
            seg = idx_arr[prev:sp]
            prev = sp + 1
            if len(seg) < 3:
                continue
            a = seg[:-2]
            b = seg[1:-1]
            c = seg[2:]
            parity = np.arange(len(a)) & 1
            i0 = a
            i1 = np.where(parity == 0, b, c)
            i2 = np.where(parity == 0, c, b)
            valid = (i0 != i1) & (i1 != i2) & (i0 != i2) & (i0 < vcnt) & (i1 < vcnt) & (i2 < vcnt)
            if not np.any(valid):
                continue
            tri_i0.append(i0[valid])
            tri_i1.append(i1[valid])
            tri_i2.append(i2[valid])

        if not tri_i0:
            continue
        ai0 = np.concatenate(tri_i0).astype(np.int32)
        ai1 = np.concatenate(tri_i1).astype(np.int32)
        ai2 = np.concatenate(tri_i2).astype(np.int32)

        # Verify triangle winding aligns with vertex normals (Unity CW)
        p0 = vbuf[ai0, :3]
        p1 = vbuf[ai1, :3]
        p2 = vbuf[ai2, :3]
        e1 = p1 - p0
        e2 = p2 - p0
        cr = np.cross(e1, e2)
        nav = vbuf[ai0, 3:6] + vbuf[ai1, 3:6] + vbuf[ai2, 3:6]
        dot = np.sum(cr * nav, axis=1)
        flip = dot < 0.0
        fi1 = np.where(flip, ai2, ai1)
        fi2 = np.where(flip, ai1, ai2)
        tris_all = np.column_stack([ai0, fi1, fi2])
        tri_bones = mapped[ai0]

        for b_owner in np.unique(tri_bones):
            mask = tri_bones == b_owner
            bt = tris_all[mask].reshape(-1)
            uniq_v, inv = np.unique(bt, return_inverse=True)
            c_vbuf = vbuf[uniq_v]
            c_tris = inv.astype("<i4")
            submeshes.append((int(b_owner), mname, chosen_tex, ablend, c_vbuf.tobytes(), len(c_vbuf), c_tris.tobytes(), len(c_tris)))

    def write_str(buf, s):
        b = s.encode("utf-8")
        buf.extend(struct.pack("<H", len(b)))
        buf.extend(b)

    out_buf = bytearray()
    out_buf.extend(b"AC4M")
    out_buf.extend(struct.pack("<II", 3, len(bones)))
    for bn, par, rp, rq in bones:
        write_str(out_buf, bn)
        out_buf.extend(struct.pack("<i7f", par, rp[0], rp[1], rp[2], rq[0], rq[1], rq[2], rq[3]))
    out_buf.extend(struct.pack("<I", len(submeshes)))
    for bn_owner, mname, tex_key, ablend, vbytes, vcount, tbytes, tcount in submeshes:
        out_buf.extend(struct.pack("<i", bn_owner))
        write_str(out_buf, mname)
        write_str(out_buf, tex_key)
        out_buf.extend(struct.pack("<BII", ablend, vcount, tcount))
        out_buf.extend(vbytes)
        out_buf.extend(tbytes)
    out_buf.extend(struct.pack("<I", len(dummies)))
    for ref_id, sub_id, pb, pos, d in dummies:
        out_buf.extend(struct.pack("<3i6f", ref_id, sub_id, pb, pos[0], pos[1], pos[2], d[0], d[1], d[2]))

    with open(out_path, "wb") as f:
        f.write(out_buf)

    total_tris = sum(s[7] // 3 for s in submeshes)
    return {
        "bones": [b[0] for b in bones],
        "bbox": bbox_size,
        "bmin": [round(x, 2) for x in bmin],
        "bmax": [round(x, 2) for x in bmax],
        "dummies": [(d[0], d[1], d[2], [round(v, 2) for v in d[3]], [round(v, 2) for v in d[4]]) for d in dummies],
        "submeshCount": len(submeshes),
        "tris": total_tris,
    }


def extract_af_models_textures_anims():
    meshes_dir = os.path.join(ASSETS_DIR, "meshes")
    tex_dir = os.path.join(ASSETS_DIR, "textures")
    os.makedirs(meshes_dir, exist_ok=True)
    os.makedirs(tex_dir, exist_ok=True)

    avail_tex_keys = set(os.listdir(tex_dir))

    if "--anims-only" not in sys.argv and "--meshes-only" not in sys.argv:
        # Pass 1: Extract all textures for AF_MODELS first so parent fallbacks resolve
        for en in AF_MODELS:
            tp = os.path.join(AC4FA_USR, "model", "ene", en, f"{en}_t.bnd")
            if not os.path.exists(tp):
                continue
            for _, nm, blob in unpack_bnd3_ac4fa(tp):
                if blob[:4] == b"TPF\x00":
                    decode_flver0_tpf(blob, nm, f"af_{en}_", avail_tex_keys)

    # Pass 2: Extract FLVER0 meshes & animations!
    model_meta = {}
    af_anim_bank = {}  # (mesh_key, clip_id) -> clip_dict

    for en in AF_MODELS:
        if "--anims-only" not in sys.argv:
            mp = os.path.join(AC4FA_USR, "model", "ene", en, f"{en}_m.bnd")
            if not os.path.exists(mp):
                print(f"MISSING model bnd: {en}")
                continue
            ents = unpack_bnd3_ac4fa(mp)
            flv_bytes = None
            for _, nm, blob in ents:
                if nm.lower() == f"{en}.flv":
                    flv_bytes = blob
                    break
            if flv_bytes is None:
                for _, nm, blob in ents:
                    if nm.lower().endswith(".flv") and "_b" not in nm.lower() and "_l" not in nm.lower():
                        flv_bytes = blob
                        break
            if flv_bytes is None:
                print(f"NO FLV found inside {en}_m.bnd")
                continue

            out_mesh = os.path.join(meshes_dir, f"af_{en}.acmesh")
            meta = convert_flver0_to_acmesh(en, flv_bytes, f"af_{en}_", avail_tex_keys, out_mesh)
            if meta:
                model_meta[en] = meta
                print(f"  Exported af_{en}.acmesh: bbox={meta['bbox']}, subs={meta['submeshCount']}, tris={meta['tris']}, dummies={len(meta['dummies'])}")

            # Parse _ap.xml destructible groups if present
            ap_p = os.path.join(AC4FA_USR, "model", "ene", en, f"{en}_ap.xml")
            ap_groups = []
            if os.path.exists(ap_p):
                with open(ap_p, "rb") as f:
                    txt = f.read().decode("shift_jis", errors="replace")
                for g in re.findall(r"<APGroup>(.*?)</APGroup>", txt, re.S):
                    gid_m = re.search(r"<GroupID>(.*?)</GroupID>", g)
                    rate_m = re.search(r"<APRate>(.*?)</APRate>", g)
                    objs = re.findall(r"<ObjName(?:WithChild)?>(.*?)</ObjName", g)
                    ap_groups.append({
                        "groupId": int(gid_m.group(1)) if gid_m and gid_m.group(1).strip().isdigit() else 0,
                        "apRate": float(rate_m.group(1)) if rate_m else 1.0,
                        "objs": objs,
                    })
            model_meta.setdefault(en, {})["apGroups"] = ap_groups

        # Extract animations from _a.bnd (up to 6 meaningful clips per model, capped <=96 frames)
        if "--meshes-only" in sys.argv:
            continue
        ap = os.path.join(AC4FA_USR, "model", "ene", en, f"{en}_a.bnd")
        if os.path.exists(ap):
            a_ents = unpack_bnd3_ac4fa(ap)
            cidx = 0
            for _, anm, ablob in a_ents:
                if anm.lower().endswith(".ani") and ablob[:4] == b"\x20\x05\x10\x14":
                    clip = eap.decode_ani_clip(ablob)
                    if clip and clip["bones"]:
                        m_num = re.search(r"(\d+)\.ani$", anm.lower())
                        cid = int(m_num.group(1)) if m_num else cidx
                        af_anim_bank[(f"af_{en}", cid)] = clip
                        cidx += 1
                        if cidx >= 6:
                            break

    # Pack af_anims.bin using exact AC4BinaryLoader.LoadAnimBank binary schema ("AC4F", ver=1)
    if "--meshes-only" not in sys.argv:
        anim_out = os.path.join(ASSETS_DIR, "af_anims.bin")
        abuf = bytearray()
        abuf.extend(b"AC4F")
        abuf.extend(struct.pack("<ii", 1, len(af_anim_bank)))
        for (mkey, cid), clip in sorted(af_anim_bank.items()):
            key_str = f"{mkey}:{cid}"
            kb = key_str.encode("utf-8")
            abuf.extend(struct.pack("<H", len(kb)))
            abuf.extend(kb)
            all_bones = clip["bones"]
            max_sc = max((len(b[5]) for b in all_bones if b[4]), default=1)
            stride = max(1, (max_sc + 95) // 96)
            new_fps = float(clip["fps"]) / stride
            new_fc = max(1, (clip["frameCount"] + stride - 1) // stride)
            abuf.extend(struct.pack("<iifi", cid, new_fc, new_fps, len(all_bones)))
            for bn, par, rpos, rrot, has_keys, samples in all_bones:
                bb = bn.encode("utf-8")
                abuf.extend(struct.pack("<H", len(bb)))
                abuf.extend(bb)
                sub = samples[::stride] if len(samples) > 1 else samples
                if len(samples) > 1 and sub[-1] != samples[-1]:
                    sub.append(samples[-1])
                abuf.extend(struct.pack("<i3f4fBi", par, rpos[0], rpos[1], rpos[2], rrot[0], rrot[1], rrot[2], rrot[3], 1 if has_keys else 0, len(sub)))
                for (px, py, pz), (qx, qy, qz, qw) in sub:
                    abuf.extend(struct.pack("<7f", px, py, pz, qx, qy, qz, qw))
        with open(anim_out, "wb") as f:
            f.write(abuf)
        print(f"Exported {len(af_anim_bank)} AF anim clips to {anim_out} ({len(abuf)//1024} KB)")

    if "--anims-only" not in sys.argv:
        # Write detailed structural metadata + AP parts catalog for all 10 Arms Forts
        with open(os.path.join(ASSETS_DIR, "af_catalog.json"), "w", encoding="utf-8") as f:
            json.dump(model_meta, f, indent=2)
        print(f"Exported af_catalog.json ({len(model_meta)} AF model entries)")


def merge_af_voices():
    vdir = os.path.join(ASSETS_DIR, "voices")
    os.makedirs(vdir, exist_ok=True)
    vmap_path = os.path.join(ASSETS_DIR, "voice_map.json")
    if os.path.exists(vmap_path):
        with open(vmap_path, "r", encoding="utf-8") as f:
            vmap = json.load(f)
    else:
        vmap = {"categories": {}}

    msb = open(os.path.join(AC4_USR, "sound", "voice_us.msb"), "rb").read()
    mwb = open(os.path.join(AC4_USR, "sound", "voice_us.mwb"), "rb").read()
    cnt_mwb = struct.unpack_from(">I", mwb, 0x10)[0]
    _, msz, moff = struct.unpack_from(">3I", mwb, 0x20)
    mowv = mwb[moff : moff + msz]
    wcnt = struct.unpack_from(">I", mowv, 8)[0]

    cnt_a, cnt_b = struct.unpack_from(">2I", msb, 0x08)
    off1, off2 = struct.unpack_from(">2I", msb, 0x30)
    recs = [struct.unpack_from(">I", msb, off1 + ri * 0x14 + 0x10)[0] for ri in range(cnt_a)]

    cue_to_ti = {}
    for ci in range(cnt_b):
        if off2 + ci * 0x1C + 0x1C > len(msb):
            break
        u = struct.unpack_from(">7I", msb, off2 + ci * 0x1C)
        nm = msb[u[0] : msb.find(b"\x00", u[0])].decode("ascii", errors="ignore").strip()
        ridx = struct.unpack_from(">H", msb, u[6])[0]
        if ridx < len(recs) and recs[ridx] + 0x2E <= len(msb):
            midx = struct.unpack_from(">H", msb, recs[ridx] + 0x2C)[0]
            if nm.isdigit() and 0 <= midx < wcnt:
                cue_to_ti[int(nm)] = midx + 1

    import extract_voices_and_grunts as evg
    added = 0
    for cat, items in AF_ENGLISH_VOICES.items():
        lst = []
        for cue_id, text in items:
            ti = cue_to_ti.get(cue_id)
            if not ti or ti >= cnt_mwb:
                continue
            fl, sz, off = struct.unpack_from(">3I", mwb, 0x20 + ti * 12)
            chunk = mwb[off : off + sz]
            if chunk[:4] != b"RIFF":
                continue
            fname = f"v_{cue_id}.wav"
            dur = evg.convert_riff_to_mono_22k(chunk, os.path.join(vdir, fname))
            lst.append({"cue": cue_id, "file": fname, "text": text, "dur": round(dur, 2)})
            added += 1
        vmap["categories"][cat] = lst

    with open(vmap_path, "w", encoding="utf-8") as f:
        json.dump(vmap, f, indent=2)
    print(f"Merged {added} authentic in-game AF voice cues across {len(AF_ENGLISH_VOICES)} categories into voice_map.json (total categories={len(vmap['categories'])})")


if __name__ == "__main__":
    extract_af_models_textures_anims()
    if "--anims-only" not in sys.argv and "--meshes-only" not in sys.argv:
        merge_af_voices()
