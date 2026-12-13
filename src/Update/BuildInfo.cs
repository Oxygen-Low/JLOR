using System;
using System.Linq;
using System.Reflection;

namespace JLOR.Update
{
    public static class BuildInfo
    {
        /// <summary>Build number baked in from version.txt by the csproj (AssemblyMetadata "JlorVersion").</summary>
        public static int Version { get; } = Resolve();

        private static int Resolve()
        {
            try
            {
                var metadata = Assembly.GetExecutingAssembly()
                    .GetCustomAttributes(typeof(AssemblyMetadataAttribute), false)
                    .Cast<AssemblyMetadataAttribute>()
                    .FirstOrDefault(attribute => attribute.Key == "JlorVersion");

                if (metadata != null && int.TryParse(metadata.Value, out int version) && version > 0)
                    return version;
            }
            catch
            {
                // fall through to the assembly version
            }

            var assemblyVersion = Assembly.GetExecutingAssembly().GetName().Version;
            return assemblyVersion?.Minor ?? 0;
        }
    }
}
