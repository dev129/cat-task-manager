; Inno Setup script: per-user install, no admin prompt.
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\out\publish"
#endif

[Setup]
AppId={{6C3E2B9A-41F7-4D8B-9C2E-5A7F1D3B8E21}
AppName=Cat Task Manager
AppVersion={#AppVersion}
AppPublisher=dev129
AppPublisherURL=https://github.com/dev129/cat-task-manager
DefaultDirName={autopf}\Cat Task Manager
DefaultGroupName=Cat Task Manager
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\out\installer
OutputBaseFilename=CatTaskManager-{#AppVersion}-setup
SetupIconFile=..\src\CatTaskManager\Assets\cat.ico
UninstallDisplayIcon={app}\CatTaskManager.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
LicenseFile=..\LICENSE

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "{#PublishDir}\CatTaskManager.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Cat Task Manager"; Filename: "{app}\CatTaskManager.exe"
Name: "{autodesktop}\Cat Task Manager"; Filename: "{app}\CatTaskManager.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\CatTaskManager.exe"; Description: "Open Cat Task Manager"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM CatTaskManager.exe /F"; Flags: runhidden; RunOnceId: "StopCat"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'CatTaskManager');
end;
