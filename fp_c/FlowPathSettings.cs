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

        public static string PdfFolder { get; set; } = @"C:\DSG\PDFS";
    }
}
