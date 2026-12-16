using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using System;
using System.Collections.Generic;
using System.IO;

namespace FlowPath
{
    // Saves the drawing as "<Sequence> - <Step> - <file name>.dwg".
    public static class FlowPathSave
    {
        private const string SEPARATOR = " - ";

        public static void SaveWithSequenceStep()
        {
            Document doc =
                Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            Editor editor = doc.Editor;

            string sequence = Clean(FlowPathSettings.Sequence);
            string step = Clean(FlowPathSettings.Step);

            if (sequence.Length == 0 && step.Length == 0)
            {
                editor.WriteMessage(
                    "\nEnter Sequence and/or Step in the Flow Path palette first.");

                return;
            }

            string folder;

            if (doc.IsNamedDrawing)
            {
                folder = Path.GetDirectoryName(doc.Name);
            }
            else
            {
                folder = Convert.ToString(
                    Application.GetSystemVariable("SAVEFILEPATH"));
            }

            string original = Path.GetFileNameWithoutExtension(doc.Name);

            // Avoid stacking the prefix when the drawing was already
            // saved with it.
            List<string> parts = new List<string>();

            if (sequence.Length > 0)
                parts.Add(sequence);

            if (step.Length > 0)
                parts.Add(step);

            string prefix = string.Join(SEPARATOR, parts) + SEPARATOR;

            string name = original.StartsWith(
                prefix, StringComparison.OrdinalIgnoreCase)
                ? original
                : prefix + original;

            string path = Path.Combine(folder, name + ".dwg");

            bool same_file = doc.IsNamedDrawing &&
                string.Equals(
                    Path.GetFullPath(path),
                    Path.GetFullPath(doc.Name),
                    StringComparison.OrdinalIgnoreCase);

            if (File.Exists(path) && !same_file)
            {
                PromptKeywordOptions options =
                    new PromptKeywordOptions(
                        "\n" + Path.GetFileName(path) +
                        " already exists. Overwrite? [Yes/No] <No>: ",
                        "Yes No");

                options.Keywords.Default = "No";

                PromptResult answer = editor.GetKeywords(options);

                if (answer.Status != PromptStatus.OK ||
                    answer.StringResult != "Yes")
                {
                    editor.WriteMessage("\nNot saved.");
                    return;
                }
            }

            doc.Database.SaveAs(path, DwgVersion.Current);

            editor.WriteMessage("\nSaved as " + path);
        }

        // Removes characters that are not allowed in file names.
        private static string Clean(string text)
        {
            text = text.Trim();

            foreach (char c in Path.GetInvalidFileNameChars())
                text = text.Replace(c, '_');

            return text;
        }
    }
}
