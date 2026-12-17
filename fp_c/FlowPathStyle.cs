using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;

namespace FlowPath
{
    public static class FlowPathStyle
    {
        // Colour from the layer and fully opaque. The Flow Path layers are
        // semi-transparent (for the fills); strokes and text must not be.
        public static void SetOpaque(Entity entity, string layer)
        {
            entity.Layer = layer;
            entity.ColorIndex = 256;
            entity.Transparency =
                new Transparency(FlowPathNames.OPAQUE_ALPHA);
        }
    }
}
