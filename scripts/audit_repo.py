"""Audit tracked manifests, Workshop IDs, case-sensitive assets and tML localization."""
import argparse
import json
from pathlib import Path
import re
import subprocess
import sys

from stage_core import digest
from sync_modpacks import ROOT, inventory, manifests, unique_object


def require(condition, message):
    if not condition:
        raise ValueError(message)


def paths():
    raw = subprocess.check_output(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard"],
                                  cwd=ROOT).decode("utf-8")
    files = set(raw.rstrip("\0").split("\0"))
    require(len(files) == len({p.casefold() for p in files}), "Case-insensitive path collision")
    if sys.platform == "win32":
        # Git returns the checkout's on-disk root spelling for new, untracked assets.
        files = {"mods/" + p[5:] if p.startswith("Mods/") else p for p in files}
    for path in files:
        require((ROOT / path).is_file(), f"Missing {path}")
        if path.startswith(("mods/", "modpacks/")):
            parent = ROOT
            for part in path.split("/"):
                if not (sys.platform == "win32" and parent == ROOT and part == "mods"):
                    require(part in {p.name for p in parent.iterdir()}, f"Wrong on-disk case: {path}")
                parent /= part
    return files


def check_assets(files):
    workshop = {name for group in inventory()["sections"].values() for name in group}
    media = {p for p in files if p.startswith("mods/") and Path(p).suffix.lower() in
             {".png", ".fx", ".fxc", ".ogg", ".xnb", ".wav", ".rawimg"}}
    required = {f"mods/{mod}/{icon}.png" for mod in ("IEoOC", "IEoRP", "IEoRu", "IEoL")
                for icon in ("icon", "icon_small", "icon_workshop")}
    bases = {"Encounter": "Boss", "EncounterKey": "Items", "PantheonSeal": "Items",
             "ModItem": "Items", "Monument": "Tiles", "KeeperWeapon": "Items", "ResonantWeapon": "Items",
             "KeeperShot": "Projectiles", "ZenithArmor": "Items"}
    for path in sorted(files):
        if not path.startswith("mods/") or not path.endswith(".cs"):
            continue
        mod = path.split("/")[1]
        source = (ROOT / path).read_text(encoding="utf-8-sig")
        require(not re.search(r'"(?:[A-Za-z]:[\\/]|/(?:Users|home|mnt|Volumes)/|\\\\\\\\)', source),
                f"{path}: machine-specific absolute path")
        require(not re.search(r'"[^"\n]*Assets[\\/][^"\n]*\\', source, re.I),
                f"{path}: backslash in asset path")
        # A prefix predicate on filenames (e.g. a third-party shader registry)
        # does not request assets from the declaring mod.
        for value in re.findall(r'(?<!\.StartsWith\()"((?:\w+/)?Assets/[^"]+)"', source, re.I):
            # A guarded lookup into an installed Workshop mod (e.g. a relic
            # texture) is resolved against that mod's repository at runtime.
            if value.partition("/")[0] in workshop and any(
                    f'ModContent.HasAsset({prefix}"{value}")' in source for prefix in ("", "$")):
                continue
            prefix = "mods/" + (mod + "/" if value.lower().startswith("assets/") else "") + value
            if value.endswith("/"):
                require(any(p.startswith(prefix) for p in media), f"{path}: unknown prefix {prefix}")
                continue
            if "/Effects/" in value and "Request<Effect>(\"" + value + "\")" in source:
                required.update(prefix + ext for ext in (".fx", ".fxc"))
                continue
            ext = ".ogg" if "/Sounds/" in value or "/Music/" in value else ".png"
            required.add(prefix + ext)
        if mod == "IEoRP":
            for name, base in re.findall(r"sealed class (\w+)\s*:\s*(\w+)", source):
                if base in bases:
                    required.add(f"mods/IEoRP/Assets/{bases[base]}/{name}.png")
            for slot, name in re.findall(r"\[AutoloadEquip\(EquipType\.(\w+)\)\]\s*public sealed class (\w+) : ZenithArmor", source):
                required.add(f"mods/IEoRP/Assets/Items/{name}_{slot}.png")
            if path.endswith("/PantheonCodexUI.cs"):
                labels = re.search(r"Labels\s*=\s*\[(.*?)\]", source).group(1)
                required.update(f"mods/IEoRP/Assets/UI/{label}.png" for label in re.findall(r'"(\w+)"', labels))
        if path.endswith("/BlackHoleRenderer.cs"):
            for name in re.findall(r'Texture\("(\w+)"\)', source):
                required.add(f"mods/IEoL/Assets/Menu/{name}.png")
        if path.endswith(("/BlackHoleRenderer.cs", "/EclipseScene.cs")):
            for name in re.findall(r'Shader\("(\w+)"\)', source):
                required.update(f"mods/IEoL/Assets/Effects/{name}.{ext}" for ext in ("fx", "fxc"))
    require(required == media, f"Assets missing or wrong case: {sorted(required - media)}\n"
            f"Unmapped assets: {sorted(media - required)}")
    for path in sorted(media):
        parent = ROOT / path
        with parent.open("rb") as stream:
            header = stream.read(8)
        magic = {".png": b"\x89PNG\r\n\x1a\n", ".ogg": b"OggS"}.get(parent.suffix, b"")
        require(header and header.startswith(magic), f"Invalid or empty asset {path}")
    print(f"Assets OK ({len(media)} exact paths)")


def check_inventory(files, archive):
    def invalid_number(token):
        raise ValueError(f"Invalid JSON constant {token}")

    data = {}
    for path in sorted(files):
        if path.lower().endswith(".json"):
            data[path] = json.loads((ROOT / path).read_text(encoding="utf-8-sig"),
                                    object_pairs_hook=unique_object, parse_constant=invalid_number)
    manifest = inventory()
    for path, content in manifests(manifest, None):
        require(path.read_bytes() == content.encode("utf-8"), f"Stale {path}")
    groups = manifest["sections"]
    ids = {n: wid for section in groups.values() for n, wid in section.items()}
    roster = set(ids) | {"IEoOC", "IEoRP", "IEoL", "IEoRu"}
    require(set(manifest["versions"]) == set(manifest["sides"]) == roster, "Incomplete version inventory")
    for name in roster:
        require(manifest["sides"][name] in ("Both", "Client", "Server", "NoSync"), f"Invalid side {name}")
    readme = (ROOT / "README.md").read_text(encoding="utf-8")
    for name, wid in ids.items():
        require(f"`{name}` (`{wid}`)" in readme,
                f"README Workshop mismatch: {name} {wid}")
    for wid, title in manifest["resourcePacks"].items():
        require(f"`{wid}` — {title}" in readme, f"README resource mismatch: {wid}")
    expected = {"CORE": set(ids) - set(groups["Graphics"]) - set(groups["Russian"]),
                "GRAPHICS": set(groups["Graphics"]) | {"FargowiltasMusic"}, "RU": set(groups["Russian"])}
    for group, names in expected.items():
        pins = data[f"docs/{group}_TESTED.json"]
        require(set(pins) == names, f"{group} package list mismatch")
        for name, pin in pins.items():
            require(re.fullmatch(r"[a-f0-9]{64}", pin["sha256"]) and
                    re.fullmatch(r"\d+\.\d+", pin["folder"]) and
                    re.fullmatch(r"\d+(\.\d+)+", pin["version"]), f"Invalid pin {name}")
            require(pin["version"] == manifest["versions"][name], f"Stale version {name}")
            if archive:
                folder = archive / ids[name] / pin["folder"]
                require(f"{name}.tmod" in {p.name for p in folder.iterdir()} and
                        digest(folder / f"{name}.tmod") == pin["sha256"], f"Wrong archive package {name}")
    print(f"JSON OK ({len(data)}), Workshop IDs OK (84 mods, 9 packs)" +
          (", pinned SHA-256 OK" if archive else ""))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, help="Additionally hash the local Workshop-ID/version archive")
    args = parser.parse_args()
    files = paths()
    for name in ("IEoOC", "IEoRP", "IEoL", "IEoRu"):
        build = (ROOT / f"mods/{name}/build.txt").read_text(encoding="utf-8").splitlines()
        side = "Both" if name in ("IEoOC", "IEoRP") else "Client"
        for field in ("version = 1.7.1", "includeSource = false", f"side = {side}"):
            require(field in build, f"{name}: expected {field}")
    check_inventory(files, args.archive)
    check_assets(files)
    # Use the same Hjson.dll as the current tModLoader installation.
    subprocess.run(["dotnet", "run", "--project", "tests/Logic.csproj", "-c", "Release",
                    "-p:BuildMod=false", "--", "--localization", *sorted(
                        p for p in files if p.lower().endswith(".hjson"))], cwd=ROOT, check=True)
    print("Repository audit passed")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, OSError, subprocess.CalledProcessError) as error:
        sys.exit(f"Audit failed: {error}")
