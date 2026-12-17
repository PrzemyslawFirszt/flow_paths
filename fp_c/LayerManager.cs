using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;

namespace FlowPath
{
    public static class LayerManager
    {
        private sealed class LayerSpec
        {
            public readonly string Name;
            public readonly byte Red;
            public readonly byte Green;
            public readonly byte Blue;
            public readonly byte TransparencyPercent;
            public readonly LineWeight LineWeight;

            public LayerSpec(
                string name,
                byte red,
                byte green,
                byte blue,
                byte transparency_percent,
                LineWeight line_weight = LineWeight.ByLineWeightDefault)
            {
                Name = name;
                Red = red;
                Green = green;
                Blue = blue;
                TransparencyPercent = transparency_percent;
                LineWeight = line_weight;
            }
        }

        private static readonly LayerSpec[] layers =
        {
            new LayerSpec(
                FlowPathColours.CYAN_LAYER,
                FlowPathColours.CYAN_R,
                FlowPathColours.CYAN_G,
                FlowPathColours.CYAN_B, 60),

            new LayerSpec(
                FlowPathColours.ORANGE_LAYER,
                FlowPathColours.ORANGE_R,
                FlowPathColours.ORANGE_G,
                FlowPathColours.ORANGE_B, 60),

            new LayerSpec(
                FlowPathColours.GREEN_LAYER,
                FlowPathColours.GREEN_R,
                FlowPathColours.GREEN_G,
                FlowPathColours.GREEN_B, 60),

            new LayerSpec(
                FlowPathColours.MAGENTA_LAYER,
                FlowPathColours.MAGENTA_R,
                FlowPathColours.MAGENTA_G,
                FlowPathColours.MAGENTA_B, 60),

            new LayerSpec(
                FlowPathColours.BLUE_LAYER,
                FlowPathColours.BLUE_R,
                FlowPathColours.BLUE_G,
                FlowPathColours.BLUE_B, 60),

            new LayerSpec(
                FlowPathColours.DARK_GREEN_LAYER,
                FlowPathColours.DARK_GREEN_R,
                FlowPathColours.DARK_GREEN_G,
                FlowPathColours.DARK_GREEN_B, 60),

            new LayerSpec(
                FlowPathColours.VIOLET_LAYER,
                FlowPathColours.VIOLET_R,
                FlowPathColours.VIOLET_G,
                FlowPathColours.VIOLET_B, 0),

            new LayerSpec(
                FlowPathColours.LINES_CONT_LAYER,
                FlowPathColours.LINES_R,
                FlowPathColours.LINES_G,
                FlowPathColours.LINES_B, 60,
                LineWeight.LineWeight158),

            new LayerSpec(
                FlowPathColours.LINES_INTER_LAYER,
                FlowPathColours.LINES_R,
                FlowPathColours.LINES_G,
                FlowPathColours.LINES_B, 60,
                LineWeight.LineWeight158)
        };

        // Creates any missing Flow Path layers in the active document.
        public static void CreateLayers()
        {
            Document doc =
                Application.DocumentManager.MdiActiveDocument;

            if (doc != null)
                EnsureLayers(doc);
        }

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

            layer.Color =
                Color.FromRgb(
                    spec.Red,
                    spec.Green,
                    spec.Blue);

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
