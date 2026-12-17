using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using System;
using System.Collections.Generic;

namespace FlowPath
{
    // The "SEQUENCE / STEP" box: a cyan filled rectangle with a blue
    // border and two lines of blue text, stored as the block
    // FP_SEQUENCE_STEP with SEQUENCE and STEP attributes. The block
    // definition is rebuilt on every placement so the box always fits
    // the text. Placing it again replaces the previous reference in the
    // same space.
    public static class FlowPathHeader
    {
        private const string SEQUENCE_TAG = "SEQUENCE";
        private const string STEP_TAG = "STEP";

        // Attribute values start with these labels.
        private const string SEQUENCE_LABEL = "SEQUENCE: ";
        private const string STEP_LABEL = "STEP: ";

        // Fixed text height, in drawing units.
        private const double TEXT_HEIGHT = 9;

        // Distance of the box top left from the paper top left.
        private const double PAPER_OFFSET = 10;

        // Left and right text inset, in text heights.
        private const double INSET_RATIO = 1.5;

        // Text line centres, in text heights down from the box top.
        private const double LINE1_CENTRE = 1.9;
        private const double LINE2_CENTRE = 3.2;

        // Box height, in text heights.
        private const double BOX_HEIGHT_RATIO = 5.0;

        // Places the plate using the Sequence and Step from the palette.
        // Returns false if nothing was placed.
        public static bool Place()
        {
            return Place(FlowPathSettings.Sequence, FlowPathSettings.Step);
        }

        // Places the plate in the active drawing: in a layout it goes
        // 10, 10 from the top left of the paper; in model space the top
        // left corner is picked. Replaces any previous plate.
        public static bool Place(string sequence_text, string step_text)
        {
            Document doc =
                Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return false;

            Editor editor = doc.Editor;

            string sequence = sequence_text.Trim().ToUpperInvariant();
            string step = step_text.Trim().ToUpperInvariant();

            if (sequence.Length == 0 && step.Length == 0)
            {
                editor.WriteMessage(
                    "\nEnter Sequence and/or Step in the Flow Path palette first.");

                return false;
            }

            LayerManager.EnsureLayers(doc);

            Database db = doc.Database;

            bool in_layout = IsLayout();

            Point3d position;
            ObjectId space_id;

            if (in_layout)
            {
                LayoutManager layouts = LayoutManager.Current;
                ObjectId layout_id =
                    layouts.GetLayoutId(layouts.CurrentLayout);

                position = GetPlatePosition(db, layout_id);
                space_id = GetLayoutSpaceId(db, layout_id);
            }
            else
            {
                PromptPointResult pick = editor.GetPoint(
                    "\nSpecify top left corner of Sequence/Step box: ");

                if (pick.Status != PromptStatus.OK)
                    return false;

                position = pick.Value;
                space_id = db.CurrentSpaceId;
            }

            using (doc.LockDocument())
            {
                PlaceIn(db, space_id, position, sequence, step);
            }

            return true;
        }

        // Puts the plate on a drawing file that is not open, so it
        // matches the file's sequence and step. The file is saved in
        // place. Returns false if the drawing has no paper space layout.
        public static bool ApplyToFile(
            string path,
            string sequence_text,
            string step_text)
        {
            string sequence = sequence_text.Trim().ToUpperInvariant();
            string step = step_text.Trim().ToUpperInvariant();

            Database previous = HostApplicationServices.WorkingDatabase;

            using (Database db = new Database(false, true))
            {
                db.ReadDwgFile(
                    path, FileOpenMode.OpenForReadAndAllShare, true, "");

                db.CloseInput(true);

                // New entities take their defaults from this database.
                HostApplicationServices.WorkingDatabase = db;

                try
                {
                    ObjectId layout_id = FindPaperLayout(db);

                    if (layout_id.IsNull)
                        return false;

                    LayerManager.EnsureLayers(db);

                    PlaceIn(
                        db,
                        GetLayoutSpaceId(db, layout_id),
                        GetPlatePosition(db, layout_id),
                        sequence,
                        step);

                    db.SaveAs(path, DwgVersion.Current);
                }
                finally
                {
                    HostApplicationServices.WorkingDatabase = previous;
                }
            }

            return true;
        }

        private static void PlaceIn(
            Database db,
            ObjectId space_id,
            Point3d position,
            string sequence,
            string step)
        {
            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                BlockTableRecord space =
                    (BlockTableRecord)tr.GetObject(
                        space_id, OpenMode.ForWrite);

                ObjectId definition_id = GetOrCreateDefinition(tr, db);

                EraseReferences(tr, space, definition_id);

                BuildDefinition(
                    tr,
                    definition_id,
                    SEQUENCE_LABEL + sequence,
                    STEP_LABEL + step);

                InsertReference(
                    tr,
                    space,
                    definition_id,
                    position,
                    SEQUENCE_LABEL + sequence,
                    STEP_LABEL + step);

                tr.Commit();
            }
        }

        // Reads Sequence and Step from the block in the drawing into
        // FlowPathSettings. Returns false if the drawing has none.
        public static bool LoadFromDrawing(Document doc)
        {
            if (doc == null)
                return false;

            Database db = doc.Database;

            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                BlockTable block_table =
                    (BlockTable)tr.GetObject(
                        db.BlockTableId, OpenMode.ForRead);

                if (!block_table.Has(FlowPathNames.HEADER_BLOCK))
                    return false;

                BlockTableRecord definition =
                    (BlockTableRecord)tr.GetObject(
                        block_table[FlowPathNames.HEADER_BLOCK],
                        OpenMode.ForRead);

                // The plate in the current space wins; otherwise any plate.
                ObjectId current_space = IsLayout()
                    ? GetCurrentLayoutSpaceId(tr)
                    : db.CurrentSpaceId;

                BlockReference found = null;

                foreach (ObjectId id in
                    definition.GetBlockReferenceIds(true, true))
                {
                    if (id.IsErased)
                        continue;

                    BlockReference reference =
                        tr.GetObject(id, OpenMode.ForRead)
                        as BlockReference;

                    if (reference == null)
                        continue;

                    BlockTableRecord owner =
                        (BlockTableRecord)tr.GetObject(
                            reference.OwnerId, OpenMode.ForRead);

                    if (!owner.IsLayout)
                        continue;

                    found = reference;

                    if (reference.OwnerId == current_space)
                        break;
                }

                if (found == null)
                    return false;

                ReadAttributes(tr, found);

                return true;
            }
        }

        private static void ReadAttributes(
            Transaction tr,
            BlockReference reference)
        {
            foreach (ObjectId id in reference.AttributeCollection)
            {
                AttributeReference attribute =
                    (AttributeReference)tr.GetObject(
                        id, OpenMode.ForRead);

                if (attribute.Tag == SEQUENCE_TAG)
                {
                    FlowPathSettings.Sequence =
                        StripLabel(attribute.TextString, SEQUENCE_LABEL);
                }
                else if (attribute.Tag == STEP_TAG)
                {
                    FlowPathSettings.Step =
                        StripLabel(attribute.TextString, STEP_LABEL);
                }
            }
        }

        private static string StripLabel(string value, string label)
        {
            if (value.StartsWith(
                label, StringComparison.OrdinalIgnoreCase))
                return value.Substring(label.Length);

            return value;
        }

        private static bool IsLayout()
        {
            return Convert.ToInt32(
                Application.GetSystemVariable("TILEMODE")) == 0;
        }

        private static ObjectId GetOrCreateDefinition(
            Transaction tr,
            Database db)
        {
            BlockTable block_table =
                (BlockTable)tr.GetObject(
                    db.BlockTableId, OpenMode.ForRead);

            if (block_table.Has(FlowPathNames.HEADER_BLOCK))
                return block_table[FlowPathNames.HEADER_BLOCK];

            block_table.UpgradeOpen();

            BlockTableRecord definition = new BlockTableRecord();
            definition.Name = FlowPathNames.HEADER_BLOCK;
            definition.Origin = Point3d.Origin;

            ObjectId id = block_table.Add(definition);
            tr.AddNewlyCreatedDBObject(definition, true);

            return id;
        }

        private static void EraseReferences(
            Transaction tr,
            BlockTableRecord space,
            ObjectId definition_id)
        {
            BlockTableRecord definition =
                (BlockTableRecord)tr.GetObject(
                    definition_id, OpenMode.ForRead);

            // Asks the block for its references instead of scanning the
            // whole space (a model space can hold thousands of objects).
            List<ObjectId> old = new List<ObjectId>();

            foreach (ObjectId id in
                definition.GetBlockReferenceIds(true, true))
            {
                if (id.IsErased)
                    continue;

                BlockReference reference =
                    tr.GetObject(id, OpenMode.ForRead)
                    as BlockReference;

                if (reference != null &&
                    reference.OwnerId == space.ObjectId)
                    old.Add(id);
            }

            foreach (ObjectId id in old)
                tr.GetObject(id, OpenMode.ForWrite).Erase();
        }

        // Rebuilds the block contents. The origin is the top left of
        // the box; the box extends right and down from it.
        private static void BuildDefinition(
            Transaction tr,
            ObjectId definition_id,
            string sequence_text,
            string step_text)
        {
            BlockTableRecord definition =
                (BlockTableRecord)tr.GetObject(
                    definition_id, OpenMode.ForWrite);

            List<ObjectId> old = new List<ObjectId>();

            foreach (ObjectId id in definition)
                old.Add(id);

            foreach (ObjectId id in old)
                tr.GetObject(id, OpenMode.ForWrite).Erase();

            double inset = TEXT_HEIGHT * INSET_RATIO;

            double text_width = Math.Max(
                MeasureWidth(tr, definition, sequence_text),
                MeasureWidth(tr, definition, step_text));

            double width = text_width + 2 * inset;
            double height = TEXT_HEIGHT * BOX_HEIGHT_RATIO;

            FlowPathHatch.AddFill(
                tr, definition,
                0, -height, width, height,
                FlowPathColours.CYAN_LAYER);

            Polyline border = new Polyline(4);

            border.AddVertexAt(0,
                new Point2d(0, -height), 0, 0, 0);

            border.AddVertexAt(1,
                new Point2d(width, -height), 0, 0, 0);

            border.AddVertexAt(2,
                new Point2d(width, 0), 0, 0, 0);

            border.AddVertexAt(3,
                new Point2d(0, 0), 0, 0, 0);

            border.Closed = true;

            Style(border);
            border.LineWeight = LineWeight.LineWeight050;

            definition.AppendEntity(border);
            tr.AddNewlyCreatedDBObject(border, true);

            AddAttributeDefinition(
                tr, definition,
                SEQUENCE_TAG,
                "Sequence",
                sequence_text,
                inset,
                -TEXT_HEIGHT * LINE1_CENTRE);

            AddAttributeDefinition(
                tr, definition,
                STEP_TAG,
                "Step",
                step_text,
                inset,
                -TEXT_HEIGHT * LINE2_CENTRE);
        }

        // Width of the text at the fixed height, measured with a
        // temporary text entity.
        private static double MeasureWidth(
            Transaction tr,
            BlockTableRecord definition,
            string text)
        {
            DBText probe = new DBText();

            probe.SetDatabaseDefaults();
            probe.TextString = text;
            probe.Height = TEXT_HEIGHT;
            probe.Position = Point3d.Origin;

            definition.AppendEntity(probe);
            tr.AddNewlyCreatedDBObject(probe, true);

            Extents3d extents = probe.GeometricExtents;

            probe.Erase();

            return extents.MaxPoint.X - extents.MinPoint.X;
        }

        // Text centred on the given line: the baseline is half a text
        // height below the centre.
        private static void AddAttributeDefinition(
            Transaction tr,
            BlockTableRecord definition,
            string tag,
            string prompt,
            string text,
            double x,
            double centre_y)
        {
            AttributeDefinition attribute = new AttributeDefinition();

            attribute.SetDatabaseDefaults();
            attribute.Tag = tag;
            attribute.Prompt = prompt;
            attribute.TextString = text;
            attribute.Position =
                new Point3d(x, centre_y - TEXT_HEIGHT / 2, 0);
            attribute.Height = TEXT_HEIGHT;
            attribute.Invisible = false;
            attribute.Constant = false;
            attribute.Verifiable = false;
            attribute.LockPositionInBlock = false;

            Style(attribute);

            definition.AppendEntity(attribute);
            tr.AddNewlyCreatedDBObject(attribute, true);
        }

        private static void InsertReference(
            Transaction tr,
            BlockTableRecord space,
            ObjectId definition_id,
            Point3d position,
            string sequence_text,
            string step_text)
        {
            BlockReference reference =
                new BlockReference(position, definition_id);

            reference.Layer = FlowPathNames.DEFAULT_LAYER;

            space.AppendEntity(reference);
            tr.AddNewlyCreatedDBObject(reference, true);

            BlockTableRecord definition =
                (BlockTableRecord)tr.GetObject(
                    definition_id, OpenMode.ForRead);

            foreach (ObjectId id in definition)
            {
                AttributeDefinition attribute_definition =
                    tr.GetObject(id, OpenMode.ForRead)
                    as AttributeDefinition;

                if (attribute_definition == null ||
                    attribute_definition.Constant)
                    continue;

                AttributeReference attribute =
                    new AttributeReference();

                attribute.SetAttributeFromBlock(
                    attribute_definition,
                    reference.BlockTransform);

                attribute.TextString =
                    attribute_definition.Tag == SEQUENCE_TAG
                        ? sequence_text
                        : step_text;

                reference.AttributeCollection.AppendAttribute(
                    attribute);

                tr.AddNewlyCreatedDBObject(attribute, true);
            }

            // Keep the box behind the drawing.
            DrawOrderTable draw_order =
                (DrawOrderTable)tr.GetObject(
                    space.DrawOrderTableId, OpenMode.ForWrite);

            draw_order.MoveToBottom(
                new ObjectIdCollection { reference.ObjectId });
        }

        // Blue, opaque regardless of the layer transparency.
        private static void Style(Entity entity)
        {
            entity.Layer = FlowPathColours.BLUE_LAYER;
            entity.ColorIndex = 256;
            entity.Transparency =
                new Transparency(FlowPathNames.OPAQUE_ALPHA);
        }

        private static ObjectId GetCurrentLayoutSpaceId(Transaction tr)
        {
            LayoutManager layouts = LayoutManager.Current;

            Layout layout =
                (Layout)tr.GetObject(
                    layouts.GetLayoutId(layouts.CurrentLayout),
                    OpenMode.ForRead);

            return layout.BlockTableRecordId;
        }

        private static ObjectId GetLayoutSpaceId(
            Database db,
            ObjectId layout_id)
        {
            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                Layout layout =
                    (Layout)tr.GetObject(layout_id, OpenMode.ForRead);

                ObjectId id = layout.BlockTableRecordId;

                tr.Commit();

                return id;
            }
        }

        // Name of the first paper space layout, or null if there is none.
        public static string GetFirstPaperLayoutName(Database db)
        {
            ObjectId layout_id = FindPaperLayout(db);

            if (layout_id.IsNull)
                return null;

            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                Layout layout =
                    (Layout)tr.GetObject(layout_id, OpenMode.ForRead);

                string name = layout.LayoutName;

                tr.Commit();

                return name;
            }
        }

        // The first paper space layout of a drawing (a P&ID has one).
        private static ObjectId FindPaperLayout(Database db)
        {
            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                DBDictionary layouts =
                    (DBDictionary)tr.GetObject(
                        db.LayoutDictionaryId, OpenMode.ForRead);

                ObjectId found = ObjectId.Null;
                int order = int.MaxValue;

                foreach (DBDictionaryEntry entry in layouts)
                {
                    Layout layout =
                        (Layout)tr.GetObject(
                            entry.Value, OpenMode.ForRead);

                    if (layout.ModelType)
                        continue;

                    if (layout.TabOrder < order)
                    {
                        order = layout.TabOrder;
                        found = entry.Value;
                    }
                }

                tr.Commit();

                return found;
            }
        }

        // The plate's top left corner: 10, 10 from the top left of the
        // paper. Assumes a full bleed paper size (no unprintable margins).
        private static Point3d GetPlatePosition(
            Database db,
            ObjectId layout_id)
        {
            using (Transaction tr =
                db.TransactionManager.StartTransaction())
            {
                Layout layout =
                    (Layout)tr.GetObject(layout_id, OpenMode.ForRead);

                Point2d size = layout.PlotPaperSize;

                bool rotated =
                    layout.PlotRotation == PlotRotation.Degrees090 ||
                    layout.PlotRotation == PlotRotation.Degrees270;

                double paper_height = rotated ? size.X : size.Y;

                tr.Commit();

                return new Point3d(
                    PAPER_OFFSET,
                    paper_height - PAPER_OFFSET,
                    0);
            }
        }
    }
}
