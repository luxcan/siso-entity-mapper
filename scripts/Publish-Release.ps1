<#
.SYNOPSIS
    Builds the standalone release of SISO Entity Mapper: tests, publishes, and checks it is one file.

.DESCRIPTION
    Output: artifacts\release\<version>\SisoEntityMapper.exe, the whole app in one file: the .NET runtime, the
    SISO-REF-010 list and the licence texts are inside it. The version comes from the App project.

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

$exe = Join-Path $publishDir 'SisoEntityMapper.exe'
if (-not (Test-Path $exe)) {
    throw 'The release has no SisoEntityMapper.exe.'
}

# One file is the point: anything beside the exe would be left behind by someone who downloads only the exe.
$extra = Get-ChildItem $publishDir -Recurse -File | Where-Object { $_.FullName -ne $exe }
if ($extra) {
    throw "Unexpected files next to the exe: $($extra.Name -join ', ')"
}

$versionDir = Join-Path $releaseDir $version
New-Item -ItemType Directory -Force $versionDir | Out-Null
$release = Join-Path $versionDir 'SisoEntityMapper.exe'
Copy-Item $exe $release -Force
$hash = (Get-FileHash $release -Algorithm SHA256).Hash
$sizeMb = (Get-Item $release).Length / 1MB
Write-Host ("== Done: {0} ({1:N1} MB)" -f $release, $sizeMb)
Write-Host "   SHA-256: $hash"
