using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace OwnInstaller
{
    internal static class EditorLanguage
    {
        static readonly string preference = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Own-Installer", "language.txt");
        internal static bool Spanish { get; private set; }
        static readonly Dictionary<string,string> english = new Dictionary<string,string>(StringComparer.Ordinal)
        {
            { "Destino: ", "Destination: " },
            { "Compilación", "Build" },
            { "Validando la receta…", "Validating recipe…" },
            { "Empaquetando archivos…", "Packaging files…" },
            { "Guardando el instalador…", "Saving installer…" },
            { "Ver registro", "Show log" },
            { "Ocultar registro", "Hide log" },
            { "Mostrar en carpeta", "Show in folder" },
            { "Volver a la receta", "Back to recipe" },
            { "Editar paso {0}", "Edit step {0}" },
            { "Corregir campo", "Edit field" },
            { "Paso {0} · {1}", "Step {0} · {1}" },
            { "El SHA-256 tiene {0} caracteres. Se esperaban 64.", "The SHA-256 has {0} characters. Expected 64." },
            { "&Archivo", "&File" },
            { "Nueva receta", "New recipe" },
            { "Abrir receta…", "Open recipe…" },
            { "Guardar", "Save" },
            { "Guardar como…", "Save as…" },
            { "&Ejemplos", "&Examples" },
            { "Compilador…", "Compiler…" },
            { "Demo local", "Local demo" },
            { "Demo de interfaz", "Interface demo" },
            { "Demo de reinstalación", "Reinstallation demo" },
            { "PowerShell sin descargas", "Offline PowerShell" },
            { "Web - Go portátil", "Web - Portable Go" },
            { "Requiere administrador (UAC)", "Require administrator privileges (UAC)" },
            { "Permitir reinstalar si falta el registro de instalación", "Allow reinstalling when the installation record is missing" },
            { "Receta nueva", "New recipe" },
            { "Orden de ejecución", "Execution order" },
            { "Orden", "Order" },
            { "Nombre", "Name" },
            { "Tipo", "Type" },
            { "Añadir paso", "Add step" },
            { "Editar", "Edit" },
            { "Subir", "Move up" },
            { "Bajar", "Move down" },
            { "Quitar", "Remove" },
            { "Detalle del paso", "Step details" },
            { "Icono de Windows", "Windows icon" },
            { "Imágenes", "Images" },
            { "La imagen supera 4 MiB.", "The image exceeds 4 MiB." },
            { "Icono de Inno Setup", "Default Inno Setup icon" },
            { "Icono personalizado incluido", "Custom icon included" },
            { "Imagen de Inno Setup", "Default Inno Setup image" },
            { "Ilustración del tema ", "Artwork from theme: " },
            { "Imagen propia. Quitar para usar la del tema.", "Custom image. Remove it to use the theme artwork." },
            { "Tema seleccionado · ", "Selected theme · " },
            { "Añade un paso o abre una receta en Ejemplos.", "Add a step or open a recipe from Examples." },
            { "Receta cargada.", "Recipe loaded." },
            { "  •  Sin guardar", "  •  Unsaved" },
            { "   ·   Versión ", "   ·   Version " },
            { " paso", " step" },
            { " pasos", " steps" },
            { "¿Quitar «", "Remove “" },
            { "»?", "”?" },
            { "Quitar paso", "Remove step" },
            { "¿Guardar los cambios en la receta?", "Save changes to this recipe?" },
            { "Receta modificada", "Unsaved changes" },
            { "Copia de ejemplo lista para editar.", "Example loaded. You can edit this copy." },
            { "Receta de Own-Installer (*.json)", "Own-Installer recipe (*.json)" },
            { "Receta de Own-Installer", "Own-Installer recipe" },
            { "Receta guardada.", "Recipe saved." },
            { "Compilador de Inno Setup", "Inno Setup compiler" },
            { "Seleccionar ISCC.exe", "Select ISCC.exe" },
            { "Compilador seleccionado.", "Compiler selected." },
            { "Generar instalador", "Build installer" },
            { "Instalador de Windows", "Windows installer" },
            { "Elige otro destino para conservar las herramientas de creación.", "Choose another destination to keep the build tools intact." },
            { "Compilando con Inno Setup…", "Building with Inno Setup…" },
            { "Generado: ", "Built: " },
            { "Instalador generado", "Installer built" },
            { "No se pudo generar el instalador.", "Could not build the installer." },
            { "Ver detalles · Vista previa", "Details · Preview" },
            { "Cerrar", "Close" },
            { "Vista previa · ", "Preview · " },
            { "Requiere administrador", "Administrator required" },
            { "Usuario actual", "Current user" },
            { "Carpeta predeterminada: ", "Default folder: " },
            { "  ·  Tema: ", "  ·  Theme: " },
            { "Ver detalles", "View details" },
            { "Cerrar vista previa", "Close preview" },
            { "Vista previa", "Preview" },
            { "Generar EXE…", "Build EXE…" },
            { "Editar receta", "Recipe editor" },
            { "Identidad", "Identity" },
            { "Pasos de instalación", "Installation steps" },
            { "Aspecto", "Appearance" },
            { "Textos", "Text" },
            { "Configurar…", "Configure…" },
            { "Inno Setup disponible", "Inno Setup available" },
            { "Selecciona ISCC.exe", "Select ISCC.exe" },
            { "Nombre de la aplicación", "Application name" },
            { "Versión", "Version" },
            { "Título de la ventana", "Window title" },
            { "Editor", "Publisher" },
            { "Nombre del instalador (.exe)", "Installer filename (.exe)" },
            { "Carpeta de instalación (opcional)", "Installation folder (optional)" },
            { "Opciones de instalación", "Installation options" },
            { "Actívalo solo si es seguro volver a ejecutar los scripts de esta receta.", "Enable this only if it is safe to run this recipe’s scripts again." },
            { "Tema del instalador", "Installer theme" },
            { "Clásico", "Classic" },
            { "Arcade futurista", "Futuristic arcade" },
            { "Icono del EXE", "EXE icon" },
            { "Imagen de bienvenida", "Welcome image" },
            { "Elegir…", "Choose…" },
            { "Bienvenida", "Welcome" },
            { "Se usará la imagen predeterminada de Inno Setup.", "The installer will use the default Inno Setup image." },
            { "Texto de «Ver detalles»", "“View details” text" },
            { "El asistente muestra el botón cuando incluyes una explicación.", "The wizard shows the button when you enter a description." },
            { "Texto de Ver detalles", "View details text" },
            { "Editar paso", "Edit step" },
            { "Tipo de paso", "Step type" },
            { "Nombre que verá el destinatario", "Step name shown to the recipient" },
            { "Guardar paso", "Save step" },
            { "Cancelar", "Cancel" },
            { "Requisito del sistema", "System requirement" },
            { "URL HTTPS del archivo", "HTTPS file URL" },
            { "SHA-256 publicado por el proveedor", "SHA-256 published by the provider" },
            { "Guardar como (ruta relativa)", "Save as (relative path)" },
            { "Archivo de origen (ruta relativa)", "Source file (relative path)" },
            { "Extraer en una carpeta nueva", "Extract to a new folder" },
            { "Ruta del acceso directo (.lnk)", "Shortcut path (.lnk)" },
            { "Ruta de la nueva copia", "Destination file path" },
            { "Las rutas parten de la carpeta de instalación.", "Paths are relative to the installation folder." },
            { "El destinatario ejecutará este código con los permisos de la receta.", "This code runs on the recipient’s machine with the permissions set in the recipe." },
            { "Importar .ps1…", "Import .ps1…" },
            { "Script empaquetado · carpeta de trabajo en $env:OWN_INSTALL_DIR", "Packaged script · working directory: $env:OWN_INSTALL_DIR" },
            { "Script PowerShell (*.ps1)", "PowerShell script (*.ps1)" },
            { "Script demasiado grande.", "The script is too large." },
            { "Comprobar requisito", "Check requirement" },
            { "Descargar y verificar", "Download and verify" },
            { "Extraer ZIP", "Extract ZIP" },
            { "Copiar archivo", "Copy file" },
            { "Crear acceso directo", "Create shortcut" },
            { "PowerShell avanzado", "Advanced PowerShell" },
            { "Instalar mi aplicación", "Install my application" },
            { "Mi aplicación", "My application" },
            { "Mi equipo", "My team" },
            { "La receta supera los 16 MiB.", "The recipe exceeds 16 MiB." },
            { "Nombre de archivo o carpeta no válido: ", "Invalid file or folder name: " },
            { "Indica una ruta relativa a la carpeta de instalación.", "Enter a path relative to the installation folder." },
            { "Se necesita una URL HTTPS directa sin credenciales ni fragmento.", "Enter a direct HTTPS URL without credentials or a fragment." },
            { "El tipo de paso es desconocido.", "Unknown step type." },
            { "Escribe una etiqueta de paso de hasta 100 caracteres en una línea.", "Enter a single-line step name of up to 100 characters." },
            { "Selecciona un requisito compatible.", "Select a supported requirement." },
            { "Elige un archivo de una release de GitHub con etiqueta fija.", "Choose a GitHub release asset with a fixed tag." },
            { "El SHA-256 debe contener 64 dígitos hexadecimales.", "The SHA-256 must contain 64 hexadecimal digits." },
            { "Origen y destino deben ser distintos.", "Source and destination must be different." },
            { "El acceso directo debe terminar en .lnk.", "The shortcut name must end in .lnk." },
            { "Incluye un script PowerShell de hasta 256 Ki caracteres.", "Enter a PowerShell script of up to 256 Ki characters." },
            { "Formato de receta desconocido. Se requiere Format 1.", "Unknown recipe format. Format 1 is required." },
            { "Usa de uno a cuatro números de versión entre 0 y 65535.", "Enter one to four version numbers between 0 and 65535." },
            { "Incluye entre 1 y 100 pasos antes de exportar.", "Add between 1 and 100 steps before exporting." },
            { "El texto de Ver detalles admite hasta 8000 caracteres sin caracteres de control.", "View details text supports up to 8000 characters without control characters." },
            { "Cada imagen debe ocupar como máximo 4 MiB.", "Each image must be 4 MiB or smaller." },
            { "Para habilitar la reinstalación, usa únicamente comprobaciones y PowerShell avanzado preparado para repetirse.", "To enable reinstallation, use only requirement checks and PowerShell scripts that can safely run again." },
            { "El nombre del instalador debe terminar en .exe.", "The installer name must end in .exe." },
            { "Selecciona el ISCC.exe de tu instalación de Inno Setup.", "Select ISCC.exe from your Inno Setup installation." },
            { "El tema de instalador indicado en la receta es desconocido.", "The recipe specifies an unknown installer theme." },
            { "Título", "Title" },
            { "Aplicación", "Application" },
            { "Carpeta de instalación", "Installation folder" },
            { ": usa letras, números, espacios o signos . , ( ) ' & + - _.", ": use letters, numbers, spaces or the symbols . , ( ) ' & + - _." },
            { "Todavía no hay pasos.\r\nPulsa Añadir paso para definir la primera acción.", "No steps yet.\r\nSelect Add step to define the first action." },
        };

        static EditorLanguage()
        {
            try { Spanish = File.Exists(preference) && File.ReadAllText(preference).Trim() == "es"; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static void Select(bool spanish)
        {
            Spanish = spanish;
            Directory.CreateDirectory(Path.GetDirectoryName(preference));
            AtomicFile.Write(preference, temp => File.WriteAllText(temp, spanish ? "es" : "en"));
        }

        internal static string T(string key)
        {
            string value;
            return !Spanish && key != null && english.TryGetValue(key,out value) ? value : key;
        }

        internal static string Error(string message)
        {
            if (Spanish) return message;
            var step = Regex.Match(message, @"^Paso (\d+)\. (.*)$");
            if (step.Success) return "Step " + step.Groups[1].Value + ". " + Error(step.Groups[2].Value);
            const string invalid = "Nombre de archivo o carpeta no válido: ";
            if (message.StartsWith(invalid,StringComparison.Ordinal)) return T(invalid) + message.Substring(invalid.Length);
            int suffix = message.IndexOf(": usa letras",StringComparison.Ordinal);
            if (suffix >= 0) return T(message.Substring(0,suffix)) + T(message.Substring(suffix));
            return T(message);
        }

        internal static void Bind(string key, Action<string> setter, List<Action> updates)
        {
            if (key != null && english.ContainsKey(key)) updates.Add(() => setter(T(key)));
        }

        internal static void BindControls(Control parent, List<Action> updates)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is Label || c is ButtonBase) Bind(c.Text, v => c.Text = v, updates);
                Bind(c.AccessibleName, v => c.AccessibleName = v, updates);
                BindControls(c,updates);
            }
        }
    }
}
