import os
import sys
import json
import glob
import math
import zlib
import wave
import struct
import time
import numpy as np
from PIL import Image

USRDIR = r"C:\Users\1985k\Desktop\PS3_GAME\USRDIR"
OUT_ASSETS = r"C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option\BepInEx\plugins\ArmoredCore4NO\Assets"

# ==============================================================================
# 1. CONTAINER UNPACKERS (BND3 + Inner 0x50-stride Pack + FMG + PARAM + DEF)
# ==============================================================================

def unpack_bnd3(fp):
    with open(fp, "rb") as f:
        data = f.read()
    if data[:4] != b"BND3":
        return [(0, os.path.basename(fp), data)]
    fmt = data[0x0C]
    cnt = struct.unpack_from(">I", data, 0x10)[0]
    stride = {0xE4: 24, 0xE0: 20, 0x74: 20, 0x70: 20, 0x00: 12}.get(fmt, 20)
    entries = []
    for i in range(cnt):
        vals = struct.unpack_from(f">{stride // 4}I", data, 0x20 + i * stride)
        fl, csz, doff = vals[0], vals[1], vals[2]
        eid = vals[3] if stride >= 16 else i
        noff = vals[4] if stride >= 20 else 0
        blob = data[doff : doff + csz]
        if (fl & 0x80000000) or (fmt == 0xE4 and len(blob) >= 2 and blob[0] == 0x78):
            try:
                blob = zlib.decompress(blob)
            except Exception:
                pass
        name = ""
        if noff and noff < len(data):
            end = data.find(b"\x00", noff)
            name = data[noff : end if end != -1 else noff + 64].decode("shift_jis", errors="replace")
        entries.append((eid, name, blob))
    return entries


def parse_inner_pack(data):
    if len(data) < 0x10:
        return {}
    cnt, u1, u2 = struct.unpack_from(">3I", data, 0)
    if u1 != 0x10 or u2 != 0x10:
        return {"raw": data}
    start = 0x50 if len(data) >= 0x50 and data[0x10:0x50] == b"\x00" * 0x40 else 0x10
    res = {}
    for i in range(cnt):
        off = start + i * 0x50
        if off + 0x50 > len(data):
            break
        nm = data[off : off + 0x40].split(b"\x00")[0].decode("shift_jis", errors="replace")
        _, sec_off, _, exact_sz = struct.unpack_from(">4I", data, off + 0x40)
        s0 = sec_off * 16
        res[nm] = data[s0 : s0 + exact_sz]
    return res


def unpack_part_archive(fp):
    ents = unpack_bnd3(fp)
    if not ents:
        return {}
    return parse_inner_pack(ents[0][2])


def parse_fmg(fp):
    with open(fp, "rb") as f:
        data = f.read()
    rcnt = struct.unpack_from(">I", data, 0x0C)[0]
    otbl = struct.unpack_from(">I", data, 0x14)[0]
    out = {}
    for ri in range(rcnt):
        oi, sid, eid = struct.unpack_from(">3I", data, 0x1C + ri * 12)
        for k in range(eid - sid + 1):
            soff = struct.unpack_from(">I", data, otbl + (oi + k) * 4)[0]
            if soff and soff < len(data):
                end = soff
                while end + 1 < len(data) and data[end : end + 2] != b"\x00\x00":
                    end += 2
                txt = data[soff:end].decode("utf-16-be", errors="replace")
                out[sid + k] = txt.replace("<BR>", "\n").strip()
    return out


def parse_param_bin(fp):
    with open(fp, "rb") as f:
        b = f.read()
    str_off, u04, u06, pver, rcnt = struct.unpack_from(">IHHHH", b, 0)
    headers = []
    for ri in range(rcnt):
        rid, doff, noff = struct.unpack_from(">3I", b, 0x30 + ri * 12)
        nm = b[noff : b.find(b"\x00", noff)].decode("shift_jis", errors="replace") if noff < len(b) else ""
        headers.append((rid, nm, doff))
    sorted_offs = sorted(set([h[2] for h in headers] + [str_off, len(b)]))
    next_off_map = {}
    for i in range(len(sorted_offs) - 1):
        next_off_map[sorted_offs[i]] = sorted_offs[i + 1]
    rows = []
    for rid, nm, doff in headers:
        end_o = next_off_map.get(doff, str_off)
        rows.append((rid, nm, b[doff : max(doff, end_o)]))
    return rows


# ==============================================================================
# 2. VECTORIZED DXT1 / DXT5 DECODER & COLORING ZONE GENERATOR
# ==============================================================================

def _rgb565_to_rgb888(c):
    r = ((c >> 11) & 31) * 255 // 31
    g = ((c >> 5) & 63) * 255 // 63
    b = (c & 31) * 255 // 31
    return np.stack([r, g, b], axis=-1).astype(np.int32)


def decode_tpf_rgba(tpf_bytes):
    if len(tpf_bytes) < 0x30:
        return None
    foff, fsz, fmt, _, _, _, wh = struct.unpack_from(">IIBBBBI", tpf_bytes, 0x10)
    w, h = (wh >> 16) & 0xFFFF, wh & 0xFFFF
    if w == 0 or h == 0:
        return None
    pix = tpf_bytes[foff : foff + fsz]
    bx, by = max(1, w // 4), max(1, h // 4)
    nb = bx * by

    if fmt == 0:  # DXT1
        need = nb * 8
        if len(pix) < need:
            pix = pix + b"\x00" * (need - len(pix))
        arr = np.frombuffer(pix[:need], dtype=np.uint8).reshape(nb, 8)
        c0 = arr[:, 0].astype(np.uint16) | (arr[:, 1].astype(np.uint16) << 8)
        c1 = arr[:, 2].astype(np.uint16) | (arr[:, 3].astype(np.uint16) << 8)
        bits = (
            arr[:, 4].astype(np.uint32)
            | (arr[:, 5].astype(np.uint32) << 8)
            | (arr[:, 6].astype(np.uint32) << 16)
            | (arr[:, 7].astype(np.uint32) << 24)
        )
        rgb0 = _rgb565_to_rgb888(c0)
        rgb1 = _rgb565_to_rgb888(c1)
        gt = (c0 > c1)[:, None]
        rgb2 = np.where(gt, (2 * rgb0 + rgb1) // 3, (rgb0 + rgb1) // 2)
        rgb3 = np.where(gt, (rgb0 + 2 * rgb1) // 3, 0)
        pal = np.zeros((nb, 4, 4), dtype=np.uint8)
        pal[:, 0, :3] = rgb0; pal[:, 0, 3] = 255
        pal[:, 1, :3] = rgb1; pal[:, 1, 3] = 255
        pal[:, 2, :3] = rgb2; pal[:, 2, 3] = 255
        pal[:, 3, :3] = rgb3; pal[:, 3, 3] = np.where(gt[:, 0], 255, 0)
        idx = ((bits[:, None] >> (2 * np.arange(16)[None, :])) & 3).astype(np.int32)
        blocks = np.take_along_axis(pal, idx[:, :, None].repeat(4, axis=2), axis=1)  # (nb, 16, 4)
        img = blocks.reshape(by, bx, 4, 4, 4).transpose(0, 2, 1, 3, 4).reshape(by * 4, bx * 4, 4)
        return img[:h, :w]

    elif fmt == 5:  # DXT5
        need = nb * 16
        if len(pix) < need:
            pix = pix + b"\x00" * (need - len(pix))
        arr = np.frombuffer(pix[:need], dtype=np.uint8).reshape(nb, 16)
        a0 = arr[:, 0].astype(np.int32)
        a1 = arr[:, 1].astype(np.int32)
        abits = np.zeros(nb, dtype=np.uint64)
        for k in range(6):
            abits |= arr[:, 2 + k].astype(np.uint64) << (8 * k)
        agt = a0 > a1
        apal = np.zeros((nb, 8), dtype=np.uint8)
        apal[:, 0] = a0
        apal[:, 1] = a1
        for i in range(6):
            v6 = ((6 - i) * a0 + (1 + i) * a1) // 7
            v4 = ((4 - i) * a0 + (1 + i) * a1) // 5 if i < 4 else (0 if i == 4 else 255)
            apal[:, 2 + i] = np.where(agt, v6, v4).astype(np.uint8)
        aidx = ((abits[:, None] >> (3 * np.arange(16, dtype=np.uint64)[None, :])) & 7).astype(np.int32)
        alphas = np.take_along_axis(apal, aidx, axis=1)

        c0 = arr[:, 8].astype(np.uint16) | (arr[:, 9].astype(np.uint16) << 8)
        c1 = arr[:, 10].astype(np.uint16) | (arr[:, 11].astype(np.uint16) << 8)
        bits = (
            arr[:, 12].astype(np.uint32)
            | (arr[:, 13].astype(np.uint32) << 8)
            | (arr[:, 14].astype(np.uint32) << 16)
            | (arr[:, 15].astype(np.uint32) << 24)
        )
        rgb0 = _rgb565_to_rgb888(c0)
        rgb1 = _rgb565_to_rgb888(c1)
        rgb2 = (2 * rgb0 + rgb1) // 3
        rgb3 = (rgb0 + 2 * rgb1) // 3
        cpal = np.stack([rgb0, rgb1, rgb2, rgb3], axis=1).astype(np.uint8)
        cidx = ((bits[:, None] >> (2 * np.arange(16)[None, :])) & 3).astype(np.int32)
        rgbs = np.take_along_axis(cpal, cidx[:, :, None].repeat(3, axis=2), axis=1)
        blocks = np.concatenate([rgbs, alphas[:, :, None]], axis=-1)
        img = blocks.reshape(by, bx, 4, 4, 4).transpose(0, 2, 1, 3, 4).reshape(by * 4, bx * 4, 4)
        return img[:h, :w]

    return None


def build_part_textures(tex_prefix, base_arr, col_arr, norm_arr, out_tex_dir):
    """
    Produces crisp Unity-ready textures:
    - <prefix>_diff.png : Bright high-res AO/weathering grayscale albedo (neutral gray-white for tinting)
    - <prefix>_mask.png : RGBA zone mask (R=Base, G=Aid, B=Support/Opt via 1.0/0.5, A=EyeGlow)
    - <prefix>_n.png    : Tangent normal map (when available)
    """
    diff_path = os.path.join(out_tex_dir, f"{tex_prefix}_diff.png")
    mask_path = os.path.join(out_tex_dir, f"{tex_prefix}_mask.png")
    norm_path = os.path.join(out_tex_dir, f"{tex_prefix}_n.png")

    if base_arr is not None:
        bh, bw = base_arr.shape[:2]
        base_f = base_arr[:, :, :3].astype(np.float32) / 255.0
        base_a = base_arr[:, :, 3].astype(np.float32) / 255.0

        if col_arr is not None:
            ch, cw = col_arr.shape[:2]
            if (ch, cw) != (bh, bw):
                # Upscale base AO to match crisp high-res _c wear map (capped at 1024 for fast load/VRAM)
                tw = min(1024, max(bw, cw))
                th = min(1024, max(bh, ch))
                base_pil = Image.fromarray(base_arr, "RGBA").resize((tw, th), Image.BILINEAR)
                col_pil = Image.fromarray(col_arr, "RGBA").resize((tw, th), Image.NEAREST if (cw != tw or ch != th) else Image.NEAREST)
                b_rs = np.array(base_pil, dtype=np.float32) / 255.0
                c_rs = np.array(col_pil, dtype=np.float32) / 255.0
            else:
                tw, th = bw, bh
                b_rs = np.concatenate([base_f, base_a[:, :, None]], axis=-1)
                c_rs = col_arr.astype(np.float32) / 255.0

            # Diffuse brightness combines normalized base AO + _c alpha weathering scratches
            # Normalize base luminance up toward ~0.88 average so MainColor paints cleanly without darkening
            b_lum = (0.299 * b_rs[:, :, 0] + 0.587 * b_rs[:, :, 1] + 0.114 * b_rs[:, :, 2])
            wear = 0.62 + 0.38 * c_rs[:, :, 3]
            ao = np.clip(b_lum * 1.38 * wear, 0.08, 1.0)
            diff_rgb = np.stack([ao, ao, ao], axis=-1)
            # Notice subtle panel color variation from original RGB preserved slightly
            tint_var = np.clip(b_rs[:, :, :3] / np.maximum(b_lum[:, :, None], 0.12), 0.85, 1.15)
            diff_rgb = np.clip(diff_rgb * tint_var * 255.0, 0, 255).astype(np.uint8)
            Image.fromarray(diff_rgb, "RGB").save(diff_path, optimize=False)

            # Zone quantization from _c RGB luminance (steps: ~191 Base, ~158 Aid, ~128 Support, ~95 Opt, <=75 Joint, <25 Eye/Black)
            z = c_rs[:, :, 0] * 255.0
            mask = np.zeros((th, tw, 4), dtype=np.uint8)
            eye = (z < 24.0) & (b_rs[:, :, 3] > 0.45)
            is_base = z >= 174.0
            is_aid = (z >= 142.0) & (z < 174.0)
            is_sup = (z >= 110.0) & (z < 142.0)
            is_opt = (z >= 78.0) & (z < 110.0)
            # Joint/Frame: z < 78 & not eye -> all R,G,B stay low/zero so C# paints with Joint/Dark tint
            mask[is_base, 0] = 255
            mask[is_aid, 1] = 255
            mask[is_sup, 2] = 255
            # Optional uses R+G channel marker
            mask[is_opt, 0] = 255
            mask[is_opt, 1] = 255
            mask[eye, 3] = np.clip(b_rs[eye, 3] * 255.0, 120, 255).astype(np.uint8)
            Image.fromarray(mask, "RGBA").save(mask_path, optimize=False)
        else:
            # No _c colormap (or SFX/special tex): keep authentic RGB+A
            Image.fromarray(base_arr, "RGBA").save(diff_path, optimize=False)

    if norm_arr is not None:
        # AC4 PS3 normal map has R=X, G=Y, B=Z; invert G for DirectX->OpenGL tangent compatibility or leave clean RGB
        # Note: in out_verify_rig earlier, green was already DX vs GL subtle detail; save crisp RGB PNG
        Image.fromarray(norm_arr[:, :, :3], "RGB").save(norm_path, optimize=False)


# ==============================================================================
# 3. AC4 ROTATION/COORDINATE HELPERS & MDL4 EXPORTER (.acmesh v2)
# ==============================================================================

def _rx(a): c, s = math.cos(a), math.sin(a); return np.array([[1,0,0],[0,c,-s],[0,s,c]], dtype=np.float64)
def _ry(a): c, s = math.cos(a), math.sin(a); return np.array([[c,0,s],[0,1,0],[-s,0,c]], dtype=np.float64)
def _rz(a): c, s = math.cos(a), math.sin(a); return np.array([[c,-s,0],[s,c,0],[0,0,1]], dtype=np.float64)
_S_AC2U = np.diag([-1.0, 1.0, -1.0])


def ac4_euler_to_unity_quat(rx, ry, rz):
    # Verified on idle legs floor-flatness: Intrinsic Z->X->Y (M_Y @ M_X @ M_Z), conjugated by S = diag(-1,1,-1)
    R_ac = _ry(ry) @ _rx(rx) @ _rz(rz)
    M = _S_AC2U @ R_ac @ _S_AC2U
    tr = M[0, 0] + M[1, 1] + M[2, 2]
    if tr > 0.0:
        s = math.sqrt(tr + 1.0) * 2.0
        qw = 0.25 * s
        qx = (M[2, 1] - M[1, 2]) / s
        qy = (M[0, 2] - M[2, 0]) / s
        qz = (M[1, 0] - M[0, 1]) / s
    elif M[0, 0] > M[1, 1] and M[0, 0] > M[2, 2]:
        s = math.sqrt(1.0 + M[0, 0] - M[1, 1] - M[2, 2]) * 2.0
        qw = (M[2, 1] - M[1, 2]) / s
        qx = 0.25 * s
        qy = (M[0, 1] + M[1, 0]) / s
        qz = (M[0, 2] + M[2, 0]) / s
    elif M[1, 1] > M[2, 2]:
        s = math.sqrt(1.0 + M[1, 1] - M[0, 0] - M[2, 2]) * 2.0
        qw = (M[0, 2] - M[2, 0]) / s
        qx = (M[0, 1] + M[1, 0]) / s
        qy = 0.25 * s
        qz = (M[1, 2] + M[2, 1]) / s
    else:
        s = math.sqrt(1.0 + M[2, 2] - M[0, 0] - M[1, 1]) * 2.0
        qw = (M[1, 0] - M[0, 1]) / s
        qx = (M[0, 2] + M[2, 0]) / s
        qy = (M[1, 2] + M[2, 1]) / s
        qz = 0.25 * s
    l = math.sqrt(qx*qx + qy*qy + qz*qz + qw*qw)
    if l < 1e-8:
        return (0.0, 0.0, 0.0, 1.0)
    return (qx / l, qy / l, qz / l, qw / l)


def decode_ani_bone_parents(ani_bytes):
    if not ani_bytes or len(ani_bytes) < 0x78:
        return {}
    ver, _, nf, btoff, nb = struct.unpack_from(">5I", ani_bytes, 0)
    if ver != 0x20051014 or nb <= 0 or btoff + nb * 0xF4 > len(ani_bytes):
        return {}
    ani_bones = []
    for bi in range(nb):
        bo = btoff + bi * 0xF4
        no, _, _, _, par = struct.unpack_from(">IIHHh", ani_bytes, bo)
        bn = ani_bytes[no : ani_bytes.find(b"\x00", no)].decode("shift_jis", errors="replace").strip().lower()
        ani_bones.append((bn, par))
    parent_map = {}
    for bn, par in ani_bones:
        if 0 <= par < len(ani_bones):
            parent_map[bn] = ani_bones[par][0]
        else:
            parent_map[bn] = "-1"
    return parent_map


def export_mdl4_acmesh(mdl_bytes, out_path, tex_lookup_prefix="", ani_bytes=None):
    """
    Binary Format AC4M (v2):
      magic(4s='AC4M'), ver(i32=2),
      boneCount(i32):
        per bone: name(str), parentIdx(i32), restPos(3f)
      submeshCount(i32):
        per submesh: boneIdx(i32), matName(str), texPrefix(str), alphaBlend(u8),
                     vertCount(i32), triIndexCount(i32),
                     verts: [px,py,pz, nx,ny,nz, u,v] (8 floats per vert),
                     tris: [i0,i1,i2] (i32 per index)
      dummyCount(i32):
        per dummy: refId(i32), subId(i32), parentBone(i32), pos(3f), dir(3f)
    """
    if len(mdl_bytes) < 0x80 or mdl_bytes[:4] != b"MDL4":
        return False
    ver, doff, dsz, dc, mc, bc, mshc, fsc = struct.unpack_from(">8I", mdl_bytes, 4)

    dummies = []
    off = 0x80
    for di in range(dc):
        p = struct.unpack_from(">3f", mdl_bytes, off)
        d = struct.unpack_from(">3f", mdl_bytes, off + 12)
        b0, b1, b2, b3, pb = struct.unpack_from(">BBBB4xh", mdl_bytes, off + 24)
        ref_id = b1 if b1 != 0 else b2
        sub_id = b2 if b1 != 0 else b3
        dl = math.sqrt(d[0]*d[0] + d[1]*d[1] + d[2]*d[2]) or 1.0
        dummies.append((
            ref_id, sub_id, pb,
            (-p[0], p[1], -p[2]),
            (-d[0] / dl, d[1] / dl, -d[2] / dl),
        ))
        off += 0x30

    materials = []
    for mi in range(mc):
        mname = mdl_bytes[off : off + 0x1F].split(b"\x00")[0].decode("ascii", errors="replace")
        pcnt = mdl_bytes[off + 0x3F]
        diff_tex = ""
        alpha_blend = 0
        poff = off + 0x40
        for pi in range(pcnt):
            pt = mdl_bytes[poff]
            pn = mdl_bytes[poff + 1 : poff + 0x20].split(b"\x00")[0].decode("ascii", errors="replace")
            if pt == 5 and pn == "g_DiffuseTexture":
                diff_tex = mdl_bytes[poff + 0x20 : poff + 0x40].split(b"\x00")[0].decode("ascii", errors="replace")
            elif pn == "g_MatAlphaBlend":
                alpha_blend = struct.unpack_from(">i", mdl_bytes, poff + 0x20)[0]
            poff += 0x40
        materials.append((mname, diff_tex, 1 if alpha_blend else 0))
        off += 0x840

    bones = []
    for bi in range(bc):
        bn = mdl_bytes[off : off + 0x20].split(b"\x00")[0].decode("shift_jis", errors="replace")
        pos = struct.unpack_from(">3f", mdl_bytes, off + 0x20)
        par, ch, ns, ps = struct.unpack_from(">4h", mdl_bytes, off + 0x68)
        # Note: in MDL4 static parts (cr0010, lg0010, am0010, hd0010), par from +0x68 is sometimes 0 instead of hierarchy!
        # Let's infer standard parent hierarchy if par==0 and bi>0 for bones whose MDL4 hierarchy wasn't baked in +0x68!
        bones.append([bn, par, (-pos[0], pos[1], -pos[2])])
        off += 0x90

    # Fix bone parent hierarchy if MDL4 +0x68 had zeros (common in part MDL4s!)
    if bc > 1 and all(b[1] == 0 for b in bones):
        bones[0][1] = -1
        bidx_by_nm = {b[0].lower(): i for i, b in enumerate(bones)}
        ani_pmap = decode_ani_bone_parents(ani_bytes) if ani_bytes else {}
        standard_parents = {
            "l_momo": "kosi", "l_sune": "l_momo", "l_tuma": "l_sune", "l_kakato": "l_sune", "l_soukou": "l_sune",
            "l_2momo": "l_momo", "l_momo2": "kosi", "l_sune2": "l_momo2", "l_tuma2": "l_sune2",
            "r_momo": "kosi", "r_sune": "r_momo", "r_tuma": "r_sune", "r_kakato": "r_sune", "r_soukou": "r_sune",
            "r_2momo": "r_momo", "r_momo2": "kosi", "r_sune2": "r_momo2", "r_tuma2": "r_sune2",
            "l_kata": "-1", "l_2ude": "l_kata", "l_ude": "l_2ude", "l_te": "l_ude",
            "r_kata": "-1", "r_2ude": "r_kata", "r_ude": "r_2ude", "r_te": "r_ude",
            "l_boost": "-1", "r_boost": "-1", "5": "-1", "6": "-1", "1": "-1", "2": "-1", "3": "-1",
        }
        for i, b in enumerate(bones):
            nl = b[0].strip().lower()
            if nl in ani_pmap:
                sp = ani_pmap[nl]
                b[1] = -1 if sp == "-1" else bidx_by_nm.get(sp, 0)
            elif nl in standard_parents:
                sp = standard_parents[nl]
                b[1] = -1 if sp == "-1" else bidx_by_nm.get(sp, 0)
            elif i > 0 and (nl.endswith("-") or nl.startswith("8") or nl.startswith("9")):
                b[1] = i - 1
            elif i > 0:
                b[1] = 0

    submeshes = []
    for mi in range(mshc):
        if off + 0x50 > len(mdl_bytes):
            break
        mat_idx = struct.unpack_from(">B", mdl_bytes, off + 3)[0]
        # Verify mat_idx offset inside mesh header
        # Actually check u8[1..3] or check mesh[0..1] in am0010 where mat_cnt=3, mesh_cnt=3
        mat_idx_cand = struct.unpack_from(">h", mdl_bytes, off + 4)[0]
        bmap = struct.unpack_from(">28h", mdl_bytes, off + 8)
        ib_sz, ib_off, vb_sz, vb_off = struct.unpack_from(">4I", mdl_bytes, off + 0x40)
        off += 0x50

        mat_i = mat_idx_cand if 0 <= mat_idx_cand < len(materials) else (mi % max(1, len(materials)))
        mname, dtex, ablend = materials[mat_i] if materials else ("mat0", "", 0)
        tex_key = f"{tex_lookup_prefix}{dtex}".lower() if dtex else ""

        vb = mdl_bytes[doff + vb_off : doff + vb_off + vb_sz]
        ib = mdl_bytes[doff + ib_off : doff + ib_off + ib_sz]
        vc = vb_sz // 40
        if vc == 0 or ib_sz < 6:
            continue

        # Read vertices: AC4 (-x, y, -z), normal = (-nz_to_nx = -n[2], n[1], -n[0]), uv = (u/2048, 1 - v/2048)
        verts = []
        v_bone = []
        for vi in range(vc):
            vo = vi * 40
            x, y, z = struct.unpack_from(">3f", vb, vo)
            bi_loc = vb[vo + 12]
            nz, ny, nx = struct.unpack_from("3b", vb, vo + 13)
            u_s, v_s = struct.unpack_from(">2h", vb, vo + 24)
            ux, uy, uz = -x, y, -z
            fnx, fny, fnz = float(-nx), float(ny), float(-nz)
            nl = math.sqrt(fnx*fnx + fny*fny + fnz*fnz) or 1.0
            verts.append((ux, uy, uz, fnx / nl, fny / nl, fnz / nl, u_s / 2048.0, 1.0 - (v_s / 2048.0)))
            real_b = bmap[bi_loc] if 0 <= bi_loc < 28 else 0
            v_bone.append(real_b if 0 <= real_b < bc else 0)

        # Convert BE u16 triangle strips to triangle list grouped by bone
        tris_by_bone = {}
        idx_arr = struct.unpack_from(f">{ib_sz // 2}H", ib, 0)
        strip = []
        for idx_v in idx_arr:
            if idx_v == 0xFFFF:
                strip = []
                continue
            strip.append(idx_v)
            if len(strip) >= 3:
                if len(strip) % 2 == 1:
                    i0, i1, i2 = strip[-3], strip[-2], strip[-1]
                else:
                    i0, i1, i2 = strip[-3], strip[-1], strip[-2]
                if i0 == i1 or i1 == i2 or i0 == i2 or i0 >= vc or i1 >= vc or i2 >= vc:
                    continue
                p0, p1, p2 = verts[i0], verts[i1], verts[i2]
                # Cross product winding verification in Unity coords (CW front-face aligns with vertex normal)
                e1x, e1y, e1z = p1[0]-p0[0], p1[1]-p0[1], p1[2]-p0[2]
                e2x, e2y, e2z = p2[0]-p0[0], p2[1]-p0[1], p2[2]-p0[2]
                cx = e1y * e2z - e1z * e2y
                cy = e1z * e2x - e1x * e2z
                cz = e1x * e2y - e1y * e2x
                nx_avg = p0[3] + p1[3] + p2[3]
                ny_avg = p0[4] + p1[4] + p2[4]
                nz_avg = p0[5] + p1[5] + p2[5]
                if (cx * nx_avg + cy * ny_avg + cz * nz_avg) < 0.0:
                    i1, i2 = i2, i1
                bn_owner = v_bone[i0]
                tris_by_bone.setdefault(bn_owner, []).append((i0, i1, i2))

        for bn_owner, tri_list in sorted(tris_by_bone.items()):
            # Compact vertex buffer to only referenced vertices for clean per-bone MeshFilter!
            used = {}
            c_verts = []
            c_tris = []
            for t in tri_list:
                for vi in t:
                    if vi not in used:
                        used[vi] = len(c_verts)
                        c_verts.append(verts[vi])
                    c_tris.append(used[vi])
            submeshes.append((bn_owner, mname, tex_key, ablend, c_verts, c_tris))

    def write_str(buf, s):
        b = s.encode("utf-8")
        buf.extend(struct.pack("<H", len(b)))
        buf.extend(b)

    buf = bytearray()
    buf.extend(b"AC4M")
    buf.extend(struct.pack("<II", 2, len(bones)))
    for bn, par, rp in bones:
        write_str(buf, bn)
        buf.extend(struct.pack("<i3f", par, rp[0], rp[1], rp[2]))
    buf.extend(struct.pack("<I", len(submeshes)))
    for bn_owner, mname, tex_key, ablend, c_verts, c_tris in submeshes:
        buf.extend(struct.pack("<i", bn_owner))
        write_str(buf, mname)
        write_str(buf, tex_key)
        buf.extend(struct.pack("<BII", ablend, len(c_verts), len(c_tris)))
        for v in c_verts:
            buf.extend(struct.pack("<8f", *v))
        buf.extend(struct.pack(f"<{len(c_tris)}i", *c_tris))
    buf.extend(struct.pack("<I", len(dummies)))
    for ref_id, sub_id, pb, pos, d in dummies:
        buf.extend(struct.pack("<3i6f", ref_id, sub_id, pb, pos[0], pos[1], pos[2], d[0], d[1], d[2]))

    with open(out_path, "wb") as f:
        f.write(buf)
    return True


# ==============================================================================
# 4. ANI (20051014) HERMITE CURVE DECODER -> SAMPLED QUAT/POS CLIPS
# ==============================================================================

def _eval_hermite(v0, v1, t0_slope, t1_slope, s, dt):
    s2 = s * s
    s3 = s2 * s
    h00 = 2 * s3 - 3 * s2 + 1
    h10 = s3 - 2 * s2 + s
    h01 = -2 * s3 + 3 * s2
    h11 = s3 - s2
    return (
        h00 * v0[0] + h10 * dt * t0_slope[0] + h01 * v1[0] + h11 * dt * t1_slope[0],
        h00 * v0[1] + h10 * dt * t0_slope[1] + h01 * v1[1] + h11 * dt * t1_slope[1],
        h00 * v0[2] + h10 * dt * t0_slope[2] + h01 * v1[2] + h11 * dt * t1_slope[2],
    )


def decode_ani_clip(ani_bytes):
    if len(ani_bytes) < 0x78:
        return None
    ver, _, nf, btoff, nb, fpool, sec2, n6, n7, tot, _, _ = struct.unpack_from(">12I", ani_bytes, 0)
    if ver != 0x20051014 or nf < 0 or nb <= 0:
        return None
    nf = max(1, nf)
    # Build fpool vec3s & sec2 vec3s
    farr = [struct.unpack_from(">3f", ani_bytes, fpool + i * 12) for i in range(max(0, (sec2 - fpool) // 12))]
    s2arr = [
        tuple(x / 1000.0 for x in struct.unpack_from(">3h", ani_bytes, sec2 + i * 6))
        for i in range(n7)
    ]

    bones_data = []
    for bi in range(nb):
        bo = btoff + bi * 0xF4
        no, tp, idx, u2, par, ch, ns, ps = struct.unpack_from(">IIHHhhhh", ani_bytes, bo)
        bn = ani_bytes[no : ani_bytes.find(b"\x00", no)].decode("shift_jis", errors="replace")
        rest_pos = struct.unpack_from(">3f", ani_bytes, bo + 0x14)
        rest_rot = struct.unpack_from(">3f", ani_bytes, bo + 0x20)
        tptr = struct.unpack_from(">I", ani_bytes, bo + 0x38)[0]

        # Decode raw keyframes into sorted list: (frame, pos_val, pos_in, pos_out, rot_val, rot_in, rot_out)
        keys = []
        if tptr and tptr + 36 <= len(ani_bytes):
            koff, kcnt, flg = struct.unpack_from(">3I", ani_bytes, tptr)
            for ki in range(kcnt):
                if flg == 4:
                    fr, ri, rti, rto = struct.unpack_from(">hHHH", ani_bytes, koff + ki * 8)
                    pv = po = pi = rest_pos
                    rv = s2arr[ri] if ri < len(s2arr) else rest_rot
                    rti_v = s2arr[rti] if rti < len(s2arr) else (0.0, 0.0, 0.0)
                    rto_v = s2arr[rto] if rto < len(s2arr) else (0.0, 0.0, 0.0)
                    keys.append((fr, pv, (0.0,0.0,0.0), (0.0,0.0,0.0), rv, rti_v, rto_v))
                elif flg == 1:
                    fr, pv_i, pi_i, po_i, ri, rti, rto = struct.unpack_from(">h6B", ani_bytes, koff + ki * 8)
                    pv = farr[pv_i] if pv_i < len(farr) else rest_pos
                    pi = farr[pi_i] if pi_i < len(farr) else (0.0,0.0,0.0)
                    po = farr[po_i] if po_i < len(farr) else (0.0,0.0,0.0)
                    rv = s2arr[ri] if ri < len(s2arr) else rest_rot
                    rti_v = s2arr[rti] if rti < len(s2arr) else (0.0,0.0,0.0)
                    rto_v = s2arr[rto] if rto < len(s2arr) else (0.0,0.0,0.0)
                    keys.append((fr, pv, pi, po, rv, rti_v, rto_v))
                elif flg == 2:
                    fr, pv_i, pi_i, po_i, ri, rti, rto, _ = struct.unpack_from(">h7H", ani_bytes, koff + ki * 16)
                    pv = farr[pv_i] if pv_i < len(farr) else rest_pos
                    pi = farr[pi_i] if pi_i < len(farr) else (0.0,0.0,0.0)
                    po = farr[po_i] if po_i < len(farr) else (0.0,0.0,0.0)
                    rv = s2arr[ri] if ri < len(s2arr) else rest_rot
                    rti_v = s2arr[rti] if rti < len(s2arr) else (0.0,0.0,0.0)
                    rto_v = s2arr[rto] if rto < len(s2arr) else (0.0,0.0,0.0)
                    keys.append((fr, pv, pi, po, rv, rti_v, rto_v))
            keys.sort(key=lambda x: x[0])

        # Sample clip at 1-frame resolution [0 .. nf] (30 fps AC4 base)
        has_pos_anim = False
        has_rot_anim = False
        samples = []
        if not keys:
            q = ac4_euler_to_unity_quat(*rest_rot)
            up = (-rest_pos[0], rest_pos[1], -rest_pos[2])
            samples.append((up, q))
        else:
            p0_ref = (-rest_pos[0], rest_pos[1], -rest_pos[2])
            q0_ref = ac4_euler_to_unity_quat(*rest_rot)
            for f in range(nf + 1):
                if f <= keys[0][0]:
                    pos_ac, rot_ac = keys[0][1], keys[0][4]
                elif f >= keys[-1][0]:
                    pos_ac, rot_ac = keys[-1][1], keys[-1][4]
                else:
                    idx_seg = 0
                    for j in range(len(keys) - 1):
                        if keys[j][0] <= f <= keys[j + 1][0]:
                            idx_seg = j
                            break
                    k0, k1 = keys[idx_seg], keys[idx_seg + 1]
                    dt = float(max(1, k1[0] - k0[0]))
                    s = (f - k0[0]) / dt
                    pos_ac = _eval_hermite(k0[1], k1[1], k0[3], k1[2], s, dt)
                    rot_ac = _eval_hermite(k0[4], k1[4], k0[6], k1[5], s, dt)
                up = (-pos_ac[0], pos_ac[1], -pos_ac[2])
                uq = ac4_euler_to_unity_quat(*rot_ac)
                if (abs(up[0]-p0_ref[0]) > 1e-4 or abs(up[1]-p0_ref[1]) > 1e-4 or abs(up[2]-p0_ref[2]) > 1e-4):
                    has_pos_anim = True
                if abs(sum(uq[i]*q0_ref[i] for i in range(4))) < 0.99999 or len(keys) > 1:
                    has_rot_anim = True
                samples.append((up, uq))
        bones_data.append((bn, par, (-rest_pos[0], rest_pos[1], -rest_pos[2]), ac4_euler_to_unity_quat(*rest_rot), len(keys) > 0, samples))

    return {"frameCount": nf, "fps": 30.0, "bones": bones_data}


def parse_mlb_clip_order(mlb_bytes):
    if len(mlb_bytes) < 0x10:
        return []
    _, cnt, _, _ = struct.unpack_from(">4I", mlb_bytes, 0)
    if cnt == 0 or 0x10 + cnt * 4 > len(mlb_bytes):
        return []
    offs = struct.unpack_from(f">{cnt}I", mlb_bytes, 0x10)
    names = []
    for o in offs:
        s1 = mlb_bytes[o + 0x14 : o + 0x54].split(b"\x00")[0].decode("shift_jis", errors="replace")
        bn = os.path.basename(s1).lower().replace(".ap2", ".ani")
        names.append(bn)
    return names


# ==============================================================================
# 5. SOUND DECODER (MSB + MOWV + VAGp ADPCM -> WAV)
# ==============================================================================

def decode_vagp_to_wav(vag_bytes, out_wav):
    if vag_bytes[:4] != b"VAGp":
        return False
    data_sz, sr = struct.unpack_from(">II", vag_bytes, 0x0C)
    if sr == 0:
        sr = 44100
    payload = vag_bytes[0x30 : 0x30 + data_sz]
    f_tbl = ((0.0, 0.0), (60.0/64.0, 0.0), (115.0/64.0, -52.0/64.0), (98.0/64.0, -55.0/64.0), (122.0/64.0, -60.0/64.0))
    s_1 = s_2 = 0.0
    samples = []
    pos = 0
    while pos + 16 <= len(payload):
        pred_shift = payload[pos]
        flags = payload[pos + 1]
        if flags == 7:
            break
        shift = pred_shift & 0x0F
        pred = min(4, (pred_shift >> 4) & 0x0F)
        f0, f1 = f_tbl[pred]
        for i in range(14):
            b = payload[pos + 2 + i]
            for nib in (b & 0x0F, (b >> 4) & 0x0F):
                s = nib << 12
                if s & 0x8000:
                    s -= 0x10000
                smp = (s >> shift) + s_1 * f0 + s_2 * f1
                s_2, s_1 = s_1, smp
                samples.append(max(-32768, min(32767, int(round(smp)))))
        pos += 16
    if not samples:
        return False
    pcm = struct.pack(f"<{len(samples)}h", *samples)
    with wave.open(out_wav, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm)
    return True


def export_all_sounds(out_sfx_dir):
    os.makedirs(out_sfx_dir, exist_ok=True)
    sfx_map = {}
    total_wav = 0
    for sn in ["se_ac", "se_weapon", "se_booster", "se_bombs", "se_fe", "se_menu"]:
        msbp = os.path.join(USRDIR, "sound", f"{sn}.msb")
        mwbp = os.path.join(USRDIR, "sound", f"{sn}.mwb")
        if not (os.path.exists(msbp) and os.path.exists(mwbp)):
            continue
        mwb = open(mwbp, "rb").read()
        cnt_mwb = struct.unpack_from(">I", mwb, 0x10)[0]
        # Extract VAGp tracks
        _, msz, moff = struct.unpack_from(">3I", mwb, 0x20)
        mowv = mwb[moff : moff + msz]
        mowv_waves = []
        if mowv[:4] == b"MOWV":
            wcnt = struct.unpack_from(">I", mowv, 8)[0]
            for wi in range(wcnt):
                c, o = struct.unpack_from(">2I", mowv, 16 + wi * 8)
                mowv_waves.append([struct.unpack_from(">H", mowv, o + j * 2)[0] for j in range(c)])
        exported_tracks = {}
        for ti in range(1, cnt_mwb):
            fl, sz, off = struct.unpack_from(">3I", mwb, 0x20 + ti * 12)
            chunk = mwb[off : off + sz]
            wav_name = f"{sn}_{ti:03d}.wav"
            if decode_vagp_to_wav(chunk, os.path.join(out_sfx_dir, wav_name)):
                exported_tracks[ti] = wav_name
                total_wav += 1

        # Map MSB cues -> track WAVs (read both cnt_a records @off1 and cnt_b cue entries @off2)
        msb = open(msbp, "rb").read()
        cnt_a, cnt_b = struct.unpack_from(">2I", msb, 0x08)
        off1, off2 = struct.unpack_from(">2I", msb, 0x30)
        recs = [struct.unpack_from(">I", msb, off1 + ri * 0x14 + 0x10)[0] for ri in range(cnt_a)]
        cue_dict = {}
        for ci in range(cnt_b):
            if off2 + ci * 0x1C + 0x1C > len(msb):
                break
            u = struct.unpack_from(">7I", msb, off2 + ci * 0x1C)
            nm = msb[u[0] : msb.find(b"\x00", u[0])].decode("ascii", errors="ignore").strip()
            ridx = struct.unpack_from(">H", msb, u[6])[0]
            if ridx < len(recs):
                start_o = recs[ridx]
                if start_o + 0x2E <= len(msb):
                    mowv_idx = struct.unpack_from(">H", msb, start_o + 0x2C)[0]
                    if mowv_idx < len(mowv_waves):
                        wavs = [exported_tracks[w] for w in mowv_waves[mowv_idx] if w in exported_tracks]
                        if wavs:
                            # Store both full cue name ('w00000039') and numeric suffix ('39')
                            digits = "".join(ch for ch in nm if ch.isdigit())
                            cue_dict[nm] = wavs[0]
                            if digits:
                                cue_dict[str(int(digits))] = wavs[0]
        sfx_map[sn] = {"tracks": exported_tracks, "cues": cue_dict}
    return sfx_map, total_wav


# ==============================================================================
# 6. CATALOG, BULLET, PALETTE, ASSEMBLY & ARENA BUILDER
# ==============================================================================

def parse_parts_txt(fp):
    lines = open(fp, "rb").read().decode("shift_jis", errors="replace").splitlines()
    items = []
    cur = None
    for ln in lines:
        s = ln.strip()
        if not s:
            continue
        if s.startswith("[") and s.endswith("]"):
            if cur is not None:
                items.append(cur)
            cur = {}
        elif "=" in s and cur is not None:
            k, v = s.split("=", 1)
            k, v = k.strip(), v.strip()
            if k == "ShootSE":
                cur.setdefault("ShootSE_list", []).append(v)
            else:
                cur[k] = v
    if cur is not None:
        items.append(cur)
    return items


def to_int(v, d=0):
    try:
        return int(float(v))
    except Exception:
        return d


def to_float(v, d=0.0):
    try:
        return float(v)
    except Exception:
        return d


def load_bullet_params():
    bullets = {}
    for rid, nm, blob in parse_param_bin(os.path.join(USRDIR, "bullet/BulletMissile.bin")):
        if len(blob) >= 132:
            # 0:prog(i32), 1..4:flags, 5:hitRadius(f), 6:proxFuse(f), ..., 14:aero, 15:accel, 16:grav,
            # 17:accStartF, 18:accEndF, 21:actId(u8 @+68?), wait use exact field sizes:
            # 0(i32), 4x u8, 6x f32 (8..32), 2x u8 + dummy8 (32..36), 3x f32 (36..48), 4x i32 (48..64), u8 act + d8 (64..66), u16? wait check offsets:
            prog = struct.unpack_from(">i", blob, 0)[0]
            hit_r, prox, _, _, _, _ = struct.unpack_from(">6f", blob, 8)
            aero, accel, grav = struct.unpack_from(">3f", blob, 36)
            homing = struct.unpack_from(">f", blob, 68)[0]
            lock_rng = struct.unpack_from(">f", blob, 72)[0]
            once_cnt = blob[-4] if len(blob) >= 132 else 1
            init_spd = struct.unpack_from(">H", blob, len(blob) - 2)[0]
            bullets[rid] = {"kind": "Missile", "prog": prog, "hitRadius": hit_r, "proxFuse": prox, "accel": accel, "homing": homing, "lockRange": lock_rng, "initSpeed": init_spd}
    for rid, nm, blob in parse_param_bin(os.path.join(USRDIR, "bullet/BulletEnergy.bin")):
        if len(blob) >= 44:
            prog = struct.unpack_from(">i", blob, 0)[0]
            hit_r, prox = struct.unpack_from(">2f", blob, 8)
            aero = struct.unpack_from(">f", blob, 32)[0]
            bullets[rid] = {"kind": "Energy", "prog": prog, "hitRadius": hit_r, "proxFuse": prox, "aero": aero}
    for rid, nm, blob in parse_param_bin(os.path.join(USRDIR, "bullet/BulletRigid.bin")):
        if len(blob) >= 48:
            prog = struct.unpack_from(">i", blob, 0)[0]
            hit_r, prox = struct.unpack_from(">2f", blob, 8)
            aero, _, _, grav = struct.unpack_from(">4f", blob, 32)
            bullets[rid] = {"kind": "Rigid", "prog": prog, "hitRadius": hit_r, "proxFuse": prox, "gravity": grav}
    for rid, nm, blob in parse_param_bin(os.path.join(USRDIR, "bullet/BulletBlade.bin")):
        if len(blob) >= 32:
            prog = struct.unpack_from(">i", blob, 0)[0]
            length, prox = struct.unpack_from(">2f", blob, 8)
            bullets[rid] = {"kind": "Blade", "prog": prog, "hitRadius": length, "proxFuse": prox}
    explosions = {}
    for rid, nm, blob in parse_param_bin(os.path.join(USRDIR, "bullet/BulletExplosion.bin")):
        if len(blob) >= 48:
            init_r, max_r, dur, decay = struct.unpack_from(">4f", blob, 32)
            explosions[rid] = {"initRadius": init_r, "maxRadius": max_r, "duration": dur, "decay": decay}
    arises = {}
    for rid, nm, blob in parse_param_bin(os.path.join(USRDIR, "bullet/BulletArise.bin")):
        if len(blob) >= 32:
            exp_id, sfx_b, hit_b = struct.unpack_from(">IiI", blob, 0)
            pwr, rec, dif, pen = struct.unpack_from(">4f", blob, 16)
            exp = explosions.get(exp_id, explosions.get(rid, {}))
            arises[rid] = {
                "expId": exp_id, "power": pwr, "recoil": rec, "diff": dif, "pen": pen,
                "maxRadius": exp.get("maxRadius", 0.0),
            }
    return bullets, arises


def load_weapon_sound_and_sfx_tables():
    wsnd = {}
    for rid, _, blob in parse_param_bin(os.path.join(USRDIR, "param/AcWeaponSoundParam.bin")):
        if len(blob) < 14: continue
        vals = struct.unpack_from(">7h", blob, 0)
        wsnd[rid] = {
            "shoot": vals[0], "reload": vals[1], "magReload": vals[2], "reloadFrame": vals[3],
            "charge": vals[4], "chargedLoop": vals[5], "flightLoop": vals[6],
        }
    wsfx = {}
    for rid, _, blob in parse_param_bin(os.path.join(USRDIR, "param/AcWeaponSfxParam.bin")):
        if len(blob) < 16: continue
        b_sfx, m_sfx, sh_sfx, hit_tp, ch_sfx, chd_sfx = struct.unpack_from(">3h2xi2h", blob, 0)
        wsfx[rid] = {
            "bulletSfx": b_sfx, "muzzleSfx": m_sfx, "shellSfx": sh_sfx,
            "hitType": hit_tp, "chargeSfx": ch_sfx, "chargedSfx": chd_sfx,
        }
    return wsnd, wsfx


def load_color_palettes():
    palettes = {}
    for fp in sorted(glob.glob(os.path.join(USRDIR, "bind/eu/param/accolor/color*.000"))):
        d = unpack_part_archive(fp)
        for k, v in d.items():
            if not k.lower().endswith(".bin") or len(v) < 24:
                continue
            bn = os.path.basename(k).lower()
            digits = "".join(c for c in bn if c.isdigit())
            if not digits:
                continue
            cid = int(digits)
            # First 6 RGBA entries in colorXXXX.bin = Overall/Core pattern (Base, Aid, Support, Optional, Joint, Eye/Kojima)
            cols = []
            for ci in range(6):
                r, g, b, _ = struct.unpack_from("4B", v, ci * 4)
                cols.append(f"#{r:02X}{g:02X}{b:02X}")
            palettes[cid] = {
                "id": cid, "base": cols[0], "aid": cols[1],
                "support": cols[2], "optional": cols[3],
                "joint": cols[4], "eye": cols[5],
            }
    return palettes


def load_presets_and_arena():
    # ArenaAcInfo: id(u8), pack(u8), pilotW(62B @2), acW(64B @64), ai(12B @128), org(20B @140), designId(u32 @160), reward(u32 @164), descW(472B @168)
    arena_by_design = {}
    for rid, nm, blob in parse_param_bin(os.path.join(USRDIR, "lang/us/param/ArenaAcInfo.bin")):
        if len(blob) < 172:
            continue
        pilot = blob[2:64].split(b"\x00\x00")[0]
        if len(pilot) % 2: pilot += b"\x00"
        ac = blob[64:128].split(b"\x00\x00")[0]
        if len(ac) % 2: ac += b"\x00"
        org = blob[140:160].split(b"\x00")[0].decode("ascii", errors="replace").strip()
        design_id, reward = struct.unpack_from(">II", blob, 160)
        desc = blob[168:640].split(b"\x00\x00")[0]
        if len(desc) % 2: desc += b"\x00"
        arena_by_design[design_id] = {
            "rank": rid,
            "pilot": pilot.decode("utf-16-be", errors="replace").strip(),
            "acName": ac.decode("utf-16-be", errors="replace").strip(),
            "org": org,
            "reward": reward,
            "bio": desc.decode("utf-16-be", errors="replace").strip(),
        }

    # AcAssemblyDrawing: acW(48B @0), designerW(48B @48), 39*s16 (@96..174), 32*u8 (@174..206), colorId(u16 @206), emblemId(u8 @208)
    presets = []
    for rid, nm, blob in parse_param_bin(os.path.join(USRDIR, "lang/us/param/AcAssemblyDrawing.bin")):
        if len(blob) < 209:
            continue
        acn = blob[0:48].split(b"\x00\x00")[0]
        if len(acn) % 2: acn += b"\x00"
        des = blob[48:96].split(b"\x00\x00")[0]
        if len(des) % 2: des += b"\x00"
        s16s = struct.unpack_from(">39h", blob, 96)
        tunings = list(struct.unpack_from(">32B", blob, 174))
        col_id, emb_id = struct.unpack_from(">HB", blob, 206)
        ar = arena_by_design.get(rid)
        presets.append({
            "id": rid,
            "name": ar["acName"] if ar and ar["acName"] else acn.decode("utf-16-be", errors="replace").strip(),
            "pilot": ar["pilot"] if ar and ar["pilot"] else des.decode("utf-16-be", errors="replace").strip(),
            "org": ar["org"] if ar else "",
            "rank": ar["rank"] if ar else 0,
            "head": s16s[0], "core": s16s[1], "arms": s16s[2], "legs": s16s[3],
            "fcs": s16s[4], "generator": s16s[5],
            "booster": s16s[6], "backBooster": s16s[7], "sideBooster": s16s[8], "overedBooster": s16s[9],
            "armUnitR": s16s[10], "armUnitL": s16s[11], "backUnitR": s16s[12], "backUnitL": s16s[13],
            "shoulder": s16s[14],
            "hangerR": s16s[15], "hangerL": s16s[16],
            "stabilizers": {
                "headTop": s16s[17], "headSideR": s16s[18], "headSideL": s16s[19],
                "coreUpperR": s16s[20], "coreUpperL": s16s[21], "coreLowerR": s16s[22], "coreLowerL": s16s[23],
                "armsR": s16s[24], "armsL": s16s[25],
                "legsBack": s16s[26],
                "legsUpperR": s16s[27], "legsUpperL": s16s[28], "legsUpperRB": s16s[29], "legsUpperLB": s16s[30],
                "legsMidR": s16s[31], "legsMidL": s16s[32], "legsMidRB": s16s[33], "legsMidLB": s16s[34],
                "legsLowR": s16s[35], "legsLowL": s16s[36], "legsLowRB": s16s[37], "legsLowLB": s16s[38],
            },
            "tunings": tunings,
            "colorId": col_id,
            "emblemId": emb_id,
        })
    return presets


# ==============================================================================
# 7. MAIN EXPORT PIPELINE
# ==============================================================================

def write_anim_bank(bank_path, magic, bank_entries):
    """
    bank_entries: list of (entryName, clipId, frameCount, fps, bones)
      bones: list of (name, parentIdx, restPos, restRot, hasAnim, samples[(pos, quat)])
    """
    def write_str(buf, s):
        b = s.encode("utf-8")
        buf.extend(struct.pack("<H", len(b)))
        buf.extend(b)

    buf = bytearray()
    buf.extend(magic)
    buf.extend(struct.pack("<II", 2, len(bank_entries)))
    for ename, cid, nf, fps, bones in bank_entries:
        write_str(buf, ename)
        buf.extend(struct.pack("<iifI", cid, nf, fps, len(bones)))
        for bn, par, rp, rq, has_k, samples in bones:
            write_str(buf, bn)
            buf.extend(struct.pack("<i3f4fBI", par, *rp, *rq, 1 if has_k else 0, len(samples)))
            for up, uq in samples:
                buf.extend(struct.pack("<3f4f", *up, *uq))
    with open(bank_path, "wb") as f:
        f.write(buf)


def main():
    t0 = time.time()
    print(f"Exporting Armored Core 4 -> {OUT_ASSETS}")
    mesh_dir = os.path.join(OUT_ASSETS, "meshes")
    tex_dir = os.path.join(OUT_ASSETS, "textures")
    sfx_dir = os.path.join(OUT_ASSETS, "sfx")
    for d in (OUT_ASSETS, mesh_dir, tex_dir, sfx_dir):
        os.makedirs(d, exist_ok=True)

    # Index all AC4 part/sub .000 archives cleanly (namespace sub/{head,core,arm,leg} so cr*/bl* never collide with parts/core or parts/back!)
    archive_index = {}
    for fp in sorted(glob.glob(os.path.join(USRDIR, "bind/eu/ac/**/*.000"), recursive=True)):
        norm_fp = fp.replace("\\", "/")
        if "/motion/" in norm_fp or "/cap/" in norm_fp:
            continue
        base = os.path.basename(fp)[:-4].lower()
        cat_folder = os.path.basename(os.path.dirname(fp)).lower()
        is_stabilizer_sub = "/sub/" in norm_fp and cat_folder in ("head", "core", "arm", "leg")
        mesh_id = f"sub_{cat_folder}_{base}" if is_stabilizer_sub else base
        tex_pref = f"sub_{cat_folder}_" if is_stabilizer_sub else ""
        archive_index[mesh_id] = (cat_folder, tex_pref, fp)

    catalog_only = "--catalog-only" in sys.argv
    fast_rig = "--fast" in sys.argv
    exported_meshes = {}
    part_anim_entries = []
    mesh_count = 0
    tex_count = 0

    if catalog_only:
        print("[1-3/5] --catalog-only: reusing existing meshes, textures, motions & WAVs...")
        for fn in os.listdir(mesh_dir):
            if fn.endswith(".acmesh"):
                exported_meshes[fn[:-7].lower()] = True
        pbin = os.path.join(OUT_ASSETS, "part_anims.bin")
        if os.path.exists(pbin):
            with open(pbin, "rb") as f:
                if f.read(4) == b"AC4P":
                    _, cnt_p = struct.unpack("<II", f.read(8))
                    for _ in range(cnt_p):
                        ln = struct.unpack("<H", f.read(2))[0]
                        nm = f.read(ln).decode("utf-8")
                        cid, nf, fps, nb = struct.unpack("<iifI", f.read(16))
                        part_anim_entries.append((nm, cid, nf, fps, []))
                        for _b in range(nb):
                            bln = struct.unpack("<H", f.read(2))[0]
                            f.seek(bln + 4 + 12 + 16 + 1, 1)
                            scnt = struct.unpack("<I", f.read(4))[0]
                            f.seek(scnt * 28, 1)
    else:
        # 1. Export all part/sub 3D meshes, textures, and opening/closing part animations
        print("[1/5] Exporting part/sub meshes (.acmesh), textures, and part animations...")
        for mesh_id, (cat_folder, tex_pref, fp) in sorted(archive_index.items()):
            pack = unpack_part_archive(fp)
            mdl_entry = None
            for k, v in pack.items():
                kl = k.lower()
                if kl.endswith(".mdl") and "_l1" not in kl and "_l2" not in kl and "_s" not in kl:
                    mdl_entry = (k, v)
                    break
            anis = {os.path.basename(k).lower(): v for k, v in pack.items() if k.lower().endswith(".ani")}
            ref_ani = next((anis[an] for an in sorted(anis) if not an[:-4].endswith("100")), next(iter(anis.values()), None))
            if mdl_entry:
                out_m = os.path.join(mesh_dir, f"{mesh_id}.acmesh")
                if export_mdl4_acmesh(mdl_entry[1], out_m, tex_lookup_prefix=tex_pref, ani_bytes=ref_ani):
                    mesh_count += 1
                    exported_meshes[mesh_id] = True

            # Group textures by base name: base.tpf, base_c.tpf, base_n.tpf
            if not fast_rig:
                tpfs = {os.path.basename(k)[:-4].lower(): v for k, v in pack.items() if k.lower().endswith(".tpf")}
                bases = set()
                for tn in tpfs:
                    if tn.endswith("_cc"):
                        bases.add(tn[:-3])
                    elif tn.endswith("_c") or tn.endswith("_n"):
                        bases.add(tn[:-2])
                    else:
                        bases.add(tn)
                for bname in sorted(bases):
                    b_arr = decode_tpf_rgba(tpfs[bname]) if bname in tpfs else None
                    c_arr = decode_tpf_rgba(tpfs[bname + "_c"]) if (bname + "_c") in tpfs else None
                    n_arr = decode_tpf_rgba(tpfs[bname + "_n"]) if (bname + "_n") in tpfs else None
                    if b_arr is not None or n_arr is not None:
                        build_part_textures(f"{tex_pref}{bname}", b_arr, c_arr, n_arr, tex_dir)
                        tex_count += 1

            # Part animations (a000/a001/a002/a003 etc. — skip non-door *100 arm attack clips!)
            if len(anis) > 1 or (len(anis) == 1 and cat_folder in ("core", "back", "hand", "head", "shoul", "ob")):
                mlb_bytes = next((v for k, v in pack.items() if k.lower().endswith("_a.mlb")), b"")
                mlb_order = parse_mlb_clip_order(mlb_bytes) if mlb_bytes else []
                ordered = mlb_order + [an for an in sorted(anis) if an not in mlb_order]
                for slot_idx, aname in enumerate(ordered):
                    if aname not in anis or aname[:-4].endswith("100"):
                        continue
                    dec = decode_ani_clip(anis[aname])
                    if dec:
                        cname = aname[:-4]
                        # Normalize semantic open/close slot IDs: *000->0, *001->1, *002->2, *003->3
                        norm_slot = 0 if cname.endswith("000") else (1 if cname.endswith("001") else (2 if cname.endswith("002") else (3 if cname.endswith("003") else slot_idx)))
                        part_anim_entries.append((f"{mesh_id}:{cname}", norm_slot, dec["frameCount"], dec["fps"], dec["bones"]))

        # Export all native AC4 SFX textures (model/sfx/tex/*.tpf & lensflare/tex/*.tpf)
        sfx_tex_cnt = 0
        for tpf_glob in (
            os.path.join(USRDIR, "model/sfx/tex/*.tpf"),
            os.path.join(USRDIR, "model/filter/lensflare/tex/*.tpf"),
        ):
            for tfp in sorted(glob.glob(tpf_glob)):
                tname = os.path.splitext(os.path.basename(tfp))[0].lower()
                arr = decode_tpf_rgba(open(tfp, "rb").read())
                if arr is not None:
                    Image.fromarray(arr, "RGBA").save(os.path.join(tex_dir, f"{tname}_diff.png"), optimize=False)
                    sfx_tex_cnt += 1

        # Also export key SFX models (sfx_mdl.bnd)
        sfx_mdl_fp = os.path.join(USRDIR, "sfx/model/sfx_mdl.bnd")
        if os.path.exists(sfx_mdl_fp):
            for eid, nm, blob in unpack_bnd3(sfx_mdl_fp):
                if nm.lower().endswith(".mdl"):
                    snm = os.path.basename(nm)[:-4].lower()
                    if export_mdl4_acmesh(blob, os.path.join(mesh_dir, f"sfx_{snm}.acmesh")):
                        mesh_count += 1

        write_anim_bank(os.path.join(OUT_ASSETS, "part_anims.bin"), b"AC4P", part_anim_entries)
        print(f"    -> {mesh_count} .acmesh models, {tex_count} part + {sfx_tex_cnt} SFX texture sets, {len(part_anim_entries)} part animation clips")

        if not fast_rig:
            # 2. Export Full-Body AC4 Motion Banks (ac_2, ac_2h, ac_2l, ac_4_n, ac_r_n, ac_t_n)
            print("[2/5] Exporting full-body AC4 NEXT motion banks (ac4_motions.bin)...")
            motion_entries = []
            for arc_nm in ["ac_2", "ac_2h", "ac_2l", "ac_4_n", "ac_r_n", "ac_t_n"]:
                fp = os.path.join(USRDIR, "bind/eu/ac/motion", f"{arc_nm}.000")
                if not os.path.exists(fp):
                    continue
                pack = unpack_part_archive(fp)
                mlb_bytes = next((v for k, v in pack.items() if k.lower().endswith("_a.mlb")), b"")
                mlb_order = parse_mlb_clip_order(mlb_bytes)
                anis = {os.path.basename(k).lower(): v for k, v in pack.items() if k.lower().endswith(".ani")}
                for idx, aname in enumerate(mlb_order):
                    if aname not in anis:
                        continue
                    dec = decode_ani_clip(anis[aname])
                    if dec:
                        stem = aname[:-4]
                        ap2_id = int(stem.split("_")[-1]) if "_" in stem and stem.split("_")[-1].isdigit() else idx
                        motion_entries.append((f"{arc_nm}:{ap2_id}", ap2_id, dec["frameCount"], dec["fps"], dec["bones"]))
            write_anim_bank(os.path.join(OUT_ASSETS, "ac4_motions.bin"), b"AC4A", motion_entries)
            print(f"    -> {len(motion_entries)} full-body motion clips exported")

            # 3. Export Decoded PS3 VAGp SFX -> WAV + cue mapping
            print("[3/5] Decoding PS3 VAGp ADPCM sound banks to WAV...")
            sfx_map, total_wav = export_all_sounds(sfx_dir)
            with open(os.path.join(OUT_ASSETS, "sfx_map.json"), "w", encoding="utf-8") as f:
                json.dump(sfx_map, f, indent=2)
            print(f"    -> {total_wav} WAV sound effects exported across {len(sfx_map)} banks")
        else:
            print("[2-3/5] --fast: reusing existing textures, ac4_motions.bin & sfx WAVs...")

    # 4. Parse catalog parts, English descriptions, weapons/bullets, presets, arena, palettes, PA params
    print("[4/5] Building master catalog.json...")
    explain_map = parse_fmg(os.path.join(USRDIR, "lang/us/text/partsexplain_us.fmg"))
    bullets, arises = load_bullet_params()
    wsnd_tbl, wsfx_tbl = load_weapon_sound_and_sfx_tables()
    palettes = load_color_palettes()
    presets = load_presets_and_arena()

    # Motion state lookup table
    motions_meta = []
    for rid, rnm, blob in parse_param_bin(os.path.join(USRDIR, "param/AcMotion.bin")):
        if len(blob) >= 9:
            ap2_id, loop, hokan, no_core, _, bst_id = struct.unpack_from(">BBBB4sB", blob, 0)
            motions_meta.append({"id": rid, "name": rnm, "ap2Id": ap2_id, "loop": bool(loop), "bstId": bst_id})

    # AcSoundParam
    ac_sound_rows = []
    for rid, rnm, blob in parse_param_bin(os.path.join(USRDIR, "param/AcSoundParam.bin")):
        if len(blob) >= 14:
            vals = struct.unpack_from(">7h", blob, 0)
            ac_sound_rows.append({"id": rid, "firstStep": vals[0], "walk": vals[1], "turn": vals[2], "land": vals[3], "brake": vals[4], "jump": vals[5], "death": vals[6]})

    # Parse all 22 part TXT tables with exact FMG category base IDs & exact L/R/Back prefixes
    table_defs = [
        ("head",           "head.txt",           "head",  ["hd"],       0),
        ("core",           "core.txt",           "core",  ["cr"],       10000),
        ("arms",           "arms.txt",           "arm",   ["am"],       20000),
        ("legs",           "legs.txt",           "leg",   ["lg"],       30000),
        ("fcs",            "fcs.txt",            "fcs",   ["fs"],       40000),
        ("generator",      "generator.txt",      "gene",  ["gn"],       50000),
        ("booster",        "booster.txt",        "boost", ["bs"],       60000),
        ("backbooster",    "backbooster.txt",    "bb",    ["bb"],       70000),
        ("sidebooster",    "sidebooster.txt",    "sb",    ["sb"],       80000),
        ("overedbooster",  "overedbooster.txt",  "ob",    ["ob"],       90000),
        ("arm_unit",       "arm unit.txt",       "hand",  ["hr", "hl"], 100000),
        ("back_unit",      "back unit.txt",      "back",  ["br", "bl"], 110000),
        ("shoulder",       "shoulder.txt",       "shoul", ["sh"],       120000),
        ("sub_head_top",   "subheadtop.txt",     "head",  ["aa"],       130000),
        ("sub_head_side",  "subheadside.txt",    "head",  ["br", "bl"], 130000),
        ("sub_core_upper", "subcoreupper.txt",   "core",  ["cr", "cl"], 130000),
        ("sub_core_lower", "subcorelower.txt",   "core",  ["jr", "jl"], 130000),
        ("sub_arms",       "subarms.txt",        "arm",   ["ir", "il"], 130000),
        ("sub_legs_back",  "sublegsback.txt",    "leg",   ["gg"],       130000),
        ("sub_legs_upper", "sublegsupper.txt",   "leg",   ["dr", "dl", "dy", "dx"], 130000),
        ("sub_legs_middle","sublegsmiddle.txt",  "leg",   ["er", "el", "ey", "ex"], 130000),
        ("sub_legs_lower", "sublegslower.txt",   "leg",   ["fr", "fl", "fy", "fx"], 130000),
    ]

    # Pre-index animation clip counts per mesh
    anims_by_mesh = {}
    for ename, slot_idx, nf, fps, _ in part_anim_entries:
        mid, cname = ename.split(":", 1)
        anims_by_mesh.setdefault(mid, []).append((slot_idx, cname))

    parts_by_cat = {}
    for cat, fname, folder, prefs, fmg_base in table_defs:
        rows = parse_parts_txt(os.path.join(USRDIR, "common/parts", fname))
        cat_list = []
        for it in rows:
            pid = to_int(it.get("ID", 0))
            if pid >= 9000 and "test" in it.get("PartsName", "").lower():
                continue
            mid_raw = it.get("ModelID", "") or str(pid)
            if not mid_raw.isdigit():
                continue
            num = f"{int(mid_raw):04d}"

            # Resolve meshIds (using sub_<folder>_ prefix for stabilizer categories)
            id_pfx = f"sub_{folder}_" if cat.startswith("sub_") else ""
            mesh_r = next((f"{id_pfx}{p}{num}" for p in prefs if p.endswith("r") and f"{id_pfx}{p}{num}" in exported_meshes), "")
            mesh_l = next((f"{id_pfx}{p}{num}" for p in prefs if p.endswith("l") and f"{id_pfx}{p}{num}" in exported_meshes), "")
            mesh_rb = next((f"{id_pfx}{p}{num}" for p in prefs if p.endswith("y") and f"{id_pfx}{p}{num}" in exported_meshes), "")
            mesh_lb = next((f"{id_pfx}{p}{num}" for p in prefs if p.endswith("x") and f"{id_pfx}{p}{num}" in exported_meshes), "")
            mesh_s = next((f"{id_pfx}{p}{num}" for p in prefs if f"{id_pfx}{p}{num}" in exported_meshes), "")
            if not mesh_s:
                mesh_s = mesh_r or mesh_l or mesh_rb or mesh_lb
            if not mesh_s:
                continue  # skip dummy tutorial/test entries without a 3D model

            # FMG explanation lookup with exact category base offset
            desc = explain_map.get(fmg_base + pid) or explain_map.get(pid) or it.get("Explain", "").replace("<BR>", "\n")
            entry = {
                "id": pid,
                "name": it.get("PartsName", ""),
                "maker": it.get("MakerName", ""),
                "category": cat,
                "subCategory": it.get("SubCategory", ""),
                "description": desc,
                "weight": to_int(it.get("Weight")),
                "enDrain": to_int(it.get("ConstantEPWaste")),
                "price": to_int(it.get("Price")),
                "ap": to_int(it.get("AP")),
                "shellDef": to_int(it.get("ShellDef")),
                "energyDef": to_int(it.get("EnergyDef")),
                "paRect": to_int(it.get("WaveStabilizability")),
                "paAntiDiff": to_int(it.get("AntiDiffuse")),
                "meshId": mesh_s,
                "meshIdR": mesh_r or mesh_s,
                "meshIdL": mesh_l or mesh_s,
                "meshIdRB": mesh_rb or mesh_r or mesh_s,
                "meshIdLB": mesh_lb or mesh_l or mesh_s,
                "animClips": [c[1] for c in sorted(anims_by_mesh.get(mesh_s, []))],
            }

            if cat == "legs":
                tp = it.get("Type", "2Legs")
                mot = to_int(it.get("Motion", 0))
                # Determine class: ac_2, ac_2h, ac_2l, ac_4_n, ac_r_n, ac_t_n
                wt = entry["weight"]
                if "4" in tp or "Quad" in tp:
                    mcls = "ac_4_n"
                elif "Reverse" in tp or "Gyaku" in tp:
                    mcls = "ac_r_n"
                elif "Tank" in tp:
                    mcls = "ac_t_n"
                elif mot == 4 or wt < 4500:
                    mcls = "ac_2l"
                elif mot == 5 or wt > 6800:
                    mcls = "ac_2h"
                else:
                    mcls = "ac_2"
                entry.update({
                    "legClass": tp, "motionBank": mcls, "motionId": mot,
                    "allowedPayload": to_int(it.get("AllowedPayload")),
                    "maxPayload": to_int(it.get("MaxPayload")),
                    "movePerf": to_int(it.get("MovePerformance")),
                    "turnPerf": to_int(it.get("TurnPerformance")),
                    "brakePerf": to_int(it.get("BrakePerformance")),
                    "jumpPerf": to_int(it.get("JumpPerformance")),
                    "landStab": to_int(it.get("LandStability")),
                    "hitStab": to_int(it.get("HitStability")),
                    "shootStab": to_int(it.get("ShootStability")),
                    "horizPower": to_int(it.get("HorizontalPower")),
                    "vertPower": to_int(it.get("VerticalPower")),
                    "qbPower": to_int(it.get("QBPower")),
                    "qbEn": to_int(it.get("QBEPWaste")),
                })
            elif cat == "head":
                entry.update({"stability": to_int(it.get("Balance")), "monoeyeSfx": to_int(it.get("Sfx_Monoeye"))})
            elif cat == "core":
                entry.update({"stability": to_int(it.get("Stability"))})
            elif cat == "arms":
                is_wa = it.get("Type", "") == "WeaponArms" or bool(it.get("prog"))
                entry.update({
                    "isWeaponArm": is_wa,
                    "enSupply": to_int(it.get("EnergySupply")),
                    "manip": to_int(it.get("Manipulation")),
                    "recoilCtrl": to_int(it.get("RecoilCtrl")),
                    "aiming": to_int(it.get("Aiming")),
                })
            elif cat == "fcs":
                lr = [to_int(x.strip()) for x in it.get("LockRange", "1000,16,30,30").split(",") if x.strip()]
                entry.update({
                    "multiLock": to_int(it.get("multilock", 1)),
                    "lockMax": to_int(it.get("lockmax", 8)),
                    "secondLockTime": to_int(it.get("second_locktime", 40)),
                    "missileLockSpd": to_int(it.get("missile_lockspd", 200)),
                    "lockDist": lr[0] if lr else 1000,
                    "bladeRange": to_int(it.get("BladeLockRange", 120)),
                    "radarRange": to_int(it.get("RadarRange", 1200)),
                    "antiEcm": to_int(it.get("AntiECM", 50)),
                })
            elif cat == "generator":
                entry.update({
                    "enCapacity": to_int(it.get("Capacity")),
                    "enOutput": to_int(it.get("ConstantEPSupply")),
                    "paRecover": to_int(it.get("PARecover")),
                    "allowedEpWaste": to_int(it.get("AllowedEPWaste")),
                    "activeSe": to_int(it.get("ActiveSE")),
                })
            elif cat in ("booster", "backbooster", "sidebooster"):
                entry.update({
                    "horizPower": to_int(it.get("HorizontalPower")),
                    "vertPower": to_int(it.get("VerticalPower")),
                    "horizEn": to_int(it.get("HorizontalEPWaste")),
                    "vertEn": to_int(it.get("VerticalEPWaste")),
                    "qbPower": to_int(it.get("QBPower")),
                    "qbEn": to_int(it.get("QBEPWaste")),
                    "qbAccelFrames": to_int(it.get("QBAccelTime", 7)),
                    "fuelDrainDelay": to_int(it.get("FuelDrainDelay", 40)),
                })
            elif cat == "overedbooster":
                entry.update({
                    "flyPower": to_int(it.get("FlyPower")),
                    "flyEn": to_int(it.get("FlyAccelEPWaste")),
                    "paWaste": to_int(it.get("PAWaste")),
                    "prepareEn": to_int(it.get("PrepareEPWaste")),
                    "prepareKp": to_int(it.get("PrepareKPWaste")),
                    "firstPower": to_int(it.get("FirstPower")),
                    "firstEn": to_int(it.get("FirstAccelEPWaste")),
                    "firstKp": to_int(it.get("FirstAccelKPWaste")),
                    "firstTime": to_int(it.get("FirstAccelTime", 7)),
                })

            # Weapon fields (arm_unit, back_unit, shoulder, or WeaponArms)
            if cat in ("arm_unit", "back_unit", "shoulder") or (cat == "arms" and entry.get("isWeaponArm")):
                bid = to_int(it.get("bulletID"))
                # Match AcWeaponSoundParam by weapon model key (10000+pid or 20000+pid etc.)
                snd_id = to_int((it.get("ShootSE_list") or [0])[0])
                snd_rec = None
                sfx_rec = None
                for k_base in (bid, pid + 10000, pid + 20000, pid + 30000):
                    if k_base in wsnd_tbl and snd_rec is None: snd_rec = wsnd_tbl[k_base]
                    if k_base in wsfx_tbl and sfx_rec is None: sfx_rec = wsfx_tbl[k_base]
                hit_eff_id = to_int(it.get("hitEffectID"))
                arise_rec = arises.get(hit_eff_id) if hit_eff_id > 0 else None
                dmg_pwr = to_int(it.get("Damage_Power"))
                dmg_rad = to_int(it.get("Damage_Radial"))
                dmg_rec = to_int(it.get("Damage_Recoil"))
                dmg_diff = to_int(it.get("Damage_Diffsibility"))
                dmg_pen = to_int(it.get("Damage_Penetrability"))
                if arise_rec:
                    if dmg_pwr == 0: dmg_pwr = int(round(arise_rec["power"]))
                    if dmg_rad == 0: dmg_rad = int(round(arise_rec["maxRadius"]))
                    if dmg_rec == 0: dmg_rec = int(round(arise_rec["recoil"]))
                    if dmg_diff == 0: dmg_diff = int(round(arise_rec["diff"]))
                    if dmg_pen == 0: dmg_pen = int(round(arise_rec["pen"]))
                entry["weapon"] = {
                    "dispType": it.get("DispType", ""),
                    "prog": it.get("prog", ""),
                    "effectiveRange": to_int(it.get("EffectiveRange", 500)),
                    "lockEnable": it.get("lock_enable", "ON") == "ON",
                    "missileLockTime": to_int(it.get("missile_locktime", 30)),
                    "bulletId": bid,
                    "bullet": bullets.get(bid),
                    "sfxId": to_int(it.get("sfxID")),
                    "hitEffectId": hit_eff_id,
                    "damageType": it.get("Damage_Type", "Rigid"),
                    "damagePower": dmg_pwr,
                    "damageRadial": dmg_rad,
                    "damageRecoil": dmg_rec,
                    "damageDiff": dmg_diff,
                    "damagePen": dmg_pen,
                    "initSpeed": to_float(it.get("initspeed", 400)),
                    "onceCnt": max(1, to_int(it.get("once_cnt", 1))),
                    "autoCnt": to_int(it.get("auto_cnt", 0)),
                    "autoInterval": to_int(it.get("auto_interval", 4)),
                    "reloadFrames": to_int(it.get("reload_time", 25)),
                    "recoil": to_int(it.get("recoil")),
                    "precision": to_int(it.get("ShootPrecision", 10)),
                    "epDrain": to_int(it.get("ep_drain")),
                    "ammoCost": to_int(it.get("cost")),
                    "magCartridges": max(1, to_int(it.get("mag_cartridge_num", 1))),
                    "magBullets": max(1, to_int(it.get("mag_bullet_cnt", 60))),
                    "magReloadFrames": to_int(it.get("mag_reload_time", 90)),
                    "kojiRefill": to_int(it.get("koji_RefillFrame")),
                    "kojiDrain": to_int(it.get("koji_DrainPerSec")),
                    "kojiMaxRate": to_int(it.get("koji_MaxDamageRate")),
                    "shootSe": (snd_rec["shoot"] if snd_rec else snd_id),
                    "reloadSe": (snd_rec["reload"] if snd_rec else -1),
                    "chargeSe": (snd_rec["charge"] if snd_rec else -1),
                    "radarRange": to_int(it.get("RadarRange")),
                    "antiEcm": to_int(it.get("AntiECM")),
                }
            cat_list.append(entry)
        parts_by_cat[cat] = cat_list

    catalog = {
        "version": "1.0.0",
        "game": "Armored Core 4",
        "parts": parts_by_cat,
        "presets": presets,
        "palettes": list(palettes.values()),
        "motions": motions_meta,
        "acSounds": ac_sound_rows,
    }
    with open(os.path.join(OUT_ASSETS, "catalog.json"), "w", encoding="utf-8") as f:
        json.dump(catalog, f, ensure_ascii=False, indent=2)

    dt = time.time() - t0
    print(f"[5/5] DONE in {dt:.1f}s! Part categories={len(parts_by_cat)}, total parts={sum(len(v) for v in parts_by_cat.values())}, presets={len(presets)}, palettes={len(palettes)}")


if __name__ == "__main__":
    main()
