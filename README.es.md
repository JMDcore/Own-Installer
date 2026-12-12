# Own-Installer

[English](README.md)

Editor para Windows que convierte una receta en un instalador con nombre, icono, tema y pasos propios. El destinatario solo necesita el EXE: pulsa **Instalar** y acepta el aviso de Windows si la receta requiere administrador.

[![Demo de Own-Installer desde la edición de la receta y la selección del tema hasta la instalación en Windows](docs/demo/walkthrough.gif)](docs/demo/own-installer.mp4?raw=true)

[Descargar la demo a resolución completa · MP4 · 33 segundos · subtítulos en español](docs/demo/own-installer.mp4?raw=true)

## Cómo probarlo

Si acabas de clonar el repositorio, ejecuta `Build.cmd` en Windows para crear `Own-Installer.exe` en la raíz.

El editor se abre en inglés la primera vez. Para seguir esta guía en español, abre **English** en la esquina superior derecha y elige **Español**. La selección se recuerda al volver a abrir el editor. Los instaladores generados siguen en español.

1. Abre **Own-Installer.exe**. En **Ejemplos**, carga **PowerShell sin descargas**. Solo crea una nota de prueba y no requiere administrador.
2. En **Aspecto → Tema del instalador**, elige **Clásico**, **Arcade futurista**, **Formal** o **Crypto**. El tema se guarda con la receta. Si añades una imagen propia, sustituye a la ilustración del tema, pero conserva sus colores y tipografía.
3. Abre **Vista previa** o pulsa **Generar EXE**. Los EXE que ya tenías no cambian: vuelve a generarlos si quieres otro tema.
4. Abre el EXE generado. Pulsa **Cambiar carpeta…** y elige una carpeta vacía de pruebas. Instala y comprueba que aparece **bienvenida.txt**. Si ejecutas otra vez el mismo EXE en esa carpeta, debe indicar **Ya está instalado**.

![Galería de los cuatro temas con Arcade seleccionado y su vista de bienvenida](docs/appearance.png)

## Para tus propias recetas

- **Identidad** controla el nombre de la app, la carpeta y los permisos. Si dejas vacía la carpeta, usa el nombre de la aplicación. Pide administrador solo si algún paso lo necesita. En los instaladores con administrador, la carpeta no se elige desde el asistente.
- Usa **Textos → Texto de Ver detalles** si quieres explicar qué va a instalarse. Si lo dejas vacío, no aparece ese botón.
- Para una descarga, usa una versión fija y una URL HTTPS con SHA-256. Para PowerShell avanzado, revisa y empaqueta el script. Importar o compilar no lo ejecuta. Al pulsar **Instalar**, no se abre una terminal. Si Windows tiene la restricción predeterminada y ninguna política explícita, se usa RemoteSigned solo para ese proceso. Las directivas y las políticas explícitas se respetan.
- La baliza `.own-installer.receipt` se guarda en el destino tras terminar todos los pasos. Si existe y coincide, no repite. Si falta y ya hay archivos, el instalador no los toca por defecto. La reinstalación opcional requiere confirmación y un script preparado para repetirse.
- Si algo falla, el asistente indica dónde quedó el registro. Esta versión no desinstala ni revierte cambios de scripts.

## Compilación y pruebas

El editor requiere Windows y .NET Framework 4.8. Para generar instaladores necesitas Inno Setup 6.7.4; solo el creador lo necesita. Si no se detecta automáticamente, selecciona su `ISCC.exe` en el editor. Si usas un compilador portátil, puedes definir la variable de entorno `OWN_INSTALLER_ISCC` con la ruta completa a `ISCC.exe` antes de abrir el editor o iniciar las pruebas. `Build.cmd` recompila el editor.

Ejecuta `tests\Verify.ps1` desde PowerShell 7.4 o posterior **sin elevar** para compilar y probar. Usa `-Https` si quieres incluir la descarga de prueba de texto y el rechazo de un SHA-256 incorrecto. `tests\WizardPresentation.ps1` comprueba el recorrido del asistente. Los resultados se guardan en `tests\runs`.

Para una demo de portfolio, graba la misma receta con **Arcade futurista** y **Formal**. Salta del selector a los dos instaladores y termina mostrando el archivo creado y el aviso al repetir. No necesitas usar una cuenta ni descargar herramientas de terceros para grabarla.
