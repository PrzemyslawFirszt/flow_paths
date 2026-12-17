using Autodesk.AutoCAD.ApplicationServices;
using System;
using System.Collections.Generic;
using System.IO;

namespace FlowPath
{
    // Saves a list of open drawings one after the other. A drawing can
    // only be saved with QSAVE while it is the active one, so each one
    // is activated and then "QSAVE FPSAVENEXT" runs in it; FPSAVENEXT
    // moves on to the next drawing.
    public static class FlowPathSaveAll
    {
        private static Queue<string> queue;
        private static Document original;
        private static Action<int, List<string>> done;
        private static string current;
        private static int saved;
        private static List<string> failed;

        // A chain that has not moved for this long is considered stuck
        // (for example QSAVE failed so FPSAVENEXT never ran).
        private const int STALE_SECONDS = 120;

        private static DateTime last_activity;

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

        // Gives up on a stuck chain so Save All can be started again.
        public static void Reset()
        {
            Running = false;
            queue = null;
            done = null;
        }

        // Must run in application context (a Session command).
        public static void Start(
            List<string> paths,
            Action<int, List<string>> when_done)
        {
            if (Running && !IsStale)
                return;

            queue = new Queue<string>(paths);
            done = when_done;
            original = Application.DocumentManager.MdiActiveDocument;
            saved = 0;
            failed = new List<string>();
            Running = true;
            last_activity = DateTime.UtcNow;

            Next();
        }

        // FPSAVENEXT: runs in the drawing that has just been saved.
        public static void SavedCurrent()
        {
            if (!Running)
                return;

            Document doc = Application.DocumentManager.MdiActiveDocument;

            // DBMOD is 0 after a successful save.
            bool still_modified = Convert.ToInt32(
                Application.GetSystemVariable("DBMOD")) != 0;

            if (doc != null && still_modified)
                failed.Add(Path.GetFileName(current) + " (not saved)");
            else
                saved++;

            Application.DocumentManager.ExecuteInApplicationContext(
                state => Next(), null);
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
                Document target = null;

                foreach (Document doc in Application.DocumentManager)
                {
                    if (string.Equals(
                        doc.Name, current,
                        StringComparison.OrdinalIgnoreCase))
                        target = doc;
                }

                if (target == null)
                {
                    failed.Add(Path.GetFileName(current) + " (not open)");
                    Next();
                    return;
                }

                Application.DocumentManager.MdiActiveDocument = target;

                target.SendStringToExecute(
                    "\x03\x03_.QSAVE _FPSAVENEXT ", true, false, false);
            }
            catch (System.Exception ex)
            {
                failed.Add(Path.GetFileName(current) + " (" + ex.Message + ")");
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

            if (done != null)
                done(saved, failed);
        }
    }
}
