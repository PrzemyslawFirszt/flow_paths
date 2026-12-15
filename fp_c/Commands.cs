using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using System;
using System.Drawing;
namespace FlowPath
{
    public class Commands
    {
        private static PaletteSet palette;
        private static FlowPathControl control;
        [CommandMethod("FPSETUP")]
        public void Setup() { LayerManager.CreateLayers(); }
        [CommandMethod("FPPALETTE")]
        public void ShowPalette()
        {
            if (palette == null)
            {
                palette = new PaletteSet("Flow Path");
                control = new FlowPathControl();
                palette.Style = PaletteSetStyles.ShowAutoHideButton |
                    PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowPropertiesMenu;
                palette.MinimumSize = new Size(300, 420);
                palette.Size = new Size(410, 650);
                palette.Add("Legend", control);
            }
            palette.Visible = true;
        }
        [CommandMethod("FP")]
        public void ApplyFlowPath()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor editor = doc.Editor;
            while (true)
            {
                PromptEntityOptions options = new PromptEntityOptions("\nSelect instrument (Enter to finish): ");
                options.SetRejectMessage("\nSelect a block reference.");
                options.AddAllowedClass(typeof(BlockReference), false);
                PromptEntityResult selection = editor.GetEntity(options);
                if (selection.Status != PromptStatus.OK) break;
                try
                {
                    using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                    {
                        BlockReference block = (BlockReference)tr.GetObject(selection.ObjectId, OpenMode.ForRead);
                        BlockTableRecord definition = (BlockTableRecord)tr.GetObject(block.DynamicBlockTableRecord, OpenMode.ForRead);
                        if (!definition.Name.StartsWith("PDV_INS", StringComparison.OrdinalIgnoreCase))
                        {
                            editor.WriteMessage("\nOnly PDV_INS* blocks are supported.");
                            continue;
                        }
                        string state = FlowPathSettings.State;
                        FlowPathHatch.Apply(tr, doc.Database, block, state);
                        tr.Commit();
                    }
                }
                catch (System.Exception ex)
                {
                    editor.WriteMessage("\nFlow Path: " + ex.Message);
                }
            }
        }
    }
}
