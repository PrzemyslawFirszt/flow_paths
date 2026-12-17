using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using System;
using System.Collections.Generic;
using System.IO;

namespace FlowPath
{
    // Plots the drawing to PDF using the -PLOT command sequence.
    public static class FlowPathPlot
    {
        public static void PrintPdf()
        {
            PrintPdf("");
        }

        // The PDF is named "<prefix><drawing name>.pdf"; the batch print
        // uses the prefix to number the files.
        public static void PrintPdf(string name_prefix)
        {
            Document doc =
                Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            Editor editor = doc.Editor;

            Directory.CreateDirectory(FlowPathSettings.PdfFolder);

            string pdf_file_name = Path.Combine(
                FlowPathSettings.PdfFolder,
                name_prefix +
                Path.GetFileNameWithoutExtension(doc.Name) + ".pdf");

            object old_transparency =
                Application.GetSystemVariable(
                    "PLOTTRANSPARENCYOVERRIDE");

            // The plot has to finish before the batch closes the drawing.
            object old_background =
                Application.GetSystemVariable("BACKGROUNDPLOT");

            try
            {
                Application.SetSystemVariable("BACKGROUNDPLOT", 0);

                Application.SetSystemVariable(
                    "PLOTTRANSPARENCYOVERRIDE", 2);

                bool paper_space =
                    Convert.ToInt32(
                        Application.GetSystemVariable("TILEMODE")) == 0;

                if (paper_space)
                    PlotPaperSpace(editor, pdf_file_name);
                else
                    PlotModelSpace(editor, pdf_file_name);
            }
            finally
            {
                Application.SetSystemVariable(
                    "PLOTTRANSPARENCYOVERRIDE", old_transparency);

                Application.SetSystemVariable(
                    "BACKGROUNDPLOT", old_background);
            }
        }

        // The -PLOT answers both routes have in common, up to and
        // including "plot with lineweights".
        private static List<object> CommonPlotAnswers()
        {
            return new List<object>
            {
                "-plot",
                "Y",                // detailed plot configuration
                "",                 // layout name - use default
                FlowPathSettings.PlotDevice,   // output device
                FlowPathSettings.PlotPaper,
                "M",                // paper units: millimetres
                "L",                // orientation: landscape
                "Y",                // plot upside down
                "E",                // plot area: extents
                "F",                // scale: fit
                "C",                // offset: centre
                "Y",                // plot with plot styles
                FlowPathSettings.PlotStyle,   // plot style table
                "Y"                 // plot with lineweights
            };
        }

        private static void PlotPaperSpace(
            Editor editor,
            string pdf_file_name)
        {
            List<object> answers = CommonPlotAnswers();

            answers.AddRange(new object[]
            {
                "Y",                // scale lineweights
                "Y",                // plot paper space first
                "N",                // hide paper space objects
                pdf_file_name,
                "N",                // save changes to page setup
                "Y"                 // proceed with plot
            });

            editor.Command(answers.ToArray());
        }

        private static void PlotModelSpace(
            Editor editor,
            string pdf_file_name)
        {
            List<object> answers = CommonPlotAnswers();

            answers.AddRange(new object[]
            {
                "A",                // shade plot: as displayed
                pdf_file_name,
                "N",                // save changes to page setup
                "Y"                 // proceed with plot
            });

            editor.Command(answers.ToArray());
        }
    }
}
