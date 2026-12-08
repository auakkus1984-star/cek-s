; ÇEKÜS Birim Takip Programı - Inno Setup kurulum betiği (Ay Yazılım)
; "Sunucu bilgisayar" seçilirse SQL Server Express'i sessizce kurar ve her şeyi otomatik ayarlar.
#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif
#define MyAppName "ÇEKÜS Birim Takip"
#define MyAppExe "Cekus.exe"

[Setup]
AppId={{B703FBE8-DC38-4E77-833C-21FF42A93C6D}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher=Ay Yazılım
DefaultDirName={autopf}\Ay Yazilim\Cekus
DefaultGroupName=Ay Yazılım\ÇEKÜS Birim Takip
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=Cekus-Kurulum-{#MyAppVersion}
Compression=lzma2
SolidCompression=no
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAppExe}
UninstallDisplayName={#MyAppName}
SetupLogging=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Types]
Name: "istemci"; Description: "Kullanıcı bilgisayarı (yalnızca program)"
Name: "sunucu"; Description: "Sunucu bilgisayar (program + SQL Server veritabanı) — yalnızca BİR bilgisayara"

[Components]
Name: "program"; Description: "ÇEKÜS Birim Takip Programı"; Types: istemci sunucu; Flags: fixed
Name: "veritabani"; Description: "SQL Server Express + otomatik ayarlar (TCP/IP, Browser, güvenlik duvarı, Cekus veritabanı)"; Types: sunucu

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
; Program kendini güncelleyebilsin diye kullanıcılara bu klasörde değiştirme izni verilir
Name: "{app}"; Permissions: users-modify

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: program
Source: "..\docs\sunucu-kurulum.sql"; DestDir: "{app}\docs"; Flags: ignoreversion; Components: program
Source: "..\README.md"; DestDir: "{app}\docs"; DestName: "KULLANIM.md"; Flags: ignoreversion; Components: program
Source: "..\sqlmedia\SQLEXPR_x64_ENU.exe"; Flags: dontcopy nocompression

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[Code]
var
  SifrePage: TInputQueryWizardPage;
  SqlHata: String;
  YenidenBaslat: Boolean;

function SqlOrnekId(): String;
begin
  Result := '';
  if not RegQueryStringValue(HKLM64, 'SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL', 'SQLEXPRESS', Result) then
    Result := '';
end;

procedure InitializeWizard();
begin
  SifrePage := CreateInputQueryPage(wpSelectComponents,
    'Veritabanı Şifresi',
    'Diğer bilgisayarların veritabanına bağlanacağı şifreyi belirleyin.',
    'Bu şifre SQL Server''daki "cekus" kullanıcısının şifresidir. Kullanıcı bilgisayarlarına programı kurduktan sonra ' +
    'ilk açılışta bu şifre girilecektir. Lütfen bir yere not alın. (En az 8 karakter)');
  SifrePage.Add('Şifre:', True);
  SifrePage.Add('Şifre (tekrar):', True);
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = SifrePage.ID) and (not WizardIsComponentSelected('veritabani'));
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = SifrePage.ID then
  begin
    if Length(SifrePage.Values[0]) < 8 then
    begin
      MsgBox('Şifre en az 8 karakter olmalıdır.', mbError, MB_OK);
      Result := False;
    end
    else if SifrePage.Values[0] <> SifrePage.Values[1] then
    begin
      MsgBox('Şifreler aynı değil.', mbError, MB_OK);
      Result := False;
    end;
  end;
end;

function RastgeleSifre(): String;
var
  i: Integer;
  Harfler: String;
begin
  Harfler := 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789';
  Result := 'Ck!9';
  for i := 1 to 24 do
    Result := Result + Harfler[Random(Length(Harfler)) + 1];
end;

function Calistir(const Dosya, Parametre, Durum: String): Integer;
var
  Kod: Integer;
begin
  WizardForm.StatusLabel.Caption := Durum;
  if not Exec(Dosya, Parametre, '', SW_HIDE, ewWaitUntilTerminated, Kod) then
    Kod := -1;
  Log(Dosya + ' -> ' + IntToStr(Kod));
  Result := Kod;
end;

function SqlKur(): Boolean;
var
  Kod: Integer;
  Klasor, Hesap, Params: String;
begin
  Result := True;
  if SqlOrnekId() <> '' then
  begin
    Log('SQLEXPRESS zaten kurulu, kurulum atlandı.');
    Exit;
  end;

  ExtractTemporaryFile('SQLEXPR_x64_ENU.exe');
  Klasor := ExpandConstant('{tmp}\sqlkurulum');
  Kod := Calistir(ExpandConstant('{tmp}\SQLEXPR_x64_ENU.exe'), '/q /x:"' + Klasor + '"',
    'SQL Server kurulum dosyaları açılıyor...');
  if (Kod <> 0) or (not FileExists(Klasor + '\SETUP.EXE')) then
  begin
    SqlHata := 'SQL Server kurulum dosyaları açılamadı (kod ' + IntToStr(Kod) + ').';
    Result := False;
    Exit;
  end;

  Hesap := GetEnv('USERDOMAIN') + '\' + GetUserNameString();
  Params := '/Q /ENU /IACCEPTSQLSERVERLICENSETERMS /SUPPRESSPRIVACYSTATEMENTNOTICE /ACTION=Install /FEATURES=SQLEngine ' +
            '/INSTANCENAME=SQLEXPRESS /SECURITYMODE=SQL /SAPWD="' + RastgeleSifre() + '" ' +
            '/SQLSYSADMINACCOUNTS="' + Hesap + '" /TCPENABLED=1 /BROWSERSVCSTARTUPTYPE=Automatic ' +
            '/SQLSVCSTARTUPTYPE=Automatic /SQLCOLLATION=Turkish_CI_AS /UPDATEENABLED=False';
  Kod := Calistir(Klasor + '\SETUP.EXE', Params,
    'SQL Server Express kuruluyor... Bu işlem 5-15 dakika sürebilir, lütfen bekleyin.');
  if Kod = 3010 then
    YenidenBaslat := True
  else if Kod <> 0 then
  begin
    SqlHata := 'SQL Server kurulamadı (hata kodu ' + IntToStr(Kod) + ').' + #13#10 +
               'Ayrıntı: C:\Program Files\Microsoft SQL Server\ içindeki ...\Setup Bootstrap\Log\Summary.txt';
    Result := False;
  end;
end;

procedure SqlAyarla();
var
  Id, Anahtar, Bin, Netsh: String;
begin
  Id := SqlOrnekId();
  if Id = '' then Exit;
  Anahtar := 'SOFTWARE\Microsoft\Microsoft SQL Server\' + Id + '\MSSQLServer';
  WizardForm.StatusLabel.Caption := 'SQL Server ağ ayarları yapılıyor...';
  RegWriteDWordValue(HKLM64, Anahtar, 'LoginMode', 2);
  RegWriteDWordValue(HKLM64, Anahtar + '\SuperSocketNetLib\Tcp', 'Enabled', 1);

  Calistir(ExpandConstant('{sys}\sc.exe'), 'config SQLBrowser start= auto', 'SQL Server Browser ayarlanıyor...');
  Calistir(ExpandConstant('{sys}\net.exe'), 'stop MSSQL$SQLEXPRESS /y', 'SQL Server yeniden başlatılıyor...');
  Calistir(ExpandConstant('{sys}\net.exe'), 'start MSSQL$SQLEXPRESS', 'SQL Server yeniden başlatılıyor...');
  Calistir(ExpandConstant('{sys}\net.exe'), 'start SQLBrowser', 'SQL Server Browser başlatılıyor...');

  Bin := '';
  if not RegQueryStringValue(HKLM64, 'SOFTWARE\Microsoft\Microsoft SQL Server\' + Id + '\Setup', 'SQLBinRoot', Bin) then
    Bin := '';
  if Bin = '' then
    Bin := ExpandConstant('{commonpf64}') + '\Microsoft SQL Server\' + Id + '\MSSQL\Binn';

  Netsh := ExpandConstant('{sys}\netsh.exe');
  Calistir(Netsh, 'advfirewall firewall delete rule name="Cekus SQL Server"', 'Güvenlik duvarı ayarlanıyor...');
  Calistir(Netsh, 'advfirewall firewall delete rule name="Cekus SQL Browser"', 'Güvenlik duvarı ayarlanıyor...');
  Calistir(Netsh, 'advfirewall firewall add rule name="Cekus SQL Server" dir=in action=allow enable=yes program="' + Bin + '\sqlservr.exe"',
    'Güvenlik duvarı ayarlanıyor...');
  Calistir(Netsh, 'advfirewall firewall add rule name="Cekus SQL Browser" dir=in action=allow enable=yes protocol=UDP localport=1434',
    'Güvenlik duvarı ayarlanıyor...');
end;

function SunucuBilgisi(): String;
begin
  Result := 'Sunucu:  ' + GetComputerNameString() + '\SQLEXPRESS' + #13#10 +
            'Veritabanı adı:  Cekus' + #13#10 +
            'SQL kullanıcı adı:  cekus' + #13#10 +
            'SQL şifresi:  kurulumda belirlediğiniz şifre' + #13#10 +
            '("Windows kimlik doğrulaması" kutusu işaretsiz olmalı)';
end;

procedure VeritabaniHazirla();
var
  Dosya: String;
  Kod, i: Integer;
  Satirlar, Sonuc: TArrayOfString;
  Mesaj: String;
begin
  Dosya := ExpandConstant('{tmp}\cekus-kurulum.txt');
  SetArrayLength(Satirlar, 1);
  Satirlar[0] := SifrePage.Values[0];
  SaveStringsToUTF8File(Dosya, Satirlar, False);
  Kod := Calistir(ExpandConstant('{app}\{#MyAppExe}'), '--sunucu-kur "' + Dosya + '"',
    'Cekus veritabanı ve kullanıcısı oluşturuluyor...');
  DeleteFile(Dosya);

  Mesaj := '';
  if LoadStringsFromFile(Dosya + '.sonuc', Sonuc) then
    for i := 0 to GetArrayLength(Sonuc) - 1 do
      Mesaj := Mesaj + Sonuc[i] + ' ';
  DeleteFile(Dosya + '.sonuc');

  if Kod <> 0 then
  begin
    SqlHata := 'Veritabanı hazırlanamadı (kod ' + IntToStr(Kod) + '): ' + Mesaj;
    Exit;
  end;

  SetArrayLength(Satirlar, 7);
  Satirlar[0] := 'ÇEKÜS BİRİM TAKİP PROGRAMI - SUNUCU BİLGİLERİ';
  Satirlar[1] := '';
  Satirlar[2] := 'Kullanıcı bilgisayarlarına programı "Kullanıcı bilgisayarı" seçeneğiyle kurun.';
  Satirlar[3] := 'İlk açılıştaki Veritabanı Bağlantısı ekranına şunları girin:';
  Satirlar[4] := '';
  Satirlar[5] := SunucuBilgisi();
  Satirlar[6] := '';
  SaveStringsToUTF8File(ExpandConstant('{commondesktop}\Cekus Sunucu Bilgileri.txt'), Satirlar, False);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and WizardIsComponentSelected('veritabani') then
  begin
    SqlHata := '';
    if SqlKur() then
    begin
      SqlAyarla();
      VeritabaniHazirla();
    end;
    if SqlHata <> '' then
      MsgBox(SqlHata + #13#10#13#10 +
        'Program kuruldu ancak veritabanı otomatik hazırlanamadı. Kurulum kılavuzundaki elle kurulum adımlarını uygulayabilir ' +
        'veya kurulumu bir kez daha çalıştırabilirsiniz.', mbError, MB_OK);
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and WizardIsComponentSelected('veritabani') and (SqlHata = '') then
    WizardForm.FinishedLabel.Caption :=
      'Kurulum tamamlandı, veritabanı sunucusu hazır.' + #13#10#13#10 +
      'Diğer bilgisayarlarda bağlantı ekranına girilecek bilgiler masaüstüne "Cekus Sunucu Bilgileri.txt" olarak kaydedildi:' + #13#10#13#10 +
      SunucuBilgisi();
  if CurPageID = wpFinished then
    WizardForm.AdjustLabelHeight(WizardForm.FinishedLabel);
end;

function NeedRestart(): Boolean;
begin
  Result := YenidenBaslat;
end;
