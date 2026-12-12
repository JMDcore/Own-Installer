using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace OwnInstaller
{
    internal sealed class ActionButton : Button
    {
        bool hover, pressed;
        public string Glyph { get; set; }
        public ActionButton() { DoubleBuffered = true; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent == null ? SystemColors.Control : Parent.BackColor);
            if (Width < 12 || Height < 12) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(1,1,Width-3,Height-3);
            Color fill = Enabled ? BackColor : Color.FromArgb(242,245,243);
            if (Enabled && (pressed || hover)) fill = ControlPaint.Dark(fill, pressed ? .12f : .04f);
            using (var outline = new GraphicsPath())
            {
                const int d = 10;
                outline.AddArc(rect.X,rect.Y,d,d,180,90); outline.AddArc(rect.Right-d,rect.Y,d,d,270,90);
                outline.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90); outline.AddArc(rect.X,rect.Bottom-d,d,d,90,90); outline.CloseFigure();
                using (var brush = new SolidBrush(fill)) g.FillPath(brush,outline);
                if (FlatAppearance.BorderSize > 0) using (var pen = new Pen(FlatAppearance.BorderColor)) g.DrawPath(pen,outline);
            }
            if (Focused && ShowFocusCues) { var focus = rect; focus.Inflate(-3,-3); ControlPaint.DrawFocusRectangle(g,focus,ForeColor,fill); }
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (!string.IsNullOrEmpty(Glyph))
            {
                var iconArea = new Rectangle(rect.X + 8,rect.Y,24,rect.Height);
                using (var icons = new Font("Segoe MDL2 Assets",12))
                    TextRenderer.DrawText(g,Glyph,icons,iconArea,ForeColor,TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            }
            if (TextAlign == ContentAlignment.MiddleLeft) { rect.X += Padding.Left; rect.Width -= Padding.Horizontal; flags |= TextFormatFlags.Left; }
            else flags |= TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g,Text,Font,rect,Enabled ? ForeColor : SystemColors.GrayText,flags);
        }
    }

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
            var b = new ActionButton { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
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
            MessageBox.Show(owner, EditorLanguage.Error(ex.Message), "Own-Installer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
        readonly Label validation = View.Text("",9);
        public Step Value { get; private set; }

        public StepDialog(Step current)
        {
            Text = current == null ? EditorLanguage.T("Añadir paso") : EditorLanguage.T("Editar paso");
            Font = new Font("Segoe UI", 10); BackColor = Color.White; ForeColor = View.Ink;
            StartPosition = FormStartPosition.CenterParent; MinimumSize = new Size(530, 500); Size = new Size(650, 575);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 7 };
            for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            var heading = new Label { Text = Text, Dock = DockStyle.Top, Height = 60,
                Padding = new Padding(18,13,12,8), BackColor = Color.FromArgb(23,61,65), ForeColor = Color.White,
                Font = new Font("Segoe UI",16,FontStyle.Bold) };
            Controls.Add(heading);
            layout.Controls.Add(View.Text(EditorLanguage.T("Tipo de paso")), 0, 0); layout.Controls.Add(kind, 0, 1);
            layout.Controls.Add(View.Text(EditorLanguage.T("Nombre que verá el destinatario")), 0, 2); layout.Controls.Add(label, 0, 3);
            layout.Controls.Add(fields, 0, 4);
            var buttons = View.Row(); buttons.FlowDirection = FlowDirection.RightToLeft;
            var save = View.Button(EditorLanguage.T("Guardar paso"), (s, e) => Save(), true);
            var cancel = View.Button(EditorLanguage.T("Cancelar"), (s, e) => Close()); cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(save); buttons.Controls.Add(cancel); CancelButton = cancel;
            validation.Visible = false; validation.ForeColor = Color.FromArgb(153,58,42);
            layout.Controls.Add(validation,0,5);
            layout.Controls.Add(buttons, 0, 6);
            requirement.Items.AddRange(new [] { "Windows x64 (AMD64)", ".NET Framework 4.8" });
            requirement.SelectedIndex = current != null && current.Requirement == "net48" ? 1 : 0;
            foreach (var k in kinds) kind.Items.Add(EditorLanguage.T(Rules.Types[k]));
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
            validation.Visible = false;
            fields.SuspendLayout();
            fields.Controls.Clear(); fields.RowStyles.Clear(); fields.RowCount = 0;
            string k = kinds[kind.SelectedIndex];
            switch (k)
            {
                case "require": Line(View.Text(EditorLanguage.T("Requisito del sistema"))); Line(requirement); break;
                case "download":
                    Field("Url", EditorLanguage.T("URL HTTPS del archivo"));
                    Field("Sha256", EditorLanguage.T("SHA-256 publicado por el proveedor"));
                    Field("Target", EditorLanguage.T("Guardar como (ruta relativa)")); break;
                case "unzip": case "copy": case "shortcut":
                    Field("Source", EditorLanguage.T("Archivo de origen (ruta relativa)"));
                    Field("Target", k == "unzip" ? EditorLanguage.T("Extraer en una carpeta nueva") : k == "shortcut" ? EditorLanguage.T("Ruta del acceso directo (.lnk)") : EditorLanguage.T("Ruta de la nueva copia"));
                    Line(View.Text(EditorLanguage.T("Las rutas parten de la carpeta de instalación."), 9)); break;
                case "powershell":
                    Line(View.Text(EditorLanguage.T("El destinatario ejecutará este código con los permisos de la receta."), 9));
                    Line(View.Button(EditorLanguage.T("Importar .ps1…"), (s, e) => ImportScript()));
                    Field("Script", EditorLanguage.T("Script empaquetado · carpeta de trabajo en $env:OWN_INSTALL_DIR"), true); break;
            }
            fields.ResumeLayout();
        }

        void ImportScript()
        {
            using (var d = new OpenFileDialog { Filter = EditorLanguage.T("Script PowerShell (*.ps1)") + "|*.ps1" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(d.FileName).Length > 1024 * 1024) throw new InvalidDataException(EditorLanguage.T("Script demasiado grande."));
                    boxes["Script"].Text = View.WindowsLines(File.ReadAllText(d.FileName));
                }
                catch (Exception ex) { View.Error(this, ex); }
            }
        }

        string Get(string field) { return boxes[field].Text.Trim(); }

        internal void FocusField(string field)
        {
            TextBox box;
            Control control = boxes.TryGetValue(field,out box) ? (Control)box :
                field == "Requirement" ? (Control)requirement : field == "Kind" ? (Control)kind : label;
            control.Focus();
            if (control is TextBox) ((TextBox)control).SelectAll();
        }

        internal static string FieldError(Exception error, string field, string hash)
        {
            int length = (hash ?? "").Length;
            if (field == "Sha256" && length != 64)
                return string.Format(EditorLanguage.T("El SHA-256 tiene {0} caracteres. Se esperaban 64."),length);
            return EditorLanguage.Error(error.Message);
        }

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
            catch (InvalidDataException ex)
            {
                string field = (string)ex.Data["Field"];
                validation.Text = FieldError(ex,field,field == "Sha256" ? Get("Sha256") : null);
                validation.Visible = true;
                FocusField(field ?? "Label");
            }
            catch (Exception ex) { View.Error(this, ex); }
        }
    }
}
