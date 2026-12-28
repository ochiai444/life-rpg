# LIFE RPG 설치 파일 만들기 (Windows)
#   1) PyInstaller로 dist\LIFE RPG\ 폴더(실행 파일 + 에셋) 만들기
#   2) Inno Setup으로 dist\LIFE-RPG-Setup-<버전>.exe 만들기
# 준비: uv, Inno Setup 6  (winget install JRSoftware.InnoSetup --scope user)
# 실행: powershell -ExecutionPolicy Bypass -File packaging\build.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

Remove-Item -Recurse -Force build, "dist\LIFE RPG" -ErrorAction SilentlyContinue
uv run --no-sync --with pyinstaller pyinstaller packaging\life_rpg.spec --noconfirm --workpath build\pyi --distpath dist
if ($LASTEXITCODE -ne 0) { throw "PyInstaller 빌드 실패" }

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6(ISCC.exe)을 찾을 수 없습니다. winget install JRSoftware.InnoSetup --scope user" }
& $iscc packaging\installer.iss
if ($LASTEXITCODE -ne 0) { throw "설치 파일 만들기 실패" }
Get-ChildItem dist\LIFE-RPG-Setup-*.exe | Format-Table Name, @{n="MB"; e={[math]::Round($_.Length / 1MB, 1)}}
