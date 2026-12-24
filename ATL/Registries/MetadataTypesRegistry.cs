using System.Threading;

namespace ATL.Registries
{
    /// <summary>
    /// Central registry of all formats
    /// NB : Loaded dynamically from metadata_types.csv
    /// </summary>
    internal sealed class MetadataTypesRegistry : FormatRegistry
    {
        private const string RESOURCE = "metadata_types.csv";

        // The instance of this singleton
        private static MetadataTypesRegistry instance = null;

        private static readonly Lock _lockable = new Lock();


        // ------------------------------------------------------------------------------------------

        /// <summary>
        /// Gets the instance of this factory (Singleton pattern) 
        /// </summary>
        /// <returns>Instance of the MetaReaderFactory of the application</returns>
        internal static MetadataTypesRegistry GetInstance()
        {
            lock (_lockable)
            {
                if (null == instance) instance = new MetadataTypesRegistry(RESOURCE);
            }
            return instance;
        }

        private MetadataTypesRegistry(string resource) : base(resource)
        {
            // Nothing so far
        }
    }
}
