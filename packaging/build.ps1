# LIFE RPG 설치 파일 만들기 (Windows)
#   1) PyInstaller로 dist\LIFE RPG\ 폴더(실행 파일 + 에셋) 만들기
#   2) Inno Setup으로 dist\LIFE-RPG-Setup-<버전>.exe 만들기
# 준비: uv, Inno Setup 6  (winget install JRSoftware.InnoSetup --scope user)
# 실행: powershell -ExecutionPolicy Bypass -File packaging\build.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

# pyproject.toml의 버전을 설치 파일 버전으로 쓴다 (한 곳에서만 관리)
$version = (Select-String -Path pyproject.toml -Pattern '^version\s*=\s*"([^"]+)"').Matches[0].Groups[1].Value
if (-not $version) { throw "pyproject.toml에서 버전을 찾을 수 없습니다" }
Write-Host "LIFE RPG $version 빌드"

# 이 스크립트가 만드는 폴더만 지운다 (지우지 못하면 멈춘다: 게임이 실행 중이면 닫고 다시)
foreach ($old in @("build\pyi", "dist\LIFE RPG")) {
    if (Test-Path $old) { Remove-Item -Recurse -Force $old }
}
uv run --no-sync --with pyinstaller pyinstaller packaging\life_rpg.spec --noconfirm --workpath build\pyi --distpath dist
if ($LASTEXITCODE -ne 0) { throw "PyInstaller 빌드 실패" }

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6(ISCC.exe)을 찾을 수 없습니다. winget install JRSoftware.InnoSetup --scope user" }
& $iscc "/DAppVersion=$version" packaging\installer.iss
if ($LASTEXITCODE -ne 0) { throw "설치 파일 만들기 실패" }
Get-ChildItem dist\LIFE-RPG-Setup-*.exe | Format-Table Name, @{n="MB"; e={[math]::Round($_.Length / 1MB, 1)}}
