<#
.SYNOPSIS
    Builds the standalone release of SISO Entity Mapper: tests, publishes, checks the files, and zips them.

.DESCRIPTION
    Output: artifacts\release\SisoEntityMapper-<version>-win-x64.zip with SisoEntityMapper.exe (the .NET runtime
    inside), Data\, Licenses\, THIRD-PARTY-NOTICES.md and ReadMe.txt. The version comes from the App project.

.PARAMETER SkipTests
    Publish without running the test suite first.
#>
[CmdletBinding()]
param(
    [switch] $SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\SisoEntityMapper.App\SisoEntityMapper.App.csproj'
$publishDir = Join-Path $root 'artifacts\publish\SisoEntityMapper.App\release_win-x64'
$releaseDir = Join-Path $root 'artifacts\release'

function Invoke-Step([string] $name, [scriptblock] $step) {
    Write-Host "== $name"
    & $step
    if ($LASTEXITCODE -ne 0) {
        throw "$name failed (exit code $LASTEXITCODE)."
    }
}

$version = (dotnet msbuild $project -getProperty:Version).Trim()
if (-not $version) {
    throw 'Could not read the version from the App project.'
}

if (-not $SkipTests) {
    Invoke-Step 'Tests' { dotnet test (Join-Path $root 'SisoEntityMapper.sln') --nologo }
}

if (Test-Path $publishDir) {
    Remove-Item $publishDir -Recurse -Force
}

Invoke-Step "Publish $version" { dotnet publish $project -p:PublishProfile=Standalone-win-x64 --nologo }

$expected = @(
    'SisoEntityMapper.exe',
    'Data\SISO-REF-010.xml',
    'Licenses\SQLite3MultipleCiphers\LICENSE',
    'Licenses\DocumentFormat.OpenXml\LICENSE',
    'Licenses\dotnet-runtime\THIRD-PARTY-NOTICES.TXT',
    'THIRD-PARTY-NOTICES.md',
    'ReadMe.txt'
)
$missing = $expected | Where-Object { -not (Test-Path (Join-Path $publishDir $_)) }
if ($missing) {
    throw "The release is missing: $($missing -join ', ')"
}

$unexpected = Get-ChildItem $publishDir -File | Where-Object { $_.Extension -in '.pdb', '.xml', '.dll' }
if ($unexpected) {
    throw "Unexpected files next to the exe: $($unexpected.Name -join ', ')"
}

New-Item -ItemType Directory -Force $releaseDir | Out-Null
$zip = Join-Path $releaseDir "SisoEntityMapper-$version-win-x64.zip"
if (Test-Path $zip) {
    Remove-Item $zip -Force
}

Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
$sizeMb = (Get-Item $zip).Length / 1MB
Write-Host ("== Done: {0} ({1:N1} MB)" -f $zip, $sizeMb)
Write-Host "   SHA-256: $hash"
