using System;
using System.IO;
using System.Text;

namespace OwnInstaller
{
    class Runner
    {
        static int Main(string[] args)
        {
            var details = new StringBuilder();
            Action<string> log = line => { lock (details) { if (details.Length < 24000) details.AppendLine(line); } };
            string package = AppDomain.CurrentDomain.BaseDirectory;
            string result = Path.Combine(package, "resultado.txt");
            try
            {
                var recipe = ProjectFile.Read(Path.Combine(package, "recipe.json"));
                var engine = new Engine(args[1], package, log);
                int code = 0;
                switch (args[0])
                {
                    case "check":
                        if (engine.IsCompleted(recipe)) code = 10;
                        else if (engine.CanReinstall(recipe)) code = 11;
                        break;
                    case "repair-first":
                        engine.Start(recipe, true);
                        engine.Run(recipe.Steps[0], 0);
                        break;
                    case "record":
                        engine.RecordCompletion(recipe);
                        break;
                    default:
                        int index = int.Parse(args[0]);
                        if (index == 0) engine.Start(recipe, false);
                        engine.Run(recipe.Steps[index], index);
                        break;
                }
                File.WriteAllText(result, details.ToString(), Encoding.UTF8);
                return code;
            }
            catch (Exception ex)
            {
                File.WriteAllText(result, ex.Message + Environment.NewLine + details, Encoding.UTF8);
                return 1;
            }
        }
    }
}
