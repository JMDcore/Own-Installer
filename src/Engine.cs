using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace OwnInstaller
{
    internal sealed class Engine
    {
        readonly string root;
        readonly string package;
        readonly Action<string> log;

        public Engine(string destination, string packageDir, Action<string> logger)
        {
            root = Path.GetFullPath(destination);
            package = packageDir;
            log = logger;
            Rules.Need(Path.GetPathRoot(root).Length < root.TrimEnd('\\').Length && !root.StartsWith(@"\\"),
                "Selecciona una subcarpeta de una unidad local.");
            CheckParents(root);
        }

        static void CheckParents(string path)
        {
            for (var item = new DirectoryInfo(path); item != null; item = item.Parent)
            {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(item.FullName); }
                catch (FileNotFoundException) { continue; }
                catch (DirectoryNotFoundException) { continue; }
                Rules.Need((attributes & FileAttributes.ReparsePoint) == 0, "La ruta pasa por un enlace de sistema: " + item.Name);
            }
        }

        const string ReceiptName = ".own-installer.receipt";

        // La identidad depende de lo que se ejecuta, no del título, estilo o nombre del EXE.
        static string Fingerprint(Recipe recipe)
        {
            using (var serialized = new MemoryStream())
            using (var writer = new BinaryWriter(serialized, Encoding.UTF8, true))
            using (var sha = SHA256.Create())
            {
                writer.Write("OwnInstaller-Receipt-1");
                writer.Write(recipe.App.ToUpperInvariant());
                writer.Write(recipe.Version);
                writer.Write(recipe.Admin);
                writer.Write(recipe.Steps.Count);
                foreach (var step in recipe.Steps)
                {
                    writer.Write(step.Kind);
                    switch (step.Kind)
                    {
                        case "require": writer.Write(step.Requirement); break;
                        case "download":
                            writer.Write(step.Url); writer.Write(step.Sha256.ToUpperInvariant()); writer.Write(step.Target); break;
                        case "powershell": writer.Write(step.Script); break;
                        default: writer.Write(step.Source); writer.Write(step.Target); break;
                    }
                }
                writer.Flush();
                return BitConverter.ToString(sha.ComputeHash(serialized.ToArray())).Replace("-", "");
            }
        }

        string ReceiptPath()
        {
            string path = Path.Combine(root, ReceiptName);
            CheckParents(path);
            return path;
        }

        public bool IsCompleted(Recipe recipe)
        {
            string path = ReceiptPath();
            if (!File.Exists(path)) return false;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length != 64) return false;
                using (var reader = new StreamReader(stream, Encoding.ASCII, false))
                    return reader.ReadToEnd() == Fingerprint(recipe);
            }
        }

        public void RecordCompletion(Recipe recipe)
        {
            string path = ReceiptPath();
            AtomicNew(path, temp => File.WriteAllText(temp, Fingerprint(recipe), Encoding.ASCII));
            log("Se guardó la confirmación de instalación.");
        }

        public bool CanReinstall(Recipe recipe)
        {
            if (!Rules.SupportsRepair(recipe) || !Directory.Exists(root)) return false;
            CheckParents(root);
            string marker = ReceiptPath();
            return !File.Exists(marker) && !Directory.Exists(marker) && Directory.GetFileSystemEntries(root).Length > 0;
        }

        public void Start(Recipe recipe, bool confirmedRepair)
        {
            if (confirmedRepair)
            {
                Rules.Need(CanReinstall(recipe), "La carpeta cambió o la receta no admite reinstalación. No se repitió ningún paso.");
                log("Reinstalación confirmada por el usuario: " + root);
                return;
            }
            Directory.CreateDirectory(root);
            Rules.Need(Directory.GetFileSystemEntries(root).Length == 0,
                "La carpeta ya contiene archivos, pero no hay una confirmación para esta receta y versión. No se modificó ningún archivo. Usa una carpeta nueva o revisa la instalación anterior.");
            log("Carpeta de instalación: " + root);
        }

        string Resolve(string relative)
        {
            Rules.Relative(relative);
            string path = Path.GetFullPath(Path.Combine(root, relative));
            CheckParents(path);
            return path;
        }

        static void NewTarget(string path)
        {
            Rules.Need(!File.Exists(path) && !Directory.Exists(path), "El destino ya existe: " + path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
        }

        public void Run(Step step, int index)
        {
            Rules.ValidateStep(step);
            switch (step.Kind)
            {
                case "require": Requirement(step.Requirement); break;
                case "download": Download(step, Resolve(step.Target)); break;
                case "unzip": Extract(Resolve(step.Source), Resolve(step.Target)); break;
                case "copy":
                    string target = Resolve(step.Target);
                    NewTarget(target);
                    AtomicNew(target, temp => File.Copy(Resolve(step.Source), temp));
                    break;
                case "shortcut": Shortcut(Resolve(step.Source), Resolve(step.Target)); break;
                case "powershell": PowerShell(index); break;
            }
        }

        static void Requirement(string requirement)
        {
            if (requirement == "x64")
            {
                string arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ??
                              Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE");
                Rules.Need(string.Equals(arch, "AMD64", StringComparison.OrdinalIgnoreCase), "Esta receta requiere Windows x64 (AMD64).");
            }
            else
            {
                using (var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
                using (var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                    Rules.Need(key != null && Convert.ToInt32(key.GetValue("Release", 0)) >= 528040, "Se requiere .NET Framework 4.8.");
            }
        }

        static void AtomicNew(string target, Action<string> write)
        {
            string temp = Path.Combine(Path.GetDirectoryName(target), Guid.NewGuid().ToString("N") + ".part");
            try { write(temp); File.Move(temp, target); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal static void CopyVerified(Stream input, string target, string expected)
        {
            NewTarget(target);
            AtomicNew(target, temp => {
                byte[] digest;
                using (var sha = SHA256.Create())
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                using (var hashed = new CryptoStream(output, sha, CryptoStreamMode.Write))
                {
                    input.CopyTo(hashed);
                    hashed.FlushFinalBlock();
                    digest = sha.Hash;
                }
                string actual = BitConverter.ToString(digest).Replace("-", "");
                Rules.Need(actual.Equals(expected, StringComparison.OrdinalIgnoreCase),
                    "SHA-256 incorrecto. Esperado: " + expected + ". Recibido: " + actual + ".");
            });
        }

        void Download(Step step, string target)
        {
            Uri uri = Rules.Https(step.Url);
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)0; // Protocolos habilitados por Windows.
            for (int hop = 0; hop <= 8; hop++)
            {
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent = "Own-Installer/1.0";
                request.AllowAutoRedirect = false;
                request.Timeout = 60000;
                request.ReadWriteTimeout = 60000;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    int status = (int)response.StatusCode;
                    if (status == 301 || status == 302 || status == 303 || status == 307 || status == 308)
                    {
                        string location = response.Headers["Location"];
                        Rules.Need(!string.IsNullOrWhiteSpace(location), "El proveedor omitió el destino de redirección.");
                        uri = Rules.Https(new Uri(uri, location).AbsoluteUri);
                        continue;
                    }
                    Rules.Need(status == 200, "El proveedor devolvió HTTP " + status + ".");
                    using (var input = response.GetResponseStream()) CopyVerified(input, target, step.Sha256);
                    log("SHA-256 verificado: " + step.Sha256);
                    return;
                }
            }
            throw new InvalidDataException("Demasiadas redirecciones HTTPS.");
        }

        internal static void Extract(string source, string destination)
        {
            NewTarget(destination);
            string stage = Path.Combine(Path.GetDirectoryName(destination), Guid.NewGuid().ToString("N") + ".zip-part");
            Directory.CreateDirectory(stage);
            try
            {
                using (var zip = ZipFile.OpenRead(source))
                {
                    Rules.Need(zip.Entries.Count <= 50000, "El ZIP contiene demasiadas entradas.");
                    long total = 0;
                    foreach (var entry in zip.Entries)
                    {
                        bool directory = entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\");
                        string name = directory ? entry.FullName.Substring(0, entry.FullName.Length - 1) : entry.FullName;
                        Rules.Relative(name);
                        Rules.Need(((entry.ExternalAttributes >> 16) & 0xF000) != 0xA000 &&
                            (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) == 0, "El ZIP contiene un enlace.");
                        string path = Path.Combine(stage, name);
                        if (directory) { Directory.CreateDirectory(path); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using (var input = entry.Open())
                        using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                        {
                            byte[] buffer = new byte[81920];
                            int n;
                            while ((n = input.Read(buffer, 0, buffer.Length)) != 0)
                            {
                                total += n;
                                Rules.Need(total <= 2L * 1024 * 1024 * 1024, "El ZIP descomprimido supera 2 GiB.");
                                output.Write(buffer, 0, n);
                            }
                        }
                    }
                }
                Directory.Move(stage, destination);
            }
            finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
        }

        static void Shortcut(string source, string target)
        {
            Rules.Need(File.Exists(source), "El archivo del acceso directo no existe: " + source);
            NewTarget(target);
            Type shellType = Type.GetTypeFromProgID("WScript.Shell", true);
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic shortcut = shell.CreateShortcut(target);
            shortcut.TargetPath = source;
            shortcut.WorkingDirectory = Path.GetDirectoryName(source);
            shortcut.Save();
        }

        internal static bool UsesWindowsDefaultRestriction(string policy)
        {
            return string.Equals(policy, "Restricted;Undefined;Undefined;Undefined;Undefined;Undefined", StringComparison.Ordinal);
        }

        static string ReadWindowsPowerShellPolicy(string exe)
        {
            // Fixed diagnostic command only; recipe content never enters the probe.
            const string query = "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; $p = @((Get-ExecutionPolicy)) + @(Get-ExecutionPolicy -List | ForEach-Object { $_.ExecutionPolicy }); $p -join ';'";
            var info = new ProcessStartInfo(exe, "-NoLogo -NoProfile -NonInteractive -Command \"" + query + "\"") {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            info.EnvironmentVariables["PSModulePath"] = Path.Combine(Path.GetDirectoryName(exe), "Modules");
            using (var probe = Process.Start(info))
            {
                var output = probe.StandardOutput.ReadToEndAsync();
                var error = probe.StandardError.ReadToEndAsync();
                if (!probe.WaitForExit(10000)) { probe.Kill(); return ""; }
                error.GetAwaiter().GetResult();
                return probe.ExitCode == 0 ? output.Result.Trim() : "";
            }
        }

        void PowerShell(int index)
        {
            string exe = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            string driver = Path.Combine(package, "run.ps1");
            string policy = ReadWindowsPowerShellPolicy(exe);
            string execution = "";
            if (UsesWindowsDefaultRestriction(policy))
            {
                execution = "-ExecutionPolicy RemoteSigned ";
                log("PowerShell usará RemoteSigned solo en este proceso. No se modificará Windows.");
            }
            else if (policy.StartsWith("Restricted;", StringComparison.Ordinal) || policy.StartsWith("AllSigned;", StringComparison.Ordinal))
            {
                throw new InvalidDataException("La política de Windows de este equipo no permite ejecutar el script de instalación incluido. No se cambió la configuración.");
            }
            var info = new ProcessStartInfo(exe, "-NoLogo -NoProfile -NonInteractive " + execution + "-File \"" + driver + "\" " + index)
            {
                WorkingDirectory = package, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            info.EnvironmentVariables["OWN_INSTALL_DIR"] = root;
            using (var process = new Process { StartInfo = info })
            {
                process.OutputDataReceived += (s, e) => { if (e.Data != null) log(e.Data); };
                process.ErrorDataReceived += (s, e) => { if (e.Data != null) log(e.Data); };
                process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine();
                process.WaitForExit();
                Rules.Need(process.ExitCode == 0, "PowerShell terminó con código " + process.ExitCode + ".");
            }
        }
    }
}
