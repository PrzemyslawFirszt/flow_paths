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

    // A drawing of a step.
    public sealed class DrawingItem
    {
        // File path relative to the project folder.
        public string Path;

        // The drawing's name before the "<Sequence> - <Step> - " prefix
        // was added (empty if unknown). It lets the prefix be recognised,
        // and replaced instead of stacked, even after the step is renamed
        // or removed.
        public string Source = "";
    }

    public sealed class StepItem
    {
        public string Name;

        public List<DrawingItem> Drawings = new List<DrawingItem>();
    }

    // The Sequence / Step / P&ID list, stored as a CSV file in the
    // project folder (opens in Excel). One row per drawing:
    //
    //   Sequence,Step,Drawing,Source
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

            string text = ReadText(path);

            List<List<string>> rows =
                ParseCsv(text, DetectDelimiter(text));

            for (int i = 0; i < rows.Count; i++)
            {
                List<string> row = rows[i];

                string sequence = Cell(row, 0);
                string step = Cell(row, 1);
                string drawing = Cell(row, 2);
                string source = Cell(row, 3);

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
                    step_item.Drawings.Add(
                        new DrawingItem { Path = drawing, Source = source });
            }

            return result;
        }

        public static void Save(string path, List<SequenceItem> items)
        {
            StringBuilder text = new StringBuilder();

            // A file last saved by Excel with a European regional setting
            // uses ';'. Keep whatever the file already uses.
            char delimiter = ',';

            try
            {
                if (File.Exists(path))
                    delimiter = DetectDelimiter(ReadText(path));
            }
            catch (IOException)
            {
                // Use the default; the save will report any real problem.
            }

            text.Append(
                "Sequence" + delimiter + "Step" + delimiter + "Drawing" +
                delimiter + "Source\r\n");

            foreach (SequenceItem sequence in items)
            {
                if (sequence.Steps.Count == 0)
                {
                    AppendRow(text, delimiter, sequence.Name, "", "", "");
                    continue;
                }

                foreach (StepItem step in sequence.Steps)
                {
                    if (step.Drawings.Count == 0)
                    {
                        AppendRow(text, delimiter, sequence.Name, step.Name, "", "");
                        continue;
                    }

                    foreach (DrawingItem drawing in step.Drawings)
                        AppendRow(
                            text, delimiter,
                            sequence.Name, step.Name,
                            drawing.Path, drawing.Source);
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

        // Reads the file as UTF-8 (with or without BOM), UTF-16, or - if it
        // is not valid UTF-8, as when Excel saved a plain "CSV" - in the
        // system ANSI code page. Shared read/write so a copy open in Excel
        // can still be read.
        private static string ReadText(string path)
        {
            byte[] bytes;

            using (FileStream stream = new FileStream(
                path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite))
            using (MemoryStream copy = new MemoryStream())
            {
                stream.CopyTo(copy);
                bytes = copy.ToArray();
            }

            if (bytes.Length >= 3 &&
                bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return new UTF8Encoding(false)
                    .GetString(bytes, 3, bytes.Length - 3);

            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);

            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode
                    .GetString(bytes, 2, bytes.Length - 2);

            try
            {
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                return Encoding.Default.GetString(bytes);
            }
        }

        // The delimiter used by the first line: ',' (default), ';' or tab.
        internal static char DetectDelimiter(string text)
        {
            int comma = 0;
            int semicolon = 0;
            int tab = 0;
            bool quoted = false;

            foreach (char c in text)
            {
                if (c == '"')
                    quoted = !quoted;
                else if (!quoted && (c == '\r' || c == '\n'))
                    break;
                else if (!quoted && c == ',')
                    comma++;
                else if (!quoted && c == ';')
                    semicolon++;
                else if (!quoted && c == '\t')
                    tab++;
            }

            if (semicolon > comma && semicolon >= tab)
                return ';';

            if (tab > comma && tab > semicolon)
                return '\t';

            return ',';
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
            char delimiter,
            string sequence,
            string step,
            string drawing,
            string source)
        {
            text.Append(Quote(sequence, delimiter)).Append(delimiter)
                .Append(Quote(step, delimiter)).Append(delimiter)
                .Append(Quote(drawing, delimiter)).Append(delimiter)
                .Append(Quote(source, delimiter)).Append("\r\n");
        }

        private static string Quote(string value, char delimiter)
        {
            if (value.IndexOfAny(
                new[] { delimiter, '"', '\r', '\n' }) < 0)
                return value;

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        // Minimal CSV reader: quoted fields, doubled quotes, and
        // line breaks inside quotes.
        private static List<List<string>> ParseCsv(string text, char delimiter)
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
                else if (c == delimiter)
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
