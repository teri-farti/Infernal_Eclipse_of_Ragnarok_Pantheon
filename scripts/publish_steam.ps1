#requires -Version 7.2
# tML 2026.10.3.1 restricts -publish to Server mods. Use its Steamworks.NET
# client for the first upload, metadata and gallery. SteamCMD can refresh covers.
using namespace Steamworks
[CmdletBinding()]
param(
    [string]$Tml = $env:TMODLOADER_PATH,
    [switch]$Publish,
    [switch]$Resume,
    [switch]$DryRun,
    [UInt64]$CollectionId,
    [ValidatePattern('^[A-Za-z0-9_]+$')][string]$SteamCmdLogin
)
$ErrorActionPreference = 'Stop'
if ($DryRun -and $Publish) { throw 'Choose either -DryRun or -Publish' }
$root = (Resolve-Path "$PSScriptRoot/..").Path
$release = "$root/dist/release"
$assets = "$root/publish/steam"
$mods = 'IEoOC','IEoRP','IEoL','IEoRu'
$version = '1.7.0'
$loader = '2026.10.3.1'
$branch = '2026.10'
$homeUrl = 'https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon'
$state = "$root/artifacts/steam-v$version"
$hashes = Get-Content "$release/SHA256SUMS.txt"
$info = @{}
$features = @{
    IEoOC = @('Utilities','Quality of Life','Gameplay Tweaks')
    IEoRP = @('New Content','Gameplay Tweaks')
    IEoL = @('Visual Tweaks','Audio Tweaks')
    IEoRu = @('Localization','Russian')
}

function Assert-WorkshopStep($ok, $step) {
    if (!$ok) { throw "Steam rejected $step" }
}

# Workshop rejects individual previews at 1 MB. Keep generated files outside
# the mod content folders and retain the original PNGs for documentation.
$previewLimit = 1000000
function Get-WorkshopPreview([IO.FileInfo]$Source) {
    if ($Source.Length -lt $previewLimit) { return $Source }
    $cache = "$state/previews"
    $null = New-Item -ItemType Directory -Force $cache
    $path = "$cache/$($Source.BaseName).jpg"
    $image = [Drawing.Image]::FromFile($Source.FullName)
    try { $image.Save($path, [Drawing.Imaging.ImageFormat]::Jpeg) }
    finally { $image.Dispose() }
    $result = Get-Item -LiteralPath $path
    if ($result.Length -ge $previewLimit -or !$result.Length) {
        throw "Invalid Workshop preview $path ($($result.Length) bytes). Must be under 1 MB."
    }
    Write-Host "$($result.Name): $($result.Length) bytes"
    return $result
}

# Check all four before creating any Workshop entries.
Add-Type -AssemblyName System.Drawing
foreach ($mod in $mods) {
    $file = "$release/$mod.tmod"
    $sha = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hashes -cnotcontains "$sha  $mod.tmod") { throw "SHA256 mismatch for $mod" }
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($file))
    try {
        if ([Text.Encoding]::ASCII.GetString($reader.ReadBytes(4)) -cne 'TMOD' -or
            $reader.ReadString() -ne $loader) { throw "Unexpected loader for $mod" }
        $digest = [Convert]::ToBase64String($reader.ReadBytes(20))
        $reader.BaseStream.Position += 260
        if ($reader.ReadString() -cne $mod -or $reader.ReadString() -ne $version) { throw "Wrong identity for $file" }
    } finally { $reader.Dispose() }
    $build = Get-Content "$root/mods/$mod/build.txt" -Raw | ConvertFrom-StringData
    $shots = @(Get-ChildItem "$assets/$mod/screenshots/*.png" | Sort-Object Name)
    if ($shots.Count -ne 5) { throw "Incomplete gallery for $mod" }
    foreach ($shot in $shots) {
        if ((Get-FileHash $shot.FullName).Hash -ne (Get-FileHash "$root/docs/screenshots/$($shot.Name)").Hash) {
            throw "Stale screenshot $shot"
        }
    }
    foreach ($name in 'icon_workshop.png','description_workshop.txt') {
        if ((Get-FileHash "$assets/$mod/$name").Hash -ne (Get-FileHash "$root/mods/$mod/$name").Hash) {
            throw "Stale $name for $mod"
        }
    }
    if ((Get-Item "$assets/$mod/icon_workshop.png").Length -ge $previewLimit) {
        throw "Workshop cover for $mod must be under 1 MB."
    }
    $previews = @(foreach ($shot in $shots) { Get-WorkshopPreview $shot })
    $info[$mod] = @{build=$build; digest=$digest; shots=$previews; sha=$sha; previewCount=0}
    Write-Host "Verified $mod v$version ($($build.side)), icon, BBCode and gallery."
}
if ($DryRun) { return }
if (!$Tml) { $Tml = "${env:ProgramFiles(x86)}/Steam/steamapps/common/tModLoader" }
$Tml = (Resolve-Path $Tml).Path
$sdk = "$Tml/Libraries/steamworks.net.anycpu/2025.162.4/runtimes"
# Store PowerShell does not reliably search PATH for Steamworks.NET's native library.
$arch = [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString()
$library = switch ($arch) {
    'X64' { "$sdk/win-x64/native/steam_api64.dll" }
    'X86' { "$sdk/win-x86/native/steam_api.dll" }
    default { throw "Unsupported PowerShell architecture: $arch. Use x64 PowerShell." }
}
if (!(Test-Path -LiteralPath $library -PathType Leaf)) { throw "Missing tModLoader library: $library" }
$steamHandle = [Runtime.InteropServices.NativeLibrary]::Load($library)
Add-Type -Path "$sdk/win/lib/net8.0/Steamworks.NET.dll"

function Wait-WorkshopResult([Type]$Type, $Request) {
    $reply = @{Done=$false; Value=$null; Failed=$false}
    $generic = [Steamworks.CallResult`1].MakeGenericType($Type)
    $handler = {param($data,$failed) $reply.Value=$data; $reply.Failed=$failed; $reply.Done=$true}.GetNewClosure()
    $callback = $generic::Create($handler)
    try {
        $callback.Set($Request,$null)
        $timer = [Diagnostics.Stopwatch]::StartNew()
        while (!$reply.Done -and $timer.Elapsed.TotalMinutes -lt 6) {
            [SteamAPI]::RunCallbacks()
            Start-Sleep -Milliseconds 50
        }
        if ($reply.Done -and $reply.Value.m_eResult -eq [EResult]::k_EResultLimitExceeded) {
            throw "$($Type.Name): Steam limit exceeded. See Steam/logs/workshop_log.txt for the rejected file or quota."
        }
        if (!$reply.Done -or $reply.Failed -or $reply.Value.m_eResult -ne [EResult]::k_EResultOK) {
            throw "$($Type.Name) failed or timed out ($($reply.Value.m_eResult)). Check Workshop before retrying."
        }
        return $reply.Value
    } finally { $callback.Dispose() }
}

function Get-WorkshopEntry($mod) {
    $query = [SteamUGC]::CreateQueryAllUGCRequest([EUGCQuery]::k_EUGCQuery_RankedByVote,
        [EUGCMatchingUGCType]::k_EUGCMatchingUGCType_Items,$app,$app,[uint32]1)
    try {
        Assert-WorkshopStep ([SteamUGC]::AddRequiredKeyValueTag($query,'name',$mod)) "lookup of $mod"
        Assert-WorkshopStep ([SteamUGC]::SetReturnAdditionalPreviews($query,$true)) "gallery of $mod"
        Assert-WorkshopStep ([SteamUGC]::SetReturnKeyValueTags($query,$true)) "version of $mod"
        Assert-WorkshopStep ([SteamUGC]::SetReturnChildren($query,$true)) "dependencies of $mod"
        $match = Wait-WorkshopResult ([SteamUGCQueryCompleted_t]) ([SteamUGC]::SendQueryUGCRequest($query))
        if ($match.m_unTotalMatchingResults -gt 1) { throw "Ambiguous Workshop name $mod" }
        if (!$match.m_unTotalMatchingResults) { return }
        $item = [SteamUGCDetails_t]::new()
        Assert-WorkshopStep ([SteamUGC]::GetQueryUGCResult($query,0,[ref]$item)) "reading $mod"
        if ($item.m_ulSteamIDOwner -ne [SteamUser]::GetSteamID().m_SteamID) { throw "$mod belongs to another account" }
        $info[$mod].previewCount = [SteamUGC]::GetQueryUGCNumAdditionalPreviews($query,0)
        [string]$remoteVersion = ''
        $null = [SteamUGC]::GetQueryUGCKeyValueTag($query,0,'versionsummary',[ref]$remoteVersion,512)
        $children = [PublishedFileId_t[]]::new($item.m_unNumChildren)
        if ($children.Length) {
            Assert-WorkshopStep ([SteamUGC]::GetQueryUGCChildren($query,0,$children,$children.Length)) "reading dependencies of $mod"
        }
        $info[$mod].children = $children
        Write-Host "$mod on Steam: $remoteVersion, $($info[$mod].previewCount) gallery entries"
        return $item.m_nPublishedFileId
    } finally { $null = [SteamUGC]::ReleaseQueryUGCRequest($query) }
}

function Ensure-KeeperDependency {
    if ($info.IEoRP.children -contains $ids.IEoOC) {
        Write-Host "IEoRP already requires IEoOC."
        return
    }
    if (!$Publish) { Write-Host "Would add IEoRP dependency on IEoOC."; return }
    $null = Wait-WorkshopResult ([AddUGCDependencyResult_t]) ([SteamUGC]::AddDependency($ids.IEoRP,$ids.IEoOC))
}

$original = [Environment]::CurrentDirectory
$connected = $false
$previousApp = $env:SteamAppId
$env:SteamAppId = "1281930"
try {
    [Environment]::CurrentDirectory = $Tml
    $connected = [SteamAPI]::Init()
    if (!$connected -or ![SteamUser]::BLoggedOn()) { throw 'Sign in to Steam, complete Steam Guard and retry.' }
    $app = [SteamUtils]::GetAppID()
    if ($app.m_AppId -ne 1281930 -or ![SteamApps]::BIsSubscribed()) { throw 'Expected an active tModLoader license' }
    $terms = Wait-WorkshopResult ([WorkshopEULAStatus_t]) ([SteamUGC]::GetWorkshopEULAStatus())
    Write-Host "Steam app $app connected. Workshop agreement v$($terms.m_unVersion) accepted=$($terms.m_bAccepted), action required=$($terms.m_bNeedsAction)."
    $ids = @{}
    foreach ($mod in $mods) {
        $item = Get-WorkshopEntry $mod
        $saved = "$state/$mod.id"
        if ($item -and (!(Test-Path $saved) -or [uint64](Get-Content $saved) -ne $item.m_PublishedFileId)) {
            throw "$mod already exists as $item. Check the owner and recover the original $saved before updating."
        }
        if (Test-Path $saved) { $ids[$mod] = [PublishedFileId_t]::new([uint64](Get-Content $saved)) }
        Write-Host "$mod Workshop ID $($ids[$mod] ?? 'not assigned')"
        # Steam search can show the previous version after SubmitItemUpdate succeeded.
        # Resume only a confirmed upload of the same binary to this exact item.
        $info[$mod].skip = $Resume -and $item -and (Test-Path "$state/$mod/workshop.json") -and
            (Get-Content "$state/$mod/workshop.json" -Raw | ConvertFrom-Json).SteamEntryId -eq $item.m_PublishedFileId -and
            (Test-Path "$state/$mod.published") -and (Get-Content "$state/$mod.published" -Raw).Trim() -eq $info[$mod].sha
        if ($Resume) { Write-Host "$mod resume: $(if ($info[$mod].skip) { 'already submitted' } else { 'pending' })" }
    }
    if (!$Publish) { Ensure-KeeperDependency; return }
    if (!$terms.m_bAccepted -or $terms.m_bNeedsAction) {
        throw 'Review https://steamcommunity.com/sharedfiles/workshoplegalagreement in Steam before publishing. Nothing uploaded.'
    }
    $null = New-Item -ItemType Directory -Force $state
    # Optional SteamCMD re-upload for the same, already registered release.
    # A VDF alone cannot supply tML's Mod Browser keys or the gallery.
    if ($SteamCmdLogin) {
        $cli = (Get-Command steamcmd.exe -ErrorAction Stop).Source
        $commands = @('+login',$SteamCmdLogin)
        foreach ($mod in $mods) {
            $id = $ids[$mod]
            $folder = "$state/$mod"
            if (!$id -or (Get-Content "$state/$mod.published") -ne $info[$mod].sha -or
                (Get-FileHash "$folder/$branch/$mod.tmod").Hash -ne $info[$mod].sha -or
                (Get-Content "$folder/workshop.json" -Raw | ConvertFrom-Json).SteamEntryId -ne $id.m_PublishedFileId) {
                throw 'Use -Publish without -SteamCmdLogin for the first upload.'
            }
            $vdf = "$state/$mod.vdf"
            @"
"workshopitem"
{
    "appid" "1281930"
    "publishedfileid" "$id"
    "contentfolder" "$($folder.Replace('\','/'))"
    "previewfile" "$($assets.Replace('\','/'))/$mod/icon_workshop.png"
    "changenote" "v$version"
}
"@ | Set-Content $vdf -Encoding utf8NoBOM
            $commands += @('+workshop_build_item',$vdf)
        }
        & $cli @commands +quit
        if ($LASTEXITCODE) { throw "SteamCMD exited with $LASTEXITCODE" }
        return
    }
    # Reserve IDs first so every description can link to its three companions.
    foreach ($mod in $mods) {
        if ($ids[$mod]) { continue }
        $made = Wait-WorkshopResult ([CreateItemResult_t]) ([SteamUGC]::CreateItem($app,[EWorkshopFileType]::k_EWorkshopFileTypeCommunity))
        $ids[$mod] = $made.m_nPublishedFileId
        $ids[$mod].ToString() | Set-Content "$state/$mod.id" -Encoding ascii
        if ($made.m_bUserNeedsToAcceptWorkshopLegalAgreement) { throw 'Steam requires Workshop agreement acceptance.' }
    }
    $pages = 'https://steamcommunity.com/sharedfiles/filedetails/?id='
    foreach ($mod in $mods) {
        if ($info[$mod].skip) {
            if ($mod -eq 'IEoRP') { Ensure-KeeperDependency }
            continue
        }
        $id = $ids[$mod]
        $build = $info[$mod].build
        $folder = "$state/$mod"
        $null = New-Item -ItemType Directory -Force "$folder/$branch"
        Copy-Item "$release/$mod.tmod" "$folder/$branch/$mod.tmod" -Force
        $icon = "$assets/$mod/icon_workshop.png"
        $description = Get-Content "$assets/$mod/description_workshop.txt" -Raw
        foreach ($other in $mods) {
            $description = $description.Replace("$homeUrl/tree/1.7.0/mods/$other","$pages$($ids[$other])")
        }
        if ($CollectionId) {
            $description = $description.Replace("$homeUrl/blob/1.7.0/publish/steam/collection.md","$pages$CollectionId")
        }
        $tags = [string[]]($features[$mod] + @($build.side,'1.4.4','English'))
        @{WorkshopPublishedVersion=1; ContentType='Mod'; SteamEntryId=$id.m_PublishedFileId; Tags=$tags; Publicity=2} |
            ConvertTo-Json | Set-Content "$folder/workshop.json" -Encoding utf8NoBOM
        $metadata = @{name=$mod; author=$build.author; homepage=$homeUrl; modside=$build.side; modloaderversion=$loader;
            version=$version; modreferences=[string]$build.modReferences; versionsummary="${loader}:$version"}
        $hashList = @{modVersionHashes=@($info[$mod].digest)} | ConvertTo-Json -Compress
        $handle = [SteamUGC]::StartItemUpdate($app,$id)
        Assert-WorkshopStep ([SteamUGC]::SetItemTitle($handle,$build.displayName)) 'title'
        Assert-WorkshopStep ([SteamUGC]::SetItemDescription($handle,$description)) 'description'
        Assert-WorkshopStep ([SteamUGC]::SetItemVisibility($handle,[ERemoteStoragePublishedFileVisibility]::k_ERemoteStoragePublishedFileVisibilityPublic)) 'visibility'
        Assert-WorkshopStep ([SteamUGC]::SetItemContent($handle,$folder)) 'content'
        Assert-WorkshopStep ([SteamUGC]::SetItemPreview($handle,$icon)) 'cover'
        Assert-WorkshopStep ([SteamUGC]::SetItemTags($handle,$tags,$false)) 'tags'
        Assert-WorkshopStep ([SteamUGC]::SetItemMetadata($handle,$hashList)) 'version hash'
        foreach ($key in $metadata.Keys) {
            $null = [SteamUGC]::RemoveItemKeyValueTags($handle,$key)
            Assert-WorkshopStep ([SteamUGC]::AddItemKeyValueTag($handle,$key,$metadata[$key])) $key
        }
        $index = 0
        foreach ($shot in $info[$mod].shots) {
            $ok = if ($index -lt $info[$mod].previewCount) {
                [SteamUGC]::UpdateItemPreviewFile($handle,$index,$shot.FullName)
            } else {
                [SteamUGC]::AddItemPreviewFile($handle,$shot.FullName,[EItemPreviewType]::k_EItemPreviewType_Image)
            }
            Assert-WorkshopStep $ok $shot.Name
            $index++
        }
        Write-Host "Uploading $mod..."
        $done = Wait-WorkshopResult ([SubmitItemUpdateResult_t]) ([SteamUGC]::SubmitItemUpdate($handle,"v$version"))
        $info[$mod].sha | Set-Content "$state/$mod.published"
        if ($done.m_bUserNeedsToAcceptWorkshopLegalAgreement) { throw 'Submitted, awaiting Steam agreement.' }
        if ($mod -eq 'IEoRP') { Ensure-KeeperDependency }
        Write-Host "$mod submitted $pages$id"
    }
    Write-Host 'Create the collection at https://steamcommunity.com/workshop/editcollection/?appid=1281930 using publish/steam/collection.md'
} finally {
    if ($connected) { [SteamAPI]::Shutdown() }
    $env:SteamAppId = $previousApp
    [Environment]::CurrentDirectory = $original
}
