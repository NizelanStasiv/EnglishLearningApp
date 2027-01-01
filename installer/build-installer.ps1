<#
.SYNOPSIS
    Publishes the app and builds the Windows x64 installer.
.DESCRIPTION
    Needs the .NET 10 SDK, the Visual C++ redistributable folder of Visual Studio or
    Build Tools, and Inno Setup 6. The script does not download or install any of them.
    "dotnet publish" restores the NuGet packages of the solution as usual.
.PARAMETER Version
    Version x.y.z. The default is the version in the Desktop project.
.PARAMETER SkipInstaller
    Only prepares the files in artifacts\publish.
#>
[CmdletBinding()]
param(
    [string]$Version,
    [switch]$SkipInstaller
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\EnglishLearningApp.Desktop\EnglishLearningApp.Desktop.csproj'
$artifacts = Join-Path $root 'artifacts'
$publish = Join-Path $artifacts 'publish'

if (-not $Version) {
    $node = ([xml](Get-Content -LiteralPath $project -Raw)).SelectSingleNode('/Project/PropertyGroup/Version')
    if ($null -eq $node) { throw "The project has no Version property: $project" }
    $Version = $node.InnerText.Trim()
}
if ($Version -notmatch '^[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}$') {
    throw "The version '$Version' is not valid. Use x.y.z, for example 1.2.0."
}

# Clear only the publish folder. A link is refused, because the delete could follow it.
foreach ($folder in @($artifacts, $publish)) {
    if ((Test-Path -LiteralPath $folder) -and
        ((Get-Item -LiteralPath $folder -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "The folder is a link. Remove it and run the script again: $folder"
    }
}
if (Test-Path -LiteralPath $publish) {
    Remove-Item -LiteralPath $publish -Recurse -Force
}

Write-Host "Publishing version $Version..."
& dotnet publish $project -c Release -r win-x64 -p:Platform=x64 "-p:Version=$Version" -o $publish -nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

# The AI engine needs the Visual C++ runtime next to the app. Take it only from the
# redistributable folder of Visual Studio, never from System32.
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere)) {
    throw 'vswhere.exe was not found. Install Visual Studio or Build Tools with the C++ build tools.'
}
$redistributables = foreach ($installation in (& $vswhere -products '*' -prerelease -property installationPath)) {
    $msvc = Join-Path $installation 'VC\Redist\MSVC'
    if (-not (Test-Path -LiteralPath $msvc)) { continue }
    foreach ($toolset in (Get-ChildItem -LiteralPath $msvc -Directory | Where-Object { $_.Name -match '^[0-9]+(\.[0-9]+){2,3}$' })) {
        $x64 = Join-Path $toolset.FullName 'x64'
        if (-not (Test-Path -LiteralPath $x64)) { continue }
        foreach ($crt in (Get-ChildItem -LiteralPath $x64 -Directory -Filter 'Microsoft.VC*.CRT')) {
            New-Object PSObject -Property @{ Version = [version]$toolset.Name; Path = $crt.FullName }
        }
    }
}
$redistributable = $redistributables | Sort-Object Version -Descending | Select-Object -First 1
if ($null -eq $redistributable) {
    throw 'The Visual C++ redistributable folder (VC\Redist\MSVC\<version>\x64\Microsoft.VC*.CRT) was not found.'
}

$runtimeFiles = @('msvcp140.dll', 'vcruntime140.dll', 'vcruntime140_1.dll')
Write-Host "Copying the Visual C++ runtime from $($redistributable.Path)"
foreach ($name in $runtimeFiles) {
    Copy-Item -LiteralPath (Join-Path $redistributable.Path $name) -Destination $publish -Force
}

Get-ChildItem -LiteralPath $publish -Recurse -File -Filter '*.pdb' | Remove-Item -Force

$required = @(
    'EnglishLearningApp.Desktop.exe',
    'EnglishLearningApp.Desktop.pri',
    'coreclr.dll',
    'Microsoft.ui.xaml.dll'
) + $runtimeFiles
$missing = @($required | Where-Object { -not (Test-Path -LiteralPath (Join-Path $publish $_) -PathType Leaf) })
if ($missing.Count -gt 0) { throw "Files are missing in ${publish}: $($missing -join ', ')" }

# The installer uses this list to remove the files that a newer version no longer has.
$manifest = Join-Path $publish 'install-files.txt'
$files = @(Get-ChildItem -LiteralPath $publish -Recurse -File |
    ForEach-Object { $_.FullName.Substring($publish.Length + 1) }) + 'install-files.txt'
Set-Content -LiteralPath $manifest -Value ($files | Sort-Object) -Encoding UTF8
Write-Host "Published $($files.Count) files to $publish"

if ($SkipInstaller) {
    Write-Host 'The installer was skipped.'
    exit 0
}

$candidates = @()
$command = Get-Command 'ISCC.exe' -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
if ($null -ne $command) { $candidates += $command.Path }
foreach ($base in @(${env:ProgramFiles(x86)}, $env:ProgramFiles, (Join-Path $env:LOCALAPPDATA 'Programs'))) {
    if ($base) { $candidates += Join-Path $base 'Inno Setup 6\ISCC.exe' }
}
$iscc = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if ($null -eq $iscc) {
    Write-Host 'Inno Setup 6 (ISCC.exe) was not found. Install version 6, then run this script again:'
    Write-Host '    winget install --id JRSoftware.InnoSetup --exact --version 6.7.3'
    exit 1
}

& $iscc /Qp "/DAppVersion=$Version" "/DSourceDir=$publish" "/DOutputDir=$artifacts" (Join-Path $PSScriptRoot 'EnglishLearningApp.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit code $LASTEXITCODE." }

$setup = Join-Path $artifacts "EnglishLearningApp-Setup-$Version-x64.exe"
if (-not (Test-Path -LiteralPath $setup)) { throw "The installer was not created: $setup" }
Write-Host "Setup:   $setup"
Write-Host ('Size:    {0:N1} MB' -f ((Get-Item -LiteralPath $setup).Length / 1MB))
Write-Host "SHA-256: $((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant())"
