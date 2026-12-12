param([Parameter(Mandatory)][string]$Run)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath (Join-Path $PSScriptRoot 'runs')).FullName
$dir = (Get-Item -LiteralPath $Run).FullName
if (-not $dir.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Usa una carpeta dentro de tests\runs.' }
$identity = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if ($identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'La prueba requiere un usuario sin elevar.' }
$target = Join-Path $dir 'instalado'
$log = Join-Path $dir 'instalacion.log'
if (Test-Path -LiteralPath $target) { throw 'Esta ejecución de prueba ya tiene un destino.' }
$process = Start-Process -FilePath (Join-Path $dir 'Setup.exe') -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="' + $target + '"'),('/LOG="' + $log + '"')) -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode) { Get-Content -LiteralPath $log -Tail 30; throw "Setup devolvió $($process.ExitCode)." }
$first = (Get-FileHash -LiteralPath (Join-Path $target 'mensaje.txt')).Hash
$copy = (Get-FileHash -LiteralPath (Join-Path $target 'lectura\bienvenida.txt')).Hash
if ($first -ne $copy) { throw 'La copia difiere del mensaje.' }
$link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $target 'Bienvenida.lnk'))
if ($link.TargetPath -ne (Join-Path $target 'lectura\bienvenida.txt')) { throw 'El acceso directo apunta a otra ruta.' }
if (-not (Select-String -Quiet -SimpleMatch 'Administrative install mode: No' -LiteralPath $log)) { throw 'Revisa el modo de instalación.' }
Get-Content -LiteralPath (Join-Path $target 'mensaje.txt')
Write-Host "OK  Setup.exe devolvió 0; mensaje, copia y acceso directo verificados en $target"

