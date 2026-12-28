"""Load a copy of a generated world with the complete RU pack, then verify the summon recipe."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

from launch_ieooc import environment
from inspect_workshop_88 import check_log, collect_client_log
from stage_core import read
from sync_modpacks import ROOT, inventory


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("world", type=Path)
    world = parser.parse_args().world.resolve()
    if world.suffix != ".wld" or not world.with_suffix(".twld").is_file():
        parser.error("Expected a .wld and matching .twld")
    tml = Path(os.environ["TMODLOADER_PATH"]).resolve()
    stage = subprocess.check_output([sys.executable, "scripts/stage_core.py", "--full-light", "--ru"],
                                    cwd=ROOT, text=True)
    save = Path(stage.strip().splitlines()[-1])
    print("Single player", save, flush=True)
    subprocess.run(["dotnet", "build", "scripts/IEoOC.Bootstrap", "-c", "Release", "-o", str(save)],
                   cwd=ROOT, check=True)
    (save / "Worlds").mkdir()
    for extension in (".wld", ".twld"):
        shutil.copyfile(world.with_suffix(extension), save / "Worlds" / ("SoloQA" + extension))
    subprocess.run(["dotnet", "build", "tests/ClientQA", "-c", "Release", "-p:RunClientTests=true",
                    "-p:BuildMod=true", f"-p:PackageRoot={save}"], cwd=ROOT, check=True)
    mods = save / "Mods"
    enabled = mods / "enabled.json"
    enabled.write_text(json.dumps(read(enabled) + ["ClientQA"]), encoding="utf-8")
    config = read(save / "config.json")
    config.update(LastLaunchedVersion=279, LastLaunchedTModLoaderVersion=inventory()["tmlVersion"],
                  Fullscreen=False, DisplayWidth=1280, DisplayHeight=720, ResourcePacks=[],
                  VolumeMusic=0, VolumeSound=0, VolumeAmbient=0)
    (save / "config.json").write_text(json.dumps(config), encoding="utf-8")
    env = environment(save / "IEoOC.Bootstrap.dll")
    env["IEO_SOLO_SAVE"] = str(save)
    with (save / "output.txt").open("wb") as stream:
        subprocess.run(["dotnet", "tModLoader.dll", "-nosteam", "-noworkshop", "-tmlsavedirectory", str(save),
                        "-modpath", str(mods)], cwd=tml, env=env, stdout=stream, stderr=subprocess.STDOUT,
                       check=True, timeout=600)
    result = (save / "solo.txt").read_text(encoding="utf-8")
    print(result)
    collect_client_log(tml, save)
    check_log(save / "output.txt")
    check_log(save / "IEoOC_Diagnostics.log")
    if "PASS" not in result.splitlines():
        raise SystemExit("Single-player probe failed")


if __name__ == "__main__":
    main()
