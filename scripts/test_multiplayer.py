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

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "artifacts"


def stage(role, mini):
    server = role == "server"
    if mini:
        save = Path(tempfile.mkdtemp(prefix="net-", dir=ART))
        (save / "Mods").mkdir()
        for name in ("IEoRP", "IEoOC"):
            shutil.copyfile(ART / f"tModLoader/Mods/{name}.tmod", save / f"Mods/{name}.tmod")
        enabled = ["IEoRP", "IEoOC"]
    else:
        flags = {"server": ["--mixed-server"], "Alpha": ["--client"], "Beta": ["--full-light", "--ru"]}
        output = subprocess.check_output([sys.executable, "scripts/stage_core.py", *flags[role]], cwd=ROOT, text=True)
        save = Path(output.strip().splitlines()[-1])
        enabled = read(save / "Mods/enabled.json")
        # Match the two reload-required overrides observed on the pinned Core server.
        for key, setting in [("CalamityBardHealer_BalanceConfig", "generalItemBalanceChanges"),
                             ("ThoriumRework_ItemReworksConfig", "ChampionsRebuttal")]:
            (save / f"ModConfigs/{key}.json").write_text(json.dumps({setting: False}), encoding="utf-8")
    if not server:
        config = {"Language": "en-US"} if mini else read(save / "config.json")
        config.update(LastLaunchedVersion=279, LastLaunchedTModLoaderVersion="2026.10.3.1",
                      Fullscreen=False, DisplayWidth=1280, DisplayHeight=720,
                      VolumeMusic=0, VolumeSound=0, VolumeAmbient=0)
        (save / "config.json").write_text(json.dumps(config), encoding="utf-8")
    shutil.copyfile(ART / "tModLoader/Mods/EncounterQA.tmod", save / "Mods/EncounterQA.tmod")
    (save / "Mods/enabled.json").write_text(json.dumps(enabled + ["EncounterQA"]), encoding="utf-8")
    print(role, save, flush=True)
    return save


def check_world(folder, mini):
    if not mini:
        log = (folder / "mp.txt").read_text(encoding="utf-8")
        if "Error in ReceiveExtraAI" in (folder / "output.txt").read_text(encoding="utf-8", errors="replace"):
            raise RuntimeError("Server ExtraAI read error")
        if log.count("extra AI ") != 5:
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
        if " Missing " in audit or len(audit.splitlines()) != (4 if mini else 14):
            raise RuntimeError("Incomplete world audit")
        manifest = archive.read("diff.txt").decode()
        for name in ("IEoOC", "IEoRP"):
            checksum = digest(folder / f"Mods/{name}.tmod").upper()
            if not re.search(rf"^mod/{name} [^ ]+ {checksum}$", manifest, re.M):
                raise RuntimeError(f"Manifest hash differs for {name}")
        print(audit, flush=True)


def check_clients(alpha, beta, mini):
    # Counts in mp.txt include both ModLoader and EncounterQA.
    expected = [(alpha, "Alpha", 2, 4 if mini else 75), (beta, "Beta", 1, 4 if mini else 83)]
    for folder, role, count, roster in expected:
        log = (folder / "mp.txt").read_text(encoding="utf-8")
        print(log)
        for path in (folder / "output.txt", folder / "second.txt"):
            if path.exists() and "Error in ReceiveExtraAI" in path.read_text(encoding="utf-8", errors="replace"):
                raise RuntimeError(f"ExtraAI read error in {path}")
        if log.splitlines().count(f"joined {role} mods={roster}") != count:
            raise RuntimeError(f"Unexpected roster or join count for {role}")
        if len(re.findall(r"(?:Differences:|Число расхождений —) 0$", log, re.M)) != count:
            raise RuntimeError(f"Diff failed for {role}")
        if not mini and role == "Beta" and ("connecting Beta mods=90" not in log or "tML parity reload" not in log):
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
    result = re.search(r"snapshot \((\d+), \{X:(-?\d+) Y:(-?\d+) Width:(\d+) Height:(\d+)\}, "
                       r"(\d+), False\) ai=(\d+),(\d+),(-?\d+),(-?\d+) bolts=(\d+) unique=(\d+)", log)
    if not result:
        raise RuntimeError("Missing or invalid reconnect state")
    phase, x, y, w, h, timer, live_phase, clock, cx, cy, bolts, unique = map(int, result.groups())
    if (phase != live_phase or abs(clock - timer) > 60 or (w, h) != (2200, 1320) or
            (cx, cy) != (x + w // 2, y + h // 2)):
        raise RuntimeError("Snapshot and live boss state differ")
    if bolts <= 0 or bolts != unique:
        raise RuntimeError("Missing or duplicated bolts")
    print("PASS reconnect")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mini", action="store_true", help="Only IEoRP and IEoOC plus the probe")
    parser.add_argument("--world-only", action="store_true")
    parser.add_argument("--size", type=int, default=1, choices=[1, 2, 3])
    parser.add_argument("--seed", default="12345")
    args = parser.parse_args()
    tml = Path(os.environ["TMODLOADER_PATH"]).resolve()
    subprocess.run(["dotnet", "build", "tests/EncounterQA/EncounterQA.csproj", "-c", "Release",
                    "-p:RunEncounterTests=true", "-p:BuildMod=true"], cwd=ROOT, check=True)
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = str(sock.getsockname()[1])
    password = secrets.token_hex(12)
    processes = {}

    def start(folder, role, again=False):
        command = ["dotnet", "tModLoader.dll", "-nosteam", "-noworkshop",
                   "-tmlsavedirectory", str(folder), "-modpath", str(folder / "Mods")]
        if role == "server":
            command += ["-server", "-ip", "127.0.0.1", "-port", port, "-noupnp", "-pass", password,
                        "-world", str(folder / "Worlds/NetworkQA.wld"), "-autocreate", str(args.size),
                        "-worldname", "NetworkQA", "-seed", args.seed]
        env = dict(os.environ, IEO_NETWORK_SAVE=str(folder), IEO_NETWORK_ROLE=role,
                   IEO_PORT=port, IEO_PASSWORD=password)
        if args.mini and not args.world_only and not again:
            env["IEO_REPAIR_DIR"] = str(server)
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
            time.sleep(1)
        raise TimeoutError(f"{folder} waiting for {key}")

    server = stage("server", args.mini)
    start(server, "server")
    try:
        wait(server, "report ", 1000)
        check_world(server, args.mini)
        if args.world_only:
            return
        alpha = stage("Alpha", args.mini)
        beta = stage("Beta", args.mini)
        start(alpha, "Alpha")
        wait(alpha, "joined Alpha", 900)
        start(beta, "Beta")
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
        time.sleep(8)
        offset = len((alpha / "mp.txt").read_text(encoding="utf-8"))
        start(alpha, "Alpha", True)
        wait(alpha, "snapshot ", 900, offset=offset)
        wait(alpha, "diff ", 60, offset=offset)
        wait(beta, "diff ", 60)
        check_clients(alpha, beta, args.mini)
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


if __name__ == "__main__":
    main()
