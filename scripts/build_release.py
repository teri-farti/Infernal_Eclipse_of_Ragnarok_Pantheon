"""Build v1.7.1 packages with tML and stage only the release allowlist."""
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

PACK_VERSION = "1.7.1"
VERSION = "1.7.1"
LOCAL = ("IEoOC", "IEoRP", "IEoL", "IEoRu")


def workshop_page(pack, data, enabled):
    russian = "IEoRu" in enabled
    edition = pack.name.removeprefix("InfernalEclipse_")
    title = escape(edition.replace("_", " "))
    collection = data["collections"][edition]
    if not collection.isascii() or not collection.isdecimal():
        raise ValueError(f"Invalid Workshop collection for {edition}")
    url = "https://steamcommunity.com/sharedfiles/filedetails/?id="
    lang = "ru" if russian else "en"
    button = "Открыть коллекцию в Steam" if russian else "Open Steam collection"
    instructions = ("На странице коллекции нажмите <b>«Подписаться на всё»</b>. Перевод уже включён в коллекцию."
                    if russian else "On the collection page, click <b>Subscribe to all</b> to get the mods for this profile.")
    play = ("Дождитесь загрузки в Steam. Закройте tModLoader и запустите <b>Play.cmd</b> из папки сборки."
            if russian else "Wait for Steam to finish downloading. Close tModLoader and run <b>Play.cmd</b> from this folder.")
    fallback = "Отдельные ссылки на зависимости" if russian else "Individual dependency links"
    lines = [f'<!doctype html><html lang="{lang}"><meta charset="utf-8">',
             '<meta name="viewport" content="width=device-width, initial-scale=1">',
             f"<title>Infernal Eclipse · {title} · Steam Workshop</title>",
             """<style>
body{background:#100f18;color:#eee9e5;font:17px/1.55 system-ui;margin:0 auto;max-width:54rem;padding:3rem 1.4rem}
header{background:radial-gradient(circle at 90% 50%,#100e17 0 59px,#ffc573 60px,#e94c23 63px,#7b251f 68px,transparent 114px),linear-gradient(120deg,#241a27,#361824);padding:1.6rem;border-radius:16px}
small{font-weight:700;letter-spacing:.13em;color:#ffbd7d}h1{font-size:clamp(2rem,7vw,3rem);margin:.2em 0;line-height:1.1}
h2{color:#ffb964;font-size:1.15rem}ul{columns:18rem;padding:0;list-style:none}li{break-inside:avoid;overflow-wrap:anywhere;padding:.15rem 0}
a,summary{color:#ffd69c}a:visited{color:#b3a5cb}a:hover{color:white}
a.open,a.open:visited{display:inline-block;background:#ffbc74;color:#24141a;border-radius:8px;font-weight:700;padding:.65rem 1rem;text-decoration:none}
a.open:hover{background:#ffe0aa}details{margin-top:2rem;padding-top:1rem;border-top:1px solid #494049}summary{cursor:pointer}
@media(max-width:600px){header{background:#301e29;padding:1.1rem}}
</style>""",
             f'<header><small>INFERNAL ECLIPSE · {PACK_VERSION}</small><h1>{title}</h1>',
             f'{len(enabled)} {"модов" if russian else "mods"} · tModLoader {escape(data["tmlVersion"])}</header>',
             f'<p>{instructions}</p><a class="open" href="{url}{collection}" target="_blank" rel="noopener">{button} ↗</a>']

    def item_links(items):
        lines.append("<ul>")
        lines.extend(f'<li><a href="{url}{wid}" target="_blank" rel="noopener">{escape(name)}</a></li>'
                     for wid, name in items)
        lines.append("</ul>")

    if "IEoL" in enabled:
        resources = data["resourceCollection"]
        if not resources.isascii() or not resources.isdecimal():
            raise ValueError("Invalid Terraria resource collection")
        label = "9 ресурс-паков Terraria" if russian else "9 Terraria resource packs"
        lines.append("<p>Во второй коллекции тоже нажмите <b>«Подписаться на всё»</b>.</p>" if russian else
                     "<p>Click <b>Subscribe to all</b> in the second collection too.</p>")
        lines.append(f'<a class="open" href="{url}{resources}" target="_blank" rel="noopener">{label} ↗</a>')
    lines.extend([f"<p>{play}</p>", "<p>Linux · Steam Deck · macOS — <code>bash Play.sh</code></p>",
                  f"<details><summary>{fallback}</summary>"])
    groups = {section: [(wid, name) for name, wid in mods.items() if name in enabled]
              for section, mods in data["sections"].items()}
    for section, items in groups.items():
        if items:
            lines.append(f"<h2>{escape(section)} · {len(items)}</h2>")
            item_links(items)
    if "IEoL" in enabled:
        lines.append("<h2>Terraria</h2>")
        item_links(data["resourcePacks"].items())
    lines.append("</details></html>")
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
    footer = (ROOT / "mods/IEoRP/Menu/MenuFooter.cs").read_text(encoding="utf-8")
    if f'const string PackVersion = "{PACK_VERSION}";' not in footer:
        raise ValueError("Update the main menu pack version before packaging")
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
                         "WORKFLOW.md", "VISUALS.md", "ORIGINAL_COMPARISON.md",
                         f"RELEASE_NOTES_{PACK_VERSION.replace('.', '_')}.md"):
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
