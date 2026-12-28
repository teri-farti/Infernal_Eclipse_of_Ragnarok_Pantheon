"""Exercise the shipped scripts in a temporary profile, including paths with spaces."""
from pathlib import Path
import subprocess
import sys
import tempfile
from zipfile import ZipFile

from stage_core import digest, read
from sync_modpacks import ROOT, inventory, manifests


def test(save):
    release = ROOT / "dist/release"
    packs = save / "Mods/ModPacks"
    packs.mkdir(parents=True)
    (save / "config.json").write_bytes(b'{"MusicVolume": 0.25}')
    sums = (release / "SHA256SUMS.txt").read_text().splitlines()
    assert len(sums) == 3
    for line in sums:
        checksum, name = line.split()
        assert name.endswith("_v1.1.0.zip")
        assert checksum == digest(release / name)
        with ZipFile(release / name) as archive:
            archive.extractall(packs)
    addon = packs / "InfernalEclipse_RU_Addon"
    for edition, count in (("Core", 73), ("FullLight", 85)):
        base = packs / ("InfernalEclipse_" + edition)
        merged = packs / (base.name + "_RU")
        subprocess.run([sys.executable, addon / "apply_ru_addon.py", base], check=True)
        for expected, contents in manifests(inventory(), edition):
            path = merged / expected.relative_to(ROOT / "artifacts/ModPacks" / merged.name)
            assert path.read_bytes() == contents.encode(), path
        for pack in (base, merged):
            assert (pack / "IEoOC.Bootstrap.dll").is_file() and (pack / "launch_ieooc.py").is_file()
            assert (pack / "docs/V1_1_0_BUGFIX_AUDIT.md").stat().st_size > 0
            subprocess.run([sys.executable, "apply_profile.py", "../../.."], cwd=pack, check=True)
            enabled = read(save / "Mods/enabled.json")
            catalog = inventory()
            assert read(pack / "versions.json") == {
                m: {"version": catalog["versions"][m], "side": catalog["sides"][m]} for m in enabled
            }
            assert len(enabled) == count + (3 if pack == merged else 0)
            assert {p.stem for p in (pack / "Mods").glob("*.tmod")} == {m for m in enabled if m.startswith("IEo")}
            config = read(save / "config.json")
            assert config["MusicVolume"] == 0.25 and Path(config["ModPackActive"]) == pack
            if pack == merged:
                assert config["Language"] == "ru-RU"
            if edition == "FullLight":
                assert [p["SortingOrder"] for p in config["ResourcePacks"]] == list(range(8))
            assert read(save / "ModConfigs/IEoOC_WorldProtectionConfig.json")["Snapshots"] == 5
    assert len(list(save.glob("IE-backup-*/config.json"))) == 4


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="IE release ") as folder:
        test(Path(folder).resolve())
    print("Release profiles OK")
