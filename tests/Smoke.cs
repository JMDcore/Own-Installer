using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Text;
using System.Security.Cryptography;
using OwnInstaller;

class Smoke
{
    static void Reject(Action action, string message)
    {
        try { action(); } catch (InvalidDataException) { Check(true, message); return; }
        throw new Exception("Se aceptó una entrada inválida: " + message);
    }

    static void CheckFiles(string test)
    {
        var data = Encoding.UTF8.GetBytes("Solo texto de prueba");
        string target = Path.Combine(test, "verificado.txt");
        string sha;
        using (var hash = SHA256.Create()) sha = BitConverter.ToString(hash.ComputeHash(data)).Replace("-", "");
        using (var input = new MemoryStream(data))
            Reject(() => Engine.CopyVerified(input, target, new string('0', 64)), "Hash incorrecto detectado.");
        Check(!File.Exists(target) && Directory.GetFiles(test, "*.part").Length == 0, "Hash fallido descarta el archivo parcial.");
        using (var input = new MemoryStream(data)) Engine.CopyVerified(input, target, sha);
        Check(File.ReadAllBytes(target).SequenceEqual(data), "Hash correcto conserva exactamente los bytes.");

        string zip = Path.Combine(test, "texto.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        using (var file = archive.CreateEntry("docs/nota.txt").Open()) file.Write(data, 0, data.Length);
        string extracted = Path.Combine(test, "extraido");
        Engine.Extract(zip, extracted);
        Check(File.ReadAllBytes(Path.Combine(extracted, @"docs\nota.txt")).SequenceEqual(data), "Extracción ZIP conserva contenido y subcarpetas.");
        string invalid = Path.Combine(test, "invalido.zip");
        using (var archive = ZipFile.Open(invalid, ZipArchiveMode.Create))
        {
            archive.CreateEntry("valido.txt");
            archive.CreateEntry("../salida.txt");
        }
        string refused = Path.Combine(test, "rechazado");
        Reject(() => Engine.Extract(invalid, refused), "Se rechaza una ruta ZIP fuera del destino.");
        Check(!Directory.Exists(refused) && !File.Exists(Path.Combine(test, "salida.txt")), "El ZIP rechazado no deja una extracción parcial.");
    }

    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        Console.WriteLine("OK  " + message);
    }

    static void CheckSkins(string project, string test)
    {
        var r = ProjectFile.Read(Path.Combine(project, "recetas", "PowerShell sin descargas.json"));
        Check(InstallerSkin.Find(r.Skin).Id == "classic", "Las recetas anteriores conservan el aspecto clásico.");
        r.Skin = "otro";
        Reject(() => Rules.Validate(r), "La receta solo admite temas conocidos.");
        foreach (var skin in InstallerSkin.All.Where(s => s.Id != "classic"))
        {
            r.Skin = skin.Id;
            string dir = Path.Combine(test, "skins", skin.Id);
            Directory.CreateDirectory(dir);
            Generation.Stage(r, dir);
            var stored = ProjectFile.Read(Path.Combine(dir, "recipe.json"));
            string iss = File.ReadAllText(Path.Combine(dir, "installer.iss"));
            Check(stored.Skin == skin.Id && iss.Contains("WizardStyle=" + skin.WizardStyle) &&
                iss.Contains("WizardBackColor=" + skin.Background) && File.Exists(Path.Combine(dir, "wizard.bmp")),
                "Tema guardado y aplicado: " + skin.Name);
            Compiler.Build(stored, Compiler.Detect(), Path.Combine(dir, "Setup.exe"), Console.WriteLine);
        }
    }

    static int Main(string[] args)
    {
        try
        {
            string project = Path.GetFullPath(args[0]);
            string test = Path.GetFullPath(args[1]);
            CheckSkins(project, test);
            string sample = Path.Combine(project, "recetas", "Web - Go portátil.json");
            var web = ProjectFile.Read(sample);
            string invalidDraft = Path.Combine(test, "sha-incompleto.json");
            var digest = web.Steps[1].Sha256;
            File.WriteAllText(invalidDraft, File.ReadAllText(sample).Replace(digest,digest.Substring(1)));
            Reject(() => ProjectFile.Read(invalidDraft), "El motor rechaza un borrador con SHA-256 incompleto.");
            var editable = ProjectFile.ReadDraft(invalidDraft,true);
            try { Rules.Validate(editable); throw new Exception("Se aceptó el SHA-256 incompleto."); }
            catch (InvalidDataException ex)
            {
                Check((int)ex.Data["StepIndex"] == 1 && (string)ex.Data["Field"] == "Sha256",
                    "El editor puede dirigir la corrección al SHA-256 del segundo paso.");
            }
            Recipe r = ProjectFile.Read(Path.Combine(project, "recetas", "Demo local.json"));
            string saved = Path.Combine(test, "receta.json");
            ProjectFile.Save(saved, r);
            Check(ProjectFile.Read(saved).Steps[0].Script == r.Steps[0].Script, "Guardar y abrir conserva PowerShell.");
            foreach (string bad in new [] { @"..\fuera", "CON.txt", "a:b", @"C:\fuera", "aux ", @"a\..\b", "LPT1.foo.txt" })
            {
                bool rejected = false;
                try { Rules.Relative(bad); } catch (InvalidDataException) { rejected = true; }
                Check(rejected, "Ruta rechazada: " + bad);
            }
            foreach (var file in Directory.GetFiles(Path.Combine(project, "recetas"), "*.json"))
                Rules.Validate(ProjectFile.Read(file));
            Check(r.Steps.Count > 0 && !r.Admin, "Receta local sin elevación.");
            CheckFiles(test);
            var repair = Recipe.Blank();
            repair.App = "OwnInstaller Reinstalacion";
            repair.AllowRepair = true;
            repair.Steps.Add(new Step { Kind = "powershell", Label = "Preparar archivo de prueba",
                Script = "if (-not (Test-Path -LiteralPath 'reinstalado.txt')) { Set-Content -LiteralPath 'reinstalado.txt' -Value 'Prueba' }" });
            string protectedDir = Path.Combine(test, "prueba-con-archivos");
            Directory.CreateDirectory(protectedDir);
            string existing = Path.Combine(protectedDir, "mantener.txt");
            File.WriteAllText(existing, "Datos que no se deben tocar");
            string repairStage = Path.Combine(test, "motor-reinstalacion");
            Directory.CreateDirectory(repairStage);
            Generation.Stage(repair, repairStage);
            var engine = new Engine(protectedDir, repairStage, Console.WriteLine);
            Check(engine.CanReinstall(repair), "Una receta que admite reinstalación puede pedir confirmación si falta la baliza.");
            Reject(() => engine.Start(repair, false), "Sin confirmación, no se permite repetir en carpeta con contenido.");
            engine.Start(repair, true);
            engine.Run(repair.Steps[0], 0);
            Check(File.Exists(Path.Combine(protectedDir, "reinstalado.txt")), "Con confirmación el motor puede repetir el paso.");
            Check(File.ReadAllText(existing) == "Datos que no se deben tocar", "Comenzar la reinstalación no borra archivos existentes.");
            engine.RecordCompletion(repair);
            Check(engine.IsCompleted(repair) && !engine.CanReinstall(repair), "Con una baliza presente no se ofrece repetir los pasos.");
            Reject(() => engine.Start(repair, true), "Con baliza presente no se puede forzar este modo.");
            repair.Steps.Add(new Step { Kind = "copy", Label = "Copiar", Source = "a.txt", Target = "b.txt" });
            Reject(() => Rules.Validate(repair), "No se admiten pasos que no están preparados para repetirse.");
            repair.Steps.RemoveAt(1);
            Compiler.Build(repair, Compiler.Detect(), Path.Combine(test, "Reinstalar.exe"), Console.WriteLine);

            string detailsText = "Primera línea: símbolos <, >, { y \'\r\n\r\nSegunda línea con acentos.";
            r.Details = detailsText;
            ProjectFile.Save(saved, r);
            Check(ProjectFile.Read(saved).Details == detailsText, "Guardar y abrir conserva los detalles multilínea.");
            var stage = Path.Combine(test, "texto-detalles");
            Directory.CreateDirectory(stage);
            Generation.Stage(r, stage);
            Check(File.ReadAllText(Path.Combine(stage, "details.txt"), Encoding.UTF8) == detailsText,
                "La ayuda del destinatario conserva el texto exactamente.");
            string iss = File.ReadAllText(Path.Combine(stage, "installer.iss"), Encoding.UTF8);
            Check(iss.Contains("Source: \"details.txt\"") && !iss.Contains(detailsText),
                "El texto se empaqueta como datos, no como código.");
            var blankStage = Path.Combine(test, "sin-detalles");
            Directory.CreateDirectory(blankStage);
            r.Details = " \r\n ";
            Generation.Stage(r, blankStage);
            Check(!File.Exists(Path.Combine(blankStage, "details.txt")) &&
                !File.ReadAllText(Path.Combine(blankStage, "installer.iss")).Contains("Source: \"details.txt\""),
                "Sin contenido no se empaqueta el botón de detalles.");
            r.Details = detailsText;

            Check(Rules.FolderName(r) == r.App, "Sin carpeta personalizada se usa el nombre de la aplicación.");
            r.InstallFolder = "Carpeta D'envío";
            ProjectFile.Save(saved, r);
            Check(ProjectFile.Read(saved).InstallFolder == r.InstallFolder, "Se conserva el nombre de carpeta de la receta.");
            var folderStage = Path.Combine(test, "nombre-carpeta");
            Directory.CreateDirectory(folderStage);
            Generation.Stage(r, folderStage);
            string folderIss = File.ReadAllText(Path.Combine(folderStage, "installer.iss"), Encoding.UTF8);
            Check(folderIss.Contains(@"DefaultDirName={autopf}\Carpeta D'envío") &&
                folderIss.Contains(@"'{autopf}\Carpeta D''envío'"), "El destino y la regla de administrador usan la carpeta elegida.");
            foreach (string value in new[] { @"..\Otra", @"C:\Otra", "CON", "a{app}", "primera/segunda" })
            {
                r.InstallFolder = value;
                Reject(() => Rules.Validate(r), "Nombre de carpeta inválido rechazado.");
            }
            r.InstallFolder = "Carpeta D'envío";
            Step download = new Step { Kind = "download", Label = "Texto del RFC 20", Url = "https://www.rfc-editor.org/rfc/rfc20.txt",
                Target = "rfc20.txt", Sha256 = "714D11BFCBC001F98CD8A92291A19E3F670C2236AD02771092E0EEA826ACD13A" };
            foreach (string url in new [] { "http://example.org/a.zip", "https://github.com/demo/app", "https://github.com/demo/app/releases/latest/download/a.zip", "https://user:pass@example.org/file" })
            {
                var invalid = new Step { Kind = download.Kind, Label = download.Label, Target = download.Target, Sha256 = download.Sha256, Url = url };
                Reject(() => Rules.ValidateStep(invalid), "URL rechazada: " + new Uri(url).Host);
            }
            string originalName = r.App;
            r.App = "invalido{#x}";
            Reject(() => Rules.Validate(r), "Directivas de compilación rechazadas en metadatos.");
            r.App = originalName;
            Compiler.Build(r, Compiler.Detect(), Path.Combine(test, "Setup.exe"), Console.WriteLine);
            Check(File.Exists(Path.Combine(test, "Setup.exe")), "ISCC generó Setup.exe.");
            Check(!File.Exists(Path.Combine(test, "mensaje.txt")), "Compilar solo empaqueta.");
            var failure = Recipe.Blank();
            failure.Publisher = "L'atelier";
            failure.App = "L'application";
            failure.Steps.Add(new Step { Kind = "powershell", Label = "Comando de prueba", Script = "& \"$env:SystemRoot\\System32\\cmd.exe\" /d /c 'exit 23'" });
            failure.Steps.Add(new Step { Kind = "powershell", Label = "Testigo posterior", Script = "'Error' | Set-Content -LiteralPath 'posterior.txt'" });
            Compiler.Build(failure, Compiler.Detect(), Path.Combine(test, "Fallo.exe"), Console.WriteLine);
            if (args.Contains("--https"))
            {
                var https = Recipe.Blank();
                https.Steps.Add(download);
                https.Steps.Add(new Step { Kind = "copy", Label = "Copiar texto verificado", Source = download.Target, Target = "copia.txt" });
                Compiler.Build(https, Compiler.Detect(), Path.Combine(test, "Https.exe"), Console.WriteLine);
                download.Sha256 = new string('0', 64);
                Compiler.Build(https, Compiler.Detect(), Path.Combine(test, "Hash.exe"), Console.WriteLine);
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
