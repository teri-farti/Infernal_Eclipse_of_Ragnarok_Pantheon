"""Stage the pinned Core or FullLight versions in a new local directory without changing installed mods."""
import argparse
import hashlib
import os
import json
from pathlib import Path
import shutil
import tempfile


def digest(path):
    checksum = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            checksum.update(chunk)
    return checksum.hexdigest()


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def main():
    root = Path(__file__).resolve().parents[1]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, default=os.getenv("IEO_WORKSHOP"),
                        help="Directory holding Workshop-ID/version/*.tmod folders")
    parser.add_argument("--check", action="store_true", help="Validate sources without copying")
    parser.add_argument("--full-light", action="store_true", help="Include IEoL and the pinned client graphics set")
    parser.add_argument("--client", action="store_true", help="Use a frozen client profile and the shared Fargo music pin")
    parser.add_argument("--ru", action="store_true", help="Include both pinned translations and IEoRu")
    parser.add_argument("--mixed-server", action="store_true", help="Use the client-compatible Fargo music pin on Core")
    args = parser.parse_args()
    if args.archive is None:
        parser.error("Pass --archive or set IEO_WORKSHOP to the Steam 1281930 directory")
    manifest = read(root / "docs/MODLIST_MANIFEST.json")
    ids = {key: value for group in manifest["sections"].values() for key, value in group.items()}
    profile = root / "modpacks/InfernalEclipse_Core"
    enabled = read(profile / "Mods/enabled.json")
    pinned = read(root / "docs/CORE_TESTED.json")
    own = {"IEoOC", "IEoRP"}
    if set(enabled) != set(pinned) | own or len(enabled) != len(set(enabled)):
        raise SystemExit("Core list and tested versions differ")
    if args.mixed_server and (args.client or args.ru or args.full_light):
        parser.error("--mixed-server requires Core without client overlays")
    client = args.client or args.full_light or args.ru
    if client or args.mixed_server:
        graphics = read(root / "docs/GRAPHICS_TESTED.json")
        # Always use the same music package on both sides.
        if set(graphics) != set(manifest["sections"]["Graphics"]) | {"FargowiltasMusic"}:
            raise SystemExit("Graphics list and tested versions differ")
        if pinned["FargowiltasMusic"] != graphics["FargowiltasMusic"]:
            raise SystemExit("Fargo music versions differ")
    if args.full_light:
        pinned.update(graphics)
        own.add("IEoL")
        profile = root / "modpacks/InfernalEclipse_FullLight"
        enabled = read(profile / "Mods/enabled.json")
        if set(enabled) != set(pinned) | own or len(enabled) != len(set(enabled)):
            raise SystemExit("FullLight list and tested versions differ")
    if args.ru:
        translations = read(root / "docs/RU_TESTED.json")
        if set(translations) != set(manifest["sections"]["Russian"]):
            raise SystemExit("RU list and tested versions differ")
        pinned.update(translations)
        enabled += read(root / "modpacks/InfernalEclipse_RU_Addon/Mods/enabled.json")
        own.add("IEoRu")
        if set(enabled) != set(pinned) | own or len(enabled) != len(set(enabled)):
            raise SystemExit("Merged RU list and tested versions differ")
    sources = {}
    local_mods = Path(os.environ.get("IEO_RELEASE_MODS", root / "artifacts/tModLoader/Mods"))
    errors = []
    for name in enabled:
        if name in own:
            source = local_mods / (name + ".tmod")
        else:
            source = args.archive / ids[name] / pinned[name]["folder"] / (name + ".tmod")
        if not source.is_file():
            errors.append(f"Missing {source}")
        elif name not in own and digest(source) != pinned[name]["sha256"]:
            errors.append(f"Different file for {name} {pinned[name]['version']} at {source}")
        else:
            sources[name] = source
    if errors:
        raise SystemExit("\n".join(errors))
    print(f"Verified {len(pinned)} third-party packages and found {len(own)} local mods")
    if args.check:
        return
    prefix = "full-light-" if args.full_light else "core-"
    target = Path(tempfile.mkdtemp(prefix=prefix, dir=root / "artifacts"))
    mods = target / "Mods"
    mods.mkdir()
    # tModLoader shows the active directory's name in the main menu.
    destination = target / profile.name if client else mods
    destination.mkdir(exist_ok=True)
    for source in sources.values():
        shutil.copyfile(source, destination / source.name)
    if client:
        # A local .tmod alone loses to newer Workshop versions. An active
        # modpack has priority. Keep settings local to this new profile.
        packs = [{"FileName": key, "Enabled": True, "SortingOrder": i}
                 for i, key in enumerate(manifest["resourcePacks"])] if args.full_light else []
        settings = {"ModPackActive": str(destination.resolve()), "ResourcePacks": packs,
                    "Language": "ru-RU" if args.ru else "en-US"}
        (target / "config.json").write_text(json.dumps(settings, indent=2) + "\n", encoding="utf-8")
    config = target / "ModConfigs"
    config.mkdir()
    if client:
        for preset in (profile / "ModConfigs").glob("*.json"):
            shutil.copyfile(preset, config / preset.name)
    (config / "SubworldLibrary_Config.json").write_text(
        json.dumps({"PreloadSubservers": False}), encoding="utf-8")
    (mods / "enabled.json").write_text(json.dumps(enabled, indent=2) + "\n", encoding="utf-8")
    print(target)


if __name__ == "__main__":
    main()
