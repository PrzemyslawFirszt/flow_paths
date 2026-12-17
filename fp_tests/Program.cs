using System;
using System.IO;
using System.Linq;
using System.Text;
using FlowPath;

// Plain console tests: no NuGet packages needed. Exit code = number of failures.
internal static class Program
{
    private static int failures;

    private static void Check(string name, bool ok)
    {
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name);

        if (!ok)
            failures++;
    }

    private static void Equal(string name, string expected, string actual)
    {
        bool ok = expected == actual;

        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name +
            (ok ? "" : "\n      expected: " + expected + "\n      actual:   " + actual));

        if (!ok)
            failures++;
    }

    private static int Main()
    {
        Naming();
        Paths();
        List();

        Console.WriteLine(failures == 0
            ? "\nALL PASS"
            : "\n" + failures + " FAILED");

        return failures;
    }

    private static void Naming()
    {
        Equal("prefix", "Media Transfer - Flush - ",
            FlowPathNaming.MakePrefix("Media Transfer", "Flush"));

        Equal("prefix without sequence", "Step - ",
            FlowPathNaming.MakePrefix("", "Step"));

        Equal("prefix cleans characters", "A_B - C_D - ",
            FlowPathNaming.MakePrefix("A/B", "C:D"));

        Equal("build: upper case + prefix", "SEQ - STEP - P-01",
            FlowPathNaming.BuildName("p-01", "Seq", "Step", null));

        Equal("build: already has the prefix", "SEQ - STEP - P-01",
            FlowPathNaming.BuildName("Seq - Step - P-01", "Seq", "Step", null));

        Equal("build: replaces a known prefix", "SEQ - STEP - P-01",
            FlowPathNaming.BuildName(
                "Old - Prefix - P-01", "Seq", "Step",
                new[] { "Old - Prefix - " }));

        Equal("build: unknown prefix is kept (stacked)",
            "SEQ - STEP - OTHER - STEP - P-01",
            FlowPathNaming.BuildName(
                "Other - Step - P-01", "Seq", "Step",
                new[] { "Old - Prefix - " }));

        Equal("base name: longest known prefix wins", "P-01",
            FlowPathNaming.GetBaseName(
                "A - B - C - P-01", new[] { "A - B - ", "A - B - C - " }));

        Equal("base name: none known", "P-01",
            FlowPathNaming.GetBaseName("P-01", new[] { "A - B - " }));
    }

    private static void RoundTrip(string folder, string file)
    {
        string relative = FlowPathPaths.MakeRelative(folder, file);
        string back = Path.GetFullPath(Path.Combine(folder, relative));

        Equal("round trip: " + file, Path.GetFullPath(file), back);
    }

    private static void Paths()
    {
        Equal("relative: inside", "a.dwg",
            FlowPathPaths.MakeRelative(@"C:\p", @"C:\p\a.dwg"));

        Equal("relative: sub folder", @"sub\a.dwg",
            FlowPathPaths.MakeRelative(@"C:\p", @"C:\p\sub\a.dwg"));

        Equal("relative: folder with trailing slash", "a.dwg",
            FlowPathPaths.MakeRelative(@"C:\p\", @"C:\p\a.dwg"));

        Equal("relative: other case", "a.dwg",
            FlowPathPaths.MakeRelative(@"C:\P", @"c:\p\a.dwg"));

        Equal("relative: parent", @"..\a.dwg",
            FlowPathPaths.MakeRelative(@"C:\p\q", @"C:\p\a.dwg"));

        Equal("relative: sibling folder", @"..\other\a.dwg",
            FlowPathPaths.MakeRelative(@"C:\p\q", @"C:\p\other\a.dwg"));

        Equal("relative: other drive stays absolute", @"D:\x\a.dwg",
            FlowPathPaths.MakeRelative(@"C:\p", @"D:\x\a.dwg"));

        Equal("relative: odd characters", @"A & B #1 100% - 01.dwg",
            FlowPathPaths.MakeRelative(@"C:\p", @"C:\p\A & B #1 100% - 01.dwg"));

        RoundTrip(@"C:\p\q", @"C:\p\other\A #1 & 100% - 01.dwg");
        RoundTrip(@"C:\p", @"D:\x\a.dwg");
        RoundTrip(@"C:\p", @"C:\p\sub\deep\a.dwg");
        RoundTrip(@"\\server\share\p", @"\\server\share\p\a.dwg");
        RoundTrip(@"\\server\share\p", @"\\server\share\q\a.dwg");
        RoundTrip(@"\\server\share\p", @"\\server\other\a.dwg");
    }

    private static void List()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fp_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string f = Path.Combine(dir, "l.csv");

        try
        {
            // comma file, quoted field, round trip, backup, no temp left
            File.WriteAllText(f,
                "Sequence,Step,Drawing\r\nA,\"S,1\",x.dwg\r\nA,S2,y.dwg\r\nB,,\r\n",
                new UTF8Encoding(true));

            var list = FlowPathList.Load(f);
            Check("csv: 2 sequences", list.Count == 2);
            Check("csv: quoted step", list[0].Steps[0].Name == "S,1");

            FlowPathList.Save(f, list);
            var again = FlowPathList.Load(f);

            Check("csv: round trip",
                again.Count == 2 &&
                again[0].Steps[0].Name == "S,1" &&
                again[0].Steps[1].Drawings[0].Path == "y.dwg");

            Check("csv: .bak kept", File.Exists(f + ".bak"));
            Check("csv: no .tmp left", !File.Exists(f + ".tmp"));
            Check("csv: BOM + header",
                File.ReadAllText(f).StartsWith("\uFEFFSequence,Step,Drawing,Source"));

            // Source column, and an old 3 column file
            var items = new System.Collections.Generic.List<SequenceItem>();
            var sequence = new SequenceItem { Name = "Seq" };
            var step = new StepItem { Name = "Step" };
            step.Drawings.Add(new DrawingItem { Path = "SEQ - STEP - P-01.dwg", Source = "P-01" });
            step.Drawings.Add(new DrawingItem { Path = "old.dwg" });
            sequence.Steps.Add(step);
            items.Add(sequence);

            FlowPathList.Save(f, items);
            var back = FlowPathList.Load(f);

            Check("csv: source round trip",
                back[0].Steps[0].Drawings[0].Source == "P-01" &&
                back[0].Steps[0].Drawings[1].Source == "");

            File.WriteAllText(f, "Sequence,Step,Drawing\r\nA,B,c.dwg\r\n");
            Check("csv: 3 column file loads",
                FlowPathList.Load(f)[0].Steps[0].Drawings[0].Source == "");

            // Excel with a European regional setting: ';'
            File.WriteAllText(f,
                "Sequence;Step;Drawing\r\nFerm;Step 1;a.dwg\r\nFerm;Step 2;b.dwg\r\n",
                new UTF8Encoding(true));

            var semicolon = FlowPathList.Load(f);
            Check("csv: semicolon file loads",
                semicolon.Count == 1 &&
                semicolon[0].Steps[1].Drawings[0].Path == "b.dwg");

            FlowPathList.Save(f, semicolon);
            Check("csv: semicolon kept on save",
                File.ReadAllText(f).Contains("Sequence;Step;Drawing;Source"));

            // plain "CSV" from Excel: ANSI, not UTF-8
            File.WriteAllBytes(f,
                Encoding.Default.GetBytes("Sequence,Step,Drawing\r\nCaf\u00e9,Etap,c.dwg\r\n"));

            Check("csv: ANSI file decoded",
                FlowPathList.Load(f)[0].Name == "Caf\u00e9");

            // "Unicode text" from Excel: UTF-16, tab separated
            File.WriteAllBytes(f,
                new byte[] { 0xFF, 0xFE }.Concat(
                    Encoding.Unicode.GetBytes("Sequence\tStep\tDrawing\r\nQ\tR\tz.dwg\r\n")).ToArray());

            Check("csv: UTF-16 tab file loads",
                FlowPathList.Load(f)[0].Steps[0].Drawings[0].Path == "z.dwg");

            Check("csv: missing file is an empty list",
                FlowPathList.Load(Path.Combine(dir, "none.csv")).Count == 0);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
