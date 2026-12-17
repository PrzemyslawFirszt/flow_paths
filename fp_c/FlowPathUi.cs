using System;
using System.Windows.Forms;

namespace FlowPath
{
    // Palette building blocks shared by the tabs, so the buttons look
    // and size the same everywhere.
    internal static class FlowPathUi
    {
        public const int BUTTON_ROW_HEIGHT = 30;

        // A grid of equal-sized cells that fills the palette width.
        public static TableLayoutPanel CreateGrid(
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

        // A button that fills its cell (or cells, with column_span).
        public static Button AddButton(
            TableLayoutPanel grid,
            ToolTip tooltips,
            int column,
            int row,
            string text,
            Action action,
            string tip,
            int column_span = 1)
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

            if (column_span > 1)
                grid.SetColumnSpan(button, column_span);

            return button;
        }
    }
}
