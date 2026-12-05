<#
.SYNOPSIS
    Готовит архив исходников для релиза и печатает SHA256.

.DESCRIPTION
    GPLv3 (раздел 6) требует, чтобы вместе с собранным exe был доступен Corresponding Source.
    Скрипт упаковывает текущий коммит (git archive) в dist\ss-client-<версия>-source.zip.
    Пакеты NuGet в архив не попадают — они восстанавливаются командой nuget restore.

.PARAMETER Version
    Версия для имени файла. По умолчанию берётся из UpdateChecker.cs.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\make-source-release.ps1
#>
[CmdletBinding()]
param(
    [string]$Version
)

$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    if (-not $Version) {
        $checker = Join-Path $root 'shadowsocks-csharp\Controller\Service\UpdateChecker.cs'
        if (Test-Path $checker) {
            $m = Select-String -Path $checker -Pattern 'Version\s*=\s*"([0-9.]+)"' | Select-Object -First 1
            if ($m) { $Version = $m.Matches[0].Groups[1].Value }
        }
    }
    if (-not $Version) { $Version = 'dev' }

    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Force -Path $dist | Out-Null
    $zip = Join-Path $dist ("ss-client-{0}-source.zip" -f $Version)

    if (Test-Path $zip) { Remove-Item $zip -Force }
    $prefix = "ss-client-$Version/"
    & git archive --format=zip "--prefix=$prefix" -o $zip HEAD
    if ($LASTEXITCODE -ne 0) { throw 'git archive завершился с ошибкой' }

    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash
    $size = [math]::Round((Get-Item $zip).Length / 1KB)
    Write-Host ''
    Write-Host "Исходники: $zip ($size КБ)" -ForegroundColor Green
    Write-Host "SHA256: $hash"
}
finally {
    Pop-Location
}
