#ifndef PublishDir
  #error "PublishDir must be defined"
#endif

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{5af85e83-6cc3-455b-8482-edaee22ee5f5}
AppName=FilmScanner
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\FilmScanner
DefaultGroupName=FilmScanner
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=FilmScannerDesktop-Setup-win-x64
Compression=lzma
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
UninstallDisplayIcon={app}\FilmScannerPC.exe

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\FilmScanner"; Filename: "{app}\FilmScannerPC.exe"
