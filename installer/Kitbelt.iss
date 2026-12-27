; Makes the installer of Kitbelt with Inno Setup 6.6 or later. build.ps1 calls it, with the version and the folders.

#ifndef Version
  #error Run installer\build.ps1 instead.
#endif

[Setup]
AppId={{6B0C1E0B-6E0B-4B53-9A41-6E5C3E7A2D18}
AppName=Kitbelt
AppVersion={#Version}
AppVerName=Kitbelt {#Version}
AppPublisher=Khaled Saeed
AppPublisherURL=https://github.com/KhaledSaeed18/kitbelt
AppSupportURL=https://github.com/KhaledSaeed18/kitbelt/issues
AppUpdatesURL=https://github.com/KhaledSaeed18/kitbelt/releases
AppCopyright=Copyright (c) 2026 Khaled Saeed
VersionInfoVersion={#Numbers}
VersionInfoDescription=Kitbelt Setup
VersionInfoProductTextVersion={#Version}
; Only for the user who installs it, so Windows never asks for an administrator.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Kitbelt
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
; The code below closes Kitbelt. Windows would only close its window, and leave it next to the clock.
CloseApplications=no
SetupIconFile={#SourcePath}..\src\Kitbelt.App\Assets\Kitbelt.ico
UninstallDisplayIcon={app}\Kitbelt.exe
UninstallDisplayName=Kitbelt
; Light or dark, as Windows is.
WizardStyle=modern dynamic windows11
#define Side SourcePath + "images\side-202.png," + SourcePath + "images\side-336.png," + SourcePath + "images\side-534.png"
#define Corner SourcePath + "images\corner-58.png," + SourcePath + "images\corner-97.png," + SourcePath + "images\corner-159.png"
WizardImageFile={#Side}
WizardImageFileDynamicDark={#Side}
WizardSmallImageFile={#Corner}
WizardSmallImageFileDynamicDark={#Corner}
Compression=lzma2
SolidCompression=yes
SourceDir={#Source}
OutputDir={#Output}
OutputBaseFilename=Kitbelt-{#Version}-setup

[Files]
Source: "*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\Kitbelt"; Filename: "{app}\Kitbelt.exe"; Comment: "The small tools a developer needs all day"

[Run]
Filename: "{app}\Kitbelt.exe"; Description: "Open Kitbelt"; Flags: nowait postinstall skipifsilent
Filename: "https://github.com/KhaledSaeed18/kitbelt/releases/tag/v{#Version}"; Description: "See what changed, in the browser"; Flags: shellexec nowait postinstall skipifsilent unchecked; Check: IsUpdate

[Messages]
SetupAppTitle=Kitbelt Setup
SetupWindowTitle=%1 Setup
WizardSelectDir=Install Kitbelt {#Version}
SelectDirDesc=For you alone, without an administrator.
SelectDirLabel3=Kitbelt goes into this folder:
SelectDirBrowseLabel=Click Install to go on, or Browse to choose another folder.
DiskSpaceGBLabel=It needs [gb] GB of disk space.
DiskSpaceMBLabel=It needs [mb] MB of disk space.
WizardReady=Update Kitbelt
ReadyLabel1=Your settings and everything you saved stay as they are.
ReadyLabel2b=
WizardPreparing=Getting ready
PreparingDesc=Kitbelt is being closed.
WizardInstalling=Installing Kitbelt
InstallingLabel=This takes less than a minute.
FinishedHeadingLabel=Kitbelt {#Version} is ready
FinishedLabelNoIcons=Press Ctrl+Alt+K in any app, type a few letters, and you are in the tool.%n%nClosing the window keeps Kitbelt next to the clock. Right-click its icon there to start it with Windows.
FinishedLabel=Press Ctrl+Alt+K in any app, type a few letters, and you are in the tool.%n%nClosing the window keeps Kitbelt next to the clock. Right-click its icon there to start it with Windows.
ClickFinish=
ConfirmUninstall=Remove Kitbelt from this PC?%n%nYour settings and everything you saved, such as notes, stay in the folder %%APPDATA%%\Kitbelt.
UninstalledAll=Kitbelt was removed.%n%nYour settings and everything you saved, such as notes, are still in the folder %%APPDATA%%\Kitbelt. Delete it if you don't need them anymore.

[Code]
const
  Running = 'Kitbelt-is-running';  // the name that Program.cs holds
  Messages = 'Kitbelt.Messages';   // the window of MessageWindow.cs
  QuitMessage = $8003;             // the one of RunningKitbelt.cs
  Installed = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6B0C1E0B-6E0B-4B53-9A41-6E5C3E7A2D18}_is1';
  Start = 'Software\Microsoft\Windows\CurrentVersion\Run';
  Switches = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';

var
  OldVersion: String;

function MayClose(): Boolean;
begin
  Result := TaskDialogMsgBox('Kitbelt is running', 'It has to close first. Text in its tools that you didn''t save will be lost.',
    mbConfirmation, MB_OKCANCEL, ['Close Kitbelt'], 0) = IDOK;
end;

// Asks every Kitbelt of this user to quit, the same way as Quit next to the clock, and waits until it did.
function CloseKitbelt(): Boolean;
var
  Attempt: Integer;
  Window: HWND;
begin
  for Attempt := 0 to 99 do
  begin
    if not CheckForMutexes(Running) then
      Break;
    Window := FindWindowByClassName(Messages);
    if (Window <> 0) and (Attempt mod 10 = 0) then
      PostMessage(Window, QuitMessage, 0, 0);
    Sleep(100);
  end;

  Result := not CheckForMutexes(Running);
end;

function IsUpdate(): Boolean;
begin
  Result := OldVersion <> '';
end;

function InitializeSetup(): Boolean;
begin
  if not RegQueryStringValue(HKEY_CURRENT_USER, Installed, 'DisplayVersion', OldVersion) then
    OldVersion := '';
  Result := True;
end;

// Each way has one page before it starts: a folder to choose the first time, and the two versions later.
function ShouldSkipPage(Page: Integer): Boolean;
begin
  Result := (Page = wpReady) and not IsUpdate();
end;

procedure CurPageChanged(Page: Integer);
begin
  if (Page = wpSelectDir) and not IsUpdate() then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall)
  else if Page = wpReady then
  begin
    WizardForm.ReadyMemo.Hide;
    if OldVersion = '{#Version}' then
    begin
      WizardForm.PageNameLabel.Caption := 'Repair Kitbelt';
      WizardForm.ReadyLabel.Caption := 'Kitbelt {#Version} is installed already. This installs it again.';
      WizardForm.NextButton.Caption := '&Repair';
    end
    else
    begin
      WizardForm.ReadyLabel.Caption := 'Kitbelt ' + OldVersion + ' is installed. This changes it to {#Version}.';
      WizardForm.NextButton.Caption := '&Update';
    end;
  end
  else if (Page = wpFinished) and IsUpdate() then
    WizardForm.FinishedLabel.Caption := 'Your settings and everything you saved are as they were.';
end;

function NextButtonClick(Page: Integer): Boolean;
begin
  Result := True;
  if (Page = wpReady) or ((Page = wpSelectDir) and not IsUpdate()) then
    if CheckForMutexes(Running) and not WizardSilent then
      Result := MayClose();
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not CloseKitbelt() then
    Result := 'Kitbelt is still running. Right-click its icon next to the clock, choose Quit Kitbelt, and try again.';
end;

function InitializeUninstall(): Boolean;
begin
  Result := True;
  if CheckForMutexes(Running) then
  begin
    Result := UninstallSilent or MayClose();
    if Result and not CloseKitbelt() then
    begin
      SuppressibleMsgBox('Kitbelt is still running. Right-click its icon next to the clock, choose Quit Kitbelt, and try again.',
        mbError, MB_OK, IDOK);
      Result := False;
    end;
  end;
end;

// Start with Windows is turned on in the app, so the installer doesn't know about its entry.
// One that starts another copy of Kitbelt stays.
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command: String;
begin
  if (Step = usPostUninstall)
    and RegQueryStringValue(HKEY_CURRENT_USER, Start, 'Kitbelt', Command)
    and (Pos(Lowercase(ExpandConstant('"{app}\Kitbelt.exe"')), Lowercase(Command)) = 1) then
  begin
    RegDeleteValue(HKEY_CURRENT_USER, Start, 'Kitbelt');
    RegDeleteValue(HKEY_CURRENT_USER, Switches, 'Kitbelt');
  end;
end;
