"""Run the test-only mod against a freshly generated local world, never a player's saves."""
import json
import os
from pathlib import Path
import secrets
import shutil
import subprocess
import tempfile
import zipfile

root = Path(__file__).resolve().parents[1]
tml = Path(os.environ["TMODLOADER_PATH"]).resolve()
artifacts = root / "artifacts"
save = Path(tempfile.mkdtemp(prefix="server-test-", dir=artifacts))
mods = save / "Mods"
mods.mkdir()
print(f"Test output in {save}", flush=True)
source = Path(os.environ.get("IEO_RELEASE_MODS", artifacts / "tModLoader" / "Mods"))
for mod in ("IEoOC.tmod", "IEoRP.tmod"):
    shutil.copyfile(source / mod, mods / mod)
subprocess.run([
    "dotnet", "build", "tests/EncounterQA/EncounterQA.csproj", "-c", "Release",
    "-p:RunEncounterTests=true", "-p:BuildMod=true", f"-p:PackageRoot={save}"
], cwd=root, check=True)
(mods / "enabled.json").write_text(json.dumps(["IEoOC", "IEoRP", "EncounterQA"]), encoding="utf-8")
cmd = [
    "dotnet", "tModLoader.dll", "-server", "-nosteam", "-noworkshop",
    "-tmlsavedirectory", str(save), "-modpath", str(mods), "-ip", "127.0.0.1",
    "-port", "55585", "-noupnp", "-pass", secrets.token_hex(12),
    "-world", str(save / "Worlds" / "EclipseQA.wld"), "-autocreate", "1",
    "-worldname", "EclipseQA", "-seed", "12345"
]
with (save / "output.txt").open("wb") as log:
    exit_code = subprocess.run(cmd, cwd=tml, env=dict(os.environ, IEO_TEST_SAVE=str(save)),
                               stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT,
                               timeout=240).returncode
result = save / "result.txt"
if not result.exists():
    raise SystemExit(f"Server exited with {exit_code} before the probe ran. See {save / 'output.txt'}")
report = result.read_text(encoding="utf-8")
print(report)
if exit_code or not report.splitlines()[-1].startswith("PASS bolts="):
    raise SystemExit("Server checks failed")
report_file, = save.glob("IEoOC_Reports/IEoOC_*.zip")
with zipfile.ZipFile(report_file) as archive:
    diagnostic = archive.read("IEoOC_Diagnostics.log").decode("utf-8")
    for marker in [r"C:\Users\<USER>\Worlds", "/Users/<USER>/Worlds", "/home/<USER>/Worlds"]:
        if marker not in diagnostic:
            raise SystemExit("Report did not mask test path " + marker)
    if any(name in diagnostic for name in ("ProbeWin", "ProbeMac", "ProbeLinux")):
        raise SystemExit("Username in exported report")
print("Report paths redacted OK")
