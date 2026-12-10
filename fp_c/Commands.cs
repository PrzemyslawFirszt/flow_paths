using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using System.Drawing;

namespace FlowPath
{
    public class Commands
    {
        private static PaletteSet _palette;
        private static FlowPathControl _control;
        [CommandMethod("FPSETUP")]
        public void Setup()
        {
            LayerManager.CreateLayers();
        }
        [CommandMethod("FPPALETTE")]
        public void ShowPalette()
        {
            if (_palette == null)
            {
                _palette = new PaletteSet("Flow Path");

                _control = new FlowPathControl();

                _palette.Style =
                    PaletteSetStyles.ShowAutoHideButton |
                    PaletteSetStyles.ShowCloseButton |
                    PaletteSetStyles.ShowPropertiesMenu;

                _palette.MinimumSize = new Size(280, 420);


                _palette.Add("Options", _control);
            }

            _palette.Visible = true;
        }
    }
}
