using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace OwnInstaller
{
    internal static class View
    {
        public static readonly Color Ink = Color.FromArgb(29, 42, 57);
        public static readonly Color Muted = Color.FromArgb(74, 91, 108);
        public static readonly Color Accent = Color.FromArgb(25, 99, 112);
        public static Label Text(string text, int size = 10, bool bold = false)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Ink, Margin = new Padding(3, 5, 3, 4),
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular) };
        }

        public static Button Button(string text, EventHandler click, bool primary = false)
        {
            var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 3, 8, 3), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Ink };
            b.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(195, 205, 211);
            b.Click += click;
            return b;
        }

        public static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
        }

        public static TextBox Area(bool readOnly)
        {
            return new TextBox { Multiline = true, ReadOnly = readOnly, Dock = DockStyle.Fill,
                ScrollBars = readOnly ? ScrollBars.Vertical : ScrollBars.Both, WordWrap = readOnly, AcceptsReturn = true, BackColor = Color.White,
                Font = new Font("Consolas", 10), ForeColor = Ink };
        }

        public static void Error(IWin32Window owner, Exception ex)
        {
            MessageBox.Show(owner, ex.Message, "Own-Installer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        public static string WindowsLines(string value)
        {
            return (value ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        }
    }

    internal sealed class StepDialog : Form
    {
        readonly ComboBox kind = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly TextBox label = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
        readonly TableLayoutPanel fields = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, AutoScroll = true };
        readonly Dictionary<string, TextBox> boxes = new Dictionary<string, TextBox>();
        readonly ComboBox requirement = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
        readonly string[] kinds = Rules.Types.Keys.ToArray();
        public Step Value { get; private set; }

        public StepDialog(Step current)
        {
            Text = current == null ? "Añadir paso" : "Editar paso";
            Font = new Font("Segoe UI", 10); BackColor = Color.White; ForeColor = View.Ink;
            StartPosition = FormStartPosition.CenterParent; MinimumSize = new Size(530, 500); Size = new Size(650, 575);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 6 };
            for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            layout.Controls.Add(View.Text("Tipo de paso"), 0, 0); layout.Controls.Add(kind, 0, 1);
            layout.Controls.Add(View.Text("Nombre que verá el destinatario"), 0, 2); layout.Controls.Add(label, 0, 3);
            layout.Controls.Add(fields, 0, 4);
            var buttons = View.Row(); buttons.FlowDirection = FlowDirection.RightToLeft;
            var save = View.Button("Guardar paso", (s, e) => Save(), true);
            var cancel = View.Button("Cancelar", (s, e) => Close()); cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(save); buttons.Controls.Add(cancel); CancelButton = cancel;
            layout.Controls.Add(buttons, 0, 5);
            requirement.Items.AddRange(new [] { "Windows x64 (AMD64)", ".NET Framework 4.8" });
            requirement.SelectedIndex = current != null && current.Requirement == "net48" ? 1 : 0;
            foreach (var k in kinds) kind.Items.Add(Rules.Types[k]);
            kind.SelectedIndexChanged += (s, e) => ShowFields();
            kind.SelectedIndex = current == null ? 0 : Array.IndexOf(kinds, current.Kind);
            if (current != null)
            {
                label.Text = current.Label;
                var values = new Dictionary<string, string> { {"Url", current.Url}, {"Sha256", current.Sha256},
                    {"Source", current.Source}, {"Target", current.Target}, {"Script", View.WindowsLines(current.Script)} };
                foreach (var item in values) if (boxes.ContainsKey(item.Key)) boxes[item.Key].Text = item.Value ?? "";
            }
        }

        void Line(Control control, bool fill = false)
        {
            int row = fields.RowCount++;
            fields.RowStyles.Add(new RowStyle(fill ? SizeType.Percent : SizeType.AutoSize, fill ? 100 : 0));
            fields.Controls.Add(control, 0, row);
        }

        void Field(string key, string title, bool multi = false)
        {
            Line(View.Text(title));
            TextBox box;
            if (!boxes.TryGetValue(key, out box))
            {
                box = multi ? View.Area(false) : new TextBox { Dock = DockStyle.Top };
                if (multi) box.MaxLength = 256 * 1024;
                boxes.Add(key, box);
            }
            Line(box, multi);
        }

        void ShowFields()
        {
            fields.SuspendLayout();
            fields.Controls.Clear(); fields.RowStyles.Clear(); fields.RowCount = 0;
            string k = kinds[kind.SelectedIndex];
            switch (k)
            {
                case "require": Line(View.Text("Requisito del sistema")); Line(requirement); break;
                case "download":
                    Field("Url", "URL HTTPS del archivo");
                    Field("Sha256", "SHA-256 publicado por el proveedor");
                    Field("Target", "Guardar como (ruta relativa)"); break;
                case "unzip": case "copy": case "shortcut":
                    Field("Source", "Archivo de origen (ruta relativa)");
                    Field("Target", k == "unzip" ? "Extraer en una carpeta nueva" : k == "shortcut" ? "Ruta del acceso directo (.lnk)" : "Ruta de la nueva copia");
                    Line(View.Text("Las rutas parten de la carpeta de instalación.", 9)); break;
                case "powershell":
                    Line(View.Text("El destinatario ejecutará este código con los permisos de la receta.", 9));
                    Line(View.Button("Importar .ps1…", (s, e) => ImportScript()));
                    Field("Script", "Script empaquetado · carpeta de trabajo en $env:OWN_INSTALL_DIR", true); break;
            }
            fields.ResumeLayout();
        }

        void ImportScript()
        {
            using (var d = new OpenFileDialog { Filter = "Script PowerShell (*.ps1)|*.ps1" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(d.FileName).Length > 1024 * 1024) throw new InvalidDataException("Script demasiado grande.");
                    boxes["Script"].Text = View.WindowsLines(File.ReadAllText(d.FileName));
                }
                catch (Exception ex) { View.Error(this, ex); }
            }
        }

        string Get(string field) { return boxes[field].Text.Trim(); }

        void Save()
        {
            try
            {
                var value = new Step { Kind = kinds[kind.SelectedIndex], Label = label.Text.Trim() };
                switch (value.Kind)
                {
                    case "require": value.Requirement = requirement.SelectedIndex == 0 ? "x64" : "net48"; break;
                    case "download": value.Url = Get("Url"); value.Sha256 = Get("Sha256"); value.Target = Get("Target"); break;
                    case "powershell": value.Script = boxes["Script"].Text; break;
                    default: value.Source = Get("Source"); value.Target = Get("Target"); break;
                }
                Rules.ValidateStep(value); Value = value; DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { View.Error(this, ex); }
        }
    }
}
