namespace FlowPath
{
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

        public const byte LINES_R = 0;
        public const byte LINES_G = 128;
        public const byte LINES_B = 255;

        public const byte GREEN_R = 0;
        public const byte GREEN_G = 255;
        public const byte GREEN_B = 0;

        public const byte DARK_GREEN_R = 0;
        public const byte DARK_GREEN_G = 155;
        public const byte DARK_GREEN_B = 0;

        public const byte ORANGE_R = 255;
        public const byte ORANGE_G = 136;
        public const byte ORANGE_B = 97;

        public const byte CYAN_R = 0;
        public const byte CYAN_G = 225;
        public const byte CYAN_B = 255;

        public const byte BLUE_R = 50;
        public const byte BLUE_G = 50;
        public const byte BLUE_B = 255;

        public const byte VIOLET_R = 115;
        public const byte VIOLET_G = 46;
        public const byte VIOLET_B = 220;

        public const byte MAGENTA_R = 249;
        public const byte MAGENTA_G = 124;
        public const byte MAGENTA_B = 253;

        // Colour of a Flow Path layer, for drawing palette icons.
        public static System.Drawing.Color GetColor(string layer)
        {
            switch (layer)
            {
                case GREEN_LAYER:
                    return System.Drawing.Color.FromArgb(
                        GREEN_R, GREEN_G, GREEN_B);

                case DARK_GREEN_LAYER:
                    return System.Drawing.Color.FromArgb(
                        DARK_GREEN_R, DARK_GREEN_G, DARK_GREEN_B);

                case ORANGE_LAYER:
                    return System.Drawing.Color.FromArgb(
                        ORANGE_R, ORANGE_G, ORANGE_B);

                case CYAN_LAYER:
                    return System.Drawing.Color.FromArgb(
                        CYAN_R, CYAN_G, CYAN_B);

                case BLUE_LAYER:
                    return System.Drawing.Color.FromArgb(
                        BLUE_R, BLUE_G, BLUE_B);

                case VIOLET_LAYER:
                    return System.Drawing.Color.FromArgb(
                        VIOLET_R, VIOLET_G, VIOLET_B);

                case MAGENTA_LAYER:
                    return System.Drawing.Color.FromArgb(
                        MAGENTA_R, MAGENTA_G, MAGENTA_B);

                default:
                    throw new System.ArgumentException(
                        "Unknown layer: " + layer);
            }
        }
    }
}
