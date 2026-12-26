"""Stage the tested Core versions in a new local directory without changing installed mods."""
import argparse
import hashlib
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
    parser.add_argument("--archive", type=Path, default=root / "mods/allinneeds/mods",
                        help="Directory holding Workshop-ID/version/*.tmod folders")
    parser.add_argument("--check", action="store_true", help="Validate sources without copying")
    args = parser.parse_args()
    manifest = read(root / "docs/MODLIST_MANIFEST.json")
    ids = {key: value for group in manifest["sections"].values() for key, value in group.items()}
    enabled = read(root / "modpacks/InfernalEclipse_Core/Mods/enabled.json")
    pinned = read(root / "docs/CORE_TESTED.json")
    own = {"IEoOC", "IEoRP"}
    if set(enabled) != set(pinned) | own or len(enabled) != len(set(enabled)):
        raise SystemExit("Core list and tested versions differ")
    sources = {}
    errors = []
    for name in enabled:
        if name in own:
            source = root / "artifacts/tModLoader/Mods" / (name + ".tmod")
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
    print(f"Verified {len(pinned)} third-party packages and found both local mods")
    if args.check:
        return
    target = Path(tempfile.mkdtemp(prefix="core-", dir=root / "artifacts"))
    mods = target / "Mods"
    mods.mkdir()
    for source in sources.values():
        shutil.copyfile(source, mods / source.name)
    config = target / "ModConfigs"
    config.mkdir()
    (config / "SubworldLibrary_Config.json").write_text(
        json.dumps({"PreloadSubservers": False}), encoding="utf-8")
    (mods / "enabled.json").write_text(json.dumps(enabled, indent=2) + "\n", encoding="utf-8")
    print(target)


if __name__ == "__main__":
    main()
