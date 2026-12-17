using System;
using System.Collections.Generic;
using System.IO;

namespace FlowPath
{
    // File names of the form "<Sequence> - <Step> - <name>". No AutoCAD
    // types are used here, so this can be tested on its own.
    public static class FlowPathNaming
    {
        private const string SEPARATOR = " - ";

        // File name (without extension) for a drawing in the given
        // sequence and step, in upper case. A prefix already present in
        // known_prefixes (see MakePrefix) is replaced, not stacked.
        public static string BuildName(
            string original,
            string sequence,
            string step,
            IEnumerable<string> known_prefixes)
        {
            string prefix = MakePrefix(sequence, step);

            if (original.StartsWith(
                prefix, StringComparison.OrdinalIgnoreCase))
                return original.ToUpperInvariant();

            return (prefix + GetBaseName(original, known_prefixes))
                .ToUpperInvariant();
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

        // Removes characters that are not allowed in file names.
        public static string Clean(string text)
        {
            text = text.Trim();

            foreach (char c in Path.GetInvalidFileNameChars())
                text = text.Replace(c, '_');

            return text;
        }
    }
}
