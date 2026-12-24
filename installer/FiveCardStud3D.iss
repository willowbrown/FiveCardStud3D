; Inno Setup script for the Windows installer (FiveCardStud3D-Setup.exe).
; Build:  iscc installer\FiveCardStud3D.iss   (after building the Windows game)

#define AppVersion "1.0.0"

[Setup]
AppId={{5E0A7C94-2B1D-4F8E-9A63-7D4C0B1E8F52}
AppName=Five Card Stud 3D
AppVersion={#AppVersion}
AppPublisher=WilBrown Creative
AppPublisherURL=https://wilbrown.net/fivecardstud/
AppSupportURL=https://github.com/willowbrown/FiveCardStud3D/issues
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\FiveCardStud3D
DefaultGroupName=Five Card Stud 3D
SetupIconFile=..\FiveCardStud3D.ico
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\Release
OutputBaseFilename=FiveCardStud3D-Setup
UninstallDisplayIcon={app}\FiveCardStud3D.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "..\Builds\Windows\*"; DestDir: "{app}"; Excludes: "*_DoNotShip,*_BackUpThisFolder_ButDontShipItWithYourGame,UnityCrashHandler64.exe"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\Assets\Rocketbox\LICENSE.md"; DestDir: "{app}"; DestName: "LICENSE-Rocketbox.md"; Flags: ignoreversion

[Icons]
; Shortcuts start the game through cmd: a game started straight from a .lnk can freeze during start-up.
Name: "{autoprograms}\Five Card Stud 3D"; Filename: "{sys}\cmd.exe"; Parameters: "/c start """" ""{app}\FiveCardStud3D.exe"""; WorkingDir: "{app}"; IconFilename: "{app}\FiveCardStud3D.exe"; Flags: runminimized
Name: "{autodesktop}\Five Card Stud 3D"; Filename: "{sys}\cmd.exe"; Parameters: "/c start """" ""{app}\FiveCardStud3D.exe"""; WorkingDir: "{app}"; IconFilename: "{app}\FiveCardStud3D.exe"; Flags: runminimized; Tasks: desktopicon

[Run]
Filename: "{app}\FiveCardStud3D.exe"; Description: "Start Five Card Stud 3D"; Flags: nowait postinstall skipifsilent
