using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace FlowPath
{
    // Palette tab: version, manual and contact details.
    public class FlowPathAboutControl : UserControl
    {
        // Manual files looked for next to FlowPath.dll, in this order.
        private static readonly string[] MANUAL_FILES =
        {
            "Manual.pdf",
            "Manual.odt"
        };

        // Edit the contact details here.
        private const string CONTACTS =
            "Brian\r\n" +
            "  Email: (to be added)\r\n" +
            "  Phone: (to be added)\r\n" +
            "\r\n" +
            "Jakub\r\n" +
            "  Email: (to be added)\r\n" +
            "  Phone: (to be added)\r\n" +
            "\r\n" +
            "Przemo Firszt\r\n" +
            "  Email: (to be added)\r\n" +
            "  Phone: (to be added)";

        public FlowPathAboutControl()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(8);

            Version version = Assembly.GetExecutingAssembly().GetName().Version;

            Label title = new Label
            {
                Text = "Flow Path",
                Dock = DockStyle.Top,
                Height = 30,
                Font = new Font(Font.FontFamily, 14, FontStyle.Bold)
            };

            Label info = new Label
            {
                Text = "Version " + version.ToString(3) +
                    "\r\nMarks P&ID instruments and flow paths in AutoCAD.",
                Dock = DockStyle.Top,
                Height = 44
            };

            Button manual = new Button
            {
                Text = "Open Manual",
                Dock = DockStyle.Top,
                Height = 32
            };

            manual.Click += (s, e) => OpenManual();

            Label contacts_title = new Label
            {
                Text = "Contacts",
                Dock = DockStyle.Top,
                Height = 28,
                TextAlign = ContentAlignment.BottomLeft,
                Font = new Font(Font.FontFamily, 10, FontStyle.Bold)
            };

            // Read-only text box so the details can be copied.
            TextBox contacts = new TextBox
            {
                Text = CONTACTS,
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = SystemColors.Control
            };

            // Fill first so it is docked last.
            Controls.Add(contacts);
            Controls.Add(contacts_title);
            Controls.Add(manual);
            Controls.Add(info);
            Controls.Add(title);
        }

        private static void OpenManual()
        {
            string folder = Path.GetDirectoryName(
                Assembly.GetExecutingAssembly().Location);

            foreach (string name in MANUAL_FILES)
            {
                string path = Path.Combine(folder, name);

                if (!File.Exists(path))
                    continue;

                try
                {
                    Process.Start(new ProcessStartInfo(path)
                    {
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Flow Path");
                }

                return;
            }

            MessageBox.Show(
                "The manual was not found next to FlowPath.dll (" +
                string.Join(" or ", MANUAL_FILES) + ").",
                "Flow Path");
        }
    }
}
