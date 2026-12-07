#define AppVersion "1.1.2"
[Setup]
AppId={{CDB1D014-CF91-4D1E-9D60-567B0C6FB679}
AppName=AutoClick
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\AutoClick
DefaultGroupName=AutoClick
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=AutoClick-Setup
; Setup uses standard installer icon; application retains its own icon.
UninstallDisplayIcon={app}\AutoClick.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
[Files]
Source: "..\dist\AutoClick\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autodesktop}\AutoClick"; Filename: "{app}\AutoClick.exe"
Name: "{group}\AutoClick"; Filename: "{app}\AutoClick.exe"
[Run]
Filename: "{app}\AutoClick.exe"; Description: "Launch AutoClick"; Flags: nowait postinstall skipifsilent





