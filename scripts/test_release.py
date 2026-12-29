"""Exercise the shipped scripts in a temporary profile, including paths with spaces."""
from pathlib import Path
import subprocess
import sys
import tempfile
from zipfile import ZipFile
from build_release import LOCAL, PACK_VERSION

from stage_core import digest, read
from sync_modpacks import ROOT, inventory, manifests


def test(save):
    release = ROOT / "dist/release"
    packs = save / "Mods/ModPacks"
    packs.mkdir(parents=True)
    (save / "config.json").write_bytes(b'{"MusicVolume": 0.25}')
    sums = (release / "SHA256SUMS.txt").read_text().splitlines()
    expected_names = {f"{name}.tmod" for name in LOCAL}
    expected_names.update(f"InfernalEclipse_{edition}_v{PACK_VERSION}.zip" for edition in ("Core", "FullLight", "Core_RU", "FullLight_RU"))
    assert len(sums) == len(expected_names) and {line.split()[1] for line in sums} == expected_names
    assert {file.name for file in release.iterdir()} == expected_names | {"SHA256SUMS.txt"}
    for line in sums:
        checksum, name = line.split()
        assert checksum == digest(release / name)
        if name.endswith(".tmod"):
            continue
        with ZipFile(release / name) as archive:
            assert archive.testzip() is None
            archive.extractall(packs)
    for pack in packs.iterdir():
        assert (pack / "Play.cmd").exists() and (pack / "start_pack.py").exists()
        for mod in (pack / "Mods").glob("*.tmod"):
            assert digest(mod) == digest(release / mod.name)
        for shot in (ROOT / "docs/screenshots").glob("*.png"):
            assert digest(pack / "docs/screenshots" / shot.name) == digest(shot)
    for edition, count in (("Core", 73), ("FullLight", 85)):
        base = packs / ("InfernalEclipse_" + edition)
        merged = packs / (base.name + "_RU")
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
