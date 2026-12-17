using Autodesk.AutoCAD.ApplicationServices;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FlowPath
{
    public class FlowPathControl : UserControl
    {
        private readonly FlowLayoutPanel list;
        private readonly ToolTip command_tooltips;
        private readonly List<RadioButton> radios = new List<RadioButton>();
        private readonly List<Label> details = new List<Label>();
        private TextBox sequence_box;
        private TextBox step_box;
        private NumericUpDown text_size_box;
        private CheckBox line_width_box;
        private bool syncing;

        // True while the boxes are filled by the program, not typed in.
        private bool refreshing;

        private const int ROW_MIN_WIDTH = 265;
        private const int ROW_HEIGHT = 54;
        private const int ROW_WIDTH_MARGIN = 30;
        private const int DETAIL_LEFT = 110;
        private const int DETAIL_MIN_WIDTH = 120;
        private const int DETAIL_RIGHT_MARGIN = 6;

        public FlowPathControl()
        {
            Dock = DockStyle.Fill;

            list = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(5)
            };

            Controls.Add(list);

            TableLayoutPanel command_bar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 2,
                RowCount = 4,
                Height = 172
            };

            command_bar.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 50));

            command_bar.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 50));

            command_bar.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 36));

            command_bar.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 64));

            command_bar.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 36));

            command_bar.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 36));

            Button btn_save = new Button
            {
                Text = "Save As Sequence - Step",
                Dock = DockStyle.Fill
            };

            btn_save.Click += (s, e) =>
                RunAutoCadCommand("FPSAVE");

            Button btn_header = new Button
            {
                Text = "Place Sequence / Step",
                Dock = DockStyle.Fill
            };

            btn_header.Click += (s, e) =>
                RunAutoCadCommand("FPHEADER");

            Button btn_fp = new Button
            {
                Text = "Mark Instrument",
                Dock = DockStyle.Fill
            };

            Button btn_fpc = new Button
            {
                Text = "Continuous Line",
                Dock = DockStyle.Fill
            };

            Button btn_fpi = new Button
            {
                Text = "Intermittent Line",
                Dock = DockStyle.Fill
            };

            Button btn_pfp = new Button
            {
                Text = "Print PDF",
                Dock = DockStyle.Fill
            };

            btn_fp.Click += (s, e) =>
                RunAutoCadCommand("FP");

            btn_fpc.Click += (s, e) =>
                RunAutoCadCommand("FPC");

            btn_fpi.Click += (s, e) =>
                RunAutoCadCommand("FPI");

            btn_pfp.Click += (s, e) =>
                RunAutoCadCommand("PFP");

            // Row 0: Sequence / Step box. Row 1: large Mark Instrument.
            // Row 2: lines. Row 3: Print PDF and Save.
            command_bar.Controls.Add(btn_header, 0, 0);
            command_bar.SetColumnSpan(btn_header, 2);
            command_bar.Controls.Add(btn_fp, 0, 1);
            command_bar.SetColumnSpan(btn_fp, 2);
            command_bar.Controls.Add(btn_fpc, 0, 2);
            command_bar.Controls.Add(btn_fpi, 1, 2);
            command_bar.Controls.Add(btn_pfp, 0, 3);
            command_bar.Controls.Add(btn_save, 1, 3);

            command_tooltips = new ToolTip
            {
                AutoPopDelay = 10000,
                InitialDelay = 500,
                ReshowDelay = 100
            };

            command_tooltips.SetToolTip(
                btn_fp,
                "Mark instrument highlights. Command: FP");

            command_tooltips.SetToolTip(
                btn_fpc,
                "Draw continuous Flow Path lines. Command: FPC");

            command_tooltips.SetToolTip(
                btn_fpi,
                "Draw intermittent Flow Path lines. Command: FPI");

            command_tooltips.SetToolTip(
                btn_pfp,
                "Print Flow Path to PDF. Command: PFP");

            command_tooltips.SetToolTip(
                btn_header,
                "Draw the Sequence / Step box. Command: FPHEADER");

            command_tooltips.SetToolTip(
                btn_save,
                "Save as Sequence - Step - file name. Command: FPSAVE");

            Controls.Add(command_bar);

            Controls.Add(CreateBottomPanel());

            // Sequence and Step inputs sit above the buttons.
            Controls.Add(CreateStepPanel());

            foreach (FlowPathState state in FlowPathStates.All)
                AddEntry(state.Code, state.Description);

            list.SizeChanged += (s, e) => ResizeRows();

            ResizeRows();
        }

        // Sequence and Step text, kept in FlowPathSettings.
        private TableLayoutPanel CreateStepPanel()
        {
            TableLayoutPanel panel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 2,
                RowCount = 2,
                Height = 62,
                Padding = new Padding(5, 4, 5, 0)
            };

            panel.ColumnStyles.Add(
                new ColumnStyle(SizeType.Absolute, 70));

            panel.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100));

            panel.RowStyles.Add(
                new RowStyle(SizeType.Percent, 50));

            panel.RowStyles.Add(
                new RowStyle(SizeType.Percent, 50));

            sequence_box = new TextBox
            {
                Dock = DockStyle.Fill,
                Text = FlowPathSettings.Sequence
            };

            step_box = new TextBox
            {
                Dock = DockStyle.Fill,
                Text = FlowPathSettings.Step
            };

            sequence_box.TextChanged += (s, e) =>
            {
                FlowPathSettings.Sequence = sequence_box.Text;

                if (!refreshing)
                    FlowPathSettings.HeaderFromDrawing = false;
            };

            step_box.TextChanged += (s, e) =>
            {
                FlowPathSettings.Step = step_box.Text;

                if (!refreshing)
                    FlowPathSettings.HeaderFromDrawing = false;
            };

            panel.Controls.Add(CreateStepLabel("Sequence"), 0, 0);
            panel.Controls.Add(sequence_box, 1, 0);
            panel.Controls.Add(CreateStepLabel("Step"), 0, 1);
            panel.Controls.Add(step_box, 1, 1);

            return panel;
        }

        // Text size setting and line width display switch.
        private TableLayoutPanel CreateBottomPanel()
        {
            TableLayoutPanel panel = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                ColumnCount = 3,
                RowCount = 1,
                Height = 36,
                Padding = new Padding(2, 4, 5, 4)
            };

            panel.ColumnStyles.Add(
                new ColumnStyle(SizeType.Absolute, 70));

            panel.ColumnStyles.Add(
                new ColumnStyle(SizeType.Absolute, 80));

            panel.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100));

            panel.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100));

            text_size_box = new NumericUpDown
            {
                Dock = DockStyle.Fill,
                DecimalPlaces = 1,
                Increment = 0.5m,
                Minimum = 0m,
                Maximum = 1000m,
                Value = (decimal)FlowPathSettings.FlowPathTextHeight
            };

            text_size_box.ValueChanged += (s, e) =>
                FlowPathSettings.FlowPathTextHeight =
                    (double)text_size_box.Value;

            line_width_box = new CheckBox
            {
                Text = "Show line width",
                Padding = new Padding(10, 0, 0, 0),
                Dock = DockStyle.Fill,
                AutoSize = false
            };

            SyncLineWidth();

            line_width_box.CheckedChanged += (s, e) =>
            {
                if (!syncing)
                    SetLineWidthDisplay(line_width_box.Checked);
            };

            panel.Controls.Add(CreateStepLabel("FP text"), 0, 0);
            panel.Controls.Add(text_size_box, 1, 0);
            panel.Controls.Add(line_width_box, 2, 0);

            command_tooltips.SetToolTip(
                text_size_box,
                "Height of the Flow Path text (P, V, VI, SO, SC, ST). 0 = automatic");

            command_tooltips.SetToolTip(
                line_width_box,
                "Show or hide line widths in AutoCAD (LWDISPLAY)");

            return panel;
        }

        // Matches the check box to the LWDISPLAY system variable.
        public void SyncLineWidth()
        {
            syncing = true;

            try
            {
                line_width_box.Checked =
                    Convert.ToInt32(
                        Autodesk.AutoCAD.ApplicationServices.Application
                            .GetSystemVariable("LWDISPLAY")) != 0;
            }
            finally
            {
                syncing = false;
            }
        }

        private static void SetLineWidthDisplay(bool show)
        {
            Document doc =
                Autodesk.AutoCAD.ApplicationServices.Application
                    .DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            doc.SendStringToExecute(
                "\x03\x03LWDISPLAY " + (show ? "1" : "0") + " ",
                true, false, false);
        }

        // Shows the current Sequence and Step settings.
        public void RefreshHeader()
        {
            refreshing = true;

            try
            {
                sequence_box.Text = FlowPathSettings.Sequence;
                step_box.Text = FlowPathSettings.Step;
            }
            finally
            {
                refreshing = false;
            }
        }

        private static Label CreateStepLabel(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private void AddEntry(string code, string description)
        {
            Panel row = new Panel
            {
                Width = ROW_MIN_WIDTH,
                Height = ROW_HEIGHT,
                Margin = new Padding(0, 0, 0, 3)
            };

            RadioButton radio = new RadioButton
            {
                Location = new Point(2, 15),
                Size = new Size(22, 24),
                AutoSize = false,
                CheckAlign = ContentAlignment.MiddleCenter,
                AccessibleName = code + ": " + description
            };

            Panel icon = new Panel
            {
                Location = new Point(27, 10),
                Size = new Size(36, 34),
                Cursor = Cursors.Hand
            };

            icon.Paint += (s, e) =>
                DrawIcon(e.Graphics, icon.ClientRectangle, code);

            icon.Click += (s, e) =>
                radio.Checked = true;

            Label name = new Label
            {
                Text = code,
                Location = new Point(69, 0),
                Size = new Size(39, ROW_HEIGHT),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font(
                    Font.FontFamily, 12, FontStyle.Bold),
                Cursor = Cursors.Hand
            };

            Label detail = new Label
            {
                Text = description,
                Location = new Point(DETAIL_LEFT, 0),
                Size = new Size(150, ROW_HEIGHT),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Cursor = Cursors.Hand
            };

            name.Click += (s, e) =>
                radio.Checked = true;

            detail.Click += (s, e) =>
                radio.Checked = true;

            radio.CheckedChanged += (s, e) =>
            {
                if (!radio.Checked)
                    return;

                foreach (RadioButton other in radios)
                {
                    if (other != radio)
                        other.Checked = false;
                }

                FlowPathSettings.State = code;
            };

            row.Controls.Add(radio);
            row.Controls.Add(icon);
            row.Controls.Add(name);
            row.Controls.Add(detail);

            list.Controls.Add(row);
            radios.Add(radio);
            details.Add(detail);

            radio.Checked = FlowPathSettings.State == code;
        }

        private void ResizeRows()
        {
            int width = Math.Max(
                ROW_MIN_WIDTH,
                list.ClientSize.Width - ROW_WIDTH_MARGIN);

            for (int i = 0; i < details.Count; i++)
            {
                list.Controls[i].Width = width;

                details[i].Width = Math.Max(
                    DETAIL_MIN_WIDTH,
                    width - DETAIL_LEFT - DETAIL_RIGHT_MARGIN);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                command_tooltips.Dispose();

            base.Dispose(disposing);
        }

        private static void DrawIcon(
            Graphics g,
            Rectangle bounds,
            string code)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle box = new Rectangle(
                2, 3,
                bounds.Width - 5,
                bounds.Height - 7);

            Color green = FlowPathColours.GetColor(
                FlowPathColours.GREEN_LAYER);

            Color orange = FlowPathColours.GetColor(
                FlowPathColours.ORANGE_LAYER);

            FlowPathState info = FlowPathStates.Find(code);

            bool striped = info.Striped;

            Color fill = FlowPathColours.GetColor(info.FillLayer);
            Color outline = FlowPathColours.GetColor(info.OutlineLayer);

            if (info.Split)
            {
                Rectangle left = new Rectangle(
                    box.Left,
                    box.Top,
                    box.Width / 2,
                    box.Height);

                Rectangle right = new Rectangle(
                    left.Right,
                    box.Top,
                    box.Right - left.Right,
                    box.Height);

                using (Brush brush =
                    new SolidBrush(Color.FromArgb(65, green)))
                {
                    g.FillRectangle(brush, left);
                }

                using (Brush brush =
                    new SolidBrush(Color.FromArgb(65, orange)))
                {
                    g.FillRectangle(brush, right);
                }

                using (Pen green_pen = new Pen(green, 1.5f))
                using (Pen orange_pen = new Pen(orange, 1.5f))
                {
                    // No internal dividing line.
                    g.DrawLine(green_pen,
                        box.Left, box.Top,
                        left.Right, box.Top);

                    g.DrawLine(green_pen,
                        box.Left, box.Bottom,
                        left.Right, box.Bottom);

                    g.DrawLine(green_pen,
                        box.Left, box.Top,
                        box.Left, box.Bottom);

                    g.DrawLine(orange_pen,
                        left.Right, box.Top,
                        box.Right, box.Top);

                    g.DrawLine(orange_pen,
                        left.Right, box.Bottom,
                        box.Right, box.Bottom);

                    g.DrawLine(orange_pen,
                        box.Right, box.Top,
                        box.Right, box.Bottom);
                }
            }
            else
            {
                using (Brush brush =
                    new SolidBrush(Color.FromArgb(65, fill)))
                {
                    g.FillRectangle(brush, box);
                }

                if (striped)
                {
                    using (Pen stripe_pen =
                        new Pen(fill, 1.0f))
                    {
                        GraphicsState state = g.Save();

                        g.SetClip(box);

                        // Bottom-left to top-right in CAD coordinates.
                        // Screen Y is inverted, so the strokes slope upwards.
                        int spacing = 7;

                        for (int offset = -box.Height;
                             offset < box.Width + box.Height;
                             offset += spacing)
                        {
                            g.DrawLine(stripe_pen,
                                box.Left + offset,
                                box.Bottom,
                                box.Left + offset + box.Height,
                                box.Top);
                        }

                        g.Restore(state);
                    }
                }

                using (Pen border_pen =
                    new Pen(outline, 1.5f))
                {
                    g.DrawRectangle(border_pen, box);
                }
            }
        }

        private static void RunAutoCadCommand(string command)
        {
            Document doc =
                Autodesk.AutoCAD.ApplicationServices.Application
                    .DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            doc.SendStringToExecute(
                "\x03\x03_" + command + " ",
                true, false, false);
        }
    }
}
