"""Validate all release files before pushing any itch.io channel."""
import argparse
import re
import shutil
import subprocess
from pathlib import Path
from tempfile import TemporaryDirectory

from build_release import LOCAL, ROOT, PACK_VERSION as VERSION
from stage_core import digest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", help="Existing itch.io owner/project slug")
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()
    if not re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9_-]*/[a-zA-Z0-9][a-zA-Z0-9_-]*", args.project):
        parser.error("Use owner/project without a scheme, channel or trailing slash")
    release = ROOT / "dist/release"
    packs = {"core-modpack": "Core", "full-light-modpack": "FullLight", "core-ru": "Core_RU", "full-light-ru": "FullLight_RU"}
    uploads = {channel: release / f"InfernalEclipse_{edition}_v{VERSION}.zip" for channel, edition in packs.items()}
    files = [*uploads.values(), *(release / f"{mod}.tmod" for mod in LOCAL)]
    lines = (release / "SHA256SUMS.txt").read_text().splitlines()
    if len(lines) != len(files) or set(lines) != {f"{digest(path)}  {path.name}" for path in files}:
        raise SystemExit("Release checksum mismatch. No channels pushed.")
    if not args.dry_run and not shutil.which("butler"):
        raise SystemExit("Install butler from https://itch.io/docs/butler/ and run butler login")
    with TemporaryDirectory(prefix="IE-tmods-") as directory:
        for mod in LOCAL:
            shutil.copyfile(release / f"{mod}.tmod", Path(directory) / f"{mod}.tmod")
        uploads["individual-tmods"] = Path(directory)
        for channel, path in uploads.items():
            command = ["butler", "push", str(path), f"{args.project}:{channel}", "--userversion", VERSION]
            print(subprocess.list2cmdline(command), flush=True)
            if not args.dry_run:
                subprocess.run(command, check=True)


if __name__ == "__main__":
    main()
