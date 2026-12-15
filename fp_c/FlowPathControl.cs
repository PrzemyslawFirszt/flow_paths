using Autodesk.AutoCAD.ApplicationServices;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FlowPath
{
    public class FlowPathControl : UserControl
    {
        private readonly FlowLayoutPanel list;
        private readonly ToolTip command_tooltips;

        private static readonly string[,] entries =
        {
            {"O", "Valve open / component on"},
            {"C", "Valve closed / component off"},
            {"I", "Open / on in intermittent path"},
            {"P", "Open / close based on setpoint"},
            {"V", "Control valve on main flow path"},
            {"VI", "Control valve on intermittent path"},
            {"M", "Instrument under monitoring"},
            {"MI", "Monitoring on intermittent path"},
            {"SO", "Sequential opening in a step"},
            {"SC", "Sequential closing in a step"},
            {"ST", "Sequential timer operation"}
        };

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
                RowCount = 2,
                Height = 76
            };

            command_bar.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 50));

            command_bar.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 50));

            command_bar.RowStyles.Add(
                new RowStyle(SizeType.Percent, 50));

            command_bar.RowStyles.Add(
                new RowStyle(SizeType.Percent, 50));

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

            command_bar.Controls.Add(btn_fp, 0, 0);
            command_bar.Controls.Add(btn_fpc, 1, 0);
            command_bar.Controls.Add(btn_fpi, 0, 1);
            command_bar.Controls.Add(btn_pfp, 1, 1);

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

            Controls.Add(command_bar);

            for (int i = 0; i < entries.GetLength(0); i++)
                AddEntry(entries[i, 0], entries[i, 1]);

            list.SizeChanged += (s, e) => ResizeRows();

            ResizeRows();
        }

        private void AddEntry(string code, string description)
        {
            Panel row = new Panel
            {
                Width = 265,
                Height = 54,
                Margin = new Padding(0, 0, 0, 3)
            };

            RadioButton radio = new RadioButton
            {
                Location = new Point(2, 16),
                Size = new Size(22, 24),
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
                Location = new Point(69, 6),
                Size = new Size(39, 35),
                Font = new Font(
                    Font.FontFamily, 12, FontStyle.Bold),
                Cursor = Cursors.Hand
            };

            Label detail = new Label
            {
                Text = description,
                Location = new Point(110, 6),
                Size = new Size(150, 44),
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

                foreach (Control item in list.Controls)
                {
                    RadioButton other =
                        (RadioButton)item.Controls[0];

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

            string current = FlowPathSettings.State;

            radio.Checked =
                current == code ||
                (current == "OPENED" && code == "O") ||
                (current == "CLOSED" && code == "C") ||
                (current == "MONITOR" && code == "M");
        }

        private void ResizeRows()
        {
            int width = Math.Max(
                265, list.ClientSize.Width - 30);

            foreach (Control row in list.Controls)
            {
                row.Width = width;
                row.Controls[3].Width =
                    Math.Max(120, width - 116);
            }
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

            Color green = Color.FromArgb(0, 255, 0);
            Color dark_green = Color.FromArgb(0, 155, 0);
            Color orange = Color.FromArgb(255, 136, 97);
            Color cyan = Color.FromArgb(0, 225, 255);
            Color magenta = Color.FromArgb(249, 124, 253);

            bool split = code == "P" || code == "ST";

            bool striped =
                code == "I" ||
                code == "V" ||
                code == "VI" ||
                code == "MI";

            Color fill;
            Color outline;

            switch (code)
            {
                case "C":
                case "SC":
                    fill = orange;
                    outline = orange;
                    break;

                case "I":
                    fill = green;
                    outline = orange;
                    break;

                case "V":
                    fill = magenta;
                    outline = magenta;
                    break;

                case "VI":
                    fill = magenta;
                    outline = dark_green;
                    break;

                case "M":
                case "MI":
                    fill = cyan;
                    outline = cyan;
                    break;

                default:
                    fill = green;
                    outline = green;
                    break;
            }

            if (split)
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