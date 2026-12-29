$ErrorActionPreference = 'Stop'

function Get-GameFolders {
    if ($env:TMODLOADER_PATH) { $env:TMODLOADER_PATH }
    $steam = (Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if (!$steam) { $steam = [Environment]::GetFolderPath('ProgramFilesX86') + '\Steam' }
    "$steam\steamapps\common\tModLoader"
    $vdf = "$steam\steamapps\libraryfolders.vdf"
    if (Test-Path -LiteralPath $vdf) {
        foreach ($line in [IO.File]::ReadLines($vdf)) {
            if ($line -match '^\s*"path"\s+"([^"]+)"') {
                $matches[1].Replace('\\','\') + '\steamapps\common\tModLoader'
            }
        }
    }
}

$index = [Array]::IndexOf($args, '--tml')
if ($index -ge 0) {
    $tml = $args[$index + 1]
} else {
    $tml = Get-GameFolders | Where-Object { Test-Path -LiteralPath "$_\tModLoader.dll" } | Select-Object -First 1
}
if (!$tml -or !(Test-Path -LiteralPath "$tml\tModLoader.dll")) {
    throw 'Install Terraria and tModLoader in Steam or run Play.cmd --tml "D:\SteamLibrary\steamapps\common\tModLoader".'
}
if ($args -notcontains '--check' -and (Get-CimInstance Win32_Process -Filter "Name='dotnet.exe' OR Name='tModLoader.exe'" |
        Where-Object { $_.CommandLine -match 'tModLoader\.dll|tModLoader\.exe' })) {
    throw 'Close the other tModLoader session before launching.'
}
$runtime = "$tml\dotnet\dotnet.exe"
if (!(Test-Path -LiteralPath $runtime)) {
    # A fresh Windows Steam install ships the runtime as a ZIP until first launch.
    $config = Get-Content -Raw -LiteralPath "$tml\tModLoader.runtimeconfig.json" | ConvertFrom-Json
    $version = [version]$config.runtimeOptions.framework.version
    $archive = "$tml\LaunchUtils\dotnet-runtime-$version-win-x64.zip"
    if (!(Test-Path -LiteralPath $archive)) {
        throw 'Start tModLoader once in Steam to finish setup, close it, then open Play.cmd again.'
    }
    $cache = "$PSScriptRoot\Runtime-$version"
    if (!(Test-Path -LiteralPath $cache)) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $temp = "$cache-$PID"
        [IO.Compression.ZipFile]::ExtractToDirectory($archive, $temp)
        [IO.Directory]::Move($temp, $cache)
    }
    $runtime = "$cache\dotnet.exe"
    if ($index -lt 0) { $args += @('--tml', $tml) }
}
& $runtime "$PSScriptRoot\Launcher.dll" @args
exit $LASTEXITCODE
