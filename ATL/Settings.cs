using ATL.AudioData;
using System;
using System.Text;

namespace ATL
{
#pragma warning disable S2223 // Non-constant static fields should not be visible
#pragma warning disable S1104 // Fields should not have public accessibility

    /// <summary>
    /// Global settings for the behaviour of the library
    /// </summary>
    public static class Settings
    {
        /*
         * ========= GENERIC TECHNICAL SETTINGS
         */

        /// <summary>
        /// Buffer size used for I/O operations, in bytes.
        /// Default : 64 kilobytes
        /// 
        /// A higher value will consume more RAM but will allow faster I/O on large files.
        /// </summary>
        public static int FileBufferSize = 64 * 1024;

        /// <summary>
        /// Force high-level I/O operations to be performed without zone buffering,
        /// resulting in higher disk usage, but lower RAM usage
        /// Default : false
        /// </summary>
        public static bool ForceDiskIO = false;

        /// <summary>
        /// Use null instead of default values to represent absent fields in <see cref="ATL.Track"/>
        /// Default : false
        /// </summary>
        public static bool NullAbsentValues = false;

        /// <summary>
        /// Write stacktraces to stdout
        /// NB : Regardless of this setting, stacktraces are aways logged to ATL's logging system
        /// Default : true
        /// </summary>
        public static bool OutputStacktracesToConsole = true;


        /*
         * ========= GENERIC FUNCTIONAL SETTINGS
         */
        /// <summary>
        /// Character that separates multiple values inside TagData fields
        /// Read-only; not needed when using Track, which exposes multiple values as lists
        /// </summary>
        public static readonly char InternalValueSeparator = '˵';       // Some obscure unicode character that hopefully won't be used anywhere in an actual tag        
    }

#pragma warning restore S1104 // Fields should not have public accessibility
#pragma warning restore S2223 // Non-constant static fields should not be visible
}
