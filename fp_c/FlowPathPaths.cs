using System;
using System.IO;

namespace FlowPath
{
    // Path helpers without AutoCAD types.
    public static class FlowPathPaths
    {
        // Path of a file relative to a folder ("sub\a.dwg", "..\b.dwg").
        // On another drive or share the full path is returned. Path.Combine
        // (folder, result) always gives the file back.
        public static string MakeRelative(string folder, string full_path)
        {
            char separator = Path.DirectorySeparatorChar;

            string base_dir =
                Path.GetFullPath(folder).TrimEnd('\\', '/') + separator;

            string target = Path.GetFullPath(full_path);

            if (target.StartsWith(
                base_dir, StringComparison.OrdinalIgnoreCase))
                return target.Substring(base_dir.Length);

            string root = Path.GetPathRoot(base_dir);

            if (!string.Equals(
                root, Path.GetPathRoot(target),
                StringComparison.OrdinalIgnoreCase))
                return target;

            string[] from = base_dir.Substring(root.Length)
                .Split(new[] { separator }, StringSplitOptions.RemoveEmptyEntries);

            string[] to = target.Substring(root.Length)
                .Split(new[] { separator }, StringSplitOptions.RemoveEmptyEntries);

            int common = 0;

            while (common < from.Length &&
                   common < to.Length - 1 &&
                   string.Equals(
                       from[common], to[common],
                       StringComparison.OrdinalIgnoreCase))
                common++;

            string result = "";

            for (int i = common; i < from.Length; i++)
                result += ".." + separator;

            return result + string.Join(
                separator.ToString(),
                to, common, to.Length - common);
        }
    }
}
