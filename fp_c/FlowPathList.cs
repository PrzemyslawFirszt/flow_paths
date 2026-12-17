using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace FlowPath
{
    public sealed class SequenceItem
    {
        public string Name;
        public List<StepItem> Steps = new List<StepItem>();
    }

    public sealed class StepItem
    {
        public string Name;

        // Drawing paths relative to the project folder.
        public List<string> Drawings = new List<string>();
    }

    // The Sequence / Step / P&ID list, stored as a CSV file in the
    // project folder (opens in Excel). One row per drawing:
    //
    //   Sequence,Step,Drawing
    //
    // Row order is the display order: sequences, steps within a
    // sequence and drawings within a step appear in order of first
    // appearance. A sequence or step without drawings has an empty
    // Drawing cell.
    public static class FlowPathList
    {
        public const string FILE_NAME = "FlowPathSequences.csv";

        public static string GetFilePath(string folder)
        {
            return Path.Combine(folder, FILE_NAME);
        }

        public static List<SequenceItem> Load(string path)
        {
            List<SequenceItem> result = new List<SequenceItem>();

            if (!File.Exists(path))
                return result;

            string text;

            // Share read/write so a copy open in Excel can still be read.
            using (FileStream stream = new FileStream(
                path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite))
            using (StreamReader reader =
                new StreamReader(stream, Encoding.UTF8, true))
            {
                text = reader.ReadToEnd();
            }

            List<List<string>> rows = ParseCsv(text);

            for (int i = 0; i < rows.Count; i++)
            {
                List<string> row = rows[i];

                string sequence = Cell(row, 0);
                string step = Cell(row, 1);
                string drawing = Cell(row, 2);

                if (i == 0 &&
                    sequence.Equals(
                        "Sequence", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (sequence.Length == 0)
                    continue;

                SequenceItem sequence_item = Find(result, sequence);

                if (sequence_item == null)
                {
                    sequence_item = new SequenceItem { Name = sequence };
                    result.Add(sequence_item);
                }

                if (step.Length == 0)
                    continue;

                StepItem step_item = Find(sequence_item.Steps, step);

                if (step_item == null)
                {
                    step_item = new StepItem { Name = step };
                    sequence_item.Steps.Add(step_item);
                }

                if (drawing.Length > 0)
                    step_item.Drawings.Add(drawing);
            }

            return result;
        }

        public static void Save(string path, List<SequenceItem> items)
        {
            StringBuilder text = new StringBuilder();

            text.Append("Sequence,Step,Drawing\r\n");

            foreach (SequenceItem sequence in items)
            {
                if (sequence.Steps.Count == 0)
                {
                    AppendRow(text, sequence.Name, "", "");
                    continue;
                }

                foreach (StepItem step in sequence.Steps)
                {
                    if (step.Drawings.Count == 0)
                    {
                        AppendRow(text, sequence.Name, step.Name, "");
                        continue;
                    }

                    foreach (string drawing in step.Drawings)
                        AppendRow(text, sequence.Name, step.Name, drawing);
                }
            }

            // UTF-8 with a BOM so Excel reads non-ASCII text correctly.
            // Written to a temporary file first and swapped in, so an
            // interrupted save cannot leave a half-written list. The
            // previous version is kept as FlowPathSequences.csv.bak.
            string temp = path + ".tmp";

            try
            {
                File.WriteAllText(
                    temp, text.ToString(), new UTF8Encoding(true));

                if (File.Exists(path))
                    File.Replace(temp, path, path + ".bak");
                else
                    File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }

        private static SequenceItem Find(
            List<SequenceItem> items, string name)
        {
            foreach (SequenceItem item in items)
            {
                if (item.Name.Equals(
                    name, StringComparison.OrdinalIgnoreCase))
                    return item;
            }

            return null;
        }

        private static StepItem Find(List<StepItem> items, string name)
        {
            foreach (StepItem item in items)
            {
                if (item.Name.Equals(
                    name, StringComparison.OrdinalIgnoreCase))
                    return item;
            }

            return null;
        }

        private static string Cell(List<string> row, int index)
        {
            return index < row.Count ? row[index].Trim() : "";
        }

        private static void AppendRow(
            StringBuilder text,
            string sequence,
            string step,
            string drawing)
        {
            text.Append(Quote(sequence)).Append(',')
                .Append(Quote(step)).Append(',')
                .Append(Quote(drawing)).Append("\r\n");
        }

        private static string Quote(string value)
        {
            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
                return value;

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        // Minimal CSV reader: quoted fields, doubled quotes, and
        // line breaks inside quotes.
        private static List<List<string>> ParseCsv(string text)
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> row = new List<string>();
            StringBuilder field = new StringBuilder();

            bool quoted = false;
            bool any = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            quoted = false;
                        }
                    }
                    else
                    {
                        field.Append(c);
                    }

                    continue;
                }

                if (c == '"')
                {
                    quoted = true;
                    any = true;
                }
                else if (c == ',')
                {
                    row.Add(field.ToString());
                    field.Clear();
                    any = true;
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length &&
                        text[i + 1] == '\n')
                        i++;

                    if (any || field.Length > 0)
                    {
                        row.Add(field.ToString());
                        rows.Add(row);
                    }

                    row = new List<string>();
                    field.Clear();
                    any = false;
                }
                else
                {
                    field.Append(c);
                    any = true;
                }
            }

            if (any || field.Length > 0)
            {
                row.Add(field.ToString());
                rows.Add(row);
            }

            return rows;
        }
    }
}
