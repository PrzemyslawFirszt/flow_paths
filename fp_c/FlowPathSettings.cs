using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FlowPath
{
    public static class FlowPathSettings
    {
        public static string State { get; set; } = "O";
        public static string Colour { get; set; } = "GREEN";
        public static string Mode { get; set; } = "FULL_HATCH";

        // Entered in the palette; to be added to the drawing
        // (top left) at a later stage.
        public static string Sequence { get; set; } = "";
        public static string Step { get; set; } = "";

        // True while Sequence / Step were read from the active drawing's
        // plate (and not typed or picked in the tree). They are then
        // cleared when a drawing without a plate becomes active, so one
        // drawing's name is never used for another.
        public static bool HeaderFromDrawing { get; set; }

        // Height of the Flow Path text (P, V, VI, SO, SC, ST) set in the
        // palette. 0 = automatic (scaled with the instrument).
        public static double FlowPathTextHeight { get; set; } = 4;

        // The settings below are kept in the settings file, see Load().
        public static string PdfFolder { get; set; } = @"C:\DSG\PDFS";

        // The list file ("Load Project") used the last time.
        public static string LastProject { get; set; } = "";

        // -PLOT answers (PFP and Print All).
        public static string PlotDevice { get; set; } = "DWG To PDF.pc3";

        public static string PlotPaper { get; set; } =
            "ISO full bleed A4 (210.00 x 297.00 MM)";

        public static string PlotStyle { get; set; } = "monochrome.ctb";

        // %APPDATA%\FlowPath\settings.ini - one "name=value" per line.
        // Edit it to change the PDF folder or the plot settings.
        public static string FilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.ApplicationData),
                    "FlowPath",
                    "settings.ini");
            }
        }

        // Reads the settings file, if there is one. Never throws: a bad
        // file just leaves the defaults.
        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return;

                Dictionary<string, string> values =
                    new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase);

                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int split = line.IndexOf('=');

                    if (split <= 0 || line.StartsWith("#"))
                        continue;

                    values[line.Substring(0, split).Trim()] =
                        line.Substring(split + 1).Trim();
                }

                string text;
                double number;

                if (values.TryGetValue("State", out text) &&
                    IsKnownState(text))
                    State = text;

                if (values.TryGetValue("FlowPathTextHeight", out text) &&
                    double.TryParse(
                        text, NumberStyles.Float,
                        CultureInfo.InvariantCulture, out number) &&
                    number >= 0 && number <= 1000)
                    FlowPathTextHeight = number;

                if (values.TryGetValue("PdfFolder", out text) &&
                    text.Length > 0)
                    PdfFolder = text;

                if (values.TryGetValue("LastProject", out text))
                    LastProject = text;

                if (values.TryGetValue("PlotDevice", out text) &&
                    text.Length > 0)
                    PlotDevice = text;

                if (values.TryGetValue("PlotPaper", out text) &&
                    text.Length > 0)
                    PlotPaper = text;

                if (values.TryGetValue("PlotStyle", out text) &&
                    text.Length > 0)
                    PlotStyle = text;
            }
            catch (Exception ex)
            {
                FlowPathLog.Error(null, "Could not read the settings", ex);
            }
        }

        // Writes the settings file. Never throws.
        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));

                StringBuilder text = new StringBuilder();

                text.AppendLine("# Flow Path settings (read when AutoCAD loads the plugin)");
                text.AppendLine("State=" + State);

                text.AppendLine(
                    "FlowPathTextHeight=" +
                    FlowPathTextHeight.ToString(
                        CultureInfo.InvariantCulture));

                text.AppendLine("PdfFolder=" + PdfFolder);
                text.AppendLine("LastProject=" + LastProject);
                text.AppendLine("PlotDevice=" + PlotDevice);
                text.AppendLine("PlotPaper=" + PlotPaper);
                text.AppendLine("PlotStyle=" + PlotStyle);

                File.WriteAllText(FilePath, text.ToString());
            }
            catch (Exception ex)
            {
                FlowPathLog.Error(null, "Could not save the settings", ex);
            }
        }

        private static bool IsKnownState(string code)
        {
            foreach (FlowPathState state in FlowPathStates.All)
            {
                if (state.Code == code)
                    return true;
            }

            return false;
        }
    }
}
