"""Capture the Russian menu and Codex using an isolated, automatically closing tML client."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

root = Path(__file__).resolve().parents[1]
tml = Path(os.environ["TMODLOADER_PATH"]).resolve()
artifacts = root / "artifacts"
parser = argparse.ArgumentParser(description=__doc__)
modes = parser.add_mutually_exclusive_group()
modes.add_argument("--deck", action="store_true", help="Simulate Steam Deck auto detection in the test child")
modes.add_argument("--base", action="store_true", help="Test the IEoRP menu without IEoL")
modes.add_argument("--safe", action="store_true", help="Simulate two interrupted boots")
modes.add_argument("--full-light", action="store_true", help="Include the pinned mods and installed resource packs")
args = parser.parse_args()
if args.full_light:
    output = subprocess.check_output([sys.executable, "scripts/stage_core.py", "--full-light"], cwd=root, text=True)
    save = Path(output.strip().splitlines()[-1])
    settings = json.loads((save / "config.json").read_text(encoding="utf-8"))
    names = json.loads((save / "Mods/enabled.json").read_text(encoding="utf-8"))
    local = ["IEoRu"]
else:
    save = Path(tempfile.mkdtemp(prefix="visual-test-", dir=artifacts))
    settings, names = {}, []
    local = ["IEoOC", "IEoRP", "IEoRu"]
    if not args.base:
        local.append("IEoL")
print(f"Test output in {save}", flush=True)
mods = save / "Mods"
mods.mkdir(exist_ok=True)
for mod in local:
    shutil.copyfile(artifacts / "tModLoader/Mods" / (mod + ".tmod"), mods / (mod + ".tmod"))
subprocess.run([
    "dotnet", "build", "tests/ClientQA/ClientQA.csproj", "-c", "Release",
    "-p:RunClientTests=true", "-p:BuildMod=true", f"-p:PackageRoot={save}"
], cwd=root, check=True)
(mods / "enabled.json").write_text(json.dumps(names + local + ["ClientQA"]), encoding="utf-8")
if args.safe:
    sentinel = dict(Stage="LoadingStarted", Failures=1, Suspect="IEoL.Menu.Test")
    (save / "IEoOC_BootSentinel.json").write_text(json.dumps(sentinel), encoding="utf-8")
settings.update(Language="ru-RU", LastLaunchedVersion=279, LastLaunchedTModLoaderVersion="2026.10.3.1",
                Fullscreen=False, DisplayWidth=1280, DisplayHeight=720, ResetDefaultUIScale=False,
                UIScale=1.0, VolumeMusic=0, VolumeSound=0, VolumeAmbient=0)
(save / "config.json").write_text(json.dumps(settings), encoding="utf-8")
cmd = ["dotnet", "tModLoader.dll", "-nosteam", "-noworkshop",
       "-tmlsavedirectory", str(save), "-modpath", str(mods)]
env = dict(os.environ, IEO_TEST_SAVE=str(save))
if args.deck:
    env["SteamDeck"] = "1"
with (save / "output.txt").open("wb") as log:
    status = subprocess.run(cmd, cwd=tml, env=env,
                            stdout=log, stderr=subprocess.STDOUT, timeout=480).returncode
result = save / "result.txt"
if not result.exists():
    raise SystemExit(f"Client exited with {status} before the probe ran. See {save / 'output.txt'}")
report = result.read_text(encoding="utf-8").splitlines()
print("\n".join(report))
required = {"PASS", "Кодекс Пантеона", f"Modal {args.safe}"}
if args.safe:
    required.update(['Menu IEoRP/PantheonModMenu', 'ready False'])
else:
    required.add("Profiler True")
    if args.base:
        required.add("Menu IEoRP/PantheonModMenu")
    else:
        required.update(["Menu IEoL/BlackHoleModMenu", "ready True", "failed False", "Battery True", "Released True"])
    if args.deck and "DeckPreset True" not in report:
        raise SystemExit("Expected the low-end Steam Deck rendering profile")
    if not args.full_light and not (save / "encounters.png").is_file():
        raise SystemExit("Missing encounter sprites")
    if args.full_light:
        required.update(["Packs 8", "Graphics 12", "RecipeBrowser True"])
    for tab in range(3):
        for scale in (50, 100, 200):
            if not (save / f"tab{tab}-{scale}.png").is_file():
                raise SystemExit(f"Missing tab {tab} at {scale}%")
if status or required.difference(report) or not (save / "main.png").is_file():
    raise SystemExit(f"Client checks failed, missing {required.difference(report)}")
with zipfile.ZipFile(next(save.glob("IEoOC_*.zip"))) as archive:
    if archive.testzip() or "mods.txt" not in archive.namelist():
        raise SystemExit("Invalid report")
