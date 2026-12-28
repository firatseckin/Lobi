; Lobi - Turnuva Yönetim Sistemi kurulum betiği (Inno Setup 6)
; Derlemek için: kurulum\derle.ps1  (önce uygulamayı yayınlar, sonra bu betiği derler)

#define UygulamaAdi "Lobi"
#define UygulamaTamAdi "Lobi - Turnuva Yönetim Sistemi"
#define Surum "2.0.0"
#define Yayinci "Fırat SEÇKİN"
#define ProgramDosyasi "Lobi.exe"

[Setup]
AppId={{7C3E2B9A-4F1D-4A8E-9B6C-2D5E8F1A3C47}
AppName={#UygulamaTamAdi}
AppVersion={#Surum}
AppVerName={#UygulamaAdi} {#Surum}
AppPublisher={#Yayinci}
AppPublisherURL=https://github.com/firatseckin/Lobi
AppSupportURL=https://github.com/firatseckin/Lobi
AppCopyright=© 2026 {#Yayinci}
VersionInfoVersion={#Surum}
VersionInfoDescription={#UygulamaTamAdi} Kurulumu
; Kullanıcı başına kurulum: yönetici izni istemez (okul laboratuvarı bilgisayarlarında da kurulur).
; Uygulama, veritabanını kurulduğu klasörde tuttuğu için o klasöre yazabilmelidir.
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#UygulamaAdi}
DefaultGroupName={#UygulamaAdi}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=cikti
OutputBaseFilename=Lobi_Kurulum_{#Surum}
SetupIconFile=..\src\Lobi.UI\Kaynaklar\lobi.ico
UninstallDisplayIcon={app}\{#ProgramDosyasi}
UninstallDisplayName={#UygulamaTamAdi}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
DisableWelcomePage=no
WizardImageFile=gorseller\sihirbaz_164.bmp,gorseller\sihirbaz_246.bmp,gorseller\sihirbaz_328.bmp
WizardSmallImageFile=gorseller\kucuk_55.bmp,gorseller\kucuk_83.bmp,gorseller\kucuk_110.bmp
InfoBeforeFile=bilgi.txt
CloseApplications=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; dotnet publish çıktısı (.NET çalışma ortamı dahil, ayrıca .NET kurmaya gerek yok)
Source: "yayin\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#UygulamaAdi}"; Filename: "{app}\{#ProgramDosyasi}"; Comment: "{#UygulamaTamAdi}"
Name: "{autodesktop}\{#UygulamaAdi}"; Filename: "{app}\{#ProgramDosyasi}"; Tasks: masaustu; Comment: "{#UygulamaTamAdi}"

[Run]
Filename: "{app}\{#ProgramDosyasi}"; Description: "{cm:LaunchProgram,{#UygulamaAdi}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Uygulamanın çalışırken oluşturduğu veritabanı (kaldırılınca veriler de silinir)
Type: files; Name: "{app}\lobi.db"
Type: files; Name: "{app}\lobi.db-wal"
Type: files; Name: "{app}\lobi.db-shm"
Type: files; Name: "{app}\lobi-yedek-*.db"
