param([switch]$Https)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$identity = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if ($identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Ejecuta la prueba sin elevar.' }
$run = New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot ('runs\' + [Guid]::NewGuid().ToString('N')))
& (Join-Path $project 'Build.cmd')
if ($LASTEXITCODE) { throw 'Error de compilación del editor.' }
& (Join-Path $project 'Build.cmd') test
if ($LASTEXITCODE) { throw 'Error de compilación de pruebas.' }
$extra = @()
if ($Https) { $extra += '--https' }
& (Join-Path $project 'build\Smoke.exe') $project $run.FullName @extra
if ($LASTEXITCODE) { throw 'Error de validación o empaquetado.' }
& (Join-Path $PSScriptRoot 'PowerShellPolicy.ps1')
& (Join-Path $PSScriptRoot 'VerifySkins.ps1') -Run $run.FullName
& (Join-Path $PSScriptRoot 'InstallDemo.ps1') -Run $run.FullName

$installed = Join-Path $run.FullName 'instalado'
$proof = Join-Path $installed 'mensaje.txt'
$stamp = (Get-Item -LiteralPath $proof).LastWriteTimeUtc
$receipt = Join-Path $installed '.own-installer.receipt'
$retryLog = Join-Path $run.FullName 'repetido.log'
$retryArgs = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="' + $installed + '"'),('/LOG="' + $retryLog + '"'))
$retry = Start-Process -FilePath (Join-Path $run.FullName 'Setup.exe') -ArgumentList $retryArgs -WindowStyle Hidden -Wait -PassThru
$retryText = Get-Content -LiteralPath $retryLog -Raw -Encoding UTF8
if ($retry.ExitCode -ne 0 -or -not $retryText.Contains('Ya está instalado. No se repitió ningún paso.') -or $retryText.Contains('Inicio: ')) {
    throw "La segunda ejecución no se omitió correctamente (salida $($retry.ExitCode))."
}
if (-not (Test-Path -LiteralPath $receipt -PathType Leaf) -or (Get-Item -LiteralPath $proof).LastWriteTimeUtc -ne $stamp) {
    throw 'Falta la baliza de éxito o se modificó el archivo durante la segunda ejecución.'
}
Write-Host 'OK  Ejecutar dos veces el mismo EXE no repite ningún paso.'

$savedReceipt = Join-Path $run.FullName 'baliza-en-reserva.txt'
Move-Item -LiteralPath $receipt -Destination $savedReceipt -ErrorAction Stop
try {
    $missingLog = Join-Path $run.FullName 'sin-baliza.log'
    $missingArgs = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="' + $installed + '"'),('/LOG="' + $missingLog + '"'))
    $missing = Start-Process -FilePath (Join-Path $run.FullName 'Setup.exe') -ArgumentList $missingArgs -WindowStyle Hidden -Wait -PassThru
    $missingText = Get-Content -LiteralPath $missingLog -Raw -Encoding UTF8
    if ($missing.ExitCode -ne 7 -or -not $missingText.Contains('no hay una confirmación para esta receta y versión') -or
        (Test-Path -LiteralPath $receipt) -or (Get-Item -LiteralPath $proof).LastWriteTimeUtc -ne $stamp) {
        throw 'Quitar solo la baliza no debe repetir cambios, recrear la baliza ni sobrescribir archivos.'
    }
    Write-Host 'OK  Sin baliza y con archivos: se detiene sin cambiar la instalación.'
} finally {
    if (-not (Test-Path -LiteralPath $receipt)) { Move-Item -LiteralPath $savedReceipt -Destination $receipt }
}



function Invoke-TestSetup([string]$Name, [bool]$ExpectSuccess, [string]$ExpectedLog) {
    $dest = Join-Path $run.FullName $Name
    $log = Join-Path $run.FullName ($Name + '.log')
    $argsSetup = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="' + $dest + '"'),('/LOG="' + $log + '"'))
    $p = Start-Process -FilePath (Join-Path $run.FullName ($Name + '.exe')) -ArgumentList $argsSetup -WindowStyle Hidden -Wait -PassThru
    $logged = Get-Content -LiteralPath $log -Raw -Encoding UTF8
    if (($p.ExitCode -eq 0) -ne $ExpectSuccess -or -not $logged.Contains($ExpectedLog)) {
        throw "$Name devolvió $($p.ExitCode). Se esperaba «$ExpectedLog». Consulta $log"
    }
    Write-Host "OK  $Name devolvió $($p.ExitCode). Registro verificado."
}
Invoke-TestSetup 'Fallo' $false 'PowerShell terminó con código 23'
if (Test-Path -LiteralPath (Join-Path $run.FullName 'Fallo\posterior.txt')) { throw 'Se ejecutó un paso posterior al fallo.' }
if (Test-Path -LiteralPath (Join-Path $run.FullName 'Fallo\.own-installer.receipt')) { throw 'Una instalación fallida no debe marcarse como completa.' }

if ($Https) {
    Invoke-TestSetup 'Https' $true 'SHA-256 verificado'
    $expected = '714D11BFCBC001F98CD8A92291A19E3F670C2236AD02771092E0EEA826ACD13A'
    if ((Get-FileHash -LiteralPath (Join-Path $run.FullName 'Https\copia.txt')).Hash -ne $expected) { throw 'El texto copiado cambió.' }
    Invoke-TestSetup 'Hash' $false 'SHA-256 incorrecto'
    if ((Get-ChildItem -LiteralPath (Join-Path $run.FullName 'Hash') -Force | Measure-Object).Count -ne 0) { throw 'Quedaron archivos tras el fallo de hash.' }
}
$repairTarget = Join-Path $run.FullName 'reinstalacion-silenciosa'
New-Item -ItemType Directory -Path $repairTarget | Out-Null
$testigo = Join-Path $repairTarget 'mantener.txt'
Set-Content -LiteralPath $testigo -Value 'Datos que no se deben tocar'
$repairLog = Join-Path $run.FullName 'reinstalacion-silenciosa.log'
$repairArgs = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="' + $repairTarget + '"'),('/LOG="' + $repairLog + '"'))
$repair = Start-Process -FilePath (Join-Path $run.FullName 'Reinstalar.exe') -ArgumentList $repairArgs -WindowStyle Hidden -Wait -PassThru
if ($repair.ExitCode -ne 7 -or -not (Select-String -Quiet -SimpleMatch 'La reinstalación requiere confirmación' -LiteralPath $repairLog -Encoding UTF8) -or
    (Test-Path -LiteralPath (Join-Path $repairTarget 'reinstalado.txt')) -or
    (Test-Path -LiteralPath (Join-Path $repairTarget '.own-installer.receipt')) -or
    (Get-Content -LiteralPath $testigo) -ne 'Datos que no se deben tocar') {
    throw 'La reinstalación silenciosa no debe volver a ejecutar pasos ni modificar el destino.'
}
Write-Host 'OK  Un EXE con reinstalación habilitada se detiene si no puede pedir confirmación.'
$blockedTarget = Join-Path $run.FullName 'politica-restrictiva'
$blockedLog = Join-Path $run.FullName 'politica-restrictiva.log'
$blockedArguments = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="' + $blockedTarget + '"'),('/LOG="' + $blockedLog + '"'))
$blocked = Start-Process -FilePath (Join-Path $run.FullName 'Setup.exe') -ArgumentList $blockedArguments -Environment @{PSExecutionPolicyPreference='Restricted'} -WindowStyle Hidden -Wait -PassThru
if ($blocked.ExitCode -ne 7 -or
    -not (Select-String -Quiet -SimpleMatch 'La política de Windows de este equipo no permite ejecutar el script' -LiteralPath $blockedLog -Encoding UTF8) -or
    (Test-Path -LiteralPath (Join-Path $blockedTarget 'mensaje.txt')) -or
    (Test-Path -LiteralPath (Join-Path $blockedTarget '.own-installer.receipt'))) {
    throw 'La política Restricted explícita debe impedir ejecutar la receta y dejar un aviso claro.'
}
Write-Host 'OK  El Setup.exe respeta una política Restricted explícita.'
Write-Host "Pruebas completadas en $($run.FullName)"

