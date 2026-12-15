param([switch]$Test,[switch]$DesktopTest,[switch]$Stage)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The Windows .NET Framework 4.x compiler is required.' }
New-Item -ItemType Directory -Path build -Force | Out-Null
& "$PSScriptRoot\src\icon.ps1" "$PSScriptRoot\build\Deskmark.ico"
$flags = @('/nologo','/platform:x64','/optimize+','/codepage:65001','/warnaserror+',
    "/lib:$fx\WPF",'/r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll',
    '/r:System.Core.dll,System.Web.Extensions.dll,System.Drawing.dll,System.Windows.Forms.dll',
    '/win32manifest:src\app.manifest','/win32icon:build\Deskmark.ico')
$source = @(Get-ChildItem -Path src -Filter '*.cs' | ForEach-Object { $_.FullName })
$plugin = Join-Path $PSScriptRoot 'build\io.github.trevorbrits.deskmark.sdPlugin'
New-Item -ItemType Directory -Force -Path $plugin | Out-Null
Copy-Item -LiteralPath streamdeck\manifest.json,streamdeck\inspector.html -Destination $plugin -Force
& "$PSScriptRoot\streamdeck\icons.ps1" (Join-Path $plugin 'icons')
& $compiler @flags /target:winexe "/out:$plugin\DeskmarkDeck.exe" streamdeck\Plugin.cs src\DeckLink.cs
if ($LASTEXITCODE) { throw 'Stream Deck plugin build failed.' }
Get-ChildItem -Path src -Filter '*.xaml' | ForEach-Object { $flags += "/resource:$($_.FullName),$($_.Name)" }
if ($Test -or $DesktopTest) {
    & $compiler @flags /target:winexe /out:build\DeskmarkProbe.exe tests\fixtures\QuickLaunchProbe.cs
    if ($LASTEXITCODE) { throw 'Quick launch test helper build failed.' }
    & $compiler @flags /target:exe /main:Deskmark.Tests /out:build\Tests.exe @source tests\*.cs
    if ($LASTEXITCODE) { throw 'Test build failed.' }
    & .\build\Tests.exe $(if ($DesktopTest) { 'desktop' } else { 'test' })
    if ($LASTEXITCODE) { throw 'Tests failed.' }
}
$output = if ($Stage) { 'build\Deskmark.exe' } else { 'Deskmark.exe' }
& $compiler @flags /target:winexe "/out:$output" @source
if ($LASTEXITCODE) { throw 'Deskmark build failed. Exit Deskmark from the tray before rebuilding.' }
Write-Host "Built $PSScriptRoot\$output"
