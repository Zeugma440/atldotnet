using ATL.AudioData;
using System;
using System.Text;

#pragma warning disable S1104
namespace ATL
{
    /// <summary>
    /// Parameters governing read/write behaviour
    /// </summary>
    public sealed class ReadWriteOptions
    {
        /*
         * ========= DEFAULTS
         */

        /// <summary>
        /// Default display value separator
        /// </summary>
        public static readonly char DefaultDisplayValueSeparator = ';';

        /// <summary>
        /// Default padding size (bytes)
        /// </summary>
        public static readonly short DefaultPaddingSize = 2048;


        /*
         * ========= GLOBAL (CROSS-FORMATS) OPTIONS
         */

        /// <summary>
        /// Add padding to files that don't have it
        /// Default : false
        /// </summary>
        public bool AddNewPadding = false;

        /// <summary>
        /// Size of the initial padding to add; size of max padding to use
        /// Default : 2048
        /// </summary>
        public int PaddingSize = DefaultPaddingSize;

        /// <summary>
        /// Value separator character used to write multiple values to fields that can't store them separately,
        /// and to display repeated fields that Track exposes as a single text (e.g. Comment)
        /// Default : ';'
        /// </summary>
        public char DisplayValueSeparator = DefaultDisplayValueSeparator;

        /// <summary>
        /// If true, default Track behaviour reads all metadata frames, including those not described by IMetaDataIO
        /// Default : true
        /// </summary>
        public bool ReadAllMetaFrames = true;

        /// <summary>
        /// Determine if embedded pictures are immediately loaded when loading a Track (false),
        /// or if they are loaded on demand when calling EmbeddedPictures (true) which triggers a 2nd file read
        /// Default : true
        /// </summary>
        public bool LoadPicturesOnDemand = true;

        /// <summary>
        /// Text encoding to use to handle text data where official specs don't set any standard
        /// Default : UTF-8
        /// </summary>
        public Encoding DefaultTextEncoding = Encoding.UTF8; // Could also be set to Encoding.Default for system default

        /// <summary>
        /// Tag editing preferences : what tagging systems to use when audio file has no metadata ?
        /// NB1 : If more than one item, _all_ of them will be written
        /// NB2 : If Native tagging is not indicated here, it will _not_ be used
        /// NB3 : "Recommended" will choose the most compatible metadata formats according to the target audio format
        /// 
        /// Default : Recommended
        /// </summary>
        public MetaDataIOFactory.TagType[] DefaultTagsWhenNoMetadata = { MetaDataIOFactory.TagType.RECOMMENDED };

        /// <summary>
        /// If true, file name (without the extension) will go to the Title field if metadata contains no title
        /// Default : true
        /// </summary>
        public bool UseFileNameWhenNoTitle = true;

        /// <summary>
        /// If true, automatically detects dates in AdditionalFields and write them according to the expected format
        /// Dates should be set using MetaDataHolder.DATETIME_PREFIX + DateTime.ToFileTime()
        /// Default : true
        /// </summary>
        public bool AutoFormatAdditionalDates = true;


        //
        // Behaviour related to leading zeroes when formatting Disc and Track fields (ID3v2, Vorbis, APE)
        //

        /// <summary>
        /// If true, use leading zeroes; number of digits is aligned on TOTAL fields or 2 digits if no total field
        /// Default : false
        /// </summary>
        public bool UseLeadingZeroes = false;

        /// <summary>
        /// If true, UseLeadingZeroes is always _applied_ regardless of the format of the original file; if false, formatting of the original file prevails
        /// Default : false
        /// </summary>
        public bool OverrideExistingLeadingZeroesFormat = false;



        /*
         * ========= FORMAT-SPECIFIC OPTIONS
         */

        /// <summary>
        /// Use tag formats defined in Settings.DefaultTagsWhenNoMetadata when writing to a file tagged with ID3v1 only
        /// Rationale : the ID3v1 format has very limited capabilities. Adding richer metadata to files tagged with ID3v1 only should be easily feasible
        /// without too many client-side checks
        /// </summary>
        public bool EnrichID3v1 = true;

        /// <summary>
        /// ID3v2 : Always write CTOC frame when metadata contain at least one chapter
        /// Default : false
        /// </summary>
        public bool ID3v2_useExtendedHeaderRestrictions = false;

        /// <summary>
        /// ID3v2 : Always write CTOC frame when metadata contain at least one chapter
        /// Default : true
        /// </summary>
        public bool ID3v2_alwaysWriteCTOCFrame = true;

        /// <summary>
        /// ID3v2 : Write metadata in ID3v2.[ID3v2_tagSubVersion] format
        /// Only 3 and 4 are supported so far - resp. ID3v2.3 and ID3v2.4
        /// Default : 4 (ID3v2.4)
        /// </summary>
        public byte ID3v2_tagSubVersion = 4;

        /// <summary>
        /// ID3v2 : Force the encoding of the APIC frame to ISO-8859-1/Latin-1 for Windows to be able to display the cover picture
        /// Disable it to write picture descriptions using non-western characters (japanese, cyrillic...)
        /// Default : true
        /// </summary>
        public bool ID3v2_forceAPICEncodingToLatin1 = true;

        /// <summary>
        /// ID3v2 : Set to true to force unsynchronization when writing ID3v2.3 or ID3v2.4 tags
        /// Default : false
        /// </summary>
        public bool ID3v2_forceUnsynchronization = false;

        /// <summary>
        /// ID3v2 : Set to false not to write the data length indicator (flag p, as per ID3v2.4 specs) on picture frames
        /// Disabling this might help showing covers on certain softwares (e.g. Spotify)
        /// Default : true
        /// </summary>
        public bool ID3v2_writePictureDataLengthIndicator = true;

        /// <summary>
        /// ID3v2.2, ID3v2.3 : Set to false to keep raw data in fields that have multiple values (e.g. TP1, TCM, TCOM...)
        /// Default : true
        /// </summary>
        public bool ID3v2_separatev2v3Values = true;

        /// <summary>
        /// MP4 : Set to true to always create chapters in Nero format (chpl)
        /// Default : true
        /// </summary>
        public bool MP4_createNeroChapters = true;

        /// <summary>
        /// MP4 : Set to true to limit the max number of Nero chapters (chpl) to 255
        /// to ensure better compatiblity with certain apps
        /// Default : true
        /// </summary>
        public bool MP4_capNeroChapters = true;

        /// <summary>
        /// MP4 : Set to true to disable Nero chapters consistency checks (_not recommended_)
        /// Default : false
        /// </summary>
        public bool MP4_disableNeroChecks = false;

        /// <summary>
        /// MP4 : Set to true to always create chapters in Quicktime format (chap)
        /// Default : true
        /// </summary>
        public bool MP4_createQuicktimeChapters = true;

        /// <summary>
        /// MP4 : Set to true to keep existing chapters (i.e. Nero or Quicktime)
        /// regardless of the other chapter creation options
        /// </summary>
        public bool MP4_keepExistingChapters = true;

        /// <summary>
        /// MP4 : Set to read chapters :
        ///   - 0 : From Quicktime format (chap), except if Nero chapters have more entries
        ///   - 1 : From Quicktime format only
        ///   - 2 : From Nero format (chpl), except if Quicktime chapters have more entries
        ///   - 3 : From Nero format only
        /// 
        /// Warning : Using 1 or 3 while updating files may delete the tag you've not chosen to read
        /// Default : 0
        /// </summary>
        public int MP4_readChaptersFormat = 0;

        /// <summary>
        /// ASF/WMA : Keep non-"WM" fields when removing the tag
        /// Default : false
        /// </summary>
        public bool ASF_keepNonWMFieldsWhenRemovingTag = false;

        /// <summary>
        /// GYM and VGM : Force playback rate (Hz) to calculate track duration
        /// Set 0 to adjust to song properties
        /// Default : 0
        /// </summary>
        public int GYM_VGM_playbackRate = 0;

        /// <summary>
        /// MP3 : Set to true to calculate the exact duration of the track (parsing the file will be longer)
        /// Default : false (fast parsing)
        /// </summary>
        public bool MP3_parseExactDuration = false;

        /// <summary>
        /// M3U : Use extended format to write the playlist
        /// Default : true
        /// </summary>
        public bool M3U_useExtendedFormat = true;

        /// <summary>
        /// Custom namespaces for XMP
        ///   Item1 : prefix (e.g. "xml")
        ///   Item2 : namespace (e.g. "http://www.w3.org/XML/1998/namespace")
        /// </summary>
        public Tuple<string, string>[] XML_CustomNamespaces = Array.Empty<Tuple<string, string>>();


        /*
         * ========= PLAYLIST OPTIONS
         */

        /// <summary>
        /// Determines the way ATL writes file paths in playlists
        /// If true, use absolute file paths
        /// If false, use relative file paths when track files are under the same folder as the playlist file
        /// Default : false
        /// </summary>
        public bool PlaylistWriteAbsolutePath = false;
    }
}
#pragma warning restore S1104
