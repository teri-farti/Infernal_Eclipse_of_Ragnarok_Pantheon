# Windows. Run from a built checkout, with TMODLOADER_PATH and IEO_WORKSHOP set.
[CmdletBinding(DefaultParameterSetName='Capture')]
param(
    [Parameter(ParameterSetName='Capture')][string]$World = 'artifacts/ArenaQA/Worlds/EclipseQA.wld',
    [Parameter(Mandatory,ParameterSetName='Import')][string]$From,
    [ValidateSet(1590,1680,1760)][int]$PantheonTick = 1680
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
if (!$From) {
    $old = $env:IEO_GALLERY
    try {
        $env:IEO_GALLERY = '1'
        Write-Host 'Keep the tModLoader window focused until it exits. QA uses a disposable world copy.'
        python "$PSScriptRoot/test_singleplayer.py" $World --unattended | Tee-Object -Variable transcript | Out-Host
        if ($LASTEXITCODE) { throw 'ClientQA failed. The previous gallery is unchanged.' }
        $From = ($transcript | Where-Object { $_ -like 'Single player *' } | Select-Object -First 1) -replace '^Single player ', ''
    }
    finally { $env:IEO_GALLERY = $old }
}
$From = (Resolve-Path $From).Path
$shots = [ordered]@{
    menu_black_hole = 'menu_black_hole'
    boss_pantheon_final = "PantheonBoss-$PantheonTick"
    boss_pantheon_collapse = "PantheonBoss-2630"
    ui_ieooc_perf_tools = 'ui_ieooc_perf_tools'
}
Add-Type -AssemblyName System.Drawing
foreach ($source in (@($shots.Values) + @('checklist','converter'))) {
    $image = [Drawing.Image]::FromFile("$From/$source.png")
    try {
        if ($image.Width -ne 1280 -or $image.Height -ne 720) { throw "Expected a 1280x720 frame for $source" }
    }
    finally { $image.Dispose() }
}
$docs = "$root/docs/screenshots"
$null = New-Item -ItemType Directory -Force $docs
foreach ($key in $shots.Keys) {
    Copy-Item -LiteralPath "$From/$($shots[$key]).png" -Destination "$docs/$key.png" -Force
}
# The two Codex tabs cannot be visible simultaneously. Present both at native scale.
$pair = [Drawing.Bitmap]::new(1770,636)
$graphics = [Drawing.Graphics]::FromImage($pair)
try {
    $graphics.Clear([Drawing.Color]::FromArgb(11,10,23))
    $x = 0
    foreach ($tab in 'checklist','converter') {
        $image = [Drawing.Image]::FromFile("$From/$tab.png")
        try {
            $graphics.DrawImage($image,[Drawing.Rectangle]::new($x,0,880,636),200,42,880,636,[Drawing.GraphicsUnit]::Pixel)
        }
        finally { $image.Dispose() }
        $x += 890
    }
    $pair.Save("$docs/ui_pantheon_checklist.png",[Drawing.Imaging.ImageFormat]::Png)
}
finally { $graphics.Dispose(); $pair.Dispose() }
foreach ($page in 'itch','steam/IEoOC','steam/IEoRP','steam/IEoL','steam/IEoRu') {
    $folder = New-Item -ItemType Directory -Force "$root/publish/$page/screenshots"
    foreach ($key in (@($shots.Keys) + 'ui_pantheon_checklist')) {
        Copy-Item -LiteralPath "$docs/$key.png" -Destination $folder.FullName -Force
    }
}
Write-Host "Gallery updated from $From"
