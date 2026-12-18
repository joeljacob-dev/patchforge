; PATCHFORGE Inno Setup Script
; Build with: dotnet publish (see [Files]) then: iscc PatchForge-Setup.iss

#define MyAppName "PATCHFORGE"
; CI passes the version from the git tag: iscc /DMyAppVersion=1.2.3 PatchForge-Setup.iss
#ifndef MyAppVersion
  #define MyAppVersion "1.0.1"
#endif
#define MyAppPublisher "PatchForge Project"
#define MyAppURL "https://github.com/joeljacob-dev/patchforge"
#define MyAppExeName "PatchForge.App.Wpf.exe"

[Setup]
; Inno Setup version and application details
AppId={{9DAFC10B-1F09-4DBF-9201-18CA46EBCCC8}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
VersionInfoVersion={#MyAppVersion}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={localappdata}\Programs\PatchForge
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
; Self-contained output of: dotnet publish src/PatchForge.App.Wpf -c Release -r win-x64 --self-contained true -o publish/win-x64
Source: "publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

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