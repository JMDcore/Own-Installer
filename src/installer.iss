[Setup]
AppName=@@APP@@
AppVersion=@@VERSION@@
AppPublisher=@@PUBLISHER@@
VersionInfoVersion=@@VERSION@@
VersionInfoCompany=@@PUBLISHER@@
VersionInfoDescription=@@TITLE@@
DefaultDirName={autopf}\@@FOLDER@@
PrivilegesRequired=@@PRIVILEGE@@
MinVersion=10.0
SetupMutex=OwnInstaller.@@MUTEX@@
DisableDirPage=yes
UsePreviousAppDir=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableReadyPage=yes
DisableFinishedPage=no
DirExistsWarning=no
Uninstallable=no
CreateAppDir=yes
SetupLogging=yes
WizardStyle=@@WIZARDSTYLE@@
OutputDir=out
OutputBaseFilename=package
Compression=lzma2
SolidCompression=yes
@@BRANDING@@

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Messages]
SetupWindowTitle=@@TITLE@@

[Files]
Source: "runner.exe"; Flags: dontcopy
Source: "recipe.json"; Flags: dontcopy
Source: "steps.txt"; Flags: dontcopy
Source: "progress.txt"; Flags: dontcopy
@@DETAILFILES@@
@@SCRIPTS@@

[Code]
var
  Labels, StatusTexts: TStringList;
  Progress: TOutputMarqueeProgressWizardPage;
  Attempted, AlreadyInstalled: Boolean;
  Failure: String;

function InitializeSetup: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release);
  if Result then Result := Release >= 528040;
  if not Result then
    SuppressibleMsgBox('Se requiere .NET Framework 4.8 para ejecutar este instalador.', mbCriticalError, MB_OK, IDOK);
end;

procedure ShowDetails(Sender: TObject);
var
  Dialog: TSetupForm;
  Memo: TNewMemo;
  CloseButton: TNewButton;
begin
  Dialog := CreateCustomForm(ScaleX(500), ScaleY(290), False, False);
  try
    Dialog.Caption := 'Detalles de instalación';
    Memo := TNewMemo.Create(Dialog);
    Memo.Parent := Dialog;
    Memo.SetBounds(ScaleX(14), ScaleY(14), Dialog.ClientWidth - ScaleX(28), Dialog.ClientHeight - ScaleY(62));
    Memo.ReadOnly := True;
    Memo.ScrollBars := ssVertical;
    Memo.Lines.LoadFromFile(ExpandConstant('{tmp}\details.txt'));
    CloseButton := TNewButton.Create(Dialog);
    CloseButton.Parent := Dialog;
    CloseButton.Caption := 'Cerrar';
    CloseButton.ModalResult := mrOk;
    CloseButton.Default := True;
    CloseButton.Cancel := True;
    CloseButton.SetBounds(Dialog.ClientWidth - ScaleX(96), Dialog.ClientHeight - ScaleY(36), ScaleX(82), ScaleY(24));
    Dialog.ShowModal;
  finally
    Dialog.Free;
  end;
end;

procedure ChangeDirectory(Sender: TObject);
var
  Dir: String;
begin
  Dir := WizardDirValue;
  if BrowseForFolder('Elige la carpeta de instalación', Dir, False) then
    WizardForm.DirEdit.Text := Dir;
end;

procedure InitializeWizard;
var
  DetailsButton, DirectoryButton: TNewButton;
  Top: Integer;
begin
  Labels := TStringList.Create;
  StatusTexts := TStringList.Create;
  ExtractTemporaryFile('steps.txt');
  ExtractTemporaryFile('progress.txt');
  Labels.LoadFromFile(ExpandConstant('{tmp}\steps.txt'));
  StatusTexts.LoadFromFile(ExpandConstant('{tmp}\progress.txt'));
  Progress := CreateOutputMarqueeProgressPage('Instalando', 'La instalación está en curso.');

  WizardForm.WelcomeLabel1.Caption := '@@PASCALAPP@@';
  @@HEADINGSTYLE@@
  WizardForm.AdjustLabelHeight(WizardForm.WelcomeLabel1);
  WizardForm.WelcomeLabel2.Top := WizardForm.WelcomeLabel1.Top + WizardForm.WelcomeLabel1.Height + ScaleY(18);
  if @@ADMIN@@ then
    WizardForm.WelcomeLabel2.Caption := 'Esta instalación necesita permisos de administrador.'
  else
    WizardForm.WelcomeLabel2.Caption := 'Pulsa Instalar para comenzar.';
  if @@HASPOWERSHELL@@ then
    WizardForm.WelcomeLabel2.Caption := WizardForm.WelcomeLabel2.Caption + #13#10 + 'Al instalar se ejecutará un script de PowerShell incluido.';
  WizardForm.AdjustLabelHeight(WizardForm.WelcomeLabel2);
  Top := WizardForm.WelcomeLabel2.Top + WizardForm.WelcomeLabel2.Height + ScaleY(16);
  if @@HASDETAILS@@ then begin
    ExtractTemporaryFile('details.txt');
    DetailsButton := TNewButton.Create(WizardForm);
    DetailsButton.Parent := WizardForm.WelcomePage;
    DetailsButton.Caption := 'Ver detalles';
    DetailsButton.OnClick := @ShowDetails;
    DetailsButton.SetBounds(WizardForm.WelcomeLabel2.Left, Top, ScaleX(112), ScaleY(24));
    Top := Top + ScaleY(30);
  end;
  if not @@ADMIN@@ then begin
    DirectoryButton := TNewButton.Create(WizardForm);
    DirectoryButton.Parent := WizardForm.WelcomePage;
    DirectoryButton.Caption := 'Cambiar carpeta…';
    DirectoryButton.OnClick := @ChangeDirectory;
    DirectoryButton.SetBounds(WizardForm.WelcomeLabel2.Left, Top, ScaleX(112), ScaleY(24));
  end;

end;

function RunJob(const Job, Dir: String; var Detail: String): Integer;
var
  ResultPath, Args: String;
  Lines: TStringList;
  Code: Integer;
begin
  ResultPath := ExpandConstant('{tmp}\resultado.txt');
  DeleteFile(ResultPath);
  Args := Job + ' "' + Dir + '"';
  if not Exec(ExpandConstant('{tmp}\runner.exe'), Args, ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, Code) then
    RaiseException(SysErrorMessage(Code));
  Detail := '';
  if FileExists(ResultPath) then begin
    Lines := TStringList.Create;
    try
      Lines.LoadFromFile(ResultPath);
      Detail := Trim(Lines.Text);
      if Detail <> '' then Log(Detail);
    finally
      Lines.Free;
    end;
  end;
  if (Code <> 0) and (Detail = '') then
    Detail := 'El motor terminó con código ' + IntToStr(Code) + '. Comprueba .NET Framework 4.8.';
  Result := Code;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  I, Code: Integer;
  Detail, Dir, Job: String;
  RepairConfirmed: Boolean;
begin
  if Attempted then begin Result := Failure; Exit; end;
  Attempted := True;
  Failure := 'La instalación se interrumpió. Cierra el asistente y revisa el registro.';
  Progress.SetText('Comprobando la instalación…', '');
  Progress.Show;
  Progress.Animate;
  try
    try
      Dir := RemoveBackslashUnlessRoot(WizardDirValue);
      Log('Destino seleccionado: ' + Dir);
      if @@ADMIN@@ and (CompareText(Dir, ExpandConstant('{autopf}\@@PASCALFOLDER@@')) <> 0) then
        RaiseException('La instalación de administrador requiere la carpeta de programa indicada.');
      ExtractTemporaryFile('runner.exe');
      ExtractTemporaryFile('recipe.json');
      Code := RunJob('check', Dir, Detail);
      if Code = 10 then begin
        AlreadyInstalled := True;
        Log('Ya está instalado. No se repitió ningún paso.');
      end else begin
        if Code = 11 then begin
          if WizardSilent then RaiseException('La reinstalación requiere confirmación. Abre el asistente en modo normal.');
          if MsgBox('Esta carpeta contiene archivos, pero falta la confirmación de la instalación anterior.' + #13#10#13#10 +
            '¿Quieres volver a ejecutar los pasos? El instalador no vaciará la carpeta.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) <> IDYES then
            RaiseException('Reinstalación cancelada. No se modificó ningún archivo.');
          RepairConfirmed := True;
        end else if Code <> 0 then RaiseException(Copy(Detail, 1, 2000));
        @@EXTRACT@@
        for I := 0 to Labels.Count - 1 do begin
          Progress.SetText(StatusTexts[I], '');
          Log('Inicio: ' + Labels[I]);
          Job := IntToStr(I);
          if (I = 0) and RepairConfirmed then Job := 'repair-first';
          if RunJob(Job, Dir, Detail) <> 0 then
            RaiseException(Labels[I] + #13#10 + Copy(Detail, 1, 2000));
          Log('Completado · ' + Labels[I]);
        end;
        Progress.SetText('Guardando la confirmación…', '');
        if RunJob('record', Dir, Detail) <> 0 then RaiseException(Copy(Detail, 1, 2000));
      end;
      Failure := '';
    except
      Failure := 'No se pudo completar la instalación.' + #13#10 + GetExceptionMessage;
      Log(Failure);
      Failure := Failure + #13#10#13#10 + 'Registro: ' + ExpandConstant('{log}');
    end;
  finally
    Progress.Hide;
  end;
  Result := Failure;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpWelcome then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall)
  else if CurPageID = wpFinished then begin
    if AlreadyInstalled then begin
      WizardForm.FinishedHeadingLabel.Caption := 'Ya está instalado';
      WizardForm.FinishedLabel.Caption := 'Esta versión ya estaba instalada. No se repitió ningún paso.';
    end else begin
      WizardForm.FinishedHeadingLabel.Caption := 'Instalación completada';
      WizardForm.FinishedLabel.Caption := '@@PASCALAPP@@ se ha instalado correctamente.';
    end;
    WizardForm.AdjustLabelHeight(WizardForm.FinishedLabel);
    WizardForm.NextButton.Caption := 'Cerrar';
  end;
end;
