"""Build complete local profiles from verified release ZIPs and a pinned mod archive."""
import argparse
import json
import os
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

from build_release import PACK_VERSION, ROOT
from stage_core import digest


def build(edition, archive, resources, output):
    profile = f"InfernalEclipse_{edition}"
    name = f"{profile}_v{PACK_VERSION}.zip"
    target = output / f"{profile}_Portable_v{PACK_VERSION}.zip"
    temp = target.with_suffix(".tmp")
    print(f"Packing {target.name}", flush=True)
    with ZipFile(ROOT / "dist/release" / name) as base, ZipFile(temp, "w") as out:
        for path in base.namelist():
            if not path.endswith(".py"):
                out.writestr(path, base.read(path), ZIP_DEFLATED)
        out.writestr(f"{profile}/Launcher/portable", "All mods are in Mods/.\n")
        packages = json.loads(base.read(f"{profile}/Launcher/packages.json"))
        for mod, package in packages.items():
            if not package["Workshop"]:
                continue
            source = archive / package["Workshop"] / f"{mod}.tmod"
            if digest(source) != package["Sha256"]:
                raise ValueError(f"Expected {mod} {package['Version']} at {source}")
            # tModLoader has already compressed the contents of each mod.
            out.write(source, f"{profile}/Mods/{source.name}")
        if edition.startswith("FullLight"):
            for entry in json.loads(base.read(f"{profile}/ResourcePacks/enabled.json")):
                folder = resources / entry["FileName"]
                if not (folder / "pack.json").is_file() or not (folder / "Content").is_dir():
                    raise ValueError(f"Incomplete resource pack: {folder}")
                for file in sorted(folder.rglob("*")):
                    relative = file.relative_to(folder)
                    if file.is_file() and (relative.as_posix() in ("icon.png", "pack.json")
                                           or relative.parts[0] == "Content"):
                        out.write(file, f"{profile}/Save/ResourcePacks/{folder.name}/{relative.as_posix()}")
    with ZipFile(temp) as check:
        bad = check.testzip()
        if bad:
            raise ValueError(f"Corrupt entry: {bad}")
    temp.replace(target)
    return target


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, default=os.getenv("IEO_WORKSHOP", ROOT / "artifacts/pack100-pins"))
    parser.add_argument("--resources", type=Path, default=ROOT / "Mods/allinneeds/resource")
    args = parser.parse_args()
    output = ROOT / "dist/portable"
    output.mkdir(parents=True, exist_ok=True)
    sums = []
    for edition in ("FullLight_RU", "Core_RU", "FullLight", "Core"):
        path = build(edition, args.archive, args.resources, output)
        sums.append(f"{digest(path)}  {path.name}\n")
    (output / "SHA256SUMS.txt").write_bytes("".join(sums).encode())


if __name__ == "__main__":
    main()
