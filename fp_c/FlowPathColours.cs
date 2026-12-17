using System;

namespace FlowPath
{
    // The Flow Path layers and their colours, defined once. The layers in
    // the drawing (LayerManager) and the palette icons both read this table.
    public static class FlowPathColours
    {
        public const string GREEN_LAYER = "FP_GREEN";
        public const string ORANGE_LAYER = "FP_ORANGE";
        public const string BLUE_LAYER = "FP_BLUE";
        public const string VIOLET_LAYER = "FP_VIOLET";
        public const string CYAN_LAYER = "FP_CYAN";
        public const string MAGENTA_LAYER = "FP_MAGENTA";
        public const string DARK_GREEN_LAYER = "FP_DARK_GREEN";

        public const string LINES_CONT_LAYER = "FP_LINES_CONT";
        public const string LINES_INTER_LAYER = "FP_LINES_INTER";

        private sealed class Entry
        {
            public readonly string Layer;
            public readonly System.Drawing.Color Colour;

            public Entry(string layer, byte red, byte green, byte blue)
            {
                Layer = layer;
                Colour = System.Drawing.Color.FromArgb(red, green, blue);
            }
        }

        private static readonly Entry[] table =
        {
            new Entry(GREEN_LAYER, 0, 255, 0),
            new Entry(DARK_GREEN_LAYER, 0, 155, 0),
            new Entry(ORANGE_LAYER, 255, 136, 97),
            new Entry(CYAN_LAYER, 0, 225, 255),
            new Entry(BLUE_LAYER, 50, 50, 255),
            new Entry(VIOLET_LAYER, 115, 46, 220),
            new Entry(MAGENTA_LAYER, 249, 124, 253),
            new Entry(LINES_CONT_LAYER, 0, 128, 255),
            new Entry(LINES_INTER_LAYER, 0, 128, 255)
        };

        // Colour of a Flow Path layer.
        public static System.Drawing.Color GetColor(string layer)
        {
            foreach (Entry entry in table)
            {
                if (entry.Layer == layer)
                    return entry.Colour;
            }

            throw new ArgumentException("Unknown layer: " + layer);
        }
    }
}
