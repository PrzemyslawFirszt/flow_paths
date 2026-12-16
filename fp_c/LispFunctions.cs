using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;

namespace FlowPath
{
    public class LispFunctions
    {
        [LispFunction("FP_GET_COLOUR")]
        public ResultBuffer GetColour(ResultBuffer args)
        {
            return new ResultBuffer(
                new TypedValue(
                    (int)LispDataType.Text,
                    FlowPathSettings.Colour));
        }

        [LispFunction("FP_GET_MODE")]
        public ResultBuffer GetMode(ResultBuffer args)
        {
            return new ResultBuffer(
                new TypedValue(
                    (int)LispDataType.Text,
                    FlowPathSettings.Mode));
        }
    }
}