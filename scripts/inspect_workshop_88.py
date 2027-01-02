"""Read tML 1.4.4 Workshop archives without loading any mod code or modifying Steam files."""
import argparse
from collections import Counter
import io
import json
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import zlib

from stage_core import digest, read
from sync_modpacks import ROOT, inventory

SIDES = ("Both", "Client", "Server", "NoSync")
LISTS = ("modReferences", "weakReferences", "sortAfter", "sortBefore", "dllReferences")
LOCAL = ("IEoOC", "IEoRP", "IEoL", "IEoRu")


def version(value):
    return tuple(map(int, value.split(".")))


def string(stream):
    size = 0
    for shift in range(0, 35, 7):
        byte, = stream.read(1)
        size |= (byte & 127) << shift
        if byte < 128:
            raw = stream.read(size)
            if len(raw) != size:
                raise ValueError("Truncated tML string")
            return raw.decode()
    raise ValueError("Invalid 7-bit size")


def header(stream):
    if stream.read(4) != b"TMOD":
        raise ValueError(f"Bad tmod header: {stream.name}")
    loader = string(stream)
    archive_id = stream.read(20).hex().upper()
    stream.seek(256, 1)
    size, = struct.unpack("<I", stream.read(4))
    if stream.tell() + size != os.fstat(stream.fileno()).st_size:
        raise ValueError(f"Truncated {stream.name}")
    return loader, string(stream), string(stream), archive_id


def select(folder, name, loader):
    candidates = []
    for path in sorted(folder.rglob("*.tmod")):
        with path.open("rb") as stream:
            built, internal, release, _ = header(stream)
        if internal == name and (2023, 6) <= version(built)[:2] <= version(loader)[:2]:
            candidates.append((version(release), version(built), path))
    if not candidates:
        raise ValueError(f"{folder.name}: no compatible {name}")
    return max(candidates)[2]


def asset_batches():
    path = ROOT / "mods/IEoOC/Compatibility/CrashFixes/AssetRequests.tsv"
    batches = {}
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if not line or line.startswith("#"):
            continue
        if line.startswith("@"):
            owner, _, pin = line[1:].partition("/")
            if owner in batches or owner != "Terraria" and not re.fullmatch("[A-F0-9]{40}", pin):
                raise ValueError(f"Bad prefetch batch header {line}")
            batches[owner] = (pin, {})
            continue
        kind, prefix, *assets = line.split("\t")
        for stem in assets:
            asset = prefix + stem
            if owner == "Terraria" and (kind != "Texture2D" or not re.fullmatch(
                    r"Images/(Item_\d+|UI/.+|Misc/Perlin)", asset)):
                raise ValueError(f"Requires Terraria's own initialization: {asset}")
            if not stem or asset in batches[owner][1] or ".." in asset or asset.startswith("/"):
                raise ValueError(f"Invalid or duplicate prefetch path: {owner}/{asset}")
            batches[owner][1][asset] = kind
    return batches


def verify_assets(name, batch, archive_id, entries):
    pin, requests = batch or (None, {})
    if batch and pin != archive_id:
        raise ValueError(f"{name}: prefetch disabled for the new archive, review the asset list")
    # Luminance's ShaderManager.LoadShaders enumerates its own archive as well
    # as its consumers. Check coverage even when an entire batch is missing.
    for path in entries:
        if ("AutoloadedEffects/Shaders" in path or "AutoloadedEffects/Filters" in path) and (
                "Compiler/" not in path and path.endswith((".fxc", ".xnb"))):
            if requests.get(path[:-4]) != "Effect":
                raise ValueError(f"{name}: missing autoloaded effect in prefetch list: {path}")
    extensions = {"Texture2D": ("png", "rawimg", "xnb"), "Effect": ("fxc", "xnb"),
                  "DynamicSpriteFont": ("xnb",), "SoundEffect": ("wav", "ogg", "mp3", "xnb")}
    for asset, kind in requests.items():
        # CalamityHunt.CreateDefaultContentSource redirects these namespaces.
        if name == "CalamityHunt" and asset.startswith(("Content/", "Common/")):
            asset = "Assets/Textures/" + asset.partition("/")[2]
        if not any(f"{asset}.{suffix}" in entries for suffix in extensions[kind]):
            raise ValueError(f"Unknown {kind} asset {name}/{asset}")


def inspect(path, dll_dir=None, batch=None):
    with path.open("rb") as stream:
        built, name, release, archive_id = header(stream)
        entries = {}
        offset = 0
        count, = struct.unpack("<I", stream.read(4))
        for _ in range(count):
            key = string(stream)
            size, stored = struct.unpack("<II", stream.read(8))
            if key in entries:
                raise ValueError(f"{name}: duplicate archive entry {key}")
            entries[key] = (offset, size, stored)
            offset += stored
        base = stream.tell()
        if base + offset != os.fstat(stream.fileno()).st_size:
            raise ValueError(f"{name}: invalid archive entry sizes")
        verify_assets(name, batch, archive_id, entries)

        def extract(key):
            offset, size, stored = entries[key]
            stream.seek(base + offset)
            data = stream.read(stored)
            if stored != size:
                data = zlib.decompress(data, -15)
            if len(data) != size:
                raise ValueError(f"Bad length in {path.name} {key}")
            return data

        info = io.BytesIO(extract("Info"))
        if dll_dir:
            # Never reuse a previous extraction when a Workshop package changes.
            (dll_dir / (name + ".dll")).write_bytes(extract(name + ".dll"))
    result = dict(version=release, loader=built, side="Both", **{k: [] for k in LISTS})
    while key := string(info):
        if key in LISTS:
            result[key] = list(iter(lambda: string(info), ""))
        elif key == "side":
            result[key] = SIDES[info.read(1)[0]]
        elif key in ("author", "version", "displayName", "homepage", "description", "eacPath",
                     "buildVersion", "modSource"):
            value = string(info)
            if key == "version" and value != release:
                raise ValueError(f"{name}: mismatched Info version")
        elif key not in ("noCompile", "!playableOnPreview", "translationMod", "libraryMod",
                         "!hideCode", "!hideResources", "includeSource"):
            raise ValueError(f"{name}: unknown Info field {key}")
    return result


def write(path, data):
    path.write_bytes((json.dumps(data, indent=2, ensure_ascii=False) + "\n").encode())


def analyze(out):
    subprocess.run(["dotnet", "run", "--project", "scripts/WorkshopMetadata", "-c", "Release", "--", str(out)],
                   cwd=ROOT, check=True)

    def rows(name):
        with (out / (name + ".tsv")).open(encoding="utf-8-sig") as src:
            for line in src:
                yield line.rstrip("\r\n").split("\t")

    types = {(owner, name) for owner, name, _ in rows("types")}
    packages = read(out / "inventory.json")
    simple = {(owner, re.split(r"[./]", name)[-1]) for owner, name in types}
    full = {name for _, name in types}
    members = {(owner, signature) for table in ("methods", "fields") for owner, signature in rows(table)}
    methods = {sig.partition(" ")[2].partition("(")[0] for _, sig in members if "(" in sig}
    result = {
        "unresolvedWorkshopTypes": [r for r in rows("references") if tuple(r[1:]) not in types],
        # A simple string comparison overcounts inherited and generic references.
        "signatureTextDifferences": [r for r in rows("members") if tuple(r[1:]) not in members],
        "reviewWorkshopMembers": list(rows("unresolved")),
        "localLiterals": [], "summon": [], "extraAIReview": [],
    }
    result["memberReferences"] = sum(1 for _ in rows("members"))
    # These are the direct external commands emitted by the local mods. The
    # metadata proves that the target recognizes the token, not its argument types.
    commands = {"BossChecklist": "LogBoss", "Fargowiltas": "AddStat"}
    accepted = {owner: set() for owner in commands}
    redemption_textures = set()
    for row in rows("hooks"):
        owner, method = row[:2]
        if owner in commands and method.endswith("::Call(System.Object[])"):
            accepted[owner].update("\t".join(row[2:]).split("|"))
        if owner == "Redemption" and "::<Load>b__" in method:
            redemption_textures.update(path.removeprefix("Redemption/") for path in row[2].split("|")
                                       if path.startswith("Redemption/"))
    requests = asset_batches().get("Redemption", (None, {}))[1]
    missing = sorted(path for path in redemption_textures if requests.get(path) != "Texture2D")
    if not redemption_textures or missing:
        raise SystemExit(f"Review Redemption.Load texture prefetch, missing: {missing or 'callback not found'}")
    result["redemptionLoadTextures"] = sorted(redemption_textures)
    result["modCalls"] = [
        dict(owner=owner, command=command, resolved=command in accepted[owner])
        for owner, command in commands.items()
    ]
    for mod in LOCAL:
        for path in sorted((ROOT / "mods" / mod).rglob("*.cs")):
            if {"bin", "obj"}.intersection(path.parts):
                continue
            code = path.read_text(encoding="utf-8-sig")
            source = path.relative_to(ROOT).as_posix()

            def check(symbol, ok):
                result["localLiterals"].append(dict(source=source, symbol=symbol, resolved=ok))

            for typename, method in re.findall(
                    r'\.Code\.GetType\("([^"]+)"(?:,\s*true)?\)[?!]?(?:\s*\.GetMethod\("([^"]+)")?', code):
                typename = typename.replace("+", "/")
                check(typename, typename in full)
                if method:
                    check(typename + "::" + method, typename + "::" + method in methods)
            targets = re.findall(r'TryFind<Mod\w+>\("(\w+)",\s*"(\w+)"', code)
            if path.name == "WorldAuditSystem.cs":
                targets += re.findall(r'new\("\w+", "(\w+)", "[^"]+", "(\w+)"', code)
            for owner, name in targets:
                if owner != "Terraria":
                    check(owner + "/" + name, (owner, name) in simple)
            if path.name == "CrossModRefs.cs":
                for dep, boss, trophy in re.findall(r'new\("(\w+)", "(\w+)", "(\w+)", ItemType', code):
                    owner = "CalamityMod" if dep == "WoTM" else dep
                    result["summon"].append(dict(mod=dep, owner=owner, boss=boss, trophy=trophy,
                                                 resolved=all((owner, sym) in simple for sym in (boss, trophy))))
            if path.name == "ExtraAIFormats.cs":
                constants = dict(re.findall(r'\b(\w+)\s*=\s*"([\w.]+)"', code))
                for mod_id, release, target in re.findall(
                        r'^\s*Patch\(("?\w+"?), ("?[\w.]+"?), "([\w.]+)"', code, re.M):
                    owner = constants.get(mod_id, mod_id.strip('"'))
                    version_id = constants.get(release, release.strip('"'))
                    receiver = f"{owner}.{target}::ReceiveExtraAI"
                    installed = packages.get(owner, {}).get("version")
                    # The adapters select the pinned wire format at runtime.
                    supported = {
                        ("FargowiltasSouls", "build"): {"2.0.0.15", "2.0.0.16", "2.0.0.17", "2.0.0.19"},
                        ("CalamityEntropy", "entropyVersion"): {"4.3", "5.0"},
                        ("Redemption", "redemption"): {"0.8.0.5090", "0.8.0.5100"},
                    }.get((owner, release), {version_id})
                    if target.endswith(".PrimeLimb") and owner == "FargowiltasSouls" and installed in {
                            "2.0.0.16", "2.0.0.17", "2.0.0.19"}:
                        continue  # These versions already read exactly what they send.
                    check(receiver, receiver in methods and installed in supported)

    ai = {}
    for owner, name, method, operations in rows("extraAI"):
        ai.setdefault((owner, name), {})[method] = operations
    result["extraAITypes"] = len(ai)
    for (owner, name), pair in ai.items():
        if (len(pair) != 2 or pair["SendExtraAI"].replace("Write", "").replace("Byte[]", "Bytes")
                != pair["ReceiveExtraAI"].replace("Read", "")):
            result["extraAIReview"].append(dict(owner=owner, type=name, **pair))
    write(out / "findings.json", result)
    print("Raw metadata before IEoOC patches:", {k: len(v) if isinstance(v, list) else v for k, v in result.items()})
    for entry in result["localLiterals"] + result["summon"] + result["modCalls"]:
        if not entry["resolved"]:
            print("Review local reference:", entry)
    if len(result["summon"]) != 13 or not all(item["resolved"] for item in result["summon"]):
        raise SystemExit("Check final summon references")
    if not all(item["resolved"] for item in result["localLiterals"] + result["modCalls"]):
        raise SystemExit("Unresolved references in local mods")


def check_world_audit(text, path):
    zones = re.findall(r"^(\w+) \[[^\]]+\] (\w+) ", text, re.M)
    required = {"dungeon", "temple", "altar", "sanctuary", "pyramid", "planetarium", "blossom", "lab",
                "garden", "gathic", "abyss", "sunken", "crag", "homeward", "depths", "archmage"}
    if (len(zones) != len(required) or {k for k, _ in zones} != required or
            any(status not in {"OK", "Shifted"} for _, status in zones) or
            "BoundsOverlap=" in text or "Conflict:" in text):
        raise ValueError(f"{path}: conflicts or incomplete world audit: {zones}")
    return dict(zones)


def pass_order(path, strict=False):
    runs = []
    pending = None
    text = path.read_text(encoding="utf-8-sig")
    for line in text.splitlines():
        if line.startswith("WorldGen seed="):
            if pending:
                raise ValueError(f"{path}: unfinished pass {pending}")
            runs.append(dict(world=line[14:], passes=[]))
        elif match := re.fullmatch(r"(\d+) begin (.+)", line):
            if pending or not runs or int(match[1]) != len(runs[-1]["passes"]) + 1:
                raise ValueError(f"{path}: non-sequential GenPass trace")
            pending = match.groups()
        elif match := re.fullmatch(r"(\d+) end (.+) [\d.,]+ms changed=\d+", line):
            if match.groups() != pending:
                raise ValueError(f"{path}: unmatched GenPass end")
            runs[-1]["passes"].append(pending[1])
            pending = None
    if pending or not runs or any(not run["passes"] for run in runs):
        raise ValueError(f"{path}: incomplete GenPass trace")
    if strict:
        reference = read(ROOT / "docs/V1_1_0_GENPASSES.json")
        sections = re.split(r"^WorldGen seed=", text, flags=re.M)[1:]
        for run, section in zip(runs, sections):
            run["zones"] = check_world_audit(section, path)
            if run["world"] in reference["worlds"] and run["passes"] != [p["name"] for p in reference["passes"]]:
                raise ValueError(f"{path}: GenPass order changed for {run['world']}")
    return runs


def collect_client_log(tml, folder, reconnect=False):
    marker = folder / "client-log.txt"
    filename = marker.read_text(encoding="utf-8-sig")
    if not re.fullmatch(r"client\d*\.log", filename):
        raise RuntimeError("Unexpected client log filename")
    source = tml / "tModLoader-Logs" / filename
    with source.open(encoding="utf-8-sig", errors="replace") as stream:
        if folder.name not in stream.read(16384):
            raise RuntimeError(f"Unrelated client log for {folder}")
    path = folder / ("reconnect.log" if reconnect else "client.log")
    shutil.copyfile(source, path)
    check_log(path)


def log_summary(path):
    counts = Counter()
    categories = Counter()
    hooks = {}
    replacements = set()
    contents = path.read_text(encoding="utf-8-sig", errors="replace")
    if not contents.strip():
        counts["emptyLog"] += 1
    for line in contents.splitlines():
        if "Error in ReceiveExtraAI" in line:
            counts["extraAI"] += 1
        if m := re.search(r"/(WARN|ERROR|FATAL)\]\s*\[([^\]]+)\]", line):
            counts[m[1]] += 1
            category = next((name for pattern, name in (
                ("has reference fields", "clone"), ("blocking on asset loading", "assetWait"),
                ("icon_small.png", "icon"), ("Silently Caught Exception", "caught"),
                ("Бесшумно пойманное исключение", "caught"), ("Console input not connected", "console"),
                ("deprecated", "deprecated")
            ) if pattern in line), "other")
            categories[f"{m[1]}/{m[2]}/{category}"] += 1
        elif "PatchId=" in line and " disabled" in line:
            counts["disabledPatch"] += 1
        elif "quarantineUntil=" in line:
            counts["packetFault"] += 1
        elif m := re.search(r"\]: (?:IL)?Hook (.+?) added by (\S+)(.*)", line):
            hooks.setdefault(m[1], set()).add(m[2])
            if "No orig delegate" in m[3]:
                replacements.add(m[1])
    for target in sorted(replacements):
        if len(hooks[target]) > 1:
            counts["hookConflict"] += 1
            categories[f"{target} ({', '.join(sorted(hooks[target]))})"] += 1
    return dict(name=path.name, profile=path.parent.name, counts=dict(counts), categories=dict(categories))


def check_log(path):
    result = log_summary(path)
    print(result["profile"], path.name, result["counts"], result["categories"], flush=True)
    if any(key != "WARN" for key in result["counts"]):
        raise RuntimeError(f"Failed log checks in {path}: {result['counts']}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--workshop", type=Path, default=os.getenv("IEO_WORKSHOP"))
    parser.add_argument("--update", action="store_true", help="Refresh repository pins after validation")
    parser.add_argument("--assemblies", action="store_true", help="Inspect DLL metadata with local tML references")
    parser.add_argument("--world-log", type=Path, action="append", default=[], help="Include an actual GenPass trace")
    parser.add_argument("--log", type=Path, action="append", default=[], help="Summarize tML or IEoOC log levels")
    parser.add_argument("--strict-logs", action="store_true", help="Reject warnings, errors, empty logs, disabled patches, hook conflicts, packet faults and failed world audits")
    args = parser.parse_args()
    if args.strict_logs and not (args.log or args.world_log):
        parser.error("--strict-logs requires at least one --log or --world-log")
    if not args.workshop or not args.workshop.is_dir():
        parser.error("Pass --workshop or set IEO_WORKSHOP to the 1281930 folder")
    out = ROOT / "artifacts/workshop88"
    out.mkdir(exist_ok=True, parents=True)
    dlls = out / "assemblies" if args.assemblies else None
    if dlls:
        dlls.mkdir(exist_ok=True)
    manifest = inventory()
    packages = {}
    batches = asset_batches()
    groups = manifest["sections"]
    ids = [wid for section in groups.values() for wid in section.values()]
    if len(ids) != 84 or len(set(ids)) != 84:
        parser.error("Expected 84 distinct Workshop IDs")
    errors = []
    for group in groups.values():
        for name, wid in group.items():
            try:
                folder = args.workshop / wid
                path = select(folder, name, manifest["tmlVersion"])
                if path.stem != name:
                    raise ValueError(f"Unexpected filename: {path.name}")
                packages[name] = dict(inspect(path, dlls, batches.get(name)), workshop=wid,
                                      folder=path.parent.relative_to(folder).as_posix(), sha256=digest(path))
            except (ValueError, OSError, KeyError, struct.error, zlib.error) as error:
                errors.append(f"{name}: {error}")
    for unknown in batches.keys() - packages.keys() - {"Terraria"}:
        errors.append(f"Unverified asset batch {unknown}")
    for name in LOCAL:
        build = (ROOT / f"mods/{name}/build.txt").read_text(encoding="utf-8-sig")
        fields = dict(re.findall(r"^(\w+)\s*=\s*(.+)$", build, re.M))
        packages[name] = dict(version=fields["version"], side=fields["side"],
                              **{k: [v.strip() for v in fields.get(k, "").split(",") if v.strip()] for k in LISTS})
    for name, package in packages.items():
        for field in ("modReferences", "weakReferences"):
            for ref in package[field]:
                dep, _, minimum = map(str.strip, ref.partition("@"))
                if dep not in packages:
                    if field == "modReferences":
                        errors.append(f"{name}: missing {dep}")
                elif minimum:
                    actual = version(packages[dep]["version"])
                    # The launcher handles precisely this weak reference in StartupHook.MatchEntropyReference.
                    if (field == "weakReferences" and name == "FargosSoulsModDLCRecreated" and
                            ref == "CalamityEntropy@4.0" and actual == (5, 0) and
                            package.get("sha256") == "87efc5005ea782ebc069e6cde9889c795f62a38b99dee4041171b23dfe939995" and
                            packages[dep].get("sha256") == "ba4d17e68c154dbe00065f1769f49b513fc059425950461830aa53f43f043a80"):
                        continue
                    if actual < version(minimum) or actual[0] != version(minimum)[0]:
                        errors.append(f"{name}: incompatible {ref} ({actual})")
    write(out / "inventory.json", packages)
    if errors:
        raise SystemExit("\n".join(errors))
    if len(packages) != 88:
        raise SystemExit("Duplicate internal name")
    if args.assemblies:
        analyze(out)
    if args.world_log:
        write(out / "genpasses.json", [run for log in args.world_log for run in pass_order(log, args.strict_logs)])
    if args.log:
        summaries = [log_summary(path) for path in args.log]
        write(out / "logs.json", summaries)
        for summary in summaries:
            print(summary["profile"], summary["name"], summary["counts"], summary["categories"])
        if args.strict_logs and any(s["counts"] for s in summaries):
            raise SystemExit("Logs did not pass the zero-warning check")
    manifest["versions"] = {name: package["version"] for name, package in packages.items()}
    manifest["sides"] = {name: package["side"] for name, package in packages.items()}
    files = {"MODLIST_MANIFEST": manifest}
    core = ("Content", "Libraries", "CrossMods", "QualityOfLife")
    for group, names in (("CORE", [n for g in core for n in groups[g]]),
                         ("GRAPHICS", [*groups["Graphics"], "FargowiltasMusic"]), ("RU", groups["Russian"])):
        files[group + "_TESTED"] = {name: {k: packages[name][k] for k in ("version", "folder", "sha256")}
                                    for name in sorted(names)}
    stale = False
    for key, data in files.items():
        path = ROOT / f"docs/{key}.json"
        before = read(path)
        if before != data:
            stale = True
            print(key, "changed:", ", ".join(n for n, v in data.items() if before.get(n) != v))
            if args.update:
                write(path, data)
    print(f"Checked {len(packages)} mods. Inventory: {out / 'inventory.json'}")
    if stale and not args.update:
        raise SystemExit("Pin mismatch, review before --update")


if __name__ == "__main__":
    main()
