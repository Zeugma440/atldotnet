using ATL.AudioData;
using Commons;
using System;
using System.Collections.Generic;
using System.IO;
using static ATL.ChannelsArrangements;
using System.Linq;
using static ATL.TagData;
using System.Threading.Tasks;

namespace ATL
{
    /// <summary>
    /// High-level class for audio file manipulation
    ///
    /// Track is the "user-friendly" go-to class you should use for basic operations. Advanced operations should use lower level classes.
    /// Fields are mapped at the lowest level of the library (AudioData.IO). From there on, information "bubbles up" to Track.
    /// </summary>
    public class Track
    {
        /// <summary>
        /// Basic constructor; does nothing else than instanciating the Track object
        /// </summary>
        public Track() { }

        /// <summary>
        /// Loads the file at the given path
        /// Only works with local paths; http, ftp and the like do not work.
        /// </summary>
        /// <param name="path">Path of the local file to be loaded</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <param name="load">True to load the file when running this constructor (default : true)</param>
        public Track(string path, ReadWriteOptions p = null, bool load = true)
        {
            this.Path = path;
            stream = null;
            streamInitialPos = -1;
            if (null == p) parameters = new ReadWriteOptions();
            else parameters = p;
            if (load) Update();
        }

        /// <summary>
        /// Loads the raw data in the given stream according to the given MIME-type
        /// </summary>
        /// <param name="stream">Stream containing the raw data to be loaded</param>
        /// <param name="mimeType">MIME-type (e.g. "audio/mp3") or file extension (e.g. ".mp3") of the content</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        public Track(Stream stream, string mimeType = "", ReadWriteOptions p = null)
        {
            this.stream = stream;
            streamInitialPos = stream.Position;
            this.mimeType = mimeType;
            Path = AudioDataIOFactory.IN_MEMORY;
            if (null == p) parameters = new ReadWriteOptions();
            else parameters = p;
            Update();
        }

        //=== LOCATION

        /// <summary>
        /// Full path of the underlying file
        /// </summary>
        public string Path { get; private set; }

        /// <summary>
        /// Stream used to access in-memory Track contents (alternative to path, which is used to access on-disk Track contents)
        /// </summary>
        private Stream stream;
        /// <summary>
        /// Initial position of stream when passed to constructor
        /// </summary>
        private long streamInitialPos;
        /// <summary>
        /// MIME-type that describes in-memory Track contents (used in conjunction with stream)
        /// </summary>
        private string mimeType;

        /// <summary>
        /// Parameters governing ATL's behaviour
        /// </summary>
        private ReadWriteOptions parameters;


        private AudioFileIO fileIO;


        //=== METADATA

        /// <summary>
		/// Title
		/// </summary>
        public string Title
        {
            get => getText(Field.TITLE);
            set => setText(Field.TITLE, value);
        }
        /// <summary>
		/// Artist
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use Artists to handle them one by one
		/// </summary>
        public string Artist
        {
            get => getText(Field.ARTIST);
            set => setText(Field.ARTIST, value, true);
        }
        /// <summary>
        /// Artists
        /// </summary>
        public IList<string> Artists
        {
            get => getValues(Field.ARTIST);
            set => setValues(Field.ARTIST, value);
        }
        /// <summary>
        /// Composer
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use Composers to handle them one by one
        /// </summary>
        public string Composer
        {
            get => getText(Field.COMPOSER);
            set => setText(Field.COMPOSER, value, true);
        }
        /// <summary>
        /// Composers
        /// </summary>
        public IList<string> Composers
        {
            get => getValues(Field.COMPOSER);
            set => setValues(Field.COMPOSER, value);
        }
        /// <summary>
        /// Comments
        /// </summary>
        public string Comment
        {
            get => getText(Field.COMMENT);
            set => setText(Field.COMMENT, value);
        }
        /// <summary>
		/// Genre
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use Genres to handle them one by one
		/// </summary>
        public string Genre
        {
            get => getText(Field.GENRE);
            set => setText(Field.GENRE, value, true);
        }
        /// <summary>
        /// Genres
        /// </summary>
        public IList<string> Genres
        {
            get => getValues(Field.GENRE);
            set => setValues(Field.GENRE, value);
        }
        /// <summary>
		/// Title of the album
		/// </summary>
        public string Album
        {
            get => getText(Field.ALBUM);
            set => setText(Field.ALBUM, value);
        }
        /// <summary>
        /// Title of the original album
        /// </summary>
        public string OriginalAlbum
        {
            get => getText(Field.ORIGINAL_ALBUM);
            set => setText(Field.ORIGINAL_ALBUM, value);
        }
        /// <summary>
        /// Original artist
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use OriginalArtists to handle them one by one
        /// </summary>
        public string OriginalArtist
        {
            get => getText(Field.ORIGINAL_ARTIST);
            set => setText(Field.ORIGINAL_ARTIST, value, true);
        }
        /// <summary>
        /// Original artists
        /// </summary>
        public IList<string> OriginalArtists
        {
            get => getValues(Field.ORIGINAL_ARTIST);
            set => setValues(Field.ORIGINAL_ARTIST, value);
        }
        /// <summary>
        /// Copyright
        /// </summary>
        public string Copyright
        {
            get => getText(Field.COPYRIGHT);
            set => setText(Field.COPYRIGHT, value);
        }
        /// <summary>
        /// General description
        /// </summary>
        public string Description
        {
            get => getText(Field.GENERAL_DESCRIPTION);
            set => setText(Field.GENERAL_DESCRIPTION, value);
        }
        /// <summary>
        /// Publisher
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use Publishers to handle them one by one
        /// </summary>
        public string Publisher
        {
            get => getText(Field.PUBLISHER);
            set => setText(Field.PUBLISHER, value, true);
        }
        /// <summary>
        /// Publishers
        /// </summary>
        public IList<string> Publishers
        {
            get => getValues(Field.PUBLISHER);
            set => setValues(Field.PUBLISHER, value);
        }
        /// <summary>
        /// Publishing date (set to DateTime.MinValue to remove)
        /// </summary>
        public DateTime? PublishingDate { get; set; }
        /// <summary>
        /// Album Artist
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use AlbumArtists to handle them one by one
        /// </summary>
        public string AlbumArtist
        {
            get => getText(Field.ALBUM_ARTIST);
            set => setText(Field.ALBUM_ARTIST, value, true);
        }
        /// <summary>
        /// Album artists
        /// </summary>
        public IList<string> AlbumArtists
        {
            get => getValues(Field.ALBUM_ARTIST);
            set => setValues(Field.ALBUM_ARTIST, value);
        }
        /// <summary>
        /// Conductor
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use Conductors to handle them one by one
        /// </summary>
        public string Conductor
        {
            get => getText(Field.CONDUCTOR);
            set => setText(Field.CONDUCTOR, value, true);
        }
        /// <summary>
        /// Conductors
        /// </summary>
        public IList<string> Conductors
        {
            get => getValues(Field.CONDUCTOR);
            set => setValues(Field.CONDUCTOR, value);
        }
        /// <summary>
        /// Lyricist
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use Lyricists to handle them one by one
        /// </summary>
        public string Lyricist
        {
            get => getText(Field.LYRICIST);
            set => setText(Field.LYRICIST, value, true);
        }
        /// <summary>
        /// Lyricists
        /// </summary>
        public IList<string> Lyricists
        {
            get => getValues(Field.LYRICIST);
            set => setValues(Field.LYRICIST, value);
        }
        /// <summary>
        /// Mapping between functions (e.g. "producer") and names. Every odd field is a
        /// function and every even is an name or a comma delimited list of names
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use InvolvedPeopleList to handle them one by one
        /// </summary>
        public string InvolvedPeople
        {
            get => getText(Field.INVOLVED_PEOPLE);
            set => setText(Field.INVOLVED_PEOPLE, value, true);
        }
        /// <summary>
        /// Alternation of functions (e.g. "producer") and names
        /// </summary>
        public IList<string> InvolvedPeopleList
        {
            get => getValues(Field.INVOLVED_PEOPLE);
            set => setValues(Field.INVOLVED_PEOPLE, value);
        }
        /// <summary>
        /// Product ID
        /// </summary>
        public string ProductId
        {
            get => getText(Field.PRODUCT_ID);
            set => setText(Field.PRODUCT_ID, value);
        }
        /// <summary>
        /// International Standard Recording Code (ISRC)
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use ISRCs to handle them one by one
        /// </summary>
        public string ISRC
        {
            get => getText(Field.ISRC);
            set => setText(Field.ISRC, value, true);
        }
        /// <summary>
        /// International Standard Recording Codes (ISRC)
        /// </summary>
        public IList<string> ISRCs
        {
            get => getValues(Field.ISRC);
            set => setValues(Field.ISRC, value);
        }
        /// <summary>
        /// Catalog number
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use CatalogNumbers to handle them one by one
        /// </summary>
        public string CatalogNumber
        {
            get => getText(Field.CATALOG_NUMBER);
            set => setText(Field.CATALOG_NUMBER, value, true);
        }
        /// <summary>
        /// Catalog numbers
        /// </summary>
        public IList<string> CatalogNumbers
        {
            get => getValues(Field.CATALOG_NUMBER);
            set => setValues(Field.CATALOG_NUMBER, value);
        }
        /// <summary>
        /// Audio source URL
        /// </summary>
        public string AudioSourceUrl
        {
            get => getText(Field.AUDIO_SOURCE_URL);
            set => setText(Field.AUDIO_SOURCE_URL, value);
        }
        /// <summary>
        /// Title sort order
        /// A string which should be used instead of the album for sorting purposes
        /// </summary>
        public string SortAlbum
        {
            get => getText(Field.SORT_ALBUM);
            set => setText(Field.SORT_ALBUM, value);
        }
        /// <summary>
        /// Title sort order
        /// A string which should be used instead of the album artist for sorting purposes
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use SortAlbumArtists to handle them one by one
        /// </summary>
        public string SortAlbumArtist
        {
            get => getText(Field.SORT_ALBUM_ARTIST);
            set => setText(Field.SORT_ALBUM_ARTIST, value, true);
        }
        /// <summary>
        /// Strings which should be used instead of the album artists for sorting purposes
        /// </summary>
        public IList<string> SortAlbumArtists
        {
            get => getValues(Field.SORT_ALBUM_ARTIST);
            set => setValues(Field.SORT_ALBUM_ARTIST, value);
        }
        /// <summary>
        /// Title sort order
        /// A string which should be used instead of the artist for sorting purposes
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use SortArtists to handle them one by one
        /// </summary>
        public string SortArtist
        {
            get => getText(Field.SORT_ARTIST);
            set => setText(Field.SORT_ARTIST, value, true);
        }
        /// <summary>
        /// Strings which should be used instead of the artists for sorting purposes
        /// </summary>
        public IList<string> SortArtists
        {
            get => getValues(Field.SORT_ARTIST);
            set => setValues(Field.SORT_ARTIST, value);
        }
        /// <summary>
        /// Title sort order
        /// A string which should be used instead of the title for sorting purposes
        /// </summary>
        public string SortTitle
        {
            get => getText(Field.SORT_TITLE);
            set => setText(Field.SORT_TITLE, value);
        }
        /// <summary>
        /// Content group description
        /// Used if the sound belongs to a larger category of sounds/music.
        /// For example, classical music is often sorted in different musical sections (e.g. "Piano Concerto").
        /// </summary>
        public string Group
        {
            get => getText(Field.GROUP);
            set => setText(Field.GROUP, value);
        }
        /// <summary>
        /// Series title / Movement name
        /// </summary>
        public string SeriesTitle
        {
            get => getText(Field.SERIES_TITLE);
            set => setText(Field.SERIES_TITLE, value);
        }
        /// <summary>
        /// Series part / Movement index
        /// </summary>
        public string SeriesPart
        {
            get => getText(Field.SERIES_PART);
            set => setText(Field.SERIES_PART, value);
        }
        /// <summary>
        /// Long description (may also be called "Podcast description")
        /// </summary>
        public string LongDescription
        {
            get => getText(Field.LONG_DESCRIPTION);
            set => setText(Field.LONG_DESCRIPTION, value);
        }
        /// <summary>
        /// Language
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use Languages to handle them one by one
        /// </summary>
        public string Language
        {
            get => getText(Field.LANGUAGE);
            set => setText(Field.LANGUAGE, value, true);
        }
        /// <summary>
        /// Languages
        /// </summary>
        public IList<string> Languages
        {
            get => getValues(Field.LANGUAGE);
            set => setValues(Field.LANGUAGE, value);
        }
        /// <summary>
        /// Beats per minute
        /// </summary>
        public float? BPM { get; set; }
        /// <summary>
        /// Person or organization that encoded the file
        /// </summary>
        public string EncodedBy { get; set; }
        /// <summary>
        /// Software that encoded the file, with relevant settings if any
        /// </summary>
        public string Encoder { get; set; }

        /// <summary>
		/// Recording date (set to DateTime.MinValue to remove)
		/// </summary>
        public DateTime? Date
        {
            get => date;
            set
            {
                date = value;
                isYearExplicit = false;
            }
        }
        /// <summary>
		/// Recording year
		/// </summary>
        public int? Year
        {
            get
            {
                if (canUseValue(Date)) return Date.Value.Year;
                if (Settings.NullAbsentValues) return null;
                return 0;
            }
            set
            {
                if (canUseValue(value))
                {
                    if (Utils.TryExtractDateTimeFromDigits(value.ToString(), out var tmpDate))
                    {
                        Date = tmpDate.Value;
                        isYearExplicit = Date.Value is { Day: 1, Month: 1 };
                    }
                    else Date = DateTime.MinValue;
                }
                else if (Settings.NullAbsentValues) Date = null;
                else Date = DateTime.MinValue;
            }
        }
        /// <summary>
        /// Original release date (set to DateTime.MinValue to remove)
        /// </summary>
        public DateTime? OriginalReleaseDate
        {
            get => originalReleaseDate;
            set
            {
                originalReleaseDate = value;
                isORYearExplicit = false;
            }
        }
        /// <summary>
        /// Original release year
        /// </summary>
        public int? OriginalReleaseYear
        {
            get
            {
                if (canUseValue(OriginalReleaseDate)) return OriginalReleaseDate.Value.Year;
                if (Settings.NullAbsentValues) return null;
                return 0;
            }
            set
            {
                if (canUseValue(value))
                {
                    if (Utils.TryExtractDateTimeFromDigits(value.ToString(), out var tmpDate))
                    {
                        OriginalReleaseDate = tmpDate.Value;
                        isORYearExplicit = OriginalReleaseDate.Value is { Day: 1, Month: 1 };
                    }
                    else OriginalReleaseDate = DateTime.MinValue;
                }
                else if (Settings.NullAbsentValues) OriginalReleaseDate = null;
                else OriginalReleaseDate = DateTime.MinValue;
            }
        }
        /// <summary>
		/// Track number in string form
		/// NB1 : Stored in string to allow storing LP tracks (e.g. A1, A2...)
        /// NB2 : Does not include total notation (e.g. 01/12); only the track number itself
		/// </summary>
        public string TrackNumberStr { get; set; }
        /// <summary>
		/// Track number
		/// </summary>
        public int? TrackNumber
        {
            get
            {
                var result = TrackUtils.ExtractTrackNumber(TrackNumberStr);
                if (0 != result) return result;
                if (Settings.NullAbsentValues) return null;
                return 0;
            }
            set
            {
                if (canUseValue(value) && value.Value > -1) TrackNumberStr = value.ToString();
                else if (Settings.NullAbsentValues) TrackNumberStr = null;
                else TrackNumberStr = "";
            }
        }
        /// <summary>
		/// Total track number
		/// </summary>
        public int? TrackTotal { get; set; }
        /// <summary>
		/// Disc number
		/// </summary>
        public int? DiscNumber { get; set; }
        /// <summary>
		/// Total disc number
		/// </summary>
        public int? DiscTotal { get; set; }
        /// <summary>
		/// Popularity (0% = 0 stars to 100% = 5 stars)
        /// e.g. 3.5 stars = 70%
		/// </summary>
        public float? Popularity { get; set; }
        /// <summary>
        /// Chapters table of content description
        /// </summary>
        public string ChaptersTableDescription { get; set; }
        /// <summary>
        /// Contains any other metadata field that is not represented by a getter in the above interface
        /// </summary>
        public IList<ChapterInfo> Chapters { get; set; }
        /// <summary>
        /// Synchronized and unsynchronized lyrics
        /// </summary>
        public IList<LyricsInfo> Lyrics { get; set; }

        /// <summary>
        /// Contains any other metadata field that is not represented by a getter in the above interface
        /// Use MetaDataHolder.DATETIME_PREFIX + DateTime.ToFileTime() to set dates. ATL will format them properly.
        /// Multiple values are separated by ReadWriteOptions.DisplayValueSeparator; use AdditionalFieldValues to handle them one by one
        /// NB : Setting this property copies the contents of the given dictionary
        /// </summary>
        public IDictionary<string, string> AdditionalFields
        {
            get => additionalFields;
            set
            {
                if (null == value)
                {
                    AdditionalFieldValues = null;
                    return;
                }
                // Read everything first, as value may be a view on the current values
                KeyValuePair<string, string>[] newFields = [.. value];
                AdditionalFieldValues = new Dictionary<string, IList<string>>(StringComparer.InvariantCultureIgnoreCase);
                foreach (var af in newFields) additionalFields[af.Key] = af.Value;
            }
        }
        /// <summary>
        /// Same fields as AdditionalFields, with their values one by one
        /// </summary>
        public IDictionary<string, IList<string>> AdditionalFieldValues
        {
            get => additionalFields?.Values;
            set => additionalFields = null == value ? null : new JoinedValues(value, () => displayValueSeparator);
        }
        // View on additional fields where multiple values are joined
        private JoinedValues additionalFields;
        // Initial fields, used to identify removed ones
        private readonly List<string> initialAdditionalFields = [];

        private List<PictureInfo> currentEmbeddedPictures { get; set; }
        // Initial fields, used to identify removed ones
        private readonly List<PictureInfo> initialEmbeddedPictures = [];

        private DateTime? date;
        private bool isYearExplicit;

        private DateTime? originalReleaseDate;
        private bool isORYearExplicit;

        private string commentLanguage;

        // Values of all textual fields that may be repeated inside a tag
        private readonly Dictionary<Field, IList<string>> textValues = [];

        /// <summary>
        /// Format of tagging systems present on the file
        /// NB : their IDs match `MetaDataIOFactory.TagType` enum values
        /// </summary>
        public IList<Format> MetadataFormats { get; internal set; }

        /// <summary>
        /// Format of tagging systems supported by the file
        /// NB : their IDs match `MetaDataIOFactory.TagType` enum values
        /// </summary>
        public IList<Format> SupportedMetadataFormats { get; internal set; }


        //=== PHYSICAL PROPERTIES

        /// <summary>
        /// Bitrate (kilobytes per second)
        /// </summary>
		public int Bitrate { get; internal set; }
        /// <summary>
		/// Bit depth (bits per sample)
        /// -1 if bit depth is not relevant to that audio format
		/// </summary>
		public int BitDepth { get; internal set; }
        /// <summary>
		/// Sample rate (Hz)
		/// </summary>
        public double SampleRate { get; internal set; }
        /// <summary>
        /// Returns true if the bitrate is variable; false if not
        /// </summary>
        public bool IsVBR { get; internal set; }
        /// <summary>
        /// Family of the audio codec (See AudioDataIOFactory)
        /// 0=Streamed, lossy data
        /// 1=Streamed, lossless data
        /// 2=Sequenced with embedded sound library
        /// 3=Sequenced with codec or hardware-dependent sound library
        /// </summary>
		public int CodecFamily { get; internal set; }
        /// <summary>
        /// Format of the audio data
        /// </summary>
        public AudioFormat AudioFormat { get; internal set; }
        /// <summary>
        /// Duration (seconds)
        /// </summary>
        public int Duration => (int)Math.Round(DurationMs / 1000.0);

        /// <summary>
		/// Duration (milliseconds)
		/// </summary>
		public double DurationMs { get; internal set; }
        /// <summary>
		/// Channels arrangement
		/// </summary>
		public ChannelsArrangement ChannelsArrangement { get; internal set; }
        /// <summary>
        /// Low-level / technical informations about the audio file
        /// </summary>
        public TechnicalInfo TechnicalInformation { get; internal set; }


        /// <summary>
        /// List of pictures stored in the tag
        /// NB1 : PictureInfo.PictureData (raw binary picture data) is valued
        /// NB2 : Also allows to value embedded pictures inside chapters
        /// </summary>
        public IList<PictureInfo> EmbeddedPictures => getEmbeddedPictures();


        // ========== METHODS

        // Used for pictures lazy loading
        private IList<PictureInfo> getEmbeddedPictures()
        {
            if (null != currentEmbeddedPictures) return currentEmbeddedPictures;

            currentEmbeddedPictures = new List<PictureInfo>();
            initialEmbeddedPictures.Clear();
            Update(true);

            return currentEmbeddedPictures;
        }

        /// <summary>
        /// Load all properties from the values stored on disk
        /// </summary>
        /// <param name="onlyReadEmbeddedPictures">True to only read embedded pictures - used for pictures lazy loading (default : false)</param>
        protected void Update(bool onlyReadEmbeddedPictures = false)
        {
            if (string.IsNullOrEmpty(Path)) return;

            // TODO when tag is not available, customize by naming options // tracks (...)
            if (null == stream) fileIO = new AudioFileIO(Path, onlyReadEmbeddedPictures, parameters);
            else
            {
                stream.Position = streamInitialPos;
                fileIO = new AudioFileIO(stream, mimeType, onlyReadEmbeddedPictures, parameters);
            }

            IMetaDataIO metadata = fileIO.Metadata;
            MetadataFormats = [.. metadata.MetadataFormats];
            SupportedMetadataFormats = [.. fileIO.GetSupportedMetas().Select(f => MetaDataIOFactory.GetInstance().getFormat((int)f))];

            mimeType = fileIO.AudioFormat.MimeList.FirstOrDefault("");

            if (onlyReadEmbeddedPictures || !parameters.LoadPicturesOnDemand)
            {
                if (!onlyReadEmbeddedPictures)
                {
                    currentEmbeddedPictures = new List<PictureInfo>();
                    initialEmbeddedPictures.Clear();
                }

                foreach (PictureInfo picInfo in metadata.EmbeddedPictures)
                {
                    currentEmbeddedPictures.Add(picInfo);

                    // Must be a clone, not the same instance as currentEmbeddedPictures
                    PictureInfo initialPicInfo = new PictureInfo(picInfo, false);
                    initialEmbeddedPictures.Add(initialPicInfo);
                }
                // Don't overwrite all the other fields with their initial value 
                // otherwise any value set by the user before calling EmbeddedPictures would be lost
                if (onlyReadEmbeddedPictures && parameters.LoadPicturesOnDemand) return;
            }
            else
            {
                if (currentEmbeddedPictures != null)
                {
                    currentEmbeddedPictures.Clear();
                    currentEmbeddedPictures = null;
                }
                initialEmbeddedPictures.Clear();
            }

            loadText(Field.TITLE, metadata.Title);
            if (parameters.UseFileNameWhenNoTitle && string.IsNullOrEmpty(Title) && Path != AudioDataIOFactory.IN_MEMORY)
            {
                Title = System.IO.Path.GetFileNameWithoutExtension(Path);
            }
            loadText(Field.ARTIST, metadata.Artist);
            loadText(Field.COMPOSER, metadata.Composer);
            loadText(Field.COMMENT, metadata.Comment);
            commentLanguage = Utils.ProtectValue(processString(metadata.CommentLanguage));
            loadText(Field.GENRE, metadata.Genre);
            loadText(Field.ORIGINAL_ARTIST, metadata.OriginalArtist);
            loadText(Field.ORIGINAL_ALBUM, metadata.OriginalAlbum);
            loadText(Field.GENERAL_DESCRIPTION, metadata.GeneralDescription);
            loadText(Field.COPYRIGHT, metadata.Copyright);
            loadText(Field.PUBLISHER, metadata.Publisher);
            loadText(Field.ALBUM_ARTIST, metadata.AlbumArtist);
            loadText(Field.CONDUCTOR, metadata.Conductor);
            loadText(Field.LYRICIST, metadata.Lyricist);
            loadText(Field.INVOLVED_PEOPLE, metadata.InvolvedPeople);
            loadText(Field.PRODUCT_ID, metadata.ProductId);
            loadText(Field.ISRC, metadata.ISRC);
            loadText(Field.CATALOG_NUMBER, metadata.CatalogNumber);
            loadText(Field.AUDIO_SOURCE_URL, metadata.AudioSourceUrl);
            loadText(Field.SORT_ALBUM, metadata.SortAlbum);
            loadText(Field.SORT_ALBUM_ARTIST, metadata.SortAlbumArtist);
            loadText(Field.SORT_ARTIST, metadata.SortArtist);
            loadText(Field.SORT_TITLE, metadata.SortTitle);
            loadText(Field.GROUP, metadata.Group);
            loadText(Field.SERIES_TITLE, metadata.SeriesTitle);
            loadText(Field.SERIES_PART, metadata.SeriesPart);
            loadText(Field.LONG_DESCRIPTION, metadata.LongDescription);
            loadText(Field.LANGUAGE, metadata.Language);
            loadText(Field.ALBUM, metadata.Album);
            isYearExplicit = metadata.IsDateYearOnly;
            if (metadata.IsDateYearOnly)
            {
                Year = update(metadata.Date.Year);
            }
            else
            {
                Date = update(metadata.Date);
            }
            isORYearExplicit = metadata.IsOriginalReleaseDateYearOnly;
            if (metadata.IsOriginalReleaseDateYearOnly)
            {
                OriginalReleaseYear = update(metadata.OriginalReleaseDate.Year);
            }
            else
            {
                OriginalReleaseDate = update(metadata.OriginalReleaseDate);
            }
            PublishingDate = update(metadata.PublishingDate);
            TrackNumberStr = metadata.TrackNumber;
            TrackTotal = update(metadata.TrackTotal);
            DiscNumber = update(metadata.DiscNumber);
            DiscTotal = update(metadata.DiscTotal);
            Popularity = metadata.Popularity;
            BPM = metadata.BPM;
            EncodedBy = metadata.EncodedBy;
            Encoder = metadata.Encoder;

            Chapters = metadata.Chapters;
            ChaptersTableDescription = Utils.ProtectValue(metadata.ChaptersTableDescription);

            // Deep copy
            Lyrics = new List<LyricsInfo>();
            foreach (LyricsInfo l in metadata.Lyrics)
            {
                Lyrics.Add(new LyricsInfo(l));
            }

            // Deep copy
            AdditionalFieldValues = new Dictionary<string, IList<string>>(StringComparer.InvariantCultureIgnoreCase);
            foreach (string key in metadata.AdditionalFields.Keys)
            {
                AdditionalFieldValues[key] = splitInternal(metadata.AdditionalFields[key]);
            }
            initialAdditionalFields.Clear();
            foreach (string key in metadata.AdditionalFields.Keys) initialAdditionalFields.Add(key);

            // Physical information
            Bitrate = fileIO.IntBitRate;
            BitDepth = fileIO.BitDepth;
            CodecFamily = fileIO.CodecFamily;
            AudioFormat = fileIO.AudioFormat;

            DurationMs = fileIO.Duration;

            IsVBR = fileIO.IsVBR;
            SampleRate = fileIO.SampleRate;
            ChannelsArrangement = fileIO.ChannelsArrangement;

            TechnicalInformation = new TechnicalInfo(fileIO.AudioDataOffset, fileIO.AudioDataSize);
        }

        internal TagData toTagData()
        {
            TagData result = new TagData { HasInternalSeparators = true };

            result.IntegrateValue(Field.TITLE, toTagValue(Field.TITLE));
            result.IntegrateValue(Field.ARTIST, toTagValue(Field.ARTIST));
            result.IntegrateValue(Field.COMPOSER, toTagValue(Field.COMPOSER));
            result.IntegrateValue(Field.COMMENT, toTagValue(Field.COMMENT), commentLanguage);
            result.IntegrateValue(Field.GENRE, toTagValue(Field.GENRE));
            result.IntegrateValue(Field.ORIGINAL_ARTIST, toTagValue(Field.ORIGINAL_ARTIST));
            result.IntegrateValue(Field.ORIGINAL_ALBUM, toTagValue(Field.ORIGINAL_ALBUM));
            result.IntegrateValue(Field.GENERAL_DESCRIPTION, toTagValue(Field.GENERAL_DESCRIPTION));
            if (Popularity.HasValue)
                result.IntegrateValue(Field.RATING, toTagValue(Popularity.Value));
            else result.IntegrateValue(Field.RATING, Settings.NullAbsentValues ? "" : "0");
            result.IntegrateValue(Field.COPYRIGHT, toTagValue(Field.COPYRIGHT));
            result.IntegrateValue(Field.PUBLISHER, toTagValue(Field.PUBLISHER));
            result.IntegrateValue(Field.PUBLISHING_DATE, toTagValue(PublishingDate));
            result.IntegrateValue(Field.ALBUM_ARTIST, toTagValue(Field.ALBUM_ARTIST));
            result.IntegrateValue(Field.CONDUCTOR, toTagValue(Field.CONDUCTOR));
            result.IntegrateValue(Field.LYRICIST, toTagValue(Field.LYRICIST));
            result.IntegrateValue(Field.INVOLVED_PEOPLE, toTagValue(Field.INVOLVED_PEOPLE));
            result.IntegrateValue(Field.PRODUCT_ID, toTagValue(Field.PRODUCT_ID));
            result.IntegrateValue(Field.ISRC, toTagValue(Field.ISRC));
            result.IntegrateValue(Field.CATALOG_NUMBER, toTagValue(Field.CATALOG_NUMBER));
            result.IntegrateValue(Field.AUDIO_SOURCE_URL, toTagValue(Field.AUDIO_SOURCE_URL));
            result.IntegrateValue(Field.SORT_ALBUM, toTagValue(Field.SORT_ALBUM));
            result.IntegrateValue(Field.SORT_ALBUM_ARTIST, toTagValue(Field.SORT_ALBUM_ARTIST));
            result.IntegrateValue(Field.SORT_ARTIST, toTagValue(Field.SORT_ARTIST));
            result.IntegrateValue(Field.SORT_TITLE, toTagValue(Field.SORT_TITLE));
            result.IntegrateValue(Field.GROUP, toTagValue(Field.GROUP));
            result.IntegrateValue(Field.SERIES_TITLE, toTagValue(Field.SERIES_TITLE));
            result.IntegrateValue(Field.SERIES_PART, toTagValue(Field.SERIES_PART));
            result.IntegrateValue(Field.LONG_DESCRIPTION, toTagValue(Field.LONG_DESCRIPTION));
            result.IntegrateValue(Field.LANGUAGE, toTagValue(Field.LANGUAGE));
            result.IntegrateValue(Field.BPM, toTagValue(BPM));
            result.IntegrateValue(Field.ENCODED_BY, EncodedBy);
            result.IntegrateValue(Field.ENCODER, Encoder);
            if (isYearExplicit)
            {
                result.IntegrateValue(Field.RECORDING_YEAR, toTagValue(Year));
                result.IntegrateValue(Field.RECORDING_DATE, toTagValue(Year));
            }
            else
            {
                result.IntegrateValue(Field.RECORDING_DATE, toTagValue(Date));
                result.IntegrateValue(Field.RECORDING_YEAR, "");
            }
            if (isORYearExplicit)
            {
                result.IntegrateValue(Field.ORIG_RELEASE_YEAR, toTagValue(OriginalReleaseYear));
                result.IntegrateValue(Field.ORIG_RELEASE_DATE, toTagValue(OriginalReleaseYear));
            }
            else
            {
                result.IntegrateValue(Field.ORIG_RELEASE_DATE, toTagValue(OriginalReleaseDate));
                result.IntegrateValue(Field.ORIG_RELEASE_YEAR, "");
            }
            result.IntegrateValue(Field.ALBUM, toTagValue(Field.ALBUM));
            result.IntegrateValue(Field.TRACK_NUMBER, TrackNumberStr);
            result.IntegrateValue(Field.TRACK_TOTAL, toTagValue(TrackTotal));
            result.IntegrateValue(Field.DISC_NUMBER, toTagValue(DiscNumber));
            result.IntegrateValue(Field.DISC_TOTAL, toTagValue(DiscTotal));
            result.IntegrateValue(Field.CHAPTERS_TOC_DESCRIPTION, ChaptersTableDescription);

            result.Chapters = new List<ChapterInfo>();
            foreach (ChapterInfo chapter in Chapters)
            {
                result.Chapters.Add(new ChapterInfo(chapter));
            }

            result.Lyrics = new List<LyricsInfo>();
            if (Lyrics != null)
            {
                foreach (LyricsInfo lyrics in Lyrics)
                {
                    result.Lyrics.Add(new LyricsInfo(lyrics));
                }
            }

            foreach (string s in AdditionalFieldValues.Keys)
            {
                MetaDataIOFactory.TagType tagType = MetaDataIOFactory.TagType.ANY;
                if (MetaFieldInfo.IsAdditionalDataNative(s)) tagType = MetaDataIOFactory.TagType.NATIVE;
                result.AdditionalFields.Add(new MetaFieldInfo(tagType, s, joinInternal(AdditionalFieldValues[s])));
            }

            // Detect and tag deleted Additional fields (=those which were in initialAdditionalFields and do not appear in AdditionalFields anymore)
            foreach (string s in initialAdditionalFields)
            {
                if (AdditionalFieldValues.ContainsKey(s)) continue;

                MetaFieldInfo metaFieldToDelete = new MetaFieldInfo(MetaDataIOFactory.TagType.ANY, s)
                {
                    MarkedForDeletion = true
                };
                result.AdditionalFields.Add(metaFieldToDelete);
            }

            result.Pictures = new List<PictureInfo>();

            if (currentEmbeddedPictures != null)
            {
                // Process target pictures first, in their specified order
                foreach (PictureInfo targetPic in currentEmbeddedPictures)
                {
                    PictureInfo picInfo = initialEmbeddedPictures.FirstOrDefault(pi => targetPic.EqualsProper(pi));

                    result.Pictures.Add(targetPic);
                    if (picInfo == null) continue;

                    // Compare picture contents : a new picture content has been defined for an existing location
                    if (targetPic.PictureHash == picInfo.PictureHash) continue;

                    PictureInfo picToDelete = new PictureInfo(picInfo, false)
                    {
                        MarkedForDeletion = true
                    };
                    result.Pictures.Add(picToDelete);
                    // Completely new picture
                }

                // Detect and tag deleted pictures (=those which were in initialEmbeddedPictures and do not appear in embeddedPictures anymore)
                foreach (PictureInfo picInfo in initialEmbeddedPictures)
                {
                    PictureInfo targetPic = currentEmbeddedPictures.FirstOrDefault(pi => picInfo.EqualsProper(pi));

                    if (null != targetPic) continue;

                    PictureInfo picToDelete = new PictureInfo(picInfo, false)
                    {
                        MarkedForDeletion = true
                    };
                    result.Pictures.Add(picToDelete);
                }
            }

            return result;
        }

        /// <summary>
        /// Save Track to the given file using all existing tag types
        /// Use SaveTo instead of SaveToAsync if you're looking for pure performance
        /// or if you don't need any progress feedback (e.g. console app, mass-updating files)
        ///
        /// After completion, any further update on this object will be made on the _target_ file.
        ///
        /// Please note that saving to the file you're already using will result in failure.
        /// </summary>
        /// <param name="target">Absolute path of the file to save the Track to</param>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <returns>True if save succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public bool SaveTo(string target, Action<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (null == target || target == Path) return false;

            if (p != null) parameters = p;

            // Copy the contents of the file
            if (null == stream)
            {
                File.Copy(Path, target, true);
            }
            else
            {
                stream.Position = streamInitialPos;
                using FileStream to = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.Read);
                StreamUtils.CopyStream(stream, to);
            }
            // Write what needs to be written
            bool result = fileIO.Save(toTagData(), null, parameters, target, null, new ProgressToken<float>(writeProgress));
            // Update internal references
            if (!result) return false;
            Path = target;
            stream = null;
            Update();

            return true;
        }

        /// <summary>
        /// Save Track to the given target Stream using all existing tag types
        /// Use SaveTo instead of SaveToAsync if you're looking for pure performance
        /// or if you don't need any progress feedback (e.g. console app, mass-updating files)
        ///
        /// After completion, any further update on this object will be made on the _target_ Stream.
        ///
        /// Addional notes : 
        /// - Saving to the Stream you're already using will result in failure
        /// - Saving will be done to offset 0 of the target Stream
        /// </summary>
        /// <param name="target">Stream to save to</param>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <returns>True if save succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public bool SaveTo(Stream target, Action<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (null == target || target == stream) return false;

            if (p != null) parameters = p;

            // Copy the contents of the file
            if (null == stream)
            {
                using FileStream from = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read);
                StreamUtils.CopyStream(from, target);
            }
            else
            {
                stream.Position = streamInitialPos;
                StreamUtils.CopyStream(stream, target);
            }
            target.Seek(0, SeekOrigin.Begin);
            // Write what needs to be written
            bool result = fileIO.Save(toTagData(), null, parameters, null, target, new ProgressToken<float>(writeProgress));
            // Update internal references
            if (!result) return false;

            stream = target;
            streamInitialPos = 0;
            Path = AudioDataIOFactory.IN_MEMORY;
            Update();

            return true;
        }

        /// <summary>
        /// Save Track to disk using all existing tag types
        /// Use SaveTo instead of SaveToAsync if you're looking for pure performance
        /// or if you don't need any progress feedback (e.g. console app, mass-updating files)
        ///
        /// After completion, any further update on this object will be made on the _target_ file.
        ///
        /// Please note that saving to the file you're already using will result in failure.
        /// </summary>
        /// <param name="target">Absolute path of the file to save the Track to</param>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <returns>True if save succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public async Task<bool> SaveToAsync(string target, Action<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (null == target || target == Path) return false;

            if (p != null) parameters = p;

            // Copy the contents of the file
            if (null == stream)
            {
                await StreamUtils.CopyFileAsync(Path, target);
            }
            else
            {
                stream.Position = streamInitialPos;
                await using FileStream to = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.Read);
                await StreamUtils.CopyStreamAsync(stream, to);
            }
            // Write what needs to be written
            bool result = await fileIO.SaveAsync(toTagData(), null, parameters, target, null, new ProgressToken<float>(writeProgress));
            // Update internal references
            if (!result) return false;

            Path = target;
            stream = null;
            Update();

            return true;
        }

        /// <summary>
        /// Save Track to the target Stream using all existing tag types
        /// Use SaveTo instead of SaveToAsync if you're looking for pure performance
        /// or if you don't need any progress feedback (e.g. console app, mass-updating files)
        ///
        /// After completion, any further update on this object will be made on the _target_ Stream.
        ///
        /// Addional notes : 
        /// - Saving to the Stream you're already using will result in failure
        /// - Saving will be done to offset 0 of the target Stream
        /// </summary>
        /// <param name="target">Stream to save to</param>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <returns>True if save succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public async Task<bool> SaveToAsync(Stream target, Action<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (null == target || target == stream) return false;

            if (p != null) parameters = p;

            // Copy the contents
            if (null == stream)
            {
                await using FileStream from = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read);
                await StreamUtils.CopyStreamAsync(from, target);
            }
            else
            {
                stream.Position = streamInitialPos;
                await StreamUtils.CopyStreamAsync(stream, target);
            }
            target.Seek(0, SeekOrigin.Begin);
            // Write what needs to be written
            bool result = await fileIO.SaveAsync(toTagData(), null, parameters, null, target, new ProgressToken<float>(writeProgress));
            // Update internal references
            if (!result) return false;

            stream = target;
            streamInitialPos = 0;
            Path = AudioDataIOFactory.IN_MEMORY;
            Update();

            return true;
        }

        /// <summary>
        /// Save Track to disk using all existing tag types
        /// Use Save instead of SaveAsync if you're looking for pure performance
        /// or if you don't need any progress feedback (e.g. console app, mass-updating files)
        /// </summary>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <returns>True if save succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public bool Save(Action<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (p != null) parameters = p;

            bool result = fileIO.Save(toTagData(), null, parameters, null, null, new ProgressToken<float>(writeProgress));
            if (result) Update();

            return result;
        }

        /// <summary>
        /// Save Track to disk using the given tag type
        /// Use Save instead of SaveAsync if you're looking for pure performance
        /// or if you don't need any progress feedback (e.g. console app, mass-updating files)
        /// </summary>
        /// <param name="tagType">Tag type to save.
        /// - Use TagType.ANY to save on existing tags (same behaviour as Save(Action&lt;float&gt;))
        /// - Use any other TagType to save on existing tags and on the given TagType, if supported</param>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <returns>True if save succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public bool Save(MetaDataIOFactory.TagType tagType, Action<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (p != null) parameters = p;

            bool result = fileIO.Save(toTagData(), tagType, parameters, null, null, new ProgressToken<float>(writeProgress));
            if (result) Update();

            return result;
        }

        /// <summary>
        /// Save Track to disk using all existing tag types
        /// Use SaveAsync instead of Save if you need progress feedback
        /// (e.g. Windows Forms app with progress bar that updates one file at a time)
        /// </summary>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <returns>True if save succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public async Task<bool> SaveAsync(IProgress<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (p != null) parameters = p;

            bool result = await fileIO.SaveAsync(toTagData(), null, parameters, null, null, new ProgressToken<float>(writeProgress));
            if (result) Update();

            return result;
        }

        /// <summary>
        /// Save Track to disk using the given tag type
        /// Use SaveAsync instead of Save if you need progress feedback
        /// (e.g. Windows Forms app with progress bar that updates one file at a time)
        /// </summary>
        /// <param name="tagType">Tag type to save.
        /// - Use TagType.ANY to save on existing tags (same behaviour as SaveAsync(IProgress&lt;float&gt;))
        /// - Use any other TagType to save on existing tags and on the given TagType, if supported</param>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <returns>True if save succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public async Task<bool> SaveAsync(MetaDataIOFactory.TagType tagType, IProgress<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (p != null) parameters = p;

            bool result = await fileIO.SaveAsync(toTagData(), tagType, parameters, null, null, new ProgressToken<float>(writeProgress));
            if (result) Update();

            return result;
        }

        /// <summary>
        /// Remove the given tag type from the Track
        /// Use Remove instead of RemoveAsync if you're looking for pure performance
        /// or if you don't need any progress feedback (e.g. console app, mass-updating files)
        /// </summary>
        /// <param name="tagType">Tag type to remove</param>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <see cref="MetaDataIOFactory"/>
        /// <returns>True if removal succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public bool Remove(MetaDataIOFactory.TagType tagType = MetaDataIOFactory.TagType.ANY, Action<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (p != null) parameters = p;

            bool result = fileIO.Remove(tagType, new ProgressToken<float>(writeProgress), parameters);
            if (result) Update();

            return result;
        }

        /// <summary>
        /// Remove the given tag type from the Track
        /// Use RemoveAsync instead of Remove if you need progress feedback
        /// (e.g. Windows Forms app with progress bar that updates one file at a time)
        /// </summary>
        /// <param name="tagType">Tag type to remove</param>
        /// <param name="writeProgress">Callback that will be called multiple times when saving changes, as saving progresses (default : null = no callback)</param>
        /// <param name="p">Parameters governing read/write behaviour</param>
        /// <see cref="MetaDataIOFactory"/>
        /// <returns>True if removal succeeds; false if it fails
        /// NB : Failure reason is saved to the ATL log</returns>
        public async Task<bool> RemoveAsync(MetaDataIOFactory.TagType tagType = MetaDataIOFactory.TagType.ANY, IProgress<float> writeProgress = null, ReadWriteOptions p = null)
        {
            if (p != null) parameters = p;

            bool result = await fileIO.RemoveAsync(tagType, new ProgressToken<float>(writeProgress), parameters);
            if (result) Update();

            return result;
        }

        /// <summary>
        /// Copy all metadata to the given track
        /// NB : Physical information is not copied
        /// </summary>
        /// <param name="t">Track to copy metadata to</param>
        public void CopyMetadataTo(Track t)
        {
            t.currentEmbeddedPictures ??= new List<PictureInfo>();
            t.currentEmbeddedPictures.Clear();
            if (EmbeddedPictures != null)
                foreach (var pic in EmbeddedPictures) t.currentEmbeddedPictures.Add(new PictureInfo(pic));

            copyTextTo(t, Field.TITLE);
            copyTextTo(t, Field.ARTIST);
            copyTextTo(t, Field.COMPOSER);
            copyTextTo(t, Field.COMMENT);
            copyTextTo(t, Field.GENRE);
            copyTextTo(t, Field.ORIGINAL_ARTIST);
            copyTextTo(t, Field.ORIGINAL_ALBUM);
            copyTextTo(t, Field.GENERAL_DESCRIPTION);
            copyTextTo(t, Field.COPYRIGHT);
            copyTextTo(t, Field.PUBLISHER);
            copyTextTo(t, Field.ALBUM_ARTIST);
            copyTextTo(t, Field.CONDUCTOR);
            copyTextTo(t, Field.PRODUCT_ID);
            copyTextTo(t, Field.SORT_ALBUM);
            copyTextTo(t, Field.SORT_ALBUM_ARTIST);
            copyTextTo(t, Field.SORT_ARTIST);
            copyTextTo(t, Field.SORT_TITLE);
            copyTextTo(t, Field.GROUP);
            copyTextTo(t, Field.SERIES_TITLE);
            copyTextTo(t, Field.SERIES_PART);
            copyTextTo(t, Field.LONG_DESCRIPTION);
            copyTextTo(t, Field.ALBUM);
            // Year is not set directly as it actually sets Date and isYearExplicit
            t.Date = Date;
            t.isYearExplicit = isYearExplicit;
            t.PublishingDate = PublishingDate;
            t.TrackNumber = TrackNumber;
            t.TrackTotal = TrackTotal;
            t.DiscNumber = DiscNumber;
            t.DiscTotal = DiscTotal;
            t.Popularity = Popularity;
            t.BPM = BPM;
            t.EncodedBy = EncodedBy;

            t.Chapters ??= new List<ChapterInfo>();
            t.Chapters.Clear();
            if (Chapters != null)
                foreach (var chap in Chapters) t.Chapters.Add(new ChapterInfo(chap));
            t.ChaptersTableDescription = ChaptersTableDescription;

            t.Lyrics ??= new List<LyricsInfo>();
            t.Lyrics.Clear();
            if (Lyrics != null)
                foreach (var l in Lyrics) t.Lyrics.Add(new LyricsInfo(l));
            else t.Lyrics = null;

            t.AdditionalFieldValues ??= new Dictionary<string, IList<string>>(StringComparer.OrdinalIgnoreCase);
            t.AdditionalFieldValues.Clear();
            if (AdditionalFieldValues == null) return;

            foreach (var af in AdditionalFieldValues)
                t.AdditionalFieldValues[af.Key] = [.. af.Value];
        }

        /// TEXTUAL FIELDS

        private char displayValueSeparator => parameters?.DisplayValueSeparator ?? ReadWriteOptions.DefaultDisplayValueSeparator;

        private string getText(Field field)
        {
            return textValues.TryGetValue(field, out var values) ? string.Join(displayValueSeparator, values) : null;
        }

        private void setText(Field field, string value, bool hasMultipleValues = false)
        {
            if (null == value) textValues.Remove(field);
            else if (0 == value.Length) textValues[field] = new List<string>();
            else textValues[field] = hasMultipleValues ? [.. value.Split(displayValueSeparator)] : [value];
        }

        private IList<string> getValues(Field field)
        {
            if (!textValues.TryGetValue(field, out var values))
            {
                values = new List<string>();
                textValues[field] = values;
            }
            return values;
        }

        private void setValues(Field field, IList<string> values)
        {
            if (null == values) textValues.Remove(field);
            else textValues[field] = values;
        }

        private void loadText(Field field, string value)
        {
            textValues[field] = splitInternal(value);
        }

        private void copyTextTo(Track t, Field field)
        {
            t.setValues(field, textValues.TryGetValue(field, out var values) ? [.. values] : null);
        }

        private string toTagValue(Field field)
        {
            return textValues.TryGetValue(field, out var values) ? joinInternal(values.Where(v => !string.IsNullOrEmpty(v))) : null;
        }

        private static List<string> splitInternal(string value)
        {
            return string.IsNullOrEmpty(value) ? [] : [.. value.Split(Settings.InternalValueSeparator)];
        }

        private static string joinInternal(IEnumerable<string> values)
        {
            return string.Join(Settings.InternalValueSeparator, values);
        }

        /// FORMATTING UTILITIES

        private string processString(string value)
        {
            return value.Replace(Settings.InternalValueSeparator, parameters.DisplayValueSeparator);
        }

        private static DateTime? update(DateTime value)
        {
            if (value > DateTime.MinValue || !Settings.NullAbsentValues) return value;
            else return null;
        }

        private static int? update(int value)
        {
            if (value != 0 || !Settings.NullAbsentValues) return value;
            else return null;
        }

        private static bool canUseValue(DateTime? value)
        {
            return value.HasValue && (Settings.NullAbsentValues || !value.Equals(DateTime.MinValue));
        }
        private static bool canUseValue(int? value)
        {
            return value.HasValue && (Settings.NullAbsentValues || value != 0);
        }
        private static bool canUseValue(float? value)
        {
            return value.HasValue && (Settings.NullAbsentValues || Math.Abs((double)value) > 0.001);
        }
        private static bool canUseValue(float value)
        {
            return Settings.NullAbsentValues || !Utils.ApproxEquals(value, 0);
        }

        private static string toTagValue(DateTime? value)
        {
            if (canUseValue(value)) return TrackUtils.FormatISOTimestamp(value.Value);
            return Settings.NullAbsentValues ? "" : "0";
        }

        private static string toTagValue(int? value)
        {
            if (canUseValue(value)) return value.Value.ToString();
            return Settings.NullAbsentValues ? "" : "0";
        }

        private static string toTagValue(float value)
        {
            if (canUseValue(value)) return value.ToString();
            return Settings.NullAbsentValues ? "" : "0";
        }

        private static string toTagValue(float? value)
        {
            if (canUseValue(value)) return value.Value.ToString();
            return Settings.NullAbsentValues ? "" : "0";
        }
    }
}
