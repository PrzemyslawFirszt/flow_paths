using Autodesk.AutoCAD.Runtime;
using System.Runtime.InteropServices;

[assembly: ComVisible(false)]
[assembly: ExtensionApplication(typeof(FlowPath.Commands))]
[assembly: CommandClass(typeof(FlowPath.Commands))]

// The LISP functions FP_GET_COLOUR / FP_GET_MODE live in this class. With a
// CommandClass attribute present, AutoCAD only scans the listed classes.
[assembly: CommandClass(typeof(FlowPath.LispFunctions))]
