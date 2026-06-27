; =========================================================================
; Kronos — Inno Setup script
; Παράγει έναν classic Windows installer (.exe) με shortcut/uninstall entries.
; Προτιμήστε αυτόν τον installer αν ΔΕΝ χρειάζεστε auto-update (αλλιώς: Velopack).
;
; Χρήση τοπικά:
;   1) Εγκαταστήστε το Inno Setup 6  (https://jrsoftware.org/isdl.php)
;   2) dotnet publish (βλ. CI / RUN.md)
;   3) iscc installer\Kronos.iss  ή μέσω Compile button στο ISCC GUI
; =========================================================================

#define MyAppName "Kronos"
#define MyAppPublisher "Kronos"
#define MyAppURL "https://example.com"
#define MyAppExeName "Kronos.exe"

; Το version περνάει από command line με: iscc /DMyAppVersion=1.0.0 ...
; Αν δεν έχει οριστεί, πέφτει στο 0.0.0 ως safety default.
#ifndef MyAppVersion
#define MyAppVersion "0.0.0"
#endif

; Source directory: path που έχει ήδη περάσει από dotnet publish.
; Παραμετροποιείται από command line.
#ifndef SourceDir
#define SourceDir "..\publish\win-x64"
#endif

[Setup]
; Νέο AppId: ξεχωριστό προϊόν από παλιό TaxSystemClone (όχι in-place upgrade).
AppId={{A7E3F1C2-8B4D-4E1A-9F2C-6D5B8A3E0C11}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\dist\installer
OutputBaseFilename=Kronos-Setup-{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayIcon={app}\{#MyAppExeName}
MinVersion=0,10.0

[Languages]
Name: "greek";  MessagesFile: "compiler:Languages\Greek.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Αντιγραφή όλων των αρχείων από το publish folder. Το "recursesubdirs" καλύπτει
; WPF resources, runtimes folders, και τυχόν υπο-φακέλους που παράγει το publish.
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Απεγκατάσταση {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
