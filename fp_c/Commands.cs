using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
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
        public void Setup()
        {
            LayerManager.CreateLayers();
        }

        [CommandMethod("FPPALETTE")]
        public void ShowPalette()
        {
            if (palette == null)
            {
                palette = new PaletteSet("Flow Path");
                control = new FlowPathControl();

                palette.Style =
                    PaletteSetStyles.ShowAutoHideButton |
                    PaletteSetStyles.ShowCloseButton |
                    PaletteSetStyles.ShowPropertiesMenu;

                palette.MinimumSize = new Size(400, 600);
                palette.Size = new Size(480, 1000);
                palette.Add("Legend", control);
            }

            palette.Visible = true;
        }

        [CommandMethod("FP")]
        public void ApplyFlowPath()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            Editor editor = doc.Editor;

            while (true)
            {
                PromptEntityOptions options = new PromptEntityOptions(
                    "\nSelect instrument (Enter to finish): ");

                options.SetRejectMessage(
                    "\nSelect a block reference.");

                options.AddAllowedClass(typeof(BlockReference), false);

                PromptEntityResult selection = editor.GetEntity(options);

                if (selection.Status != PromptStatus.OK)
                    break;

                try
                {
                    string state = FlowPathSettings.State;
                    ObjectId highlight_id = ObjectId.Null;

                    using (Transaction tr =
                        doc.Database.TransactionManager.StartTransaction())
                    {
                        BlockReference block =
                            (BlockReference)tr.GetObject(
                                selection.ObjectId,
                                OpenMode.ForRead);

                        BlockTableRecord definition =
                            (BlockTableRecord)tr.GetObject(
                                block.DynamicBlockTableRecord,
                                OpenMode.ForRead);

                        if (!definition.Name.StartsWith(
                            "PDV_INS",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            editor.WriteMessage(
                                "\nOnly PDV_INS* blocks are supported.");

                            continue;
                        }

                        highlight_id = FlowPathHatch.Apply(
                            tr,
                            doc.Database,
                            block,
                            state);

                        tr.Commit();
                    }

                    if (!FlowPathHatch.RequiresText(state))
                        continue;

                    PromptStringOptions text_options =
                        new PromptStringOptions(
                            "\nEnter Flow Path text (Enter to skip): ");

                    text_options.AllowSpaces = true;

                    PromptResult text_result =
                        editor.GetString(text_options);

                    if (text_result.Status == PromptStatus.Cancel)
                        break;

                    if (text_result.Status != PromptStatus.OK ||
                        string.IsNullOrWhiteSpace(text_result.StringResult))
                        continue;

                    PromptPointResult point_result =
                        editor.GetPoint(
                            "\nPlace Flow Path text: ");

                    if (point_result.Status == PromptStatus.Cancel)
                        break;

                    if (point_result.Status != PromptStatus.OK)
                        continue;

                    using (Transaction tr =
                        doc.Database.TransactionManager.StartTransaction())
                    {
                        FlowPathHatch.UpdateAttribute(
                            tr,
                            highlight_id,
                            text_result.StringResult,
                            point_result.Value);

                        tr.Commit();
                    }
                }
                catch (System.Exception ex)
                {
                    editor.WriteMessage(
                        "\nFlow Path error:\n" + ex.ToString());
                }
            }
        }
    }
}