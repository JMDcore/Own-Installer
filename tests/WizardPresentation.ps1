$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$template = Get-Content -LiteralPath (Join-Path $root 'src\installer.iss') -Raw -Encoding UTF8
$requirements = [ordered]@{
    'La pantalla de resumen no forma parte del recorrido principal' = '(?m)^DisableReadyPage=yes\r?$'
    'La bienvenida lleva al botón Instalar' = "(?s)CurPageID = wpWelcome.{0,400}NextButton.Caption := SetupMessage\(msgButtonInstall\)"
    'El progreso utiliza una animación sin porcentaje' = '(?s)CreateOutputMarqueeProgressPage.+?Progress\.Animate'
    'La carpeta alternativa solo se ofrece sin elevar' = '(?s)if not @@ADMIN@@ then.{0,900}Cambiar carpeta'
    'La repetición tiene una pantalla final propia' = '(?s)AlreadyInstalled.+?Ya está instalado'
    'Los permisos siguen procediendo de la receta' = '(?m)^PrivilegesRequired=@@PRIVILEGE@@'
}
foreach ($entry in $requirements.GetEnumerator()) {
    if ($template -notmatch $entry.Value) { throw $entry.Key }
    Write-Output "OK  $($entry.Key)"
}
if ($template.Contains('Progress.SetProgress')) { throw 'No usar porcentaje fijo en la barra animada.' }

if ($template.Contains('Ver registro') -or $template.Contains('LogButton')) { throw 'El botón de registro sigue visible.' }
