using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OwnInstaller
{
    internal sealed class Editor : Form
    {
        Recipe recipe;
        string path;
        string compiler = Compiler.Detect();
        bool loading, dirty, busy;
        readonly Dictionary<string, TextBox> inputs = new Dictionary<string, TextBox>();
        readonly CheckBox admin = new CheckBox { Text = "Requiere administrador (UAC)", AutoSize = true };
        readonly CheckBox repair = new CheckBox { Text = "Permitir reinstalar si falta la baliza", AutoSize = true };
        readonly ListView steps = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false, Dock = DockStyle.Fill, HeaderStyle = ColumnHeaderStyle.Nonclickable };
        readonly TextBox detail = View.Area(true);
        readonly TextBox recipientDetails = View.Area(false);
        readonly Label status = View.Text("", 9);
        readonly Label fileName = View.Text("Receta nueva", 11);
        readonly Label iconName = View.Text("", 9);
        readonly Label imageName = View.Text("", 9);
        readonly ComboBox skinPicker = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly PictureBox art = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, BackColor = Color.WhiteSmoke };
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
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 10); ForeColor = View.Ink; BackColor = Color.FromArgb(245, 247, 248);
            AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1080, 735); MinimumSize = new Size(860, 620);
            var menu = new MenuStrip { BackColor = Color.White };
            var file = new ToolStripMenuItem("&Archivo"); menu.Items.Add(file);
            MenuItem(file, "Nueva receta", Keys.Control | Keys.N, (s, e) => { if (CanLeave()) LoadRecipe(Recipe.Blank(), null); });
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

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(15, 8, 15, 10) };
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var header = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 1, 0, 7) };
            header.Controls.Add(View.Text("Own-Installer", 19, true));
            fileName.Margin = new Padding(16, 15, 3, 0); fileName.ForeColor = View.Muted; header.Controls.Add(fileName);
            body.Controls.Add(header, 0, 0);
            var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36)); columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6), Margin = new Padding(0, 0, 10, 0) };
            var identity = new TabPage("Identidad") { BackColor = Color.White, AutoScroll = true };
            var appearance = new TabPage("Aspecto") { BackColor = Color.White };
            var texts = new TabPage("Textos") { BackColor = Color.White };
            tabs.TabPages.Add(identity); tabs.TabPages.Add(appearance); tabs.TabPages.Add(texts);
            var textPanel = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Padding = new Padding(12) };
            textPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            textPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            textPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            textPanel.Controls.Add(View.Text("Texto de Ver detalles", 11, true), 0, 0);
            textPanel.Controls.Add(View.Text("Opcional. Si lo dejas vacío, el instalador no mostrará el botón.", 9), 0, 1);
            recipientDetails.MaxLength = 8000;
            recipientDetails.Font = new Font("Segoe UI", 10);
            recipientDetails.WordWrap = true; recipientDetails.ScrollBars = ScrollBars.Vertical;
            recipientDetails.TextChanged += (s, e) => Changed();
            textPanel.Controls.Add(recipientDetails, 0, 2);
            texts.Controls.Add(textPanel);
            var form = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12) };
            identity.Controls.Add(form);
            Input(form, "Title", "Título de la ventana"); Input(form, "App", "Nombre de la aplicación");
            Input(form, "InstallFolder", "Carpeta de instalación (opcional)");
            form.Controls.Add(View.Text("En blanco: usa el nombre de la aplicación.", 9));
            Input(form, "Exe", "Nombre del instalador (.exe)"); Input(form, "Version", "Versión"); Input(form, "Publisher", "Editor");
            admin.Margin = new Padding(3, 14, 3, 5); admin.CheckedChanged += (s, e) => Changed(); form.Controls.Add(admin);
            repair.Margin = new Padding(3, 5, 3, 4); repair.CheckedChanged += (s, e) => Changed(); form.Controls.Add(repair);
            form.Controls.Add(View.Text("Solo PowerShell preparado para repetirse.", 9));
            Appearance(appearance); columns.Controls.Add(tabs, 0, 0); columns.Controls.Add(StepPanel(), 1, 0);
            body.Controls.Add(columns, 0, 1);

            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Padding = new Padding(0, 7, 0, 0) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            status.Anchor = AnchorStyles.Left; status.AutoEllipsis = true; status.MaximumSize = new Size(460, 45);
            footer.Controls.Add(status, 0, 0);
            var actions = View.Row();
            actions.WrapContents = false;
            actions.Controls.Add(View.Button("Guardar receta", (s, e) => Save(false)));
            actions.Controls.Add(View.Button("Vista previa", (s, e) => Preview()));
            actions.Controls.Add(View.Button("Generar EXE…", async (s, e) => await Export(), true));
            footer.Controls.Add(actions, 1, 0); body.Controls.Add(footer, 0, 2);
            Controls.Add(body); Controls.Add(menu);
            FormClosing += (s, e) => { if (busy || !CanLeave()) e.Cancel = true; };
            LoadRecipe(Recipe.Blank(), null);
        }

        static void MenuItem(ToolStripMenuItem parent, string text, Keys keys, EventHandler click)
        {
            parent.DropDownItems.Add(new ToolStripMenuItem(text, null, click) { ShortcutKeys = keys });
        }

        void Input(TableLayoutPanel form, string key, string title)
        {
            form.Controls.Add(View.Text(title));
            var input = new TextBox { Dock = DockStyle.Top, MaxLength = 100 };
            input.TextChanged += (s, e) => Changed(); inputs[key] = input; form.Controls.Add(input);
        }

        void Appearance(TabPage tab)
        {
            var box = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 9 };
            for (int i = 0; i < 8; i++) box.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            box.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); tab.Controls.Add(box);
            box.Controls.Add(View.Text("Tema del instalador", 11, true), 0, 0);
            skinPicker.AccessibleName = "Tema del instalador";
            skinPicker.Items.AddRange(InstallerSkin.All);
            box.Controls.Add(skinPicker, 0, 1);
            skinPicker.SelectedIndexChanged += (sender, args) => {
                var skin = skinPicker.SelectedItem as InstallerSkin;
                if (loading || skin == null) return;
                recipe.Skin = skin.Id;
                ShowAssets(); Changed();
            };
            for (int i = 0; i < 2; i++)
            {
                bool icon = i == 0;
                box.Controls.Add(View.Text(icon ? "Icono del EXE" : "Imagen de bienvenida", 11, true), 0, i * 3 + 2);
                box.Controls.Add(icon ? iconName : imageName, 0, i * 3 + 3);
                var buttons = View.Row();
                buttons.Controls.Add(View.Button("Elegir…", (s, e) => PickAsset(icon)));
                buttons.Controls.Add(View.Button("Quitar", (s, e) => SetAsset(icon, null)));
                box.Controls.Add(buttons, 0, i * 3 + 4);
            }
            box.Controls.Add(art, 0, 8);
        }

        Control StepPanel()
        {
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White,
                Padding = new Padding(12), ColumnCount = 1, RowCount = 5, Margin = Padding.Empty };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); panel.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
            panel.Controls.Add(View.Text("Pasos de instalación", 13, true), 0, 0);
            steps.Columns.Add("Orden", 56); steps.Columns.Add("Nombre", 250); steps.Columns.Add("Tipo", 145);
            steps.SizeChanged += (s, e) => steps.Columns[1].Width = Math.Max(95, steps.ClientSize.Width - 222);
            steps.SelectedIndexChanged += (s, e) => UpdateSelection();
            steps.DoubleClick += (s, e) => Edit(false);
            panel.Controls.Add(steps, 0, 1);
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
            using (var dlg = new OpenFileDialog { Filter = icon ? "Icono de Windows|*.ico" : "Imágenes|*.png;*.jpg;*.jpeg;*.bmp" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(dlg.FileName).Length > 4 * 1024 * 1024) throw new InvalidDataException("La imagen supera 4 MiB.");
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
            iconName.Text = string.IsNullOrEmpty(recipe.Icon) ? "Icono de Inno Setup" : "Icono personalizado incluido";
            var skin = InstallerSkin.Find(recipe.Skin);
            imageName.Text = string.IsNullOrEmpty(recipe.Image)
                ? (skin.Id == "classic" ? "Imagen de Inno Setup" : "Ilustración del tema " + skin.Name)
                : "Imagen propia. Quitar para usar la del tema.";
            art.BackColor = ColorTranslator.FromHtml(skin.Background);
            Image previous = art.Image; art.Image = Generation.WelcomeArt(recipe); if (previous != null) previous.Dispose();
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
                skinPicker.SelectedItem = InstallerSkin.Find(recipe.Skin);
                inputs["Title"].Text = recipe.Title; inputs["App"].Text = recipe.App; inputs["Exe"].Text = recipe.Exe;
                inputs["InstallFolder"].Text = recipe.InstallFolder ?? "";
                inputs["Version"].Text = recipe.Version; inputs["Publisher"].Text = recipe.Publisher; admin.Checked = recipe.Admin;
                repair.Checked = recipe.AllowRepair;
                recipientDetails.Text = View.WindowsLines(recipe.Details ?? "");
                ShowAssets(); RefreshSteps(0); Caption();
                status.Text = recipe.Steps.Count == 0 ? "Añade un paso o abre una receta en Ejemplos." : "Receta cargada.";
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
            fileName.Text = (path == null ? "Receta nueva" : Path.GetFileName(path)) + (dirty ? "  •  Sin guardar" : "");
            Text = fileName.Text + " | Own-Installer";
        }
        void Changed() { if (!loading) { dirty = true; Caption(); status.Text = ""; } }

        int Selected { get { return steps.SelectedIndices.Count == 0 ? -1 : steps.SelectedIndices[0]; } }

        void RefreshSteps(int select)
        {
            steps.BeginUpdate(); steps.Items.Clear();
            for (int i = 0; i < recipe.Steps.Count; i++)
            {
                Step s = recipe.Steps[i]; steps.Items.Add(new ListViewItem(new [] { (i + 1).ToString(), s.Label, Rules.Types[s.Kind] }));
            }
            steps.EndUpdate();
            if (select >= 0 && select < steps.Items.Count) { steps.Items[select].Selected = true; steps.Items[select].EnsureVisible(); }
            UpdateSelection();
        }

        void UpdateSelection()
        {
            int i = Selected;
            detail.Text = i < 0 ? "" : View.WindowsLines(Generation.Describe(recipe.Steps[i]));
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
            if (i < 0 || MessageBox.Show(this, "¿Quitar «" + recipe.Steps[i].Label + "»?", "Quitar paso",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            recipe.Steps.RemoveAt(i); RefreshSteps(Math.Min(i, recipe.Steps.Count - 1)); Changed();
        }

        bool CanLeave()
        {
            if (!dirty) return true;
            var choice = MessageBox.Show(this, "¿Guardar los cambios en la receta?", "Receta modificada", MessageBoxButtons.YesNoCancel);
            return choice == DialogResult.No || (choice == DialogResult.Yes && Save(false));
        }

        void OpenFile(string file, bool template)
        {
            try
            {
                LoadRecipe(ProjectFile.Read(file), template ? null : file);
                if (template) status.Text = "Copia de ejemplo lista para editar.";
            }
            catch (Exception ex) { View.Error(this, ex); }
        }
        void Browse()
        {
            if (!CanLeave()) return;
            using (var dlg = new OpenFileDialog { Filter = "Receta de Own-Installer (*.json)|*.json" })
                if (dlg.ShowDialog(this) == DialogResult.OK) OpenFile(dlg.FileName, false);
        }
        bool Save(bool choose)
        {
            try
            {
                Pull(); Rules.Validate(recipe, true);
                string target = path;
                if (choose || target == null)
                    using (var dlg = new SaveFileDialog { Filter = "Receta de Own-Installer|*.json", DefaultExt = "json", FileName = recipe.App + ".json" })
                    {
                        if (dlg.ShowDialog(this) != DialogResult.OK) return false; target = dlg.FileName;
                    }
                ProjectFile.Save(target, recipe); path = target; dirty = false; Caption(); status.Text = "Receta guardada."; return true;
            }
            catch (Exception ex) { View.Error(this, ex); return false; }
        }

        bool ChooseCompiler()
        {
            using (var dlg = new OpenFileDialog { Filter = "Compilador de Inno Setup|ISCC.exe", Title = "Seleccionar ISCC.exe", FileName = compiler })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                compiler = dlg.FileName; status.Text = "Compilador seleccionado."; return true;
            }
        }

        async Task Export()
        {
            try
            {
                Pull(); Rules.Validate(recipe);
                if (!File.Exists(compiler) && !ChooseCompiler()) return;
                using (var dialog = new SaveFileDialog { Title = "Generar instalador", Filter = "Instalador de Windows|*.exe",
                    DefaultExt = "exe", FileName = recipe.Exe, OverwritePrompt = true })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    string target = dialog.FileName;
                    if (string.Equals(target, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(target, compiler, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Elige otro destino para conservar las herramientas de creación.");
                    Rules.ExeName(Path.GetFileName(target));
                    inputs["Exe"].Text = Path.GetFileName(target);
                    Pull();
                    busy = true; Enabled = false; UseWaitCursor = true; status.Text = "Compilando con Inno Setup…";
                    await Task.Run(() => Compiler.Build(recipe, compiler, target, s => {}));
                    status.Text = "Generado: " + recipe.Exe;
                    MessageBox.Show(this, target, "Instalador generado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex) { status.Text = "No se pudo generar el instalador."; View.Error(this, ex); }
            finally { busy = false; Enabled = true; UseWaitCursor = false; }
        }

        void PreviewDetails(Form parent)
        {
            using (var dialog = new Form { Text = "Ver detalles · Vista previa", Font = Font, Size = new Size(535, 330),
                MinimumSize = new Size(370, 220), StartPosition = FormStartPosition.CenterParent })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var text = View.Area(true);
                text.Font = new Font("Segoe UI", 10); text.WordWrap = true; text.ScrollBars = ScrollBars.Vertical;
                text.Text = View.WindowsLines(recipe.Details);
                layout.Controls.Add(text, 0, 0);
                layout.Controls.Add(View.Button("Cerrar", (s, e) => dialog.Close()), 0, 1);
                dialog.Controls.Add(layout);
                dialog.ShowDialog(parent);
            }
        }

        void Preview()
        {
            try
            {
                Pull(); Rules.Validate(recipe);
                using (var window = new Form { Text = "Vista previa · " + recipe.Title, Font = Font, Size = new Size(780, 550),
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
                        recipe.Exe + "  ·  " + (recipe.Admin ? "Requiere administrador" : "Usuario actual") + Environment.NewLine +
                        "Carpeta predeterminada: " + Rules.FolderName(recipe) + "  ·  Tema: " + skin.Name);
                    info.ForeColor = foreground; box.Controls.Add(info, 0, 1);
                    var list = new ListBox { Dock = DockStyle.Fill }; var content = View.Area(true);
                    if (skin.Id != "classic")
                    {
                        list.BackColor = content.BackColor = background;
                        list.ForeColor = content.ForeColor = foreground;
                    }
                    foreach (var s in recipe.Steps) list.Items.Add((list.Items.Count + 1) + ". " + s.Label + " [" + Rules.Types[s.Kind] + "]");
                    list.SelectedIndexChanged += (s, e) => content.Text = View.WindowsLines(Generation.Describe(recipe.Steps[list.SelectedIndex]));
                    list.SelectedIndex = 0; box.Controls.Add(list, 0, 2); box.Controls.Add(content, 0, 3);
                    var previewActions = View.Row();
                    if (!string.IsNullOrWhiteSpace(recipe.Details))
                        previewActions.Controls.Add(View.Button("Ver detalles", (s, e) => PreviewDetails(window)));
                    previewActions.Controls.Add(View.Button("Cerrar vista previa", (s, e) => window.Close()));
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
