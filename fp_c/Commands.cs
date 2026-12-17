using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace FlowPath
{
    public class Commands : IExtensionApplication
    {
        private static PaletteSet palette;
        private static FlowPathControl control;
        private static FlowPathListControl list_control;
        public void Initialize()
        {
            try
            {
                FlowPathSettings.Load();

                // The layers are not created here: that would change every
                // drawing that is opened (and ask to save it on close).
                // FP, FPC, FPI and FPHEADER create them when they run.

                Application.DocumentManager.DocumentBecameCurrent +=
                    OnDocumentBecameCurrent;

                ShowPalette();
                LoadHeader(Application.DocumentManager.MdiActiveDocument);
            }
            catch (System.Exception ex)
            {
                var doc = Application.DocumentManager.MdiActiveDocument;

                FlowPathLog.Error(
                    doc != null ? doc.Editor : null,
                    "Flow Path initialization failed", ex);
            }
        }

        // Loads Sequence and Step from the drawing, if it has them.
        private static void LoadHeader(Document doc)
        {
            try
            {
                if (FlowPathHeader.LoadFromDrawing(doc))
                {
                    FlowPathSettings.HeaderFromDrawing = true;
                }
                else if (FlowPathSettings.HeaderFromDrawing)
                {
                    // This drawing has no plate: do not keep the values of
                    // the previous drawing.
                    FlowPathSettings.Sequence = "";
                    FlowPathSettings.Step = "";
                    FlowPathSettings.HeaderFromDrawing = false;
                }
                else
                {
                    return;
                }

                if (control != null)
                    control.RefreshHeader();
            }
            catch (System.Exception ex)
            {
                FlowPathLog.Error(
                    doc != null ? doc.Editor : null,
                    "Flow Path header load failed", ex);
            }
        }

        private static void OnDocumentBecameCurrent(
            object sender,
            DocumentCollectionEventArgs e)
        {
            // The batch print switches drawings; leave the palette
            // values alone while it runs.
            if (FlowPathBatch.Running)
                return;

            LoadHeader(e.Document);

            if (control != null)
                control.SyncLineWidth();

            if (list_control != null)
                list_control.ReloadForActiveDocument();
        }

        public void Terminate()
        {
            try
            {
                Application.DocumentManager.DocumentBecameCurrent -=
                    OnDocumentBecameCurrent;
            }
            catch (System.Exception)
            {
                // AutoCAD is shutting down; nothing to undo.
            }
        }

        // Alias of FPPALETTE.
        [CommandMethod("FPSETUP")]
        public static void Setup()
        {
            ShowPalette();
        }

        [CommandMethod("FPPALETTE")]
        public static void ShowPalette()
        {
            if (palette == null)
            {
                palette = new PaletteSet("Flow Path", new Guid("7B9E6D42-5A81-4F3C-9D27-6B8A1E4C502F"));
                control = new FlowPathControl();

                palette.Style =
                    PaletteSetStyles.ShowAutoHideButton |
                    PaletteSetStyles.ShowCloseButton |
                    PaletteSetStyles.ShowPropertiesMenu;

                palette.MinimumSize = new Size(350, 400);
                palette.Size = new Size(500, 1100);
                palette.Add("Legend", control);

                list_control = new FlowPathListControl();

                // Selecting a node fills Sequence / Step in the Legend tab.
                list_control.SelectionApplied +=
                    () => control.RefreshHeader();

                palette.Add("Sequences", list_control);
                palette.Add("About", new FlowPathAboutControl());
                list_control.ReloadForActiveDocument();
            }

            palette.Visible = true;
        }

        [CommandMethod("FPC")]
        public static void ContinuousLine()
        {
            FlowPathLines.CopyToLayer(
                FlowPathColours.LINES_CONT_LAYER, false);
        }

        [CommandMethod("FPI")]
        public static void IntermittentLine()
        {
            FlowPathLines.CopyToLayer(
                FlowPathColours.LINES_INTER_LAYER, true);
        }

        // Places the plate, then saves the drawing under the matching
        // "<Sequence> - <Step> - <name>" and lists it in the tree.
        [CommandMethod("FPHEADER")]
        public static void PlaceHeader()
        {
            if (!FlowPathHeader.Place())
                return;

            string sequence = FlowPathSettings.Sequence;
            string step = FlowPathSettings.Step;

            List<string> known =
                list_control != null
                    ? list_control.GetKnownPrefixes()
                    : null;

            // Name of the drawing before the prefix is added.
            string source = FlowPathNaming.GetBaseName(
                Path.GetFileNameWithoutExtension(
                    Application.DocumentManager.MdiActiveDocument.Name),
                known);

            // New files go into the project folder, next to the list.
            string path = FlowPathSave.SaveWithSequenceStep(
                sequence,
                step,
                known,
                list_control != null ? list_control.ProjectFolder : null);

            if (path != null && list_control != null)
                list_control.AddDrawingToStep(sequence, step, path, source);
        }

        [CommandMethod("FPADDCURRENT")]
        public static void AddCurrentToStep()
        {
            if (list_control != null)
                list_control.AddCurrentDrawing();
        }

        [CommandMethod("FPSAVE")]
        public static void SaveWithSequenceStep()
        {
            FlowPathSave.SaveWithSequenceStep();
        }

        // Saves the open drawings of the Sequences list that have
        // unsaved changes.
        [CommandMethod("FPSAVEALL", CommandFlags.Session)]
        public static void SaveAllListed()
        {
            if (list_control != null)
                list_control.SaveAll();
        }

        // Runs after QSAVE in each drawing saved by Save All.
        [CommandMethod("FPSAVENEXT")]
        public static void SaveNext()
        {
            FlowPathSaveAll.SavedCurrent();
        }

        // Prints every drawing in the Sequences tab, in tree order.
        [CommandMethod("FPPRINTALL", CommandFlags.Session)]
        public static void PrintAll()
        {
            if (list_control == null)
                return;

            FlowPathBatch.Start(list_control.GetDrawingPathsInOrder());
        }

        // Gives up on a stuck Print All or Save All.
        [CommandMethod("FPRESET")]
        public static void ResetBatches()
        {
            FlowPathBatch.Reset();
            FlowPathSaveAll.Reset();

            Application.DocumentManager.MdiActiveDocument.Editor
                .WriteMessage("\nFlow Path batch operations reset.");
        }

        // Internal: plots the drawing the batch has just opened.
        [CommandMethod("FPBATCHPLOT")]
        public static void BatchPlot()
        {
            FlowPathBatch.PlotCurrent();
        }

        [CommandMethod("PFP")]
        public static void PrintPdf()
        {
            FlowPathPlot.PrintPdf();
        }

        [CommandMethod("FP")]
        public static void ApplyFlowPath()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            Editor editor = doc.Editor;

            // Layers are created per drawing; make sure this one has them.
            LayerManager.EnsureLayers(doc);

            // One instrument per command run, so every instrument is its
            // own undo step. FP starts itself again after a pick.
            if (PickInstrument(doc, editor))
                doc.SendStringToExecute("_FP ", true, false, false);
        }

        // Marks one instrument. Returns true when another pick should follow
        // (false after Enter / Esc or an error).
        private static bool PickInstrument(Document doc, Editor editor)
        {
            PromptEntityOptions options = new PromptEntityOptions(
                "\nSelect instrument (Enter to finish): ");

            options.SetRejectMessage(
                "\nSelect a block reference.");

            options.AddAllowedClass(typeof(BlockReference), false);

            PromptEntityResult selection = editor.GetEntity(options);

            if (selection.Status != PromptStatus.OK)
                return false;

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
                            block.DynamicBlockTableRecord, // True name of dynamic blocks.
                            OpenMode.ForRead);

                    if (!definition.Name.StartsWith(
                        FlowPathNames.INSTRUMENT_BLOCK_PREFIX,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        editor.WriteMessage(
                            "\nOnly PDV_INS* blocks are supported.");

                        return true;
                    }

                    highlight_id = FlowPathHatch.Apply(
                        tr,
                        doc.Database,
                        block,
                        state);

                    tr.Commit();
                }

                if (!FlowPathHatch.RequiresText(state))
                    return true;

                PromptStringOptions text_options =
                    new PromptStringOptions(
                        "\nEnter Flow Path text (Enter to skip): ");

                text_options.AllowSpaces = true;

                PromptResult text_result =
                    editor.GetString(text_options);

                if (text_result.Status == PromptStatus.Cancel)
                    return false;

                if (text_result.Status != PromptStatus.OK ||
                    string.IsNullOrWhiteSpace(text_result.StringResult))
                    return true;

                PromptPointResult point_result =
                    editor.GetPoint(
                        "\nPlace Flow Path text: ");

                if (point_result.Status == PromptStatus.Cancel)
                    return false;

                if (point_result.Status != PromptStatus.OK)
                    return true;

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
                FlowPathLog.Error(editor, "Flow Path error", ex);

                return false;
            }
            return true;
        }
    }
}
