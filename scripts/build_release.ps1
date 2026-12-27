$ErrorActionPreference = 'Stop'
python (Join-Path $PSScriptRoot 'build_release.py')
exit $LASTEXITCODE
