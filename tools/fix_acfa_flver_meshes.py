import math
import os
import re
import struct
import zlib

ACFA_AC_DIR = r"C:\Users\1985k\Desktop\AC4FA\PS3_GAME\USRDIR\bind\model\ac"
ASSETS_DIRS = [
    r"C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option\BepInEx\plugins\ArmoredCore4NO\Assets",
    r"C:\Users\1985k\Desktop\ArmoredCore4NO\Assets",
]


def unpack_bnd3(data):
    if len(data) < 0x20 or data[:4] != b"BND3":
        return []
    fmt = data[0x0C]
    cnt = struct.unpack_from(">I", data, 0x10)[0]
    ents = []
    for i in range(cnt):
        if fmt == 0x24:
            flags, sz, off, noff, usz = struct.unpack_from(">5I", data, 0x20 + i * 20)
        elif fmt == 0x26:
            flags, sz, off, eid, noff, usz = struct.unpack_from(">6I", data, 0x20 + i * 24)
        elif fmt in (0x74, 0x70, 0xE0):
            flags, sz, off, eid, noff = struct.unpack_from(">5I", data, 0x20 + i * 20)
        elif fmt == 0xE4:
            flags, sz, off, eid, noff, usz = struct.unpack_from(">6I", data, 0x20 + i * 24)
        else:
            flags, sz, off = struct.unpack_from(">3I", data, 0x20 + i * 12)
            noff = 0
        nm = data[noff:data.find(b"\x00", noff)].decode("shift_jis", errors="replace") if noff else f"entry_{i}"
        blob = data[off : off + sz]
        if len(blob) >= 2 and blob[:2] == b"\x78\x9c":
            try:
                blob = zlib.decompress(blob)
            except Exception:
                pass
        ents.append((nm, blob))
    return ents


def rstr(b, off):
    if off <= 0 or off >= len(b):
        return ""
    end = b.find(b"\x00", off)
    if end < 0:
        end = len(b)
    return b[off:end].decode("shift_jis", errors="replace")


def _mat3_mul(A, B):
    return [
        [A[r][0] * B[0][c] + A[r][1] * B[1][c] + A[r][2] * B[2][c] for c in range(3)]
        for r in range(3)
    ]


def ac4_yzx_to_unity_quat(rx_a, ry_a, rz_a):
    """Convert AC4/ACFA .ani & FLVER0 Euler angles (Y*Z*X order) to Unity Quaternion via S=diag(-1,1,-1)."""
    cx, sx = math.cos(rx_a), math.sin(rx_a)
    cy, sy = math.cos(ry_a), math.sin(ry_a)
    cz, sz = math.cos(rz_a), math.sin(rz_a)
    Rx = [[1.0, 0.0, 0.0], [0.0, cx, -sx], [0.0, sx, cx]]
    Ry = [[cy, 0.0, sy], [0.0, 1.0, 0.0], [-sy, 0.0, cy]]
    Rz = [[cz, -sz, 0.0], [sz, cz, 0.0], [0.0, 0.0, 1.0]]
    R = _mat3_mul(_mat3_mul(Ry, Rz), Rx)
    # Conjugate by S = diag(-1, 1, -1): flips signs of (0,1), (1,0), (1,2), (2,1)
    M = [
        [R[0][0], -R[0][1], R[0][2]],
        [-R[1][0], R[1][1], -R[1][2]],
        [R[2][0], -R[2][1], R[2][2]],
    ]
    tr = M[0][0] + M[1][1] + M[2][2]
    if tr > 0.0:
        s = math.sqrt(tr + 1.0) * 2.0
        qw = 0.25 * s
        qx = (M[2][1] - M[1][2]) / s
        qy = (M[0][2] - M[2][0]) / s
        qz = (M[1][0] - M[0][1]) / s
    elif M[0][0] > M[1][1] and M[0][0] > M[2][2]:
        s = math.sqrt(1.0 + M[0][0] - M[1][1] - M[2][2]) * 2.0
        qw = (M[2][1] - M[1][2]) / s
        qx = 0.25 * s
        qy = (M[0][1] + M[1][0]) / s
        qz = (M[0][2] + M[2][0]) / s
    elif M[1][1] > M[2][2]:
        s = math.sqrt(1.0 + M[1][1] - M[0][0] - M[2][2]) * 2.0
        qw = (M[0][2] - M[2][0]) / s
        qx = (M[0][1] + M[1][0]) / s
        qy = 0.25 * s
        qz = (M[1][2] + M[2][1]) / s
    else:
        s = math.sqrt(1.0 + M[2][2] - M[0][0] - M[1][1]) * 2.0
        qw = (M[1][0] - M[0][1]) / s
        qx = (M[0][2] + M[2][0]) / s
        qy = (M[1][2] + M[2][1]) / s
        qz = 0.25 * s
    l = math.sqrt(qx * qx + qy * qy + qz * qz + qw * qw)
    if l < 1e-8:
        return (0.0, 0.0, 0.0, 1.0)
    return (qx / l, qy / l, qz / l, qw / l)


def is_broken_acmesh(path, tex_files):
    if not os.path.exists(path):
        return True
    try:
        with open(path, "rb") as f:
            if f.read(4) != b"AC4M":
                return True
            ver = struct.unpack("<i", f.read(4))[0]
            if ver < 3:
                return True
            bcnt = struct.unpack("<i", f.read(4))[0]
            for _ in range(bcnt):
                n = struct.unpack("<H", f.read(2))[0]
                f.seek(n + 32, 1)
            scnt = struct.unpack("<i", f.read(4))[0]
            if scnt == 0:
                return True
            for _ in range(scnt):
                f.seek(4, 1)
                mn = struct.unpack("<H", f.read(2))[0]
                f.seek(mn, 1)
                tn = struct.unpack("<H", f.read(2))[0]
                tp = f.read(tn).decode("utf-8", errors="replace")
                if tp in ("flver", "er", "ver", "") or any(ord(c) < 32 for c in tp):
                    return True
                if (tp.lower() + "_diff.png") not in tex_files:
                    return True
                f.read(1)
                vc, tc = struct.unpack("<ii", f.read(8))
                f.seek(vc * 32 + tc * 4, 1)
        return False
    except Exception:
        return True


def resolve_tex_prefix(mesh_id, mname, mtd, tgas, tex_files):
    # Prefer diffuse tga (not ending in _s, _n, _d, _m, _mask)
    cands = []
    for t in tgas:
        stem = t.lower()
        if not stem.endswith(("_s", "_n", "_d", "_m", "_mask")):
            cands.append(stem)
    for t in tgas:
        stem = t.lower()
        if stem not in cands:
            cands.append(stem)
    if mname:
        cands.append(mname.lower())
    cands.append(mesh_id.lower())
    if mesh_id.lower().startswith("hr"):
        cands.append("hl" + mesh_id[2:].lower())
    elif mesh_id.lower().startswith("br"):
        cands.append("bl" + mesh_id[2:].lower())

    sub_pref = ""
    for pfx in ("sub_arm_", "sub_core_", "sub_leg_", "sub_head_"):
        if mesh_id.lower().startswith(pfx):
            sub_pref = pfx
            cands.append(mesh_id.lower()[len(pfx):])
            break

    expanded = []
    for c in cands:
        if sub_pref and not c.startswith(sub_pref):
            expanded.append(sub_pref + c)
        expanded.append(c)

    for c in expanded:
        if (c + "_diff.png") in tex_files:
            return c
    for c in expanded:
        if (c + "_01_diff.png") in tex_files:
            return c + "_01"
    return expanded[0] if expanded else mesh_id.lower()


def convert_flver0_to_acmesh(b, mesh_id, out_path, tex_files):
    if len(b) < 0x80 or b[:5] != b"FLVER":
        return False
    ver, doff, dsz, dc, mc, bc, mshc, vbc = struct.unpack_from(">8I", b, 8)
    if ver not in (0x12, 0x14) or mshc == 0:
        return False

    # 1. Dummies (0x40 bytes each at 0x80)
    dummies = []
    off = 0x80
    for _ in range(dc):
        p = struct.unpack_from(">3f", b, off)
        b0, b1, b2, b3 = struct.unpack_from(">4B", b, off + 12)
        d = struct.unpack_from(">3f", b, off + 16)
        pb = struct.unpack_from(">h", b, off + 0x1E)[0]
        ref_id = b1 if b1 != 0 else b2
        sub_id = b2 if b1 != 0 else b3
        dl = math.sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]) or 1.0
        dummies.append((
            ref_id, sub_id, pb,
            (-p[0], p[1], -p[2]),
            (-d[0] / dl, d[1] / dl, -d[2] / dl),
        ))
        off += 0x40

    # 2. Materials (0x20 bytes each)
    materials = []
    for _ in range(mc):
        noff, moff, u08, u0c = struct.unpack_from(">4I", b, off)
        mname = rstr(b, noff)
        mtd = rstr(b, moff)
        chunk = b[u08:u0c] if 0 < u08 < u0c <= len(b) else b""
        tgas = [t.decode("ascii", errors="replace") for t in re.findall(rb"([A-Za-z0-9_.-]+)\.tga", chunk)]
        is_emblem = "emblem" in mtd.lower() or mname.lower() == "im9999" or (tgas == ["im9999"])
        tex_key = resolve_tex_prefix(mesh_id, mname, mtd, tgas, tex_files)
        ablend = 1 if ("alpha" in mtd.lower() or is_emblem) else 0
        materials.append((mname or "mat0", tex_key, ablend, is_emblem))
        off += 0x20

    # 3. Bones (0x80 bytes each)
    bones = []
    for _ in range(bc):
        pos = struct.unpack_from(">3f", b, off)
        noff = struct.unpack_from(">I", b, off + 0x0C)[0]
        rot = struct.unpack_from(">3f", b, off + 0x10)
        par = struct.unpack_from(">h", b, off + 0x1C)[0]
        bn = rstr(b, noff)
        rq = ac4_yzx_to_unity_quat(*rot)
        bones.append((bn, par, (-pos[0], pos[1], -pos[2]), rq))
        off += 0x80
    if bc == 0:
        bones.append(("root", -1, (0.0, 0.0, 0.0), (0.0, 0.0, 0.0, 1.0)))
        bc = 1

    # 4. Meshes (0x64 bytes each)
    submeshes = []
    for mi in range(mshc):
        if off + 0x64 > len(b):
            break
        dyn, mat_i = b[off], b[off + 1]
        icnt, vcnt = struct.unpack_from(">2I", b, off + 4)
        def_b = struct.unpack_from(">h", b, off + 0x0C)[0]
        bmap = struct.unpack_from(">28h", b, off + 0x0E)
        ibs, ibo, vbs, vbo, loff = struct.unpack_from(">5I", b, off + 0x48)
        off += 0x64

        if vcnt == 0 or icnt < 3:
            continue
        mname, tex_key, ablend, is_emblem = materials[mat_i] if 0 <= mat_i < len(materials) else ("mat0", mesh_id.lower(), 0, False)
        if is_emblem and ("im9999_diff.png" not in tex_files):
            continue

        stride = vbs // vcnt
        if stride < 24:
            continue
        uv_off = 20 if stride == 24 else 24

        vb = b[doff + vbo : doff + vbo + vbs]
        ib = b[doff + ibo : doff + ibo + ibs]

        verts = []
        v_bone = []
        fb_bone = def_b if 0 <= def_b < bc else 0
        for vi in range(vcnt):
            vo = vi * stride
            x, y, z = struct.unpack_from(">3f", vb, vo)
            bi_loc = vb[vo + 12]
            nz, ny, nx = struct.unpack_from("3b", vb, vo + 13)
            u_s, v_s = struct.unpack_from(">2h", vb, vo + uv_off)
            fnx, fny, fnz = float(-nx), float(ny), float(-nz)
            nl = math.sqrt(fnx * fnx + fny * fny + fnz * fnz) or 1.0
            verts.append((-x, y, -z, fnx / nl, fny / nl, fnz / nl, u_s / 2048.0, 1.0 - (v_s / 2048.0)))
            real_b = bmap[bi_loc] if 0 <= bi_loc < 28 else fb_bone
            v_bone.append(real_b if 0 <= real_b < bc else fb_bone)

        tris_by_bone = {}
        idx_cnt = min(icnt, len(ib) // 2)
        idx_arr = struct.unpack_from(f">{idx_cnt}H", ib, 0)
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
                if i0 == i1 or i1 == i2 or i0 == i2 or i0 >= vcnt or i1 >= vcnt or i2 >= vcnt:
                    continue
                p0, p1, p2 = verts[i0], verts[i1], verts[i2]
                e1x, e1y, e1z = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
                e2x, e2y, e2z = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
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

    if not submeshes:
        return False

    def write_str(buf, s):
        sb = s.encode("utf-8")
        buf.extend(struct.pack("<H", len(sb)))
        buf.extend(sb)

    buf = bytearray()
    buf.extend(b"AC4M")
    buf.extend(struct.pack("<II", 3, len(bones)))
    for bn, par, rp, rq in bones:
        write_str(buf, bn)
        buf.extend(struct.pack("<i3f4f", par, rp[0], rp[1], rp[2], rq[0], rq[1], rq[2], rq[3]))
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


def _eval_hermite(v0, v1, t0_s, t1_s, s, dt):
    s2 = s * s
    s3 = s2 * s
    h00 = 2.0 * s3 - 3.0 * s2 + 1.0
    h10 = s3 - 2.0 * s2 + s
    h01 = -2.0 * s3 + 3.0 * s2
    h11 = s3 - s2
    return tuple(h00 * v0[i] + h10 * dt * t0_s[i] + h01 * v1[i] + h11 * dt * t1_s[i] for i in range(3))


def decode_ani_clip_yzx(ani_bytes):
    if len(ani_bytes) < 0x78:
        return None
    ver, _, nf, btoff, nb, fpool, sec2, n6, n7, tot, _, _ = struct.unpack_from(">12I", ani_bytes, 0)
    if ver != 0x20051014 or nb <= 0 or btoff + nb * 0xF4 > len(ani_bytes):
        return None
    farr = [struct.unpack_from(">3f", ani_bytes, fpool + i * 12) for i in range(max(0, (sec2 - fpool) // 12))]
    s2arr = [tuple(x / 1000.0 for x in struct.unpack_from(">3h", ani_bytes, sec2 + i * 6)) for i in range(n7)]

    bones_data = []
    for bi in range(nb):
        bo = btoff + bi * 0xF4
        no, tp, idx, u2, par, ch, ns, ps = struct.unpack_from(">IIHHhhhh", ani_bytes, bo)
        bn = rstr(ani_bytes, no)
        rest_pos = struct.unpack_from(">3f", ani_bytes, bo + 0x14)
        rest_rot = struct.unpack_from(">3f", ani_bytes, bo + 0x20)
        tptr = struct.unpack_from(">I", ani_bytes, bo + 0x38)[0]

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
                    keys.append((fr, pv, (0.0, 0.0, 0.0), (0.0, 0.0, 0.0), rv, rti_v, rto_v))
                elif flg == 1:
                    fr, pv_i, pi_i, po_i, ri, rti, rto = struct.unpack_from(">h6B", ani_bytes, koff + ki * 8)
                    pv = farr[pv_i] if pv_i < len(farr) else rest_pos
                    pi = farr[pi_i] if pi_i < len(farr) else (0.0, 0.0, 0.0)
                    po = farr[po_i] if po_i < len(farr) else (0.0, 0.0, 0.0)
                    rv = s2arr[ri] if ri < len(s2arr) else rest_rot
                    rti_v = s2arr[rti] if rti < len(s2arr) else (0.0, 0.0, 0.0)
                    rto_v = s2arr[rto] if rto < len(s2arr) else (0.0, 0.0, 0.0)
                    keys.append((fr, pv, pi, po, rv, rti_v, rto_v))
                elif flg == 2:
                    fr, pv_i, pi_i, po_i, ri, rti, rto, _ = struct.unpack_from(">h7H", ani_bytes, koff + ki * 16)
                    pv = farr[pv_i] if pv_i < len(farr) else rest_pos
                    pi = farr[pi_i] if pi_i < len(farr) else (0.0, 0.0, 0.0)
                    po = farr[po_i] if po_i < len(farr) else (0.0, 0.0, 0.0)
                    rv = s2arr[ri] if ri < len(s2arr) else rest_rot
                    rti_v = s2arr[rti] if rti < len(s2arr) else (0.0, 0.0, 0.0)
                    rto_v = s2arr[rto] if rto < len(s2arr) else (0.0, 0.0, 0.0)
                    keys.append((fr, pv, pi, po, rv, rti_v, rto_v))
            keys.sort(key=lambda x: x[0])

        samples = []
        if not keys:
            q = ac4_yzx_to_unity_quat(*rest_rot)
            up = (-rest_pos[0], rest_pos[1], -rest_pos[2])
            samples.append((up, q))
        else:
            for fr_i in range(nf + 1):
                if fr_i <= keys[0][0]:
                    pos_ac, rot_ac = keys[0][1], keys[0][4]
                elif fr_i >= keys[-1][0]:
                    pos_ac, rot_ac = keys[-1][1], keys[-1][4]
                else:
                    idx_seg = 0
                    for j in range(len(keys) - 1):
                        if keys[j][0] <= fr_i <= keys[j + 1][0]:
                            idx_seg = j
                            break
                    k0, k1 = keys[idx_seg], keys[idx_seg + 1]
                    dt = float(max(1, k1[0] - k0[0]))
                    s = (fr_i - k0[0]) / dt
                    pos_ac = _eval_hermite(k0[1], k1[1], k0[3], k1[2], s, dt)
                    rot_ac = _eval_hermite(k0[4], k1[4], k0[6], k1[5], s, dt)
                up = (-pos_ac[0], pos_ac[1], -pos_ac[2])
                uq = ac4_yzx_to_unity_quat(*rot_ac)
                samples.append((up, uq))
        bones_data.append((bn, par, (-rest_pos[0], rest_pos[1], -rest_pos[2]), ac4_yzx_to_unity_quat(*rest_rot), len(keys) > 0, samples))

    return {"frameCount": nf, "fps": 30.0, "bones": bones_data}


def rebuild_part_anims():
    ani_by_part_clip = {}
    for fn in sorted(os.listdir(ACFA_AC_DIR)):
        if not fn.endswith(".bnd"):
            continue
        for nm, blob in unpack_bnd3(open(os.path.join(ACFA_AC_DIR, fn), "rb").read()):
            if not nm.endswith("_a.bnd") or blob[:4] != b"BND3":
                continue
            mid = nm[:-6].lower()
            for sn, sd in unpack_bnd3(blob):
                if sn.lower().endswith(".ani"):
                    cn = os.path.basename(sn).lower()[:-4]
                    ani_by_part_clip[(mid, cn)] = sd

    ref_pbin = None
    for assets in ASSETS_DIRS:
        p = os.path.join(assets, "part_anims.bin")
        if os.path.exists(p):
            ref_pbin = p
            break
    if not ref_pbin:
        return

    raw = open(ref_pbin, "rb").read()
    magic, ver, cnt = struct.unpack_from("<4sII", raw, 0)
    if magic != b"AC4P":
        return

    def read_str(b, p):
        n = struct.unpack_from("<H", b, p)[0]
        return b[p + 2 : p + 2 + n].decode("utf-8", "replace"), p + 2 + n

    def write_str(buf, s):
        sb = s.encode("utf-8")
        buf.extend(struct.pack("<H", len(sb)))
        buf.extend(sb)

    out_buf = bytearray()
    out_buf.extend(struct.pack("<4sII", b"AC4P", ver, cnt))
    pos = 12
    rebuilt = 0
    for _ in range(cnt):
        cname, pos = read_str(raw, pos)
        cid, nf, fps, ntr = struct.unpack_from("<iifI", raw, pos)
        pos += 16
        existing_tracks_start = pos
        for _ in range(ntr):
            _, pos = read_str(raw, pos)
            pos += 4 + 12 + 16 + 1
            kfc, = struct.unpack_from("<I", raw, pos)
            pos += 4 + kfc * 28
        existing_tracks_bytes = raw[existing_tracks_start:pos]

        mid, cpart = cname.split(":", 1)
        ani_bytes = ani_by_part_clip.get((mid.lower(), cpart.lower()))
        dec = decode_ani_clip_yzx(ani_bytes) if ani_bytes else None
        if dec is not None:
            rebuilt += 1
            write_str(out_buf, cname)
            out_buf.extend(struct.pack("<iifI", cid, dec["frameCount"], dec["fps"], len(dec["bones"])))
            for bn, par, rp, rr, ha, samps in dec["bones"]:
                write_str(out_buf, bn)
                out_buf.extend(struct.pack("<i3f4fB", par, rp[0], rp[1], rp[2], rr[0], rr[1], rr[2], rr[3], 1 if ha else 0))
                out_buf.extend(struct.pack("<I", len(samps)))
                for up, uq in samps:
                    out_buf.extend(struct.pack("<3f4f", up[0], up[1], up[2], uq[0], uq[1], uq[2], uq[3]))
        else:
            write_str(out_buf, cname)
            out_buf.extend(struct.pack("<iifI", cid, nf, fps, ntr))
            out_buf.extend(existing_tracks_bytes)

    for assets in ASSETS_DIRS:
        if os.path.isdir(assets):
            with open(os.path.join(assets, "part_anims.bin"), "wb") as f:
                f.write(out_buf)
    print(f"Rebuilt part_anims.bin ({rebuilt}/{cnt} clips decoded with YZX) -> all Assets dirs")


def main():
    # Index all ACFA FLVER0 models (highest-LOD = largest FLVER inside each *_m.bnd)
    sub_prefix_map = {
        "sub_arm.bnd": "sub_arm_",
        "sub_core.bnd": "sub_core_",
        "sub_leg.bnd": "sub_leg_",
        "sub_head.bnd": "sub_head_",
    }
    flver_by_id = {}
    for fn in sorted(os.listdir(ACFA_AC_DIR)):
        if not fn.endswith(".bnd"):
            continue
        sub_pfx = sub_prefix_map.get(fn.lower(), "")
        for nm, blob in unpack_bnd3(open(os.path.join(ACFA_AC_DIR, fn), "rb").read()):
            if not nm.endswith("_m.bnd"):
                continue
            mid = sub_pfx + nm[:-6].lower()
            best = None
            for n2, b in unpack_bnd3(blob):
                if b[:5] == b"FLVER":
                    if best is None or len(b) > len(best):
                        best = b
            if best is not None:
                if mid not in flver_by_id or len(best) > len(flver_by_id[mid]):
                    flver_by_id[mid] = best

    print(f"Indexed {len(flver_by_id)} ACFA FLVER0 models.")
    for assets in ASSETS_DIRS:
        mesh_dir = os.path.join(assets, "meshes")
        tex_dir = os.path.join(assets, "textures")
        if not os.path.isdir(mesh_dir):
            continue
        tex_files = set(f.lower() for f in os.listdir(tex_dir)) if os.path.isdir(tex_dir) else set()
        fixed = 0
        failed = 0
        for mid, flv in flver_by_id.items():
            out_path = os.path.join(mesh_dir, f"{mid}.acmesh")
            if is_broken_acmesh(out_path, tex_files):
                if convert_flver0_to_acmesh(flv, mid, out_path, tex_files):
                    fixed += 1
                else:
                    failed += 1
        print(f"Assets {assets}: fixed={fixed}, failed={failed}")
    rebuild_part_anims()


if __name__ == "__main__":
    main()
