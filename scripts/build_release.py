"""Build v1.1.0 packages with tML and stage only the release allowlist."""
import hashlib
from html import escape
import json
import os
import struct
import zlib
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from xml.etree import ElementTree
from zipfile import ZipFile, ZIP_DEFLATED

from stage_core import digest, read
from sync_modpacks import ROOT, inventory, manifests

PACK_VERSION = "1.0.1"
VERSION = "1.1.0"
LOCAL = ("IEoOC", "IEoRP", "IEoL", "IEoRu")


def workshop_page(pack, data, enabled):
    russian = "IEoRu" in enabled
    title = escape(pack.name.replace("_", " "))
    instructions = ("Подпишитесь на моды и дождитесь завершения загрузок в Steam. Закройте tModLoader и запустите Play.cmd."
                    if russian else "Subscribe to the mods and let Steam finish downloading. Close tModLoader and run Play.cmd.")
    lines = ['<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">',
             f"<title>{title} · Steam Workshop</title>",
             "<style>body{background:#17131e;color:#ffeedd;font:17px/1.6 system-ui;max-width:64rem;margin:3rem auto;padding:0 1rem}"
             "h2{color:#ffb964}ul{columns:18rem;padding:0;list-style:none}li{break-inside:avoid;overflow-wrap:anywhere}"
             "a{color:#ffd69c}a:visited{color:#b3a5cb}a:hover{color:white}</style>",
             f"<h1>{title}</h1><p>{instructions}</p>"]
    groups = {section: [(wid, name) for name, wid in mods.items() if name in enabled]
              for section, mods in data["sections"].items()}
    if "IEoL" in enabled:
        groups["Terraria · Resource Packs"] = list(data["resourcePacks"].items())
    for section, items in groups.items():
        if items:
            lines.append(f"<h2>{escape(section)} · {len(items)}</h2><ul>")
            lines.extend(f'<li><a href="https://steamcommunity.com/sharedfiles/filedetails/?id={wid}" '
                         f'target="_blank" rel="noopener">{escape(name)}</a></li>' for wid, name in items)
            lines.append("</ul>")
    (pack / "Workshop.html").write_bytes("\n".join(lines).encode())


def strip_build_paths(info):
    # Only the optional build-only fields at the end of BuildProperties.ToBytes.
    for marker in (b"\x07eacPath", b"\x09modSource"):
        start = info.rfind(marker)
        if start < 0:
            continue
        end = start + len(marker)
        length = 0
        for shift in range(0, 35, 7):
            byte = info[end]
            end += 1
            length |= (byte & 127) << shift
            if byte < 128:
                break
        end += length
        if not info[end:].startswith((b"\x04side", b"\x09modSource", b"\x0cbuildVersion")):
            raise ValueError("Unexpected tML Info layout")
        info = info[:start] + info[end:]
    if b"includeSource" in info or b"eacPath" in info or b"modSource" in info:
        raise ValueError("Debug metadata in release")
    return info


def prepare_package(path, loader):
    # tML 1.4.4 binary header uses BinaryWriter strings and fixed hash/signature fields.
    with path.open("rb") as stream:
        def string():
            size = 0
            for shift in range(0, 35, 7):
                byte = stream.read(1)[0]
                size |= (byte & 127) << shift
                if byte < 128:
                    return stream.read(size).decode()
            raise ValueError(path)

        if stream.read(4) != b"TMOD" or string() != loader:
            raise ValueError(f"{path}: expected tModLoader {loader}")
        header = stream.tell()
        stream.seek(20, 1)
        if stream.read(256) != bytes(256):
            raise ValueError("Expected locally built unsigned package")
        stream.seek(4, 1)
        if string() != path.stem or string() != VERSION:
            raise ValueError(f"Incorrect identity in {path}")
        entries = {}
        for _ in range(int.from_bytes(stream.read(4), "little")):
            name = string()
            if "\\" in name or name.endswith((".cs", ".csproj", ".pdb", ".gitkeep")) or name.startswith(("bin/", "obj/")):
                raise ValueError(f"Unexpected package entry {name}")
            position = stream.tell()
            entries[name] = (position, *struct.unpack("<II", stream.read(8)))
        names = set(entries)
        if not {"Info", path.stem + ".dll"} <= names:
            raise ValueError(f"Incomplete package {path}")

        offset = stream.tell()
        for name, (position, size, stored) in entries.items():
            if name == "Info":
                break
            offset += stored

    # Store Info uncompressed, keeping every other payload byte-for-byte.
    package = bytearray(path.read_bytes())
    info = package[offset:offset + stored]
    if stored != size:
        info = zlib.decompress(info, -15)
    clean = strip_build_paths(info)
    package[offset:offset + stored] = clean
    struct.pack_into("<II", package, position, len(clean), len(clean))
    payload = memoryview(package)[header + 280:]
    struct.pack_into("<I", package, header + 276, len(payload))
    package[header:header + 20] = hashlib.sha1(payload).digest()
    path.write_bytes(package)


def stage(work, data, binaries):
    packs = work / "ModPacks"
    release = work / "release"
    release.mkdir()
    for overlay in (None, "Core", "FullLight"):
        base = ROOT / ("artifacts/ModPacks" if overlay else "modpacks")
        for source, content in manifests(data, overlay):
            relative = source.relative_to(base)
            if relative.parts[0] == "InfernalEclipse_RU_Addon":
                continue
            destination = packs / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(content.encode())
    sums = []
    ids = {n: wid for group in data["sections"].values() for n, wid in group.items()}
    pins = {n: pin for group in ("CORE", "GRAPHICS", "RU")
            for n, pin in read(ROOT / f"docs/{group}_TESTED.json").items()}
    for mod in LOCAL:
        target = release / f"{mod}.tmod"
        shutil.copyfile(binaries / target.name, target)
        sums.append(f"{digest(target)}  {target.name}\n")
    for pack in sorted(packs.iterdir()):
        enabled = read(pack / "Mods/enabled.json")
        workshop_page(pack, data, enabled)
        for mod in LOCAL:
            if mod in enabled:
                shutil.copyfile(binaries / f"{mod}.tmod", pack / f"Mods/{mod}.tmod")
        launcher = pack / "Launcher"
        launcher.mkdir()
        for file in ("Launcher.dll", "Launcher.runtimeconfig.json", "Launcher.deps.json"):
            shutil.copyfile(work / "launcher" / file, launcher / file)
        shutil.copy(ROOT / "scripts/Launcher/FindGame.ps1", launcher)
        packages = {}
        for mod in enabled:
            packages[mod] = {
                "Version": data["versions"][mod],
                "Sha256": digest(pack / f"Mods/{mod}.tmod") if mod in LOCAL else pins[mod]["sha256"],
                "Workshop": None if mod in LOCAL else f"{ids[mod]}/{pins[mod]['folder']}",
            }
        (launcher / "packages.json").write_bytes(json.dumps(packages, indent=2).encode())
        scripts = ("apply_profile.py", "launch_ieooc.py", "start_pack.py", "Play.sh", "Play.cmd")
        shutil.copyfile(work / "bootstrap/IEoOC.Bootstrap.dll", pack / "IEoOC.Bootstrap.dll")
        for script in scripts:
            shutil.copy(ROOT / "scripts" / script, pack)
        for filename in ("README.md", "CHANGELOG.md", "LICENSE"):
            shutil.copyfile(ROOT / filename, pack / filename)
        (pack / "docs").mkdir()
        for folder in ("Assets/Readme", "screenshots"):
            shutil.copytree(ROOT / "docs" / folder, pack / "docs" / folder)
        for filename in ("MODLIST_MANIFEST.json", "CORE_TESTED.json", "GRAPHICS_TESTED.json", "RU_TESTED.json",
                         "V1_1_0_BUGFIX_AUDIT.md", "V1_1_0_GENPASSES.json", "V1_1_0_PERFORMANCE.md",
                         "WORKFLOW.md", "VISUALS.md", "ORIGINAL_COMPARISON.md", "RELEASE_NOTES_1_1_0.md"):
            shutil.copyfile(ROOT / "docs" / filename, pack / "docs" / filename)
        archive = release / f"{pack.name}_v{PACK_VERSION}.zip"
        with ZipFile(archive, "w", ZIP_DEFLATED) as out:
            for file in sorted(pack.rglob("*")):
                if file.is_file():
                    out.write(file, file.relative_to(packs).as_posix())
        with ZipFile(archive) as check:
            if check.testzip():
                raise ValueError(f"Corrupt ZIP {archive}")
        sums.append(f"{digest(archive)}  {archive.name}\n")
    (release / "SHA256SUMS.txt").write_bytes("".join(sums).encode())


def main():
    if not os.environ.get("TMODLOADER_PATH"):
        sys.exit("Set TMODLOADER_PATH to your tModLoader installation")
    if ElementTree.parse(ROOT / "Directory.Build.props").findtext("./PropertyGroup/Version") != VERSION:
        sys.exit("Directory.Build.props and release versions differ")
    subprocess.run([sys.executable, "scripts/audit_repo.py"], cwd=ROOT, check=True)
    subprocess.run(["dotnet", "run", "--project", "tests/Logic.csproj", "-c", "Release",
                    "-p:BuildMod=false"], cwd=ROOT, check=True)
    data = inventory()
    if any(data["versions"][mod] != VERSION for mod in LOCAL):
        sys.exit("Manifest and release versions differ")
    dist = ROOT / "dist"
    dist.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=dist) as temp:
        work = Path(temp)
        binaries = work / "build/Mods"
        subprocess.run(["dotnet", "build", "InfernalEclipseEcosystem.sln", "-c", "Release", "-m:1",
                        "-t:Rebuild", "-p:BuildMod=true", "-p:DebugType=None", "-p:DebugSymbols=false",
                        f"-p:PackageRoot={binaries.parent}"], cwd=ROOT, check=True)
        for mod in LOCAL:
            prepare_package(binaries / f"{mod}.tmod", data["tmlVersion"])
        subprocess.run(["dotnet", "build", "scripts/IEoOC.Bootstrap", "-c", "Release",
                        "-o", str(work / "bootstrap")], cwd=ROOT, check=True)
        subprocess.run(["dotnet", "build", "scripts/Launcher", "-c", "Release",
                        "-o", str(work / "launcher")], cwd=ROOT, check=True)
        stage(work, data, binaries)
        for name in ("ModPacks", "release"):
            target = dist / name
            if target.exists():
                target.rename(work / ("old-" + name))
            (work / name).rename(target)
    print(dist / "release/SHA256SUMS.txt")


if __name__ == "__main__":
    main()
