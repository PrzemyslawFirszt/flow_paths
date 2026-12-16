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
        private static readonly string[,] entries = {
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
                Text = "Print pdf",
                Dock = DockStyle.Fill
            };
            ToolTip command_tooltips = new ToolTip();

            command_tooltips.AutoPopDelay = 10000;
            command_tooltips.InitialDelay = 500;
            command_tooltips.ReshowDelay = 100;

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
            btn_fp.Click += (s, e) => RunAutoCadCommand("FP");
            btn_fpc.Click += (s, e) => RunAutoCadCommand("FPC");
            btn_fpi.Click += (s, e) => RunAutoCadCommand("FPI");
            btn_pfp.Click += (s, e) => RunAutoCadCommand("PFP");

            command_bar.Controls.Add(btn_fp, 0, 0);
            command_bar.Controls.Add(btn_fpc, 0, 1);
            command_bar.Controls.Add(btn_fpi, 1, 1);
            command_bar.Controls.Add(btn_pfp, 1, 0);

            Controls.Add(command_bar);
            for (int i = 0; i < entries.GetLength(0); i++) AddEntry(entries[i, 0], entries[i, 1]);
            list.SizeChanged += (s, e) => ResizeRows();
            ResizeRows();
        }
        private void AddEntry(string code, string description)
        {
            Panel row = new Panel { Width = 265, Height = 54, Margin = new Padding(0, 0, 0, 3) };
            RadioButton radio = new RadioButton
            {
                Location = new Point(2, 16),
                Size = new Size(22, 24),
                AccessibleName = code + ": " + description
            };
            Panel icon = new Panel { Location = new Point(27, 10), Size = new Size(36, 34), Cursor = Cursors.Hand };
            icon.Paint += (s, e) => DrawIcon(e.Graphics, icon.ClientRectangle, code);
            icon.Click += (s, e) => radio.Checked = true;
            Label name = new Label
            {
                Text = code,
                Location = new Point(69, 6),
                Size = new Size(39, 35),
                Font = new Font(Font.FontFamily, 12, FontStyle.Bold),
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
            name.Click += (s, e) => radio.Checked = true;
            detail.Click += (s, e) => radio.Checked = true;
            radio.CheckedChanged += (s, e) =>
            {
                if (!radio.Checked) return;
                foreach (Control item in list.Controls)
                {
                    RadioButton other = (RadioButton)item.Controls[0];
                    if (other != radio) other.Checked = false;
                }
                FlowPathSettings.State = code;
            };
            row.Controls.Add(radio);
            row.Controls.Add(icon);
            row.Controls.Add(name);
            row.Controls.Add(detail);
            list.Controls.Add(row);
            string current = FlowPathSettings.State;
            radio.Checked = current == code || (current == "OPENED" && code == "O") ||
                (current == "CLOSED" && code == "C") || (current == "MONITOR" && code == "M");
        }
        private void ResizeRows()
        {
            int width = Math.Max(265, list.ClientSize.Width - 30);
            foreach (Control row in list.Controls)
            {
                row.Width = width;
                row.Controls[3].Width = Math.Max(120, width - 116);
            }
        }
        private static void DrawIcon(Graphics g, Rectangle bounds, string code)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle box = new Rectangle(2, 3, bounds.Width - 5, bounds.Height - 7);
            Color green = Color.FromArgb(0, 255, 0);
            Color orange = Color.FromArgb(255, 136, 97);
            Color cyan = Color.FromArgb(0, 225, 255);
            Color pink = Color.FromArgb(249, 124, 253);
            Color fill = code == "C" || code == "SC" ? orange :
                code == "M" || code == "MI" ? cyan :
                code == "V" || code == "VI" ? pink : green;
            bool split = code == "P" || code == "ST";
            bool hatched = code == "I" || code == "V" || code == "VI" || code == "MI";
            using (Brush b = new SolidBrush(Color.FromArgb(65, fill))) g.FillRectangle(b, box);
            if (split)
            {
                Rectangle right = new Rectangle(box.X + box.Width / 2, box.Y, box.Width - box.Width / 2, box.Height);
                using (Brush b = new SolidBrush(Color.FromArgb(100, orange))) g.FillRectangle(b, right);
            }
            if (hatched)
            {
                using (Brush b = new HatchBrush(HatchStyle.ForwardDiagonal, Color.FromArgb(150, fill), Color.Transparent))
                    g.FillRectangle(b, box);
            }
            using (Pen p = new Pen(fill, 1.4f)) g.DrawRectangle(p, box);
        }
        private static void RunAutoCadCommand(string command)
        {
            Document doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;

            if (doc == null)
                return;

            doc.SendStringToExecute(
                "\x03\x03_" + command + " ",
                true,
                false,
                false);
        }
    }
}
