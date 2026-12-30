"""Capture the menu and Codex using an isolated, automatically closing tML client."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time
import zipfile

from stage_core import digest, read

root = Path(__file__).resolve().parents[1]
tml = Path(os.environ["TMODLOADER_PATH"]).resolve()
artifacts = root / "artifacts"
parser = argparse.ArgumentParser(description=__doc__)
modes = parser.add_mutually_exclusive_group()
modes.add_argument("--deck", action="store_true", help="Simulate Steam Deck auto detection in the test child")
modes.add_argument("--packs", action="store_true", help="Load the installed texture packs with just the local mods")
modes.add_argument("--base", action="store_true", help="Test the IEoRP menu without IEoL")
modes.add_argument("--safe", action="store_true", help="Interrupt two isolated boots, then reset Safe Boot")
modes.add_argument("--full-light", action="store_true", help="Include the pinned mods and installed resource packs")
modes.add_argument("--core", action="store_true", help="Include pinned Core packages")
modes.add_argument("--reload", action="store_true", help="Reload the pinned render event subscribers")
parser.add_argument("--language", choices=["en-US", "ru-RU"], default="ru-RU")
args = parser.parse_args()
ru = args.language == "ru-RU"
if args.full_light or args.core:
    stage = [sys.executable, "scripts/stage_core.py", "--full-light" if args.full_light else "--client"]
    if ru:
        stage.append("--ru")
    output = subprocess.check_output(stage, cwd=root, text=True)
    save = Path(output.strip().splitlines()[-1])
    settings = json.loads((save / "config.json").read_text(encoding="utf-8"))
    names = json.loads((save / "Mods/enabled.json").read_text(encoding="utf-8"))
    local = []
else:
    save = Path(tempfile.mkdtemp(prefix="visual-test-", dir=artifacts))
    settings, names = {}, []
    local = ["IEoOC", "IEoRP"] + (["IEoRu"] if ru else [])
    if not args.base:
        local.append("IEoL")
print(f"Test output in {save}", flush=True)
mods = save / "Mods"
mods.mkdir(exist_ok=True)
if local:
    # Pin this build even when Steam has a higher version of the same mod.
    pack = save / "LocalVisualQA"
    pack.mkdir()
    settings["ModPackActive"] = str(pack)
for mod in local:
    shutil.copyfile(artifacts / "tModLoader/Mods" / (mod + ".tmod"), pack / (mod + ".tmod"))
if args.reload:
    groups = read(root / "docs/MODLIST_MANIFEST.json")["sections"]
    ids = {key: value for group in groups.values() for key, value in group.items()}
    pins = read(root / "docs/CORE_TESTED.json")
    for mod in ("StructureHelper", "FixRetroLighting", "EbonianMod", "CalamityHunt"):
        source = Path(os.environ["IEO_WORKSHOP"]) / ids[mod] / pins[mod]["folder"] / (mod + ".tmod")
        if digest(source) != pins[mod]["sha256"]:
            raise SystemExit(f"Unexpected version of {mod}")
        shutil.copyfile(source, mods / source.name)
        names.append(mod)
subprocess.run([
    "dotnet", "build", "tests/ClientQA/ClientQA.csproj", "-c", "Release",
    "-p:RunClientTests=true", "-p:BuildMod=true", f"-p:PackageRoot={save}"
], cwd=root, check=True)
(mods / "enabled.json").write_text(json.dumps(names + local + ["ClientQA"]), encoding="utf-8")
if args.packs:
    packs = read(root / "docs/MODLIST_MANIFEST.json")["resourcePacks"]
    settings["ResourcePacks"] = [{"FileName": key, "Enabled": True, "SortingOrder": i}
                                for i, key in enumerate(packs)]
settings.update(Language=args.language, LastLaunchedVersion=279, LastLaunchedTModLoaderVersion="2026.10.3.1",
                Fullscreen=False, DisplayWidth=1280, DisplayHeight=720, ResetDefaultUIScale=False,
                UIScale=1.0, VolumeMusic=0, VolumeSound=0, VolumeAmbient=0)
(save / "config.json").write_text(json.dumps(settings), encoding="utf-8")
cmd = ["dotnet", "tModLoader.dll", "-nosteam", "-noworkshop",
       "-tmlsavedirectory", str(save), "-modpath", str(mods)]
env = dict(os.environ, IEO_TEST_SAVE=str(save))
if args.full_light or args.core:
    from launch_ieooc import environment, companion
    env = environment(companion(), env)
if args.reload:
    env["IEO_TEST_RELOAD"] = "1"
if args.deck:
    env["SteamDeck"] = "1"
if args.safe:
    marker = save / "IEoOC_BootSentinel.json"
    for failures in range(2):
        with (save / f"interrupted-{failures}.txt").open("wb") as stream:
            child = subprocess.Popen(cmd, cwd=tml, env=env, stdout=stream, stderr=subprocess.STDOUT)
            deadline = time.monotonic() + 180
            try:
                while child.poll() is None and time.monotonic() < deadline:
                    state = read(marker) if marker.exists() else {}
                    if state.get("Stage") == "LoadingStarted" and state.get("Failures") == failures:
                        print(f"Interrupting test boot at count {failures}", flush=True)
                        break
                    time.sleep(.025)
                else:
                    raise SystemExit(f"Failed to observe test boot {failures} in {save}")
            finally:
                if child.poll() is None:
                    child.kill()
                child.wait()
    env["IEO_TEST_SAFE"] = "1"
with (save / "output.txt").open("wb") as log:
    status = subprocess.run(cmd, cwd=tml, env=env,
                            stdout=log, stderr=subprocess.STDOUT, timeout=480).returncode
result = save / "result.txt"
if not result.exists():
    raise SystemExit(f"Client exited with {status} before the probe ran. See {save / 'output.txt'}")
report = result.read_text(encoding="utf-8").splitlines()
print("\n".join(report))
if "PASS" not in report:
    raise SystemExit(f"Client probe failed, see {result}")
required = {"PASS", "Кодекс Пантеона" if ru else "Pantheon Codex", f"Modal {args.safe}"}
if json.loads((save / "IEoOC_BootSentinel.json").read_text(encoding="utf-8")) != {
        "Stage": "CleanBoot", "Failures": 0, "Suspect": ""}:
    raise SystemExit("Boot marker not reset")
if args.full_light or args.core:
    required.update(["Menu clock OK", "Homeward keybind OK", "RecipeBrowser True", f"Roster {len(names)}"])
    diagnostics = (save / "IEoOC_Diagnostics.log").read_text(encoding="utf-8")
    for hook in ("JourneyMenuClock", "HomewardKeybind"):
        if f"PatchId=Client/{hook} active" not in diagnostics:
            raise SystemExit(f"Missing client hook {hook}")
    if args.full_light:
        required.add("Rarity shaders 6")
        if "PatchId=Client/PrettyShaderFiles active" not in diagnostics or "already been registered!" in (
                save / "output.txt").read_text(encoding="utf-8", errors="replace"):
            raise SystemExit("Check shader registration")
    if ru:
        required.add("Translations True")
if args.packs or args.full_light:
    required.update(["Packs 9", "Theme Auto dark=True"])
elif not args.base and not args.core:
    required.add("Theme Auto dark=False")
if args.safe:
    required.update(["Menu IEoRP/PantheonModMenu", "ready False", "Reset requested",
                     "Menu IEoL/BlackHoleModMenu", "ready True", "Modal False", "Camera and inventory OK"])
    if report.count("Reset requested") != 1 or not (save / "safe.png").is_file():
        raise SystemExit("Expected one Safe Boot recovery")
else:
    required.update(["Profiler True", "Camera and inventory OK", "Hostile and telegraph excluded"])
    if args.deck:
        required.add("Profiler draw bytes for 32 frames 0")
    if ru:
        required.add("HJSON OK")
    if args.reload:
        required.update(["Reload requested", "Render subscriptions OK", "Resize OK"])
        diagnostics = (save / "IEoOC_Diagnostics.log").read_text(encoding="utf-8")
        if report.count("Reload requested") != 3 or sum(line.startswith("Retained instances ") for line in report) != 3:
            raise SystemExit("Missing reload generations")
        for hook in ("Client/EbonianResolution", "Client/HuntTileTargets", "JsonModMetadata",
                     "TypeDescriptorModMetadata"):
            if diagnostics.count(f"PatchId={hook} active") != 4 or f"Detach PatchId={hook}" in diagnostics:
                raise SystemExit(f"Check reload of {hook}")
    if args.base or args.core:
        required.add("Menu IEoRP/PantheonModMenu")
    else:
        required.update(["Menu IEoL/BlackHoleModMenu", "ready True", "failed False", "Battery True", "Released True"])
    if args.deck and "DeckPreset True" not in report:
        raise SystemExit("Expected the low-end Steam Deck rendering profile")
    if not args.full_light and not (save / "encounters.png").is_file():
        raise SystemExit("Missing encounter sprites")
    if args.full_light:
        required.update(["Packs 9", "Graphics 12", "RecipeBrowser True"])
    for tab in range(2):
        for scale in (50, 100, 200):
            if not (save / f"tab{tab}-{scale}.png").is_file():
                raise SystemExit(f"Missing tab {tab} at {scale}%")
if status or required.difference(report) or not (save / "main.png").is_file():
    raise SystemExit(f"Client checks failed, missing {required.difference(report)}")
with zipfile.ZipFile(next(save.glob("IEoOC_Reports/IEoOC_*.zip"))) as archive:
    if archive.testzip() or not {"mods.txt", "diff.txt", "IEoOC_Diagnostics.log", "WorldGen.log",
                                "worldaudit.txt", "patches.txt"}.issubset(archive.namelist()):
        raise SystemExit("Invalid report")
