using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace OwnInstaller
{
    internal sealed class RecipeCover : Panel
    {
        readonly PictureBox icon = new PictureBox { Dock = DockStyle.Left, Width = 64,
            SizeMode = PictureBoxSizeMode.Zoom, Padding = new Padding(0, 3, 14, 3) };
        readonly Label title = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false,
            Font = new Font("Segoe UI", 19, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.White };
        readonly Label metadata = new Label { Dock = DockStyle.Bottom, Height = 23, AutoEllipsis = true, UseMnemonic = false,
            Font = new Font("Segoe UI", 10), ForeColor = Color.FromArgb(204, 224, 219) };

        internal string Title { set { title.Text = value; } }
        internal string Metadata { set { metadata.Text = value; } }

        public RecipeCover()
        {
            Padding = new Padding(19, 9, 15, 8);
            BackColor = Color.FromArgb(31, 57, 60);
            var text = new Panel { Dock = DockStyle.Fill };
            text.Controls.Add(title); text.Controls.Add(metadata);
            Controls.Add(text); Controls.Add(icon);
        }

        public void SetIcon(string data)
        {
            Image next = null;
            if (!string.IsNullOrEmpty(data))
                using (var stream = new MemoryStream(Convert.FromBase64String(data)))
                using (var image = new Bitmap(stream)) next = new Bitmap(image,48,48);
            var old = icon.Image;
            icon.Image = next;
            icon.Visible = next != null;
            if (old != null) old.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && icon.Image != null) icon.Image.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed partial class Editor
    {
        readonly RecipeCover banner = new RecipeCover { Dock = DockStyle.Fill, Margin = Padding.Empty };
        readonly Panel pageHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        readonly List<Button> navigation = new List<Button>();
        readonly List<Control> pages = new List<Control>();
        readonly Label compilerState = View.Text("", 9);
        readonly Label pageTitle = View.Text("", 17, true);
        readonly Label emptySteps = new Label { Text = "Todavía no hay pasos.\r\nPulsa Añadir paso para definir la primera acción.",
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.FromArgb(245,248,247), ForeColor = View.Muted };

        void ConfigureStepList()
        {
            var spacing = new ImageList { ImageSize = new Size(1,32) };
            steps.SmallImageList = spacing; steps.Disposed += (s,e) => spacing.Dispose();
            steps.OwnerDraw = true;
            steps.DrawColumnHeader += (s,e) => {
                using (var fill = new SolidBrush(Color.FromArgb(238,244,241))) e.Graphics.FillRectangle(fill,e.Bounds);
                var area = e.Bounds; area.Inflate(-7,0);
                TextRenderer.DrawText(e.Graphics,e.Header.Text,steps.Font,area,View.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            };
            steps.DrawSubItem += (s,e) => {
                Color bg = e.Item.Selected ? Color.FromArgb(218,237,230) : Color.White;
                using (var fill = new SolidBrush(bg)) e.Graphics.FillRectangle(fill,e.Bounds);
                var area = e.Bounds; area.Inflate(-7,0);
                TextRenderer.DrawText(e.Graphics,e.SubItem.Text,steps.Font,area,e.ColumnIndex == 1 ? View.Ink : View.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if (e.Item.Focused && steps.Focused && e.ColumnIndex == 0)
                    using (var mark = new SolidBrush(View.Accent)) e.Graphics.FillRectangle(mark,e.Bounds.X,e.Bounds.Y,3,e.Bounds.Height);
            };
        }

        void BuildWorkspace(MenuStrip menu)
        {
            BackColor = Color.FromArgb(243,246,245);
            var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Margin = Padding.Empty };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,64));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, BackColor = Color.White,
                Padding = new Padding(14,4,12,4), Margin = Padding.Empty };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var brand = View.Row(); brand.Anchor = AnchorStyles.Left; brand.Dock = DockStyle.None; brand.WrapContents = false;
            var logo = new PictureBox { Image = Icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(33,33), Margin = new Padding(2,2,7,0) };
            logo.Disposed += (s,e) => logo.Image.Dispose();
            brand.Controls.Add(logo); brand.Controls.Add(View.Text("Own-Installer",16,true)); header.Controls.Add(brand,0,0);
            fileName.AutoSize = false; fileName.Dock = DockStyle.Fill; fileName.TextAlign = ContentAlignment.MiddleLeft;
            fileName.Margin = new Padding(18,0,5,0); fileName.AutoEllipsis = true; fileName.ForeColor = View.Muted;
            header.Controls.Add(fileName,1,0);
            var actions = View.Row(); actions.Dock = DockStyle.None; actions.Anchor = AnchorStyles.Right; actions.WrapContents = false;
            actions.Controls.Add(View.Button("Guardar", (s,e) => Save(false)));
            actions.Controls.Add(View.Button("Vista previa", (s,e) => Preview()));
            actions.Controls.Add(View.Button("Generar EXE…", async (s,e) => await Export(), true));
            header.Controls.Add(actions,2,0); shell.Controls.Add(header,0,0); shell.SetColumnSpan(header,2);

            var sidebar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, BackColor = Color.FromArgb(233,239,237),
                Margin = Padding.Empty, Padding = new Padding(12,18,12,12) };
            sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            sidebar.Controls.Add(View.Text("Editar receta",10,true),0,0);
            string[] names = { "Identidad","Pasos de instalación","Aspecto","Textos" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                var b = View.Button(names[i], (s,e) => ShowPage(index));
                b.Dock = DockStyle.Fill; b.AutoSize = false; b.TextAlign = ContentAlignment.MiddleLeft;
                ((ActionButton)b).Glyph = new [] { "\uE943","\uE8FD","\uE790","\uE8E9" }[i];
                b.Margin = new Padding(0,3,0,1); b.Padding = new Padding(36,0,2,0); b.FlatAppearance.BorderSize = 0;
                sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,45)); sidebar.Controls.Add(b,0,i+1); navigation.Add(b);
            }
            sidebar.RowStyles.Add(new RowStyle(SizeType.Percent,100)); sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var compilerPanel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 };
            compilerState.ForeColor = View.Muted; UpdateCompiler(); compilerPanel.Controls.Add(compilerState);
            compilerPanel.Controls.Add(View.Button("Configurar…", (s,e) => ChooseCompiler()));
            sidebar.Controls.Add(compilerPanel,0,6); shell.Controls.Add(sidebar,0,1); shell.SetRowSpan(sidebar,2);

            var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(20,18,20,0), Margin = Padding.Empty };
            main.RowStyles.Add(new RowStyle(SizeType.Absolute,84));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute,57));
            main.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            main.Controls.Add(banner,0,0); pageTitle.Anchor = AnchorStyles.Left; main.Controls.Add(pageTitle,0,1);
            main.Controls.Add(pageHost,0,2); shell.Controls.Add(main,1,1);
            pages.Add(IdentityPage()); pages.Add(StepPanel()); pages.Add(AppearancePage()); pages.Add(TextPage());
            foreach (var page in pages) { page.Dock = DockStyle.Fill; pageHost.Controls.Add(page); }
            CreateBuildPanel();
            buildLocks.AddRange(new Control[] { menu, header, sidebar });
            ShowPage(0);
            status.Dock = DockStyle.Fill; status.AutoSize = false; status.AutoEllipsis = true; status.TextAlign = ContentAlignment.MiddleLeft;
            status.ForeColor = View.Muted; status.Margin = new Padding(24,0,16,0); shell.Controls.Add(status,1,2);
            Controls.Add(shell); Controls.Add(menu);
        }

        void UpdateCompiler() { compilerState.Text = EditorLanguage.T(File.Exists(compiler) ? "Inno Setup disponible" : "Selecciona ISCC.exe"); }

        void ShowPage(int index)
        {
            HideBuildPanel();
            activePage = index;
            for (int i = 0; i < pages.Count; i++)
            {
                bool selected = i == index;
                pages[i].Visible = selected;
                navigation[i].BackColor = selected ? View.Accent : Color.FromArgb(233,239,237);
                navigation[i].ForeColor = selected ? Color.White : View.Ink;
            }
            pageTitle.Text = navigation[index].Text;
        }

        Control IdentityPage()
        {
            var scroll = new Panel { AutoScroll = true, BackColor = Color.White };
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(18,14,18,14) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            string[] keys = {"App","Version","Title","Publisher","Exe","InstallFolder"};
            string[] labels = {"Nombre de la aplicación","Versión","Título de la ventana","Editor","Nombre del instalador (.exe)","Carpeta de instalación (opcional)"};
            for (int i = 0; i < keys.Length; i++)
            {
                int row = i / 2 * 2, column = i % 2;
                var label = View.Text(labels[i],10,true); grid.Controls.Add(label,column,row);
                var input = new TextBox { Dock = DockStyle.Top, AccessibleName = labels[i], MaxLength = 100, Font = new Font("Segoe UI",11),
                    BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(3,2,12,13) };
                input.TextChanged += (s,e) => Changed(); inputs[keys[i]] = input; grid.Controls.Add(input,column,row+1);
            }
            var heading = View.Text("Opciones de instalación",12,true); grid.Controls.Add(heading,0,6); grid.SetColumnSpan(heading,2);
            admin.CheckedChanged += (s,e) => Changed(); repair.CheckedChanged += (s,e) => Changed();
            grid.Controls.Add(admin,0,7); grid.SetColumnSpan(admin,2); grid.Controls.Add(repair,0,8); grid.SetColumnSpan(repair,2);
            var hint = View.Text("Actívalo solo si es seguro volver a ejecutar los scripts de esta receta.",9);
            hint.ForeColor = View.Muted; grid.Controls.Add(hint,0,9); grid.SetColumnSpan(hint,2);
            scroll.Controls.Add(grid); return scroll;
        }

        Control AppearancePage()
        {
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
            var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2,
                RowCount = 3, Padding = new Padding(12), Margin = Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Font.Height * 14));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(View.Text("Tema del instalador",12,true),0,0);
            layout.Controls.Add(View.Text("Bienvenida",12,true),1,0);
            var gallery = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2,
                Margin = new Padding(0,0,6,0) };
            for (int i = 0; i < 2; i++)
            {
                gallery.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
                gallery.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            }
            for (int i = 0; i < InstallerSkin.All.Length; i++)
            {
                var skin = InstallerSkin.All[i];
                var tile = new ThemeTile(skin);
                tile.CheckedChanged += (s,e) => {
                    if (tile.Checked && !loading) { recipe.Skin = skin.Id; ShowAssets(); Changed(); }
                };
                skinChoices.Add(skin,tile);
                gallery.Controls.Add(tile,i % 2,i / 2);
            }
            layout.Controls.Add(gallery,0,1);
            layout.Controls.Add(welcomeSample,1,1);
            foreach (bool icon in new [] {true,false})
            {
                var field = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true,
                    Margin = new Padding(0,12,4,0) };
                field.Controls.Add(View.Text(icon ? "Icono del EXE" : "Imagen de bienvenida",11,true));
                field.Controls.Add(icon ? iconName : imageName);
                var buttons = View.Row();
                buttons.Controls.Add(View.Button("Elegir…",(s,e) => PickAsset(icon)));
                var remove = View.Button("Quitar",(s,e) => SetAsset(icon,null));
                if (icon) removeIcon = remove; else removeImage = remove;
                buttons.Controls.Add(remove); field.Controls.Add(buttons);
                layout.Controls.Add(field,icon ? 0 : 1,2);
            }
            scroll.Controls.Add(layout);
            return scroll;
        }

        Button removeIcon, removeImage;
        readonly WelcomeSample welcomeSample = new WelcomeSample { AccessibleName = "Bienvenida" };

        Control TextPage()
        {
            var page = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Padding = new Padding(18), BackColor = Color.White };
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize)); page.RowStyles.Add(new RowStyle(SizeType.AutoSize)); page.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            page.Controls.Add(View.Text("Texto de «Ver detalles»",12,true),0,0);
            page.Controls.Add(View.Text("El asistente muestra el botón cuando incluyes una explicación.",9),0,1);
            recipientDetails.MaxLength = 8000; recipientDetails.Font = new Font("Segoe UI",11);
            recipientDetails.AccessibleName = "Texto de Ver detalles"; recipientDetails.WordWrap = true; recipientDetails.ScrollBars = ScrollBars.Vertical;
            recipientDetails.TextChanged += (s,e) => Changed(); page.Controls.Add(recipientDetails,0,2); return page;
        }
    }
}
