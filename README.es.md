# Own-Installer

[English](README.md)

Con Own-Installer puedes preparar un `Setup.exe` para Windows. En el editor eliges qué pasos debe seguir la instalación y los guardas en una receta JSON. Inno Setup se encarga de compilarla. A quien vaya a instalar tu aplicación le basta con abrir el EXE.

[![Creación e instalación de Atlas Notes en Windows](docs/demo/walkthrough.gif)](docs/demo/own-installer.mp4?raw=true)

En la demo se ve el recorrido de Atlas Notes, desde la receta hasta la nota de bienvenida que queda en la carpeta de instalación. [Ver el vídeo (33 segundos, con subtítulos en español)](docs/demo/own-installer.mp4?raw=true).

## Probarlo en Windows

Abre PowerShell en la carpeta del repositorio y ejecuta:

```powershell
.\Build.cmd
.\Own-Installer.exe
```

Necesitas .NET Framework 4.8 para el editor e Inno Setup para generar el instalador. La versión de Inno Setup probada es la 6.7.4. Si el editor no encuentra el compilador, abre **Compilador…** y selecciona `ISCC.exe`. Si usas una copia portátil, también puedes indicar la ruta completa en `OWN_INSTALLER_ISCC` antes de abrir el editor.

La primera vez verás el editor en inglés. Arriba a la derecha, pulsa **English** y elige **Español**. El asistente que recibe el usuario está en español.

Para la primera prueba, abre **Ejemplos → PowerShell sin descargas**. La receta escribe un archivo de texto. Puedes leer el script en **Vista previa**, elegir un tema en **Aspecto** y pulsar **Generar EXE…**.

Abre ese EXE, pulsa **Cambiar carpeta…** y elige una carpeta vacía. Al pulsar **Instalar**, aparecerá `bienvenida.txt` con el texto «Bienvenida a Own-Installer.». Si vuelves a abrir el instalador y eliges la misma carpeta, verás **Ya está instalado**.

## Las recetas

La [receta de ripgrep](recetas/GitHub%20-%20ripgrep.json) descarga una versión concreta de GitHub. La [de Go portátil](recetas/Web%20-%20Go%20port%C3%A1til.json) comprueba el equipo antes de descargar el ZIP. Puedes abrirlas en el editor para ver la dirección de descarga, el SHA-256 esperado y dónde se extraen los archivos.

Cada descarga necesita una URL HTTPS y su SHA-256. Los scripts de PowerShell quedan dentro del EXE y se ejecutan cuando el usuario pulsa **Instalar**. Puedes revisarlos y modificarlos antes de compilar. En la receta también decides si hacen falta permisos de administrador.

Al terminar, el instalador guarda `.own-installer.receipt` en la carpeta de destino. Si encuentra archivos pero falta esa marca, se detiene por defecto. Esta versión no incluye desinstalador ni deshace los cambios que haya hecho un script.

## Pruebas

Con Inno Setup disponible, ejecuta estas dos pruebas desde PowerShell 7.4 o posterior, sin permisos de administrador:

```powershell
.\tests\Verify.ps1
.\tests\WizardPresentation.ps1
```

`Verify.ps1` genera instaladores de prueba y los ejecuta dentro de `tests/runs/`. Añade `-Https` para probar una descarga real y el rechazo de un SHA-256 incorrecto. El segundo script comprueba la plantilla del asistente.
