using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OwnInstaller
{
    internal sealed partial class Editor : Form
    {
        Recipe recipe;
        string path;
        string compiler = Compiler.Detect();
        bool loading, dirty, busy;
        readonly Dictionary<string, TextBox> inputs = new Dictionary<string, TextBox>();
        readonly CheckBox admin = new CheckBox { Text = "Requiere administrador (UAC)", AutoSize = true };
        readonly CheckBox repair = new CheckBox { Text = "Permitir reinstalar si falta el registro de instalación", AutoSize = true };
        readonly ListView steps = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false, Dock = DockStyle.Fill, HeaderStyle = ColumnHeaderStyle.Nonclickable };
        readonly TextBox detail = View.Area(true);
        readonly TextBox recipientDetails = View.Area(false);
        readonly Label status = View.Text("", 9);
        readonly Label fileName = View.Text("Receta nueva", 11);
        readonly Label iconName = View.Text("", 9);
        readonly Label imageName = View.Text("", 9);
        readonly Dictionary<InstallerSkin,ThemeTile> skinChoices = new Dictionary<InstallerSkin,ThemeTile>();
        readonly List<Button> actionButtons = new List<Button>();
        ToolStripMenuItem samples;

        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var app = new Editor())
            {
                if (args.Length == 1) app.OpenFile(args[0], false);
                Application.Run(app);
            }
        }

        public Editor()
        {
            Icon = Icon.ExtractAssociatedIcon(typeof(Editor).Assembly.Location);
            Font = new Font("Segoe UI", 10); ForeColor = View.Ink; BackColor = Color.FromArgb(245, 247, 248);
            AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(800, 570); Size = new Size(Math.Min(1180, Screen.PrimaryScreen.WorkingArea.Width), Math.Min(800, Screen.PrimaryScreen.WorkingArea.Height));
            var menu = new MenuStrip { BackColor = Color.White };
            var file = new ToolStripMenuItem("&Archivo"); menu.Items.Add(file);
            MenuItem(file, "Nueva receta", Keys.Control | Keys.N, (s, e) => { if (CanLeave()) LoadRecipe(NewRecipe(), null); });
            MenuItem(file, "Abrir receta…", Keys.Control | Keys.O, (s, e) => Browse());
            MenuItem(file, "Guardar", Keys.Control | Keys.S, (s, e) => Save(false));
            MenuItem(file, "Guardar como…", Keys.Control | Keys.Shift | Keys.S, (s, e) => Save(true));
            samples = new ToolStripMenuItem("&Ejemplos"); menu.Items.Add(samples);
            string examples = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "recetas");
            if (Directory.Exists(examples))
                foreach (var f in Directory.GetFiles(examples, "*.json").OrderBy(f => f))
                    MenuItem(samples, Path.GetFileNameWithoutExtension(f), Keys.None, (s, e) => { if (CanLeave()) OpenFile(f, true); });
            samples.Enabled = samples.DropDownItems.Count > 0;
            menu.Items.Add("Compilador…", null, (s, e) => ChooseCompiler());
            MainMenuStrip = menu;

            BuildWorkspace(menu);
            EditorLanguage.BindControls(this, languageUpdates);
            foreach (ToolStripMenuItem item in menu.Items) BindMenu(item);
            foreach (ColumnHeader column in steps.Columns)
                EditorLanguage.Bind(column.Text, v => column.Text = v, languageUpdates);
            languageMenu.Alignment = ToolStripItemAlignment.Right;
            languageMenu.DropDownItems.Add("English", null, (s,e) => ChangeLanguage(false));
            languageMenu.DropDownItems.Add("Español", null, (s,e) => ChangeLanguage(true));
            menu.Items.Add(languageMenu);
            UpdateLanguage();
            FormClosing += (s, e) => { if (busy || !CanLeave()) e.Cancel = true; };
            LoadRecipe(NewRecipe(), null);
        }

        int activePage;
        readonly ToolStripMenuItem languageMenu = new ToolStripMenuItem();
        readonly List<Action> languageUpdates = new List<Action>();

        static Recipe NewRecipe()
        {
            var blank = Recipe.Blank();
            blank.Title = EditorLanguage.T(blank.Title);
            blank.App = EditorLanguage.T(blank.App);
            blank.Publisher = EditorLanguage.T(blank.Publisher);
            return blank;
        }

        void BindMenu(ToolStripMenuItem item)
        {
            EditorLanguage.Bind(item.Text, v => item.Text = v, languageUpdates);
            foreach (ToolStripMenuItem child in item.DropDownItems) BindMenu(child);
        }

        void ChangeLanguage(bool spanish)
        {
            try { EditorLanguage.Select(spanish); }
            catch (IOException ex) { View.Error(this, ex); }
            catch (UnauthorizedAccessException ex) { View.Error(this, ex); }
            UpdateLanguage();
        }

        void UpdateLanguage()
        {
            foreach (var update in languageUpdates) update();
            bool spanish = EditorLanguage.Spanish;
            languageMenu.Text = spanish ? "Español" : "English";
            languageMenu.AccessibleName = spanish ? "Idioma del editor" : "Editor language";
            ((ToolStripMenuItem)languageMenu.DropDownItems[0]).Checked = !spanish;
            ((ToolStripMenuItem)languageMenu.DropDownItems[1]).Checked = spanish;
            foreach (var pair in skinChoices)
                pair.Value.AccessibleName = (spanish ? "Tema " : "Theme ") + pair.Value.Text;
            pageTitle.Text = navigation[activePage].Text;
            UpdateCompiler();
            if (recipe != null)
            {
                Caption();
                ShowAssets();
                RefreshSteps(Selected);
                status.Text = "";
            }
        }

        static void MenuItem(ToolStripMenuItem parent, string text, Keys keys, EventHandler click)
        {
            parent.DropDownItems.Add(new ToolStripMenuItem(text, null, click) { ShortcutKeys = keys });
        }

        Control StepPanel()
        {
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White,
                Padding = new Padding(12), ColumnCount = 1, RowCount = 5, Margin = Padding.Empty };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); panel.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
            panel.Controls.Add(View.Text("Orden de ejecución", 12, true), 0, 0);
            steps.BorderStyle = BorderStyle.FixedSingle;
            ConfigureStepList();
            steps.Columns.Add("Orden", 72); steps.Columns.Add("Nombre", 250); steps.Columns.Add("Tipo", 180);
            steps.SizeChanged += (s, e) => steps.Columns[1].Width = Math.Max(95, steps.ClientSize.Width - 274);
            steps.SelectedIndexChanged += (s, e) => UpdateSelection();
            steps.DoubleClick += (s, e) => Edit(false);
            var stepContent = new Panel { Dock = DockStyle.Fill };
            stepContent.Controls.Add(steps); stepContent.Controls.Add(emptySteps);
            panel.Controls.Add(stepContent, 0, 1);
            var buttons = View.Row();
            buttons.Controls.Add(View.Button("Añadir paso", (s, e) => Edit(true), true));
            actionButtons.Add(View.Button("Editar", (s, e) => Edit(false)));
            actionButtons.Add(View.Button("Subir", (s, e) => MoveStep(-1)));
            actionButtons.Add(View.Button("Bajar", (s, e) => MoveStep(1)));
            actionButtons.Add(View.Button("Quitar", (s, e) => RemoveStep()));
            foreach (var b in actionButtons) buttons.Controls.Add(b);
            panel.Controls.Add(buttons, 0, 2);
            panel.Controls.Add(View.Text("Detalle del paso", 10, true), 0, 3);
            panel.Controls.Add(detail, 0, 4);
            return panel;
        }

        static Image Decode(string data)
        {
            if (string.IsNullOrEmpty(data)) return null;
            using (var stream = new MemoryStream(Convert.FromBase64String(data)))
            using (var image = Image.FromStream(stream)) return new Bitmap(image);
        }

        void PickAsset(bool icon)
        {
            using (var dlg = new OpenFileDialog { Filter = icon ? EditorLanguage.T("Icono de Windows") + "|*.ico" : EditorLanguage.T("Imágenes") + "|*.png;*.jpg;*.jpeg;*.bmp" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(dlg.FileName).Length > 4 * 1024 * 1024) throw new InvalidDataException(EditorLanguage.T("La imagen supera 4 MiB."));
                    var bytes = File.ReadAllBytes(dlg.FileName);
                    using (var input = new MemoryStream(bytes))
                    {
                        if (icon) { using (var test = new Icon(input)) {} }
                        else { using (var test = Image.FromStream(input)) {} }
                    }
                    SetAsset(icon, Convert.ToBase64String(bytes));
                }
                catch (Exception ex) { View.Error(this, ex); }
            }
        }

        void SetAsset(bool icon, string value)
        {
            if (icon) recipe.Icon = value; else recipe.Image = value;
            ShowAssets(); Changed();
        }

        void ShowAssets()
        {
            banner.SetIcon(recipe.Icon);
            iconName.Text = string.IsNullOrEmpty(recipe.Icon) ? EditorLanguage.T("Icono de Inno Setup") : EditorLanguage.T("Icono personalizado incluido");
            var skin = InstallerSkin.Find(recipe.Skin);
            imageName.Text = string.IsNullOrEmpty(recipe.Image)
                ? (skin.Id == "classic" ? EditorLanguage.T("Imagen de Inno Setup") : EditorLanguage.T("Ilustración del tema ") + EditorLanguage.T(skin.Name))
                : EditorLanguage.T("Imagen propia. Quitar para usar la del tema.");
            welcomeSample.SetTheme(skin,skinChoices[skin].Sample,recipe);
            removeIcon.Enabled = !string.IsNullOrEmpty(recipe.Icon);
            removeImage.Enabled = !string.IsNullOrEmpty(recipe.Image);
        }

        void LoadRecipe(Recipe next, string filename)
        {
            // Validate image data before replacing an open project.
            using (var image = Decode(next.Image)) {}
            if (!string.IsNullOrEmpty(next.Icon))
                using (var stream = new MemoryStream(Convert.FromBase64String(next.Icon)))
                using (var icon = new Icon(stream)) {}
            loading = true;
            try
            {
                recipe = next; path = filename; dirty = false;
                skinChoices[InstallerSkin.Find(recipe.Skin)].Checked = true;
                inputs["Title"].Text = recipe.Title; inputs["App"].Text = recipe.App; inputs["Exe"].Text = recipe.Exe;
                inputs["InstallFolder"].Text = recipe.InstallFolder ?? "";
                inputs["Version"].Text = recipe.Version; inputs["Publisher"].Text = recipe.Publisher; admin.Checked = recipe.Admin;
                repair.Checked = recipe.AllowRepair;
                recipientDetails.Text = View.WindowsLines(recipe.Details ?? "");
                ShowAssets(); RefreshSteps(0); Caption();
                status.Text = recipe.Steps.Count == 0 ? EditorLanguage.T("Añade un paso o abre una receta en Ejemplos.") : EditorLanguage.T("Receta cargada.");
            }
            finally { loading = false; }
        }

        void Pull()
        {
            recipe.Title = inputs["Title"].Text; recipe.App = inputs["App"].Text; recipe.Exe = inputs["Exe"].Text;
            recipe.InstallFolder = inputs["InstallFolder"].Text.Trim();
            recipe.Version = inputs["Version"].Text; recipe.Publisher = inputs["Publisher"].Text; recipe.Admin = admin.Checked;
            recipe.AllowRepair = repair.Checked;
            recipe.Details = recipientDetails.Text;
        }

        void Caption()
        {
            fileName.Text = (path == null ? EditorLanguage.T("Receta nueva") : Path.GetFileName(path)) + (dirty ? EditorLanguage.T("  •  Sin guardar") : "");
            Text = fileName.Text + " | Own-Installer";
            banner.Title = inputs["App"].Text;
            welcomeSample.AppName = inputs["App"].Text;
            welcomeSample.WindowTitle = inputs["Title"].Text;
            welcomeSample.Admin = admin.Checked;
            welcomeSample.HasDetails = !string.IsNullOrWhiteSpace(recipientDetails.Text);
            welcomeSample.HasScript = recipe.Steps.Any(step => step.Kind == "powershell");
            welcomeSample.Invalidate();
            banner.Metadata = inputs["Exe"].Text + EditorLanguage.T("   ·   Versión ") + inputs["Version"].Text + "   ·   " + recipe.Steps.Count + (recipe.Steps.Count == 1 ? EditorLanguage.T(" paso") : EditorLanguage.T(" pasos"));
            banner.Invalidate();
        }
        void Changed() { if (!loading) { dirty = true; Caption(); status.Text = ""; } }

        int Selected { get { return steps.SelectedIndices.Count == 0 ? -1 : steps.SelectedIndices[0]; } }

        void RefreshSteps(int select)
        {
            steps.BeginUpdate(); steps.Items.Clear();
            for (int i = 0; i < recipe.Steps.Count; i++)
            {
                Step s = recipe.Steps[i]; steps.Items.Add(new ListViewItem(new [] { (i + 1).ToString(), s.Label, EditorLanguage.T(Rules.Types[s.Kind]) }));
            }
            steps.EndUpdate();
            emptySteps.Visible = recipe.Steps.Count == 0;
            if (emptySteps.Visible) emptySteps.BringToFront();
            if (select >= 0 && select < steps.Items.Count) { steps.Items[select].Selected = true; steps.Items[select].EnsureVisible(); }
            UpdateSelection();
        }

        void UpdateSelection()
        {
            int i = Selected;
            bool script = i >= 0 && recipe.Steps[i].Kind == "powershell";
            detail.BackColor = script ? Color.FromArgb(26,42,50) : Color.FromArgb(246,249,248);
            detail.ForeColor = script ? Color.FromArgb(201,238,222) : View.Ink;
            detail.Text = i < 0 ? "" : View.WindowsLines(Generation.Describe(recipe.Steps[i], EditorLanguage.T("Destino: ")));
            actionButtons[0].Enabled = actionButtons[3].Enabled = i >= 0;
            actionButtons[1].Enabled = i > 0; actionButtons[2].Enabled = i >= 0 && i < steps.Items.Count - 1;
        }

        void Edit(bool add)
        {
            int i = Selected;
            if (!add && i < 0) return;
            using (var dialog = new StepDialog(add ? null : recipe.Steps[i]))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (add) { i = recipe.Steps.Count; recipe.Steps.Add(dialog.Value); } else recipe.Steps[i] = dialog.Value;
                RefreshSteps(i); Changed();
            }
        }
        void MoveStep(int offset)
        {
            int i = Selected, next = i + offset;
            if (i < 0 || next < 0 || next >= recipe.Steps.Count) return;
            var step = recipe.Steps[i]; recipe.Steps.RemoveAt(i); recipe.Steps.Insert(next, step); RefreshSteps(next); Changed();
        }
        void RemoveStep()
        {
            int i = Selected;
            if (i < 0 || MessageBox.Show(this, EditorLanguage.T("¿Quitar «") + recipe.Steps[i].Label + EditorLanguage.T("»?"), EditorLanguage.T("Quitar paso"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            recipe.Steps.RemoveAt(i); RefreshSteps(Math.Min(i, recipe.Steps.Count - 1)); Changed();
        }

        bool CanLeave()
        {
            if (!dirty) return true;
            var choice = MessageBox.Show(this, EditorLanguage.T("¿Guardar los cambios en la receta?"), EditorLanguage.T("Receta modificada"), MessageBoxButtons.YesNoCancel);
            return choice == DialogResult.No || (choice == DialogResult.Yes && Save(false));
        }

        void OpenFile(string file, bool template)
        {
            try
            {
                LoadRecipe(ProjectFile.Read(file), template ? null : file);
                if (template) status.Text = EditorLanguage.T("Copia de ejemplo lista para editar.");
            }
            catch (Exception ex) { View.Error(this, ex); }
        }
        void Browse()
        {
            if (!CanLeave()) return;
            using (var dlg = new OpenFileDialog { Filter = EditorLanguage.T("Receta de Own-Installer (*.json)") + "|*.json" })
                if (dlg.ShowDialog(this) == DialogResult.OK) OpenFile(dlg.FileName, false);
        }
        bool Save(bool choose)
        {
            try
            {
                Pull(); Rules.Validate(recipe, true);
                string target = path;
                if (choose || target == null)
                    using (var dlg = new SaveFileDialog { Filter = EditorLanguage.T("Receta de Own-Installer") + "|*.json", DefaultExt = "json", FileName = recipe.App + ".json" })
                    {
                        if (dlg.ShowDialog(this) != DialogResult.OK) return false; target = dlg.FileName;
                    }
                ProjectFile.Save(target, recipe); path = target; dirty = false; Caption(); status.Text = EditorLanguage.T("Receta guardada."); return true;
            }
            catch (Exception ex) { View.Error(this, ex); return false; }
        }

        bool ChooseCompiler()
        {
            using (var dlg = new OpenFileDialog { Filter = EditorLanguage.T("Compilador de Inno Setup") + "|ISCC.exe", Title = EditorLanguage.T("Seleccionar ISCC.exe"), FileName = compiler })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                compiler = dlg.FileName; UpdateCompiler(); status.Text = EditorLanguage.T("Compilador seleccionado."); return true;
            }
        }

        async Task Export()
        {
            try
            {
                Pull(); Rules.Validate(recipe);
                if (!File.Exists(compiler) && !ChooseCompiler()) return;
                using (var dialog = new SaveFileDialog { Title = EditorLanguage.T("Generar instalador"), Filter = EditorLanguage.T("Instalador de Windows") + "|*.exe",
                    DefaultExt = "exe", FileName = recipe.Exe, OverwritePrompt = true })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    string target = dialog.FileName;
                    if (string.Equals(target, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(target, compiler, StringComparison.OrdinalIgnoreCase))
                        throw new IOException(EditorLanguage.T("Elige otro destino para conservar las herramientas de creación."));
                    Rules.ExeName(Path.GetFileName(target));
                    inputs["Exe"].Text = Path.GetFileName(target);
                    Pull();
                    busy = true; Enabled = false; UseWaitCursor = true; status.Text = EditorLanguage.T("Compilando con Inno Setup…");
                    await Task.Run(() => Compiler.Build(recipe, compiler, target, s => {}));
                    status.Text = EditorLanguage.T("Generado: ") + recipe.Exe;
                    MessageBox.Show(this, target, EditorLanguage.T("Instalador generado"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex) { status.Text = EditorLanguage.T("No se pudo generar el instalador."); View.Error(this, ex); }
            finally { busy = false; Enabled = true; UseWaitCursor = false; }
        }

        void PreviewDetails(Form parent)
        {
            using (var dialog = new Form { Text = EditorLanguage.T("Ver detalles · Vista previa"), Font = Font, Size = new Size(535, 330),
                MinimumSize = new Size(370, 220), StartPosition = FormStartPosition.CenterParent })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var text = View.Area(true);
                text.Font = new Font("Segoe UI", 10); text.WordWrap = true; text.ScrollBars = ScrollBars.Vertical;
                text.Text = View.WindowsLines(recipe.Details);
                layout.Controls.Add(text, 0, 0);
                layout.Controls.Add(View.Button(EditorLanguage.T("Cerrar"), (s, e) => dialog.Close()), 0, 1);
                dialog.Controls.Add(layout);
                dialog.ShowDialog(parent);
            }
        }

        void Preview()
        {
            try
            {
                Pull(); Rules.Validate(recipe);
                using (var window = new Form { Text = EditorLanguage.T("Vista previa · ") + recipe.Title, Font = Font, Size = new Size(780, 550),
                    MinimumSize = new Size(570, 420), StartPosition = FormStartPosition.CenterParent, BackColor = Color.White })
                using (var picture = Generation.WelcomeArt(recipe))
                {
                    var skin = InstallerSkin.Find(recipe.Skin);
                    var background = ColorTranslator.FromHtml(skin.Background);
                    var foreground = ColorTranslator.FromHtml(skin.Ink);
                    var accent = ColorTranslator.FromHtml(skin.Accent);
                    window.BackColor = background;
                    var box = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 5 };
                    box.RowStyles.Add(new RowStyle(SizeType.AutoSize)); box.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    box.RowStyles.Add(new RowStyle(SizeType.Percent, 48)); box.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
                    box.RowStyles.Add(new RowStyle(SizeType.AutoSize)); window.Controls.Add(box);
                    var title = View.Text(recipe.Title, 17, true);
                    if (skin.Id != "classic") title.Font = new Font(skin.HeadingFont, 17, FontStyle.Bold);
                    title.ForeColor = skin.Id == "classic" ? foreground : accent;
                    box.Controls.Add(title, 0, 0);
                    var info = View.Text(recipe.App + " " + recipe.Version + "  ·  " + recipe.Publisher + Environment.NewLine +
                        recipe.Exe + "  ·  " + (recipe.Admin ? EditorLanguage.T("Requiere administrador") : EditorLanguage.T("Usuario actual")) + Environment.NewLine +
                        EditorLanguage.T("Carpeta predeterminada: ") + Rules.FolderName(recipe) + EditorLanguage.T("  ·  Tema: ") + EditorLanguage.T(skin.Name));
                    info.ForeColor = foreground; box.Controls.Add(info, 0, 1);
                    var list = new ListBox { Dock = DockStyle.Fill }; var content = View.Area(true);
                    if (skin.Id != "classic")
                    {
                        list.BackColor = content.BackColor = background;
                        list.ForeColor = content.ForeColor = foreground;
                    }
                    foreach (var s in recipe.Steps) list.Items.Add((list.Items.Count + 1) + ". " + s.Label + " [" + EditorLanguage.T(Rules.Types[s.Kind]) + "]");
                    list.SelectedIndexChanged += (s, e) => content.Text = View.WindowsLines(Generation.Describe(recipe.Steps[list.SelectedIndex], EditorLanguage.T("Destino: ")));
                    list.SelectedIndex = 0; box.Controls.Add(list, 0, 2); box.Controls.Add(content, 0, 3);
                    var previewActions = View.Row();
                    if (!string.IsNullOrWhiteSpace(recipe.Details))
                        previewActions.Controls.Add(View.Button(EditorLanguage.T("Ver detalles"), (s, e) => PreviewDetails(window)));
                    previewActions.Controls.Add(View.Button(EditorLanguage.T("Cerrar vista previa"), (s, e) => window.Close()));
                    box.Controls.Add(previewActions, 0, 4);
                    if (picture != null) window.Controls.Add(new PictureBox { Dock = DockStyle.Left, Width = 140, SizeMode = PictureBoxSizeMode.Zoom, Image = picture });
                    if (!string.IsNullOrEmpty(recipe.Icon))
                        using (var stream = new MemoryStream(Convert.FromBase64String(recipe.Icon))) window.Icon = new Icon(stream);
                    window.ShowDialog(this);
                }
            }
            catch (Exception ex) { View.Error(this, ex); }
        }
    }
}
