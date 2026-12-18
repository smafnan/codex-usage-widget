[Setup]
AppId=smafnan.CodexPulse
AppName=Codex Pulse
AppVersion=1.1.0
AppPublisher=smafnan
AppPublisherURL=https://github.com/smafnan/codex-usage-widget
DefaultDirName={localappdata}\Programs\Codex Pulse
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
SetupIconFile=..\pulse.ico
UninstallDisplayIcon={app}\CodexPulse.exe
LicenseFile=..\LICENSE
OutputDir=..\out
OutputBaseFilename=CodexPulse-Windows-x64-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"

[Icons]
Name: "{userprograms}\Codex Pulse"; Filename: "{app}\CodexPulse.exe"

[Run]
Filename: "{app}\CodexPulse.exe"; Description: "Launch Codex Pulse"; Flags: nowait postinstall skipifsilent
