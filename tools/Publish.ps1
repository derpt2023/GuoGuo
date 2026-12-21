[CmdletBinding()]
param(
    [string]$Gh = 'gh',
    [switch]$PrepareOnly,
    [switch]$UsePrepared
)

# Run only after the maintainer confirms publication. Preparing a local
# release does not authenticate, push commits or create a remote tag.
$ErrorActionPreference = 'Stop'
$repo = 'derpt2023/GuoGuo'
$project = Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $project
$head = git rev-parse HEAD
if ($LASTEXITCODE -or (git branch --show-current) -ne 'main' -or (git status --porcelain)) {
    throw 'Commit the intended changes on main before releasing.'
}
if ((git remote get-url --push origin) -ne "https://github.com/$repo.git") { throw 'Unexpected Git remote' }
$versionText = Get-Content src\Program.cs -Encoding UTF8 -Raw
if ($versionText -notmatch 'AssemblyVersion\("(\d+\.\d+\.\d+)\.0"\)') { throw 'Invalid version' }
$version = $Matches[1]
$tag = "v$version"
$notes = "docs/releases/$version.md"
if (!(Test-Path -LiteralPath $notes)) { throw "Missing $notes" }
$arches = 'x64','x86','arm64'
$plan = ".cache/release-$tag.json"
$sums = "dist/SHA256SUMS.txt"
$packages = @($arches | ForEach-Object { "dist/GuoGuo_" + $version + "_windows-$_.zip" })

if (!$UsePrepared) {
    foreach ($arch in $arches) {
        & "$project\build.ps1" -Arch $arch -Pack -Test:($arch -ne 'arm64')
        if ($LASTEXITCODE) { throw "Build failed: $arch" }
    }
}
# Do not publish extra files from a developer's portable UI directory.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$expected = @('GuoGuo.exe','GuoGuo.Keys.exe','WebView2Loader.dll','Microsoft.Web.WebView2.Core.dll',
    'Microsoft.Web.WebView2.WinForms.dll','QuickStart.txt','LICENSE-WebView2.txt','NOTICE-WebView2.txt')
$expected += git ls-files src/UI | ForEach-Object { $_.Substring(4) }
foreach ($package in $packages) {
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $package).Path)
    try {
        $files = @($archive.Entries | Where-Object Name | ForEach-Object { $_.FullName.Replace('\','/') })
        if (Compare-Object $expected $files -CaseSensitive) { throw "Unexpected package files: $package" }
    } finally { $archive.Dispose() }
}
$hashes = @(Get-FileHash -LiteralPath $packages -Algorithm SHA256 | ForEach-Object {
    $_.Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_.Path)
})
if ($UsePrepared) {
    $previous = Get-Content $plan -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($previous.head -ne $head -or (Compare-Object $hashes $previous.hashes)) {
        throw 'Local artifacts no longer match the tested commit.'
    }
} else {
    @{head=$head; hashes=$hashes} | ConvertTo-Json | Set-Content $plan -Encoding ASCII
}
$hashes | Set-Content $sums -Encoding ASCII
if ($PrepareOnly) { Write-Host "Prepared $tag from $head"; return }

$cli = (Get-Command $Gh -CommandType Application -ErrorAction Stop).Source
function Invoke-ReleaseCli {
    $output = & $cli @args
    if ($LASTEXITCODE) { throw 'GitHub CLI failed. Check authentication and release permissions.' }
    $output
}
$permission = Invoke-ReleaseCli api "repos/$repo" --jq '.permissions.push'
if ($permission -ne 'true') { throw 'No push permission for this repository.' }
if ((git rev-parse HEAD) -ne $head -or (git status --porcelain)) { throw 'Working tree changed' }
$ref = "refs/tags/$tag"
$existing = git tag --list $tag
if (!$existing) {
    git tag -a $tag $head -m "GuoGuo $tag"
    if ($LASTEXITCODE) { throw 'Cannot create tag' }
}
if ((git rev-list -1 $ref) -ne $head) { throw 'Existing tag refers to another commit' }
# Use the selected CLI for this push only. Leave the user's Git configuration alone.
$helper = '!"' + $cli.Replace('\','/') + '" auth git-credential'
git -c credential.helper= -c "credential.helper=$helper" push --atomic origin "HEAD:refs/heads/main" $ref
if ($LASTEXITCODE) { throw 'Push failed. Check the remote branch and authentication.' }

function Get-ProjectRelease {
    $json = Invoke-ReleaseCli api "repos/$repo/releases?per_page=100"
    $json | ConvertFrom-Json | Where-Object { $_.tag_name -eq $tag } | Select-Object -First 1
}
$release = Get-ProjectRelease
if (!$release) {
    Invoke-ReleaseCli release create $tag --repo $repo --verify-tag --draft --title "GuoGuo $tag" --notes-file $notes
    $release = Get-ProjectRelease
}
if (!$release -or !$release.draft) { throw 'Expected an unpublished draft. Existing releases are never overwritten.' }
$assets = @($packages) + @($sums)
foreach ($asset in $assets) {
    $name = [IO.Path]::GetFileName($asset)
    if ($release.assets.name -notcontains $name) {
        Invoke-ReleaseCli release upload $tag $asset --repo $repo
    }
}
$release = Invoke-ReleaseCli api "repos/$repo/releases/$($release.id)" | ConvertFrom-Json
if (!$release.draft -or $release.assets.Count -ne $assets.Count) { throw 'Unexpected draft contents' }
foreach ($asset in $assets) {
    $file = Get-Item -LiteralPath $asset
    $uploaded = $release.assets | Where-Object { $_.name -ceq $file.Name }
    $digest = 'sha256:' + (Get-FileHash -LiteralPath $asset).Hash
    if ($uploaded.digest -ne $digest -or $uploaded.size -ne $file.Length -or $uploaded.state -ne 'uploaded') {
        throw "Unverified upload: $asset. The draft was not published."
    }
}
Invoke-ReleaseCli release edit $tag --repo $repo --draft=false --latest
Invoke-ReleaseCli release view $tag --repo $repo --json url --jq '.url'
