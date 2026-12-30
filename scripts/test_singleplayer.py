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
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--eater", action="store_true", help="Check book order, mod profile and Eater FPS")
    group.add_argument("--soul", action="store_true", help="Benchmark spawn and Devourer of Gods with Soul of Eternity at 2560x1440, 1x zoom")
    group.add_argument("--references", action="store_true", help="Capture four Workshop boss encounters")
    parser.add_argument("--unattended", action="store_true", help="Keep QA ticking on loss of focus")
    parser.add_argument("--qhd", action="store_true", help="Request a 2560x1440 back buffer")
    parser.add_argument("--zoom", type=float, choices=(1.0, 2.0), help="World zoom for the test client")
    args = parser.parse_args()
    world = args.world.resolve()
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
    if args.eater or os.getenv("IEO_EATER_TEST") == "1":
        # Match the target's Low quality setting and keep the standard HUD.
        config.update(GraphicsQuality=1)
    if os.getenv("IEO_GALLERY") == "1":
        config.update(GraphicsQuality=1, Language="ru-RU" if os.getenv("IEO_PANTHEON_QA") == "1" else "en-US",
                      ShowItemText=True)
    if args.qhd:
        config.update(DisplayWidth=2560, DisplayHeight=1440, Zoom=2.0)
    if args.zoom is not None:
        config.update(Zoom=args.zoom)
    if args.soul:
        config.update(DisplayWidth=2560, DisplayHeight=1440, Zoom=1.0, GraphicsQuality=1,
                      BackgroundParallax=100, LightingMode=3, FrameSkipMode=0)
    (save / "config.json").write_text(json.dumps(config), encoding="utf-8")
    env = environment(save / "IEoOC.Bootstrap.dll")
    env["IEO_SOLO_SAVE"] = str(save)
    if args.eater or args.soul:
        env["IEO_EATER_TEST"] = "1"
    if args.soul:
        env["IEO_SOUL_TEST"] = "1"
    if args.references:
        env["IEO_REFERENCE_FIGHTS"] = "1"
    if args.unattended:
        env["IEO_UNATTENDED"] = "1"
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
