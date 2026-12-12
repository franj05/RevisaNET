# RevisaNET · Francisco Reyes (franj05)
# SPDX-License-Identifier: MIT
param(
    [switch]$Autocontenido
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$projectFile = Join-Path $projectRoot 'src\RevisaNET\RevisaNET.csproj'
$publishDirectory = Join-Path $projectRoot 'artifacts\win-x64'
$selfContained = if ($Autocontenido) { 'true' } else { 'false' }

& dotnet publish $projectFile -c Release -r win-x64 --self-contained $selfContained -o $publishDirectory
if ($LASTEXITCODE -ne 0) {
    throw "La compilación terminó con código $LASTEXITCODE."
}

Write-Host "Aplicación publicada en $publishDirectory"
Write-Host 'Para abrirla: .\scripts\Iniciar.ps1'
