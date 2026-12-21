import os
import sys
import shutil
from PIL import Image

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ASSETS_DIR = os.path.join(REPO_ROOT, "Assets")
AC4FA_USR = r"C:\Users\1985k\Desktop\AC4FA\PS3_GAME\USRDIR"

sys.path.insert(0, os.path.dirname(__file__))
import extract_ac4fa_afs as eaf


def export_cradle():
    tex_dir = os.path.join(ASSETS_DIR, "textures")
    mesh_dir = os.path.join(ASSETS_DIR, "meshes")
    os.makedirs(tex_dir, exist_ok=True)
    os.makedirs(mesh_dir, exist_ok=True)
    exported = set(os.listdir(tex_dir))

    o6500_t = os.path.join(AC4FA_USR, "model", "obj", "o6500", "o6500_t.bnd")
    if os.path.exists(o6500_t):
        for eid, nm, blob in eaf.unpack_bnd3_ac4fa(o6500_t):
            if nm.lower().endswith(".tpf") or blob[:4] == b"TPF\x00":
                eaf.decode_flver0_tpf(blob, nm, "af_o6500_", exported)

    eaf.TEX_FALLBACK_PARENT["o6515"] = "o6500"
    results = {}
    for oid in ["o6500", "o6515"]:
        mp = os.path.join(AC4FA_USR, "model", "obj", oid, f"{oid}_m.bnd")
        if not os.path.exists(mp):
            continue
        for eid, nm, blob in eaf.unpack_bnd3_ac4fa(mp):
            if blob[:6] == b"FLVER\x00":
                out_p = os.path.join(mesh_dir, f"af_{oid}.acmesh")
                meta = eaf.convert_flver0_to_acmesh(oid, blob, f"af_{oid}_", exported, out_p)
                if meta:
                    results[oid] = meta
                    print(f"Exported af_{oid}.acmesh: bbox={meta['bbox']} tris={meta['tris']} subs={meta['submeshCount']}")
                break
    return results


def export_emblems():
    emb_dir = os.path.join(ASSETS_DIR, "emblems")
    os.makedirs(emb_dir, exist_ok=True)
    dcb = os.path.join(AC4FA_USR, "model", "decal", "dc0000", "dc0000_t.bnd")
    if not os.path.exists(dcb):
        print("No dc0000_t.bnd found")
        return 0
    orig_dir = eaf.ASSETS_DIR
    tmp_root = os.path.join(ASSETS_DIR, "_tmp_emb")
    os.makedirs(os.path.join(tmp_root, "textures"), exist_ok=True)
    eaf.ASSETS_DIR = tmp_root
    seen = set()
    for eid, nm, blob in eaf.unpack_bnd3_ac4fa(dcb):
        if (nm.lower().endswith(".tpf") or blob[:4] == b"TPF\x00") and "_n." not in nm.lower():
            try:
                eaf.decode_flver0_tpf(blob, nm, "", seen)
            except Exception as ex:
                print(f"  decal decode err {nm}: {ex}")
    eaf.ASSETS_DIR = orig_dir
    saved = 0
    src_t = os.path.join(tmp_root, "textures")
    if os.path.isdir(src_t):
        for fn in sorted(os.listdir(src_t)):
            if fn.endswith("_diff.png"):
                dst = os.path.join(emb_dir, fn.replace("_diff.png", ".png"))
                Image.open(os.path.join(src_t, fn)).save(dst)
                saved += 1
    shutil.rmtree(tmp_root, ignore_errors=True)
    print(f"Exported {saved} AC4FA emblem/decal PNG(s) to {emb_dir}")
    return saved


def ensure_bgm_dir():
    bgm_dir = os.path.join(ASSETS_DIR, "bgm")
    os.makedirs(bgm_dir, exist_ok=True)
    readme = os.path.join(bgm_dir, "README.txt")
    with open(readme, "w", encoding="utf-8") as f:
        f.write(
            "AC4 / AC4FA Dynamic Music (BGM) Folder\n"
            "======================================\n"
            "Drop .wav, .ogg, or .mp3 tracks in this folder named by state (optional prefixes):\n"
            "  title.*      - Main Menu / Garage\n"
            "  idle.*       - Patrol / Calm\n"
            "  combat.*     - Standard combat / dogfight\n"
            "  next_duel.*  - Enemy NEXT / Named Lynx / Order Match\n"
            "  boss_af.*    - Arms Fort boss battle\n"
            "  critical.*   - Low AP (<25%)\n"
            "Any other .wav/.ogg/.mp3 files placed here will be rotated in during combat.\n\n"
            "Note: PS3 AC4FA bgm.mwb contains Sony ATRAC3plus RIFF streams (fmt 0xFFFE).\n"
            "Convert them with vgmstream-cli or ffmpeg to .wav/.ogg and drop them here.\n"
        )
    print(f"Ready: {bgm_dir}")


if __name__ == "__main__":
    export_cradle()
    export_emblems()
    ensure_bgm_dir()
