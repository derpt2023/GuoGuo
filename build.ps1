[CmdletBinding()]
param(
    [ValidateSet('x64','x86','arm64')] [string]$Arch = 'x64',
    [switch]$Test,
    [switch]$TestMaps,
    [switch]$Pack,
    [switch]$Preview,
    [string]$TestVideo
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path "$fx\csc.exe")) { $fx = Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319' }
$cache = "$PSScriptRoot\.cache"
$wv = "$cache\webview2"
$out = "$PSScriptRoot\dist\win-$Arch"
New-Item -ItemType Directory -Path $cache,"$out\UI" -Force | Out-Null

$version = '1.0.3537.50'
if (!(Test-Path "$wv\lib\net462\Microsoft.Web.WebView2.WinForms.dll")) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
    Invoke-WebRequest $url -UseBasicParsing -OutFile "$cache\webview2.zip"
    if ((Get-FileHash "$cache\webview2.zip").Hash -ne '5EA526BBD728ADDA0DA4D31219267E96460494A427E4894C4E09D9F320F4B9AA') {
        throw 'Unexpected WebView2 package hash'
    }
    Expand-Archive -LiteralPath "$cache\webview2.zip" -DestinationPath $wv -Force
}
$references = @('System','System.Core','System.Windows.Forms','System.Drawing','System.Web.Extensions','System.Net.Http','System.Runtime') |
    ForEach-Object { "/r:$fx\$_.dll" }
$references += 'Foundation','Media','Graphics','Globalization','Storage' |
    ForEach-Object { "/r:$env:windir\System32\WinMetadata\Windows.$_.winmd" }
foreach ($name in 'Core','WinForms') {
    $file = "Microsoft.Web.WebView2.$name.dll"
    Copy-Item "$wv\lib\net462\$file" $out -Force
    $references += "/r:$out\$file"
}
Copy-Item "$wv\runtimes\win-$Arch\native\WebView2Loader.dll" $out -Force
Copy-Item "$wv\LICENSE.txt" "$out\LICENSE-WebView2.txt"
Copy-Item "$wv\NOTICE.txt" "$out\NOTICE-WebView2.txt"
Copy-Item 'docs\QuickStart.txt' "$out\QuickStart.txt"
Copy-Item 'src\UI\*' "$out\UI" -Recurse -Force
$platform = if ($Arch -eq 'arm64') { 'anycpu' } else { $Arch }
$keySources = 'GameWindow','Hotkeys','GameMediaKeys','RawMediaKeys','MediaBindings' | ForEach-Object { "src\Input\$_.cs" }
& "$fx\csc.exe" /nologo /optimize+ /utf8output /codepage:65001 "/platform:$platform" /target:winexe "/out:$out\GuoGuo.Keys.exe" /win32icon:src\UI\guoguo.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll tools\PlaybackKeys.cs @keySources
if ($LASTEXITCODE) { throw 'Game playback helper build failed' }
$options = @('/nologo','/optimize+','/utf8output','/codepage:65001',"/platform:$platform",'/warn:4')
$options += '/resource:src\Player\bridge.js,GuoGuo.Player.bridge.js'
$options += '/resource:src\Maps\teyvat.tsv,GuoGuo.Maps.teyvat.tsv'
$source = (Get-ChildItem -Path src -Filter '*.cs' -Recurse).FullName
& "$fx\csc.exe" @options /target:winexe "/out:$out\GuoGuo.exe" /win32manifest:src\app.manifest /win32icon:src\UI\guoguo.ico @references @source
if ($LASTEXITCODE) { throw 'Build failed' }
Write-Host "Built $out\GuoGuo.exe"
if ($Test -or $TestMaps -or $Preview -or $TestVideo) {
    $testFiles = (Get-ChildItem tests -Filter '*.cs').FullName
    & "$fx\csc.exe" @options /target:exe /main:GuoGuo.Checks "/out:$out\Checks.exe" /win32manifest:src\app.manifest @references @source @testFiles
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    if ($Test) { & "$out\Checks.exe"; if ($LASTEXITCODE) { throw 'Tests failed' } }
    if ($TestMaps) { & "$out\Checks.exe" --maps; if ($LASTEXITCODE) { throw 'Map download test failed' } }
    if ($Preview) { & "$out\Checks.exe" --preview; if ($LASTEXITCODE) { throw 'Preview failed' } }
    if ($TestVideo) {
        if (!$TestVideo.StartsWith('https://')) { $TestVideo = (Resolve-Path -LiteralPath $TestVideo).Path }
        & "$out\Checks.exe" $TestVideo
        if ($LASTEXITCODE) { throw 'Playback checks failed' }
    }
    Remove-Item -LiteralPath "$out\Checks.exe"
}
if ($Pack) {
    $zip = "$PSScriptRoot\dist\GuoGuo_0.2.3_windows-$Arch.zip"
    $files = 'GuoGuo.exe','GuoGuo.Keys.exe','UI','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','LICENSE-WebView2.txt','NOTICE-WebView2.txt','QuickStart.txt' | ForEach-Object { "$out\$_" }
    Compress-Archive -LiteralPath $files -DestinationPath $zip -Force
    Get-FileHash $zip
}
