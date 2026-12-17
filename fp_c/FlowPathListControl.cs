using Autodesk.AutoCAD.ApplicationServices;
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
        private readonly Label status;
        private readonly ToolTip tooltips;

        private string folder;
        private bool loading;
        private TreeNode hover_node;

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

            status = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 34,
                Padding = new Padding(4, 2, 4, 2)
            };

            tooltips = new ToolTip();

            FlowLayoutPanel toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(2)
            };

            // Row 1: add. Row 2: edit the list.
            AddButton(toolbar, "Add Sequence", AddSequence,
                "Add a new sequence");

            AddButton(toolbar, "Add Step", AddStep,
                "Add a step to the selected sequence");

            AddButton(toolbar, "Add Current", RequestAddCurrent,
                "Save the active drawing as Sequence - Step - name and add it to the selected step");

            toolbar.SetFlowBreak(
                AddButton(toolbar, "Add Files...", AddFiles,
                    "Copy DWG files to Sequence - Step - name and add them to the selected step"),
                true);

            AddButton(toolbar, "Open", OpenSelected,
                "Open the selected drawing (or double-click it)");

            AddButton(toolbar, "Up", () => Move(-1),
                "Move the selected item up (or drag and drop)");

            AddButton(toolbar, "Down", () => Move(1),
                "Move the selected item down (or drag and drop)");

            AddButton(toolbar, "Remove", RemoveSelected,
                "Remove the selected item from the list");

            // Bottom of the form: refresh and print.
            FlowLayoutPanel bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(2)
            };

            AddButton(bottom, "Refresh", () => Reload(true),
                "Re-read the list file");

            AddButton(bottom, "Print All", RequestPrintAll,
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
        }

        private Button AddButton(
            FlowLayoutPanel toolbar,
            string text,
            Action action,
            string tip)
        {
            Button button = new Button
            {
                Text = text,
                AutoSize = true,
                Margin = new Padding(2)
            };

            button.Click += (s, e) => action();

            tooltips.SetToolTip(button, tip);
            toolbar.Controls.Add(button);

            return button;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                tooltips.Dispose();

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

            string new_folder =
                doc != null && doc.IsNamedDrawing
                    ? Path.GetDirectoryName(doc.Name)
                    : null;

            if (!force && new_folder == folder && tree.Nodes.Count > 0)
                return;

            folder = new_folder;

            loading = true;

            try
            {
                tree.Nodes.Clear();

                if (folder == null)
                {
                    ShowStatus("Save the drawing to use the list.");
                    return;
                }

                foreach (SequenceItem sequence in
                    FlowPathList.Load(FlowPathList.GetFilePath(folder)))
                {
                    TreeNode sequence_node =
                        tree.Nodes.Add(sequence.Name);

                    foreach (StepItem step in sequence.Steps)
                    {
                        TreeNode step_node =
                            sequence_node.Nodes.Add(step.Name);

                        foreach (string drawing in step.Drawings)
                            AddDrawingNode(step_node, drawing);
                    }
                }

                tree.ExpandAll();

                ShowStatus(FlowPathList.GetFilePath(folder));
            }
            catch (Exception ex)
            {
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
                            step.Drawings.Add((string)drawing_node.Tag);

                        sequence.Steps.Add(step);
                    }

                    items.Add(sequence);
                }

                FlowPathList.Save(
                    FlowPathList.GetFilePath(folder), items);

                ShowStatus(FlowPathList.GetFilePath(folder));
            }
            catch (Exception ex)
            {
                // Most likely the file is locked by Excel.
                ShowStatus(
                    "Could not save the list (is it open in Excel?): " +
                    ex.Message, true);
            }
        }

        private void ShowStatus(string text, bool error = false)
        {
            status.Text = text;
            status.ForeColor = error ? Color.Firebrick : SystemColors.GrayText;
        }

        // ---- Nodes --------------------------------------------------

        private static TreeNode AddDrawingNode(
            TreeNode step_node,
            string relative_path)
        {
            TreeNode node =
                step_node.Nodes.Add(Path.GetFileName(relative_path));

            node.Tag = relative_path;
            node.ToolTipText = relative_path;

            return node;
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

            if (SelectionApplied != null)
                SelectionApplied();
        }

        private bool CheckFolder()
        {
            if (folder != null)
                return true;

            ShowStatus("Save the drawing to use the list.", true);

            return false;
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
                ShowStatus("Save the drawing to use the list.", true);
                return paths;
            }

            foreach (TreeNode sequence in tree.Nodes)
            {
                foreach (TreeNode step in sequence.Nodes)
                {
                    foreach (TreeNode drawing in step.Nodes)
                    {
                        string path = Path.GetFullPath(
                            Path.Combine(folder, (string)drawing.Tag));

                        if (File.Exists(path))
                            paths.Add(path);
                        else
                            missing.Add(drawing.Text);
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

            // The plate has to match the file name, so place it first.
            if (!FlowPathHeader.Place(sequence, step))
                return;

            string path = FlowPathSave.SaveWithSequenceStep(
                sequence, step, GetKnownPrefixes());

            if (path != null)
                AddDrawings(new[] { path });
        }

        // Lists a saved drawing under the given sequence and step, creating
        // them if they are not in the tree yet.
        public void AddDrawingToStep(
            string sequence,
            string step,
            string full_path)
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

            AddDrawings(new[] { full_path });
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
        // that already carries one is renamed instead of getting two.
        public List<string> GetKnownPrefixes()
        {
            List<string> prefixes = new List<string>();

            foreach (TreeNode sequence in tree.Nodes)
            {
                foreach (TreeNode step in sequence.Nodes)
                {
                    prefixes.Add(
                        FlowPathSave.MakePrefix(sequence.Text, step.Text));
                }
            }

            return prefixes;
        }

        // Copies a source drawing to "<Sequence> - <Step> - <name>.dwg" in
        // the project folder. The copy is a separate file; the source is
        // not changed. Returns the new path, or null if it can't be made.
        private string CopyForStep(string source, TreeNode step_node)
        {
            string name = FlowPathSave.BuildName(
                Path.GetFileNameWithoutExtension(source),
                step_node.Parent.Text,
                step_node.Text,
                GetKnownPrefixes());

            string target = Path.Combine(folder, name + ".dwg");

            if (string.Equals(
                Path.GetFullPath(source),
                Path.GetFullPath(target),
                StringComparison.OrdinalIgnoreCase))
                return target;

            if (File.Exists(target))
            {
                // Never overwrite; use the existing file.
                ShowStatus(
                    "Already exists, linked without copying: " + name + ".dwg");

                return target;
            }

            File.Copy(source, target);

            // Make the plate in the copy match its new name.
            try
            {
                if (!FlowPathHeader.ApplyToFile(
                    target, step_node.Parent.Text, step_node.Text))
                    ShowStatus(
                        "Copied, but no layout found for the plate: " +
                        name + ".dwg", true);
            }
            catch (Exception ex)
            {
                ShowStatus(
                    "Copied, but the plate could not be updated: " +
                    ex.Message, true);
            }

            return target;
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

            List<string> copies = new List<string>();

            try
            {
                foreach (string source in sources)
                    copies.Add(CopyForStep(source, step));
            }
            catch (Exception ex)
            {
                ShowStatus("Could not copy: " + ex.Message, true);
            }

            if (copies.Count > 0)
                AddDrawings(copies);
        }

        private void AddDrawings(IEnumerable<string> full_paths)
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

            foreach (string full_path in full_paths)
            {
                string relative = MakeRelative(folder, full_path);

                if (HasDrawing(step, relative))
                    continue;

                last = AddDrawingNode(step, relative);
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
                    (string)node.Tag, relative,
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

        private void Move(int direction)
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
                Path.Combine(folder, (string)node.Tag));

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
