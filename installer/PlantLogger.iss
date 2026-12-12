#define AppName "PlantLogger"
#define AppVersion "1.0.0"
#define AppPublisher "PlantLogger"
#define PublishDir "..\backend\PlantLogger.Desktop\bin\Release\net10.0-windows\win-x64\publish"

[Setup]
AppId={{BCB6816A-73E2-4F29-B3B6-2D87C043D217}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\PlantLogger
DefaultGroupName=PlantLogger
OutputDir=.
OutputBaseFilename=PlantLogger-Setup-{#AppVersion}
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
WizardStyle=modern
UninstallDisplayIcon={app}\PlantLogger.exe

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\PlantLogger"; Filename: "{app}\PlantLogger.exe"
Name: "{autodesktop}\PlantLogger"; Filename: "{app}\PlantLogger.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"

[Code]
function IsWebView2RuntimeInstalled: Boolean;
var
  Version: String;
begin
  Result :=
    RegQueryStringValue(HKLM, 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F1E7E1D2-5B87-4D56-8B1F-8A74E7A8F0E3}', 'pv', Version) or
    RegQueryStringValue(HKCU, 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F1E7E1D2-5B87-4D56-8B1F-8A74E7A8F0E3}', 'pv', Version);
end;

function InitializeSetup: Boolean;
begin
  Result := True;
  if not IsWebView2RuntimeInstalled then
    MsgBox('Microsoft Edge WebView2 Runtime is required. Install the Evergreen WebView2 Runtime before starting PlantLogger.', mbInformation, MB_OK);
end;
