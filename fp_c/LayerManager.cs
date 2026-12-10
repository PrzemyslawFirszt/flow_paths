using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;

namespace FlowPath
{
    public static class LayerManager
    {
        public static void CreateLayers()
        {
            Document doc =
                Application.DocumentManager.MdiActiveDocument;

            Database db = doc.Database;

            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                LayerTable layer_table =
                    (LayerTable)tr.GetObject(
                        db.LayerTableId,
                        OpenMode.ForRead);

                CreateLayer(
                    tr,
                    layer_table,
                    FlowPathColours.CYAN_LAYER,
                    FlowPathColours.CYAN_R,
                    FlowPathColours.CYAN_G,
                    FlowPathColours.CYAN_B,
                    60);

                CreateLayer(
                    tr,
                    layer_table,
                    FlowPathColours.ORANGE_LAYER,
                    FlowPathColours.ORANGE_R,
                    FlowPathColours.ORANGE_G,
                    FlowPathColours.ORANGE_B,
                    60);

                CreateLayer(
                    tr,
                    layer_table,
                    FlowPathColours.GREEN_LAYER,
                    FlowPathColours.GREEN_R,
                    FlowPathColours.GREEN_G,
                    FlowPathColours.GREEN_B,
                    60);

                CreateLayer(
                    tr,
                    layer_table,
                    FlowPathColours.MAGENTA_LAYER,
                    FlowPathColours.MAGENTA_R,
                    FlowPathColours.MAGENTA_G,
                    FlowPathColours.MAGENTA_B,
                    60);

                CreateLayer(
                    tr,
                    layer_table,
                    FlowPathColours.BLUE_LAYER,
                    FlowPathColours.BLUE_R,
                    FlowPathColours.BLUE_G,
                    FlowPathColours.BLUE_B,
                    60);

                CreateLayer(
                    tr,
                    layer_table,
                    FlowPathColours.DARK_GREEN_LAYER,
                    FlowPathColours.DARK_GREEN_R,
                    FlowPathColours.DARK_GREEN_G,
                    FlowPathColours.DARK_GREEN_B,
                    60);

                CreateLayer(
                    tr,
                    layer_table,
                    FlowPathColours.VIOLET_LAYER,
                    FlowPathColours.VIOLET_R,
                    FlowPathColours.VIOLET_G,
                    FlowPathColours.VIOLET_B,
                    0);

                tr.Commit();
            }

            doc.Editor.Regen();
        }

        private static void CreateLayer(
            Transaction tr,
            LayerTable layer_table,
            string layer_name,
            byte red,
            byte green,
            byte blue,
            byte transparency_percent)
        {
            if (layer_table.Has(layer_name))
                return;

            layer_table.UpgradeOpen();

            LayerTableRecord layer =
                new LayerTableRecord();

            layer.Name = layer_name;

            layer_table.Add(layer);
            tr.AddNewlyCreatedDBObject(layer, true);

            layer.Color =
                Color.FromRgb(
                    red,
                    green,
                    blue);

            byte alpha =
                (byte)(255 -
                    ((255 * transparency_percent) / 100));

            layer.Transparency =
                new Transparency(alpha);
        }

    }
}
