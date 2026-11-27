; ================================================================================
;  NotepadApp kurulum betigi (Inno Setup)
;
;  En kolayi: repo kokunden  powershell -ExecutionPolicy Bypass -File installer\kurulum-olustur.ps1
;  Elle:
;    dotnet publish src/NotepadApp.WinForms -c Release -r win-x64 --self-contained false -o publish/NotepadApp
;    ISCC.exe installer\NotepadApp.iss
;  Cikti: installer\Output\NotepadApp-Kurulum-1.0.0.exe
;
;  Gereksinim: .NET 10 Desktop Runtime (x64): yoksa indirilip sessizce kurulur; olmazsa kurulum hata verip durur.
;  Kaldirinca: program klasoru silinir; %LocalAppData%\NotepadApp (NOTLAR, yedekler, loglar) KALIR.
; ================================================================================

#define UygulamaAdi "NotepadApp"
#define GorunenAd "NotepadApp"
#define UygulamaSurumu "1.0.0"
#define Yayinci "Ali İstanbullu"
#define ExeAdi "NotepadApp.exe"
#define YayinKlasoru "..\publish\NotepadApp"

#define RuntimeUrl "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe"
#define RuntimeDosyasi "windowsdesktop-runtime-win-x64.exe"

[Setup]
AppId={{6E2A9C47-3B18-4D5F-9A0C-7E41B2D8F6A3}
AppName={#GorunenAd}
AppVersion={#UygulamaSurumu}
AppPublisher={#Yayinci}
DefaultDirName={autopf}\{#UygulamaAdi}
DefaultGroupName={#GorunenAd}
PrivilegesRequired=admin
; x64 Windows 10/11. Arm64 Windows reddedilir: orada x64 .NET "dotnet\x64" klasorune kurulur, test edilmedi.
ArchitecturesAllowed=x64compatible and not arm64
; .NET 10, Windows 7/8.1 desteklemez: kurulum orada hic baslamaz.
MinVersion=10.0
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename={#UygulamaAdi}-Kurulum-{#UygulamaSurumu}
SetupIconFile=..\assets\notepadapp.ico
UninstallDisplayIcon={app}\{#ExeAdi}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "Masaüstüne kısayol oluştur"; GroupDescription: "Kısayollar:"
Name: "baslatmenusu"; Description: "Başlat menüsüne kısayol oluştur"; GroupDescription: "Kısayollar:"

[Files]
; publish -r win-x64: sadece x64 Windows dosyalari gelir.
Source: "{#YayinKlasoru}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autodesktop}\{#GorunenAd}"; Filename: "{app}\{#ExeAdi}"; Tasks: masaustu
Name: "{group}\{#GorunenAd}"; Filename: "{app}\{#ExeAdi}"; Tasks: baslatmenusu
Name: "{group}\{#GorunenAd} Kaldır"; Filename: "{uninstallexe}"; Tasks: baslatmenusu

[UninstallDelete]
; Program klasoru TAMAMEN silinir. Notlar, yedekler ve loglar (%LocalAppData%\NotepadApp) bilerek SILINMEZ.
Type: filesandordirs; Name: "{app}"

[Run]
Filename: "{app}\{#ExeAdi}"; Description: "NotepadApp'i başlat"; Flags: nowait postinstall skipifsilent

[Code]
var
  IndirmeSayfasi: TDownloadWizardPage;   // indirilen dosyalar {tmp}'ye gelir, kurulum bitince silinir

procedure InitializeWizard;
begin
  IndirmeSayfasi := CreateDownloadPage('Gerekli dosyalar indiriliyor',
    'NotepadApp için .NET 10 Desktop Runtime indiriliyor, lütfen bekleyin.', nil);
end;

// .NET 10 Desktop Runtime (x64) kurulu mu? Microsoft'un kurdugu klasorde 10.x surumu aranir.
function RuntimeKuruluMu: Boolean;
var
  Bulunan: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), Bulunan);
  if Result then
    FindClose(Bulunan);
end;

// Indirilen kurulum programini sessizce calistirir. Basarisizsa False ve hata mesaji.
// 0 = basarili, 3010/1641 = basarili ama yeniden baslatma gerekli, 1638 = daha yeni surumu zaten kurulu.
function SessizKur(Dosya, Ad: String; var Hata: String): Boolean;
var
  Sayfa: TOutputMarqueeProgressWizardPage;
  CikisKodu: Integer;
begin
  Result := False;
  Sayfa := CreateOutputMarqueeProgressPage(Ad + ' kuruluyor', 'Bu birkaç dakika sürebilir, lütfen bekleyin.');
  Sayfa.Show;
  try
    Sayfa.Animate;
    if not Exec(ExpandConstant('{tmp}\') + Dosya, '/install /quiet /norestart', '', SW_HIDE, ewWaitUntilTerminated, CikisKodu) then
    begin
      Hata := Ad + ' kurulum programı çalıştırılamadı: ' + SysErrorMessage(CikisKodu);
      Exit;
    end;
    if (CikisKodu <> 0) and (CikisKodu <> 3010) and (CikisKodu <> 1641) and (CikisKodu <> 1638) then
    begin
      Hata := Ad + ' kurulumu başarısız oldu (çıkış kodu ' + IntToStr(CikisKodu) + ').';
      Exit;
    end;
    Result := True;
  finally
    Sayfa.Hide;
  end;
end;

// "Kur" dugmesine basilinca: .NET yoksa indirilir ve kurulur. Hata olursa kurulum ilerlemez.
function NextButtonClick(CurPageID: Integer): Boolean;
var
  Hata: String;
begin
  Result := True;
  if (CurPageID <> wpReady) or RuntimeKuruluMu then
    Exit;

  IndirmeSayfasi.Clear;
  IndirmeSayfasi.Add('{#RuntimeUrl}', '{#RuntimeDosyasi}', '');
  IndirmeSayfasi.Show;
  try
    try
      IndirmeSayfasi.Download;
    except
      if not IndirmeSayfasi.AbortedByUser then
        SuppressibleMsgBox('.NET 10 Desktop Runtime indirilemedi. İnternet bağlantınızı kontrol edip tekrar deneyin.' + #13#10#13#10 +
          AddPeriod(GetExceptionMessage), mbCriticalError, MB_OK, IDOK);
      Result := False;
      Exit;
    end;
  finally
    IndirmeSayfasi.Hide;
  end;

  if not SessizKur('{#RuntimeDosyasi}', '.NET 10 Desktop Runtime', Hata) or not RuntimeKuruluMu then
  begin
    if Hata = '' then Hata := '.NET 10 Desktop Runtime kuruldu görünüyor ama bulunamadı.';
    SuppressibleMsgBox(Hata + #13#10#13#10 + 'NotepadApp kurulamadı.', mbCriticalError, MB_OK, IDOK);
    Result := False;
  end;
end;
