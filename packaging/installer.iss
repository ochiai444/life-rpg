; LIFE RPG 설치 프로그램 (Inno Setup 6)
; 먼저 PyInstaller로 dist\LIFE RPG 를 만든 뒤: ISCC.exe packaging\installer.iss  (또는 packaging\build.ps1)
; 사용자 폴더(%LOCALAPPDATA%\Programs)에 설치하므로 관리자 권한이 필요 없다.

#define AppName "LIFE RPG"
; 버전은 build.ps1이 pyproject.toml에서 읽어 /DAppVersion=... 으로 넘긴다
#ifndef AppVersion
  #define AppVersion "0.0.0-dev"
#endif
#define AppExe "LIFE RPG.exe"

[Setup]
AppId={{8C7D3B52-4E1A-4C6B-9F0E-6A2D1B7C5E31}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=LIFE RPG
AppPublisherURL=https://github.com/ochiai444/life-rpg
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=LIFE-RPG-Setup-{#AppVersion}
SetupIconFile=..\assets\icon.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
; 업데이트할 때 예전 버전의 프로그램 파일을 먼저 지운다 (새 버전에서 빠진 파일이 남지 않게). 저장 파일은 다른 폴더라 안전.
Type: filesandordirs; Name: "{app}\_internal"

[Files]
Source: "..\dist\LIFE RPG\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autoprograms}\{#AppName} 성적 관리"; Filename: "{app}\{#AppExe}"; Parameters: "--grades"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

; 저장 파일(%LOCALAPPDATA%\LIFE RPG)은 삭제할 때 지우지 않는다 → 다시 설치해도 이어서 할 수 있다
