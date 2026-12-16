using System;

namespace FlowPath
{
    // Single definition of every Flow Path state. The palette list,
    // the palette icons and the hatch block geometry are all driven
    // from this table.
    public sealed class FlowPathState
    {
        public readonly string Code;
        public readonly string Description;
        public readonly string FillLayer;
        public readonly string OutlineLayer;
        public readonly bool Striped;
        public readonly bool Split;
        public readonly bool RequiresText;

        public FlowPathState(
            string code,
            string description,
            string fill_layer,
            string outline_layer,
            bool striped = false,
            bool split = false,
            bool requires_text = false)
        {
            Code = code;
            Description = description;
            FillLayer = fill_layer;
            OutlineLayer = outline_layer;
            Striped = striped;
            Split = split;
            RequiresText = requires_text;
        }
    }

    public static class FlowPathStates
    {
        public static readonly FlowPathState[] All =
        {
            new FlowPathState("O",
                "Valve open / component on",
                FlowPathColours.GREEN_LAYER,
                FlowPathColours.GREEN_LAYER),

            new FlowPathState("C",
                "Valve closed / component off",
                FlowPathColours.ORANGE_LAYER,
                FlowPathColours.ORANGE_LAYER),

            new FlowPathState("I",
                "Open / on in intermittent path",
                FlowPathColours.GREEN_LAYER,
                FlowPathColours.ORANGE_LAYER,
                striped: true),

            new FlowPathState("P",
                "Open / close based on setpoint",
                FlowPathColours.GREEN_LAYER,
                FlowPathColours.GREEN_LAYER,
                split: true,
                requires_text: true),

            new FlowPathState("V",
                "Control valve on main flow path",
                FlowPathColours.MAGENTA_LAYER,
                FlowPathColours.MAGENTA_LAYER,
                striped: true,
                requires_text: true),

            new FlowPathState("VI",
                "Control valve on intermittent path",
                FlowPathColours.MAGENTA_LAYER,
                FlowPathColours.DARK_GREEN_LAYER,
                striped: true,
                requires_text: true),

            new FlowPathState("M",
                "Instrument under monitoring",
                FlowPathColours.CYAN_LAYER,
                FlowPathColours.CYAN_LAYER),

            new FlowPathState("MI",
                "Monitoring on intermittent path",
                FlowPathColours.CYAN_LAYER,
                FlowPathColours.CYAN_LAYER,
                striped: true),

            new FlowPathState("SO",
                "Sequential opening in a step",
                FlowPathColours.GREEN_LAYER,
                FlowPathColours.GREEN_LAYER,
                requires_text: true),

            new FlowPathState("SC",
                "Sequential closing in a step",
                FlowPathColours.ORANGE_LAYER,
                FlowPathColours.ORANGE_LAYER,
                requires_text: true),

            new FlowPathState("ST",
                "Sequential timer operation",
                FlowPathColours.GREEN_LAYER,
                FlowPathColours.GREEN_LAYER,
                split: true,
                requires_text: true)
        };

        public static FlowPathState Find(string code)
        {
            foreach (FlowPathState state in All)
            {
                if (state.Code == code)
                    return state;
            }

            throw new InvalidOperationException(
                "Unsupported state: " + code);
        }
    }
}
