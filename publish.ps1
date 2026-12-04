# Maakt één losse HueDesk.exe waar .NET al in zit (werkt op elke Windows 10/11 x64-pc).
# Gebruik: rechtsklik -> "Uitvoeren met PowerShell", of in een terminal:  .\publish.ps1
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

dotnet publish HueDesk/HueDesk.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish

Write-Host ""
Write-Host "Klaar: $(Resolve-Path publish\HueDesk.exe)" -ForegroundColor Green
