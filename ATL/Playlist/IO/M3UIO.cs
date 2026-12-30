#nullable enable
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

namespace ATL.Playlist.IO
{
    /// <summary>
    /// M3U/M3U8 playlist manager
    /// </summary>
    public class M3UIO : PlaylistIO
    {
        private const string TITLE_SEPARATOR = " - ";

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="filePath">Path of playlist file to load</param>
        /// <param name="fallbackEncoding">Encoding to use when auto-detection fails</param>
        public M3UIO(string filePath, Encoding fallbackEncoding) : base(filePath, fallbackEncoding)
        {
        }

        private static Encoding getEncoding(FileStream fs, string path, Encoding fallbackEncoding)
        {
            if (System.IO.Path.GetExtension(path).Equals(".m3u8", System.StringComparison.OrdinalIgnoreCase))
            {
                return System.Text.Encoding.UTF8;
            }
            else
            {
                long position = fs.Position;
                Encoding result = StreamUtils.GetEncodingFromFileBOM(fs, fallbackEncoding);
                fs.Position = position;
                return result;
            }
        }

        /// <summary>
        /// Find the comma located between the duration and the label of an #EXTINF line,
        /// ignoring those inside quoted attributes (e.g. #EXTINF:-1 tvg-name="a, b",Title)
        /// </summary>
        private static int findLabelSeparator(string line, int startIndex)
        {
            bool inQuotes = false;
            for (int i = startIndex; i < line.Length; i++)
            {
                if ('"' == line[i]) inQuotes = !inQuotes;
                else if (',' == line[i] && !inQuotes) return i;
            }
            // Unbalanced quotes
            return line.IndexOf(',', startIndex);
        }

        /// <inheritdoc/>
        protected override void load(FileStream fs, IList<FileLocation> locations, IList<Track> tracks)
        {
            Encoding encoding = getEncoding(fs, Path, fallbackEncoding);

            using TextReader source = new StreamReader(fs, encoding);
            string title = "";
            string artist = "";
            string? s;
            while ((s = source.ReadLine()) != null)
            {
                if (0 == s.Length) continue;
                // If the read line isn't a metadata, it's a file path
                if (s[0] == '#')
                {
                    if (s.StartsWith("#extinf", StringComparison.InvariantCultureIgnoreCase))
                    {
                        title = "";
                        artist = "";

                        // #EXTINF:duration,artist - Title
                        var colonIndex = s.IndexOf(':');
                        if (-1 == colonIndex) continue;

                        var commaIndex = findLabelSeparator(s, colonIndex + 1);
                        if (-1 == commaIndex) continue;

                        // Artist and title may contain colons and commas themselves
                        var artistTitle = s[(commaIndex + 1)..];
                        if (0 == artistTitle.Length) continue;

                        // Take the first index, in case the title itself contains a " - "
                        var index = artistTitle.IndexOf(TITLE_SEPARATOR, StringComparison.Ordinal);
                        if (index != -1)
                        {
                            artist = artistTitle[..index].Trim();
                            title = artistTitle[(index + TITLE_SEPARATOR.Length)..].Trim();
                        }
                        else title = artistTitle.Trim();
                    }
                }
                else
                {
                    FileLocation location = decodeLocation(s);
                    var track = new Track(location.Path);
                    if (artist.Length > 0) track.SetJoinedArtists(artist);
                    if (title.Length > 0 && title != System.IO.Path.GetFileNameWithoutExtension(location.Path)) track.Title = title;
                    tracks.Add(track);
                    locations.Add(location);
                }
            }
        }

        /// <inheritdoc/>
        protected override void save(FileStream fs, IList<Track> tracks, ReadWriteOptions? parameters = null)
        {
            Encoding encoding = getEncoding(fs, Path, fallbackEncoding);

            using TextWriter w = new StreamWriter(fs, encoding);
            if (parameters != null && parameters.M3U_useExtendedFormat) w.WriteLine("#EXTM3U");

            foreach (Track t in tracks)
            {
                if (parameters != null && parameters.M3U_useExtendedFormat)
                {
                    w.Write("#EXTINF:");
                    if (t.Duration > 0) w.Write(t.Duration); else w.Write(-1);
                    w.Write(",");
                    string label = "";
                    if (!string.IsNullOrEmpty(t.JoinedArtists)) label = t.JoinedArtists + TITLE_SEPARATOR;
                    if (!string.IsNullOrEmpty(t.Title)) label += t.Title;
                    if (0 == label.Length) label = System.IO.Path.GetFileNameWithoutExtension(t.Path);
                    w.WriteLine(label);
                    w.WriteLine(encodeLocation(t.Path, parameters.PlaylistWriteAbsolutePath)); // Can be rooted or not
                }
                else
                {
                    w.WriteLine(encodeLocation(t.Path, parameters?.PlaylistWriteAbsolutePath ?? false)); // Can be rooted or not
                }
            }
        }
    }
}
