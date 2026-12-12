# RevisaNET · Francisco Reyes (franj05)
# SPDX-License-Identifier: MIT
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$executable = Join-Path $projectRoot 'artifacts\win-x64\RevisaNET.exe'
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw 'Primero compila con .\scripts\Compilar.ps1'
}

$launchOptions = @{
    FilePath = $executable
    WorkingDirectory = Split-Path -Parent $executable
}
# El manifiesto de la aplicación solicita los permisos de administrador.
Start-Process @launchOptions
