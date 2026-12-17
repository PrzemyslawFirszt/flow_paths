using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using System;
using System.Collections.Generic;
using System.IO;

namespace FlowPath
{
    // Naming and saving of drawings as "<Sequence> - <Step> - <name>.dwg".
    public static class FlowPathSave
    {
        private const string SEPARATOR = " - ";

        // Saves with the Sequence and Step typed in the palette.
        public static string SaveWithSequenceStep()
        {
            return SaveWithSequenceStep(
                FlowPathSettings.Sequence,
                FlowPathSettings.Step,
                null);
        }

        // File name (without extension) for a drawing in the given
        // sequence and step, in upper case.
        public static string BuildName(
            string original,
            string sequence,
            string step,
            IEnumerable<string> known_prefixes)
        {
            return BuildNameCore(
                original, sequence, step, known_prefixes)
                .ToUpperInvariant();
        }

        // File name (without extension) for a drawing that belongs to the
        // given sequence and step. A prefix already present in
        // known_prefixes (see MakePrefix) is replaced, not stacked.
        private static string BuildNameCore(
            string original,
            string sequence,
            string step,
            IEnumerable<string> known_prefixes)
        {
            string prefix = MakePrefix(sequence, step);

            if (original.StartsWith(
                prefix, StringComparison.OrdinalIgnoreCase))
                return original;

            return prefix + GetBaseName(original, known_prefixes);
        }

        // The name without a "<Sequence> - <Step> - " prefix that is in
        // known_prefixes (the longest match is removed).
        public static string GetBaseName(
            string original,
            IEnumerable<string> known_prefixes)
        {
            string longest = "";

            if (known_prefixes != null)
            {
                foreach (string known in known_prefixes)
                {
                    if (known.Length > longest.Length &&
                        original.StartsWith(
                            known, StringComparison.OrdinalIgnoreCase))
                        longest = known;
                }
            }

            return original.Substring(longest.Length);
        }

        // "<Sequence> - <Step> - ", leaving out an empty part.
        public static string MakePrefix(string sequence, string step)
        {
            List<string> parts = new List<string>();

            sequence = Clean(sequence);
            step = Clean(step);

            if (sequence.Length > 0)
                parts.Add(sequence);

            if (step.Length > 0)
                parts.Add(step);

            return string.Join(SEPARATOR, parts) + SEPARATOR;
        }

        public static string SaveWithSequenceStep(
            string sequence_text,
            string step_text,
            IEnumerable<string> known_prefixes)
        {
            return SaveWithSequenceStep(
                sequence_text, step_text, known_prefixes, null);
        }

        // Saves the active drawing as "<Sequence> - <Step> - <name>.dwg" in
        // folder_override (the project folder), or next to the drawing if
        // that is null. Returns the saved path, or null if nothing was saved.
        public static string SaveWithSequenceStep(
            string sequence_text,
            string step_text,
            IEnumerable<string> known_prefixes,
            string folder_override)
        {
            Document doc =
                Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return null;

            Editor editor = doc.Editor;

            if (Clean(sequence_text).Length == 0 &&
                Clean(step_text).Length == 0)
            {
                editor.WriteMessage(
                    "\nEnter Sequence and/or Step in the Flow Path palette first.");

                return null;
            }

            string folder;

            if (!string.IsNullOrEmpty(folder_override))
            {
                folder = folder_override;
            }
            else if (doc.IsNamedDrawing)
            {
                folder = Path.GetDirectoryName(doc.Name);
            }
            else
            {
                folder = Convert.ToString(
                    Application.GetSystemVariable("SAVEFILEPATH"));
            }

            string name = BuildName(
                Path.GetFileNameWithoutExtension(doc.Name),
                sequence_text,
                step_text,
                known_prefixes);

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
                    return null;
                }
            }

            if (same_file)
            {
                // Already has the target name: a plain save is enough.
                doc.Editor.Command("_.QSAVE");
                editor.WriteMessage("\nSaved as " + path);
                return path;
            }

            if (SaveAs(doc, path))
            {
                editor.WriteMessage("\nSaved as " + path);
                return path;
            }

            editor.WriteMessage(
                "\nSave failed; the drawing was not renamed.");

            return null;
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

            bool renamed = false;

            try
            {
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

                renamed = File.Exists(path) &&
                    string.Equals(
                        Path.GetFullPath(doc.Name),
                        Path.GetFullPath(path),
                        StringComparison.OrdinalIgnoreCase);
            }
            catch (System.Exception ex)
            {
                FlowPathLog.Error(doc.Editor, "Save failed", ex);
            }
            finally
            {
                // Runs even when SAVEAS throws, so the file that was moved
                // aside is never lost.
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
            }

            return renamed;
        }

        // Removes characters that are not allowed in file names.
        internal static string Clean(string text)
        {
            text = text.Trim();

            foreach (char c in Path.GetInvalidFileNameChars())
                text = text.Replace(c, '_');

            return text;
        }
    }
}
