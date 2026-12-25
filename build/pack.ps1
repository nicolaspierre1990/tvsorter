<#
.SYNOPSIS
    Builds the TVSorter installer with Velopack.

.DESCRIPTION
    Publishes the application and the command line tool as self-contained win-x64 builds into one
    folder, then packs that folder into artifacts\releases:

      TVSorterApp-win-Setup.exe      the installer
      TVSorterApp-<version>-full.nupkg and RELEASES / releases.win.json, which the updater reads

    Attach everything in artifacts\releases to a GitHub release to make it an update for the
    installed copies (see docs\installer.md).

.PARAMETER Version
    The version of the release. Defaults to the <Version> of TVSorter.Ui.csproj.

.PARAMETER TvdbApiKey
    The TheTVDB API key that the installed application uses. It is not in the repository. Defaults
    to the environment variable TVDB_API_KEY, which the release workflow sets from the GitHub
    secret of that name, and then to the key in src\TVSorter.Ui\appsettings.Local.json.

.PARAMETER Clean
    Empties artifacts\releases first. Needed to pack a version again: Velopack refuses a version
    that is not higher than the newest one in that folder. Without it the folder is kept, so a new
    version also gets a delta package against the previous one.

.EXAMPLE
    .\build\pack.ps1
    .\build\pack.ps1 -Version 2.1.0
    .\build\pack.ps1 -Clean
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$TvdbApiKey = $env:TVDB_API_KEY,
    [switch]$Clean
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$publishDir = Join-Path $artifacts 'publish'
$releaseDir = Join-Path $artifacts 'releases'

# The id is also the name of the install folder in %LocalAppData%. It must not be TVSorter: that
# folder holds the data, and uninstalling removes the whole install folder.
$packId = 'TVSorterApp'

# The projects build into the shared bin folder. A release build for the installer must not
# end up there, between the files of the debug build.
$buildDir = (Join-Path $artifacts 'build') + '\'
$uiProject = Join-Path $root 'src\TVSorter.Ui\TVSorter.Ui.csproj'
$cmdProject = Join-Path $root 'src\TVSorterCmd\TVSorterCmd.csproj'

function Invoke-Checked {
    param([string]$What, [scriptblock]$Command)

    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "$What failed with exit code $LASTEXITCODE."
    }
}

if (-not $Version) {
    $Version = ([xml](Get-Content $uiProject)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
}

if (-not $Version) {
    throw 'No version given and none found in TVSorter.Ui.csproj.'
}

$localSettings = Join-Path $root 'src\TVSorter.Ui\appsettings.Local.json'
if (-not $TvdbApiKey -and (Test-Path $localSettings)) {
    $TvdbApiKey = (Get-Content $localSettings -Raw | ConvertFrom-Json).tvdb.apiKey
}

if (-not $TvdbApiKey) {
    throw 'No TheTVDB API key. Pass -TvdbApiKey, set the environment variable TVDB_API_KEY or add it to src\TVSorter.Ui\appsettings.Local.json.'
}

Write-Host "Packing TVSorter $Version"

if ($Clean -and (Test-Path $releaseDir)) {
    Remove-Item $releaseDir -Recurse -Force
}

foreach ($dir in $publishDir, $buildDir) {
    if (Test-Path $dir) {
        Remove-Item $dir -Recurse -Force
    }
}

Push-Location $root
try {
    Invoke-Checked 'Restoring the tools' { dotnet tool restore }

    # Both into the same folder: they share the runtime and the library, and the command line
    # tool is installed next to the application.
    foreach ($project in $uiProject, $cmdProject) {
        Invoke-Checked "Publishing $project" {
            dotnet publish $project -c Release -r win-x64 --self-contained true -o $publishDir -p:OutputPath=$buildDir -p:Version=$Version -p:DebugType=none --nologo -v quiet
        }
    }

    # The key is not in the repository, the published settings file gets it here.
    $settingsFile = Join-Path $publishDir 'appsettings.json'
    $settings = Get-Content $settingsFile -Raw | ConvertFrom-Json
    $settings.tvdb.apiKey = $TvdbApiKey
    $settings | ConvertTo-Json -Depth 10 | Set-Content $settingsFile -Encoding utf8

    if (Test-Path (Join-Path $publishDir 'appsettings.Local.json')) {
        throw 'appsettings.Local.json must not be published.'
    }

    Invoke-Checked 'Packing' {
        dotnet vpk pack `
            --packId $packId `
            --packVersion $Version `
            --packDir $publishDir `
            --mainExe TVSorter.Ui.exe `
            --runtime win-x64 `
            --packTitle TVSorter `
            --icon (Join-Path $root 'src\TVSorter.Ui\Assets\tvsorter.ico') `
            --outputDir $releaseDir
    }
}
finally {
    Pop-Location
}

Write-Host ''
Write-Host "Done. The installer and the update files are in $releaseDir"
Get-ChildItem $releaseDir | Select-Object Name, @{ Name = 'MB'; Expression = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
