#define Version GetStringFileInfo(Payload + "\AmeeTFT.exe", "ProductVersion")

[Setup]
AppId=AmeeTFT
AppName=AmeeTFT
AppVersion={#Version}
AppVerName=AmeeTFT {#Version}
AppPublisher=AmeeTFT
VersionInfoVersion={#Version}
VersionInfoDescription=Cài đặt AmeeTFT
DefaultDirName={localappdata}\Programs\AmeeTFT
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DisableReadyPage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
AppMutex=Local\NhipCoTFT
SetupMutex=Local\AmeeTFTSetup
RestartApplications=no
UninstallDisplayIcon={app}\AmeeTFT.exe
UninstallDisplayName=AmeeTFT
SetupIconFile={#Payload}\www\brand\amee.ico
WizardStyle=modern
WizardSmallImageFile={#HeaderLogo}
WizardImageFile={#HeaderLogo}
WizardImageStretch=no
WizardImageBackColor=white
OutputBaseFilename=AmeeTFT-Setup-{#Version}-win-x64
Compression=lzma2/fast
SolidCompression=yes
SetupLogging=yes

[Tasks]
Name: "desktop"; Description: "Tạo lối tắt trên màn hình nền"
Name: "startmenu"; Description: "Tạo lối tắt trong menu Start"

[Files]
Source: "{#Bootstrapper}"; Flags: dontcopy
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userdesktop}\AmeeTFT"; Filename: "{app}\AmeeTFT.exe"; WorkingDir: "{app}"; Tasks: desktop
Name: "{userprograms}\AmeeTFT"; Filename: "{app}\AmeeTFT.exe"; WorkingDir: "{app}"; Tasks: startmenu

[Run]
Filename: "{app}\AmeeTFT.exe"; WorkingDir: "{app}"; Description: "Mở AmeeTFT"; Flags: postinstall nowait skipifsilent

[LangOptions]
LanguageName=Tiếng Việt
LanguageID=$042A
DialogFontName=Segoe UI
DialogFontSize=9

[Messages]
SetupAppTitle=Cài đặt
SetupWindowTitle=Cài đặt %1
ConfirmTitle=Xác nhận
ErrorTitle=Lỗi
ButtonBack=< &Quay lại
ButtonNext=&Tiếp tục >
ButtonInstall=&Cài đặt
ButtonFinish=&Hoàn tất
ButtonCancel=Hủy
ButtonOK=Đồng ý
ButtonYes=Có
ButtonNo=Không
ExitSetupTitle=Thoát cài đặt
ExitSetupMessage=Quá trình cài đặt chưa hoàn tất. Bạn muốn thoát không?
SetupAlreadyRunning=Trình cài đặt đang chạy.
SetupAppRunningError=Hãy đóng %1 rồi nhấn Đồng ý để tiếp tục cài đặt.
WizardSelectTasks=Lối tắt AmeeTFT
SelectTasksDesc=Bạn muốn mở [name] từ đâu?
SelectTasksLabel2=Chọn nơi tạo lối tắt rồi nhấn Tiếp tục. Các bài đã lưu và thiết lập cá nhân được giữ nguyên.
WizardReady=Sẵn sàng cài đặt
ReadyLabel1=[name/ver] sẽ được cài cho tài khoản Windows hiện tại.
ReadyLabel2a=Bộ cài đã kèm .NET. Nếu máy thiếu WebView2, bạn cần kết nối Internet để tải thành phần này từ Microsoft.
ReadyLabel2b=Nhấn Cài đặt để tiếp tục.
ReadyMemoDir=Thư mục cài đặt
ReadyMemoTasks=Lối tắt
WizardPreparing=Chuẩn bị cài đặt
PreparingDesc=Đang kiểm tra các thành phần cần thiết cho [name].
WizardInstalling=Đang cài đặt
InstallingLabel=Vui lòng chờ trong khi [name] được cài đặt.
StatusCreateDirs=Đang tạo thư mục…
StatusExtractFiles=Đang giải nén…
StatusCreateIcons=Đang tạo lối tắt…
StatusCreateRegistryEntries=Đang đăng ký ứng dụng…
StatusSavingUninstall=Đang lưu thông tin gỡ cài đặt…
StatusRunProgram=Đang hoàn tất…
StatusRollback=Đang khôi phục…
FinishedHeadingLabel=Đã cài đặt [name]
FinishedLabel=[name] đã sẵn sàng. Bạn có thể mở ứng dụng từ lối tắt đã chọn.
FinishedLabelNoIcons=[name] đã sẵn sàng.
ClickFinish=Nhấn Hoàn tất để đóng trình cài đặt.
UninstallAppTitle=Gỡ cài đặt
UninstallAppFullTitle=Gỡ cài đặt %1
UninstallProgram=Gỡ cài đặt %1
UninstallAppRunningError=Hãy đóng %1 rồi nhấn Đồng ý để tiếp tục gỡ cài đặt.
ConfirmUninstall=Gỡ %1 và các lối tắt?%n%nĐội hình đã lưu, nhật ký và thiết lập cá nhân sẽ được giữ lại.
WizardUninstalling=Đang gỡ cài đặt
UninstallStatusLabel=Vui lòng chờ trong khi hệ thống gỡ %1.
StatusUninstalling=Đang gỡ %1…
UninstalledAll=Đã gỡ %1. Dữ liệu cá nhân vẫn được giữ lại.
UninstalledMost=Đã gỡ %1 nhưng một số tệp vẫn đang được sử dụng.

[Code]
function OpenProcess(Access: LongWord; Inherit: Boolean; PID: LongWord): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Timeout: LongWord): LongWord;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function InitializeSetup(): Boolean;
var
  PID: Integer;
  Parent: THandle;
begin
  Result := True;
  PID := StrToIntDef(ExpandConstant('{param:WAITPID|0}'), 0);
  if PID <= 0 then Exit;
  Parent := OpenProcess($00100000, False, PID);
  if Parent = 0 then Exit;
  Result := WaitForSingleObject(Parent, 30000) = 0;
  CloseHandle(Parent);
end;

function HasRuntime(Root: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(Root,
    'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
    'pv', Version) and (Version <> '') and (Version <> '0.0.0.0');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ExitCode: Integer;
begin
  Result := '';
  if HasRuntime(HKLM32) or HasRuntime(HKCU) then Exit;
  WizardForm.PreparingLabel.Caption := 'Đang tải và cài đặt Microsoft Edge WebView2…';
  ExtractTemporaryFile('MicrosoftEdgeWebview2Setup.exe');
  if not Exec(ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe'), '/silent /install',
    '', SW_HIDE, ewWaitUntilTerminated, ExitCode) or
    not (HasRuntime(HKLM32) or HasRuntime(HKCU)) then
    Result := 'Chưa cài được Microsoft Edge WebView2. Kiểm tra kết nối Internet rồi thử lại.';
end;
