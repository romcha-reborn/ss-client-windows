<#
.SYNOPSIS
    Собирает Shadowsocks.exe (x86, .NET Framework 4.8) из checkout'а shadowsocks-windows и пакует zip.

.DESCRIPTION
    Требуется Visual Studio 2019/2022 с workload «.NET desktop build tools»
    (или отдельный VS Build Tools): нужны MSBuild и targeting pack .NET Framework 4.8.
    Скрипт сам находит MSBuild через vswhere, восстанавливает NuGet-пакеты и собирает Release|x86.

.PARAMETER Repo
    Каталог checkout'а. По умолчанию — корень этого репозитория.

.PARAMETER OutDir
    Куда положить zip. По умолчанию dist\ в корне проекта.

.PARAMETER SkipRestore
    Не запускать nuget restore (пакеты уже в repo\packages).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\build-windows.ps1
#>
[CmdletBinding()]
param(
    [string]$Repo,
    [string]$OutDir,
    [switch]$SkipRestore
)

$ErrorActionPreference = 'Stop'

# значения по умолчанию считаем здесь: в param() $PSScriptRoot ещё не доступен
if (-not $Repo) { $Repo = Join-Path $PSScriptRoot '..' }
if (-not $OutDir) { $OutDir = Join-Path $PSScriptRoot '..\dist' }

function Fail([string]$Message) {
    Write-Host "ОШИБКА: $Message" -ForegroundColor Red
    exit 1
}

$Repo = (Resolve-Path $Repo).Path
$project = Join-Path $Repo 'shadowsocks-csharp\shadowsocks-csharp.csproj'
if (-not (Test-Path $project)) { Fail "не найден $project" }

# --- MSBuild -----------------------------------------------------------------
# ProgramFiles(x86) есть не в каждом окружении (здесь, например, переменной нет),
# поэтому путь вычисляем с запасным вариантом.
$programFilesX86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
if (-not $programFilesX86 -and (Test-Path 'C:\Program Files (x86)')) {
    $programFilesX86 = 'C:\Program Files (x86)'
}
if (-not $programFilesX86) { $programFilesX86 = $env:ProgramFiles }

$msbuild = $null
$vswhere = Join-Path $programFilesX86 'Microsoft Visual Studio\Installer\vswhere.exe'
if (Test-Path $vswhere) {
    $found = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' 2>$null
    if ($found) { $msbuild = ($found | Select-Object -First 1) }
}
# Запасной поиск: VS 2019/2022 без vswhere или с неполным кэшем инсталлятора
if (-not $msbuild) {
    $candidates = @()
    foreach ($root in @($programFilesX86, $env:ProgramFiles) | Where-Object { $_ }) {
        $candidates += Get-ChildItem (Join-Path $root 'Microsoft Visual Studio\20*\*\MSBuild\Current\Bin\MSBuild.exe') -ErrorAction SilentlyContinue
    }
    if ($candidates) { $msbuild = ($candidates | Select-Object -First 1).FullName }
}
if (-not $msbuild) {
    Fail @'
MSBuild не найден. Нужен Visual Studio 2019+ или VS Build Tools с workload
«.NET desktop build tools» (+ targeting pack .NET Framework 4.8).
Установка (под администратором):
  winget install Microsoft.VisualStudio.2022.BuildTools --override "--quiet --add Microsoft.VisualStudio.Workload.ManagedDesktopBuildTools --includeRecommended"
Подробности — docs\WINDOWS.md.
'@
}
Write-Host "MSBuild: $msbuild"

# --- nuget restore -----------------------------------------------------------
if (-not $SkipRestore) {
    $nuget = Join-Path $PSScriptRoot 'bin\nuget.exe'
    if (-not (Test-Path $nuget)) {
        Write-Host 'Скачиваю nuget.exe...'
        New-Item -ItemType Directory -Force -Path (Split-Path $nuget) | Out-Null
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri 'https://dist.nuget.org/win-x86-commandline/latest/nuget.exe' -OutFile $nuget -UseBasicParsing
    }
    Write-Host 'nuget restore...'
    & $nuget restore (Join-Path $Repo 'shadowsocks-windows.sln') -NonInteractive -Verbosity quiet
    if ($LASTEXITCODE -ne 0) { Fail 'nuget restore завершился с ошибкой' }
}

# --- build -------------------------------------------------------------------
$output = Join-Path $Repo 'shadowsocks-csharp\bin\x86\Release'
# выходной каталог чистим целиком: иначе после удаления языков в пакет попадают
# устаревшие спутниковые сборки (fr\, ja\ и т.п.) от прошлых сборок
if (Test-Path $output) {
    try { Remove-Item $output -Recurse -Force }
    catch { Fail "не удалось очистить $output — закройте запущенный Shadowsocks.exe и повторите" }
}
Write-Host 'Сборка Release|x86...'
& $msbuild $project /p:Configuration=Release /p:Platform=x86 /v:minimal /nologo
if ($LASTEXITCODE -ne 0) { Fail 'сборка завершилась с ошибкой' }

$exe = Join-Path $output 'Shadowsocks.exe'
if (-not (Test-Path $exe)) { Fail "после сборки нет $exe" }

# --- упаковка ----------------------------------------------------------------
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$version = (Get-Item $exe).VersionInfo.ProductVersion
$zip = Join-Path (Resolve-Path $OutDir).Path ("ss-client-{0}-win-x86.zip" -f $version)

$staging = Join-Path $env:TEMP ('ss-client-pack-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force -Path $staging | Out-Null
Copy-Item $exe $staging
# спутниковые сборки локализации (ru\Shadowsocks.resources.dll и т.п.)
Get-ChildItem $output -Directory | Where-Object { $_.Name -match '^[a-z]{2}(-[A-Za-z]+)?$' } | ForEach-Object {
    Copy-Item $_.FullName (Join-Path $staging $_.Name) -Recurse
}
# Cloak-плагин, если рядом с исходниками лежит собранный ck-client.exe
$plugin = Join-Path $Repo 'shadowsocks-csharp\Data\ck-client.exe'
if (Test-Path $plugin) {
    Copy-Item $plugin $staging
    Write-Host 'В пакет добавлен ck-client.exe'
} else {
    Write-Host 'ck-client.exe не найден — пакет без Cloak-плагина (см. docs\WINDOWS.md)'
}

if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zip
Remove-Item $staging -Recurse -Force

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
$size = [math]::Round((Get-Item $zip).Length / 1KB)
Write-Host ''
Write-Host "Готово: $zip ($size КБ)" -ForegroundColor Green
Write-Host "SHA256: $hash"
