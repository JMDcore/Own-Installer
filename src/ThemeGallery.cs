using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OwnInstaller
{
    internal sealed class ThemeTile : RadioButton
    {
        internal readonly Bitmap Sample;

        internal ThemeTile(InstallerSkin skin)
        {
            using (var stream = typeof(ThemeTile).Assembly.GetManifestResourceStream("gallery." + skin.Id))
            using (var image = Image.FromStream(stream)) Sample = new Bitmap(image);
            Text = skin.Name;
            Appearance = Appearance.Button;
            AutoSize = false;
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int pad = Math.Max(3, Font.Height / 3);
            int caption = Font.Height + pad * 2;
            var stage = new Rectangle(1, 1, Width - 2, Height - caption - 2);
            if (stage.Width < pad * 2 || stage.Height < pad * 2) return;
            g.Clear(Color.White);
            // Crop the footer in wide tiles so the illustration and heading stay legible.
            // The adjacent recipe preview always shows the whole window.
            float scale = Math.Max((float)stage.Width / Sample.Width,(float)stage.Height / Sample.Height);
            var source = new RectangleF(0,0,stage.Width / scale,stage.Height / scale);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(Sample,stage,source,GraphicsUnit.Pixel);
            var label = new Rectangle(pad + 2,stage.Bottom,Width - caption - pad,caption);
            TextRenderer.DrawText(g,Text,Font,label,View.Ink,TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            int line = Checked ? Math.Max(2,pad/2) : 1;
            Color border = Checked ? View.Accent : Color.FromArgb(194,204,201);
            using (var pen = new Pen(border,line) { Alignment = PenAlignment.Inset })
                g.DrawRectangle(pen,0,0,Width-1,Height-1);
            if (Checked)
            {
                int d = Font.Height;
                var circle = new Rectangle(Width-pad-d,stage.Bottom+pad,d,d);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(View.Accent)) g.FillEllipse(b,circle);
                using (var pen = new Pen(Color.White,Math.Max(1.5f,d/10f)))
                    g.DrawLines(pen,new [] {new PointF(circle.X+d*.23f,circle.Y+d*.50f),new PointF(circle.X+d*.43f,circle.Y+d*.69f),new PointF(circle.X+d*.76f,circle.Y+d*.32f)});
            }
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-line-1,-line-1));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Sample.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class WelcomeSample : Control
    {
        Bitmap template;
        InstallerSkin skin;
        Image artwork;
        Icon emblem;
        internal string WindowTitle, AppName;
        internal bool Admin, HasDetails, HasScript;

        internal WelcomeSample()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw,true);
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(235,240,238);
        }

        internal void SetTheme(InstallerSkin value, Bitmap sample, Recipe recipe)
        {
            if (artwork != null) artwork.Dispose();
            if (emblem != null) emblem.Dispose();
            artwork = null; emblem = null;
            skin = value; template = sample;
            if (!string.IsNullOrEmpty(recipe.Image)) artwork = Generation.WelcomeArt(recipe);
            if (!string.IsNullOrEmpty(recipe.Icon))
                using (var stream = new System.IO.MemoryStream(Convert.FromBase64String(recipe.Icon)))
                using (var icon = new Icon(stream)) emblem = (Icon)icon.Clone();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (template == null) return;
            var g = e.Graphics;
            int pad = Font.Height / 2;
            float scale = Math.Min((Width-pad*2f)/template.Width,(Height-pad*2f)/template.Height);
            if (scale <= 0) return;
            g.TranslateTransform((Width-template.Width*scale)/2,(Height-template.Height*scale)/2);
            g.ScaleTransform(scale,scale);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(template,0,0,template.Width,template.Height);
            // Coordinates below are in pixels of the embedded 598 x 464 welcome captures.
            using (var bar = new SolidBrush(template.GetPixel(200,14)))
            using (var body = new SolidBrush(template.GetPixel(410,180)))
            using (var ink = new SolidBrush(ColorTranslator.FromHtml(skin.Ink)))
            using (var tiny = new Font("Segoe UI",12,GraphicsUnit.Pixel))
            using (var heading = new Font(skin.HeadingFont,19,FontStyle.Bold,GraphicsUnit.Pixel))
            using (var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.FillRectangle(bar,27,1,438,29);
                g.DrawString(WindowTitle,tiny,ink,new RectangleF(28,6,433,20),format);
                if (emblem != null) { g.FillRectangle(bar,6,4,21,23); g.DrawIcon(emblem,new Rectangle(8,7,16,16)); }
                if (artwork != null) g.DrawImage(artwork,1,31,202,386);
                g.FillRectangle(body,203,32,394,384);
                g.DrawString(AppName,heading,ink,new RectangleF(213,48,372,31),format);
                string message = Admin ? "Esta instalación necesita permisos de administrador." : "Pulsa Instalar para comenzar.";
                if (HasScript) message += Environment.NewLine + "Al instalar se ejecutará un script de PowerShell incluido.";
                var messageBox = new RectangleF(213,88,372,100);
                g.DrawString(message,tiny,ink,messageBox);
                int y = 93 + (int)Math.Ceiling(g.MeasureString(message,tiny,372).Height) + 12;
                // Reuse the native button from the capture, including each theme's border.
                if (HasDetails)
                {
                    var button = new Rectangle(214,y,114,27);
                    g.DrawImage(template,button,214,119,114,27,GraphicsUnit.Pixel);
                    using (var fill = new SolidBrush(template.GetPixel(221,126)))
                    using (var text = new SolidBrush(skin.Id == "arcade" || skin.Id == "crypto" ? Color.White : Color.Black))
                    {
                        g.FillRectangle(fill,219,y+5,103,17);
                        g.DrawString("Ver detalles",tiny,text,235,y+4);
                    }
                    y += 31;
                }
                if (!Admin) g.DrawImage(template,new Rectangle(214,y,120,31),214,118,120,31,GraphicsUnit.Pixel);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { if (artwork != null) artwork.Dispose(); if (emblem != null) emblem.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
