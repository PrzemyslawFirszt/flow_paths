using Autodesk.AutoCAD.EditorInput;
using System;
using System.IO;

namespace FlowPath
{
    // One way to report an error: a short message on the command line
    // and the full details (stack trace) in a log file, so a tester can
    // send the file instead of copying text from AutoCAD.
    public static class FlowPathLog
    {
        public static string LogPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "FlowPath",
                    "FlowPath.log");
            }
        }

        public static void Error(
            Editor editor,
            string context,
            Exception ex)
        {
            bool logged = Append(context, ex);

            if (editor == null)
                return;

            editor.WriteMessage(
                "\n" + context + ": " + ex.Message +
                (logged ? "  (details: " + LogPath + ")" : ""));
        }

        private static bool Append(string context, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath));

                File.AppendAllText(
                    LogPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " +
                    context + "\r\n" + ex + "\r\n\r\n");

                return true;
            }
            catch (Exception)
            {
                // Logging must never cause a second error.
                return false;
            }
        }
    }
}
