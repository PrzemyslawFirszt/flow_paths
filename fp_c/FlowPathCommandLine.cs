using Autodesk.AutoCAD.ApplicationServices;

namespace FlowPath
{
    // Starts an AutoCAD command from the palette.
    public static class FlowPathCommandLine
    {
        // Cancels whatever is running, then runs the command in the
        // active drawing.
        public static void Run(string command)
        {
            Document doc =
                Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            doc.SendStringToExecute(
                "\x03\x03_" + command + " ", true, false, false);
        }
    }
}
