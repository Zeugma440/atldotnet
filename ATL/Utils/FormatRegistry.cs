using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace ATL.AudioData
{
    /// <summary>
    /// Central registry of all formats
    /// NB : Loaded dynamically from audio_codecs.csv
    /// </summary>
    internal sealed class FormatRegistry
    {
        private const string RESOURCE = "formats.csv";

        // The instance of this singleton
        private static FormatRegistry instance = null;
        private readonly Dictionary<int, Format> formats = new Dictionary<int, Format>();

        private static readonly Lock _lockable = new Lock();


        private static Format readResource(short mainId, byte subId)
        {
            // Determine path
            var assembly = Assembly.GetExecutingAssembly();
            // Format: "{Namespace}.{Folder}.{filename}.{Extension}"
            string resourcePath = assembly.GetManifestResourceNames().Single(str => str.EndsWith(RESOURCE));

            using (Stream stream = assembly.GetManifestResourceStream(resourcePath))
            using (StreamReader reader = new StreamReader(stream))
            {
                string line = reader.ReadLine();
                do
                {
                    string[] parts = line.Split(',');
                    if (parts[0] == mainId.ToString() && parts[1] == subId.ToString())
                    {
                        return new Format(mainId, parts[2], parts[3], subId, false);
                    }
                    line = reader.ReadLine();
                } while (line != null);
                return Format.UNKNOWN_FORMAT;
            }
        }


        // ------------------------------------------------------------------------------------------

        /// <summary>
        /// Gets the instance of this factory (Singleton pattern) 
        /// </summary>
        /// <returns>Instance of the MetaReaderFactory of the application</returns>
        internal static FormatRegistry GetInstance()
        {
            lock (_lockable)
            {
                if (null == instance) instance = new FormatRegistry();
            }
            return instance;
        }

        private FormatRegistry()
        {
            // Nothing so far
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
