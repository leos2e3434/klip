[Setup]
AppId={{8F4B2C91-3D7A-4E12-9B55-1A2B3C4D5E6F}
AppName=Klip
AppVersion=1.2.1
AppPublisher=Klip Studio
DefaultDirName={localappdata}\Programs\Klip
DefaultGroupName=Klip
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=InstallerOutput
OutputBaseFilename=Klip-Setup-1.2.1
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
WizardResizable=no
SetupIconFile=Assets\app.ico
UninstallDisplayIcon={app}\Klip.exe
CloseApplications=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el Escritorio"; GroupDescription: "Accesos directos adicionales:"

[Files]
Source: "bin\Release\net10.0-windows\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Klip"; Filename: "{app}\Klip.exe"; IconFilename: "{app}\Klip.exe"; AppUserModelID: "Klip.Studio.DesktopApp"
Name: "{autodesktop}\Klip"; Filename: "{app}\Klip.exe"; IconFilename: "{app}\Klip.exe"; AppUserModelID: "Klip.Studio.DesktopApp"; Tasks: desktopicon

[Run]
Filename: "{app}\Klip.exe"; Description: "Iniciar Klip ahora"; Flags: nowait postinstall skipifsilent