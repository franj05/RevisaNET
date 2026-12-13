# RevisaNET · Francisco Reyes (franj05)
# SPDX-License-Identifier: MIT
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$projectXml = [xml][IO.File]::ReadAllText((Join-Path $projectRoot 'src\RevisaNET\RevisaNET.csproj'))
$appVersion = $projectXml.GetElementsByTagName('Version')[0].InnerText
$executable = Join-Path $projectRoot ("artifacts\win-x64-v" + $appVersion + '\RevisaNET.exe')
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    $executable = Join-Path $projectRoot 'artifacts\win-x64\RevisaNET.exe'
}
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw 'Primero compila con .\scripts\Compilar.ps1'
}

$launchOptions = @{
    FilePath = $executable
    WorkingDirectory = Split-Path -Parent $executable
}
# El manifiesto de la aplicación solicita los permisos de administrador.
Start-Process @launchOptions
