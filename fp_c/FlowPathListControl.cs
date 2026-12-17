using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace FlowPath
{
    // Palette tab: Sequence > Step > P&ID drawing tree, stored in
    // FlowPathSequences.csv in the folder of the active drawing.
    public class FlowPathListControl : UserControl
    {
        private const int LEVEL_SEQUENCE = 0;
        private const int LEVEL_STEP = 1;
        private const int LEVEL_DRAWING = 2;

        private readonly TreeView tree;
        private readonly TextBox status;
        private readonly ToolTip tooltips;

        // The list file in use and its folder (the project folder).
        private string csv_path;
        private string folder;

        // Set by "Load Project": keeps that list in use whichever
        // drawing is active, until another project is loaded.
        private string pinned_csv;

        // Unsaved-changes state of open drawings, keyed by full path.
        private readonly Dictionary<string, bool> dirty =
            new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private readonly Timer dirty_timer = new Timer { Interval = 1000 };

        // True when the list file could not be read. The tree is then empty,
        // so saving it would wipe the file; saving waits for a good Refresh.
        private bool list_unreadable;

        // Last write time of the list file when it was read or written by
        // this palette; used to notice changes made by someone else.
        private DateTime csv_stamp;

        private bool loading;
        private TreeNode hover_node;

        // The project folder (where the list file is), or null.
        public string ProjectFolder
        {
            get { return folder; }
        }

        // Raised when selecting a node has changed Sequence / Step.
        public event Action SelectionApplied;

        public FlowPathListControl()
        {
            Dock = DockStyle.Fill;

            tree = new TreeView
            {
                Dock = DockStyle.Fill,
                HideSelection = false,
                LabelEdit = true,
                AllowDrop = true,
                ShowNodeToolTips = true
            };

            // A read-only text box so messages can be selected and
            // copied (Ctrl+C or right-click).
            status = new TextBox
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = SystemColors.Control
            };

            tooltips = new ToolTip();

            // Row 1: add. Row 2: edit the list. Equal sizes, full width.
            TableLayoutPanel toolbar = CreateGrid(4, 2, DockStyle.Top);

            AddButton(toolbar, 0, 0, "Add Sequence", AddSequence,
                "Add a new sequence");

            AddButton(toolbar, 1, 0, "Add Step", AddStep,
                "Add a step to the selected sequence");

            AddButton(toolbar, 2, 0, "Add Current", RequestAddCurrent,
                "Save the active drawing as Sequence - Step - name and add it to the selected step");

            AddButton(toolbar, 3, 0, "Add Files...", AddFiles,
                "Copy DWG files to Sequence - Step - name and add them to the selected step");

            AddButton(toolbar, 0, 1, "Open", OpenSelected,
                "Open the selected drawing (or double-click it)");

            AddButton(toolbar, 1, 1, "Up", () => MoveSelected(-1),
                "Move the selected item up (or drag and drop)");

            AddButton(toolbar, 2, 1, "Down", () => MoveSelected(1),
                "Move the selected item down (or drag and drop)");

            AddButton(toolbar, 3, 1, "Remove", RemoveSelected,
                "Remove the selected item from the list");

            // Bottom of the form: project, save, refresh and print.
            TableLayoutPanel bottom = CreateGrid(2, 2, DockStyle.Bottom);

            AddButton(bottom, 0, 0, "Load Project...", LoadProject,
                "Open a Sequences CSV file (works without a saved drawing)");

            AddButton(bottom, 1, 0, "Save All", RequestSaveAll,
                "Save every open drawing of the list that has unsaved changes (*)");

            AddButton(bottom, 0, 1, "Refresh", () => Reload(true),
                "Re-read the list file");

            AddButton(bottom, 1, 1, "Print All", RequestPrintAll,
                "Print every drawing to PDF in the order shown (command FPPRINTALL)");

            // Fill is added first so it is docked last; the status line
            // is added after the buttons so it stays lowest.
            Controls.Add(tree);
            Controls.Add(bottom);
            Controls.Add(status);
            Controls.Add(toolbar);

            tree.AfterSelect += (s, e) =>
            {
                if (!loading)
                    ApplySelection(e.Node);
            };

            tree.BeforeLabelEdit += (s, e) =>
            {
                if (e.Node.Level == LEVEL_DRAWING)
                    e.CancelEdit = true;
            };

            tree.AfterLabelEdit += OnAfterLabelEdit;

            tree.NodeMouseDoubleClick += (s, e) =>
            {
                if (e.Node.Level == LEVEL_DRAWING)
                    OpenDrawing(e.Node);
            };

            tree.ItemDrag += (s, e) =>
                tree.DoDragDrop(e.Item, DragDropEffects.Move);

            tree.DragOver += OnDragOver;
            tree.DragLeave += (s, e) => ClearHover();
            tree.DragDrop += OnDragDrop;

            ShowStatus("");

            AcApp.DocumentManager.DocumentToBeDeactivated +=
                OnDocumentToBeDeactivated;

            AcApp.DocumentManager.DocumentDestroyed += OnDocumentDestroyed;

            dirty_timer.Tick += (s, e) =>
            {
                if (Visible)
                    UpdateDirtyMarks();
            };

            dirty_timer.Start();
        }

        private const int BUTTON_ROW_HEIGHT = 30;

        // A grid of equal-sized cells that fills the palette width.
        private static TableLayoutPanel CreateGrid(
            int columns,
            int rows,
            DockStyle dock)
        {
            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = dock,
                ColumnCount = columns,
                RowCount = rows,
                Height = rows * BUTTON_ROW_HEIGHT + 4,
                Padding = new Padding(2)
            };

            for (int i = 0; i < columns; i++)
                grid.ColumnStyles.Add(
                    new ColumnStyle(SizeType.Percent, 100f / columns));

            for (int i = 0; i < rows; i++)
                grid.RowStyles.Add(
                    new RowStyle(SizeType.Percent, 100f / rows));

            return grid;
        }

        private Button AddButton(
            TableLayoutPanel grid,
            int column,
            int row,
            string text,
            Action action,
            string tip)
        {
            Button button = new Button
            {
                Text = text,
                Dock = DockStyle.Fill,
                Margin = new Padding(2)
            };

            button.Click += (s, e) => action();

            tooltips.SetToolTip(button, tip);
            grid.Controls.Add(button, column, row);

            return button;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                dirty_timer.Dispose();
                tooltips.Dispose();

                AcApp.DocumentManager.DocumentToBeDeactivated -=
                    OnDocumentToBeDeactivated;

                AcApp.DocumentManager.DocumentDestroyed -=
                    OnDocumentDestroyed;
            }

            base.Dispose(disposing);
        }

        // ---- Loading and saving -------------------------------------

        // Loads the list for the folder of the active drawing.
        public void ReloadForActiveDocument()
        {
            Reload(false);
        }

        private void Reload(bool force)
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;

            string new_csv = pinned_csv;

            if (new_csv == null && doc != null && doc.IsNamedDrawing)
                new_csv = FlowPathList.GetFilePath(
                    Path.GetDirectoryName(doc.Name));

            if (!force && new_csv == csv_path && tree.Nodes.Count > 0)
                return;

            csv_path = new_csv;
            folder = new_csv != null ? Path.GetDirectoryName(new_csv) : null;

            loading = true;
            list_unreadable = false;

            try
            {
                tree.Nodes.Clear();

                if (folder == null)
                {
                    ShowStatus("Save the drawing or use Load Project to use the list.");
                    return;
                }

                foreach (SequenceItem sequence in
                    FlowPathList.Load(csv_path))
                {
                    TreeNode sequence_node =
                        tree.Nodes.Add(sequence.Name);

                    foreach (StepItem step in sequence.Steps)
                    {
                        TreeNode step_node =
                            sequence_node.Nodes.Add(step.Name);

                        foreach (DrawingItem drawing in step.Drawings)
                            AddDrawingNode(step_node, drawing);
                    }
                }

                csv_stamp = GetStamp();

                tree.ExpandAll();

                ShowStatus(csv_path);
                UpdateDirtyMarks();
            }
            catch (Exception ex)
            {
                list_unreadable = true;

                ShowStatus("Could not read the list: " + ex.Message, true);
            }
            finally
            {
                loading = false;
            }
        }

        private void Save()
        {
            if (folder == null)
                return;

            if (list_unreadable)
            {
                ShowStatus(
                    "The list file could not be read, so it was not " +
                    "overwritten. Fix the file and press Refresh.", true);

                return;
            }

            if (ChangedOnDisk() && !ConfirmOverwrite())
                return;

            try
            {
                List<SequenceItem> items = new List<SequenceItem>();

                foreach (TreeNode sequence_node in tree.Nodes)
                {
                    SequenceItem sequence =
                        new SequenceItem { Name = sequence_node.Text };

                    foreach (TreeNode step_node in sequence_node.Nodes)
                    {
                        StepItem step =
                            new StepItem { Name = step_node.Text };

                        foreach (TreeNode drawing_node in step_node.Nodes)
                            step.Drawings.Add((DrawingItem)drawing_node.Tag);

                        sequence.Steps.Add(step);
                    }

                    items.Add(sequence);
                }

                FlowPathList.Save(
                    csv_path, items);

                csv_stamp = GetStamp();

                ShowStatus(csv_path);
            }
            catch (Exception ex)
            {
                // Most likely the file is locked by Excel.
                ShowStatus(
                    "Could not save the list (is it open in Excel?): " +
                    ex.Message, true);
            }
        }

        private DateTime GetStamp()
        {
            return File.Exists(csv_path)
                ? File.GetLastWriteTimeUtc(csv_path)
                : DateTime.MinValue;
        }

        private bool ChangedOnDisk()
        {
            return csv_path != null && GetStamp() != csv_stamp;
        }

        // The list file was changed outside this palette (Excel, another
        // user). Returns true if the user chose to overwrite it; otherwise
        // the list is re-read from disk and the pending change is dropped.
        private bool ConfirmOverwrite()
        {
            DialogResult answer = MessageBox.Show(
                "The list file was changed outside the palette since it " +
                "was loaded:\n\n" + csv_path + "\n\n" +
                "Yes = overwrite it with the list shown here.\n" +
                "No = reload it from disk (your last change is dropped).",
                "Flow Path",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (answer == DialogResult.Yes)
                return true;

            Reload(true);

            ShowStatus(
                "The list was reloaded from disk. Repeat your change.",
                true);

            return false;
        }

        // Messages collected while an action runs. Saving the list at the
        // end of the action would overwrite the status line, so they are
        // shown afterwards.
        private readonly List<string> pending_notes = new List<string>();
        private bool pending_error;

        private void AddNote(string text, bool error)
        {
            pending_notes.Add(text);

            if (error)
                pending_error = true;
        }

        private void ShowPendingNotes()
        {
            if (pending_notes.Count > 0)
                ShowStatus(
                    string.Join("  ", pending_notes), pending_error);

            pending_notes.Clear();
            pending_error = false;
        }

        private void ShowStatus(string text, bool error = false)
        {
            status.Text = text;
            status.ForeColor = error ? Color.Firebrick : SystemColors.GrayText;
        }

        // ---- Nodes --------------------------------------------------

        private static TreeNode AddDrawingNode(
            TreeNode step_node,
            DrawingItem drawing)
        {
            TreeNode node =
                step_node.Nodes.Add(Path.GetFileName(drawing.Path));

            node.Tag = drawing;
            node.ToolTipText = drawing.Path;

            return node;
        }

        // Path of a drawing node relative to the project folder.
        private static string RelativePath(TreeNode node)
        {
            return ((DrawingItem)node.Tag).Path;
        }

        private static TreeNode GetAncestor(TreeNode node, int level)
        {
            while (node != null && node.Level > level)
                node = node.Parent;

            return node != null && node.Level == level ? node : null;
        }

        private static bool HasName(TreeNodeCollection nodes, string name)
        {
            foreach (TreeNode node in nodes)
            {
                if (node.Text.Equals(
                    name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        // Putting a node on the selection sets Sequence / Step in the
        // palette so FPHEADER and FPSAVE use them.
        private void ApplySelection(TreeNode node)
        {
            TreeNode sequence = GetAncestor(node, LEVEL_SEQUENCE);
            TreeNode step = GetAncestor(node, LEVEL_STEP);

            if (sequence == null)
                return;

            FlowPathSettings.Sequence = sequence.Text;
            FlowPathSettings.Step = step != null ? step.Text : "";
            FlowPathSettings.HeaderFromDrawing = false;

            if (SelectionApplied != null)
                SelectionApplied();
        }

        private bool CheckFolder()
        {
            if (folder != null)
                return true;

            ShowStatus("Save the drawing or use Load Project to use the list.", true);

            return false;
        }

        // ---- Project and unsaved-changes marks ----------------------

        private const string DIRTY_MARK = " *";

        private void LoadProject()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Load project (Sequences CSV)";
                dialog.Filter = "Sequences list (*.csv)|*.csv";
                dialog.CheckFileExists = true;

                if (folder != null)
                    dialog.InitialDirectory = folder;

                if (dialog.ShowDialog() != DialogResult.OK)
                    return;

                pinned_csv = dialog.FileName;
            }

            Reload(true);
        }

        // Full path of a drawing node.
        private string GetFullPath(TreeNode node)
        {
            return Path.GetFullPath(
                Path.Combine(folder, RelativePath(node)));
        }

        private void SetDirty(string path, bool value)
        {
            if (!string.IsNullOrEmpty(path))
                dirty[path] = value;
        }

        // The palette cannot be told when a drawing changes, so the
        // active drawing's DBMOD is sampled; other drawings keep the
        // value they had when they were last active.
        private void SampleActiveDocument()
        {
            try
            {
                Document active = AcApp.DocumentManager.MdiActiveDocument;

                if (active != null && active.IsNamedDrawing)
                    SetDirty(
                        active.Name,
                        Convert.ToInt32(
                            AcApp.GetSystemVariable("DBMOD")) != 0);
            }
            catch
            {
                // AutoCAD is busy or closing; try again on the next tick.
            }
        }

        private void UpdateDirtyMarks()
        {
            if (folder == null)
                return;

            SampleActiveDocument();

            foreach (TreeNode sequence in tree.Nodes)
                foreach (TreeNode step in sequence.Nodes)
                    foreach (TreeNode node in step.Nodes)
                    {
                        bool is_dirty;

                        dirty.TryGetValue(GetFullPath(node), out is_dirty);

                        string text = Path.GetFileName(RelativePath(node)) +
                            (is_dirty ? DIRTY_MARK : "");

                        if (node.Text != text)
                            node.Text = text;
                    }
        }

        private void OnDocumentToBeDeactivated(
            object sender, DocumentCollectionEventArgs e)
        {
            SampleActiveDocument();
        }

        private void OnDocumentDestroyed(
            object sender, DocumentDestroyedEventArgs e)
        {
            dirty.Remove(e.FileName);
        }

        private void RequestSaveAll()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            doc.SendStringToExecute(
                "\x03\x03_FPSAVEALL ", true, false, false);
        }

        // Saves every open drawing of the list that has unsaved changes.
        // Runs inside the FPSAVEALL command; the drawings are saved one
        // after the other by FlowPathSaveAll.
        public void SaveAll()
        {
            if (folder == null)
            {
                ShowStatus("Load a project first.", true);
                return;
            }

            if (FlowPathSaveAll.Running && !FlowPathSaveAll.IsStale)
            {
                ShowStatus(
                    "Save All is already running. If it is stuck, " +
                    "run FPRESET.", true);
                return;
            }

            SampleActiveDocument();

            HashSet<string> listed =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (TreeNode sequence in tree.Nodes)
                foreach (TreeNode step in sequence.Nodes)
                    foreach (TreeNode node in step.Nodes)
                        listed.Add(GetFullPath(node));

            List<string> to_save = new List<string>();
            List<string> read_only = new List<string>();

            foreach (Document doc in AcApp.DocumentManager)
            {
                bool is_dirty;

                if (!doc.IsNamedDrawing ||
                    !listed.Contains(doc.Name) ||
                    !dirty.TryGetValue(doc.Name, out is_dirty) ||
                    !is_dirty)
                    continue;

                if (doc.IsReadOnly)
                    read_only.Add(Path.GetFileName(doc.Name) + " (read-only)");
                else
                    to_save.Add(doc.Name);
            }

            if (to_save.Count == 0)
            {
                if (read_only.Count > 0)
                    ShowStatus(
                        "Could not save: " + string.Join(", ", read_only),
                        true);
                else
                    ShowStatus("Nothing to save.");

                return;
            }

            FlowPathSaveAll.Start(
                to_save,
                (saved, failed) =>
                {
                    SampleActiveDocument();
                    UpdateDirtyMarks();

                    failed.AddRange(read_only);

                    if (failed.Count > 0)
                        ShowStatus(
                            "Could not save: " + string.Join(", ", failed),
                            true);
                    else
                        ShowStatus("Saved " + saved + " drawing(s).");
                });
        }

        // ---- Buttons ------------------------------------------------

        private void AddSequence()
        {
            if (!CheckFolder())
                return;

            string name = PromptDialog.Show("Add Sequence", "Sequence name:", "");

            if (name == null)
                return;

            if (HasName(tree.Nodes, name))
            {
                ShowStatus("That sequence already exists.", true);
                return;
            }

            tree.SelectedNode = tree.Nodes.Add(name);

            Save();
        }

        private void AddStep()
        {
            if (!CheckFolder())
                return;

            TreeNode sequence =
                GetAncestor(tree.SelectedNode, LEVEL_SEQUENCE);

            if (sequence == null)
            {
                ShowStatus("Select a sequence first.", true);
                return;
            }

            string name = PromptDialog.Show("Add Step", "Step name:", "");

            if (name == null)
                return;

            if (HasName(sequence.Nodes, name))
            {
                ShowStatus("That step already exists in the sequence.", true);
                return;
            }

            TreeNode step = sequence.Nodes.Add(name);
            sequence.Expand();
            tree.SelectedNode = step;

            Save();
        }

        private void RequestPrintAll()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            doc.SendStringToExecute(
                "\x03\x03_FPPRINTALL ", true, false, false);
        }

        // Full paths of every drawing in the list, in tree order.
        // Missing files are skipped and reported on the status line.
        public List<string> GetDrawingPathsInOrder()
        {
            List<string> paths = new List<string>();
            List<string> missing = new List<string>();

            if (folder == null)
            {
                ShowStatus("Save the drawing or use Load Project to use the list.", true);
                return paths;
            }

            foreach (TreeNode sequence in tree.Nodes)
            {
                foreach (TreeNode step in sequence.Nodes)
                {
                    foreach (TreeNode drawing in step.Nodes)
                    {
                        string path = Path.GetFullPath(
                            Path.Combine(folder, RelativePath(drawing)));

                        if (File.Exists(path))
                            paths.Add(path);
                        else
                            missing.Add(
                                Path.GetFileName(RelativePath(drawing)));
                    }
                }
            }

            if (missing.Count > 0)
                ShowStatus(
                    "Skipped (file not found): " +
                    string.Join(", ", missing), true);

            return paths;
        }

        // Button: SAVEAS has to run as a command, so start FPADDCURRENT.
        private void RequestAddCurrent()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;

            if (doc == null || !doc.IsNamedDrawing)
            {
                ShowStatus("Save the active drawing first.", true);
                return;
            }

            string sequence;
            string step;

            if (!TryGetSelectedStep(out sequence, out step))
            {
                ShowStatus("Select a step first.", true);
                return;
            }

            doc.SendStringToExecute(
                "\x03\x03_FPADDCURRENT ", true, false, false);
        }

        // Runs as the FPADDCURRENT command: saves the active drawing
        // under "<Sequence> - <Step> - <name>.dwg" and lists that file
        // under the selected step. The original file is left as it was.
        public void AddCurrentDrawing()
        {
            string sequence;
            string step;

            if (!TryGetSelectedStep(out sequence, out step))
            {
                ShowStatus("Select a step first.", true);
                return;
            }

            Document doc = AcApp.DocumentManager.MdiActiveDocument;

            // Name of the drawing before the prefix is added.
            string source = FlowPathSave.GetBaseName(
                Path.GetFileNameWithoutExtension(doc.Name),
                GetKnownPrefixes());

            // The plate has to match the file name, so place it first.
            if (!FlowPathHeader.Place(sequence, step))
                return;

            string path = FlowPathSave.SaveWithSequenceStep(
                sequence, step, GetKnownPrefixes(), folder);

            if (path != null)
                AddDrawings(new[]
                {
                    new DrawingItem { Path = path, Source = source }
                });
        }

        // Lists a saved drawing under the given sequence and step, creating
        // them if they are not in the tree yet.
        public void AddDrawingToStep(
            string sequence,
            string step,
            string full_path,
            string source)
        {
            sequence = sequence.Trim();
            step = step.Trim();

            if (folder == null)
                Reload(true);

            if (folder == null || sequence.Length == 0 || step.Length == 0)
                return;

            TreeNode sequence_node = FindNode(tree.Nodes, sequence);

            if (sequence_node == null)
                sequence_node = tree.Nodes.Add(sequence);

            TreeNode step_node = FindNode(sequence_node.Nodes, step);

            if (step_node == null)
                step_node = sequence_node.Nodes.Add(step);

            sequence_node.Expand();
            tree.SelectedNode = step_node;

            AddDrawings(new[]
            {
                new DrawingItem { Path = full_path, Source = source }
            });
        }

        private static TreeNode FindNode(TreeNodeCollection nodes, string name)
        {
            foreach (TreeNode node in nodes)
            {
                if (node.Text.Equals(
                    name, StringComparison.OrdinalIgnoreCase))
                    return node;
            }

            return null;
        }

        private bool TryGetSelectedStep(out string sequence, out string step)
        {
            TreeNode step_node = GetAncestor(tree.SelectedNode, LEVEL_STEP);

            sequence = step_node != null ? step_node.Parent.Text : null;
            step = step_node != null ? step_node.Text : null;

            return step_node != null;
        }

        // "<Sequence> - <Step> - " for every step in the list, so a file
        // that already carries one is renamed instead of getting two. The
        // prefixes of files already in the list are learned from their
        // Source column, so they are still recognised after a step has
        // been renamed or removed.
        public List<string> GetKnownPrefixes()
        {
            List<string> prefixes = new List<string>();

            foreach (TreeNode sequence in tree.Nodes)
            {
                foreach (TreeNode step in sequence.Nodes)
                {
                    prefixes.Add(
                        FlowPathSave.MakePrefix(sequence.Text, step.Text));

                    foreach (TreeNode node in step.Nodes)
                    {
                        string learned = LearnPrefix((DrawingItem)node.Tag);

                        if (learned != null &&
                            !prefixes.Exists(p => string.Equals(
                                p, learned,
                                StringComparison.OrdinalIgnoreCase)))
                            prefixes.Add(learned);
                    }
                }
            }

            return prefixes;
        }

        // The prefix a listed file name has in front of its Source, or null.
        private static string LearnPrefix(DrawingItem drawing)
        {
            if (string.IsNullOrEmpty(drawing.Source))
                return null;

            string name = Path.GetFileNameWithoutExtension(drawing.Path);

            if (name.Length > drawing.Source.Length &&
                name.EndsWith(
                    drawing.Source, StringComparison.OrdinalIgnoreCase))
                return name.Substring(
                    0, name.Length - drawing.Source.Length);

            return null;
        }

        // Copies a source drawing to "<Sequence> - <Step> - <name>.dwg" in
        // the project folder. The copy is a separate file; the source is
        // not changed. Returns the new file (full path) and the source name
        // without any prefix.
        private DrawingItem CopyForStep(string source, TreeNode step_node)
        {
            List<string> known = GetKnownPrefixes();
            string original = Path.GetFileNameWithoutExtension(source);

            string name = FlowPathSave.BuildName(
                original,
                step_node.Parent.Text,
                step_node.Text,
                known);

            DrawingItem result = new DrawingItem
            {
                Source = FlowPathSave.GetBaseName(original, known)
            };

            string target = Path.Combine(folder, name + ".dwg");

            if (string.Equals(
                Path.GetFullPath(source),
                Path.GetFullPath(target),
                StringComparison.OrdinalIgnoreCase))
            {
                result.Path = target;
                return result;
            }

            if (File.Exists(target))
            {
                // Never overwrite; use the existing file.
                AddNote(
                    "Already exists, linked without copying: " + name + ".dwg",
                    false);

                result.Path = target;
                return result;
            }

            File.Copy(source, target);

            // File.Copy keeps the read-only flag of the source; the copy is
            // ours to edit, so clear it (otherwise the plate update and
            // every later save fail with "write protected").
            File.SetAttributes(
                target,
                File.GetAttributes(target) & ~FileAttributes.ReadOnly);

            // Make the plate in the copy match its new name.
            try
            {
                if (!FlowPathHeader.ApplyToFile(
                    target, step_node.Parent.Text, step_node.Text))
                    AddNote(
                        "Copied, but no layout found for the plate: " +
                        name + ".dwg",
                        true);
            }
            catch (Exception ex)
            {
                AddNote(
                    "Copied, but the plate could not be updated: " +
                    ex.Message,
                    true);
            }

            result.Path = target;
            return result;
        }

        private void AddFiles()
        {
            if (!CheckFolder())
                return;

            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Add P&ID drawings";
                dialog.Filter = "AutoCAD drawings (*.dwg)|*.dwg";
                dialog.Multiselect = true;
                dialog.InitialDirectory = folder;

                if (dialog.ShowDialog() == DialogResult.OK)
                    AddCopies(dialog.FileNames);
            }
        }

        private void AddCopies(IEnumerable<string> sources)
        {
            TreeNode step = GetAncestor(tree.SelectedNode, LEVEL_STEP);

            if (step == null)
            {
                ShowStatus("Select a step first.", true);
                return;
            }

            List<DrawingItem> copies = new List<DrawingItem>();

            try
            {
                foreach (string source in sources)
                    copies.Add(CopyForStep(source, step));
            }
            catch (Exception ex)
            {
                AddNote("Could not copy: " + ex.Message, true);
            }

            if (copies.Count > 0)
                AddDrawings(copies);

            ShowPendingNotes();
        }

        // Lists drawings (full paths) under the selected step.
        private void AddDrawings(IEnumerable<DrawingItem> drawings)
        {
            if (!CheckFolder())
                return;

            TreeNode step = GetAncestor(tree.SelectedNode, LEVEL_STEP);

            if (step == null)
            {
                ShowStatus("Select a step first.", true);
                return;
            }

            TreeNode last = null;

            foreach (DrawingItem drawing in drawings)
            {
                string relative = MakeRelative(folder, drawing.Path);

                if (HasDrawing(step, relative))
                    continue;

                last = AddDrawingNode(
                    step,
                    new DrawingItem
                    {
                        Path = relative,
                        Source = drawing.Source
                    });
            }

            step.Expand();

            if (last != null)
                tree.SelectedNode = last;

            Save();
        }

        private static bool HasDrawing(TreeNode step, string relative)
        {
            foreach (TreeNode node in step.Nodes)
            {
                if (string.Equals(
                    RelativePath(node), relative,
                    StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        // Path of a file relative to the project folder.
        private static string MakeRelative(string folder, string full_path)
        {
            Uri base_uri = new Uri(
                folder.TrimEnd('\\') + Path.DirectorySeparatorChar);

            Uri file_uri = new Uri(full_path);

            return Uri.UnescapeDataString(
                    base_uri.MakeRelativeUri(file_uri).ToString())
                .Replace('/', '\\');
        }

        private void MoveSelected(int direction)
        {
            TreeNode node = tree.SelectedNode;

            if (node == null)
                return;

            TreeNodeCollection siblings =
                node.Parent != null ? node.Parent.Nodes : tree.Nodes;

            int index = node.Index;
            int target = index + direction;

            if (target < 0 || target >= siblings.Count)
                return;

            node.Remove();
            siblings.Insert(target, node);
            tree.SelectedNode = node;

            Save();
        }

        private void RemoveSelected()
        {
            TreeNode node = tree.SelectedNode;

            if (node == null)
                return;

            if (node.Nodes.Count > 0 &&
                MessageBox.Show(
                    "Remove \"" + node.Text + "\" and everything under it " +
                    "from the list? The drawings are not deleted.",
                    "Remove",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            node.Remove();

            Save();
        }

        private void OpenSelected()
        {
            TreeNode node = tree.SelectedNode;

            if (node != null && node.Level == LEVEL_DRAWING)
                OpenDrawing(node);
        }

        private void OpenDrawing(TreeNode node)
        {
            if (folder == null)
                return;

            string path = Path.GetFullPath(
                Path.Combine(folder, RelativePath(node)));

            if (!File.Exists(path))
            {
                ShowStatus("File not found: " + path, true);
                return;
            }

            DocumentCollection documents = AcApp.DocumentManager;

            foreach (Document open in documents)
            {
                if (string.Equals(
                    open.Name, path, StringComparison.OrdinalIgnoreCase))
                {
                    documents.MdiActiveDocument = open;
                    return;
                }
            }

            // A modeless window has to switch to the application
            // context before it can open a drawing.
            documents.ExecuteInApplicationContext(
                state => documents.Open(path, false),
                null);
        }

        // ---- Rename -------------------------------------------------

        private void OnAfterLabelEdit(object sender, NodeLabelEditEventArgs e)
        {
            // We apply the new text ourselves so it can be validated.
            e.CancelEdit = true;

            if (e.Label == null)
                return;

            string name = e.Label.Trim();

            if (name.Length == 0 ||
                name.Equals(e.Node.Text, StringComparison.Ordinal))
                return;

            TreeNodeCollection siblings =
                e.Node.Parent != null ? e.Node.Parent.Nodes : tree.Nodes;

            foreach (TreeNode sibling in siblings)
            {
                if (sibling != e.Node &&
                    sibling.Text.Equals(
                        name, StringComparison.OrdinalIgnoreCase))
                {
                    ShowStatus("That name already exists here.", true);
                    return;
                }
            }

            e.Node.Text = name;

            Save();
            ApplySelection(e.Node);
        }

        // ---- Drag and drop ------------------------------------------

        private void OnDragOver(object sender, DragEventArgs e)
        {
            ClearHover();

            TreeNode dragged = (TreeNode)e.Data.GetData(typeof(TreeNode));
            TreeNode target = GetDropTarget(e);

            if (dragged == null || !CanDrop(dragged, target))
            {
                e.Effect = DragDropEffects.None;
                return;
            }

            e.Effect = DragDropEffects.Move;

            hover_node = target;
            hover_node.BackColor = SystemColors.Highlight;
            hover_node.ForeColor = SystemColors.HighlightText;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            ClearHover();

            TreeNode dragged = (TreeNode)e.Data.GetData(typeof(TreeNode));
            TreeNode target = GetDropTarget(e);

            if (dragged == null || !CanDrop(dragged, target))
                return;

            if (target.Level == dragged.Level)
            {
                // Same level: put it where the target is.
                TreeNodeCollection siblings =
                    target.Parent != null
                        ? target.Parent.Nodes
                        : tree.Nodes;

                bool after = dragged.Parent == target.Parent &&
                    dragged.Index < target.Index;

                dragged.Remove();

                siblings.Insert(
                    target.Index + (after ? 1 : 0), dragged);
            }
            else
            {
                // Dropped on the parent level: move to the end of it.
                dragged.Remove();
                target.Nodes.Add(dragged);
                target.Expand();
            }

            tree.SelectedNode = dragged;

            Save();
        }

        private TreeNode GetDropTarget(DragEventArgs e)
        {
            return tree.GetNodeAt(
                tree.PointToClient(new Point(e.X, e.Y)));
        }

        // A node can go next to a node of its own level (any parent),
        // or onto the node one level above it.
        private static bool CanDrop(TreeNode dragged, TreeNode target)
        {
            if (target == null || target == dragged)
                return false;

            for (TreeNode n = target; n != null; n = n.Parent)
            {
                if (n == dragged)
                    return false;
            }

            return target.Level == dragged.Level ||
                   target.Level == dragged.Level - 1;
        }

        private void ClearHover()
        {
            if (hover_node == null)
                return;

            hover_node.BackColor = Color.Empty;
            hover_node.ForeColor = Color.Empty;
            hover_node = null;
        }
    }

    // Small modal text prompt.
    internal static class PromptDialog
    {
        // Returns the trimmed text, or null if cancelled or empty.
        public static string Show(string title, string label, string value)
        {
            using (Form form = new Form())
            using (Label text = new Label())
            using (TextBox box = new TextBox())
            using (Button ok = new Button())
            using (Button cancel = new Button())
            {
                form.Text = title;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterScreen;
                form.MinimizeBox = false;
                form.MaximizeBox = false;
                form.ShowInTaskbar = false;
                form.ClientSize = new Size(360, 100);

                text.Text = label;
                text.SetBounds(12, 12, 336, 18);

                box.Text = value;
                box.SetBounds(12, 34, 336, 24);

                ok.Text = "OK";
                ok.DialogResult = DialogResult.OK;
                ok.SetBounds(192, 66, 75, 26);

                cancel.Text = "Cancel";
                cancel.DialogResult = DialogResult.Cancel;
                cancel.SetBounds(273, 66, 75, 26);

                form.AcceptButton = ok;
                form.CancelButton = cancel;

                form.Controls.AddRange(
                    new Control[] { text, box, ok, cancel });

                if (AcApp.ShowModalDialog(form) != DialogResult.OK)
                    return null;

                string result = box.Text.Trim();

                return result.Length == 0 ? null : result;
            }
        }
    }
}
