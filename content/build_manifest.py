#!/usr/bin/env python3
"""Builds the live-content manifest for Room Wars from content/live.json.
Every file a pack names (poster, gun models) must sit in content/files/. Writes out/manifest.json and copies the files
into out/, with each file's size and SHA-1 so the app downloads only what changed and can check it arrived whole."""
import hashlib, json, os, shutil, sys, zipfile

version = int(sys.argv[1])
src = os.path.join(os.path.dirname(__file__), "live.json")
files_dir = os.path.join(os.path.dirname(__file__), "files")
out = sys.argv[2] if len(sys.argv) > 2 else "out"
os.makedirs(out, exist_ok=True)
pack = json.load(open(src, encoding="utf-8"))

def ref(name):
    path = os.path.join(files_dir, os.path.basename(name))
    if not os.path.isfile(path):
        sys.exit(f"missing file: content/files/{name}")
    data = open(path, "rb").read()
    shutil.copy(path, os.path.join(out, os.path.basename(name)))
    return {"file": os.path.basename(name), "size": len(data), "sha1": hashlib.sha1(data).hexdigest()}

if pack.get("poster"):
    pack["poster"] = ref(pack["poster"] if isinstance(pack["poster"], str) else pack["poster"]["file"])
else:
    pack.pop("poster", None)
for g in pack.get("guns", []):
    if not g.get("replace"):
        sys.exit("each gun needs 'replace' (the id of the built-in gun it re-skins)")
    g["model"] = ref(g["model"] if isinstance(g["model"], str) else g["model"]["file"])
# third argument: a copy of the gun-studio repository; the app opens this newer Gun Studio without an app update
if len(sys.argv) > 3:
    gs, name = sys.argv[3], "gunstudio.zip"
    keep = ["index.html", "style.css", "version.txt"]
    for d in ("js", "fonts", "vendor"):
        for base, _, names in os.walk(os.path.join(gs, d)):
            keep += [os.path.relpath(os.path.join(base, n), gs) for n in names]
    with zipfile.ZipFile(os.path.join(out, name), "w", zipfile.ZIP_DEFLATED) as z:
        for f in sorted(keep):       # same files = same zip, so phones only download real changes
            z.writestr(zipfile.ZipInfo(f.replace(os.sep, "/"), (2026, 1, 1, 0, 0, 0)), open(os.path.join(gs, f), "rb").read(), zipfile.ZIP_DEFLATED)
    data = open(os.path.join(out, name), "rb").read()
    pack["studio"] = {"file": name, "size": len(data), "sha1": hashlib.sha1(data).hexdigest()}
pack["version"] = version
json.dump(pack, open(os.path.join(out, "manifest.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(json.dumps(pack, ensure_ascii=False, indent=1))
