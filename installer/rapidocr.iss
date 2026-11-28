#define MyAppName "RapidOCR"
#define MyAppVersion "1.5.0"
#define MyAppPublisher "bobo"
#define MyAppExeName "RapidOCR.Win.exe"
#define PublishDir "..\\src\\RapidOCR.Win\\bin\\Release\\net8.0-windows\\win-x64\\publish"

[Setup]
AppId={{8A6C9A3E-7D8C-4A6B-A1F1-rapid-ocr-win}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={commonpf}\\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableDirPage=no
DisableProgramGroupPage=no
OutputDir=..\\dist
OutputBaseFilename=RapidOCR-v{#MyAppVersion}-win-x64-Setup
Compression=lzma
SolidCompression=yes
SetupIconFile=..\\src\\OCRlogo.ico
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "{#PublishDir}\\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "..\\scripts\\tools\\rapidocr\\win7_x64_RapidOCR-json\\*"; DestDir: "{app}\\scripts\\tools\\rapidocr\\win7_x64_RapidOCR-json"; Flags: ignoreversion recursesubdirs
Source: "..\\scripts\\tools\\RapidOCR_json.exe"; DestDir: "{app}\\scripts\\tools"; Flags: ignoreversion

[Icons]
Name: "{group}\\{#MyAppName}"; Filename: "{app}\\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{group}\\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{commondesktop}\\{#MyAppName}"; Filename: "{app}\\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "创建桌面图标"; Flags: unchecked

[Run]
Filename: "{app}\\{#MyAppExeName}"; Description: "运行 {#MyAppName}"; Flags: nowait postinstall skipifsilent

[Dirs]
Name: "{app}\\data"; Flags: uninsalwaysuninstall
Name: "{app}\\data\\logs"; Flags: uninsalwaysuninstall
Name: "{app}\\data\\captures"; Flags: uninsalwaysuninstall
