using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace OwnInstaller
{
    public sealed class Recipe
    {
        public int Format { get; set; }
        public string Title { get; set; }
        public string App { get; set; }
        public string InstallFolder { get; set; }
        public string Exe { get; set; }
        public string Version { get; set; }
        public string Publisher { get; set; }
        public bool Admin { get; set; }
        public bool AllowRepair { get; set; }
        public string Icon { get; set; }
        public string Image { get; set; }
        public string Skin { get; set; }
        public string Details { get; set; }
        public List<Step> Steps { get; set; }

        public static Recipe Blank()
        {
            return new Recipe { Format = 1, Title = "Instalar mi aplicación", App = "Mi aplicación",
                Exe = "Setup.exe", Version = "1.0", Publisher = "Mi equipo", Steps = new List<Step>() };
        }
    }

    public sealed class Step
    {
        public string Kind { get; set; }
        public string Label { get; set; }
        public string Url { get; set; }
        public string Sha256 { get; set; }
        public string Source { get; set; }
        public string Target { get; set; }
        public string Script { get; set; }
        public string Requirement { get; set; }

        public override string ToString() { return Label; }
    }

    public static class ProjectFile
    {
        const int Limit = 16 * 1024 * 1024;
        static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = Limit, RecursionLimit = 12 };
        }

        public static Recipe Read(string path) { return ReadDraft(path, false); }

        public static Recipe ReadDraft(string path, bool forEditing)
        {
            if (new FileInfo(path).Length > Limit) throw new InvalidDataException("La receta supera los 16 MiB.");
            Recipe r = Serializer().Deserialize<Recipe>(File.ReadAllText(path, Encoding.UTF8));
            try { Rules.Validate(r, true); }
            catch (InvalidDataException ex)
            {
                // A structurally valid draft can be opened to repair an individual step.
                if (!forEditing || !ex.Data.Contains("StepIndex") ||
                    !r.Steps.All(s => s != null && s.Kind != null && Rules.Types.ContainsKey(s.Kind))) throw;
            }
            return r;
        }

        public static void Save(string path, Recipe recipe)
        {
            Rules.Validate(recipe, true);
            string json = Serializer().Serialize(recipe);
            if (Encoding.UTF8.GetByteCount(json) > Limit) throw new InvalidDataException("La receta supera los 16 MiB.");
            AtomicFile.Write(path, temp => File.WriteAllText(temp, json, new UTF8Encoding(false)));
        }
    }

    public static class AtomicFile
    {
        public static void Write(string path, Action<string> write)
        {
            string temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                write(temp);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    public static class Rules
    {
        public static readonly Dictionary<string, string> Types = new Dictionary<string, string> {
            {"require", "Comprobar requisito"}, {"download", "Descargar y verificar"},
            {"unzip", "Extraer ZIP"}, {"copy", "Copiar archivo"},
            {"shortcut", "Crear acceso directo"}, {"powershell", "PowerShell avanzado"} };

        public static void Need(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
        }

        static void Segment(string name)
        {
            Need(!string.IsNullOrEmpty(name) && name.Length <= 120 && name != "." && name != ".." &&
                 !name.EndsWith(".") && name.Trim() == name && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                 !Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[0-9¹²³])\s*(\.|$)", RegexOptions.IgnoreCase),
                 "Nombre de archivo o carpeta no válido: " + name);
        }

        public static void Relative(string path)
        {
            Need(!string.IsNullOrWhiteSpace(path) && path.Length <= 230 && !Path.IsPathRooted(path),
                 "Indica una ruta relativa a la carpeta de instalación.");
            foreach (string part in path.Split('\\', '/')) Segment(part);
        }

        static void Metadata(string value, string field)
        {
            Need(!string.IsNullOrWhiteSpace(value) && value.Trim() == value && value.Length <= 100 &&
                Regex.IsMatch(value, @"\A[\p{L}\p{M}\p{N} _.,()'&+\-]+\z"),
                field + ": usa letras, números, espacios o signos . , ( ) ' & + - _.");
        }

        public static Uri Https(string value)
        {
            Uri uri;
            Need(Uri.TryCreate(value, UriKind.Absolute, out uri) && uri.Scheme == "https" &&
                uri.Host.Length > 0 && uri.UserInfo == "" && uri.Fragment == "", "Se necesita una URL HTTPS directa sin credenciales ni fragmento.");
            return uri;
        }

        public static void ValidateStep(Step s)
        {
            string field = "Kind";
            try
            {
                Need(s != null && s.Kind != null && Types.ContainsKey(s.Kind), "El tipo de paso es desconocido.");
                field = "Label";
                Need(!string.IsNullOrWhiteSpace(s.Label) && s.Label.Length <= 100 && !s.Label.Any(char.IsControl),
                    "Escribe una etiqueta de paso de hasta 100 caracteres en una línea.");
                switch (s.Kind)
                {
                    case "require":
                        field = "Requirement";
                        Need(s.Requirement == "x64" || s.Requirement == "net48", "Selecciona un requisito compatible.");
                        break;
                    case "download":
                        field = "Url";
                        Uri uri = Https(s.Url);
                        if (uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
                            Need(Regex.IsMatch(uri.AbsolutePath, @"^/[^/]+/[^/]+/releases/download/(?!latest/)[^/]+/[^/]+$", RegexOptions.IgnoreCase),
                                "Elige un archivo de una release de GitHub con etiqueta fija.");
                        field = "Sha256";
                        Need(Regex.IsMatch(s.Sha256 ?? "", @"\A[0-9A-Fa-f]{64}\z"), "El SHA-256 debe contener 64 dígitos hexadecimales.");
                        field = "Target";
                        Relative(s.Target);
                        break;
                    case "copy":
                    case "unzip":
                    case "shortcut":
                        field = "Source";
                        Relative(s.Source);
                        field = "Target";
                        Relative(s.Target);
                        Need(!s.Source.Replace('/', '\\').Equals(s.Target.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase), "Origen y destino deben ser distintos.");
                        if (s.Kind == "shortcut") Need(s.Target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase), "El acceso directo debe terminar en .lnk.");
                        break;
                    case "powershell":
                        field = "Script";
                        Need(!string.IsNullOrWhiteSpace(s.Script) && s.Script.Length <= 256 * 1024 && !s.Script.Contains("\0"),
                            "Incluye un script PowerShell de hasta 256 Ki caracteres.");
                        break;
                }
            }
            catch (InvalidDataException ex) { ex.Data["Field"] = field; throw; }
        }

        public static string FolderName(Recipe r)
        {
            return string.IsNullOrWhiteSpace(r.InstallFolder) ? r.App : r.InstallFolder;
        }

        public static bool SupportsRepair(Recipe r)
        {
            return r.AllowRepair && r.Steps != null && r.Steps.Any(s => s != null && s.Kind == "powershell") &&
                r.Steps.All(s => s != null && (s.Kind == "powershell" || s.Kind == "require"));
        }

        public static void Validate(Recipe r, bool draft = false)
        {
            Need(r != null && r.Format == 1, "Formato de receta desconocido. Se requiere Format 1.");
            InstallerSkin.Find(r.Skin);
            string field = "Title";
            try
            {
                Metadata(r.Title, "Título");
                field = "App"; Metadata(r.App, "Aplicación"); Segment(r.App);
                if (!string.IsNullOrWhiteSpace(r.InstallFolder))
                {
                    field = "InstallFolder"; Metadata(r.InstallFolder, "Carpeta de instalación");
                    Segment(r.InstallFolder);
                }
                field = "Publisher"; Metadata(r.Publisher, "Editor");
                field = "Exe"; ExeName(r.Exe);
                field = "Version";
                Need(Regex.IsMatch(r.Version ?? "", @"\A[0-9]{1,5}(\.[0-9]{1,5}){0,3}\z") &&
                    r.Version.Split('.').All(v => int.Parse(v) <= 65535), "Usa de uno a cuatro números de versión entre 0 y 65535.");
            }
            catch (InvalidDataException ex) { ex.Data["RecipeField"] = field; throw; }
            Need(r.Steps != null && r.Steps.Count <= 100 && (draft || r.Steps.Count != 0), "Incluye entre 1 y 100 pasos antes de exportar.");
            Need(r.Details == null || (r.Details.Length <= 8000 && !r.Details.Any(c => char.IsControl(c) && c != '\r' && c != '\n' && c != '\t')),
                "El texto de Ver detalles admite hasta 8000 caracteres sin caracteres de control.");
            foreach (string asset in new [] { r.Icon, r.Image })
                if (!string.IsNullOrEmpty(asset)) Need(Convert.FromBase64String(asset).Length <= 4 * 1024 * 1024, "Cada imagen debe ocupar como máximo 4 MiB.");
            if (r.AllowRepair && !draft)
                Need(SupportsRepair(r), "Para habilitar la reinstalación, usa únicamente comprobaciones y PowerShell avanzado preparado para repetirse.");
            for (int i = 0; i < r.Steps.Count; i++)
            {
                try { ValidateStep(r.Steps[i]); }
                catch (InvalidDataException ex)
                {
                    var error = new InvalidDataException("Paso " + (i + 1) + ". " + ex.Message, ex);
                    error.Data["StepIndex"] = i;
                    error.Data["Field"] = ex.Data["Field"];
                    throw error;
                }
            }
        }

        public static void ExeName(string name)
        {
            Metadata(name, "EXE"); Segment(name);
            Need(name.Length > 4 && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase), "El nombre del instalador debe terminar en .exe.");
        }
    }
}
