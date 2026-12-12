using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OwnInstaller
{
    internal sealed partial class Editor
    {
        readonly TableLayoutPanel buildPanel = new TableLayoutPanel {
            Dock = DockStyle.Fill, BackColor = Color.White, ColumnCount = 1, RowCount = 4,
            Padding = new Padding(16), Visible = false, AutoScroll = true };
        readonly Label buildTitle = View.Text("", 15, true);
        readonly Label buildDetail = View.Text("", 10);
        readonly TextBox buildLog = View.Area(true);
        readonly List<Control> buildLocks = new List<Control>();
        Button buildAction, logToggle, buildBack;
        Action nextBuildAction;

        void CreateBuildPanel()
        {
            buildPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            for (int i = 0; i < 3; i++) buildPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            buildPanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            buildPanel.Controls.Add(buildTitle,0,0);
            buildDetail.Dock = DockStyle.Top;
            buildPanel.Controls.Add(buildDetail,0,1);
            var buttons = View.Row();
            buildAction = View.Button("",(s,e) => { if (nextBuildAction != null) nextBuildAction(); },true);
            logToggle = View.Button("",(s,e) => ToggleBuildLog(!buildLog.Visible));
            buildBack = View.Button("Volver a la receta",(s,e) => ShowPage(activePage));
            buttons.Controls.Add(buildAction); buttons.Controls.Add(logToggle); buttons.Controls.Add(buildBack);
            buildPanel.Controls.Add(buttons,0,2);
            buildLog.WordWrap = false;
            buildLog.ScrollBars = ScrollBars.Both;
            buildPanel.Controls.Add(buildLog,0,3);
            pageHost.Controls.Add(buildPanel);
        }

        void HideBuildPanel()
        {
            buildPanel.Visible = false;
            if (activePage < pages.Count) pages[activePage].Visible = true;
            nextBuildAction = null;
        }

        void ToggleBuildLog(bool show)
        {
            buildLog.Visible = show;
            logToggle.Text = EditorLanguage.T(show ? "Ocultar registro" : "Ver registro");
        }

        void StartBuildPanel()
        {
            buildLog.Clear();
            buildDetail.Text = "";
            buildTitle.ForeColor = View.Ink;
            buildAction.Visible = false;
            nextBuildAction = null;
            pages[activePage].Visible = false;
            buildPanel.Visible = true;
            buildPanel.BringToFront();
            pageTitle.Text = EditorLanguage.T("Compilación");
            status.Text = "";
            ToggleBuildLog(false);
            BuildPhase("Validando la receta…");
        }

        void BuildPhase(string phase)
        {
            buildTitle.Text = EditorLanguage.T(phase);
            AddBuildLog(buildTitle.Text);
        }

        void AddBuildLog(string text)
        {
            if (!string.IsNullOrWhiteSpace(text)) buildLog.AppendText(text + Environment.NewLine);
        }

        void OfferBuildAction(string caption, Action action)
        {
            buildAction.Text = caption;
            nextBuildAction = action;
            buildAction.Visible = true;
        }

        void BuildFailure(Exception ex)
        {
            buildTitle.ForeColor = Color.FromArgb(153,58,42);
            buildTitle.Text = EditorLanguage.T("No se pudo generar el instalador.");
            string reason = EditorLanguage.Error(ex.Message);
            if (ex.Data.Contains("StepIndex"))
            {
                int index = (int)ex.Data["StepIndex"];
                var step = recipe.Steps[index];
                string field = (string)ex.Data["Field"];
                string prefix = EditorLanguage.T("Paso {0} · {1}");
                reason = string.Format(prefix,index + 1,step.Label) + Environment.NewLine +
                    StepDialog.FieldError(ex.InnerException,field,step.Sha256);
                OfferBuildAction(string.Format(EditorLanguage.T("Editar paso {0}"),index + 1),() => {
                    ShowPage(1); RefreshSteps(index); Edit(false,field);
                });
            }
            else if (ex.Data.Contains("RecipeField"))
            {
                string field = (string)ex.Data["RecipeField"];
                OfferBuildAction(EditorLanguage.T("Corregir campo"),() => {
                    ShowPage(0); inputs[field].Focus(); inputs[field].SelectAll();
                });
            }
            else if (recipe.Steps.Count == 0)
                OfferBuildAction(EditorLanguage.T("Añadir paso"),() => { ShowPage(1); Edit(true); });
            buildDetail.Text = reason.Split(new [] { "\r\n", "\n" },StringSplitOptions.None)[0];
            if (ex.Data.Contains("StepIndex")) buildDetail.Text = reason;
            AddBuildLog(reason);
        }

        async Task Export()
        {
            if (busy) return;
            StartBuildPanel();
            try
            {
                Pull(); Rules.Validate(recipe);
                if (!File.Exists(compiler))
                {
                    buildTitle.Text = EditorLanguage.T("Selecciona ISCC.exe");
                    buildDetail.Text = EditorLanguage.T("Selecciona el ISCC.exe de tu instalación de Inno Setup.");
                    AddBuildLog(buildDetail.Text);
                    OfferBuildAction(EditorLanguage.T("Configurar…"),async () => { if (ChooseCompiler()) await Export(); });
                    return;
                }
                using (var dialog = new SaveFileDialog { Title = EditorLanguage.T("Generar instalador"),
                    Filter = EditorLanguage.T("Instalador de Windows") + "|*.exe", DefaultExt = "exe",
                    FileName = recipe.Exe, OverwritePrompt = true })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) { ShowPage(activePage); return; }
                    await BuildToFile(dialog.FileName);
                }
            }
            catch (Exception ex) { BuildFailure(ex); }
        }

        async Task BuildToFile(string target)
        {
            if (string.Equals(target,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase) ||
                string.Equals(target,compiler,StringComparison.OrdinalIgnoreCase))
                throw new IOException(EditorLanguage.T("Elige otro destino para conservar las herramientas de creación."));
            Rules.ExeName(Path.GetFileName(target));
            inputs["Exe"].Text = Path.GetFileName(target);
            Pull();
            busy = true;
            buildBack.Enabled = false;
            foreach (var control in buildLocks) control.Enabled = false;
            try
            {
                await Task.Run(() => Compiler.BuildWithProgress(recipe,compiler,target,
                    text => Invoke(new Action<string>(AddBuildLog),text),
                    phase => Invoke(new Action<string>(p => {
                        if (buildTitle.Text != EditorLanguage.T(p)) BuildPhase(p);
                    }),phase)));
                var output = new FileInfo(target);
                buildTitle.ForeColor = View.Accent;
                buildTitle.Text = EditorLanguage.T("Instalador generado");
                buildDetail.Text = output.Name + "   ·   " + (output.Length / 1048576d).ToString("0.00") + " MiB";
                OfferBuildAction(EditorLanguage.T("Mostrar en carpeta"),() => {
                    try { Process.Start("explorer.exe","/select,\"" + output.FullName + "\""); }
                    catch (Exception ex) { View.Error(this,ex); }
                });
            }
            finally
            {
                busy = false;
                buildBack.Enabled = true;
                foreach (var control in buildLocks) control.Enabled = true;
            }
        }
    }
}
