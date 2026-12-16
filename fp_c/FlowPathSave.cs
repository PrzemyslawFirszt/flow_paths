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

            if (same_file)
            {
                // Already has the target name: a plain save is enough.
                doc.Editor.Command("_.QSAVE");
                editor.WriteMessage("\nSaved as " + path);
                return;
            }

            if (SaveAs(doc, path))
                editor.WriteMessage("\nSaved as " + path);
            else
                editor.WriteMessage("\nSave failed; the drawing was not renamed.");
        }

        // Runs SAVEAS so the open drawing takes the new name
        // (Database.SaveAs writes the file but does not rename it).
        // FILEDIA is switched off so SAVEAS prompts on the command line.
        // An existing target (already confirmed by the caller) is moved
        // aside first and restored if the save fails.
        private static bool SaveAs(Document doc, string path)
        {
            object old_filedia =
                Application.GetSystemVariable("FILEDIA");

            string backup = null;

            if (File.Exists(path))
            {
                backup = path + ".fpbak";

                if (File.Exists(backup))
                    File.Delete(backup);

                File.Move(path, backup);
            }

            try
            {
                Application.SetSystemVariable("FILEDIA", 0);

                doc.Editor.Command(
                    "_.SAVEAS",
                    "",     // file format: keep the current one
                    path);
            }
            finally
            {
                Application.SetSystemVariable("FILEDIA", old_filedia);
            }

            bool renamed = File.Exists(path) &&
                string.Equals(
                    Path.GetFullPath(doc.Name),
                    Path.GetFullPath(path),
                    StringComparison.OrdinalIgnoreCase);

            if (backup != null)
            {
                if (renamed)
                {
                    File.Delete(backup);
                }
                else
                {
                    if (File.Exists(path))
                        File.Delete(path);

                    File.Move(backup, path);
                }
            }

            return renamed;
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
