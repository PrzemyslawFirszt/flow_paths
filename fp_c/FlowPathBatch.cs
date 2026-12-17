using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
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

        // A batch that has not moved for this long is considered stuck
        // (a drawing that never answered, a dialog that was closed...).
        private const int STALE_SECONDS = 300;

        private static DateTime last_activity;

        // True while a batch is running.
        public static bool Running { get; private set; }

        public static bool IsStale
        {
            get
            {
                return Running &&
                    (DateTime.UtcNow - last_activity).TotalSeconds >
                    STALE_SECONDS;
            }
        }

        // Gives up on a stuck batch so a new one can be started.
        public static void Reset()
        {
            Running = false;
            queue = null;
            current = null;
            current_document = null;
        }

        // Starts the batch. Must run in application context (a Session
        // command).
        public static void Start(List<string> paths)
        {
            if (Running && !IsStale)
            {
                Message(
                    "\nA batch print is already running. " +
                    "If it is stuck, run FPRESET.");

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
            last_activity = DateTime.UtcNow;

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
                ShowPaperLayout();

                FlowPathPlot.PrintPdf(
                    current.Number.ToString("D" + digits) + " - ");

                printed++;
            }
            catch (System.Exception ex)
            {
                FlowPathLog.Error(
                    ActiveEditor(), "Print failed for " + current.Path, ex);
            }

            // Closing a drawing has to happen outside its own command.
            Application.DocumentManager.ExecuteInApplicationContext(
                AfterPlot, null);
        }

        // The plate and the drawing sheet live in the paper layout, so the
        // batch always plots that, whichever tab was active when the
        // drawing was saved.
        private static void ShowPaperLayout()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            string layout =
                FlowPathHeader.GetFirstPaperLayoutName(doc.Database);

            if (layout != null &&
                LayoutManager.Current.CurrentLayout != layout)
                LayoutManager.Current.CurrentLayout = layout;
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
                FlowPathLog.Error(
                    ActiveEditor(), "Could not close " + current.Path, ex);
            }

            Next();
        }

        private static void Next()
        {
            last_activity = DateTime.UtcNow;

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
                FlowPathLog.Error(
                    ActiveEditor(), "Could not open " + current.Path, ex);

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

        private static Autodesk.AutoCAD.EditorInput.Editor ActiveEditor()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;

            return doc != null ? doc.Editor : null;
        }

        private static void Message(string text)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;

            if (doc != null)
                doc.Editor.WriteMessage(text);
        }
    }
}
