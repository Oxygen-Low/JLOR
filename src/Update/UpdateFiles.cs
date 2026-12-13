using System.IO;

namespace JLOR.Update
{
    public static class UpdateFiles
    {
        /// <summary>Rejects HTML error pages and truncated downloads before we touch a working install.</summary>
        public static bool LooksLikeManagedAssembly(string? path)
        {
            if (path == null || string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return false;

            try
            {
                var info = new FileInfo(path);
                if (info.Length < 1024)
                    return false;

                using (var stream = File.OpenRead(path))
                {
                    int first = stream.ReadByte();
                    int second = stream.ReadByte();
                    return first == 'M' && second == 'Z';
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
