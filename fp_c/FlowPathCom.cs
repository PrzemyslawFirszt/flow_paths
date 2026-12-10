using System;
using System.Runtime.InteropServices;

namespace FlowPath
{
    [ComVisible(true)]
    [Guid("7F735F22-5E8B-4C7E-9B0A-123456789001")]
    [ProgId("FlowPath.Settings")]
    public class FlowPathCom
    {
        public string Colour
        {
            get { return FlowPathSettings.Colour; }
        }

        public string Mode
        {
            get { return FlowPathSettings.Mode; }
        }
    }
}