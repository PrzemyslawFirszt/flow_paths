using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System;
using System.Collections.Generic;
using System.Text;

namespace FlowPath
{
    public static class FlowPathHatch
    {
        public static ObjectId Apply(
            Transaction tr,
            Database db,
            BlockReference block,
            string state)
        {
            Extents3d extents = GetGeometryExtents(tr, block);

            double x1 = extents.MinPoint.X;
            double y1 = extents.MinPoint.Y;
            // Instruments are assumed square: the highlight is scaled
            // by the block width in both directions.
            double side = extents.MaxPoint.X - x1;

            if (side <= 1e-9)
                throw new InvalidOperationException(
                    "Instrument geometry has zero width.");

            // Marking an instrument again replaces its earlier highlight.
            EraseExistingHighlights(
                tr, db, db.CurrentSpaceId, x1, y1, side);

            ObjectId definition_id = GetOrCreateDefinition(
                tr, db, state);

            BlockTableRecord space =
                (BlockTableRecord)tr.GetObject(
                    db.CurrentSpaceId, OpenMode.ForWrite);

            BlockReference reference = new BlockReference(
                new Point3d(x1, y1, 0),
                definition_id);

            reference.ScaleFactors = new Scale3d(
                side, side, 1.0);

            reference.Layer = FlowPathNames.DEFAULT_LAYER;

            space.AppendEntity(reference);
            tr.AddNewlyCreatedDBObject(reference, true);

            DrawOrderTable draw_order =
                (DrawOrderTable)tr.GetObject(
                    space.DrawOrderTableId, OpenMode.ForWrite);

            draw_order.MoveToBottom(
                new ObjectIdCollection { reference.ObjectId });

            AddAttributeReference(tr, reference, state);

            return reference.ObjectId;
        }

        // Erases the highlight blocks already placed on this instrument
        // (same insertion point and size) in the given space.
        private static void EraseExistingHighlights(
            Transaction tr,
            Database db,
            ObjectId space_id,
            double x,
            double y,
            double side)
        {
            BlockTable block_table =
                (BlockTable)tr.GetObject(
                    db.BlockTableId, OpenMode.ForRead);

            double tolerance = side * 0.01;

            foreach (FlowPathState state in FlowPathStates.All)
            {
                string name =
                    FlowPathNames.HIGHLIGHT_BLOCK_PREFIX + state.Code;

                if (!block_table.Has(name))
                    continue;

                BlockTableRecord definition =
                    (BlockTableRecord)tr.GetObject(
                        block_table[name], OpenMode.ForRead);

                foreach (ObjectId id in
                    definition.GetBlockReferenceIds(true, true))
                {
                    if (id.IsErased)
                        continue;

                    BlockReference reference =
                        (BlockReference)tr.GetObject(
                            id, OpenMode.ForRead);

                    if (reference.OwnerId != space_id ||
                        Math.Abs(reference.Position.X - x) > tolerance ||
                        Math.Abs(reference.Position.Y - y) > tolerance ||
                        Math.Abs(reference.ScaleFactors.X - side) > tolerance)
                        continue;

                    reference.UpgradeOpen();
                    reference.Erase();
                }
            }
        }

        // Change this when the drawing code of the highlight changes (the
        // layers, colours and flags of the states are covered by the stamp
        // itself). Drawings are then refreshed the next time a state is used.
        private const int GEOMETRY_VERSION = 1;

        private static string definition_stamp;

        // Stored in the block definition. A definition with another stamp
        // was built by a different version and is rebuilt.
        private static string GetDefinitionStamp()
        {
            if (definition_stamp != null)
                return definition_stamp;

            StringBuilder text = new StringBuilder();

            foreach (FlowPathState state in FlowPathStates.All)
            {
                text.Append(state.Code).Append('|')
                    .Append(state.FillLayer).Append('|')
                    .Append(state.OutlineLayer).Append('|')
                    .Append(state.Striped).Append('|')
                    .Append(state.Split).Append('|')
                    .Append(state.RequiresText).Append(';');
            }

            // FNV-1a hash: stable between runs.
            uint hash = 2166136261;

            foreach (char c in text.ToString())
                hash = (hash ^ c) * 16777619;

            definition_stamp =
                "FlowPath " + GEOMETRY_VERSION + " " + hash.ToString("x8");

            return definition_stamp;
        }

        private static ObjectId GetOrCreateDefinition(
            Transaction tr,
            Database db,
            string state)
        {
            string block_name = FlowPathNames.HIGHLIGHT_BLOCK_PREFIX + state;

            BlockTable block_table =
                (BlockTable)tr.GetObject(
                    db.BlockTableId, OpenMode.ForRead);

            BlockTableRecord definition;
            ObjectId definition_id;

            if (block_table.Has(block_name))
            {
                definition_id = block_table[block_name];

                definition = (BlockTableRecord)tr.GetObject(
                    definition_id, OpenMode.ForRead);

                // Already built by this version of the plugin: reuse it.
                // Rebuilding on every pick would regenerate every highlight
                // in the drawing and leave erased objects behind.
                if (definition.Comments == GetDefinitionStamp())
                    return definition_id;

                definition.UpgradeOpen();

                // Refresh existing geometry while preserving
                // the attribute definition and its references.
                List<ObjectId> old_geometry = new List<ObjectId>();

                foreach (ObjectId id in definition)
                {
                    DBObject obj = tr.GetObject(
                        id, OpenMode.ForRead);

                    if (obj is Entity &&
                        !(obj is AttributeDefinition))
                    {
                        old_geometry.Add(id);
                    }
                }

                foreach (ObjectId id in old_geometry)
                {
                    Entity entity = (Entity)tr.GetObject(
                        id, OpenMode.ForWrite);

                    entity.Erase();
                }
            }
            else
            {
                block_table.UpgradeOpen();

                definition = new BlockTableRecord();
                definition.Name = block_name;
                definition.Origin = Point3d.Origin;

                definition_id = block_table.Add(definition);
                tr.AddNewlyCreatedDBObject(definition, true);
            }

            CreateDefinitionGeometry(tr, definition, state);

            definition.Comments = GetDefinitionStamp();

            if (RequiresText(state) &&
                !HasAttributeDefinition(tr, definition))
            {
                AddAttributeDefinition(tr, definition);
            }

            return definition_id;
        }

        private static bool HasAttributeDefinition(
            Transaction tr,
            BlockTableRecord definition)
        {
            foreach (ObjectId id in definition)
            {
                AttributeDefinition attribute =
                    tr.GetObject(id, OpenMode.ForRead)
                    as AttributeDefinition;

                if (attribute != null &&
                    attribute.Tag == FlowPathNames.TEXT_ATTRIBUTE_TAG)
                    return true;
            }

            return false;
        }

        private static void CreateDefinitionGeometry(
            Transaction tr,
            BlockTableRecord definition,
            string state)
        {
            FlowPathState info = FlowPathStates.Find(state);

            if (info.Split)
            {
                AddFill(tr, definition,
                    0, 0, 0.5, 1,
                    FlowPathColours.GREEN_LAYER);

                AddFill(tr, definition,
                    0.5, 0, 0.5, 1,
                    FlowPathColours.ORANGE_LAYER);

                // Fill and border layers are fixed here rather than taken from
                // the state: each half has its own colour.
                // Left outer border: green.
                AddBorderSegment(tr, definition,
                    0, 0, 0, 1,
                    FlowPathColours.GREEN_LAYER);

                AddBorderSegment(tr, definition,
                    0, 1, 0.5, 1,
                    FlowPathColours.GREEN_LAYER);

                AddBorderSegment(tr, definition,
                    0, 0, 0.5, 0,
                    FlowPathColours.GREEN_LAYER);

                // Right outer border: orange.
                AddBorderSegment(tr, definition,
                    1, 0, 1, 1,
                    FlowPathColours.ORANGE_LAYER);

                AddBorderSegment(tr, definition,
                    0.5, 1, 1, 1,
                    FlowPathColours.ORANGE_LAYER);

                AddBorderSegment(tr, definition,
                    0.5, 0, 1, 0,
                    FlowPathColours.ORANGE_LAYER);
            }
            else
            {
                AddFill(tr, definition,
                    0, 0, 1, 1, info.FillLayer);

                if (info.Striped)
                    AddDiagonalLines(
                        tr, definition, info.FillLayer);

                AddOutline(
                    tr, definition, info.OutlineLayer);
            }
        }

        private static Polyline CreateRectangle(
            double x,
            double y,
            double width,
            double height)
        {
            Polyline boundary = new Polyline(4);

            boundary.AddVertexAt(0,
                new Point2d(x, y), 0, 0, 0);

            boundary.AddVertexAt(1,
                new Point2d(x + width, y), 0, 0, 0);

            boundary.AddVertexAt(2,
                new Point2d(x + width, y + height), 0, 0, 0);

            boundary.AddVertexAt(3,
                new Point2d(x, y + height), 0, 0, 0);

            boundary.Closed = true;

            return boundary;
        }

        internal static ObjectId AddFill(
            Transaction tr,
            BlockTableRecord definition,
            double x,
            double y,
            double width,
            double height,
            string layer)
        {
            Polyline boundary = CreateRectangle(
                x, y, width, height);

            boundary.Layer = layer;

            definition.AppendEntity(boundary);
            tr.AddNewlyCreatedDBObject(boundary, true);

            Hatch hatch = new Hatch();

            hatch.SetDatabaseDefaults();
            hatch.Layer = layer;

            definition.AppendEntity(hatch);
            tr.AddNewlyCreatedDBObject(hatch, true);

            hatch.SetHatchPattern(
                HatchPatternType.PreDefined, "SOLID");

            hatch.Associative = false;

            hatch.AppendLoop(
                HatchLoopTypes.External,
                new ObjectIdCollection { boundary.ObjectId });

            hatch.EvaluateHatch(true);

            boundary.Erase();

            return hatch.ObjectId;
        }

        private static void AddOutline(
            Transaction tr,
            BlockTableRecord definition,
            string layer)
        {
            Polyline outline = CreateRectangle(
                0, 0, 1, 1);

            outline.Layer = layer;
            outline.ColorIndex = 256;
            outline.Transparency = new Transparency(FlowPathNames.OPAQUE_ALPHA);
            outline.LineWeight = LineWeight.LineWeight050;

            definition.AppendEntity(outline);
            tr.AddNewlyCreatedDBObject(outline, true);
        }

        private static void AddBorderSegment(
            Transaction tr,
            BlockTableRecord definition,
            double x1,
            double y1,
            double x2,
            double y2,
            string layer)
        {
            Line border = new Line(
                new Point3d(x1, y1, 0),
                new Point3d(x2, y2, 0));

            border.Layer = layer;
            border.ColorIndex = 256;
            border.Transparency = new Transparency(FlowPathNames.OPAQUE_ALPHA);
            border.LineWeight = LineWeight.LineWeight050;

            definition.AppendEntity(border);
            tr.AddNewlyCreatedDBObject(border, true);
        }

        private static void AddDiagonalLines(
            Transaction tr,
            BlockTableRecord definition,
            string layer)
        {
            double spacing = 0.2;

            // Lines rise from bottom-left towards top-right.
            // Each line is clipped to the 1 x 1 square.
            for (int i = -4; i <= 4; i++)
            {
                double offset = i * spacing;

                double x1 = Math.Max(0, -offset);
                double y1 = Math.Max(0, offset);

                double x2 = Math.Min(1, 1 - offset);
                double y2 = Math.Min(1, 1 + offset);

                if (x2 <= x1 || y2 <= y1)
                    continue;

                Line line = new Line(
                    new Point3d(x1, y1, 0),
                    new Point3d(x2, y2, 0));

                line.Layer = layer;
                line.ColorIndex = 256;
                line.Transparency = new Transparency(FlowPathNames.OPAQUE_ALPHA);

                definition.AppendEntity(line);
                tr.AddNewlyCreatedDBObject(line, true);
            }
        }

        private static Extents3d GetGeometryExtents(
            Transaction tr,
            BlockReference block)
        {
            BlockTableRecord definition =
                (BlockTableRecord)tr.GetObject(
                    block.BlockTableRecord, // Anonymous record for dynamic blocks.
                    OpenMode.ForRead);

            Extents3d result = new Extents3d();
            bool found = false;

            foreach (ObjectId id in definition)
            {
                Entity entity =
                    tr.GetObject(id, OpenMode.ForRead) as Entity;

                if (entity == null ||
                    entity is AttributeDefinition ||
                    entity is AttributeReference)
                    continue;

                try
                {
                    Extents3d local = entity.GeometricExtents;
                    local.TransformBy(block.BlockTransform);

                    if (!found)
                    {
                        result = local;
                        found = true;
                    }
                    else
                    {
                        result.AddExtents(local);
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Entities without extents (e.g. empty text) are ignored.
                }
            }

            if (!found)
                throw new InvalidOperationException(
                    "No block geometry found.");

            return result;
        }

        public static bool RequiresText(string state)
        {
            return FlowPathStates.Find(state).RequiresText;
        }

        private static void AddAttributeDefinition(
            Transaction tr,
            BlockTableRecord definition)
        {
            AttributeDefinition attribute =
                new AttributeDefinition();

            attribute.SetDatabaseDefaults();
            attribute.Tag = FlowPathNames.TEXT_ATTRIBUTE_TAG;
            attribute.Prompt = "Flow Path text";
            attribute.TextString = "";
            attribute.Position = new Point3d(0, 1.15, 0);
            attribute.Height = 0.15;
            attribute.Layer = FlowPathColours.VIOLET_LAYER;
            attribute.ColorIndex = 256;
            attribute.Transparency = new Transparency(FlowPathNames.OPAQUE_ALPHA);
            attribute.Invisible = false;
            attribute.Constant = false;
            attribute.Verifiable = false;
            attribute.LockPositionInBlock = false;

            definition.AppendEntity(attribute);
            tr.AddNewlyCreatedDBObject(attribute, true);
        }

        private static void AddAttributeReference(
            Transaction tr,
            BlockReference reference,
            string state)
        {
            if (!RequiresText(state))
                return;

            BlockTableRecord definition =
                (BlockTableRecord)tr.GetObject(
                    reference.BlockTableRecord,
                    OpenMode.ForRead);

            foreach (ObjectId id in definition)
            {
                AttributeDefinition attribute_definition =
                    tr.GetObject(id, OpenMode.ForRead)
                    as AttributeDefinition;

                if (attribute_definition == null ||
                    attribute_definition.Constant ||
                    attribute_definition.Tag != FlowPathNames.TEXT_ATTRIBUTE_TAG)
                    continue;

                AttributeReference attribute =
                    new AttributeReference();

                attribute.SetAttributeFromBlock(
                    attribute_definition,
                    reference.BlockTransform);

                attribute.TextString = "";

                reference.AttributeCollection.AppendAttribute(
                    attribute);

                tr.AddNewlyCreatedDBObject(attribute, true);
            }
        }

        public static void UpdateAttribute(
            Transaction tr,
            ObjectId highlight_id,
            string text,
            Point3d position)
        {
            BlockReference reference =
                (BlockReference)tr.GetObject(
                    highlight_id, OpenMode.ForRead);

            foreach (ObjectId id in reference.AttributeCollection)
            {
                AttributeReference attribute =
                    (AttributeReference)tr.GetObject(
                        id, OpenMode.ForWrite);

                if (attribute.Tag != FlowPathNames.TEXT_ATTRIBUTE_TAG)
                    continue;

                attribute.TextString = text;

                if (FlowPathSettings.FlowPathTextHeight > 0)
                    attribute.Height = FlowPathSettings.FlowPathTextHeight;

                attribute.Position = position;
                attribute.Invisible = false;

                return;
            }

            throw new InvalidOperationException(
                "FP_TEXT attribute not found.");
        }
    }
}
