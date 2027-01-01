"""Exercise the shipped scripts in a temporary profile, including paths with spaces."""
import argparse
import os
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
    collections = inventory()["collections"]
    assert len(set(collections.values())) == len(collections) == 4
    for pack in packs.iterdir():
        assert (pack / "Play.cmd").exists() and (pack / "Play.sh").exists()
        assert (pack / "Launcher/Launcher.dll").is_file()
        assert "python" not in (pack / "Play.cmd").read_text().lower()
        assert set(read(pack / "Launcher/packages.json")) == set(read(pack / "Mods/enabled.json"))
        links = (pack / "Workshop.html").read_text(encoding="utf-8")
        edition = pack.name.removeprefix("InfernalEclipse_")
        collection = f'https://steamcommunity.com/sharedfiles/filedetails/?id={collections[edition]}'
        assert f'class="open" href="{collection}"' in links
        assert ("Подписаться на всё" if edition.endswith("_RU") else "Subscribe to all") in links
        for doc in ("README.md", f"docs/RELEASE_NOTES_{PACK_VERSION.replace('.', '_')}.md"):
            archive = f"{pack.name}_v{PACK_VERSION}.zip"
            assert any(archive in row and collection in row
                       for row in (pack / doc).read_text(encoding="utf-8").splitlines())
        ids = (pack / "Mods/install.txt").read_text().splitlines()
        resource_id = inventory()["resourceCollection"]
        if edition.startswith("FullLight"):
            resources = read(pack / "ResourcePacks/enabled.json")
            assert len(resources) == 9
            assert f'filedetails/?id={resource_id}"' in links.split("<details>")[0]
            ids.append(resource_id)
            ids.extend(entry["FileName"] for entry in resources)
        else:
            assert resource_id not in links and not (pack / "ResourcePacks").exists()
        assert links.count("filedetails/?id=") == len(ids) + 1
        assert all(f'filedetails/?id={wid}"' in links for wid in ids)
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
                assert [p["SortingOrder"] for p in config["ResourcePacks"]] == list(range(9))
            assert read(save / "ModConfigs/IEoOC_WorldProtectionConfig.json")["Snapshots"] == 5
            assert read(pack / "ModConfigs/RagnarokMod_ClientConfig.json")["StartText"] is False
    assert len(list(save.glob("IE-backup-*/config.json"))) == 4


def test_portable(folder):
    release = ROOT / "dist/portable"
    sums = dict(line.split()[::-1] for line in (release / "SHA256SUMS.txt").read_text().splitlines())
    assert len(sums) == 4
    env = os.environ.copy()
    if os.name == "nt":
        env["PATH"] = os.path.join(os.environ["SystemRoot"], "System32")
    for edition, count in (("Core", 73), ("Core_RU", 76), ("FullLight", 85), ("FullLight_RU", 88)):
        pack = folder / f"InfernalEclipse_{edition}"
        name = f"{pack.name}_Portable_v{PACK_VERSION}.zip"
        assert digest(release / name) == sums[name]
        with ZipFile(release / name) as archive:
            assert not any(path.endswith(".py") for path in archive.namelist())
            archive.extractall(folder)
        cmd = ["cmd.exe", "/d", "/c", "Play.cmd"] if os.name == "nt" else ["bash", "Play.sh"]
        cmd += ["--check", "--workshop", str(folder / "empty workshop")]
        subprocess.run(cmd, cwd=pack, env=env, check=True)
        save = pack / "Save"
        enabled = read(save / "Mods/enabled.json")
        assert enabled == read(pack / "Mods/enabled.json") and len(enabled) == count
        assert {file.stem for file in (pack / "Mods").glob("*.tmod")} == set(enabled)
        settings = read(save / "config.json")
        assert settings["LastLaunchedTModLoaderVersion"] == (pack / "Mods/tmlversion.txt").read_text().strip()
        assert Path(settings["ModPackActive"]) == pack / "Mods"
        assert settings["Language"] == ("ru-RU" if edition.endswith("_RU") else "en-US")
        if edition.startswith("FullLight"):
            assert len(settings["ResourcePacks"]) == 9
            for entry in settings["ResourcePacks"]:
                resource = save / "ResourcePacks" / entry["FileName"]
                assert (resource / "pack.json").is_file() and (resource / "Content").is_dir()
        if edition == "Core_RU":
            preset = save / "ModConfigs/IEoOC_WorldProtectionConfig.json"
            preset.write_bytes(b'{"Snapshots": 6}')
            subprocess.run(cmd, cwd=pack, env=env, check=True)
            assert read(preset)["Snapshots"] == 6
            (pack / "Mods/Fargowiltas.tmod").write_bytes(b"corrupt")
            failure = subprocess.run(cmd, cwd=pack, env=env, capture_output=True)
            assert failure.returncode and b"Fargowiltas.tmod" in failure.stderr


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--portable", action="store_true")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="IE release ") as folder:
        if args.portable:
            test_portable(Path(folder).resolve() / "Тест игры")
        else:
            test(Path(folder).resolve())
    print("Release profiles OK")
