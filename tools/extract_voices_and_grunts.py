import io
import json
import os
import struct
import sys
import wave
import glob
import numpy as np
from PIL import Image

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ASSETS_DIR = os.path.join(REPO_ROOT, "Assets")
USRDIR = r"C:\Users\1985k\Desktop\AC4\PS3_GAME\USRDIR"

sys.path.insert(0, os.path.dirname(__file__))
import export_ac4_pack as eap


CURATED_VOICES = {
    "combat_start": [
        (8000000, "Commencing mission."),
        (8000010, "Commencing mission now."),
        (1600000, "Now commencing mission."),
        (233, "Let's begin!"),
        (510102, "Here we go!"),
    ],
    "enemy_next": [
        (1700000, "Enemy Next confirmed."),
        (900520, "Enemy Nexts identified."),
        (900511, "Both enemy Nexts are headed this way!"),
        (2200020, "Enemy craft confirmed! It's a new-type Next!"),
        (8000690, "Incoming message from enemy Next."),
    ],
    "ace_squadron": [
        (900510, "Enemy reinforcements? Is that a Next?! No, two!!"),
        (510100, "Anatolia's mercenary... You're that Raven."),
        (800530, "This is the Raven hero?"),
        (441, "I see Ravens are not to be underestimated."),
        (3100120, "Raven..."),
    ],
    "enemy_grunt": [
        (700500, "Normal activation confirmed."),
        (700510, "Further Normal activation confirmed."),
        (100502, "We're probably looking at flight-capable Normals."),
        (8000040, "Enemy reinforcements confirmed."),
        (8000020, "Target squad confirmed. Eliminate them."),
        (900501, "It's a mixed battalion of Normals and combat choppers."),
    ],
    "missile_alert": [
        (800120, "Enemy missile launch confirmed!"),
        (3000090, "Enemy missiles fired."),
        (300070, "Massive enemy missile barrage."),
    ],
    "pa_weak": [
        (8000260, "Primal Armor weakened!"),
        (1600060, "Your Primal Armor has been weakened."),
    ],
    "pa_down": [
        (8000270, "Primal Armor failure!"),
        (1600070, "Primal Armor failure!"),
    ],
    "ap_50": [
        (8000280, "AP is down 50%!"),
        (8000340, "Craft damage at 50% of tolerances."),
        (8000061, "You're taking too much fire."),
    ],
    "ap_30": [
        (8000290, "AP is down 70%!"),
        (8000310, "Damage to your craft is spreading!"),
        (8000530, "You've taken massive damage!"),
    ],
    "ap_10": [
        (8000300, "AP down to 10%!"),
        (8000360, "Craft damage 90%! You can't take any more!"),
        (8000370, "Pull out!"),
    ],
    "emp_hack": [
        (1300061, "The enemy has engaged ECM, as our reports predicted."),
        (300030, "Heat from the explosions is throwing enemy missiles off kilter!"),
        (1300081, "Your radar is back on line."),
        (8000700, "Intercepted enemy communiqué."),
    ],
    "assault_armor": [
        (400073, "All Primal Armor in the blast radius are temporarily neutralized. Be careful!"),
        (1900101, "Engage Primal Armor!"),
    ],
    "overed_boost": [
        (2000351, "Overboost engaged--it's fast!"),
    ],
    "kill_next": [
        (8000710, "Enemy Next destroyed."),
        (8000720, "Enemy Next destruction confirmed."),
        (300006, "Enemy Next has ceased all activity."),
        (3000110, "New-type enemy Next destroyed!"),
    ],
    "kill_grunt": [
        (900040, "Enemy Normal destroyed."),
        (1300030, "Target destroyed."),
        (900050, "Objective destroyed."),
        (8000050, "All enemy targets terminated."),
    ],
    "friendly_fire": [
        (8000570, "That's an ally unit! Hold your fire!"),
    ],
}

GRUNT_SPECS = [
    {
        "id": "e0010",
        "mission": "m040",
        "name": "GA Standard Normal",
        "role": "biped",
        "moveKind": "ground",
        "hp": 420.0,
        "speed": 42.0,
        "engageRange": 1150.0,
        "fireRate": 1.65,
        "missileRate": 9.5,
        "damage": 14.0,
    },
    {
        "id": "e0020",
        "mission": "m020",
        "name": "BFF Hover Normal",
        "role": "hover",
        "moveKind": "hover",
        "hp": 360.0,
        "speed": 58.0,
        "engageRange": 1300.0,
        "fireRate": 1.9,
        "missileRate": 0.0,
        "damage": 12.0,
    },
    {
        "id": "e0040",
        "mission": "m010",
        "name": "Flight Assault Normal",
        "role": "flyer",
        "moveKind": "air",
        "hp": 390.0,
        "speed": 72.0,
        "engageRange": 1500.0,
        "fireRate": 2.1,
        "missileRate": 8.0,
        "damage": 13.0,
    },
    {
        "id": "e0080",
        "mission": "m270",
        "name": "Heavy Tread MT",
        "role": "tread",
        "moveKind": "ground",
        "hp": 720.0,
        "speed": 26.0,
        "engageRange": 1650.0,
        "fireRate": 0.85,
        "missileRate": 7.5,
        "damage": 28.0,
    },
    {
        "id": "e3010",
        "mission": "m100",
        "name": "Artillery Cannon Normal",
        "role": "artillery",
        "moveKind": "ground",
        "hp": 640.0,
        "speed": 30.0,
        "engageRange": 1950.0,
        "fireRate": 0.95,
        "missileRate": 8.5,
        "damage": 24.0,
    },
    {
        "id": "e3050",
        "mission": "m080",
        "name": "Light Recon MT",
        "role": "recon",
        "moveKind": "ground",
        "hp": 250.0,
        "speed": 52.0,
        "engageRange": 950.0,
        "fireRate": 2.4,
        "missileRate": 0.0,
        "damage": 9.5,
    },
    {
        "id": "e3120",
        "mission": "m020",
        "name": "Quadruped Sniper Normal",
        "role": "quad",
        "moveKind": "ground",
        "hp": 490.0,
        "speed": 36.0,
        "engageRange": 2100.0,
        "fireRate": 0.65,
        "missileRate": 0.0,
        "damage": 38.0,
    },
]


def convert_riff_to_mono_22k(riff_bytes, out_wav):
    with wave.open(io.BytesIO(riff_bytes), "rb") as wf:
        ch = wf.getnchannels()
        sw = wf.getsampwidth()
        sr = wf.getframerate()
        nf = wf.getnframes()
        raw = wf.readframes(nf)

    if sw != 2:
        return 0.0
    pcm = np.frombuffer(raw, dtype="<i2").astype(np.float32)
    if ch > 1:
        pcm = pcm.reshape(-1, ch).mean(axis=1)

    target_sr = 22050
    if sr != target_sr and len(pcm) > 4:
        new_len = max(1, int(round(len(pcm) * target_sr / float(sr))))
        x_old = np.linspace(0.0, 1.0, len(pcm), endpoint=False)
        x_new = np.linspace(0.0, 1.0, new_len, endpoint=False)
        pcm = np.interp(x_new, x_old, pcm)
    else:
        target_sr = sr

    peak = float(np.max(np.abs(pcm))) if len(pcm) > 0 else 0.0
    if peak > 1.0:
        pcm = pcm * min(1.8, (32767.0 * 0.88) / peak)
    out_i16 = np.clip(np.round(pcm), -32768, 32767).astype("<i2")

    with wave.open(out_wav, "wb") as owf:
        owf.setnchannels(1)
        owf.setsampwidth(2)
        owf.setframerate(target_sr)
        owf.writeframes(out_i16.tobytes())
    return len(out_i16) / float(target_sr)


def extract_voices():
    out_dir = os.path.join(ASSETS_DIR, "voices")
    os.makedirs(out_dir, exist_ok=True)
    msb = open(os.path.join(USRDIR, "sound", "voice_us.msb"), "rb").read()
    mwb = open(os.path.join(USRDIR, "sound", "voice_us.mwb"), "rb").read()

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

    out_map = {"categories": {}}
    exported_files = set()
    for cat, items in CURATED_VOICES.items():
        cat_list = []
        for cue_id, text in items:
            ti = cue_to_ti.get(cue_id)
            if not ti or ti >= cnt_mwb:
                print(f"WARNING: voice cue {cue_id} not found in MSB!")
                continue
            fl, sz, off = struct.unpack_from(">3I", mwb, 0x20 + ti * 12)
            chunk = mwb[off : off + sz]
            if chunk[:4] != b"RIFF":
                print(f"WARNING: voice cue {cue_id} track {ti} is not RIFF!")
                continue
            fname = f"v_{cue_id}.wav"
            dur = convert_riff_to_mono_22k(chunk, os.path.join(out_dir, fname))
            exported_files.add(fname)
            cat_list.append({"cue": cue_id, "file": fname, "text": text, "dur": round(dur, 2)})
        out_map["categories"][cat] = cat_list

    with open(os.path.join(ASSETS_DIR, "voice_map.json"), "w", encoding="utf-8") as f:
        json.dump(out_map, f, indent=2)
    print(f"Voices extracted: {len(exported_files)} WAVs across {len(out_map['categories'])} categories.")


def load_world_files(wm):
    wdir = os.path.join(USRDIR, "bind/eu/world")
    p0 = os.path.join(wdir, f"{wm}_world.000")
    d0 = eap.unpack_part_archive(p0)
    hdr = next(iter(d0.values()))
    cnt = struct.unpack_from(">I", hdr, 0)[0]
    segs = {}
    idx = 1
    while True:
        pi = os.path.join(wdir, f"{wm}_world.{idx:03d}")
        if not os.path.exists(pi):
            break
        di = eap.unpack_part_archive(pi)
        segs[idx] = di["raw"] if "raw" in di else next(iter(di.values()))
        idx += 1
    files = {}
    for ei in range(cnt):
        o = 0x50 + ei * 0x50
        if o + 0x50 > len(hdr):
            break
        nm = hdr[o : o + 0x40].split(b"\x00")[0].decode("shift_jis", errors="replace").strip()
        seg_idx, sec_off, _, exact_sz = struct.unpack_from(">4I", hdr, o + 0x40)
        blob = segs.get(seg_idx, b"")
        off = sec_off * 16
        if nm and off + exact_sz <= len(blob):
            files[nm.lower()] = blob[off : off + exact_sz]
    return files


def read_u16_str(f):
    n = struct.unpack("<H", f.read(2))[0]
    return f.read(n).decode("utf-8", errors="replace")


def write_bin_str(buf, s):
    b = s.encode("utf-8")
    buf.extend(struct.pack("<H", len(b)))
    buf.extend(b)


def inspect_exported_acmesh(path):
    with open(path, "rb") as f:
        assert f.read(4) == b"AC4M"
        ver, bcnt = struct.unpack("<ii", f.read(8))
        for _ in range(bcnt):
            _ = read_u16_str(f)
            f.read(16)
        scnt = struct.unpack("<i", f.read(4))[0]
        tex_refs = set()
        min_y, max_y, max_r = 1e9, -1e9, 0.0
        for _ in range(scnt):
            f.read(4)
            _ = read_u16_str(f)
            tp = read_u16_str(f)
            if tp:
                tex_refs.add(tp)
            f.read(1)
            vc, tc = struct.unpack("<ii", f.read(8))
            vb = f.read(vc * 32)
            for vi in range(vc):
                px, py, pz = struct.unpack_from("<3f", vb, vi * 32)
                if py < min_y: min_y = py
                if py > max_y: max_y = py
                r = (px * px + pz * pz) ** 0.5
                if r > max_r: max_r = r
            f.read(tc * 4)
        dcnt = struct.unpack("<i", f.read(4))[0]
        dummies = []
        for _ in range(dcnt):
            rid, sid, pb, px, py, pz, dx, dy, dz = struct.unpack("<3i6f", f.read(36))
            dummies.append((rid, sid, pb, [round(px, 3), round(py, 3), round(pz, 3)], [round(dx, 3), round(dy, 3), round(dz, 3)]))
    return sorted(tex_refs), round(max_y - min_y, 2), round(max_r, 2), dummies


def extract_grunts():
    mesh_dir = os.path.join(ASSETS_DIR, "meshes")
    tex_dir = os.path.join(ASSETS_DIR, "textures")
    os.makedirs(mesh_dir, exist_ok=True)
    os.makedirs(tex_dir, exist_ok=True)

    world_cache = {}
    catalog = []
    anim_clips = {}

    for spec in GRUNT_SPECS:
        eid = spec["id"]
        wm = spec["mission"]
        if wm not in world_cache:
            world_cache[wm] = load_world_files(wm)
        wf = world_cache[wm]

        mdl_bytes = wf[f"model\\ene\\{eid}\\ap2\\{eid}.mdl"]
        idle_ani = wf.get(f"model\\ene\\{eid}\\mi2\\a00_000.ani")
        out_mesh = os.path.join(mesh_dir, f"{eid}.acmesh")
        assert eap.export_mdl4_acmesh(mdl_bytes, out_mesh, tex_lookup_prefix="", ani_bytes=idle_ani), f"Failed {eid}"

        tex_refs, height, radius, dummies = inspect_exported_acmesh(out_mesh)

        # Collect all TPF files under this enemy
        tpf_by_stem = {}
        for k, v in wf.items():
            if k.startswith(f"model\\ene\\{eid}\\tex\\") and k.endswith(".tpf"):
                stem = os.path.basename(k)[:-4].lower()
                tpf_by_stem[stem] = v

        # Decode diffuse + normal for each referenced tex_prefix
        missing_tex = []
        for tref in tex_refs:
            base_bytes = tpf_by_stem.get(tref)
            norm_bytes = tpf_by_stem.get(f"{tref}_n")
            base_arr = eap.decode_tpf_rgba(base_bytes) if base_bytes else None
            norm_arr = eap.decode_tpf_rgba(norm_bytes) if norm_bytes else None
            if base_arr is None:
                missing_tex.append(tref)
                continue
            # Preserve enemy authentic colors cleanly (no _c mask) + add emissive sensor accents if _l exists
            eap.build_part_textures(tref, base_arr, None, norm_arr, tex_dir)

        if missing_tex:
            print(f"WARNING: {eid} missing TPFs for tex_refs={missing_tex}, available={sorted(tpf_by_stem)}")

        # Export idle (0), move (1), boost (2), fall (3) animation clips cleanly
        ani_candidates = {
            0: ["a00_000.ani"],
            1: ["a00_010.ani", "a00_008.ani", "a00_012.ani", "a00_002.ani", "a00_033.ani"],
            2: ["a00_036.ani", "a00_035.ani", "a00_034.ani", "a00_002.ani", "a00_000.ani"],
            3: ["a00_037.ani", "a00_051.ani", "a00_000.ani"],
        }
        exported_clip_ids = []
        for cid, cands in ani_candidates.items():
            for anm in cands:
                ab = wf.get(f"model\\ene\\{eid}\\mi2\\{anm}")
                if ab:
                    dec = eap.decode_ani_clip(ab)
                    if dec:
                        anim_clips[f"{eid}:{cid}"] = (cid, dec)
                        exported_clip_ids.append(cid)
                        break

        muzzles = [d for d in dummies if d[0] in (101, 102, 103, 104)]
        missiles = [d for d in dummies if d[0] in (111, 112)]
        thrusters = [d for d in dummies if d[0] in (31, 32, 33, 34, 51, 53)]
        catalog.append({
            **spec,
            "meshId": eid,
            "height": height,
            "radius": radius,
            "muzzles": muzzles[:4],
            "missiles": missiles[:4],
            "thrusters": thrusters[:4],
            "animIds": exported_clip_ids,
        })
        print(f"Grunt {eid}: H={height}m R={radius}m texRefs={tex_refs} muzzles={len(muzzles)} missiles={len(missiles)} anis={exported_clip_ids}")

    # Write Assets/grunt_anims.bin using AC4G magic (identical layout to AC4A / AC4P)
    buf = bytearray()
    buf.extend(b"AC4G")
    buf.extend(struct.pack("<ii", 1, len(anim_clips)))
    for key, (cid, dec) in anim_clips.items():
        write_bin_str(buf, key)
        bones = dec["bones"]
        buf.extend(struct.pack("<iifi", cid, dec["frameCount"], float(dec["fps"]), len(bones)))
        for bn, par, rp, rq, has_anim, samples in bones:
            write_bin_str(buf, bn)
            buf.extend(struct.pack("<i3f4fBi", par, rp[0], rp[1], rp[2], rq[0], rq[1], rq[2], rq[3], 1 if has_anim else 0, len(samples)))
            for up, uq in samples:
                buf.extend(struct.pack("<7f", up[0], up[1], up[2], uq[0], uq[1], uq[2], uq[3]))
    with open(os.path.join(ASSETS_DIR, "grunt_anims.bin"), "wb") as f:
        f.write(buf)

    with open(os.path.join(ASSETS_DIR, "grunt_catalog.json"), "w", encoding="utf-8") as f:
        json.dump(catalog, f, indent=2)
    print(f"Grunts extracted: {len(catalog)} units, {len(anim_clips)} clips written to grunt_anims.bin ({len(buf)//1024} KB).")


if __name__ == "__main__":
    extract_voices()
    extract_grunts()
