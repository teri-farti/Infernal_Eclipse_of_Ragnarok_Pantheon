"""Loopback reconnect and world protection test. All profiles and worlds are disposable."""
import argparse
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import zipfile

from stage_core import digest, read
from inspect_workshop_88 import check_log, collect_client_log, pass_order

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "artifacts"


def stage(role, mini, full):
    server = role == "server"
    if mini:
        save = Path(tempfile.mkdtemp(prefix="net-", dir=ART))
        (save / "Mods").mkdir()
        release = Path(os.environ.get("IEO_RELEASE_MODS", ART / "tModLoader/Mods"))
        for name in ("IEoRP", "IEoOC"):
            shutil.copyfile(release / f"{name}.tmod", save / f"Mods/{name}.tmod")
        enabled = ["IEoRP", "IEoOC"]
    else:
        flags = {"server": ["--mixed-server"], "Alpha": ["--client"], "Beta": ["--full-light", "--ru"]}
        if full:
            flags[role] = ["--full-light", "--ru"]
        output = subprocess.check_output([sys.executable, "scripts/stage_core.py", *flags[role]], cwd=ROOT, text=True)
        save = Path(output.strip().splitlines()[-1])
        enabled = read(save / "Mods/enabled.json")
        if server and full:
            for package in Path(read(save / "config.json")["ModPackActive"]).glob("*.tmod"):
                package.rename(save / "Mods" / package.name)
            (save / "config.json").unlink()
        # Match the two reload-required overrides observed on the pinned Core server.
        for key, setting in [("CalamityBardHealer_BalanceConfig", "generalItemBalanceChanges"),
                             ("ThoriumRework_ItemReworksConfig", "ChampionsRebuttal")]:
            (save / f"ModConfigs/{key}.json").write_text(json.dumps({setting: False}), encoding="utf-8")
    if not server:
        config = {"Language": "en-US"} if mini else read(save / "config.json")
        config.update(LastLaunchedVersion=279, LastLaunchedTModLoaderVersion="2026.10.3.1",
                      Fullscreen=False, DisplayWidth=1280, DisplayHeight=720, ResourcePacks=[],
                      VolumeMusic=0, VolumeSound=0, VolumeAmbient=0)
        (save / "config.json").write_text(json.dumps(config), encoding="utf-8")
    shutil.copyfile(ART / "tModLoader/Mods/EncounterQA.tmod", save / "Mods/EncounterQA.tmod")
    (save / "Mods/enabled.json").write_text(json.dumps(enabled + ["EncounterQA"]), encoding="utf-8")
    print(role, save, flush=True)
    return save


def check_generation(folder):
    path = folder / "IEoOC_WorldGen_NetworkQA.log"
    trace = pass_order(path, strict=True)[-1]
    print(trace["world"], len(trace["passes"]), "passes", trace["zones"], flush=True)


def check_world(folder, mini):
    if not mini:
        check_generation(folder)
        log = (folder / "mp.txt").read_text(encoding="utf-8")
        if log.count("extra AI ") != 11:
            raise RuntimeError("Missing ExtraAI round trips")
    backup, = (folder / "Worlds/IEoOC_Snapshots/NetworkQA").glob("snapshot-*")
    for ext in ("wld", "twld"):
        name = f"NetworkQA.{ext}"
        if digest(backup / name) != digest(folder / "Worlds" / name):
            raise RuntimeError(f"Snapshot changed {name}")
    report, = folder.glob("IEoOC_Reports/IEoOC_*.zip")
    with zipfile.ZipFile(report) as archive:
        if archive.testzip() or not all(archive.read(k) for k in
                ["IEoOC_Diagnostics.log", "WorldGen.log", "worldaudit.txt", "diff.txt", "patches.txt"]):
            raise RuntimeError("Incomplete report")
        audit = archive.read("worldaudit.txt").decode()
        if ("dungeon [Terraria] Repaired" if mini else "lab [Redemption] Repaired") not in audit:
            raise RuntimeError(audit)
        if " Missing " in audit or "BoundsOverlap=" in audit or len(audit.splitlines()) != (4 if mini else 17):
            raise RuntimeError("Incomplete world audit")
        manifest = archive.read("diff.txt").decode()
        for name in ("IEoOC", "IEoRP"):
            checksum = digest(folder / f"Mods/{name}.tmod").upper()
            if not re.search(rf"^mod/{name} [^ ]+ {checksum}$", manifest, re.M):
                raise RuntimeError(f"Manifest hash differs for {name}")
        print(audit, flush=True)


def check_net_ids(alpha, beta):
    data = read(ROOT / "docs/MODLIST_MANIFEST.json")
    expected = {"IEoL", "IEoRu", *data["sections"]["Graphics"], *data["sections"]["Russian"]}
    width = len(expected)
    reference = None
    for folder, joins in ((alpha, 2), (beta, 1)):
        text = (folder / "IEoOC_Diagnostics.log").read_text(encoding="utf-8-sig")
        rows = re.findall(r" Guard (\w+) side=(\w+) NetID=(-?\d+) state=([\w-]+)", text)
        if len(rows) % width:
            raise RuntimeError(f"Incomplete NetID audit: {folder}")
        observed = 0
        for start in range(0, len(rows), width):
            batch = rows[start:start + width]
            if {r[0] for r in batch} != expected:
                raise RuntimeError("Missing or duplicated client-side mod")
            if all(net == "-1" for _, _, net, _ in batch):
                continue  # PostSetupContent, before parity negotiation
            ids = {}
            for name, side, net, state in batch:
                if data["sides"][name] != side:
                    raise RuntimeError(f"Incorrect side for {name}: {side}")
                if side == "Client":
                    if net != "-1" or state != "client":
                        raise RuntimeError(f"Client-only mod got NetID {net}: {name}")
                elif int(net) < 0 or state != {"Both": "synchronized", "NoSync": "negotiated"}[side]:
                    raise RuntimeError(f"Unpaired mod: {name}")
                else:
                    ids[name] = int(net)
            if len(set(ids.values())) != len(ids) or reference is not None and ids != reference:
                raise RuntimeError(f"NetID mismatch: {ids}, expected {reference}")
            reference = ids
            observed += 1
        if observed != joins:
            raise RuntimeError(f"Expected {joins} handshakes, found {observed}")
    print("NetID parity OK", reference, flush=True)


def check_clients(alpha, beta, mini, full):
    # Counts in mp.txt include both ModLoader and EncounterQA.
    expected = [(alpha, "Alpha", 2, 4 if mini else 75), (beta, "Beta", 1, 4 if mini else 83)]
    if full:
        check_net_ids(alpha, beta)
        expected = [(alpha, "Alpha", 2, 90), (beta, "Beta", 1, 90)]
    for folder, role, count, roster in expected:
        log = (folder / "mp.txt").read_text(encoding="utf-8")
        print(log)
        for path in (folder / "output.txt", folder / "second.txt", folder / "IEoOC_Diagnostics.log"):
            if path.exists():
                check_log(path)
        if log.splitlines().count(f"joined {role} mods={roster}") != count:
            raise RuntimeError(f"Unexpected roster or join count for {role}")
        if len(re.findall(r"(?:Differences:|Число расхождений —) 0$", log, re.M)) != count:
            raise RuntimeError(f"Diff failed for {role}")
        if not mini and not full and role == "Beta" and ("connecting Beta mods=90" not in log or "tML parity reload" not in log):
            raise RuntimeError("The FullLight RU client did not exercise the parity check")
        if mini and ("saw damage " not in log or "saw repair " not in log):
            raise RuntimeError(f"Missing repair sync for {role}")
        if not mini and "Flylad received" not in log:
            raise RuntimeError(f"Missing Flylad synchronization for {role}")
        hit = re.search(rf"hit {role} tick=(\d+) damage=(\d+) repeated=(\d+)", log)
        if not hit or not int(hit[2]) or int(hit[3]):
            raise RuntimeError(f"Missing hit or repeat damage for {role}")

    # Only accept a snapshot after the reconnect, never one received on first entry.
    log = (alpha / "mp.txt").read_text(encoding="utf-8").rsplit("joined Alpha", 1)[-1]
    check_reconnect(log)
    print("PASS reconnect")


def check_reconnect(log):
    # GetPhase is sampled on the first live combat tick after joining. GetSnapshot
    # retains the server's join packet, even when the next volley is seconds later.
    state = r"\((\d+), \{X:(-?\d+) Y:(-?\d+) Width:(\d+) Height:(\d+)\}, (\d+), False\)"
    first = re.search(r"^combat " + state + r"$", log, re.M)
    result = re.search(r"^snapshot " + state +
                       r" ai=(\d+),(\d+),(-?\d+),(-?\d+) bolts=(\d+) unique=(\d+)$", log, re.M)
    if not first or not result or first.start() >= result.start():
        raise RuntimeError("Missing or invalid reconnect state")
    *initial, joined_at = map(int, first.groups())
    phase, x, y, w, h, timer, live_phase, clock, cx, cy, bolts, unique = map(int, result.groups())
    if (initial != [phase, x, y, w, h] or abs(joined_at - timer) > 60 or (w, h) != (2200, 1320) or
            phase != live_phase or clock < joined_at - 60 or
            (cx, cy) != (x + w // 2, y + h // 2)):
        raise RuntimeError("Snapshot and live boss state differ")
    if bolts <= 0 or bolts != unique:
        raise RuntimeError("Missing or duplicated bolts")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--full", action="store_true", help="FullLight RU on both sides, plus the test probe")
    mode.add_argument("--mini", action="store_true", help="Only IEoRP and IEoOC plus the probe")
    parser.add_argument("--world-only", action="store_true")
    parser.add_argument("--join-only", action="store_true",
                        help="Check FullLight RU join, mod parity and the Redemption warning with one client")
    parser.add_argument("--size", type=int, default=1, choices=[1, 2, 3])
    parser.add_argument("--seed", default="12345")
    parser.add_argument("--reuse", type=Path, help="Copy a previously generated NetworkQA world and trace")
    parser.add_argument("--parallel-clients", action="store_true", help="Load both clients together on high-memory hosts")
    args = parser.parse_args()
    if args.join_only and (not args.full or args.world_only or args.parallel_clients):
        parser.error("--join-only needs --full and one client")
    tml = Path(os.environ["TMODLOADER_PATH"]).resolve()
    subprocess.run(["dotnet", "build", "tests/EncounterQA/EncounterQA.csproj", "-c", "Release",
                    "-p:RunEncounterTests=true", "-p:BuildMod=true"], cwd=ROOT, check=True)
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = str(sock.getsockname()[1])
    password = secrets.token_hex(12)
    processes = {}

    def collect_log():
        marker = server / "server-log.txt"
        if marker.is_file():
            filename = marker.read_text(encoding="utf-8-sig")
            if not re.fullmatch(r"server\d*\.log", filename):
                raise RuntimeError("Unexpected server log filename")
            shutil.copyfile(tml / "tModLoader-Logs" / filename, server / "output.txt")

    def start(folder, role, again=False):
        command = ["dotnet", "tModLoader.dll", "-nosteam", "-noworkshop",
                   "-tmlsavedirectory", str(folder), "-modpath", str(folder / "Mods")]
        if role == "server":
            command += ["-server", "-ip", "127.0.0.1", "-port", port, "-noupnp", "-pass", password,
                        "-world", str(folder / "Worlds/NetworkQA.wld"), "-autocreate", str(args.size),
                        "-worldname", "NetworkQA", "-seed", args.seed]
        env = dict(os.environ, IEO_NETWORK_SAVE=str(folder), IEO_NETWORK_ROLE=role,
                   IEO_PORT=port, IEO_PASSWORD=password, IEO_RECONNECT="1" if again else "0")
        if not args.mini:
            from launch_ieooc import environment
            env = environment(server / "IEoOC.Bootstrap.dll", env)
        if args.mini and not args.world_only and not again:
            env["IEO_REPAIR_DIR"] = str(server)
        if role == "server" and os.name == "nt":
            # Terraria calls Console.Clear and reads Console.In. A pipe or DEVNULL
            # triggers a console IOException in the server even in a healthy world.
            info = subprocess.STARTUPINFO()
            info.dwFlags |= subprocess.STARTF_USESHOWWINDOW
            info.wShowWindow = subprocess.SW_HIDE
            processes[role] = subprocess.Popen(command, cwd=tml, env=env, startupinfo=info,
                                               creationflags=subprocess.CREATE_NEW_CONSOLE)
            return
        with (folder / ("second.txt" if again else "output.txt")).open("wb") as stream:
            processes[role] = subprocess.Popen(command, cwd=tml, env=env, stdin=subprocess.DEVNULL,
                                               stdout=stream, stderr=subprocess.STDOUT)

    def wait(folder, key, timeout=660, *, offset=0):
        path = folder / "mp.txt"
        until = time.monotonic() + timeout
        while time.monotonic() < until:
            if path.exists():
                messages = path.read_text(encoding="utf-8")[offset:]
                if "FAIL " in messages:
                    raise RuntimeError(messages)
                if key in messages:
                    return
            for role, child in processes.items():
                if child.poll() is not None:
                    raise RuntimeError(f"{role} exited before {key}")
                # The remaining client must stay in the fight during reconnect.
                if role == "Beta" and folder != beta and (beta / "mp.txt").exists():
                    if "FAIL " in (beta / "mp.txt").read_text(encoding="utf-8"):
                        raise RuntimeError(f"Beta failed while waiting for {key}")
            time.sleep(1)
        raise TimeoutError(f"{folder} waiting for {key}")

    server = stage("server", args.mini, args.full)
    if args.reuse:
        (server / "Worlds").mkdir(exist_ok=True)
        for name in ("Worlds/NetworkQA.wld", "Worlds/NetworkQA.twld", "IEoOC_WorldGen_NetworkQA.log"):
            shutil.copyfile(args.reuse / name, server / name)
    if not args.mini:
        subprocess.run(["dotnet", "build", "scripts/IEoOC.Bootstrap", "-c", "Release",
                        "-o", str(server)], cwd=ROOT, check=True)
    start(server, "server")
    try:
        wait(server, "report ", 1000)
        check_world(server, args.mini)
        if args.world_only:
            return
        alpha = stage("Alpha", args.mini, args.full)
        beta = None if args.join_only else stage("Beta", args.mini, args.full)
        for client in (alpha,) if beta is None else (alpha, beta):
            active = client / "Mods" if args.mini else Path(read(client / "config.json")["ModPackActive"])
            # Keep the original server build for the duration of a long world generation.
            for name in ("IEoOC", "IEoRP", "EncounterQA"):
                package = name + ".tmod"
                target = client / "Mods" if name == "EncounterQA" else active
                shutil.copyfile(server / "Mods" / package, target / package)
        start(alpha, "Alpha")
        if args.join_only:
            wait(alpha, "diff ", 900)
            (alpha / "test-switch").touch()
            wait(alpha, "Pantheon client switch confirmed", 45)
            log = (alpha / "mp.txt").read_text(encoding="utf-8")
            if ("joined Alpha mods=90" not in log.splitlines() or
                    "Redemption MP notice absent, chat present, saved opt-out=True" not in log.splitlines() or
                    not re.search(r"(?:Differences:|Число расхождений —) 0$", log, re.M)):
                raise RuntimeError(log)
            check_log(alpha / "IEoOC_Diagnostics.log")
            print("PASS FullLight join and Redemption HUD", flush=True)
            return
        if args.parallel_clients:
            # tML chooses its next free log filename during startup. Stagger the
            # launch so the second process observes the first client's file lock.
            wait_path = alpha / "IEoOC_Diagnostics.log"
            deadline = time.monotonic() + 120
            while not wait_path.exists() and time.monotonic() < deadline and processes["Alpha"].poll() is None:
                time.sleep(1)
        else:
            wait(alpha, "joined Alpha", 900)
        start(beta, "Beta")
        if args.parallel_clients:
            wait(alpha, "joined Alpha", 900)
        wait(beta, "joined Beta", 1500)
        if args.full:
            (alpha / "test-switch").touch()
            wait(alpha, "Pantheon client switch confirmed", 45)
        (server / "clients-ready").touch()
        if args.mini:
            wait(server, "both saw repair", 180)
            if len(list((server / "Worlds/IEoOC_Snapshots/NetworkQA").glob("snapshot-*"))) != 2:
                raise RuntimeError("Expected a second pre-repair snapshot")
        wait(beta, "combat ", 1500)
        wait(alpha, "combat ", 60)
        time.sleep(3)
        lost = processes.pop("Alpha")
        lost.kill()
        lost.wait()
        collect_client_log(tml, alpha)
        time.sleep(8)
        offset = len((alpha / "mp.txt").read_text(encoding="utf-8"))
        start(alpha, "Alpha", True)
        wait(alpha, "snapshot ", 900, offset=offset)
        wait(alpha, "diff ", 60, offset=offset)
        wait(beta, "diff ", 60)
        check_clients(alpha, beta, args.mini, args.full)
    finally:
        (server / "stop").touch()
        for role, child in processes.items():
            if role != "server" and child.poll() is None:
                child.kill()
                child.wait()
        try:
            processes["server"].wait(90)
        except subprocess.TimeoutExpired:
            processes["server"].kill()
            processes["server"].wait()
            raise
        finally:
            if os.name == "nt":
                collect_log()
        if sys.exc_info()[0] is None:
            if not args.world_only:
                collect_client_log(tml, alpha, reconnect=not args.join_only)
                if beta is not None:
                    collect_client_log(tml, beta)
            check_log(server / "output.txt")
            check_log(server / "IEoOC_Diagnostics.log")


if __name__ == "__main__":
    main()
