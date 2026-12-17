; PATCHFORGE Inno Setup Script
; Build with: iscc PatchForge-Setup.iss

#define MyAppName "PATCHFORGE"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "PatchForge Project"
#define MyAppURL "https://github.com/patchforge/patchforge"
#define MyAppExeName "PatchForge.App.Wpf.exe"

[Setup]
; Inno Setup version and application details
AppId={{5A1B2C3D-4E5F-6A7B-8C9D-0E1F2A3B4C5D}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={localappdata}\PatchForge
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
LicenseFile=LICENSE
InfoBeforeFile=readme.txt
OutputDir=installer
OutputBaseFilename=PatchForge-Setup-x64
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ChangesAssociations=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Desktop shortcut"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Source: PatchForge.App.Wpf release output
Source: "src\PatchForge.App.Wpf\bin\Release\net10.0-windows10.0.19041.0\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Source: PatchForge.Core dependencies
Source: "src\PatchForge.Core\bin\Release\net10.0-windows10.0.19041.0\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,#MyAppName}"; Filename: "{uninstallexe}"
Name: "{userdesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
begin
  Result := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  // Preserve user data on uninstall - do not delete user data directories
end;