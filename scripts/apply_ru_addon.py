"""Create a separate RU edition beside an extracted base pack."""
import argparse
import json
from pathlib import Path
import shutil
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("pack", type=Path)
base = parser.parse_args().pack.resolve()
addon = Path(__file__).resolve().parent
if addon.name == "scripts":
    addon = base.parent / "InfernalEclipse_RU_Addon"
if base.name not in ("InfernalEclipse_Core", "InfernalEclipse_FullLight"):
    parser.error("Pass the extracted Core or FullLight directory")
target = base.with_name(base.name + "_RU")
if target.exists():
    parser.error(f"{target} already exists. Move it before reapplying.")
if (base / "Mods/tmlversion.txt").read_bytes() != (addon / "Mods/tmlversion.txt").read_bytes():
    parser.error("tModLoader versions differ")
with tempfile.TemporaryDirectory(dir=base.parent.parent) as temp:
    merged = Path(temp) / target.name
    shutil.copytree(base, merged)
    shutil.copytree(addon / "ModConfigs", merged / "ModConfigs", dirs_exist_ok=True)
    shutil.copy2(addon / "Mods/IEoRu.tmod", merged / "Mods")
    for filename in ("enabled.json", "install.txt"):
        path = merged / "Mods" / filename
        def read(folder):
            text = (folder / "Mods" / filename).read_text(encoding="utf-8-sig")
            return json.loads(text) if filename.endswith(".json") else text.splitlines()
        values = list(dict.fromkeys(read(base) + read(addon)))
        if filename.endswith(".json"):
            # Keep Workshop names first, in install.txt order, as in sync_modpacks.
            values.sort(key=lambda name: name in {"IEoOC", "IEoRP", "IEoL", "IEoRu"})
            text = json.dumps(values, indent=2)
        else:
            text = "\n".join(values)
        path.write_bytes((text + "\n").encode())
    versions = {}
    for folder in (base, addon):
        versions.update(json.loads((folder / "versions.json").read_text(encoding="utf-8")))
    order = json.loads((merged / "Mods/enabled.json").read_text(encoding="utf-8"))
    pins = {k: versions[k] for k in order}
    (merged / "versions.json").write_bytes((json.dumps(pins, indent=2) + "\n").encode())
    merged.rename(target)
print(target)
