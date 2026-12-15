using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System;
namespace FlowPath
{
    public static class FlowPathHatch
    {
        public static void Apply(Transaction tr, Database db, BlockReference block, string state)
        {
            Extents3d extents = GetGeometryExtents(tr, block);
            double x1 = extents.MinPoint.X;
            double y1 = extents.MinPoint.Y;
            double side = extents.MaxPoint.X - x1;
            if (side <= 1e-9) throw new InvalidOperationException("Instrument geometry has zero width.");
            switch (state)
            {
                case "OPENED": state = "O"; break;
                case "CLOSED": state = "C"; break;
                case "MONITOR": state = "M"; break;
            }
            string layer;
            bool striped = false;
            bool split = false;
            switch (state)
            {
                case "O": case "SO": layer = FlowPathColours.GREEN_LAYER; break;
                case "C": case "SC": layer = FlowPathColours.ORANGE_LAYER; break;
                case "I": layer = FlowPathColours.GREEN_LAYER; striped = true; break;
                case "P": case "ST": layer = FlowPathColours.GREEN_LAYER; split = true; break;
                case "V": case "VI": layer = FlowPathColours.MAGENTA_LAYER; striped = true; break;
                case "M": layer = FlowPathColours.CYAN_LAYER; break;
                case "MI": layer = FlowPathColours.CYAN_LAYER; striped = true; break;
                default: throw new InvalidOperationException("Unsupported state: " + state);
            }
            BlockTable table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            table.UpgradeOpen();
            BlockTableRecord highlight = new BlockTableRecord();
            highlight.Name = "FP_" + state + "_" + Guid.NewGuid().ToString("N");
            highlight.Origin = Point3d.Origin;
            ObjectId definition_id = table.Add(highlight);
            tr.AddNewlyCreatedDBObject(highlight, true);
            if (split)
            {
                AddFill(tr, highlight, 0, 0, side / 2, side, FlowPathColours.GREEN_LAYER);
                AddFill(tr, highlight, side / 2, 0, side / 2, side, FlowPathColours.ORANGE_LAYER);
                AddBorderSegment(tr, highlight, 0, 0, 0, side, FlowPathColours.GREEN_LAYER);
                AddBorderSegment(tr, highlight, 0, side, side / 2, side, FlowPathColours.GREEN_LAYER);
                AddBorderSegment(tr, highlight, 0, 0, side / 2, 0, FlowPathColours.GREEN_LAYER);
                AddBorderSegment(tr, highlight, side, 0, side, side, FlowPathColours.ORANGE_LAYER);
                AddBorderSegment(tr, highlight, side / 2, side, side, side, FlowPathColours.ORANGE_LAYER);
                AddBorderSegment(tr, highlight, side / 2, 0, side, 0, FlowPathColours.ORANGE_LAYER);
            }
            else
            {
                AddFill(tr, highlight, 0, 0, side, side, layer);
                if (striped) AddDiagonalLines(tr, highlight, side, layer);
                AddOutline(tr, highlight, side, layer);
            }
            BlockTableRecord space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForWrite);
            BlockReference reference = new BlockReference(new Point3d(x1, y1, 0), definition_id);
            space.AppendEntity(reference);
            tr.AddNewlyCreatedDBObject(reference, true);
            DrawOrderTable draw_order = (DrawOrderTable)tr.GetObject(space.DrawOrderTableId, OpenMode.ForWrite);
            draw_order.MoveToBottom(new ObjectIdCollection { reference.ObjectId });
        }
        private static Extents3d GetGeometryExtents(Transaction tr, BlockReference block)
        {
            BlockTableRecord definition = (BlockTableRecord)tr.GetObject(block.BlockTableRecord, OpenMode.ForRead);
            Extents3d result = new Extents3d();
            bool found = false;
            foreach (ObjectId id in definition)
            {
                Entity entity = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (entity == null || entity is AttributeDefinition || entity is AttributeReference) continue;
                try
                {
                    Extents3d local = entity.GeometricExtents;
                    local.TransformBy(block.BlockTransform);
                    if (!found) { result = local; found = true; }
                    else result.AddExtents(local);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception) { }
            }
            if (!found) throw new InvalidOperationException("No block geometry found (attributes excluded).");
            return result;
        }
        private static Polyline CreateRectangle(double x, double y, double width, double height)
        {
            Polyline boundary = new Polyline(4);
            boundary.AddVertexAt(0, new Point2d(x, y), 0, 0, 0);
            boundary.AddVertexAt(1, new Point2d(x + width, y), 0, 0, 0);
            boundary.AddVertexAt(2, new Point2d(x + width, y + height), 0, 0, 0);
            boundary.AddVertexAt(3, new Point2d(x, y + height), 0, 0, 0);
            boundary.Closed = true;
            return boundary;
        }
        private static void AddOutline(Transaction tr, BlockTableRecord definition, double side, string layer)
        {
            Polyline outline = CreateRectangle(0, 0, side, side);
            outline.Layer = layer;
            outline.ConstantWidth = 0.5;
            outline.ColorIndex = 256;
            outline.Transparency = new Transparency(255);
            definition.AppendEntity(outline);
            tr.AddNewlyCreatedDBObject(outline, true);
        }
        private static void AddBorderSegment(Transaction tr, BlockTableRecord definition,
            double x1, double y1, double x2, double y2, string layer)
        {
            Polyline border = new Polyline(2);
            border.AddVertexAt(0, new Point2d(x1, y1), 0, 0, 0);
            border.AddVertexAt(1, new Point2d(x2, y2), 0, 0, 0);
            border.Layer = layer;
            border.ConstantWidth = 0.5;
            border.ColorIndex = 256;
            border.Transparency = new Transparency(255);
            definition.AppendEntity(border);
            tr.AddNewlyCreatedDBObject(border, true);
        }
        private static void AddFill(Transaction tr, BlockTableRecord definition,
            double x, double y, double width, double height, string layer)
        {
            Polyline boundary = CreateRectangle(x, y, width, height);
            boundary.Layer = layer;
            definition.AppendEntity(boundary);
            tr.AddNewlyCreatedDBObject(boundary, true);
            Hatch hatch = new Hatch();
            hatch.SetDatabaseDefaults();
            hatch.Layer = layer;
            definition.AppendEntity(hatch);
            tr.AddNewlyCreatedDBObject(hatch, true);
            hatch.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
            hatch.Associative = false;
            hatch.AppendLoop(HatchLoopTypes.External, new ObjectIdCollection { boundary.ObjectId });
            hatch.EvaluateHatch(true);
            boundary.Erase();
        }
        private static void AddDiagonalLines(Transaction tr, BlockTableRecord definition,
            double side, string layer)
        {
            double spacing = side / 5.0;
            for (int i = 1; i < 10; i++)
            {
                double offset = i * spacing;
                double x1 = Math.Max(0, offset - side);
                double y1 = offset - x1;
                double x2 = Math.Min(side, offset);
                double y2 = offset - x2;
                if (Math.Abs(x2 - x1) < 1e-9) continue;
                Line line = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0));
                line.Layer = layer;
                line.ColorIndex = 256;
                line.Transparency = new Transparency(255);
                definition.AppendEntity(line);
                tr.AddNewlyCreatedDBObject(line, true);
            }
        }
    }
}
