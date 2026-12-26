param([switch]$CompileOnly)

$ErrorActionPreference = 'Stop'
$solution = Join-Path $PSScriptRoot '../InfernalEclipseEcosystem.sln'
$buildMod = -not $CompileOnly
dotnet build $solution -c Release -m:1 "-p:BuildMod=$buildMod"
exit $LASTEXITCODE
