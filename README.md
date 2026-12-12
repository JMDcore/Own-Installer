# Own-Installer

[Español](README.es.md)

Build a Windows installer from a JSON recipe. Choose a welcome screen, define the installation steps, and export a standalone setup executable with Inno Setup. The recipient opens the EXE, sees installation progress, and gets a UAC prompt if the recipe requires administrator privileges.

[![Own-Installer walkthrough showing recipe editing, theme selection and a completed Windows installation](docs/demo/walkthrough.gif)](docs/demo/own-installer.mp4?raw=true)

[Download the full-resolution demo · MP4 · 33 seconds](docs/demo/own-installer.mp4?raw=true)

## Build the editor

On Windows with .NET Framework 4.8, run the following from the repository root in PowerShell.

```powershell
.\Build.cmd
.\Own-Installer.exe
```

To export installers, the creator also needs **Inno Setup**. This project has been tested with **6.7.4**. If the editor does not find the compiler, use **Compiler…** to select `ISCC.exe`. For a portable installation, you can set the environment variable `OWN_INSTALLER_ISCC` to the full executable path before starting the editor or running tests.

## Try a local installation

1. Open **Examples → Offline PowerShell**. This recipe writes a welcome note to the chosen folder and runs as the current user.
2. Open **Appearance**, pick a theme, and check the welcome screen. Use **Preview** to review the installation steps and the bundled script.
3. Choose **Build EXE…** and save the installer. Open it, select **Cambiar carpeta…**, choose an empty test folder, and click **Instalar**.
4. Open `bienvenida.txt` in that folder. Run the same setup again to see the **Ya está instalado** message.

The editor starts in English. Use the language selector in the upper-right corner to switch to Spanish. The generated installer uses Spanish.

## Write a recipe

- **Identity** sets the window title, application name, version, publisher, EXE filename, target folder and privileges.
- **Installation steps** supports system checks, HTTPS downloads with a required SHA-256 digest, ZIP extraction, file copying, shortcuts and bundled PowerShell scripts. GitHub downloads must reference a fixed release tag. The [example recipes](recetas/) cover a GitHub release, a vendor download with prerequisites, and an offline script.
- **Appearance** offers four themes, an optional EXE icon and a custom welcome image. **Text** adds a description the recipient can open before installing.
- **File → Save** stores the recipe for later editing. Review bundled scripts before distributing a recipe. They execute during installation with the permissions selected by its author.

A matching installation receipt prevents repeated execution. If a folder already contains files and its receipt is missing, setup stops by default. Recipes can explicitly allow a confirmed reinstall for repeatable scripts. This version has no uninstaller or script rollback.

## Run the tests

Use **PowerShell 7.4 or newer**, running as a normal user, with the Inno Setup compiler available.

```powershell
.\tests\Verify.ps1
.\tests\WizardPresentation.ps1
```

The first command builds the editor and installs harmless test recipes under `tests/runs/`. It checks theme packaging, repeat installations and failure handling. The second checks the wizard template. Add `-Https` to the first command to include the network download and digest mismatch tests.
