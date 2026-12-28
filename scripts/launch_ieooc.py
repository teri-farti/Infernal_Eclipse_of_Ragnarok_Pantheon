"""Run tModLoader with the IEoOC pre-load compatibility component in this child only."""
import argparse
import os
from pathlib import Path
import subprocess
import sys


def environment(bootstrap, source=None):
    if not bootstrap.is_file():
        raise FileNotFoundError(f"Build IEoOC.Bootstrap or extract a complete pack: {bootstrap}")
    env = dict(os.environ if source is None else source)
    hooks = env.get("DOTNET_STARTUP_HOOKS", "").split(os.pathsep)
    env["DOTNET_STARTUP_HOOKS"] = os.pathsep.join(dict.fromkeys(filter(None, [*hooks, str(bootstrap.resolve())])))
    return env


def companion():
    here = Path(__file__).resolve().parent
    if here.name == "scripts":
        here = here / "IEoOC.Bootstrap/bin/Release/net8.0"
    return here / "IEoOC.Bootstrap.dll"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tml", type=Path, default=os.getenv("TMODLOADER_PATH"))
    parser.add_argument("args", nargs=argparse.REMAINDER, help="Pass tML arguments after --")
    args = parser.parse_args()
    if not args.tml or not (args.tml / "tModLoader.dll").is_file():
        parser.error("Pass --tml or set TMODLOADER_PATH")
    flags = args.args[1:] if args.args[:1] == ["--"] else args.args
    return subprocess.call(["dotnet", "tModLoader.dll", *flags], cwd=args.tml, env=environment(companion()))


if __name__ == "__main__":
    sys.exit(main())
