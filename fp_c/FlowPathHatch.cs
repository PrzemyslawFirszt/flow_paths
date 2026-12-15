using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System;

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
            double side = extents.MaxPoint.X - x1;

            if (side <= 1e-9)
                throw new InvalidOperationException(
                    "Instrument geometry has zero width.");

            state = NormalizeState(state);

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

            reference.Layer = "0";

            space.AppendEntity(reference);
            tr.AddNewlyCreatedDBObject(reference, true);

            DrawOrderTable draw_order =
                (DrawOrderTable)tr.GetObject(
                    space.DrawOrderTableId,
                    OpenMode.ForWrite);

            draw_order.MoveToBottom(
                new ObjectIdCollection { reference.ObjectId });

	    AddAttributeReference(tr, reference, state);

	    return reference.ObjectId;
        }

        private static string NormalizeState(string state)
        {
            switch (state)
            {
                case "OPENED": return "O";
                case "CLOSED": return "C";
                case "MONITOR": return "M";
                default: return state;
            }
        }

        private static ObjectId GetOrCreateDefinition(
            Transaction tr,
            Database db,
            string state)
        {
            string block_name = "FP_" + state;

            BlockTable block_table =
                (BlockTable)tr.GetObject(
                    db.BlockTableId, OpenMode.ForRead);

            if (block_table.Has(block_name))
                return block_table[block_name];

            block_table.UpgradeOpen();

            BlockTableRecord definition =
                new BlockTableRecord();

            definition.Name = block_name;
            definition.Origin = Point3d.Origin;

            ObjectId definition_id =
                block_table.Add(definition);

            tr.AddNewlyCreatedDBObject(definition, true);

            CreateDefinitionGeometry(
                tr, definition, state);

	    if (RequiresText(state))
		AddAttributeDefinition(tr, definition);

            return definition_id;
        }

        private static void CreateDefinitionGeometry(
            Transaction tr,
            BlockTableRecord definition,
            string state)
        {
            string layer;
            bool striped = false;
            bool split = false;

            switch (state)
            {
                case "O":
                case "SO":
                    layer = FlowPathColours.GREEN_LAYER;
                    break;

                case "C":
                case "SC":
                    layer = FlowPathColours.ORANGE_LAYER;
                    break;

                case "I":
                    layer = FlowPathColours.GREEN_LAYER;
                    striped = true;
                    break;

                case "P":
                case "ST":
                    layer = FlowPathColours.GREEN_LAYER;
                    split = true;
                    break;

                case "V":
                case "VI":
                    layer = FlowPathColours.MAGENTA_LAYER;
                    striped = true;
                    break;

                case "M":
                    layer = FlowPathColours.CYAN_LAYER;
                    break;

                case "MI":
                    layer = FlowPathColours.CYAN_LAYER;
                    striped = true;
                    break;

                default:
                    throw new InvalidOperationException(
                        "Unsupported state: " + state);
            }

            if (split)
            {
                AddFill(
                    tr, definition,
                    0, 0, 0.5, 1,
                    FlowPathColours.GREEN_LAYER);

                AddFill(
                    tr, definition,
                    0.5, 0, 0.5, 1,
                    FlowPathColours.ORANGE_LAYER);

                AddBorderSegment(tr, definition,
                    0, 0, 0, 1,
                    FlowPathColours.GREEN_LAYER);

                AddBorderSegment(tr, definition,
                    0, 1, 0.5, 1,
                    FlowPathColours.GREEN_LAYER);

                AddBorderSegment(tr, definition,
                    0, 0, 0.5, 0,
                    FlowPathColours.GREEN_LAYER);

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
                AddFill(
                    tr, definition,
                    0, 0, 1, 1, layer);

                if (striped)
                    AddDiagonalLines(
                        tr, definition, layer);

                AddOutline(
                    tr, definition, layer);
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

        private static void AddFill(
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
                HatchPatternType.PreDefined,
                "SOLID");

            hatch.Associative = false;

            hatch.AppendLoop(
                HatchLoopTypes.External,
                new ObjectIdCollection {
                    boundary.ObjectId
                });

            hatch.EvaluateHatch(true);

            boundary.Erase();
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
            outline.Transparency = new Transparency(255);

            // Lineweight does not scale with block dimensions.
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
            Polyline border = new Polyline(2);

            border.AddVertexAt(0,
                new Point2d(x1, y1), 0, 0, 0);

            border.AddVertexAt(1,
                new Point2d(x2, y2), 0, 0, 0);

            border.Layer = layer;
            border.ColorIndex = 256;
            border.Transparency = new Transparency(255);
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

            for (int i = 1; i < 10; i++)
            {
                double offset = i * spacing;

                double x1 = Math.Max(0, offset - 1);
                double y1 = offset - x1;

                double x2 = Math.Min(1, offset);
                double y2 = offset - x2;

                if (Math.Abs(x2 - x1) < 1e-9)
                    continue;

                Line line = new Line(
                    new Point3d(x1, y1, 0),
                    new Point3d(x2, y2, 0));

                line.Layer = layer;
                line.ColorIndex = 256;
                line.Transparency = new Transparency(255);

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
                    block.BlockTableRecord,
                    OpenMode.ForRead);

            Extents3d result = new Extents3d();
            bool found = false;

            foreach (ObjectId id in definition)
            {
                Entity entity =
                    tr.GetObject(id, OpenMode.ForRead)
                    as Entity;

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
                }
            }

            if (!found)
                throw new InvalidOperationException(
                    "No block geometry found.");

            return result;
        }
public static bool RequiresText(string state)
{
    return state == "P" ||
           state == "V" ||
           state == "VI" ||
           state == "SO" ||
           state == "SC" ||
           state == "ST";
}

private static void AddAttributeDefinition(
    Transaction tr,
    BlockTableRecord definition)
{
    AttributeDefinition attribute = new AttributeDefinition();

    attribute.SetDatabaseDefaults();
    attribute.Tag = "FP_TEXT";
    attribute.Prompt = "Flow Path text";
    attribute.TextString = "";
    attribute.Position = new Point3d(0, 1.15, 0);
    attribute.Height = 0.15;
    attribute.Layer = FlowPathColours.VIOLET_LAYER;
    attribute.ColorIndex = 256;
    attribute.Transparency = new Transparency(255);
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
            attribute_definition.Tag != "FP_TEXT")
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
            highlight_id,
            OpenMode.ForRead);

    foreach (ObjectId id in reference.AttributeCollection)
    {
        AttributeReference attribute =
            (AttributeReference)tr.GetObject(
                id,
                OpenMode.ForWrite);

        if (attribute.Tag != "FP_TEXT")
            continue;

        attribute.TextString = text;
        attribute.Position = position;
        attribute.Invisible = false;

        return;
    }

    throw new InvalidOperationException(
        "FP_TEXT attribute not found.");
}
    }
}