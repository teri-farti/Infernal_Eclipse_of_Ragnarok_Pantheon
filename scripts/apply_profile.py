"""Activate an extracted pack in a closed tML profile, preserving unrelated settings."""
import argparse
import json
from pathlib import Path
import shutil
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("save", type=Path, help="tModLoader save directory")
save = parser.parse_args().save.resolve()
pack = Path(__file__).resolve().parent
if not (save / "Mods").is_dir() or not (pack / "Mods/IEoRP.tmod").is_file():
    parser.error("Expected an initialized tML save and an extracted release")


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig")) if path.exists() else {}


settings = save / "config.json"
config = read(settings)
config["ModPackActive"] = str(pack)
resources = pack / "ResourcePacks/enabled.json"
if resources.exists():
    config["ResourcePacks"] = read(resources)
if pack.name.endswith("_RU"):
    config["Language"] = "ru-RU"
changes = {settings: config, save / "Mods/enabled.json": read(pack / "Mods/enabled.json")}
for preset in (pack / "ModConfigs").glob("*.json"):
    path = save / "ModConfigs" / preset.name
    changes[path] = {**read(path), **read(preset)}
backup = Path(tempfile.mkdtemp(prefix="IE-backup-", dir=save))
print("Settings backup", backup)
for path in changes:
    if path.exists():
        copy = backup / path.relative_to(save)
        copy.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, copy)
for path, value in changes.items():
    path.parent.mkdir(exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as f:
        f.write((json.dumps(value, indent=2) + "\n").encode())
    Path(f.name).replace(path)
