using System.Threading;

namespace ATL.Registries
{
    /// <summary>
    /// Central registry of all formats
    /// NB : Loaded dynamically from audio_codecs.csv
    /// </summary>
    internal sealed class CodecsRegistry : FormatRegistry
    {
        private const string RESOURCE = "audio_codecs.csv";

        // The instance of this singleton
        private static CodecsRegistry instance = null;

        private static readonly Lock _lockable = new Lock();


        // ------------------------------------------------------------------------------------------

        /// <summary>
        /// Gets the instance of this factory (Singleton pattern) 
        /// </summary>
        /// <returns>Instance of the MetaReaderFactory of the application</returns>
        internal static CodecsRegistry GetInstance()
        {
            lock (_lockable)
            {
                if (null == instance) instance = new CodecsRegistry(RESOURCE);
            }
            return instance;
        }

        private CodecsRegistry(string resource) : base(resource)
        {
            // Nothing so far
        }
    }
}
