<#
.SYNOPSIS
Builds, tests and audits Outrider. Copies it into the game only when -Install is given.
.EXAMPLE
.\deploy.ps1                 Check everything, copy nothing.
.\deploy.ps1 -Install        Copy to the game and the headless client.
.\deploy.ps1 -Install -Release   Copy the build for players, without the developer options.
.\deploy.ps1 -Remove         Remove Outrider from both.
.EXAMPLE
.\deploy.ps1 -Collect        Copy raid reports, recordings and logs from both into the project's reports folder.
#>
param(
    [string]$GamePath = 'F:\SPT-5.0',
    [string]$HeadlessPath = 'F:\SPT-FIKA-headless',
    [switch]$Install,
    [switch]$Release,
    [switch]$Remove,
    [switch]$Collect
)

$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'src'
$installs = @($GamePath, $HeadlessPath)
$files = @('Outrider.dll', 'Outrider.Core.dll')
$serverFiles = @('Outrider.Server.dll', 'Outrider.Core.dll')

function Get-PluginFolder([string]$Root) { Join-Path $Root 'BepInEx\plugins\Outrider' }

function Get-ServerFolder { Join-Path $GamePath 'SPT_Runtime\user\mods\Outrider' }

function Assert-GameClosed {
    if (Get-Process -Name 'EscapeFromTarkov' -ErrorAction SilentlyContinue) {
        throw 'EscapeFromTarkov is running. Close the game and the headless client first.'
    }
    if (Get-Process -Name 'SPT.Server' -ErrorAction SilentlyContinue) {
        throw 'SPT.Server is running. Close it first, because it holds the server part of Outrider.'
    }
}

function Invoke-DotNet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed." }
}

if (@($Install, $Remove, $Collect | Where-Object { $_ }).Count -gt 1) { throw 'Use only one of -Install, -Remove or -Collect.' }

if ($Collect) {
    foreach ($entry in @(@('game', $GamePath), @('headless', $HeadlessPath))) {
        $name, $root = $entry
        $target = Join-Path $PSScriptRoot "reports\$name"
        New-Item -ItemType Directory -Force -Path $target | Out-Null
        $count = 0
        # The recordings of raids come from Outrider 3D Replay.
        foreach ($reports in (Join-Path $root 'BepInEx\Outrider\reports'), (Join-Path $root 'BepInEx\Outrider3dReplay\recordings')) {
            if (-not (Test-Path -LiteralPath $reports)) { continue }
            foreach ($file in Get-ChildItem -LiteralPath $reports -File) {
                # Already here from before it was compressed.
                if ($file.Name -like '*.jsonl.gz' -and (Test-Path -LiteralPath (Join-Path $target ($file.Name -replace '\.gz$', '')))) { continue }
                Copy-Item -LiteralPath $file.FullName -Destination $target -Force
                $count++
            }
        }
        foreach ($logName in 'LogOutput.log', 'LogOutput_prev.log') {
            $log = Join-Path $root "BepInEx\$logName"
            if (Test-Path -LiteralPath $log) {
                $stamp = (Get-Item -LiteralPath $log).LastWriteTime.ToString('yyyyMMdd-HHmmss')
                Copy-Item -LiteralPath $log -Destination (Join-Path $target "$stamp-LogOutput.log") -Force
            }
        }
        Write-Host "Collected $count report file(s) and the available logs into $target"
    }
    return
}

if ($Remove) {
    Assert-GameClosed
    foreach ($root in $installs) {
        foreach ($file in $files) {
            $path = Join-Path (Get-PluginFolder $root) $file
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path; Write-Host "Removed $path" }
        }
    }
    foreach ($file in $serverFiles) {
        $path = Join-Path (Get-ServerFolder) $file
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path; Write-Host "Removed $path" }
    }
    foreach ($name in 'maps', 'maps-paper') {
        $path = Join-Path (Get-ServerFolder) $name
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse; Write-Host "Removed $path" }
    }
    return
}

foreach ($relative in 'GameAssembly.dll', 'BepInEx\interop\Assembly-CSharp.dll') {
    $hashes = $installs | ForEach-Object { (Get-FileHash -LiteralPath (Join-Path $_ $relative)).Hash }
    if ($hashes[0] -ne $hashes[1]) { throw "$relative differs between the game and the headless client. Update them to the same build." }
}
Write-Host 'Game files match in both installs.'

Invoke-DotNet @('test', "$source\Outrider.Tests", '--nologo', '-v', 'q')
Invoke-DotNet @('run', '--project', "$source\Outrider.Tools", '--', 'audit', $GamePath)
Invoke-DotNet @('build', "$source\Outrider.Plugin", '-c', 'Release', '--nologo', '-v', 'q', "-p:SptPath=$GamePath", "-p:ForPlayers=$($Release.ToString().ToLower())")
Invoke-DotNet @('build', "$source\Outrider.Server", '-c', 'Release', '--nologo', '-v', 'q', "-p:SptPath=$GamePath")

if (-not $Install) {
    Write-Host 'All checks passed. Nothing was copied. Use -Install to copy.'
    return
}

Assert-GameClosed
$output = "$source\Outrider.Plugin\bin\Release\net10.0"
foreach ($root in $installs) {
    $folder = Get-PluginFolder $root
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    foreach ($file in $files) { Copy-Item -LiteralPath (Join-Path $output $file) -Destination $folder -Force }
    Write-Host "Installed to $folder"
}

# The headless uses the server of the game. Settings that the user changed stay.
$folder = Get-ServerFolder
New-Item -ItemType Directory -Force -Path $folder | Out-Null
$output = "$source\Outrider.Server\bin\Release\net10.0"
foreach ($file in $serverFiles) { Copy-Item -LiteralPath (Join-Path $output $file) -Destination $folder -Force }
if (-not (Test-Path -LiteralPath (Join-Path $folder 'config.json'))) { Copy-Item -LiteralPath (Join-Path $output 'config.json') -Destination $folder }
# Since 0.42.0 the raid pages with their maps belong to Outrider 3D Replay.
foreach ($name in 'maps', 'maps-paper') { if (Test-Path -LiteralPath (Join-Path $folder $name)) { Remove-Item -LiteralPath (Join-Path $folder $name) -Recurse } }
Write-Host "Installed to $folder"
