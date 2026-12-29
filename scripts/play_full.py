"""Launch a verified FullLight profile with existing characters and restore the ordinary mod list."""
import argparse
from contextlib import contextmanager
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

from launch_ieooc import environment, companion


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, data):
    with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as f:
        f.write((json.dumps(data, ensure_ascii=False, indent=2) + "\n").encode())
    Path(f.name).replace(path)


@contextmanager
def session(save, pack):
    config, active = save / "config.json", save / "Mods/enabled.json"
    initial, enabled = read(config), read(pack / "enabled.json")
    if len(set(enabled)) != 88 or len(enabled) != 88 or any(
            Path(name).name != name or not (pack / (name + ".tmod")).is_file() for name in enabled):
        raise ValueError("Expected 88 local mods in the FullLight directory")
    backup = save / "IE-before-FullLight"
    # Exclusive creation also guards against a second launch. Leave the backup
    # untouched after a power loss, so the original profile can be recovered.
    if backup.exists():
        raise RuntimeError(f"FullLight is running or recovery is needed. Check {backup}")
    backup.mkdir()
    shutil.copy2(config, backup / "config.json")
    shutil.copy2(active, backup / "enabled.json")
    try:
        write(config, {**initial, "ModPackActive": str(pack)})
        write(active, enabled)
        yield
    finally:
        # Keep in-game changes to controls, audio, resolution and language.
        try:
            current = read(config)
        except (FileNotFoundError, json.JSONDecodeError):
            current = None
        if not isinstance(current, dict) or current == {**initial, "ModPackActive": str(pack)}:
            shutil.copy2(backup / "config.json", config)
        else:
            if "ModPackActive" in initial:
                current["ModPackActive"] = initial["ModPackActive"]
            else:
                current.pop("ModPackActive", None)
            write(config, current)
        shutil.copy2(backup / "enabled.json", active)
        (backup / "enabled.json").unlink()
        (backup / "config.json").unlink()
        backup.rmdir()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tml", type=Path, required=True)
    parser.add_argument("--save", type=Path, required=True)
    parser.add_argument("--pack", type=Path, required=True)
    args = parser.parse_args()
    save, tml = args.save.resolve(), args.tml.resolve()
    env = environment(companion())
    if not (tml / "tModLoader.dll").is_file():
        parser.error("Pass the tModLoader installation directory")
    with session(save, args.pack.resolve()):
        return subprocess.call(["dotnet", "tModLoader.dll", "-tmlsavedirectory", str(save)],
                               cwd=tml, env=env)


if __name__ == "__main__":
    raise SystemExit(main())
