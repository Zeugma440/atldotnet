#nullable enable
using Commons;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ATL.Playlist.IO
{
    /// <summary>
    /// Foobar2000 EXPERIMENTAL playlist reader
    /// Since the format is not open and can be subject to change by
    /// fb2k developers at any time, this reader is experimental : it is not guaranteed 
    /// to work with all versions of FPL files
    /// </summary>
    public class FPLIO : PlaylistIO
    {
        private static readonly byte[] FILE_IDENTIFIER = Utils.Latin1Encoding.GetBytes("file://");
        private static readonly byte[] HTTP_IDENTIFIER = Utils.Latin1Encoding.GetBytes("http://");
        private static readonly byte[] HTTPS_IDENTIFIER = Utils.Latin1Encoding.GetBytes("https://");

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="filePath">Path of playlist file to load</param>
        /// <param name="fallbackEncoding">Encoding to use when auto-detection fails</param>
        public FPLIO(string filePath, Encoding fallbackEncoding) : base(filePath, fallbackEncoding)
        {
        }

        /// <inheritdoc/>
        protected override void load(FileStream fs, IList<FileLocation> locations, IList<Track> tracks)
        {
            while (StreamUtils.FindSequence(fs, FILE_IDENTIFIER))
            {
                string filePath = StreamUtils.ReadNullTerminatedString(fs, UTF8_NO_BOM);
                var location = decodeLocation(filePath);
                locations.Add(location);
                tracks.Add(new Track(location.Path));
            }

            fs.Seek(0, SeekOrigin.Begin);
            while (StreamUtils.FindSequence(fs, HTTP_IDENTIFIER))
            {
                fs.Seek(-HTTP_IDENTIFIER.Length, SeekOrigin.Current);
                string filePath = StreamUtils.ReadNullTerminatedString(fs, UTF8_NO_BOM);
                var location = decodeLocation(filePath);
                locations.Add(location);
                tracks.Add(new Track(location.Path));
            }

            fs.Seek(0, SeekOrigin.Begin);
            while (StreamUtils.FindSequence(fs, HTTPS_IDENTIFIER))
            {
                fs.Seek(-HTTPS_IDENTIFIER.Length, SeekOrigin.Current);
                string filePath = StreamUtils.ReadNullTerminatedString(fs, UTF8_NO_BOM);
                var location = decodeLocation(filePath);
                locations.Add(location);
                tracks.Add(new Track(location.Path));
            }
        }

        /// <inheritdoc/>
        protected override void save(FileStream fs, IList<Track> tracks, ReadWriteOptions? parameters = null)
        {
            throw new NotImplementedException("FPL writing not implemented");
        }
    }
}
