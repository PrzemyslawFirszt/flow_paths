using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using System;
using System.Collections.Generic;

namespace FlowPath
{
    // Draws the "SEQUENCE / STEP" box: a cyan filled rectangle with a
    // blue border and two lines of blue text. Placing it again replaces
    // the previous box in the same space.
    public static class FlowPathHeader
    {
        // Text height as a fraction of the box height.
        private const double TEXT_HEIGHT_RATIO = 0.2;

        // Text left inset, in text heights.
        private const double TEXT_INSET = 1.5;

        // Text line centres, measured down from the top of the box.
        private const double LINE1_POSITION = 0.38;
        private const double LINE2_POSITION = 0.64;

        public static void Place()
        {
            Document doc =
                Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            Editor editor = doc.Editor;

            string sequence =
                FlowPathSettings.Sequence.Trim().ToUpperInvariant();

            string step =
                FlowPathSettings.Step.Trim().ToUpperInvariant();

            if (sequence.Length == 0 && step.Length == 0)
            {
                editor.WriteMessage(
                    "\nEnter Sequence and/or Step in the Flow Path palette first.");

                return;
            }

            LayerManager.EnsureLayers(doc);

            PromptPointResult first = editor.GetPoint(
                "\nSpecify first corner of Sequence/Step box: ");

            if (first.Status != PromptStatus.OK)
                return;

            PromptPointResult second = editor.GetCorner(
                "\nSpecify opposite corner: ", first.Value);

            if (second.Status != PromptStatus.OK)
                return;

            double min_x = Math.Min(first.Value.X, second.Value.X);
            double max_x = Math.Max(first.Value.X, second.Value.X);
            double min_y = Math.Min(first.Value.Y, second.Value.Y);
            double max_y = Math.Max(first.Value.Y, second.Value.Y);

            double width = max_x - min_x;
            double height = max_y - min_y;

            if (width <= 1e-9 || height <= 1e-9)
            {
                editor.WriteMessage("\nThe box has zero size.");
                return;
            }

            Database db = doc.Database;

            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                EnsureRegApp(tr, db);

                BlockTableRecord space =
                    (BlockTableRecord)tr.GetObject(
                        db.CurrentSpaceId, OpenMode.ForWrite);

                EraseExisting(tr, space);

                ObjectId fill_id = FlowPathHatch.AddFill(
                    tr, space,
                    min_x, min_y, width, height,
                    FlowPathColours.CYAN_LAYER);

                Tag(tr, fill_id);

                Polyline border = new Polyline(4);

                border.AddVertexAt(0,
                    new Point2d(min_x, min_y), 0, 0, 0);

                border.AddVertexAt(1,
                    new Point2d(max_x, min_y), 0, 0, 0);

                border.AddVertexAt(2,
                    new Point2d(max_x, max_y), 0, 0, 0);

                border.AddVertexAt(3,
                    new Point2d(min_x, max_y), 0, 0, 0);

                border.Closed = true;

                Style(border);
                border.LineWeight = LineWeight.LineWeight050;
                Append(tr, space, border);

                double text_height = height * TEXT_HEIGHT_RATIO;
                double text_x = min_x + text_height * TEXT_INSET;

                AddText(tr, space,
                    "SEQUENCE: " + sequence,
                    text_x,
                    max_y - height * LINE1_POSITION,
                    text_height);

                AddText(tr, space,
                    "STEP: " + step,
                    text_x,
                    max_y - height * LINE2_POSITION,
                    text_height);

                // Keep the fill behind the drawing.
                DrawOrderTable draw_order =
                    (DrawOrderTable)tr.GetObject(
                        space.DrawOrderTableId, OpenMode.ForWrite);

                draw_order.MoveToBottom(
                    new ObjectIdCollection { fill_id });

                tr.Commit();
            }
        }

        private static void AddText(
            Transaction tr,
            BlockTableRecord space,
            string text,
            double x,
            double y,
            double height)
        {
            DBText item = new DBText();

            item.SetDatabaseDefaults();
            item.TextString = text;
            item.Height = height;
            item.HorizontalMode = TextHorizontalMode.TextLeft;
            item.VerticalMode = TextVerticalMode.TextVerticalMid;
            item.AlignmentPoint = new Point3d(x, y, 0);

            Style(item);
            Append(tr, space, item);
        }

        // Blue, opaque regardless of the layer transparency.
        private static void Style(Entity entity)
        {
            entity.Layer = FlowPathColours.BLUE_LAYER;
            entity.ColorIndex = 256;
            entity.Transparency =
                new Transparency(FlowPathNames.OPAQUE_ALPHA);
        }

        private static void Append(
            Transaction tr,
            BlockTableRecord space,
            Entity entity)
        {
            space.AppendEntity(entity);
            tr.AddNewlyCreatedDBObject(entity, true);
            Tag(tr, entity.ObjectId);
        }

        private static void Tag(Transaction tr, ObjectId id)
        {
            Entity entity =
                (Entity)tr.GetObject(id, OpenMode.ForWrite);

            entity.XData = new ResultBuffer(
                new TypedValue(
                    (int)DxfCode.ExtendedDataRegAppName,
                    FlowPathNames.HEADER_XDATA_APP),
                new TypedValue(
                    (int)DxfCode.ExtendedDataAsciiString,
                    "SEQUENCE_STEP"));
        }

        private static void EnsureRegApp(
            Transaction tr,
            Database db)
        {
            RegAppTable table =
                (RegAppTable)tr.GetObject(
                    db.RegAppTableId, OpenMode.ForRead);

            if (table.Has(FlowPathNames.HEADER_XDATA_APP))
                return;

            table.UpgradeOpen();

            RegAppTableRecord record = new RegAppTableRecord();
            record.Name = FlowPathNames.HEADER_XDATA_APP;

            table.Add(record);
            tr.AddNewlyCreatedDBObject(record, true);
        }

        private static void EraseExisting(
            Transaction tr,
            BlockTableRecord space)
        {
            List<ObjectId> old = new List<ObjectId>();

            foreach (ObjectId id in space)
            {
                Entity entity =
                    tr.GetObject(id, OpenMode.ForRead) as Entity;

                if (entity == null)
                    continue;

                using (ResultBuffer data =
                    entity.GetXDataForApplication(
                        FlowPathNames.HEADER_XDATA_APP))
                {
                    if (data != null)
                        old.Add(id);
                }
            }

            foreach (ObjectId id in old)
                tr.GetObject(id, OpenMode.ForWrite).Erase();
        }
    }
}
