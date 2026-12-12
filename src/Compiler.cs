using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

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
            Rules.Validate(recipe);
            Rules.Need(File.Exists(compiler) && Path.GetFileName(compiler).Equals("ISCC.exe", StringComparison.OrdinalIgnoreCase),
                "Selecciona el ISCC.exe de tu instalación de Inno Setup.");
            string stage = Path.Combine(Path.GetTempPath(), "OwnInstaller-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                Generation.Stage(recipe, stage);
                log("Receta validada. Compilando con Inno Setup…");
                var start = new ProcessStartInfo(Path.GetFullPath(compiler), "installer.iss") {
                    WorkingDirectory = stage, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(start))
                {
                    var errors = p.StandardError.ReadToEndAsync();
                    string text = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode != 0) throw new InvalidDataException("ISCC (" + p.ExitCode + ")\r\n" + errors.Result + "\r\n" +
                        string.Join("\r\n", text.Split('\n').Reverse().Take(8).Reverse()));
                }
                string result = Path.Combine(stage, @"out\package.exe");
                AtomicFile.Write(output, temp => File.Copy(result, temp));
                log("Instalador generado: " + output);
            }
            finally { Directory.Delete(stage, true); }
        }
    }
}
