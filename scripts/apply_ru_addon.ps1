param([Parameter(Mandatory=$true)][string]$Pack)
$ErrorActionPreference = 'Stop'
python (Join-Path $PSScriptRoot 'apply_ru_addon.py') $Pack
exit $LASTEXITCODE
