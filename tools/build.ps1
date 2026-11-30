# Run in Developer PowerShell for Visual Studio 2022 (or pass -MSBuild a full path).
param([string]$MSBuild = 'msbuild', [switch]$WindowsChecks)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    & $MSBuild 'RemBuro.sln' /t:Rebuild /p:Configuration=Release '/p:Platform=Any CPU' /v:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Solution build failed.' }
    $checkArgs = @()
    if ($WindowsChecks) { $checkArgs += '--windows' }
    & '.\tests\bin\Release\RemBuro.Checks.exe' @checkArgs
    if ($LASTEXITCODE -ne 0) { throw 'Checks failed. Release file not replaced.' }
    New-Item -ItemType Directory -Force 'release' | Out-Null
    Copy-Item 'desktop\bin\Release\RemBuro.exe' 'release\RemBuro.exe' -Force
    Get-FileHash 'release\RemBuro.exe' -Algorithm SHA256
} finally { Pop-Location }
