using System;
using System.Runtime.InteropServices;

namespace FlowPath
{
    [ComVisible(true)]
    [Guid("30781B6C-7983-4C83-A611-369B228DCE2C")]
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
