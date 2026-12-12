param([Parameter(Mandatory=$true)][string]$Run)
$ErrorActionPreference = 'Stop'
$identity = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if ($identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Usa una sesión sin elevar.' }
$root = Get-Item -LiteralPath (Join-Path $Run 'skins')
foreach ($skin in @('arcade','formal','crypto')) {
    $dir = Join-Path $root.FullName $skin
    $dest = Join-Path $dir ('verificacion-' + [Guid]::NewGuid().ToString('N'))
    $log = $dest + '.log'
    $setup = Join-Path $dir 'Setup.exe'
    $arguments = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="' + $dest + '"'),('/LOG="' + $log + '"'))
    $p = Start-Process -FilePath $setup -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "Tema $skin falló: $($p.ExitCode). Consulta $log" }
    $note = Join-Path $dest 'bienvenida.txt'
    if ((Get-Content -LiteralPath $note -Raw -Encoding UTF8).Trim() -ne 'Bienvenida a Own-Installer.' -or
        -not (Test-Path -LiteralPath (Join-Path $dest '.own-installer.receipt') -PathType Leaf)) {
        throw "El instalador $skin no dejó el contenido y la baliza esperados."
    }
    $stamp = (Get-Item -LiteralPath $note).LastWriteTimeUtc
    $retryLog = $dest + '-repetido.log'
    $retryArgs = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="' + $dest + '"'),('/LOG="' + $retryLog + '"'))
    $retry = Start-Process -FilePath $setup -ArgumentList $retryArgs -WindowStyle Hidden -Wait -PassThru
    if ($retry.ExitCode -ne 0 -or (Get-Item -LiteralPath $note).LastWriteTimeUtc -ne $stamp -or
        -not (Select-String -Quiet -SimpleMatch 'Ya está instalado. No se repitió ningún paso.' -LiteralPath $retryLog -Encoding UTF8)) {
        throw "El instalador $skin repitió la receta o falló en la segunda ejecución."
    }
    Write-Host "OK  Tema ${skin}: instala sin elevar y no repite los pasos."
}
