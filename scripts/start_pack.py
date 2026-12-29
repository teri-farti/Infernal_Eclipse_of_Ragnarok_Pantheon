"""Forward old command lines to Play when updating an extracted profile."""
import os
from pathlib import Path
import subprocess
import sys


def main():
    root = Path(__file__).resolve().parent
    launcher = root / ("Play.cmd" if os.name == "nt" else "Play.sh")
    if not (root / "Launcher/Launcher.dll").is_file():
        sys.exit("Extract the complete Portable ZIP and run Play from that folder.")
    command = [str(launcher)] if os.name == "nt" else ["bash", str(launcher)]
    return subprocess.call([*command, *sys.argv[1:]])


if __name__ == "__main__":
    raise SystemExit(main())
