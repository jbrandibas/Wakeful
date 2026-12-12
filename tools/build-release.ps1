<#
Builds every download for a release into artifacts/release, with checksums and release notes.
The release workflow runs this, and it works the same on your own PC:

    pwsh tools/build-release.ps1 -Tag v0.1.0

Needs the .NET 10 SDK and Inno Setup 6.
#>
param([Parameter(Mandatory)] [string] $Tag)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true # Stop if dotnet or ISCC fails.

$root = Split-Path $PSScriptRoot
$artifacts = "$root/artifacts"
$release = "$artifacts/release"

# Finds the installer compiler, whether it was installed for everyone or just one user.
function Find-InnoSetup {
    $folders = ${env:ProgramFiles(x86)}, $env:ProgramFiles, "$env:LOCALAPPDATA/Programs"
    $found = $folders | ForEach-Object { "$_/Inno Setup 6/ISCC.exe" } | Where-Object { Test-Path $_ }
    if (-not $found) { throw 'Inno Setup 6 was not found.' }
    return @($found)[0]
}

# Returns the part of CHANGELOG.md that belongs to one version.
function Get-ReleaseNotes([string] $version) {
    $changelog = Get-Content "$root/CHANGELOG.md" -Raw
    $heading = [regex]::Escape("## [$version]")
    $match = [regex]::Match($changelog, "(?ms)^$heading[^\n]*\n(.*?)(?=^## \[|\z)")
    $notes = $match.Groups[1].Value.Trim()
    if (-not $notes) { throw "CHANGELOG.md has no notes for $version." }
    return $notes
}

# Zips one exe together with the license.
function New-Zip([string] $profileName, [string] $zipName) {
    $files = "$artifacts/$profileName/Wakeful.exe", "$root/LICENSE"
    Compress-Archive -Path $files -DestinationPath "$release/$zipName"
}

# The tag has to match the version built into the exe.
[xml] $props = Get-Content "$root/Directory.Build.props"
$version = "$($props.Project.PropertyGroup.Version)".Trim()
if ($Tag -ne "v$version") { throw "Tag $Tag doesn't match version $version in Directory.Build.props." }

$notes = Get-ReleaseNotes $version

if (Test-Path $release) { Remove-Item $release -Recurse }
New-Item $release -ItemType Directory | Out-Null

dotnet publish "$root/src/Wakeful" -p:PublishProfile=framework-dependent
dotnet publish "$root/src/Wakeful" -p:PublishProfile=self-contained
& (Find-InnoSetup) /Qp "$root/installer/wakeful.iss"

Copy-Item "$artifacts/installer/Wakeful-Setup-$version.exe" $release
New-Zip 'self-contained' "Wakeful-$version-standalone.zip"
New-Zip 'framework-dependent' "Wakeful-$version-needs-dotnet10.zip"

# Same layout as the sha256sum tool: hash, two spaces, file name, and Unix line endings.
$checksums = Get-ChildItem $release -File | Get-FileHash -Algorithm SHA256 |
    ForEach-Object { "$($_.Hash.ToLower())  $(Split-Path $_.Path -Leaf)`n" }
Set-Content "$release/SHA256SUMS.txt" (-join $checksums) -NoNewline

# Kept outside the release folder, because everything in there becomes a download.
Set-Content "$artifacts/release-notes.md" $notes
Get-ChildItem $release | Format-Table Name, Length
