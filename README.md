# Own-Installer

[Español](README.es.md)

Own-Installer is a Windows desktop editor for building a `Setup.exe`. You put the installation steps in a recipe, save it as JSON and build it with Inno Setup. The person installing your app just needs the EXE.

[![Building and installing Atlas Notes on Windows](docs/demo/walkthrough.gif)](docs/demo/own-installer.mp4?raw=true)

The demo follows Atlas Notes from the editor to the welcome note it leaves on disk. [Watch the video (33 seconds)](docs/demo/own-installer.mp4?raw=true).

## Try it

From the repository folder on Windows, run:

```powershell
.\Build.cmd
.\Own-Installer.exe
```

The editor needs .NET Framework 4.8. To build an installer you'll also need Inno Setup (tested with 6.7.4). If the editor can't find it, choose **Compiler…** and point it to `ISCC.exe`. For a portable copy, you can set `OWN_INSTALLER_ISCC` to the full path before opening the editor.

Start with **Examples → Offline PowerShell**. It's a small recipe that writes a single text file. Open **Preview** to read the script, then try a theme in **Appearance** and click **Build EXE…**.

Open the EXE you just built. Choose **Cambiar carpeta…**, pick an empty test folder and click **Instalar**. You'll find `bienvenida.txt` there. Run the same EXE against that folder again and the wizard will tell you it's already installed.

The wizard is in Spanish. The editor opens in English and has a Spanish option in the top-right corner.

## Recipes

The [ripgrep recipe](recetas/GitHub%20-%20ripgrep.json) downloads a specific GitHub release. The [portable Go recipe](recetas/Web%20-%20Go%20port%C3%A1til.json) checks the machine before fetching the archive. Open either one in the editor to see the URL, expected SHA-256 and extraction path.

Each download needs an HTTPS URL and a SHA-256 digest. PowerShell steps travel inside the installer and run when the recipient clicks **Instalar**. You can read and edit the script before building. The recipe also controls whether setup asks for administrator privileges.

After a successful run, setup writes `.own-installer.receipt` in the destination folder. If the receipt is missing and the folder already contains files, setup stops by default. This version doesn't include an uninstaller or undo changes made by scripts.

## Tests

With Inno Setup available, run these from a regular PowerShell 7.4+ session:

```powershell
.\tests\Verify.ps1
.\tests\WizardPresentation.ps1
```

`Verify.ps1` builds and runs test installers under `tests/runs/`. Add `-Https` to exercise a real download and a SHA-256 mismatch. The second script checks the wizard template.
