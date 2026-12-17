using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;

namespace FlowPath
{
    public static class LayerManager
    {
        // What a layer needs beyond its colour (see FlowPathColours).
        private sealed class LayerSpec
        {
            public readonly string Name;
            public readonly byte TransparencyPercent;
            public readonly LineWeight LineWeight;

            public LayerSpec(
                string name,
                byte transparency_percent,
                LineWeight line_weight = LineWeight.ByLineWeightDefault)
            {
                Name = name;
                TransparencyPercent = transparency_percent;
                LineWeight = line_weight;
            }
        }

        private static readonly LayerSpec[] layers =
        {
            new LayerSpec(FlowPathColours.CYAN_LAYER, 60),
            new LayerSpec(FlowPathColours.ORANGE_LAYER, 60),
            new LayerSpec(FlowPathColours.GREEN_LAYER, 60),
            new LayerSpec(FlowPathColours.MAGENTA_LAYER, 60),
            new LayerSpec(FlowPathColours.BLUE_LAYER, 60),
            new LayerSpec(FlowPathColours.DARK_GREEN_LAYER, 60),
            new LayerSpec(FlowPathColours.VIOLET_LAYER, 0),

            new LayerSpec(
                FlowPathColours.LINES_CONT_LAYER, 60,
                LineWeight.LineWeight158),

            new LayerSpec(
                FlowPathColours.LINES_INTER_LAYER, 60,
                LineWeight.LineWeight158)
        };

        // Creates any missing Flow Path layers in the given document.
        public static void EnsureLayers(Document doc)
        {
            bool created;

            using (doc.LockDocument())
            {
                created = EnsureLayers(doc.Database);
            }

            if (created)
                doc.Editor.Regen();
        }

        // Creates any missing Flow Path layers in a database. Returns
        // true if a layer was created.
        public static bool EnsureLayers(Database db)
        {
            bool created = false;

            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                LayerTable layer_table =
                    (LayerTable)tr.GetObject(
                        db.LayerTableId,
                        OpenMode.ForRead);

                foreach (LayerSpec spec in layers)
                {
                    if (CreateLayer(tr, layer_table, spec))
                        created = true;
                }

                tr.Commit();
            }

            return created;
        }

        private static bool CreateLayer(
            Transaction tr,
            LayerTable layer_table,
            LayerSpec spec)
        {
            if (layer_table.Has(spec.Name))
                return false;

            layer_table.UpgradeOpen();

            LayerTableRecord layer =
                new LayerTableRecord();

            layer.Name = spec.Name;

            layer_table.Add(layer);
            tr.AddNewlyCreatedDBObject(layer, true);

            System.Drawing.Color colour =
                FlowPathColours.GetColor(spec.Name);

            layer.Color =
                Color.FromRgb(colour.R, colour.G, colour.B);

            byte alpha =
                (byte)(255 -
                    ((255 * spec.TransparencyPercent) / 100));

            layer.LineWeight = spec.LineWeight;

            layer.Transparency =
                new Transparency(alpha);

            return true;
        }
    }
}
