using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;

namespace FlowPath
{
    // Copies picked objects in place onto a Flow Path line layer.
    public static class FlowPathLines
    {
        private const string DASH_LINETYPE = "FP_DASH50";
        private const double DASH_LINETYPE_SCALE = 0.5;

        public static void CopyToLayer(
            string layer_name,
            bool intermittent)
        {
            Document doc =
                Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            Editor editor = doc.Editor;

            LayerManager.EnsureLayers(doc);

            if (intermittent)
                EnsureLinetype(doc.Database);

            object old_lwdisplay =
                Application.GetSystemVariable("LWDISPLAY");

            try
            {
                Application.SetSystemVariable("LWDISPLAY", 1);

                editor.WriteMessage(
                    "\nSelect object to copy. ESC to finish.");

                while (true)
                {
                    PromptEntityResult selection =
                        editor.GetEntity("\nSelect object: ");

                    if (selection.Status != PromptStatus.OK)
                        break;

                    try
                    {
                        CopyEntity(
                            doc.Database,
                            selection.ObjectId,
                            layer_name,
                            intermittent);
                    }
                    catch (System.Exception ex)
                    {
                        editor.WriteMessage(
                            "\nFlow Path error: " + ex.Message);
                    }
                }
            }
            finally
            {
                Application.SetSystemVariable(
                    "LWDISPLAY", old_lwdisplay);
            }
        }

        private static void CopyEntity(
            Database db,
            ObjectId id,
            string layer_name,
            bool intermittent)
        {
            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                Entity source =
                    (Entity)tr.GetObject(id, OpenMode.ForRead);

                IdMapping mapping = new IdMapping();

                db.DeepCloneObjects(
                    new ObjectIdCollection { id },
                    source.OwnerId,
                    mapping,
                    false);

                Entity copy =
                    (Entity)tr.GetObject(
                        mapping[id].Value,
                        OpenMode.ForWrite);

                copy.Layer = layer_name;

                if (intermittent)
                {
                    copy.Linetype = DASH_LINETYPE;
                    copy.LinetypeScale = DASH_LINETYPE_SCALE;
                }

                tr.Commit();
            }
        }

        // FP_DASH50: 5 drawn, 5 gap (same as "A,5,-5").
        private static void EnsureLinetype(Database db)
        {
            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                LinetypeTable table =
                    (LinetypeTable)tr.GetObject(
                        db.LinetypeTableId,
                        OpenMode.ForRead);

                if (!table.Has(DASH_LINETYPE))
                {
                    table.UpgradeOpen();

                    LinetypeTableRecord record =
                        new LinetypeTableRecord();

                    record.Name = DASH_LINETYPE;
                    record.AsciiDescription = "FP Dash 50%";
                    record.PatternLength = 10;
                    record.NumDashes = 2;
                    record.SetDashLengthAt(0, 5);
                    record.SetDashLengthAt(1, -5);

                    table.Add(record);
                    tr.AddNewlyCreatedDBObject(record, true);
                }

                tr.Commit();
            }
        }
    }
}
