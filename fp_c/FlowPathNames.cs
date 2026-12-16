namespace FlowPath
{
    public static class FlowPathNames
    {
        // Instrument blocks that can be marked start with this name.
        public const string INSTRUMENT_BLOCK_PREFIX = "PDV_INS";

        // Generated highlight block definitions are named prefix + state.
        public const string HIGHLIGHT_BLOCK_PREFIX = "FP_";

        // Attribute tag holding the optional Flow Path text.
        public const string TEXT_ATTRIBUTE_TAG = "FP_TEXT";

        // Highlight block references are inserted on this layer.
        public const string DEFAULT_LAYER = "0";

        // Fully opaque alpha. Layers are semi-transparent, so strokes
        // and text override the layer transparency with this value.
        public const byte OPAQUE_ALPHA = 255;

        // Block holding the Sequence/Step box and its two attributes.
        public const string HEADER_BLOCK = "FP_SEQUENCE_STEP";
    }
}
