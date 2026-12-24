using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace ATL.Registries
{
    /// <summary>
    /// Central registry of formats
    /// </summary>
    internal class FormatRegistry
    {
        // The instance of this singleton
        protected readonly Dictionary<int, Format> formats = new Dictionary<int, Format>();

        private readonly string resourcePath;
        protected readonly HashSet<int> cachedLines = new HashSet<int>();


        private Format readResource(short mainId, byte subId)
        {
            var assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream(resourcePath))
            using (StreamReader reader = new StreamReader(stream))
            {
                string line = reader.ReadLine();
                int lineNum = 0;
                do
                {
                    if (!cachedLines.Contains(lineNum))
                    {
                        string[] parts = line.Split(',');
                        if (parts[0] == mainId.ToString() && parts[1] == subId.ToString())
                        {
                            cachedLines.Add(lineNum);
                            return new Format(mainId, parts[2], parts[3], subId, false);
                        }
                    }
                    line = reader.ReadLine();
                    lineNum++;
                } while (line != null);
                return Format.UNKNOWN_FORMAT;
            }
        }


        // ------------------------------------------------------------------------------------------

        protected FormatRegistry(string resource)
        {
            resourcePath = Assembly.GetExecutingAssembly().GetManifestResourceNames().Single(str => str.EndsWith(resource));
        }

        internal Format GetFormat(short mainId, byte subId = 0)
        {
            int uniqueId = Format.AssembleIds(mainId, subId);
            if (!formats.TryGetValue(uniqueId, out Format f))
            {
                f = readResource(mainId, subId);
                formats[uniqueId] = f;
            }
            return f;
        }
    }
}
