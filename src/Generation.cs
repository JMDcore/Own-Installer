using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Security.Cryptography;

namespace OwnInstaller
{
    internal static class Generation
    {
        static void Unpack(string resource, string path)
        {
            using (var stream = typeof(Generation).Assembly.GetManifestResourceStream(resource))
            using (var output = File.Create(path)) stream.CopyTo(output);
        }

        public static string Describe(Step s, string destination = "Destino: ")
        {
            switch (s.Kind)
            {
                case "require": return s.Requirement == "x64" ? "Windows x64 (AMD64)" : ".NET Framework 4.8";
                case "download": return s.Url + Environment.NewLine + "SHA-256: " + s.Sha256 + Environment.NewLine + destination + s.Target;
                case "powershell": return s.Script;
                default: return s.Source + "  →  " + s.Target;
            }
        }

        static string StatusText(Step s)
        {
            switch (s.Kind)
            {
                case "require": return "Comprobando requisitos…";
                case "download": return "Descargando archivos…";
                case "unzip": return "Extrayendo archivos…";
                case "copy": return "Copiando archivos…";
                case "shortcut": return "Creando accesos directos…";
                default: return "Preparando la aplicación…";
            }
        }

        public static Bitmap WelcomeArt(Recipe recipe)
        {
            var skin = InstallerSkin.Find(recipe.Skin);
            bool custom = !string.IsNullOrEmpty(recipe.Image);
            if (!custom && skin.Id == "classic") return null;
            using (var stream = custom ? (Stream)new MemoryStream(Convert.FromBase64String(recipe.Image)) :
                typeof(Generation).Assembly.GetManifestResourceStream("skin." + skin.Id))
            using (var image = Image.FromStream(stream))
            {
                var bmp = new Bitmap(328, 628, PixelFormat.Format24bppRgb);
                using (var canvas = Graphics.FromImage(bmp))
                {
                    canvas.Clear(ColorTranslator.FromHtml(skin.Background));
                    float scale = Math.Min((float)bmp.Width / image.Width, (float)bmp.Height / image.Height);
                    float w = scale * image.Width, h = scale * image.Height;
                    canvas.DrawImage(image, (bmp.Width - w) / 2f, (bmp.Height - h) / 2f, w, h);
                }
                return bmp;
            }
        }

        public static void Stage(Recipe r, string dir)
        {
            Rules.Validate(r);
            ProjectFile.Save(Path.Combine(dir, "recipe.json"), r);
            Unpack("runner", Path.Combine(dir, "runner.exe"));
            string branding = "";
            var skin = InstallerSkin.Find(r.Skin);
            string heading = "";
            if (skin.Id != "classic")
            {
                branding += "WizardBackColor=" + skin.Background + "\r\n";
                foreach (string label in new [] { "WelcomeLabel1", "FinishedHeadingLabel", "PageNameLabel" })
                {
                    string font = "WizardForm." + label + ".Font.";
                    heading += font + "Name := '" + skin.HeadingFont + "';\r\n";
                    var accent = ColorTranslator.FromHtml(skin.Accent);
                    heading += font + "Color := $" + ColorTranslator.ToWin32(accent).ToString("X6") + ";\r\n";
                }
            }
            if (!string.IsNullOrEmpty(r.Icon))
            {
                byte[] bytes = Convert.FromBase64String(r.Icon);
                using (var stream = new MemoryStream(bytes))
                using (var icon = new Icon(stream)) { /* Verifica el ICO antes de entregarlo a ISCC. */ }
                File.WriteAllBytes(Path.Combine(dir, "app.ico"), bytes);
                branding += "SetupIconFile=app.ico\r\n";
            }
            using (var image = WelcomeArt(r))
            {
                if (image != null)
                {
                    image.Save(Path.Combine(dir, "wizard.bmp"), ImageFormat.Bmp);
                    branding += "WizardImageFile=wizard.bmp\r\n";
                    if (skin.Id != "classic")
                    {
                        using (var badge = image.Clone(new Rectangle(0, (image.Height - image.Width) / 2, image.Width, image.Width), image.PixelFormat))
                        using (var small = new Bitmap(badge, 110, 110)) small.Save(Path.Combine(dir, "badge.bmp"), ImageFormat.Bmp);
                        branding += "WizardSmallImageFile=badge.bmp\r\n";
                    }
                }
            }

            var scriptFiles = new StringBuilder();
            var extraction = new StringBuilder();
            if (r.Steps.Any(s => s.Kind == "powershell"))
            {
                Unpack("driver", Path.Combine(dir, "run.ps1"));
                scriptFiles.AppendLine("Source: \"run.ps1\"; Flags: dontcopy");
                extraction.AppendLine("ExtractTemporaryFile('run.ps1');");
            }
            for (int i = 0; i < r.Steps.Count; i++)
            {
                var step = r.Steps[i];
                if (step.Kind != "powershell") continue;
                string file = "step-" + i + ".ps1";
                File.WriteAllText(Path.Combine(dir, file), step.Script, Encoding.UTF8);
                scriptFiles.AppendLine("Source: \"" + file + "\"; Flags: dontcopy");
                extraction.AppendLine("ExtractTemporaryFile('" + file + "');");
            }
            File.WriteAllLines(Path.Combine(dir, "steps.txt"), r.Steps.Select((s, i) =>
                (i + 1) + ". " + s.Label + " [" + Rules.Types[s.Kind] + "]"), Encoding.UTF8);

            File.WriteAllLines(Path.Combine(dir, "progress.txt"), r.Steps.Select(StatusText), Encoding.UTF8);

            string detailsFile = "";
            if (!string.IsNullOrWhiteSpace(r.Details))
            {
                File.WriteAllText(Path.Combine(dir, "details.txt"), r.Details, Encoding.UTF8);
                detailsFile = "Source: \"details.txt\"; Flags: dontcopy";
            }

            string template;
            using (var reader = new StreamReader(typeof(Generation).Assembly.GetManifestResourceStream("wizard"), Encoding.UTF8))
                template = reader.ReadToEnd();
            // Solo los metadatos de alfabeto restringido entran en directivas. Las etiquetas y scripts son datos.
            string mutex;
            using (var sha = SHA256.Create())
                mutex = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(r.App.ToUpperInvariant()))).Replace("-", "");
            string folder = Rules.FolderName(r);
            string iss = template.Replace("@@MUTEX@@", mutex).Replace("@@APP@@", r.App).Replace("@@PASCALAPP@@", r.App.Replace("'", "''"))
                .Replace("@@WIZARDSTYLE@@", skin.WizardStyle).Replace("@@HEADINGSTYLE@@", heading)
                .Replace("@@FOLDER@@", folder).Replace("@@PASCALFOLDER@@", folder.Replace("'", "''"))
                .Replace("@@TITLE@@", r.Title).Replace("@@VERSION@@", r.Version)
                .Replace("@@PUBLISHER@@", r.Publisher).Replace("@@PRIVILEGE@@", r.Admin ? "admin" : "lowest")
                .Replace("@@ADMIN@@", r.Admin ? "True" : "False")
                .Replace("@@HASPOWERSHELL@@", r.Steps.Any(step => step.Kind == "powershell") ? "True" : "False")
                .Replace("@@DETAILFILES@@", detailsFile).Replace("@@HASDETAILS@@", detailsFile.Length == 0 ? "False" : "True")
                .Replace("@@BRANDING@@", branding).Replace("@@SCRIPTS@@", scriptFiles.ToString())
                .Replace("@@EXTRACT@@", extraction.ToString());
            File.WriteAllText(Path.Combine(dir, "installer.iss"), iss, Encoding.UTF8);
        }
    }
}
