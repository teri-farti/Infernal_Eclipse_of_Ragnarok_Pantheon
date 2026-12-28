param([switch]$CompileOnly)

$ErrorActionPreference = 'Stop'
$solution = Join-Path $PSScriptRoot '../InfernalEclipseEcosystem.sln'
$buildMod = -not $CompileOnly
dotnet build (Join-Path $PSScriptRoot 'IEoOC.Bootstrap') -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet build $solution -c Release -m:1 "-p:BuildMod=$buildMod"
exit $LASTEXITCODE
