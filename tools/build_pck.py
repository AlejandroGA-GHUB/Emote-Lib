"""Build EmoteWheel.pck, a Godot 4 resource pack (format v3), from the repo.

- loc/<lang>/<table>.json -> EmoteWheel/localization/<lang>/<table>.json (the game merges mod text from there)
- packs/bundled.json      -> EmoteWheel/emotewheel.json (the bundled packs, in the same format other mods use; it can't
                             sit at the repo's top as emotewheel.json, where Windows would take it for EmoteWheel.json)
- packs/<pack>/**         -> EmoteWheel/packs/<pack>/** (the bundled packs' pictures; the build copies them in)

Usage: python -I build_pck.py <repo dir> <output .pck>
"""
import hashlib
import json
import os
import struct
import sys

MOD_ID = "EmoteWheel"
GODOT_VERSION = (4, 5, 0)
PACK_FORMAT = 3
FLAG_REL_FILEBASE = 2
ALIGN = 32


def pad(n, a):
    return (a - n % a) % a


def read(path, check_json=False):
    with open(path, "rb") as f:
        data = f.read()
    if check_json:
        json.loads(data.decode("utf-8"))  # fail the build on malformed JSON
    return data


def collect(repo):
    files = []
    loc = os.path.join(repo, "loc")
    for lang in sorted(os.listdir(loc)):
        lang_dir = os.path.join(loc, lang)
        if os.path.isdir(lang_dir):
            for name in sorted(n for n in os.listdir(lang_dir) if n.endswith(".json")):
                files.append((f"{MOD_ID}/localization/{lang}/{name}", read(os.path.join(lang_dir, name), True)))
    packs = os.path.join(repo, "packs")
    files.append((f"{MOD_ID}/emotewheel.json", read(os.path.join(packs, "bundled.json"), True)))
    for dirpath, dirnames, filenames in os.walk(packs):
        dirnames.sort()
        for name in sorted(filenames):
            if dirpath == packs:
                continue  # bundled.json, packed above
            path = os.path.join(dirpath, name)
            rel = os.path.relpath(path, packs).replace(os.sep, "/")
            files.append((f"{MOD_ID}/packs/{rel}", read(path, name.endswith(".json"))))
    return files


def build(repo, out_path):
    files = collect(repo)
    header = bytearray(b"GDPC")
    header += struct.pack("<4I", PACK_FORMAT, *GODOT_VERSION)
    header += struct.pack("<I", FLAG_REL_FILEBASE)
    file_base_pos = len(header)
    header += struct.pack("<Q", 0)  # file base, patched below
    dir_pos = len(header)
    header += struct.pack("<Q", 0)  # directory offset, patched below
    header += b"\0" * 64  # reserved
    header += b"\0" * pad(len(header), ALIGN)
    file_base = len(header)

    body, entries = bytearray(), []
    for path, data in files:
        entries.append((path, len(body), len(data), hashlib.md5(data).digest()))
        body += data
        body += b"\0" * pad(len(body), ALIGN)

    directory = bytearray(struct.pack("<I", len(entries)))
    for path, ofs, size, md5 in entries:
        raw = path.encode("utf-8")
        raw += b"\0" * pad(len(raw), 4)
        directory += struct.pack("<I", len(raw)) + raw
        directory += struct.pack("<QQ", ofs, size) + md5 + struct.pack("<I", 0)

    struct.pack_into("<Q", header, file_base_pos, file_base)
    struct.pack_into("<Q", header, dir_pos, file_base + len(body))
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    with open(out_path, "wb") as f:
        f.write(header + body + directory)
    print(f"build_pck: wrote {len(entries)} files to {out_path}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    build(sys.argv[1], sys.argv[2])
