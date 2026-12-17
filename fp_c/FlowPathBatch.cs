using Autodesk.AutoCAD.ApplicationServices;
using System;
using System.Collections.Generic;
using System.IO;

namespace FlowPath
{
    // Prints a list of drawings to PDF one after the other with PFP.
    // -PLOT only works on the active drawing, so each file is opened,
    // plotted by FPBATCHPLOT, closed, and then the next one is opened.
    // The PDFs are numbered ("01 - NAME.pdf") so they sort in list order.
    public static class FlowPathBatch
    {
        private sealed class Job
        {
            public string Path;
            public int Number;
        }

        private static Queue<Job> queue;
        private static Job current;
        private static Document current_document;
        private static bool opened_by_batch;
        private static Document original;
        private static int digits;
        private static int printed;
        private static int total;

        // True while a batch is running.
        public static bool Running { get; private set; }

        // Starts the batch. Must run in application context (a Session
        // command).
        public static void Start(List<string> paths)
        {
            if (Running)
            {
                Message("\nA batch print is already running.");
                return;
            }

            if (paths.Count == 0)
            {
                Message("\nThe list has no drawings to print.");
                return;
            }

            queue = new Queue<Job>();

            for (int i = 0; i < paths.Count; i++)
                queue.Enqueue(new Job { Path = paths[i], Number = i + 1 });

            digits = Math.Max(2, paths.Count.ToString().Length);
            total = paths.Count;
            printed = 0;
            original = Application.DocumentManager.MdiActiveDocument;
            Running = true;

            Message("\nPrinting " + total + " drawing(s) to " +
                FlowPathSettings.PdfFolder);

            Next();
        }

        // FPBATCHPLOT: runs in the document opened by the batch.
        public static void PlotCurrent()
        {
            if (!Running || current == null)
                return;

            try
            {
                FlowPathPlot.PrintPdf(
                    current.Number.ToString("D" + digits) + " - ");

                printed++;
            }
            catch (System.Exception ex)
            {
                Message("\nPrint failed for " + current.Path + ": " +
                    ex.Message);
            }

            // Closing a drawing has to happen outside its own command.
            Application.DocumentManager.ExecuteInApplicationContext(
                AfterPlot, null);
        }

        private static void AfterPlot(object state)
        {
            try
            {
                if (opened_by_batch && current_document != null)
                    current_document.CloseAndDiscard();
            }
            catch (System.Exception ex)
            {
                Message("\nCould not close " + current.Path + ": " +
                    ex.Message);
            }

            Next();
        }

        private static void Next()
        {
            if (queue.Count == 0)
            {
                Finish();
                return;
            }

            current = queue.Dequeue();

            try
            {
                DocumentCollection documents = Application.DocumentManager;

                current_document = FindOpen(documents, current.Path);
                opened_by_batch = current_document == null;

                if (opened_by_batch)
                    current_document = documents.Open(current.Path, true);

                documents.MdiActiveDocument = current_document;

                current_document.SendStringToExecute(
                    "\x03\x03_FPBATCHPLOT ", true, false, false);
            }
            catch (System.Exception ex)
            {
                Message("\nCould not open " + current.Path + ": " +
                    ex.Message);

                Next();
            }
        }

        private static void Finish()
        {
            Running = false;

            try
            {
                if (original != null && !original.IsDisposed)
                    Application.DocumentManager.MdiActiveDocument = original;
            }
            catch (System.Exception)
            {
                // The original drawing is gone; leave whatever is active.
            }

            Message("\nPrinted " + printed + " of " + total +
                " drawing(s) to " + FlowPathSettings.PdfFolder);

            current = null;
            current_document = null;
        }

        private static Document FindOpen(
            DocumentCollection documents,
            string path)
        {
            foreach (Document document in documents)
            {
                if (string.Equals(
                    document.Name, path, StringComparison.OrdinalIgnoreCase))
                    return document;
            }

            return null;
        }

        private static void Message(string text)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;

            if (doc != null)
                doc.Editor.WriteMessage(text);
        }
    }
}
