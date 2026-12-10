using System;
using System.Drawing;
using System.Windows.Forms;

namespace FlowPath
{
    public class FlowPathControl : UserControl
    {
        private GroupBox grpColour;

        private RadioButton rbGreen;
        private RadioButton rbDarkGreen;
        private RadioButton rbOrange;
        private RadioButton rbCyan;
        private RadioButton rbBlue;
        private RadioButton rbMagenta;
        private RadioButton rbPurple;

        private GroupBox grpMode;
        private RadioButton rbFullHatch;
        private RadioButton rbHalfHatch;
        private RadioButton rbTextOnly;

        public FlowPathControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            grpColour = new GroupBox();
            grpMode = new GroupBox();

            rbGreen = new RadioButton();
            rbDarkGreen = new RadioButton();
            rbOrange = new RadioButton();
            rbCyan = new RadioButton();
            rbBlue = new RadioButton();
            rbMagenta = new RadioButton();
            rbPurple = new RadioButton();

            rbFullHatch = new RadioButton();
            rbHalfHatch = new RadioButton();
            rbTextOnly = new RadioButton();

            SuspendLayout();

            //
            // Colour group
            //
            grpColour.Text = "Colour";
            grpColour.Location = new Point(10, 10);
            grpColour.Size = new Size(220, 200);

            rbGreen.Text = "Green";
            rbGreen.Location = new Point(10, 20);
            rbGreen.Checked = true;

            rbDarkGreen.Text = "Dark Green";
            rbDarkGreen.Location = new Point(10, 45);

            rbOrange.Text = "Orange";
            rbOrange.Location = new Point(10, 70);

            rbCyan.Text = "Cyan";
            rbCyan.Location = new Point(10, 95);

            rbBlue.Text = "Blue";
            rbBlue.Location = new Point(10, 120);

            rbMagenta.Text = "Magenta";
            rbMagenta.Location = new Point(10, 145);

            rbPurple.Text = "Purple";
            rbPurple.Location = new Point(10, 170);

            grpColour.Controls.Add(rbGreen);
            grpColour.Controls.Add(rbDarkGreen);
            grpColour.Controls.Add(rbOrange);
            grpColour.Controls.Add(rbCyan);
            grpColour.Controls.Add(rbBlue);
            grpColour.Controls.Add(rbMagenta);
            grpColour.Controls.Add(rbPurple);

            //
            // Mode group
            //
            grpMode.Text = "Mode";
            grpMode.Location = new Point(10, 220);
            grpMode.Size = new Size(220, 100);

            rbFullHatch.Text = "Full Hatch";
            rbFullHatch.Location = new Point(10, 20);
            rbFullHatch.Checked = true;

            rbHalfHatch.Text = "Half Hatch";
            rbHalfHatch.Location = new Point(10, 45);

            rbTextOnly.Text = "Text Only";
            rbTextOnly.Location = new Point(10, 70);

            grpMode.Controls.Add(rbFullHatch);
            grpMode.Controls.Add(rbHalfHatch);
            grpMode.Controls.Add(rbTextOnly);

            //
            // Events
            //
            rbGreen.CheckedChanged += ColourChanged;
            rbDarkGreen.CheckedChanged += ColourChanged;
            rbOrange.CheckedChanged += ColourChanged;
            rbCyan.CheckedChanged += ColourChanged;
            rbBlue.CheckedChanged += ColourChanged;
            rbMagenta.CheckedChanged += ColourChanged;
            rbPurple.CheckedChanged += ColourChanged;

            rbFullHatch.CheckedChanged += ModeChanged;
            rbHalfHatch.CheckedChanged += ModeChanged;
            rbTextOnly.CheckedChanged += ModeChanged;

            //
            // Control
            //
            Controls.Add(grpColour);
            Controls.Add(grpMode);

            Dock = DockStyle.Fill;
            Size = new Size(250, 340);

            ResumeLayout(false);
        }

        private void ColourChanged(object sender, EventArgs e)
        {
            if (rbGreen.Checked)
                FlowPathSettings.Colour = FlowPathColours.GREEN_LAYER;
            else if (rbDarkGreen.Checked)
                FlowPathSettings.Colour = FlowPathColours.DARK_GREEN_LAYER;
            else if (rbOrange.Checked)
                FlowPathSettings.Colour = FlowPathColours.ORANGE_LAYER;
            else if (rbCyan.Checked)
                FlowPathSettings.Colour = FlowPathColours.CYAN_LAYER;
            else if (rbBlue.Checked)
                FlowPathSettings.Colour = FlowPathColours.BLUE_LAYER;
            else if (rbMagenta.Checked)
                FlowPathSettings.Colour = FlowPathColours.MAGENTA_LAYER;
            else if (rbPurple.Checked)
                FlowPathSettings.Colour = FlowPathColours.VIOLET_LAYER;
        }

        private void ModeChanged(object sender, EventArgs e)
        {
            if (rbFullHatch.Checked)
                FlowPathSettings.Mode = "FULL_HATCH";
            else if (rbHalfHatch.Checked)
                FlowPathSettings.Mode = "HALF_HATCH";
            else if (rbTextOnly.Checked)
                FlowPathSettings.Mode = "TEXT_ONLY";
        }
    }
}