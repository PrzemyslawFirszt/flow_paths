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
        // Fixed text height, in drawing units.
        private const double TEXT_HEIGHT = 6;

        // Distance of the box top left from the paper top left.
        private const double PAPER_OFFSET = 10;

        // Left and right text inset, in text heights.
        private const double INSET_RATIO = 1.5;

        // Text line centres, in text heights down from the box top.
        private const double LINE1_CENTRE = 1.9;
        private const double LINE2_CENTRE = 3.2;

        // Box height, in text heights.
        private const double BOX_HEIGHT_RATIO = 5.0;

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

            Database db = doc.Database;

            // Paper space layout: the box is placed relative to the
            // top left of the paper. In model space there is no paper,
            // so the top left corner is picked instead.
            bool in_layout =
                Convert.ToInt32(
                    Application.GetSystemVariable("TILEMODE")) == 0;

            Point3d top_left;

            if (in_layout)
            {
                top_left = GetPaperTopLeft(db);
            }
            else
            {
                PromptPointResult pick = editor.GetPoint(
                    "\nSpecify top left corner of Sequence/Step box: ");

                if (pick.Status != PromptStatus.OK)
                    return;

                top_left = pick.Value;
            }

            double left = top_left.X + (in_layout ? PAPER_OFFSET : 0);
            double top = top_left.Y - (in_layout ? PAPER_OFFSET : 0);

            double inset = TEXT_HEIGHT * INSET_RATIO;

            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                EnsureRegApp(tr, db);

                BlockTableRecord space =
                    (BlockTableRecord)tr.GetObject(
                        in_layout
                            ? GetLayoutSpaceId(tr)
                            : db.CurrentSpaceId,
                        OpenMode.ForWrite);

                EraseExisting(tr, space);

                DBText line1 = AddText(tr, space,
                    "SEQUENCE: " + sequence,
                    left + inset,
                    top - TEXT_HEIGHT * LINE1_CENTRE);

                DBText line2 = AddText(tr, space,
                    "STEP: " + step,
                    left + inset,
                    top - TEXT_HEIGHT * LINE2_CENTRE);

                // Size the box to the widest line of text.
                double text_width = Math.Max(
                    GetWidth(line1),
                    GetWidth(line2));

                double width = text_width + 2 * inset;
                double height = TEXT_HEIGHT * BOX_HEIGHT_RATIO;

                double right = left + width;
                double bottom = top - height;

                ObjectId fill_id = FlowPathHatch.AddFill(
                    tr, space,
                    left, bottom, width, height,
                    FlowPathColours.CYAN_LAYER);

                Tag(tr, fill_id);

                Polyline border = new Polyline(4);

                border.AddVertexAt(0,
                    new Point2d(left, bottom), 0, 0, 0);

                border.AddVertexAt(1,
                    new Point2d(right, bottom), 0, 0, 0);

                border.AddVertexAt(2,
                    new Point2d(right, top), 0, 0, 0);

                border.AddVertexAt(3,
                    new Point2d(left, top), 0, 0, 0);

                border.Closed = true;

                Style(border);
                border.LineWeight = LineWeight.LineWeight050;
                Append(tr, space, border);

                // Keep the fill behind the drawing.
                DrawOrderTable draw_order =
                    (DrawOrderTable)tr.GetObject(
                        space.DrawOrderTableId, OpenMode.ForWrite);

                draw_order.MoveToBottom(
                    new ObjectIdCollection { fill_id });

                tr.Commit();
            }
        }

        private static ObjectId GetLayoutSpaceId(Transaction tr)
        {
            LayoutManager layouts = LayoutManager.Current;

            Layout layout =
                (Layout)tr.GetObject(
                    layouts.GetLayoutId(layouts.CurrentLayout),
                    OpenMode.ForRead);

            return layout.BlockTableRecordId;
        }

        // Top left of the paper in paper space coordinates. Assumes a
        // full bleed paper size (no unprintable margins).
        private static Point3d GetPaperTopLeft(Database db)
        {
            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                LayoutManager layouts = LayoutManager.Current;

                Layout layout =
                    (Layout)tr.GetObject(
                        layouts.GetLayoutId(layouts.CurrentLayout),
                        OpenMode.ForRead);

                Point2d size = layout.PlotPaperSize;

                bool rotated =
                    layout.PlotRotation == PlotRotation.Degrees090 ||
                    layout.PlotRotation == PlotRotation.Degrees270;

                double paper_height = rotated ? size.X : size.Y;

                tr.Commit();

                return new Point3d(0, paper_height, 0);
            }
        }

        private static double GetWidth(DBText text)
        {
            Extents3d extents = text.GeometricExtents;

            return extents.MaxPoint.X - extents.MinPoint.X;
        }


        private static DBText AddText(
            Transaction tr,
            BlockTableRecord space,
            string text,
            double x,
            double y)
        {
            DBText item = new DBText();

            item.SetDatabaseDefaults();
            item.TextString = text;
            item.Height = TEXT_HEIGHT;
            item.HorizontalMode = TextHorizontalMode.TextLeft;
            item.VerticalMode = TextVerticalMode.TextVerticalMid;
            item.AlignmentPoint = new Point3d(x, y, 0);

            Style(item);
            Append(tr, space, item);

            return item;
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
