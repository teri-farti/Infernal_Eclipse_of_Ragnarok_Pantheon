"""Generate tModLoader manifests from the versioned Workshop inventory."""
import argparse
import json
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
COUNTS = {"Content": 23, "Libraries": 12, "CrossMods": 22,
          "QualityOfLife": 14, "Graphics": 11, "Russian": 2}


def unique_object(pairs):
    result = dict(pairs)
    if len(result) != len(pairs):
        raise ValueError("Duplicate JSON key")
    return result


def inventory():
    path = ROOT / "docs/MODLIST_MANIFEST.json"
    data = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique_object)
    sections = data["sections"]
    if {key: len(group) for key, group in sections.items()} != COUNTS:
        raise ValueError("Unexpected section names or sizes")
    mods = {name: wid for group in sections.values() for name, wid in group.items()}
    resources = data["resourcePacks"]
    ids = [*mods.values(), *resources]
    if len(set(map(str.casefold, mods))) != 84 or len(resources) != 9 or len(set(ids)) != 93:
        raise ValueError("Expected 84 distinct mods and 9 distinct resource packs")
    if not all(re.fullmatch(r"[1-9][0-9]*", wid) for wid in ids):
        raise ValueError("Invalid Workshop ID")
    if not re.fullmatch(r"[0-9]+(?:\.[0-9]+){3}", data["tmlVersion"]):
        raise ValueError("Invalid tModLoader version")

    # The order in build.txt is intentional, including case-sensitive internal names.
    expected = ", ".join(["Daybreak", *sections["Content"], *sections["CrossMods"], "RecipeBrowser"])
    build = (ROOT / "mods/IEoRP/build.txt").read_text(encoding="utf-8").splitlines()
    for field in ("weakReferences", "sortAfter"):
        if f"{field} = {expected}" not in build:
            raise ValueError(f"Update IEoRP/build.txt {field} to match the inventory")
    return data


def manifests(data, overlay):
    groups = data["sections"]
    core = {name: wid for key in ("Content", "Libraries", "CrossMods", "QualityOfLife")
            for name, wid in groups[key].items()}
    packs = {
        "Core": (core, ["IEoOC", "IEoRP"]),
        "FullLight": ({**core, **groups["Graphics"]}, ["IEoOC", "IEoRP", "IEoL"]),
        "RU_Addon": (groups["Russian"], ["IEoRu"]),
    }
    if overlay:
        base, local = packs[overlay]
        packs = {overlay + "_RU": ({**base, **groups["Russian"]}, local + ["IEoRu"])}
    for edition, (external, local) in packs.items():
        parent = ROOT / ("artifacts/ModPacks" if overlay else "modpacks")
        folder = parent / ("InfernalEclipse_" + edition)
        yield folder / "Mods/enabled.json", json.dumps([*external, *local], indent=2) + "\n"
        yield folder / "Mods/install.txt", "".join(wid + "\n" for wid in external.values())
        yield folder / "Mods/tmlversion.txt", data["tmlVersion"]
        pins = {name: dict(version=data["versions"][name], side=data["sides"][name]) for name in [*external, *local]}
        yield folder / "versions.json", json.dumps(pins, indent=2) + "\n"
        full = edition.startswith("FullLight")
        configs = {}
        if edition != "RU_Addon":
            # Balanced uses the native optimization fields. Safe Boot and the sync guard
            # are always installed, and the profiler starts only on command.
            configs.update(
                IEoOC_OptimizationConfig=dict(VisualBudget=True, DensityThreshold=96, OpacityFloor=0.25,
                    Warmup=True, WarmupMs=2, TextureLimit=96, LowPowerAudio=False, ShowSoftCapTooltips=True),
                HighFPSSupport_Config=dict(motionInterpolation=True, limitFPS=False,
                    allowTickRateModification=False, tickRate=60, backgroundTileOptimization=True,
                    blackTileOptimization=True,
                    lightingPhase3Optimization=True, solidTileOptimization=True),
                # Avoid rescanning every accessory effect on every equip update.
                FargowiltasSouls_ClientConfig=dict(ItemDisabledTooltip=False),
                Redemption_RedeConfigClient=dict(DisableMPWarning=True),
                RagnarokMod_ClientConfig=dict(StartText=False),
                SOTS_SOTSConfig=dict(lowFidelityMode=True),
                ContinentOfJourney_CoJConfigsClient=dict(WeatherVisualOverlayAlpha=0.0),
                IEoOC_RebalanceConfig=dict(Balance="PantheonStandard"),
                IEoOC_CompatibilityConfig=dict(Quarantine=True, PrioritySync=True, Reconnect=True,
                    SplitSummonCooldowns=True, SplitOtherCooldowns=False),
                IEoOC_WorldProtectionConfig=dict(Snapshots=5, ProtectStructures=True, SmoothSeams=True,
                    ChestGuard=True, RecoverBosses=True),
                IEoRP_MenuConfig=dict(SelectPantheon=not full),
                SubworldLibrary_Config=dict(PreloadSubservers=False),
                CalamityBardHealer_BalanceConfig=dict(generalItemBalanceChanges=False),
                ThoriumRework_ItemReworksConfig=dict(ChampionsRebuttal=False))
        if "IEoRu" in local:
            configs["IEoRu_LocalizationConfig"] = dict(ContributorMode=False, FillGaps=True)
        if full:
            configs["RealisticSky_RealisticSkyConfig"] = dict(PerformanceMode=True,
                NightSkyStarCount=4000, DisableEffectsDuringBossFights=True, RealisticClouds=False)
            configs["Lights_LightsConfig"] = dict(UseBloom=False, BloomCounts=1)
            configs["IEoL_VisualConfig"] = dict(Profile="Automatic", BatteryFallback=True,
                SelectBlackHole=True, MenuMusic="BlackHole", LensScale=1.0, MenuFps="0", PixelBands=True)
            resources = [dict(FileName=wid, Enabled=True, SortingOrder=i)
                         for i, wid in enumerate(data["resourcePacks"])]
            yield folder / "ResourcePacks/enabled.json", json.dumps(resources, indent=2) + "\n"
        for name, config in configs.items():
            yield folder / f"ModConfigs/{name}.json", json.dumps(config, indent=2) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Fail on missing or stale files")
    parser.add_argument("--with-ru", choices=["Core", "FullLight"], help="Export merged pack under artifacts")
    args = parser.parse_args()
    stale = False
    for path, content in manifests(inventory(), args.with_ru):
        if args.check:
            if not path.is_file() or path.read_bytes() != content.encode("utf-8"):
                print("Missing or stale:", path.relative_to(ROOT), file=sys.stderr)
                stale = True
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(content.encode("utf-8"))
    return int(stale)


if __name__ == "__main__":
    sys.exit(main())
