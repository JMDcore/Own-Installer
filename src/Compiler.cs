using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace OwnInstaller
{
    internal static class Compiler
    {
        public static string Detect()
        {
            string[] candidates = {
                Environment.GetEnvironmentVariable("OWN_INSTALLER_ISCC"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Inno Setup 6\ISCC.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Inno Setup 6\ISCC.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), @"InstallerStudio\tools\InnoSetup\ISCC.exe")
            };
            return candidates.FirstOrDefault(File.Exists) ?? "";
        }

        public static void Build(Recipe recipe, string compiler, string output, Action<string> log)
        {
            BuildWithProgress(recipe, compiler, output, log, log);
        }

        public static void BuildWithProgress(Recipe recipe, string compiler, string output, Action<string> log, Action<string> phase)
        {
            if (phase != null) phase("Validando la receta…");
            Rules.Validate(recipe);
            Rules.Need(File.Exists(compiler) && Path.GetFileName(compiler).Equals("ISCC.exe", StringComparison.OrdinalIgnoreCase),
                "Selecciona el ISCC.exe de tu instalación de Inno Setup.");
            string stage = Path.Combine(Path.GetTempPath(), "OwnInstaller-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                if (phase != null) phase("Empaquetando archivos…");
                Generation.Stage(recipe, stage);
                if (phase != null) phase("Compilando con Inno Setup…");
                var start = new ProcessStartInfo(Path.GetFullPath(compiler), "installer.iss") {
                    WorkingDirectory = stage, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(start))
                {
                    var errors = p.StandardError.ReadToEndAsync();
                    var tail = new Queue<string>();
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        log(line);
                        tail.Enqueue(line);
                        if (tail.Count > 8) tail.Dequeue();
                    }
                    p.WaitForExit();
                    string diagnostic = errors.Result.Trim();
                    if (diagnostic.Length != 0) log(diagnostic);
                    if (p.ExitCode != 0)
                    {
                        string reason = diagnostic.Length != 0 ? diagnostic : string.Join(Environment.NewLine,tail);
                        throw new InvalidDataException("ISCC (" + p.ExitCode + ") " + reason);
                    }
                }
                string result = Path.Combine(stage, @"out\package.exe");
                if (phase != null) phase("Guardando el instalador…");
                AtomicFile.Write(output, temp => File.Copy(result, temp));
                log(output);
            }
            finally { Directory.Delete(stage, true); }
        }
    }
}
