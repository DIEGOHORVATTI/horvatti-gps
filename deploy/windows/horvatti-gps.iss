; Horvatti GPS: the Windows installer (Inno Setup 6), made from the bundle deploy/windows/package.sh
; publishes. Fields, profiles and settings are in Documents\AgOpenWeb: neither an update nor an
; uninstall touches them.
;
;   iscc /DAppVersion=26.8.1 /DBundle=C:\path\agopenweb-win-x64 deploy\windows\horvatti-gps.iss

#ifndef AppVersion
  #error Pass /DAppVersion=<version>
#endif
#ifndef Bundle
  #error Pass /DBundle=<the extracted agopenweb-win-x64 folder>
#endif
#define Exe "AgOpenWeb.Desktop.exe"
#define Rule "Horvatti GPS"

[Setup]
AppId={{6E0B7C52-3E0F-4B53-9C0E-7B1D0C5A5F21}
AppName=Horvatti GPS
AppVersion={#AppVersion}
AppPublisher=Horvatti
AppPublisherURL=https://www.horvatti.com
DefaultDirName={autopf}\Horvatti GPS
DisableProgramGroupPage=yes
LicenseFile=..\..\LICENSE.md
SetupIconFile=..\..\Platforms\AgOpenWeb.Desktop\Assets\agopenweb.ico
UninstallDisplayIcon={app}\{#Exe}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
CloseApplications=yes
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
OutputBaseFilename=horvatti-gps-setup-x64

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[InstallDelete]
; No library of the old version stays behind an update. Only the program's own kind of file: the
; folder is the operator's choice and may hold others.
Type: files; Name: "{app}\*.dll"

[Files]
Source: "{#Bundle}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\Horvatti GPS"; Filename: "{app}\{#Exe}"
Name: "{autodesktop}\Horvatti GPS"; Filename: "{app}\{#Exe}"; Tasks: desktopicon

[Run]
; The steering modules and the cab's tablets reach the app over the local network.
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#Rule}"""; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""{#Rule}"" dir=in action=allow program=""{app}\{#Exe}"" enable=yes profile=private,domain"; Flags: runhidden
Filename: "{app}\{#Exe}"; Description: "{cm:LaunchProgram,Horvatti GPS}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#Rule}"""; Flags: runhidden; RunOnceId: "firewall"
