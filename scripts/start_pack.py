"""Prepare a private, version-checked tModLoader profile and launch it."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
from launch_ieooc import environment

ROOT = Path(__file__).resolve().parent


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, data):
    tmp = path.with_suffix(".tmp")
    tmp.write_bytes(json.dumps(data, ensure_ascii=False, indent=2).encode())
    tmp.replace(path)


def matches(path, sha):
    if not path.is_file():
        return False
    h = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest() == sha


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tml", type=Path, default=os.getenv("TMODLOADER_PATH",
                        r"C:\Program Files (x86)\Steam\steamapps\common\tModLoader"))
    parser.add_argument("--workshop", type=Path)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    tml = args.tml.resolve()
    if not (tml / "tModLoader.dll").is_file() or not shutil.which("dotnet"):
        parser.error("Install tModLoader and .NET 8. Pass --tml if Steam is in a different folder.")
    workshop = args.workshop or tml.parent.parent / "workshop/content/1281930"
    inventory = read(ROOT / "docs/MODLIST_MANIFEST.json")
    ids = {n: wid for group in inventory["sections"].values() for n, wid in group.items()}
    pins = {k: v for group in ("CORE", "GRAPHICS", "RU")
            for k, v in read(ROOT / f"docs/{group}_TESTED.json").items()}
    enabled = read(ROOT / "Mods/enabled.json")
    if len(set(enabled)) != len(enabled) or set(enabled) != set(read(ROOT / "versions.json")):
        parser.error("Invalid profile. Extract a clean copy of the ZIP.")
    save = ROOT / "Save"
    frozen = save / ROOT.name
    for folder in (frozen, save / "Mods", save / "ModConfigs"):
        folder.mkdir(exist_ok=True, parents=True)
    missing = []
    for name in enabled:
        if not name.isidentifier():
            parser.error("Invalid mod name")
        target = frozen / (name + ".tmod")
        if name in ids:
            pin = pins[name]
            if matches(target, pin["sha256"]):
                continue
            candidates = [ROOT / "Mods" / target.name, workshop / ids[name] / pin["folder"] / target.name]
            source = next((p for p in candidates if matches(p, pin["sha256"])), None)
            if source is None:
                missing.append(f"{name} {pin['version']} (Workshop {ids[name]})")
                continue
        else:
            source = ROOT / "Mods" / target.name
        shutil.copyfile(source, target)
    if missing:
        parser.error("Missing or changed files. Put matching copies in Mods/ beside enabled.json.\n" + "\n".join(missing))
    if {p.stem for p in frozen.glob("*.tmod")} != set(enabled):
        parser.error(f"Unexpected mods in {frozen}. Move extra files outside the profile.")
    config = save / "config.json"
    settings = read(config) if config.exists() else {}
    settings.update(ModPackActive=str(frozen), Language="ru-RU" if "IEoRu" in enabled else "en-US")
    resources = ROOT / "ResourcePacks/enabled.json"
    if resources.exists():
        settings.setdefault("ResourcePacks", read(resources))
    write(config, settings)
    write(save / "Mods/enabled.json", enabled)
    for preset in (ROOT / "ModConfigs").glob("*.json"):
        dest = save / "ModConfigs" / preset.name
        if not dest.exists():
            shutil.copyfile(preset, dest)
    env = environment(ROOT / "IEoOC.Bootstrap.dll")
    env["SteamAppId"] = "1281930"
    print(ROOT.name, len(enabled), settings["Language"], "ready", flush=True)
    if not args.check:
        return subprocess.call(["dotnet", "tModLoader.dll", "-tmlsavedirectory", str(save),
                                "-modpath", str(save / "Mods")], cwd=tml, env=env)


if __name__ == "__main__":
    raise SystemExit(main())
