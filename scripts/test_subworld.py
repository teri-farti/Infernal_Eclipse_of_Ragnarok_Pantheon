"""Enter a disposable subworld and return via IEoOC's chat command in single player."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from stage_core import digest, read

root = Path(__file__).resolve().parents[1]
tml = Path(os.environ["TMODLOADER_PATH"]).resolve()
artifacts = root / "artifacts"
save = Path(tempfile.mkdtemp(prefix="subworld-", dir=artifacts))
print(f"Test output in {save}", flush=True)
mods = save / "Mods"
mods.mkdir()
names = ["IEoRP", "IEoOC", "SubworldLibrary", "SubworldQA"]
for name in names[:2]:
    shutil.copyfile(artifacts / "tModLoader/Mods" / (name + ".tmod"), mods / (name + ".tmod"))
pin = read(root / "docs/CORE_TESTED.json")["SubworldLibrary"]
sections = read(root / "docs/MODLIST_MANIFEST.json")["sections"]
workshop = next(group["SubworldLibrary"] for group in sections.values() if "SubworldLibrary" in group)
source = Path(os.environ["IEO_WORKSHOP"]) / workshop / pin["folder"] / "SubworldLibrary.tmod"
if digest(source) != pin["sha256"]:
    raise SystemExit("Unexpected SubworldLibrary version")
shutil.copyfile(source, mods / source.name)
(mods / "enabled.json").write_text(json.dumps(names), encoding="utf-8")
(save / "ModConfigs").mkdir()
(save / "ModConfigs/SubworldLibrary_Config.json").write_text('{"PreloadSubservers":false}', encoding="utf-8")
settings = dict(Language="en-US", LastLaunchedVersion=279, LastLaunchedTModLoaderVersion="2026.10.3.1",
                Fullscreen=False, DisplayWidth=1280, DisplayHeight=720, ResetDefaultUIScale=False,
                UIScale=1.0, VolumeMusic=0, VolumeSound=0, VolumeAmbient=0)
(save / "config.json").write_text(json.dumps(settings), encoding="utf-8")
cmd = ["dotnet", "tModLoader.dll", "-nosteam", "-noworkshop",
       "-tmlsavedirectory", str(save), "-modpath", str(mods)]
# Let tML resolve the library reference from the pinned .tmod without a separate DLL.
subprocess.run(cmd + ["-build", str(root / "tests/SubworldQA")], cwd=tml, check=True, timeout=180)
output = subprocess.check_output([sys.executable, "scripts/test_multiplayer.py", "--mini", "--world-only"],
                                 text=True, cwd=root)
donor = Path(next(line[7:] for line in output.splitlines() if line.startswith("server ")))
worlds = save / "Worlds"
worlds.mkdir()
expected = {}
for ext in ("wld", "twld"):
    name = "NetworkQA." + ext
    shutil.copyfile(donor / "Worlds" / name, worlds / name)
    expected[name] = digest(worlds / name)
with (save / "output.txt").open("wb") as log:
    status = subprocess.run(cmd, cwd=tml, env=dict(os.environ, IEO_SUBWORLD_SAVE=str(save)),
                            stdout=log, stderr=subprocess.STDOUT, timeout=300).returncode
result = save / "result.txt"
report = result.read_text(encoding="utf-8").splitlines() if result.exists() else []
print("\n".join(report))
if status or report != ["Loading world", "Entering", "Calling unstuck", "PASS"]:
    raise SystemExit(f"Subworld probe failed, see {save / 'output.txt'}")
backup, = (worlds / "IEoOC_Snapshots/NetworkQA").glob("snapshot-*")
if any(digest(backup / name) != checksum for name, checksum in expected.items()):
    raise SystemExit("Wrong pre-entry snapshot")
print("Pre-entry snapshot OK")
