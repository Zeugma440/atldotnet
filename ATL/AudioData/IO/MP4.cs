using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using ATL.Logging;
using ATL.Registries;
using Commons;
using static ATL.AudioData.FileStructureHelper;
using static ATL.ChannelsArrangements;
using static ATL.TagData;

namespace ATL.AudioData.IO
{
    /// <summary>
    /// Class for MP4 files manipulation (extensions : .MP4, .M4A, .M4B, .M4V, .M4P, .M4R, .AAX)
    ///
    /// Implementation notes
    ///     - If the UDTA atom is absent as a direct child to the MOOV atom, ATL seeks the first TRAK that has an UDTA atom
    ///     and considers that one as the entire file's metadata
    ///
    ///     - When removing a Track, physical chunks belonging to the track (i.e. those indexed by 'stco') won't be removed
    ///
    ///     - When adding the exact same chapter picture to multiple chapters, that picture is written as many times as there are chapters
    ///     instead of being written once and referenced from each chapter
    ///
    /// </summary>
    class MP4 : MetaDataIO, IAudioDataIO
    {
        // Bit rate type codes
        public const byte MP4_BITRATE_TYPE_UNKNOWN = 0;                      // Unknown
        public const byte MP4_BITRATE_TYPE_CBR = 1;                          // CBR
        public const byte MP4_BITRATE_TYPE_VBR = 2;                          // VBR

        private static readonly MetaDataIOFactory.TagType[] SUPPORTED_METAS = [MetaDataIOFactory.TagType.NATIVE, MetaDataIOFactory.TagType.APE, MetaDataIOFactory.TagType.ID3V1];

        // de facto default namespace for custom fields
        private const string DEFAULT_NAMESPACE = "com.apple.iTunes";

        private const string UUID_PREFIX = "uuid.";

        private static readonly byte[] FILE_HEADER = "ftyp"u8.ToArray();

        private static readonly byte[] ILST_CORE_SIGNATURE = [0, 0, 0, 8, 105, 108, 115, 116]; // (int32)8 followed by "ilst" field code

        // https://mp4ra.org/registered-types/codecs
        // Plus ".mp3" that is found in the wild
        private static readonly Dictionary<string, Tuple<short, byte>> codecsById = new()
        {
            {"a3ds", Format.MakeKey(AudioCodecs.Auro) },
            {"ac-3", Format.MakeKey(AudioCodecs.AC3) },
            {"ac-4", Format.MakeKey(AudioCodecs.AC4) },
            {"alac", Format.MakeKey(AudioCodecs.ALAC) },
            {"alaw", Format.MakeKey(AudioCodecs.ALAW) },
            {"cavs", Format.MakeKey(AudioCodecs.AVS2P3) },
            {"av3a", Format.MakeKey(AudioCodecs.AVS3P3) },
            {"dra1", Format.MakeKey(AudioCodecs.DTS) },
            {"dts+", Format.MakeKey(AudioCodecs.DTS) },
            {"dts-", Format.MakeKey(AudioCodecs.DTS) },
            {"dtsc", Format.MakeKey(AudioCodecs.DTS) },
            {"dtse", Format.MakeKey(AudioCodecs.DTS) },
            {"dtsh", Format.MakeKey(AudioCodecs.DTS) },
            {"dtsl", Format.MakeKey(AudioCodecs.DTS) },
            {"dtsx", Format.MakeKey(AudioCodecs.DTS) },
            {"dtsy", Format.MakeKey(AudioCodecs.DTS) },
            {"ec-3", Format.MakeKey(AudioCodecs.AC3) },
            {"enca", Format.MakeKey(AudioCodecs.Protected) },
            {"fLaC", Format.MakeKey(AudioCodecs.FLAC) },
            {"g719", Format.MakeKey(AudioCodecs.G719) },
            {"g726", Format.MakeKey(AudioCodecs.G726) },
            {"icpa", Format.MakeKey(AudioCodecs.Other) }, // Incomplete audio
            {"m4ae", Format.MakeKey(AudioCodecs.MPEG4) },
            {"mha1", Format.MakeKey(AudioCodecs.MPEGH) },
            {"mha2", Format.MakeKey(AudioCodecs.MPEGH) },
            {"mhm1", Format.MakeKey(AudioCodecs.MPEGH) },
            {"mhm2", Format.MakeKey(AudioCodecs.MPEGH) },
            {"mlpa", Format.MakeKey(AudioCodecs.Other) }, // Dolby MLP
            {"mp4a", Format.MakeKey(AudioCodecs.MPEG4) },
            {"Opus", Format.MakeKey(AudioCodecs.OPUS) },
            {"raw$20", Format.MakeKey(AudioCodecs.Other) }, // MJ2 uncompressed
            {"resa", Format.MakeKey(AudioCodecs.Other) }, // Restricted audio
            {"samr", Format.MakeKey(AudioCodecs._3GPP) },
            {"sawb", Format.MakeKey(AudioCodecs._3GPP) },
            {"sawp", Format.MakeKey(AudioCodecs._3GPP) },
            {"sevc", Format.MakeKey(AudioCodecs._3GPP) },
            {"sevs", Format.MakeKey(AudioCodecs._3GPP) },
            {"sqcp", Format.MakeKey(AudioCodecs._3GPP) },
            {"ssmv", Format.MakeKey(AudioCodecs._3GPP) },
            {"twos", Format.MakeKey(AudioCodecs.Other) }, // MJ2 uncompressed
            {"ulaw", Format.MakeKey(AudioCodecs.ULAW) },
            {"iamf", Format.MakeKey(AudioCodecs.Other) }, // IAMF
            {"ipcm", Format.MakeKey(AudioCodecs.Linear_PCM) }, // Integer PCM
            {"fpcm", Format.MakeKey(AudioCodecs.Linear_PCM) }, // Floating-point PCM
            {"apac", Format.MakeKey(AudioCodecs.APAC) },
            {".mp3", Format.MakeKey(AudioCodecs.MPEG, 3) },
            {"AAC-LC", Format.MakeKey(AudioCodecs.AAC, 1) },
            {"AAC Main", Format.MakeKey(AudioCodecs.AAC, 2) },
            {"AAC-SSR", Format.MakeKey(AudioCodecs.AAC, 3) },
            {"AAC-LTP", Format.MakeKey(AudioCodecs.AAC, 4) },
        };


        private const string ZONE_MP4_NOUDTA = "noudta";                // Placeholder for missing 'udta' atom
        private const string ZONE_MP4_NOMETA = "nometa";                // Placeholder for missing 'meta' atom
        private const string ZONE_MP4_ILST = "ilst";                    // When editing a file with an existing 'meta' atom
        private const string ZONE_MP4_CHPL = "chpl";                    // Nero chapters
        private const string ZONE_MP4_XTRA = "Xtra";                    // Specific fields (e.g. rating) inserted by Microsoft instead of using standard MP4 fields
        private const string ZONE_MP4_QT_CHAP_NOTREF = "qt_notref";     // Placeholder for missing track reference atom
        private const string ZONE_MP4_QT_CHAP_CHAP = "qt_chap_chap";    // Quicktime chapters track reference
        private const string ZONE_MP4_QT_CHAP_TXT_TRAK = "qt_trak_txt"; // Quicktime chapters text track
        private const string ZONE_MP4_QT_CHAP_PIC_TRAK = "qt_trak_pic"; // Quicktime chapters picture track
        private const string ZONE_MP4_QT_CHAP_MDAT = "qt_chap_mdat";    // Quicktime chapters data
        private const string ZONE_MP4_ADDITIONAL_UUIDS = "uuids";       // Zone to write extra UUIDs

        private const string ZONE_MP4_PHYSICAL_CHUNK = "chunk";         // Physical audio chunk referenced from stco or co64
        private const string ZONE_MP4_FRAGMENT = "fragment";              // Fragment data referenced from tfhd

        // Mapping between MP4 frame codes and ATL frame codes
        private static readonly Dictionary<string, Field> frameMapping_mp4 = new() {
            { "©nam", Field.TITLE },
            { "titl", Field.TITLE },
            { "©alb", Field.ALBUM },
            { "©ART", Field.ARTIST },
            { "©art", Field.ARTIST },
            { "©cmt", Field.COMMENT },
            { "©day", Field.RECORDING_DATE_OR_YEAR },
            { "©gen", Field.GENRE },
            { "gnre", Field.GENRE },
            { "GENRE", Field.GENRE }, // aka ----:com.apple.iTunes:GENRE
            { "trkn", Field.TRACK_NUMBER_TOTAL },
            { "disk", Field.DISC_NUMBER_TOTAL },
            { "rtng", Field.RATING },
            { "rate", Field.RATING },
            { "©wrt", Field.COMPOSER },
            { "desc", Field.GENERAL_DESCRIPTION }, // Description
            { "©des", Field.GENERAL_DESCRIPTION }, // Long description
            { "cprt", Field.COPYRIGHT },
            { "aART", Field.ALBUM_ARTIST },
            { "©lyr", Field.LYRICS_UNSYNCH },
            { "©pub", Field.PUBLISHER },
            { "rldt", Field.PUBLISHING_DATE},
            { "prID", Field.PRODUCT_ID},
            { "©con", Field.CONDUCTOR },
            { "CONDUCTOR", Field.CONDUCTOR }, // aka ----:com.apple.iTunes:CONDUCTOR
            { "soal", Field.SORT_ALBUM },
            { "soaa", Field.SORT_ALBUM_ARTIST },
            { "soar", Field.SORT_ARTIST },
            { "sonm", Field.SORT_TITLE },
            { "©grp", Field.GROUP },
            { "©mvi", Field.SERIES_PART},
            { "©mvn", Field.SERIES_TITLE },
            { "ldes", Field.LONG_DESCRIPTION },
            { "tmpo", Field.BPM },
            { "©enc", Field.ENCODED_BY },
            { "©too", Field.ENCODER },
            { "LANGUAGE", Field.LANGUAGE }, // aka ----:com.apple.iTunes:LANGUAGE
            { "©isr", Field.ISRC },
            { "CATALOGNUMBER", Field.CATALOG_NUMBER }, // aka ----:com.apple.iTunes:CATALOGNUMBER
            { "LYRICIST", Field.LYRICIST } // aka ----:com.apple.iTunes:LYRICIST
        };

        // Mapping between MP4 frame codes and frame classes that aren't class 1 (UTF-8 text)
        // 0 = special / 21 = int8-16-24-32 / 22 = uint8-16-24-32
        private static readonly ConcurrentDictionary<string, byte> frameClasses_mp4 = new()
        {
            ["gnre"] = 0,
            ["trkn"] = 0,
            ["disk"] = 0,
            ["rtng"] = 21,
            ["tmpo"] = 21,
            ["cpil"] = 21,
            ["stik"] = 21,
            ["pcst"] = 21,
            ["purl"] = 0,
            ["egid"] = 0,
            ["tvsn"] = 22,
            ["tves"] = 21,
            ["pgap"] = 21,
            ["shwm"] = 21,
            ["hdvd"] = 21,
            ["©mvc"] = 21,
            ["©mvi"] = 21
        };

        private sealed class MP4Sample
        {
            public double Duration;
            public uint Size;
            public uint ChunkIndex;                     // 1-based index
            public long ChunkOffset;
            public long RelativeOffset;
        }

        private sealed class Uuid
        {
            public long position;
            public uint size;
            public string key = "";
            public string value = "";

            public bool isValid()
            {
                return 32 == key.Length && Utils.IsHex(key);
            }
        }

        // Inner technical information to remember for writing purposes
        private uint globalTimeScale;
        private readonly Dictionary<int, int> trackTimescales = [];

        private long trackCounterPosition;
        private int qtChapterTextTrackId;
        private int qtChapterPictureTrackId;
        private int maxTrackId;

        private long initialPaddingOffset;
        private uint initialPaddingSize;
        private byte[] chapterTextTrackEdits;
        private byte[] chapterPictureTrackEdits;
        private long udtaOffset;

        private byte bitrateTypeID;
        private double bitrate;
        private double calculatedDurationMs; // Calculated track duration, in milliseconds
        private bool isFragmented;

        private AudioDataManager.SizeInfo sizeInfo;
        private string codecId;
        private readonly AudioFormat containerFormat;
        private readonly Dictionary<string, string> customNamespaces = [];


        // ---------- INFORMATIVE INTERFACE IMPLEMENTATIONS & MANDATORY OVERRIDES

        // IAudioDataIO

        /// <inheritdoc/>
        public bool IsVBR => MP4_BITRATE_TYPE_VBR == bitrateTypeID;
        /// <inheritdoc/>
        public AudioFormat AudioFormat => AudioDataIOFactory.GetInstance().GetAudioFormatInstance(containerFormat, getCodec(codecId));
        /// <inheritdoc/>
        public int CodecFamily { get; set; } = AudioDataIOFactory.CF_LOSSY;
        /// <inheritdoc/>
        public double BitRate => bitrate / 1000.0;
        /// <inheritdoc/>
        public int BitDepth { get; set; } = -1;
        /// <inheritdoc/>
        public double Duration => getDuration();
        /// <inheritdoc/>
        public int SampleRate { get; private set; }
        /// <inheritdoc/>
        public string FileName { get; }

        /// <inheritdoc/>
        public MetaDataIOFactory.TagType[] GetSupportedMetas() => SUPPORTED_METAS;

        /// <inheritdoc/>
        public bool IsNativeMetadataRich => true;

        /// <inheritdoc/>
        protected override bool supportsAdditionalFields => true;

        /// <inheritdoc/>
        protected override bool supportsPictures => true;

        public ChannelsArrangement ChannelsArrangement { get; private set; }

        public long AudioDataOffset { get; set; }
        public long AudioDataSize { get; set; }


        // IMetaDataIO
        protected override int getDefaultTagOffset() => TO_BUILTIN;
        protected override MetaDataIOFactory.TagType getImplementedTagType() => MetaDataIOFactory.TagType.NATIVE;
        public override byte FieldCodeFixedLength => 4;

        protected override bool isLittleEndian => false;

        protected override byte ratingConvention => RC_APE;

        protected override Field getFrameMapping(string zone, string ID, byte tagVersion)
        {
            Field supportedMetaId = Field.NO_FIELD;

            if (frameMapping_mp4.TryGetValue(ID, out var value)) supportedMetaId = value;

            return supportedMetaId;
        }

        /// <inheritdoc/>
        protected override bool canHandleNonStandardField(string code, string value) => true;


        // ---------- CONSTRUCTORS & INITIALIZERS

        protected void resetData()
        {
            bitrateTypeID = MP4_BITRATE_TYPE_UNKNOWN;

            globalTimeScale = 0;
            trackTimescales.Clear();
            trackCounterPosition = 0;
            qtChapterTextTrackId = 0;
            qtChapterPictureTrackId = 0;
            maxTrackId = 0;
            initialPaddingSize = 0;
            initialPaddingOffset = -1;
            AudioDataOffset = -1;
            AudioDataSize = 0;
            udtaOffset = 0;

            bitrate = 0;
            SampleRate = 0;
            calculatedDurationMs = 0;
            isFragmented = false;

            chapterTextTrackEdits = null;
            chapterPictureTrackEdits = null;

            codecId = string.Empty;
            customNamespaces.Clear();

            ResetData();
        }

        public MP4(string fileName, AudioFormat format)
        {
            this.FileName = fileName;
            containerFormat = format;
            resetData();
        }

        // ********************** Private functions & procedures *********************

        private static Format getCodec(string codecId)
        {
            if (codecsById.TryGetValue(codecId, out Tuple<short, byte> value))
            {
                return CodecsRegistry.GetInstance().GetFormat(value.Item1, value.Item2);
            }
            return Format.UNKNOWN_FORMAT;
        }

        private static void addFrameClass(string frameCode, byte frameClass)
        {
            frameClasses_mp4.TryAdd(frameCode, frameClass);
        }

        // Calculate duration time
        private double getDuration()
        {
            return calculatedDurationMs;
        }

        public static bool IsValidHeader(ReadOnlySpan<byte> data)
        {
            // Examine bytes 4 to 8
            return data[4..8].StartsWith(FILE_HEADER);
        }

        // Get header type of the file
        private bool recognizeHeaderType(Stream source)
        {
            source.Seek(sizeInfo.ID3v2Size, SeekOrigin.Begin);
            Span<byte> data = stackalloc byte[8];
            if (source.Read(data) < 8) return false;
            return IsValidHeader(data);
        }

        private void readQTChapters(Stream source, IList<MP4Sample> chapterTextTrackSamples, IList<MP4Sample> chapterPictureTrackSamples, ReadWriteOptions parameters)
        {
            if (3 == parameters.MP4_readChaptersFormat) return;

            if (null == tagData.Chapters) tagData.Chapters = new List<ChapterInfo>(); else tagData.Chapters.Clear();
            double cumulatedDuration = 0;

            // Text chapters are "master data"; picture chapters get attached to them
            Span<byte> data = stackalloc byte[2];
            for (int i = 0; i < chapterTextTrackSamples.Count; i++)
            {
                MP4Sample textSample = chapterTextTrackSamples[i];
                MP4Sample pictureSample = i < chapterPictureTrackSamples.Count ? chapterPictureTrackSamples[i] : null;
                if (textSample.ChunkOffset <= 0) continue;

                ChapterInfo chapter = new ChapterInfo
                {
                    Format = ChapterInfo.FORMAT.QT
                };

                source.Seek(textSample.ChunkOffset + textSample.RelativeOffset, SeekOrigin.Begin);
                if (source.Read(data) < 2) return;
                ushort strDataSize = BinaryPrimitives.ReadUInt16BigEndian(data);
                if (!Utils.CheckAlloc(strDataSize, source)) return;

                byte[] strData = new byte[strDataSize];
                if (source.Read(strData, 0, strDataSize) < strDataSize) return;
                chapter.Title = Encoding.UTF8.GetString(strData);
                chapter.StartTime = (uint)Math.Round(cumulatedDuration);
                cumulatedDuration += textSample.Duration * 1000;
                chapter.EndTime = (uint)Math.Round(cumulatedDuration);

                if (pictureSample is { ChunkOffset: > 0, Size: > 0 })
                {
                    source.Seek(pictureSample.ChunkOffset + pictureSample.RelativeOffset, SeekOrigin.Begin);
                    int localSize = (int)pictureSample.Size;
                    if (!Utils.CheckAlloc(localSize, source)) return;
                    byte[] localData = new byte[localSize];
                    if (source.Read(localData, 0, localSize) < localSize) return;
                    chapter.Picture = PictureInfo.fromBinaryData(localData, PictureInfo.PIC_TYPE.Generic, getImplementedTagType());
                }

                tagData.Chapters.Add(chapter);
            }
        }

        /// <summary>
        /// Read MP4 header data
        /// http://www.jiscdigitalmedia.ac.uk/guide/aac-audio-and-the-mp4-media-format
        /// http://atomicparsley.sourceforge.net/mpeg-4files.html
        /// https://developer.apple.com/library/archive/documentation/QuickTime/QTFF/QTFFChap2/qtff2.html
        /// - Metadata is located in the moov/udta/meta/ilst atom
        /// - Physical metadata are located in the moov/trak atoms
        /// - Binary physical data are located in the mdat atoms
        /// </summary>
        /// <param name="source">Source to read from</param>
        /// <param name="readParams">Reading parameters</param>
        private IMetaDataIO.ReadStatus readMP4(Stream source, ReadTagParams readParams)
        {
            Span<byte> data = stackalloc byte[8];
            var data32 = data[..4];

            IList<long> audioTrackOffsets = new List<long>(); // Offset of all detected audio/video tracks (tracks with a media type of 'soun' or 'vide')
            IList<MP4Sample> chapterTextTrackSamples = new List<MP4Sample>(); // If non-empty, quicktime chapters have been detected
            IList<MP4Sample> chapterPictureTrackSamples = new List<MP4Sample>(); // If non-empty, quicktime chapters have been detected
            IDictionary<int, IList<int>> chapterTrackIndexes = new Dictionary<int, IList<int>>(); // Key is track index (1-based); lists are chapter tracks indexes (1-based)


            // TODO PERF - try and cache the whole tree structure to optimize browsing through nodes

            source.Seek(sizeInfo.ID3v2Size, SeekOrigin.Begin);

            // FTYP atom
            if (source.Read(data32) < 4) return IMetaDataIO.ReadStatus.KO;
            var atomSize = BinaryPrimitives.ReadUInt32BigEndian(data);
            source.Seek(atomSize - 4, SeekOrigin.Current);

            // MOOV atom
            uint moovSize = navigateToAtom(source, "moov"); // === Physical data
            if (0 == moovSize)
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "moov atom could not be found; aborting read");
                return IMetaDataIO.ReadStatus.KO;
            }

            var moovPosition = source.Position;
            if (readParams.PrepareForWriting)
            {
                structureHelper.AddSize(moovPosition - 8, moovSize, ZONE_MP4_NOUDTA);
                structureHelper.AddSize(moovPosition - 8, moovSize, ZONE_MP4_NOMETA);
                structureHelper.AddSize(moovPosition - 8, moovSize, ZONE_MP4_ILST);
                structureHelper.AddSize(moovPosition - 8, moovSize, ZONE_MP4_XTRA);
                structureHelper.AddSize(moovPosition - 8, moovSize, ZONE_MP4_CHPL);
                structureHelper.AddSize(moovPosition - 8, moovSize, ZONE_MP4_QT_CHAP_PIC_TRAK);
                structureHelper.AddSize(moovPosition - 8, moovSize, ZONE_MP4_QT_CHAP_TXT_TRAK);
                structureHelper.AddSize(moovPosition - 8, moovSize, ZONE_MP4_QT_CHAP_NOTREF);
                structureHelper.AddSize(moovPosition - 8, moovSize, ZONE_MP4_QT_CHAP_CHAP);
            }

            // === Physical data header
            if (0 == navigateToAtom(source, "mvhd"))
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "mvhd atom could not be found; aborting read");
                return IMetaDataIO.ReadStatus.KO;
            }

            int version = source.ReadByte();
            source.Seek(3, SeekOrigin.Current); // 3-byte flags
            if (1 == version) source.Seek(16, SeekOrigin.Current);
            else source.Seek(8, SeekOrigin.Current);

            if (source.Read(data32) < 4) return IMetaDataIO.ReadStatus.KO;
            globalTimeScale = BinaryPrimitives.ReadUInt32BigEndian(data);
            long timeLengthPerSec;
            if (1 == version)
            {
                if (source.Read(data) < 8) return IMetaDataIO.ReadStatus.KO;
                timeLengthPerSec = BinaryPrimitives.ReadInt64BigEndian(data);
            }
            else
            {
                if (source.Read(data32) < 4) return IMetaDataIO.ReadStatus.KO;
                timeLengthPerSec = BinaryPrimitives.ReadUInt32BigEndian(data32);
            }

            calculatedDurationMs = timeLengthPerSec * 1000.0 / globalTimeScale;
            trackCounterPosition = source.Position + 76;

            source.Seek(moovPosition, SeekOrigin.Begin);
            byte currentTrakIndex = 0;

            // Loop through tracks
            do
            {
                uint trakSize = navigateToAtom(source, "trak");
                if (0 == trakSize)
                {
                    LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "total tracks found : " + currentTrakIndex);
                    break;
                }

                long trakPosition = source.Position - 8;

                readTrack(source, trakPosition, trakSize, readParams, ++currentTrakIndex, chapterTextTrackSamples, chapterPictureTrackSamples, chapterTrackIndexes, audioTrackOffsets, moovPosition, moovSize);

                source.Seek(trakPosition + trakSize, SeekOrigin.Begin);
            }
            while (currentTrakIndex < 10); // Failsafe

            // Read fragmented data, if any
            readMoof(source);
            if (readParams.PrepareForWriting && isFragmented) indexFragmentOffsets(source);

            // Look for uuid atoms
            source.Seek(sizeInfo.ID3v2Size, SeekOrigin.Begin);
            Uuid uuid;
            do
            {
                uuid = readUuid(source);
                if (uuid.isValid())
                {
                    if (XmpTag.UUID_XMP == uuid.key)
                    {
                        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(uuid.value));
                        XmpTag.FromStream(stream, this, readParams, customNamespaces, stream.Length);
                    }
                    else
                    {
                        SetMetaField(UUID_PREFIX + uuid.key, uuid.value, readParams.ReadAllMetaFrames);
                    }

                    if (readParams.PrepareForWriting)
                    {
                        structureHelper.AddZone(uuid.position, uuid.size, UUID_PREFIX + uuid.key);
                    }
                }
            } while (uuid.size > 0);


            // Seek audio data segment to calculate mean bitrate (non-fragmented files only)
            // NB : This figure is closer to truth than the "average bitrate" recorded in the esds/m4ds header

            // == Audio binary data, chapter or subtitle data
            // Contiguous files : Per convention, audio binary data always seems to be in the 1st mdat atom of the file
            // Fragmented files : This value has been detected during readMoof
            source.Seek(sizeInfo.ID3v2Size, SeekOrigin.Begin);
            var mdatAtomData = navigateToAtomSize(source, "mdat");
            uint mdatSize = mdatAtomData.Item1;
            int mdatHeaderSize = mdatAtomData.Item2;
            if (0 == mdatSize)
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "mdat atom could not be found; aborting read");
                return IMetaDataIO.ReadStatus.KO;
            }

            long mdatOffset = source.Position;
            AudioDataOffset = mdatOffset - mdatHeaderSize;
            if (0 == AudioDataSize) AudioDataSize = mdatSize;
            if (Utils.ApproxEquals(bitrate, 0)) bitrate = (int)Math.Round(mdatSize * 8 / calculatedDurationMs * 1000.0, 0);

            // Set zone for new UUIDs to write at the end of the file
            if (readParams.PrepareForWriting) structureHelper.AddZone(AudioDataOffset + AudioDataSize, 0, ZONE_MP4_ADDITIONAL_UUIDS);


            // == Quicktime chapters management

            // No QT chapter track found -> Assign free track ID
            int nextFreeTrackId = Math.Max(maxTrackId, currentTrakIndex) + 1;
            if (0 == qtChapterTextTrackId)
            {
                qtChapterTextTrackId = nextFreeTrackId++;
                trackTimescales[qtChapterTextTrackId] = 1000; // Easier to encode base 10 timecodes
            }
            if (0 == qtChapterPictureTrackId)
            {
                qtChapterPictureTrackId = nextFreeTrackId;
                trackTimescales[qtChapterPictureTrackId] = 1000; // Easier to encode base 10 timecodes
            }

            // QT chapters have been detected while browsing tracks
            if (chapterTextTrackSamples.Count > 0) readQTChapters(source, chapterTextTrackSamples, chapterPictureTrackSamples, readParams.Params);

            // If QT chapters data is missing, reserve zones to write QT chapters
            if (readParams.PrepareForWriting)
            {
                // Candidates for chapters MDAT zone
                // NB : limit zone size to the actual size of the chapters
                long chapMdatOffset = -1; // Offset of the MDAT atom hosting chapters
                long chapMdatDataSize = -1; // Size of chapters data inside the MDAT atom
                uint chapMdatChapSize = 0; // Size of the entire MDAT atom (to properly rewrite the zone size header)

                if (readParams.Params.MP4_createQuicktimeChapters && (0 == chapterTextTrackSamples.Count || 0 == chapterPictureTrackSamples.Count))
                {
                    source.Seek(moovPosition, SeekOrigin.Begin); // TRAK before UDTA
                    atomSize = navigateToAtom(source, "udta");
                    if (atomSize > 0)
                    {
                        if (0 == chapterTextTrackSamples.Count) structureHelper.AddZone(source.Position - 8, 0, ZONE_MP4_QT_CHAP_TXT_TRAK);
                        if (0 == chapterPictureTrackSamples.Count) structureHelper.AddZone(source.Position - 8, 0, ZONE_MP4_QT_CHAP_PIC_TRAK);
                    }

                    // By default, attach to-be text and image data to the first MDAT atom
                    chapMdatOffset = AudioDataOffset;
                    chapMdatDataSize = 0;
                    chapMdatChapSize = mdatSize;
                }

                // If QT chapters are present, record the current zone for chapters data
                if (chapterTextTrackSamples.Count > 0 && (readParams.Params.MP4_keepExistingChapters || readParams.Params.MP4_createQuicktimeChapters))
                {
                    long minChapterOffset = chapterTextTrackSamples.Min(sample => sample.ChunkOffset);

                    // Detect if QT chapters are interleaved
                    long previousEndOffset = 0;
                    foreach (MP4Sample sample in chapterTextTrackSamples)
                    {
                        if (0 == previousEndOffset) previousEndOffset = sample.ChunkOffset + sample.RelativeOffset + sample.Size;
                        else if (previousEndOffset == sample.ChunkOffset + sample.RelativeOffset)
                        {
                            previousEndOffset = sample.ChunkOffset + sample.RelativeOffset + sample.Size;
                        }
                        else
                        {
                            structureHelper.RemoveZone(ZONE_MP4_QT_CHAP_NOTREF);
                            structureHelper.RemoveZone(ZONE_MP4_QT_CHAP_CHAP);
                            structureHelper.RemoveZone(ZONE_MP4_QT_CHAP_TXT_TRAK);
                            structureHelper.RemoveZone(ZONE_MP4_QT_CHAP_PIC_TRAK);
                            structureHelper.RemoveZone(ZONE_MP4_QT_CHAP_MDAT);
                            LogDelegator.GetLogDelegate()(Log.LV_WARNING, "ATL does not support writing non-contiguous (e.g. interleaved with audio data) Quicktime chapters; ignoring Quicktime chapters.");
                            return IMetaDataIO.ReadStatus.OK;
                        }
                    }

                    // Scan all MDAT atoms starting from the first one to detect the one containing existing chapters
                    source.Seek(mdatOffset, SeekOrigin.Begin);
                    long chapterTextSize = chapterTextTrackSamples.Sum(sample => sample.Size);
                    long chapterPictureSize = chapterPictureTrackSamples.Sum(sample => sample.Size);
                    do
                    {
                        // On some files, there's a single MDAT atom that contains both chapter references and audio data
                        // => limit zone size to the actual size of the chapters
                        // TODO handle non-contiguous chapters (e.g. chapter data interleaved with audio data)
                        if (minChapterOffset >= source.Position && minChapterOffset < source.Position - mdatHeaderSize + mdatSize)
                        {
                            chapMdatOffset = source.Position - mdatHeaderSize;
                            // Zone size = size of chapter data (text and pictures)
                            chapMdatDataSize = chapterTextSize + chapterPictureSize;
                            chapMdatChapSize = mdatSize;
                        }

                        source.Seek(mdatSize - mdatHeaderSize, SeekOrigin.Current);
                        mdatAtomData = navigateToAtomSize(source, "mdat");
                        mdatSize = mdatAtomData.Item1;
                        mdatHeaderSize = mdatAtomData.Item2;
                    } while (mdatSize > 0);
                } // QT chapters are present

                // Memorize the definitive chapter data location as a zone
                if (chapMdatDataSize > -1)
                {
                    structureHelper.AddZone(chapMdatOffset + mdatHeaderSize, chapMdatDataSize, ZONE_MP4_QT_CHAP_MDAT);
                    structureHelper.AddSize(chapMdatOffset, chapMdatChapSize, ZONE_MP4_QT_CHAP_MDAT);
                }
            } // Write mode


            // Read user data which contains metadata and Nero chapters
            readUserData(source, readParams, moovPosition, moovSize);

            // == Padding management
            // Seek the generic padding atom
            source.Seek(sizeInfo.ID3v2Size, SeekOrigin.Begin);
            initialPaddingSize = navigateToAtom(source, "free");
            if (initialPaddingSize > 0) tagData.PaddingSize = initialPaddingSize;

            if (readParams.PrepareForWriting)
            {
                // Padding atom found
                if (initialPaddingSize > 0)
                {
                    initialPaddingOffset = source.Position - 8;
                    structureHelper.AddZone(source.Position - 8, (int)initialPaddingSize, PADDING_ZONE_NAME);
                    structureHelper.AddSize(source.Position - 8, (int)initialPaddingSize, PADDING_ZONE_NAME, PADDING_ZONE_NAME);
                }
                else // Padding atom not found
                {
                    if (readParams.Params.AddNewPadding) // Create a virtual position to insert a new padding zone
                    {
                        structureHelper.AddZone(source.Position - 8, 0, PADDING_ZONE_NAME);
                        structureHelper.AddSize(source.Position - 8, 0, PADDING_ZONE_NAME, PADDING_ZONE_NAME);
                    }
                }
            }

            return IMetaDataIO.ReadStatus.OK;
        }

        // Try getting duration from moof atoms (fragmented MP4), if they exist
        private void readMoof(Stream s)
        {
            long durationAll = 0;
            long mdatSizeAll = 0;
            s.Seek(sizeInfo.ID3v2Size, SeekOrigin.Begin);

            uint moofSize = navigateToAtom(s, "moof");
            isFragmented = moofSize > 0;
            byte[] data = new byte[4];
            while (moofSize > 0)
            {
                var moofOffset = s.Position;
                if (0 == navigateToAtom(s, "traf")) break;
                long trafOffset = s.Position;
                if (0 == navigateToAtom(s, "tfhd")) break;
                s.Seek(1, SeekOrigin.Current); // Version

                if (s.Read(data, 0, 3) < 3) break;
                int flags = StreamUtils.DecodeBEInt24(data);
                if (0 == (flags & 0x00000008)) break;

                if (s.Read(data, 0, 4) < 4) break; // Track ID
                if ((flags & 0x00000001) > 0) s.Seek(8, SeekOrigin.Current); // base_data_offset
                if ((flags & 0x00000002) > 0) s.Seek(4, SeekOrigin.Current); // sample_description_index
                if (s.Read(data, 0, 4) < 4) break;
                int defaultSampleDuration = BinaryPrimitives.ReadInt32BigEndian(data);

                s.Seek(trafOffset, SeekOrigin.Begin);
                uint trunSize = navigateToAtom(s, "trun");
                while (trunSize > 0)
                {
                    var trunOffset = s.Position;
                    s.Seek(1, SeekOrigin.Current); // Version
                    if (s.Read(data, 0, 3) < 3) break;
                    flags = StreamUtils.DecodeBEInt24(data);
                    if (s.Read(data, 0, 4) < 4) break;
                    int sampleCount = BinaryPrimitives.ReadInt32BigEndian(data);

                    long endOffset = trunOffset + trunSize - 8;
                    for (int i = 0; i < sampleCount && s.Position < endOffset; i++)
                    {
                        if ((flags & 0x00000100) > 0) // Sample has its own duration
                        {
                            if ((flags & 0x00000001) > 0) s.Seek(4, SeekOrigin.Current); // data_offset
                            if ((flags & 0x00000004) > 0) s.Seek(4, SeekOrigin.Current); // first_sample_flags
                            if (s.Read(data, 0, 4) < 4) break;
                            durationAll += BinaryPrimitives.ReadInt32BigEndian(data);
                        }
                        else durationAll += defaultSampleDuration;
                    }

                    // Seek next trun atom
                    s.Seek(trunOffset + trunSize - 8, SeekOrigin.Begin);
                    if (s.Read(data, 0, 4) < 4) break;
                    trunSize = BinaryPrimitives.ReadUInt32BigEndian(data);
                    if (s.Read(data, 0, 4) < 4) break;
                    if (!Utils.Latin1Encoding.GetString(data).Equals("trun")) break;
                }

                // Seek next moof atom, skipping the mdat atom
                s.Seek(moofOffset + moofSize - 8, SeekOrigin.Begin);
                if (s.Read(data, 0, 4) < 4) break;
                var mdatOffset = s.Position;
                var mdatSize = BinaryPrimitives.ReadUInt32BigEndian(data);
                s.Seek(mdatSize - 4, SeekOrigin.Current);
                // Account for stream truncation
                if (mdatOffset + mdatSize > s.Length) mdatSize = (uint)(s.Length - mdatOffset + 4);
                mdatSizeAll += mdatSize;

                // Look for the next moof atom; other atoms may exist between successive moof atoms
                moofSize = navigateToAtom(s, "moof");
            }

            if (isFragmented && durationAll > 0)
            {
                calculatedDurationMs = durationAll * 1000.0 / SampleRate;
                bitrate = (int)Math.Round(mdatSizeAll * 8 / calculatedDurationMs * 1000.0, 0);
                AudioDataSize = mdatSizeAll;
            }
        }

        /// <summary>
        /// Index the absolute data offsets of fragmented files (moof.traf.tfhd.base_data_offset)
        /// => They have to be rewritten if the position of the fragments changes
        /// </summary>
        /// <param name="source">Source to read from</param>
        private void indexFragmentOffsets(Stream source)
        {
            Span<byte> data64 = stackalloc byte[8];
            var data32 = data64[..4];
            int index = 0;

            source.Seek(sizeInfo.ID3v2Size, SeekOrigin.Begin);
            uint moofSize = navigateToAtom(source, "moof");
            while (moofSize > 0)
            {
                long moofEnd = source.Position - 8 + moofSize;
                while (source.Position < moofEnd)
                {
                    uint trafSize = navigateToAtom(source, "traf");
                    if (0 == trafSize) break;
                    long trafEnd = source.Position - 8 + trafSize;

                    if (navigateToAtom(source, "tfhd") > 0)
                    {
                        if (source.Read(data32) < 4) return;
                        bool hasBaseDataOffset = (BinaryPrimitives.ReadUInt32BigEndian(data32) & 0x00000001) > 0;
                        source.Seek(4, SeekOrigin.Current); // Track ID

                        if (hasBaseDataOffset)
                        {
                            if (source.Read(data64) < 8) return;
                            long baseDataOffset = BinaryPrimitives.ReadInt64BigEndian(data64);

                            string zoneName = ZONE_MP4_FRAGMENT + "." + index++;
                            structureHelper.AddZone(baseDataOffset, 0, zoneName, false, false);
                            structureHelper.AddIndex(source.Position - 8, baseDataOffset, false, zoneName);
                        }
                    }
                    source.Seek(trafEnd, SeekOrigin.Begin);
                }
                source.Seek(moofEnd, SeekOrigin.Begin);
                moofSize = navigateToAtom(source, "moof");
            }
        }

        private void readTrack(
            Stream source,
            long trakPosition,
            uint trakSize,
            ReadTagParams readParams,
            int currentTrakIndex,
            IList<MP4Sample> chapterTextTrackSamples,
            IList<MP4Sample> chapterPictureTrackSamples,
            IDictionary<int, IList<int>> chapterTrackIndexes,
            IList<long> mediaTrackOffsets,
            long moovPosition,
            long moovSize
        )
        {
            int mediaTimeScale = 1000;

            uint int32Data;
            Span<byte> data64 = stackalloc byte[8];
            var data32 = data64[..4];

            bool isCurrentTrackFirstChapterTextTrack = false; // First chapter text track which should contain chapter titles (as opposed to URLs)
            bool isCurrentTrackOtherChapterTrack; // Generic marker for other chapter-related text tracks
            bool isCurrentTrackFirstChapterPicturesTrack = false; // First chapter picture track which should contain chapter "covers"
            bool isCurrentTrackFirstAudioTrack = false;

            // Read track ID
            if (0 == navigateToAtom(source, "tkhd"))
            {
                LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "trak.tkhd atom could not be found; aborting read on track " + currentTrakIndex);
                return;
            }
            int intLength = 0 == source.ReadByte() ? 4 : 8;
            source.Seek(3, SeekOrigin.Current); // Flags
            source.Seek(intLength * 2, SeekOrigin.Current); // Creation & Modification Dates

            if (source.Read(data32) < 4) return;
            int trackId = BinaryPrimitives.ReadInt32BigEndian(data32);

            // Detect the track type
            source.Seek(trakPosition + 8, SeekOrigin.Begin);
            if (0 == navigateToAtom(source, "mdia"))
            {
                LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "mdia atom could not be found; aborting read on track " + currentTrakIndex);
                return;
            }

            long mdiaPosition = source.Position;
            if (chapterTrackIndexes.Count > 0)
            {
                if (0 == navigateToAtom(source, "mdhd"))
                {
                    LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "mdia.mdhd atom could not be found; aborting read on track " + currentTrakIndex);
                    return;
                }

                int mdhdVersion = source.ReadByte();
                source.Seek(3, SeekOrigin.Current); // Flags

                source.Seek(0 == mdhdVersion ? 8 : 16, SeekOrigin.Current); // Creation and modification date

                if (source.Read(data32) < 4) return;
                mediaTimeScale = BinaryPrimitives.ReadInt32BigEndian(data32);

                source.Seek(mdiaPosition, SeekOrigin.Begin);
            }
            trackTimescales[trackId] = mediaTimeScale;

            if (0 == navigateToAtom(source, "hdlr"))
            {
                LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "mdia.hdlr atom could not be found; aborting read on track " + currentTrakIndex);
                return;
            }
            source.Seek(4, SeekOrigin.Current); // Version and flags
            source.Seek(4, SeekOrigin.Current); // Quicktime type
            if (source.Read(data32) < 4) return;
            string mediaType = Utils.Latin1Encoding.GetString(data32);

            // Check if current track is the 1st chapter track
            // NB : Per convention, we will admit that the 1st track referenced in the 'chap' atom
            // contains the chapter names (as opposed to chapter URLs or chapter images)
            isCurrentTrackOtherChapterTrack = false;
            if ("text".Equals(mediaType) && chapterTrackIndexes.Count > 0)
            {
                foreach (IList<int> list in chapterTrackIndexes.Values)
                {
                    if (trackId == list[0])
                    {
                        isCurrentTrackFirstChapterTextTrack = true;
                        isCurrentTrackOtherChapterTrack = false;
                        break;
                    }
                    foreach (int index in list)
                    {
                        if (trackId != index) continue;
                        isCurrentTrackOtherChapterTrack = true;
                        break;
                    }
                }
            }
            else if ("soun".Equals(mediaType) || "vide".Equals(mediaType))
            {
                mediaTrackOffsets.Add(trakPosition);
                isCurrentTrackFirstAudioTrack = 1 == mediaTrackOffsets.Count;
            }

            if (readParams.PrepareForWriting && isCurrentTrackOtherChapterTrack && !isCurrentTrackFirstChapterTextTrack)
            {
                var trackZoneName = ZONE_MP4_QT_CHAP_TXT_TRAK + "." + trackId;
                structureHelper.AddZone(trakPosition, (int)trakSize, trackZoneName);
                structureHelper.AddSize(moovPosition - 8, moovSize, trackZoneName);
            }

            source.Seek(mdiaPosition, SeekOrigin.Begin);
            if (0 == navigateToAtom(source, "minf"))
            {
                LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "mdia.minf atom could not be found; aborting read on track " + currentTrakIndex);
                return;
            }
            if (0 == navigateToAtom(source, "stbl"))
            {
                LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "mdia.minf.stbl atom could not be found; aborting read on track " + currentTrakIndex);
                return;
            }
            long stblPosition = source.Position;

            // Look for sample rate
            if (0 == navigateToAtom(source, "stsd"))
            {
                LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "stsd atom could not be found; aborting read on track " + currentTrakIndex);
                return;
            }
            int stsdVersion = source.ReadByte();
            source.Seek(3, SeekOrigin.Current); // 3-byte flags
            if (source.Read(data32) < 4) return;
            uint nbDescriptions = BinaryPrimitives.ReadUInt32BigEndian(data32);

            for (int i = 0; i < nbDescriptions; i++)
            {
                var entryPos = source.Position;
                if (source.Read(data32) < 4) return;
                int32Data = BinaryPrimitives.ReadUInt32BigEndian(data32); // 4-byte description length
                if (source.Read(data32) < 4) return;
                codecId = Utils.Latin1Encoding.GetString(data32);

                // Descriptors for audio
                if (codecsById.ContainsKey(codecId))
                {
                    if (!TryParseAudioData(source, stsdVersion))
                    {
                        // Keep on reading the track : its chunk offsets are needed to write the file properly
                        LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "audio description could not be fully parsed on track " + currentTrakIndex);
                        break;
                    }

                    // there might be some trailing zeros
                    source.Position = entryPos + int32Data;
                }
                else if (codecId.Equals("jpeg")) // Descriptor for picture (slides / chapter pictures)
                {
                    isCurrentTrackFirstChapterPicturesTrack = chapterTrackIndexes.Values.Any(list => list.Contains(trackId));
                    source.Seek(int32Data - 4, SeekOrigin.Current);
                }
                else
                {
                    source.Seek(int32Data - 4, SeekOrigin.Current);
                }
            }

            // Look for "trak.tref.chap" atom to detect QT chapters for current track
            source.Seek(trakPosition + 8, SeekOrigin.Begin);
            uint trefSize = navigateToAtom(source, "tref");
            long trefPosition = source.Position - 8;
            // Existing, non-empty tref atom
            if (trefSize > 8 && 0 == chapterTrackIndexes.Count)
            {
                bool parsePreviousTracks = false;
                uint chapSize = navigateToAtom(source, "chap");
                if (chapSize > 0 && (readParams.Params.MP4_keepExistingChapters || readParams.Params.MP4_createQuicktimeChapters))
                {
                    structureHelper.AddZone(source.Position - 8, (int)chapSize, ZONE_MP4_QT_CHAP_CHAP);
                    structureHelper.AddSize(trakPosition, trakSize, ZONE_MP4_QT_CHAP_CHAP);
                    structureHelper.AddSize(trefPosition, trefSize, ZONE_MP4_QT_CHAP_CHAP);
                }
                if (chapSize > 8)
                {
                    List<int> thisTrackIndexes = [];
                    for (int i = 0; i < (chapSize - 8) / 4; i++)
                    {
                        if (source.Read(data32) < 4) return;
                        var index = BinaryPrimitives.ReadInt32BigEndian(data32);
                        if (index > 0) thisTrackIndexes.Add(BinaryPrimitives.ReadInt32BigEndian(data32));
                        else LogDelegator.GetLogDelegate()(Log.LV_INFO, "Track " + trackId + " : detected illegal chapter track ID : " + index);
                    }

                    chapterTrackIndexes.Add(trackId, thisTrackIndexes);
                    if (thisTrackIndexes.Any(i => i < trackId)) parsePreviousTracks = true;
                }

                // If current track has declared a chapter track located at a previous index, come back to read it
                if (parsePreviousTracks)
                {
                    LogDelegator.GetLogDelegate()(Log.LV_INFO, "Track " + trackId + " : detected chapter track located before read cursor; restarting reading tracks from track 1");
                    return;
                }
            }
            else if (isCurrentTrackFirstAudioTrack && readParams.Params.MP4_createQuicktimeChapters) // Only add QT chapters to the 1st detected audio or video track
            {
                if (0 == trefSize) // No atom at all
                {
                    structureHelper.AddZone(trakPosition + trakSize, 0, ZONE_MP4_QT_CHAP_NOTREF);
                    structureHelper.AddSize(trakPosition, trakSize, ZONE_MP4_QT_CHAP_NOTREF);
                }
                else if (trefSize <= 8) // Existing empty atom
                {
                    structureHelper.AddZone(trefPosition, trefSize, ZONE_MP4_QT_CHAP_NOTREF);
                    structureHelper.AddSize(trakPosition, trakSize, ZONE_MP4_QT_CHAP_NOTREF);
                }
            }

            // Read chapters textual data
            if (isCurrentTrackFirstChapterTextTrack)
            {
                uint result = readQtChapter(source, readParams, stblPosition, trakPosition, trakSize, trackId, chapterTextTrackSamples, mediaTimeScale, true);
                if (result > 0) return;
            }

            // Read chapters picture data
            if (isCurrentTrackFirstChapterPicturesTrack)
            {
                uint result = readQtChapter(source, readParams, stblPosition, trakPosition, trakSize, trackId, chapterPictureTrackSamples, mediaTimeScale, false);
                if (result > 0) return;
            }

            source.Seek(stblPosition, SeekOrigin.Begin);

            // Samples analysis
            var atomSize = navigateToAtom(source, "stsz");
            if (0 == atomSize)
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "stsz atom could not be found; aborting read on track " + currentTrakIndex);
                return;
            }
            source.Seek(4, SeekOrigin.Current); // 4-byte flags
            if (source.Read(data32) < 4) return;
            uint blocByteSizeForAll = BinaryPrimitives.ReadUInt32BigEndian(data32);
            if (0 == blocByteSizeForAll) // If value other than 0, same size everywhere => CBR
            {
                if (source.Read(data32) < 4) return;
                uint nbSizes = BinaryPrimitives.ReadUInt32BigEndian(data32);
                uint max = 0;
                uint min = uint.MaxValue;

                for (int i = 0; i < nbSizes; i++)
                {
                    if (source.Read(data32) < 4) return;
                    int32Data = BinaryPrimitives.ReadUInt32BigEndian(data32);
                    min = Math.Min(min, int32Data);
                    max = Math.Max(max, int32Data);

                    if (isCurrentTrackFirstChapterTextTrack) chapterTextTrackSamples[i].Size = int32Data;
                    if (isCurrentTrackFirstChapterPicturesTrack) chapterPictureTrackSamples[i].Size = int32Data;
                }

                // VBR detection : if the gap between the smallest and the largest sample size is no more than 1%, we can consider the file is CBR; if not, VBR
                if (isCurrentTrackFirstAudioTrack)
                {
                    bitrateTypeID = min * 1.01 < max ? MP4_BITRATE_TYPE_VBR : MP4_BITRATE_TYPE_CBR;
                }
            }
            else
            {
                if (isCurrentTrackFirstAudioTrack) bitrateTypeID = MP4_BITRATE_TYPE_CBR;
                if (isCurrentTrackFirstChapterTextTrack)
                    foreach (var tt in chapterTextTrackSamples) tt.Size = blocByteSizeForAll;
                if (isCurrentTrackFirstChapterPicturesTrack)
                    foreach (var pt in chapterPictureTrackSamples) pt.Size = blocByteSizeForAll;
            }

            // Adjust individual sample offsets using their size for those that are in position > 0 in the same chunk
            if (isCurrentTrackFirstChapterTextTrack)
            {
                uint currentChunkIndex = uint.MaxValue;
                uint cumulatedChunkOffset = 0;

                foreach (var tt in chapterTextTrackSamples)
                {
                    if (tt.ChunkIndex == currentChunkIndex)
                    {
                        tt.RelativeOffset = cumulatedChunkOffset;
                    }
                    else
                    {
                        currentChunkIndex = tt.ChunkIndex;
                        cumulatedChunkOffset = 0;
                    }
                    cumulatedChunkOffset += tt.Size;
                }
            }
            if (isCurrentTrackFirstChapterPicturesTrack)
            {
                uint currentChunkIndex = uint.MaxValue;
                uint cumulatedChunkOffset = 0;

                foreach (var pt in chapterPictureTrackSamples)
                {
                    if (pt.ChunkIndex == currentChunkIndex)
                    {
                        pt.RelativeOffset = cumulatedChunkOffset;
                    }
                    else
                    {
                        currentChunkIndex = pt.ChunkIndex;
                        cumulatedChunkOffset = 0;
                    }
                    cumulatedChunkOffset += pt.Size;
                }
            }

            if (!isCurrentTrackFirstChapterPicturesTrack && !isCurrentTrackFirstChapterTextTrack)
                maxTrackId = Math.Max(maxTrackId, trackId);

            /*
            * "Physical" audio chunks are referenced by position (offset) in moov.trak.mdia.minf.stbl.stco / co64
            * => They have to be rewritten if the position (offset) of the 'mdat' atom changes
            */
            if (readParams.PrepareForWriting || isCurrentTrackFirstChapterTextTrack || isCurrentTrackFirstChapterPicturesTrack)
            {
                source.Seek(stblPosition, SeekOrigin.Begin);
                var atomPosition = source.Position;
                byte nbBytes;

                // Chunk offsets
                if (navigateToAtom(source, "stco") > 0)
                {
                    nbBytes = 4;
                }
                else
                {
                    source.Seek(atomPosition, SeekOrigin.Begin);
                    if (navigateToAtom(source, "co64") > 0)
                    {
                        nbBytes = 8;
                    }
                    else
                    {
                        LogDelegator.GetLogDelegate()(Log.LV_ERROR, "neither stco, nor co64 atoms could not be found; aborting read on track " + currentTrakIndex);
                        return;
                    }
                }

                source.Seek(4, SeekOrigin.Current); // Version and flags
                if (source.Read(data32) < 4) return;
                var nbChunkOffsets = BinaryPrimitives.ReadUInt32BigEndian(data32);

                for (int i = 0; i < nbChunkOffsets; i++)
                {
                    object valueObj;
                    long valueLong;
                    if (4 == nbBytes)
                    {
                        if (source.Read(data32) < 4) return;
                        valueLong = BinaryPrimitives.ReadUInt32BigEndian(data32);
                        valueObj = (uint)valueLong;

                    }
                    else
                    {
                        if (source.Read(data64) < 8) return;
                        valueLong = BinaryPrimitives.ReadInt64BigEndian(data64);
                        valueObj = valueLong;
                    }

                    if (isCurrentTrackFirstChapterTextTrack) // Use the offsets to find position for QT chapter titles
                    {
                        foreach (var tt in chapterTextTrackSamples)
                        {
                            if (tt.ChunkIndex == i + 1) tt.ChunkOffset = valueLong;
                        }
                    }
                    else if (isCurrentTrackFirstChapterPicturesTrack)
                    {
                        // Use the offsets to find position for QT chapter pictures
                        foreach (var pt in chapterPictureTrackSamples)
                        {
                            if (pt.ChunkIndex == i + 1) pt.ChunkOffset = valueLong;
                        }
                    }
                    else if (!isCurrentTrackOtherChapterTrack) // Don't need to save chunks for chapters since they are entirely rewritten
                    {
                        string zoneName = ZONE_MP4_PHYSICAL_CHUNK + "." + currentTrakIndex + "." + i;
                        structureHelper.AddZone(valueLong, 0, zoneName, false, false);
                        structureHelper.AddIndex(source.Position - nbBytes, valueObj, false, zoneName);
                    }
                } // Chunk offsets
            }
        }

        private uint readQtChapter(
            Stream source,
            ReadTagParams readParams,
            long stblPosition,
            long trakPosition,
            uint trakSize,
            int currentTrakIndex,
            IList<MP4Sample> chapterTrackSamples,
            int mediaTimeScale,
            bool isText)
        {
            byte[] data = new byte[8];

            source.Seek(stblPosition, SeekOrigin.Begin);
            if (0 == navigateToAtom(source, "stts"))
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "stts atom could not be found; aborting read on track " + currentTrakIndex);
                source.Seek(trakPosition + trakSize, SeekOrigin.Begin);
                return trakSize;
            }
            source.Seek(4, SeekOrigin.Current); // Version and flags

            if (source.Read(data, 0, 4) < 4) return 0;
            var int32Data = BinaryPrimitives.ReadUInt32BigEndian(data); // Number of table entries
            if (int32Data > 0)
            {
                if (isText)
                    qtChapterTextTrackId = currentTrakIndex;
                else
                    qtChapterPictureTrackId = currentTrakIndex;

                // Memorize zone
                if (readParams.PrepareForWriting && (readParams.Params.MP4_keepExistingChapters || readParams.Params.MP4_createQuicktimeChapters))
                {
                    var zoneName = isText ? ZONE_MP4_QT_CHAP_TXT_TRAK : ZONE_MP4_QT_CHAP_PIC_TRAK;
                    structureHelper.AddZone(trakPosition, (int)trakSize, zoneName);
                    structureHelper.RemoveZonesStartingWith(ZONE_MP4_PHYSICAL_CHUNK + "." + currentTrakIndex); // Remove chunks associated with previously recorded generic track zone
                }

                chapterTrackSamples.Clear();

                for (int i = 0; i < int32Data; i++)
                {
                    if (source.Read(data, 0, 4) < 4) return 0;
                    var frameCount = BinaryPrimitives.ReadUInt32BigEndian(data);
                    if (source.Read(data, 0, 4) < 4) return 0;
                    var sampleDuration = BinaryPrimitives.ReadUInt32BigEndian(data);
                    for (int j = 0; j < frameCount; j++)
                    {
                        MP4Sample sample = new MP4Sample
                        {
                            Duration = sampleDuration * 1.0 / mediaTimeScale
                        };
                        chapterTrackSamples.Add(sample);
                    }
                }
            }

            source.Seek(stblPosition, SeekOrigin.Begin);
            if (0 == navigateToAtom(source, "stsc"))
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "stsc atom could not be found; aborting read on track " + currentTrakIndex);
                source.Seek(trakPosition + trakSize, SeekOrigin.Begin);
                return trakSize;
            }
            source.Seek(4, SeekOrigin.Current); // Version and flags
            if (source.Read(data, 0, 4) < 4) return 0;
            int32Data = BinaryPrimitives.ReadUInt32BigEndian(data); // Number of table entries

            int cumulatedSampleIndex = 0;
            uint chunkIndex = 0;
            uint previousChunkIndex = 0;
            uint previousSamplesPerChunk = 0;
            bool first = true;

            for (int i = 0; i < int32Data; i++)
            {
                if (source.Read(data, 0, 4) < 4) return 0;
                chunkIndex = BinaryPrimitives.ReadUInt32BigEndian(data);
                if (source.Read(data, 0, 4) < 4) return 0;
                var samplesPerChunk = BinaryPrimitives.ReadUInt32BigEndian(data);
                source.Seek(4, SeekOrigin.Current); // Sample description ID

                if (first)
                {
                    first = false;
                }
                else
                {
                    for (uint j = previousChunkIndex; j < chunkIndex; j++)
                    {
                        for (int k = 0; k < previousSamplesPerChunk; k++)
                        {
                            if (cumulatedSampleIndex < chapterTrackSamples.Count)
                            {
                                chapterTrackSamples[cumulatedSampleIndex].ChunkIndex = j;
                                cumulatedSampleIndex++;
                            }
                        }
                    }
                }

                previousChunkIndex = chunkIndex;
                previousSamplesPerChunk = samplesPerChunk;
            }

            int remainingChunks = (int)Math.Ceiling((chapterTrackSamples.Count - cumulatedSampleIndex) * 1.0 / previousSamplesPerChunk);
            // Fill the rest of the in-memory table with the last pattern
            for (int j = 0; j < remainingChunks; j++)
            {
                for (int k = 0; k < previousSamplesPerChunk; k++)
                {
                    if (cumulatedSampleIndex < chapterTrackSamples.Count)
                    {
                        chapterTrackSamples[cumulatedSampleIndex].ChunkIndex = chunkIndex;
                        cumulatedSampleIndex++;
                    }
                }
                chunkIndex++;
            }

            // Look for "trak.edts" atom and save it if it exists
            source.Seek(trakPosition + 8, SeekOrigin.Begin);
            uint edtsSize = navigateToAtom(source, "edts");
            if (edtsSize > 0)
            {
                source.Seek(-8, SeekOrigin.Current);
                int dataSize = (int)edtsSize;
                if (!Utils.CheckAlloc(dataSize, source)) return 0;
                byte[] strData = new byte[dataSize];
                if (source.Read(strData, 0, dataSize) < dataSize) return 0;
                if (isText)
                    chapterTextTrackEdits = strData;
                else
                    chapterPictureTrackEdits = strData;
            }
            return 0u;
        }

        private void readUserData(Stream source, ReadTagParams readParams, long moovPosition, uint moovSize)
        {
            byte[] data32 = new byte[4];
            byte[] data64 = new byte[8];

            bool udtaFound = false;
            source.Seek(moovPosition, SeekOrigin.Begin);
            var atomSize = navigateToAtom(source, "udta");
            if (0 == atomSize)
            {
                // If no UDTA has been located in MOOV, look for it into TRAK atoms
                source.Seek(moovPosition, SeekOrigin.Begin);
                atomSize = navigateToAtom(source, "trak");
                while (atomSize > 0)
                {
                    var trakPosition = source.Position;
                    atomSize = navigateToAtom(source, "udta");
                    if (atomSize > 0)
                    {
                        udtaFound = true;
                        break;
                    }
                    else
                    {
                        source.Seek(trakPosition, SeekOrigin.Begin);
                        atomSize = navigateToAtom(source, "trak");
                    }
                }
            }
            else
            {
                udtaFound = true;
            }

            if (!udtaFound)
            {
                LogDelegator.GetLogDelegate()(Log.LV_INFO, "udta atom could not be found");
                // Create a placeholder to create a new UDTA atom from scratch, located as a direct child of MOOV
                if (readParams.PrepareForWriting)
                {
                    structureHelper.AddSize(moovPosition - 8 + moovSize, atomSize, ZONE_MP4_NOMETA);
                    structureHelper.AddSize(moovPosition - 8 + moovSize, atomSize, ZONE_MP4_ILST);
                    structureHelper.AddSize(moovPosition - 8 + moovSize, atomSize, ZONE_MP4_CHPL);
                    structureHelper.AddSize(moovPosition - 8 + moovSize, atomSize, ZONE_MP4_XTRA);
                    structureHelper.AddZone(moovPosition - 8 + moovSize, 0, ZONE_MP4_NOUDTA);
                }
                return;
            }

            var udtaPosition = source.Position;
            udtaOffset = udtaPosition;
            if (readParams.PrepareForWriting)
            {
                structureHelper.AddSize(source.Position - 8, atomSize, ZONE_MP4_NOMETA);
                structureHelper.AddSize(source.Position - 8, atomSize, ZONE_MP4_ILST);
                structureHelper.AddSize(source.Position - 8, atomSize, ZONE_MP4_CHPL);
                structureHelper.AddSize(source.Position - 8, atomSize, ZONE_MP4_XTRA);
            }

            // Look for Nero chapters
            var atomPosition = source.Position;
            atomSize = navigateToAtom(source, "chpl");
            if (atomSize > 0 && (readParams.Params.MP4_keepExistingChapters || readParams.Params.MP4_createNeroChapters))
            {
                structureHelper.AddZone(source.Position - 8, (int)atomSize, Array.Empty<byte>(), ZONE_MP4_CHPL);

                source.Seek(4, SeekOrigin.Current); // Version and flags
                source.Seek(1, SeekOrigin.Current); // Reserved byte
                if (source.Read(data32, 0, 4) < 4) return;
                uint neroChapterCount = BinaryPrimitives.ReadUInt32BigEndian(data32);

                if (neroChapterCount > 0)
                {
                    int qtChapterCount = tagData.Chapters?.Count ?? 0;
                    bool isTakeNero = 0 == readParams.Params.MP4_readChaptersFormat && neroChapterCount > qtChapterCount;
                    isTakeNero |= 2 == readParams.Params.MP4_readChaptersFormat && neroChapterCount == qtChapterCount;
                    isTakeNero |= 3 == readParams.Params.MP4_readChaptersFormat;
                    if (isTakeNero)
                    {
                        tagData.Chapters ??= new List<ChapterInfo>();
                        tagData.Chapters.Clear();
                        ChapterInfo previousChapter = null;

                        var trackEndTime = Convert.ToUInt32(Math.Floor(calculatedDurationMs));
                        for (int i = 0; i < neroChapterCount; i++)
                        {
                            var chapter = new ChapterInfo
                            {
                                Format = ChapterInfo.FORMAT.Nero
                            };

                            if (source.Read(data64) < 8) return;
                            chapter.StartTime = (uint)Math.Round(BinaryPrimitives.ReadInt64BigEndian(data64) / 10000.0);

                            if (!readParams.Params.MP4_disableNeroChecks && chapter.StartTime >= trackEndTime)
                            {
                                LogDelegator.GetLogDelegate()(Log.LV_WARNING, "Ignoring Nero chapter starting after track duration");
                                continue;
                            }
                            if (previousChapter != null)
                            {
                                if (!readParams.Params.MP4_disableNeroChecks && chapter.StartTime <= previousChapter.StartTime)
                                {
                                    LogDelegator.GetLogDelegate()(Log.LV_WARNING, "Ignoring Nero chapter starting before previous chapter");
                                    continue;
                                }
                                // Nero chapters don't have an explicit end time -> make all chapters contiguous
                                previousChapter.EndTime = chapter.StartTime;
                            }
                            var stringSize = source.ReadByte();
                            byte[] strData = new byte[stringSize];
                            if (source.Read(strData, 0, stringSize) < stringSize) return;
                            chapter.Title = Encoding.UTF8.GetString(strData);

                            previousChapter = chapter;
                            tagData.Chapters.Add(chapter);
                        }
                        if (previousChapter != null) previousChapter.EndTime = trackEndTime;
                    }
                }
            }
            else if (readParams.Params.MP4_createNeroChapters)
            {
                // Allow creating the 'chpl' atom from scratch
                structureHelper.AddZone(atomPosition, 0, ZONE_MP4_CHPL);
            }

            source.Seek(udtaPosition, SeekOrigin.Begin);
            atomSize = navigateToAtom(source, "meta");
            if (0 == atomSize)
            {
                LogDelegator.GetLogDelegate()(Log.LV_INFO, "meta atom could not be found");
                // Allow creating the 'meta' atom from scratch
                structureHelper.AddZone(udtaPosition, 0, ZONE_MP4_NOMETA);
            }
            else
            {
                if (readParams.PrepareForWriting) structureHelper.AddSize(source.Position - 8, atomSize, ZONE_MP4_ILST);
                source.Seek(4, SeekOrigin.Current); // 4-byte flags
                if (readParams.ReadTag)
                {
                    readTag(source, readParams);
                }
            }

            // Look for Xtra WMA fields (specific fields -e.g. rating- inserted by Windows instead of using standard MP4 fields)
            source.Seek(udtaPosition, SeekOrigin.Begin);
            atomSize = navigateToAtom(source, "Xtra");
            if (atomSize > 7)
            {
                if (readParams.PrepareForWriting)
                {
                    structureHelper.AddZone(source.Position - 8, (int)atomSize, Array.Empty<byte>(), ZONE_MP4_XTRA);
                }
                if (readParams.ReadTag) readXtraTag(source, readParams, atomSize - 8);
            }
        }

        private class Mp4Atom
        {
            public long AtomPosition;
            public int Size;
            public string AtomType;
            //public Range AtomTypeRange;
            public Range Data;
            public List<Mp4Atom> Children;
            public int HeaderSize;
            public int DataSize => Size - HeaderSize;
        }

        private void readTag(Stream source, int atomSize, ReadTagParams readParams)
        {
            Span<byte> buffer64 = stackalloc byte[8];
            Span<byte> buffer32 = buffer64[..4];

            //atomSize = Math.Min(atomSize, (int)(source.Length - source.Position));

            var atomPosition = source.Position;
            atomSize = (int)navigateToAtom(source, "hdlr"); // Metadata handler
            if (0 == atomSize)
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "hdlr atom could not be found; aborting read");
                return;
            }
            long hdlrPosition = source.Position - 8;
            source.Seek(4, SeekOrigin.Current); // 4-byte flags
            source.Seek(4, SeekOrigin.Current); // Quicktime type
            if (source.Read(buffer32) < 4) return;

            // mdir and mdta both represent the same kind of metadata
            if (!buffer32.SequenceEqual("mdir"u8) && !buffer32.SequenceEqual("mdta"u8))
            {
                string errMsg = "Unrecognized metadata format";
                if (buffer32.SequenceEqual("mp7t"u8))
                    errMsg = "MPEG-7 XML metadata";
                else if (buffer32.SequenceEqual("mp7b"u8))
                    errMsg = "MPEG-7 binary XML metadata";

                throw new NotSupportedException($"ATL does not support {errMsg}");
            }

            // Process ILST atom (might be after or before the HDLR atom)
            source.Seek(atomPosition, SeekOrigin.Begin);
            long iListSize = navigateToAtom(source, "ilst"); // === Metadata list
            if (0 == iListSize)
            {
                LogDelegator.GetLogDelegate()(Log.LV_WARNING, "ilst atom could not be found");
                // TODO handle the case where 'meta' exists, but not 'ilst'
                return;
            }
            structureHelper.AddZone(source.Position - 8, (int)iListSize, ILST_CORE_SIGNATURE, ZONE_MP4_ILST);

            ProcessIlstAtom(source, iListSize, atomPosition, readParams);
            return;
        }

        private void ProcessIlstAtom(Stream source, long iListSize, long atomPosition, ReadTagParams readParams)
        {
            using var block = RentedBlock<byte>.Create((int)iListSize);
            var span = block.AsSpan();

            if (source.ReadAtLeast(span, span.Length) < span.Length)
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "unable to read the metadata. aborting read.");
                return;
            }

            var spanPosition = 0;
            var atoms = ParseChildren(span, ref spanPosition, readParams, 2);
            source.Position = atomPosition + spanPosition;

            var tagEntries = new Dictionary<string, List<string>>();
            var sb = new StringBuilder();
            foreach (var atom in atoms)
            {
                if (atom.AtomType == "----")
                {
                    var meanAtom = atom.Children.FirstOrDefault(a => a.AtomType == "mean");
                    if (meanAtom is null)
                    {
                        LogDelegator.GetLogDelegate()(Log.LV_ERROR, "mean atom could not be found; aborting read");
                        return;
                    }

                    var nameAtom = atom.Children.FirstOrDefault(a => a.AtomType == "name");
                    if (nameAtom is null)
                    {
                        LogDelegator.GetLogDelegate()(Log.LV_ERROR, "name atom could not be found; aborting read");
                        return;
                    }

                    sb.Clear();
                    if (!(span[meanAtom.Data][4..].SequenceEqual("com.apple.iTunes"u8)))
                    {
                        sb.Append("----:")
                            .Append(Utils.Latin1Encoding.GetString(span[meanAtom.Data][4..]))
                            .Append(':');
                    }
                    sb.Append(Utils.Latin1Encoding.GetString(span[nameAtom.Data][4..]));
                    var key = sb.ToString();

                    var dataAtoms = atom.Children.Where(a => a.AtomType == "data");
                    var values = ParseStringDataAtoms(dataAtoms, key, span);
                    if (values.Count == 0)
                    {
                        LogDelegator.GetLogDelegate()(Log.LV_ERROR, "data atom could not be found; aborting read");
                        // return;
                    }

                    AddTagEntries(tagEntries, key, values);
                }
                else if (atom.AtomType == "covr")
                {
                    PictureInfo.PIC_TYPE picType = PictureInfo.PIC_TYPE.Generic;

                    if (readParams.ReadPictures)
                    {
                        var dataAtoms = atom.Children.Where(a => a.AtomType == "data");
                        foreach (var dataAtom in dataAtoms)
                        {
                            var picturePosition = takePicturePosition(picType);

                            var slice = span[dataAtom.Data];
                            int type = ParseAtomData(atom.AtomType, slice, out _, out var value, out var dataClass);
                            slice = slice[value];
                            if (type == 2)
                            {
                                PictureInfo picInfo = PictureInfo.fromBinaryData(slice, slice.Length, picType, getImplementedTagType(), dataClass, picturePosition);
                                tagData.Pictures.Add(picInfo);
                            }
                        }
                    }
                }
                else
                {
                    string strValue;
                    if (atom.Children is null || (atom.Children.Count == 0))
                    {
                        var type = ParseAtomData(atom.AtomType, span[atom.Data], out strValue, out _, out _);
                        AddTagEntry(tagEntries, atom.AtomType, strValue);
                    }
                    else
                    {
                        var dataAtoms = atom.Children.Where(a => a.AtomType == "data");
                        var values = ParseStringDataAtoms(dataAtoms, atom.AtomType, span);
                        if (values.Count == 0)
                        {
                            LogDelegator.GetLogDelegate()(Log.LV_ERROR, "data atom could not be found; aborting read");
                            return;
                        }

                        AddTagEntries(tagEntries, atom.AtomType, values);
                    }
                }
            }

            foreach (var entry in tagEntries)
            {
                var strVal = string.Join(Settings.InternalValueSeparator, entry.Value);
                if (strVal.Length > 0)
                {
                    SetMetaField(entry.Key, strVal, readParams.ReadAllMetaFrames);
                }
            }

            return;

            static List<string> ParseStringDataAtoms(IEnumerable<Mp4Atom> dataAtoms, string key, Span<byte> span)
            {
                var values = new List<string>();
                foreach (var dataAtom in dataAtoms)
                {
                    var slice = span[dataAtom.Data];
                    int type = ParseAtomData(key, slice, out var value, out _, out _);
                    if (type == 1)
                    {
                        values.Add(value);
                    }
                }

                return values;
            }

            static void AddTagEntries(Dictionary<string, List<string>> dictionary, string key, List<string> values)
            {
                ref var tagValues = ref CollectionsMarshal.GetValueRefOrAddDefault(dictionary, key, out var exists);
                if (!exists)
                    tagValues = new List<string>();
                tagValues.AddRange(values);
            }
            static void AddTagEntry(Dictionary<string, List<string>> dictionary, string key, string value)
            {
                ref var tagValues = ref CollectionsMarshal.GetValueRefOrAddDefault(dictionary, key, out var exists);
                if (!exists)
                    tagValues = new List<string>();
                tagValues.Add(value);
            }
        }

        // returns 0 - unknown, 1 - string, 2 - dataRange
        private static int ParseAtomData(string key, Span<byte> span, out string strValue, out Range dataRange, out byte flags)
        {
            strValue = null;
            dataRange = default;
            flags = 0xFF;

            if (span.Length < 8)
                return 0;

            var offset = 0;
            var version = span[offset++];
            offset += 2;
            flags = span[offset++];

            offset += 4;

            var slice = span[offset..];

            // TODO move this up the call chain
            addFrameClass(key, flags);

            switch (flags)
            {
                case 13 or 14: // JPEG, PNG, GIF deprecated
                {
                    dataRange = new Range(offset, span.Length);
                    return 2;
                }
                case 1 or 9 or 10 or 15 or 25 or 4:
                {
                    strValue = Encoding.UTF8.GetString(slice);
                    return 1;
                }
                case 2:
                {
                    strValue = Encoding.BigEndianUnicode.GetString(slice);
                    return 1;
                }
                case 5:
                {
                    strValue = Encoding.Unicode.GetString(slice);
                    return 1;
                }
                case 21:
                {
                    int value = span.ReadInt32BigEndian(ref offset, slice.Length);
                    strValue = value.ToString();
                    return 1;
                }
                case 22:
                {
                    uint value = span.ReadUInt32BigEndian(ref offset, slice.Length);
                    strValue = value.ToString();
                    return 1;
                }
                case 0:
                {
                    if (key is "trkn" or "disk")
                    {
                        offset += 2;
                        var num = span.ReadUInt16BigEndian(ref offset);
                        var tot = (offset <= span.Length)
                            ? span.ReadUInt16BigEndian(ref offset)
                            : -1;
                        strValue = (tot == -1) ? num.ToString() : $"{num}/{tot}";
                        return 1;
                    }
                    if (key is "gnre")
                    {
                        var gnre = span[offset + 1];
                        strValue = (gnre < ID3v1.MAX_MUSIC_GENRES)
                            ? ID3v1.MusicGenre[gnre - 1]
                            : "";
                        return 1;
                    }
                    if (key is "covr")
                    {
                        dataRange = new Range(offset, span.Length);
                        return 2;
                    }

                    break;
                }
                default:
                    return 0;
            }

            return 0;
        }

        private List<Mp4Atom> ParseChildren(scoped Span<byte> span, ref int spanPosition, ReadTagParams readParams, int depth)
        {
            var mp4Atoms = new List<Mp4Atom>();
            while (span.Length > 0)
            {
                var atom = ParseAtom(span, spanPosition, readParams, depth - 1);
                if (atom is null)
                    break;

                mp4Atoms.Add(atom);
                spanPosition += atom.Size;
                span = span.Slice(atom.Size);
            }

            return mp4Atoms;
        }

        private Mp4Atom ParseAtom(Span<byte> span, int spanPosition, ReadTagParams readParams, int depth)
        {
            if (span.Length < 8)
                return null;

            var offset = 0;
            var atomPosition = spanPosition;
            long atomSize = span.ReadInt32BigEndian(ref offset);
            var atomType = span.ReadString(4, ref offset, Utils.Latin1Encoding);

            if (atomSize > span.Length)
                return null;

            if (atomSize == 0)
            {
                // we should not be here
                atomSize = span.Length - offset;
            }
            else if (atomSize == 1)
            {
                atomSize = span.ReadInt64BigEndian(ref offset);
            }

            var atom = new Mp4Atom
            {
                AtomType = atomType,
                AtomPosition = atomPosition,
                Size = (int)atomSize,
                HeaderSize = offset,
            };

            spanPosition += offset;
            if (depth > 0)
            {
                var slice = span.Slice(offset, atom.DataSize);
                atom.Children = ParseChildren(slice, ref spanPosition, readParams, depth - 1);
            }
            else
            {
                atom.Data = new Range((int)spanPosition, (int)(spanPosition + atom.DataSize));
            }

            return atom;
        }

        private void readTag(Stream source, ReadTagParams readParams)
        {
            byte[] data = new byte[8];
            var atomPosition = source.Position;

            // Process HDLR atom
            var atomSize = navigateToAtom(source, "hdlr"); // Metadata handler
            if (0 == atomSize)
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "hdlr atom could not be found; aborting read");
                return;
            }
            long hdlrPosition = source.Position - 8;
            source.Seek(4, SeekOrigin.Current); // 4-byte flags
            source.Seek(4, SeekOrigin.Current); // Quicktime type
            if (source.Read(data, 0, 4) < 4) return;
            string strData = Utils.Latin1Encoding.GetString(data, 0, 4); // Meta data type

            // mdir and mdta both represent the same kind of metadata
            if (!strData.Equals("mdir") && !strData.Equals("mdta"))
            {
                string errMsg = "ATL does not support ";
                if (strData.Equals("mp7t")) errMsg += "MPEG-7 XML metadata";
                else if (strData.Equals("mp7b")) errMsg += "MPEG-7 binary XML metadata";
                else errMsg = "Unrecognized metadata format";

                throw new NotSupportedException(errMsg);
            }

            // Process ILST atom (might be after or before the HDLR atom)
            source.Seek(atomPosition, SeekOrigin.Begin);
            long iListSize = navigateToAtom(source, "ilst"); // === Metadata list
            if (0 == iListSize)
            {
                LogDelegator.GetLogDelegate()(Log.LV_WARNING, "ilst atom could not be found");
                // TODO handle the case where 'meta' exists, but not 'ilst'
                return;
            }
            structureHelper.AddZone(source.Position - 8, (int)iListSize, ILST_CORE_SIGNATURE, ZONE_MP4_ILST);

            // the ilst is small enough to read into memory
            if (iListSize <= RentedBlock<byte>.LARGE_BLOCK_SIZE)
            {
                ProcessIlstAtom(source, iListSize, source.Position, readParams);
                return;
            }

            // Core minimal size
            if (8 == Size) return;

            StringBuilder atomHeaderBuilder = new StringBuilder();
            // Browse all metadata
            long iListPosition = 0;
            List<string> values = [];
            string atomHeader = "";

            while (iListPosition < iListSize - 8)
            {
                atomHeaderBuilder.Clear();
                atomPosition = source.Position;
                if (source.Read(data, 0, 4) < 4) return;
                atomSize = BinaryPrimitives.ReadUInt32BigEndian(data);
                if (source.Read(data, 0, 4) < 4) return;
                string rawAtomHeader = Utils.Latin1Encoding.GetString(data, 0, 4);
                if (atomSize < 8)
                {
                    LogDelegator.GetLogDelegate()(Log.LV_WARNING, "atom " + rawAtomHeader + " has an invalid size; aborting read");
                    return;
                }
                atomHeaderBuilder.Append(rawAtomHeader);

                uint metadataSize;
                if ("----".Equals(atomHeaderBuilder.ToString())) // Custom text metadata
                {
                    metadataSize = navigateToAtom(source, "mean"); // "issuer" of the field
                    if (0 == metadataSize)
                    {
                        LogDelegator.GetLogDelegate()(Log.LV_ERROR, "mean atom could not be found; aborting read");
                        return;
                    }
                    source.Seek(4, SeekOrigin.Current); // 4-byte flags
                    int dataSize = (int)metadataSize - 8 - 4;
                    if (!Utils.CheckAlloc(dataSize, source)) return;
                    byte[] localData = new byte[dataSize];
                    if (source.Read(localData, 0, dataSize) < dataSize) return;
                    string nmeSpace = Utils.Latin1Encoding.GetString(localData);

                    // Only add namespace to the atom name if it's different than the default namespace
                    if (!nmeSpace.Equals(DEFAULT_NAMESPACE, StringComparison.OrdinalIgnoreCase))
                        atomHeaderBuilder.Append(':').Append(nmeSpace).Append(':');
                    else atomHeaderBuilder.Clear();

                    metadataSize = navigateToAtom(source, "name"); // field type
                    if (0 == metadataSize)
                    {
                        LogDelegator.GetLogDelegate()(Log.LV_ERROR, "name atom could not be found; aborting read");
                        return;
                    }
                    source.Seek(4, SeekOrigin.Current); // 4-byte flags
                    dataSize = (int)metadataSize - 8 - 4;
                    if (!Utils.CheckAlloc(dataSize, source)) return;
                    localData = new byte[dataSize];
                    if (source.Read(localData, 0, dataSize) < dataSize) return;
                    atomHeaderBuilder.Append(Utils.Latin1Encoding.GetString(localData));
                }
                var newAtomHeader = atomHeaderBuilder.ToString();
                if (atomHeader.Length > 0 && newAtomHeader != atomHeader)
                {
                    var strVal = string.Join(Settings.InternalValueSeparator, values);
                    if (strVal.Length > 0) SetMetaField(atomHeader, strVal, readParams.ReadAllMetaFrames);
                    values.Clear();
                }
                atomHeader = newAtomHeader;

                // Some files have parasite 'hdlr' single atoms here; ATL should skip them
                if (atomHeader == "hdlr") continue;

                // Having a 'data' header here means we're still on the same field, with a 2nd value
                // (e.g. multiple embedded pictures)
                if (!"data".Equals(atomHeader))
                {
                    metadataSize = navigateToAtom(source, "data");
                    if (0 == metadataSize)
                    {
                        LogDelegator.GetLogDelegate()(Log.LV_WARNING, "data atom could not be found; skipping atom " + rawAtomHeader + " / field " + atomHeader);
                        source.Seek(atomPosition + atomSize, SeekOrigin.Begin);
                        iListPosition += atomSize;
                        continue;
                    }
                    atomPosition = source.Position - 8;
                }
                else
                {
                    metadataSize = atomSize;
                }

                // We're only looking for the last byte of the flag
                source.Seek(3, SeekOrigin.Current);
                var dataClass = source.ReadByte();

                // 4-byte NULL space
                source.Seek(4, SeekOrigin.Current);

                addFrameClass(atomHeader, (byte)dataClass);

                if (1 == dataClass) // UTF-8 Text
                {
                    uint strSize = metadataSize;
                    long lastLocation;
                    var currentData = new List<string>();

                    do
                    {
                        int dataSize = Math.Max(0, (int)strSize - 16);
                        if (dataSize > 0)
                        {
                            if (!Utils.CheckAlloc(dataSize, source)) return;
                            byte[] localData = new byte[dataSize];
                            if (source.Read(localData, 0, dataSize) < dataSize) return;
                            strData = Encoding.UTF8.GetString(localData);
                            currentData.Add(strData);
                        }

                        // Look for multiple values
                        lastLocation = source.Position;
                        strSize = navigateToAtom(source, "data");
                        if (strSize > 0)
                        {
                            source.Seek(8, SeekOrigin.Current);
                            metadataSize += strSize;
                        }
                    } while (strSize > 0);
                    source.Seek(lastLocation, SeekOrigin.Begin);
                    strData = string.Join(Settings.InternalValueSeparator, currentData);
                    values.Add(strData);
                }
                else if (21 == dataClass) // int8-16-24-32
                {
                    int intData;
                    uint fieldSize = metadataSize - 16;
                    if (fieldSize > 3)
                    {
                        if (source.Read(data, 0, 4) < 4) return;
                        intData = BinaryPrimitives.ReadInt32BigEndian(data);
                    }
                    else if (fieldSize > 2)
                    {
                        if (source.Read(data, 0, 3) < 3) return;
                        intData = StreamUtils.DecodeBEInt24(data);
                    }
                    else if (fieldSize > 1)
                    {
                        if (source.Read(data, 0, 2) < 2) return;
                        intData = BinaryPrimitives.ReadInt16BigEndian(data);
                    }
                    else intData = source.ReadByte();
                    values.Add(intData.ToString());
                }
                else
                {
                    uint uIntData;
                    if (22 == dataClass) // uint8-16-24-32
                    {
                        uint fieldSize = metadataSize - 16;
                        if (fieldSize > 3)
                        {
                            if (source.Read(data, 0, 4) < 4) return;
                            uIntData = BinaryPrimitives.ReadUInt32BigEndian(data);
                        }
                        else if (fieldSize > 2)
                        {
                            if (source.Read(data, 0, 3) < 3) return;
                            uIntData = SpanUtils.DecodeBEUInt24(data);
                        }
                        else if (fieldSize > 1)
                        {
                            if (source.Read(data, 0, 2) < 2) return;
                            uIntData = BinaryPrimitives.ReadUInt16BigEndian(data);
                        }
                        else uIntData = (uint)source.ReadByte();
                        values.Add(uIntData.ToString());
                    }
                    else if (13 == dataClass || 14 == dataClass || (0 == dataClass && "covr".Equals(atomHeader))) // Picture
                    {
                        PictureInfo.PIC_TYPE picType = PictureInfo.PIC_TYPE.Generic; // TODO - to check : this seems to prevent ATL from detecting multiple images from the same type, as for a file with two "Front Cover" images; only one image will be detected

                        uint pictureSize = metadataSize;
                        long lastLocation;

                        do
                        {
                            var picturePosition = takePicturePosition(picType);

                            int dataSize = Math.Max(0, (int)pictureSize - 16);
                            if (readParams.ReadPictures)
                            {
                                PictureInfo picInfo = PictureInfo.fromBinaryData(source, dataSize, picType, getImplementedTagType(), dataClass, picturePosition);
                                tagData.Pictures.Add(picInfo);
                            }
                            else
                            {
                                source.Seek(dataSize, SeekOrigin.Current);
                            }

                            // Look for other pictures within 'covr'
                            lastLocation = source.Position;
                            pictureSize = navigateToAtom(source, "data");
                            if (pictureSize > 0)
                            {
                                // We're only looking for the last byte of the flag
                                source.Seek(3, SeekOrigin.Current);
                                dataClass = source.ReadByte();
                                source.Seek(4, SeekOrigin.Current); // 4-byte NULL space

                                metadataSize += pictureSize;
                            }
                        } while (pictureSize > 0);
                        source.Seek(lastLocation, SeekOrigin.Begin);
                    }
                    else if (0 == dataClass) // Special cases : gnre, trkn, disk
                    {
                        if ("trkn".Equals(atomHeader) || "disk".Equals(atomHeader))
                        {
                            source.Seek(2, SeekOrigin.Current);
                            if (source.Read(data, 0, 2) < 2) return;
                            ushort number = BinaryPrimitives.ReadUInt16BigEndian(data); // Current track/disc number
                            if (source.Read(data, 0, 2) < 2) return;
                            ushort total = BinaryPrimitives.ReadUInt16BigEndian(data); // Total number of tracks/discs
                            values.Add(number.ToString() + "/" + total.ToString());
                        }
                        else if ("gnre".Equals(atomHeader)) // ©gen is a text field and doesn't belong here
                        {
                            if (source.Read(data, 0, 2) < 2) return;
                            uIntData = BinaryPrimitives.ReadUInt16BigEndian(data);

                            strData = "";
                            if (uIntData < ID3v1.MAX_MUSIC_GENRES) strData = ID3v1.MusicGenre[uIntData - 1];
                            values.Add(strData);
                        }
                        // else - Other unhandled cases ?
                    }
                }
                // else - Other unhandled cases ?

                source.Seek(atomPosition + metadataSize, SeekOrigin.Begin);
                iListPosition += atomSize;
            } // While

            if (values.Count > 0)
            {
                var strVal = string.Join(Settings.InternalValueSeparator, values);
                SetMetaField(atomHeader, strVal, readParams.ReadAllMetaFrames);
            }
        }

        /**
         * Read WMA fields located behind the 'Xtra' atom
         * NB : Called _after_ reading standard MP4 tag
         */
        private void readXtraTag(Stream source, ReadTagParams readParams, long atomDataSize)
        {
            IList<KeyValuePair<string, string>> wmaFields = WMAHelper.ReadFields(source, atomDataSize);
            foreach (KeyValuePair<string, string> field in wmaFields)
                setXtraField(field.Key, field.Value, readParams.ReadAllMetaFrames || readParams.PrepareForWriting);
        }

        /**
         * Set a WMA field
         */
        private void setXtraField(string ID, string data, bool readAllMetaFrames)
        {
            // Finds the ATL field identifier
            Field supportedMetaID = WMAHelper.getAtlCodeForFrame(ID);

            // Hack to format popularity tag with MP4's convention rather than the ASF convention that Xtra uses
            // so that it is parsed properly by MetaDataIO's default mechanisms
            if (Field.RATING == supportedMetaID)
            {
                double? popularity = TrackUtils.DecodePopularity(data, RC_ASF);
                if (popularity.HasValue) data = TrackUtils.EncodePopularity(popularity.Value * 5, ratingConvention) + "";
                else return;
            }

            // If ID has been mapped with an 'classic' ATL field, store it in the dedicated place...
            if (supportedMetaID != Field.NO_FIELD && !tagData.hasKey(supportedMetaID))
            {
                setMetaField(supportedMetaID, data);
            }

            if (!readAllMetaFrames || ID.Length <= 0) return; // Store it in the additional fields Dictionary

            MetaFieldInfo fieldInfo = new MetaFieldInfo(getImplementedTagType(), ID, data, 0, "", "");
            tagData.AdditionalFields.Remove(fieldInfo);
            tagData.AdditionalFields.Add(fieldInfo);
        }

        private static Uuid readUuid(Stream source)
        {
            Uuid result = new Uuid
            {
                size = navigateToAtom(source, "uuid"),
                position = source.Position - 8
            };
            if (result.size >= 16 + 8)
            {
                Span<byte> key = stackalloc byte[16];
                if (source.Read(key) < key.Length) return result;
                
                // Convert key to hex value
                result.key = Convert.ToHexString(key);

                // Read remaining data as UTF-8 string
                long dataSize = result.size - 8 - 16;
                if (dataSize > 0)
                {
                    if (!Utils.CheckAlloc(dataSize, source)) return result;
                    Span<byte> data = new byte[dataSize];
                    if (source.Read(data) < dataSize) return result;
                    result.value = Encoding.UTF8.GetString(data);
                }
            }
            return result;
        }

        /// <summary>
        /// Look for the atom segment starting with the given key, at the current atom level
        /// Returns with Source positioned right after the atom header, on the 1st byte of data
        ///
        /// Warning : stream must be positioned at the end of a previous atom before being called
        /// </summary>
        /// <param name="source">Source to read from</param>
        /// <param name="atomKey">Atom key to look for (e.g. "udta")</param>
        /// <returns>If atom found : raw size of the atom (including the already-read 8-byte header);
        /// If atom not found : 0</returns>
        private static uint navigateToAtom(Stream source, string atomKey)
        {
            return navigateToAtomSize(source, atomKey).Item1;
        }

        /// <summary>
        /// Look for the atom segment starting with the given key, at the current atom level
        /// Returns with Source positioned right after the atom header, on the 1st byte of data
        ///
        /// Warning : stream must be positioned at the end of a previous atom before being called
        /// </summary>
        /// <param name="source">Source to read from</param>
        /// <param name="atomKey">Atom key to look for (e.g. "udta")</param>
        /// <returns>
        ///  - Item1 : If atom found : raw size of the atom (including the already-read 8 or 16-byte header);
        ///  If atom not found : 0
        ///  - Item2 : Size of the atom header (may vary if using the 64-bit variant)
        /// </returns>
        private static Tuple<uint, int> navigateToAtomSize(Stream source, string atomKey)
        {
            long atomSize = 0;
            string atomHeader;
            bool first = true;
            int iterations = 0;
            int atomHeaderSize = 8;

            Span<byte> data64 = stackalloc byte[8];
            var data32 = data64[..4];

            do
            {
                if (!first) source.Seek(atomSize - atomHeaderSize, SeekOrigin.Current);
                atomHeaderSize = 8; // Default variant where size takes up 32-bit
                if (source.Read(data32) < 4) return new Tuple<uint, int>(0, atomHeaderSize);
                atomSize = BinaryPrimitives.ReadUInt32BigEndian(data32);
                if (source.Read(data32) < 4) return new Tuple<uint, int>(0, atomHeaderSize);
                atomHeader = Utils.Latin1Encoding.GetString(data32);
                if (1 == atomSize) // 64-bit size variant
                {
                    atomHeaderSize += 8;
                    if (source.Read(data64) < 8) return new Tuple<uint, int>(0, atomHeaderSize);
                    atomSize = BinaryPrimitives.ReadInt64BigEndian(data64);
                }

                if (first) first = false;
                // MDAT atoms don't count towards iterations as there can me _many_ of them on certain files
                if (!atomHeader.Equals("mdat", StringComparison.OrdinalIgnoreCase)) iterations++;
                if (iterations > 100) return new Tuple<uint, int>(0, atomHeaderSize);
            } while (!atomKey.Equals(atomHeader) && source.Position + atomSize - atomHeaderSize < source.Length);

            if (source.Position + atomSize - atomHeaderSize > source.Length)
            {
                // atom found, but its declared size goes beyond file size
                if (atomKey.Equals(atomHeader))
                {
                    uint actualSize = (uint)(source.Length - source.Position + atomHeaderSize);
                    LogDelegator.GetLogDelegate()(Log.LV_WARNING, "atom " + atomKey + " has been declared with an incorrect size; using its actual size (" + actualSize + " bytes)");
                    return new Tuple<uint, int>(actualSize, atomHeaderSize);
                }
                // atom not found
                return new Tuple<uint, int>(0, atomHeaderSize);
            }

            var result = atomKey.Equals(atomHeader) ? (uint)atomSize : 0;
            return new Tuple<uint, int>(result, atomHeaderSize);
        }


        // Read data from file
        public bool Read(Stream source, AudioDataManager.SizeInfo sizeNfo, ReadTagParams readParams)
        {
            this.sizeInfo = sizeNfo;

            return read(source, readParams) != IMetaDataIO.ReadStatus.KO;
        }

        protected override IMetaDataIO.ReadStatus read(Stream source, ReadTagParams readParams)
        {
            ArgumentNullException.ThrowIfNull(readParams);

            resetData();
            // ID3v2 isn't supported but some files can contain it anyway (illegal tagging)
            source.Seek(sizeInfo.ID3v2Size, SeekOrigin.Begin);

            if (recognizeHeaderType(source)) return readMP4(source, readParams);
            else
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "unknown header type");
                return IMetaDataIO.ReadStatus.KO;
            }
        }

        /// <inheritdoc/>
        protected override void preprocessWrite(TagData dataToWrite)
        {
            // Scan AdditionalData for the need to create the Xtra zone
            foreach (MetaFieldInfo info in dataToWrite.AdditionalFields)
            {
                // Belongs to the XTRA zone + parent UDTA atom has been located => OK
                if (info.NativeFieldCode.StartsWith("WM/", StringComparison.OrdinalIgnoreCase) && udtaOffset > 0)
                {
                    // Allow creating the 'xtra' atom / zone from scratch
                    structureHelper.AddZone(udtaOffset, 0, ZONE_MP4_XTRA);
                    break;
                }
            }

            // Chapter picture-related QA checks specific to MP4/M4A
            if (dataToWrite.Chapters != null && anyWithPicture(dataToWrite.Chapters) && dataToWrite.Chapters[0].StartTime > 0)
            {
                LogDelegator.GetLogDelegate()(Log.LV_WARNING, "First chapter start time is > 0:00 - that might cause chapter picture display issues on some players such as VLC.");
            }
        }

        /// <inheritdoc/>
        protected override void postprocessWrite(Stream s)
        {
            int maxTrack = maxTrackId;
            if (Chapters.Count > 0)
            {
                var zones = structureHelper.Zones;
                if (zones.Any(z => z.Name == ZONE_MP4_QT_CHAP_PIC_TRAK && z.Size > 0)) maxTrack = Math.Max(maxTrack, qtChapterPictureTrackId);
                if (zones.Any(z => z.Name == ZONE_MP4_QT_CHAP_TXT_TRAK && z.Size > 0)) maxTrack = Math.Max(maxTrack, qtChapterTextTrackId);
            }
            s.Seek(structureHelper.getCorrectedOffset(trackCounterPosition), SeekOrigin.Begin);
            s.Write(StreamUtils.EncodeBEUInt32((uint)maxTrack + 1));
        }

        protected override int write(TagData tag, Stream s, string zone, WriteTagParams writeParams)
        {
            using BinaryWriter w = new BinaryWriter(s, Encoding.UTF8, true);
            return write(tag, w, zone, writeParams.Params);
        }

        private int write(TagData tag, BinaryWriter w, string zone, ReadWriteOptions parameters)
        {
            int result = 0;

            if (zone.StartsWith(ZONE_MP4_NOUDTA)) // Create an UDTA atom from scratch
            {
                // Keep position in mind to calculate final size and come back here to write it
                long udtaSizePos = w.BaseStream.Position;
                w.Write(0);
                w.Write("udta"u8);

                result = writeMeta(tag, w, parameters);

                // Record final size of tag into "tag size" fields of header
                long finalTagPos = w.BaseStream.Position;

                w.BaseStream.Seek(udtaSizePos, SeekOrigin.Begin);
                w.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(finalTagPos - udtaSizePos)));

            }
            else if (zone.StartsWith(ZONE_MP4_NOMETA)) // Create a META atom from scratch
            {
                result = writeMeta(tag, w, parameters);
            }
            else if (zone.StartsWith(ZONE_MP4_ILST)) // Edit an existing ILST atom
            {
                // Keep position in mind to calculate final size and come back here to write it
                var tagSizePos = w.BaseStream.Position;
                w.Write(ILST_CORE_SIGNATURE);

                result = writeFrames(tag, w, parameters);

                // Record final size of tag into "tag size" field of header
                long finalTagPos = w.BaseStream.Position;
                w.BaseStream.Seek(tagSizePos, SeekOrigin.Begin);
                w.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(finalTagPos - tagSizePos)));
                w.BaseStream.Seek(finalTagPos, SeekOrigin.Begin);
            }
            else if (zone.StartsWith(ZONE_MP4_CHPL)) // Nero chapters
            {
                result = writeNeroChapters(w, tag.Chapters, parameters.MP4_capNeroChapters);
            }
            else if (zone.StartsWith(ZONE_MP4_XTRA)) // Extra WMA-like fields written by Windows
            {
                result = writeXtraFrames(tag, w);
            }
            else if (PADDING_ZONE_NAME.Equals(zone)) // Padding
            {
                long paddingSizeToWrite;
                if (tag.PaddingSize > -1) paddingSizeToWrite = tag.PaddingSize;
                else paddingSizeToWrite = TrackUtils.ComputePaddingSize(initialPaddingOffset,
                    initialPaddingSize,
                    structureHelper.GetZone(zone).Offset - structureHelper.getCorrectedOffset(zone),
                    parameters);

                if (paddingSizeToWrite > 0)
                {
                    // Placeholder; size is written by FileStructureHelper
                    w.Write(0);
                    w.Write("free"u8);
                    for (int i = 0; i < paddingSizeToWrite - 8; i++) w.Write((byte)0);
                    result = 1;
                }
            }
            else if (zone.StartsWith(ZONE_MP4_QT_CHAP_NOTREF)) // Write a new tref atom for quicktime chapters
            {
                result = writeQTChaptersTref(w, qtChapterTextTrackId, qtChapterPictureTrackId, tag.Chapters);
            }
            else if (zone.StartsWith(ZONE_MP4_QT_CHAP_CHAP)) // Reference to Quicktime chapter track from an audio/video track
            {
                result = writeQTChaptersChap(w, qtChapterTextTrackId, qtChapterPictureTrackId, tag.Chapters);
            }
            else if (zone.StartsWith(ZONE_MP4_QT_CHAP_TXT_TRAK)) // Quicktime chapter text track
            {
                if (zone.Equals(ZONE_MP4_QT_CHAP_TXT_TRAK)) // Text track ATL supports -> can be edited
                    result = writeQTChaptersTrack(w, qtChapterTextTrackId, tag.Chapters, globalTimeScale, Convert.ToUInt32(calculatedDurationMs), true);
                else return 1; // Other text track ATL doesn't support; needs to appear active
            }
            else if (zone.StartsWith(ZONE_MP4_QT_CHAP_PIC_TRAK)) // Quicktime chapter picture track
            {
                result = writeQTChaptersTrack(w, qtChapterPictureTrackId, tag.Chapters, globalTimeScale, Convert.ToUInt32(calculatedDurationMs), false);
            }
            else if (zone.StartsWith(ZONE_MP4_QT_CHAP_MDAT)) // Quicktime chapter data (text and picture data)
            {
                result = writeQTChaptersData(w, tag.Chapters);
            }
            else if (zone.StartsWith(UUID_PREFIX)) // Existing UUID atoms
            {
                result = writeUuidFrame(tag, zone[5..], w, customNamespaces, parameters);
            }
            else if (zone.StartsWith(ZONE_MP4_ADDITIONAL_UUIDS)) // Extra UUID atoms
            {
                result = writeUuidFrames(tag, w, parameters);
            }
            else if (zone.StartsWith(ZONE_MP4_PHYSICAL_CHUNK)) // Audio chunks
            {
                result = 1; // Needs to appear active in case their headers need to be rewritten (e.g. chunk enlarged somewhere -> all physical chunks are X bytes ahead of their initial position)
            }

            return result;
        }

        private int writeMeta(TagData tag, BinaryWriter w, ReadWriteOptions parameters)
        {
            // Keep position in mind to calculate final size and come back here to write it
            long metaSizePos = w.BaseStream.Position;
            w.Write(0);
            w.Write("meta"u8);
            w.Write(0); // version and flags

            // Handler
            long hdlrPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("hdlr"u8);
            w.Write(0); // version and flags
            w.Write(0); // quicktime type
            w.Write("mdir"u8); // quicktime subtype = "APPLE meta data iTunes reader"
            w.Write("appl"u8); // manufacturer
            w.Write(0); // component flags
            w.Write(0); // component flags mask
            w.Write("Metadata (ilst) handler\0"u8); // component name

            long ilstSizePos = w.BaseStream.Position;
            w.BaseStream.Seek(hdlrPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(ilstSizePos - hdlrPos)));

            w.BaseStream.Seek(ilstSizePos, SeekOrigin.Begin);
            w.Write(ILST_CORE_SIGNATURE);

            int result = writeFrames(tag, w, parameters);

            // Record final size of tag into "tag size" fields of header
            long finalTagPos = w.BaseStream.Position;

            w.BaseStream.Seek(metaSizePos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(finalTagPos - metaSizePos)));

            w.BaseStream.Seek(ilstSizePos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(finalTagPos - ilstSizePos)));

            w.BaseStream.Seek(finalTagPos, SeekOrigin.Begin);

            return result;
        }

        private int writeFrames(TagData tag, BinaryWriter w, ReadWriteOptions parameters)
        {
            int counter = 0;
            // Keep these in memory to prevent setting them twice using AdditionalFields
            var writtenFieldCodes = new HashSet<string>();

            IDictionary<Field, string> map = tag.ToStringMap();

            // Supported textual fields
            foreach (Field frameType in map.Keys)
            {
                foreach (string code in frameMapping_mp4.Keys)
                {
                    if (frameType == frameMapping_mp4[code])
                    {
                        if (map[frameType].Length > 0) // No frame with empty value
                        {
                            string value = formatBeforeWriting(frameType, tag, map, parameters);

                            writeTextFrame(w, code, value);
                            writtenFieldCodes.Add(code.ToUpperInvariant());
                            counter++;
                        }
                        break;
                    }
                }
            }

            // Other textual fields
            foreach (MetaFieldInfo fieldInfo in tag.AdditionalFields.Where(isMetaFieldWritable))
            {
                if (fieldInfo.NativeFieldCode.StartsWith(UUID_PREFIX)
                    || fieldInfo.NativeFieldCode.StartsWith("xmp.")
                    || writtenFieldCodes.Contains(fieldInfo.NativeFieldCode.ToUpperInvariant())) continue;

                writeTextFrame(w, fieldInfo.NativeFieldCode, FormatBeforeWriting(fieldInfo.Value, parameters.AutoFormatAdditionalDates));
                counter++;
            }

            // Picture fields
            bool firstPic = true;
            bool hasPic = false;
            long picHeaderPos = 0;
            foreach (PictureInfo picInfo in tag.Pictures.Where(isPictureWritable))
            {
                hasPic = true;
                if (firstPic)
                {
                    // If multiples pictures are embedded, the 'covr' atom is not repeated; the 'data' atom is
                    picHeaderPos = w.BaseStream.Position;
                    w.Write(0); // Frame size placeholder to be rewritten in a few lines
                    w.Write("covr"u8);
                    firstPic = false;
                }

                writePictureFrame(w, picInfo.PictureData, picInfo.NativeFormat);
                counter++;
            }
            if (hasPic)
            {
                long finalPos = w.BaseStream.Position;
                w.BaseStream.Seek(picHeaderPos, SeekOrigin.Begin);
                w.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(finalPos - picHeaderPos)));
                w.BaseStream.Seek(finalPos, SeekOrigin.Begin);
            }

            return counter;
        }

        private void writeTextFrame(BinaryWriter writer, string frameCode, string text)
        {
            const int frameFlags = 0;
            long finalFramePos = 0;

            // == METADATA HEADER ==
            var frameSizePos1 = writer.BaseStream.Position;
            writer.Write(0); // Frame size placeholder to be rewritten in a few lines

            if (!frameCode.StartsWith("WM/", StringComparison.OrdinalIgnoreCase))
            {
                // Non-Microsoft custom metadata
                if (frameCode.Length != FieldCodeFixedLength)
                {
                    // Custom namespaces are read as "----:namespace:field"
                    string[] frameCodeComponents = (frameCode.StartsWith("----:") ? frameCode[5..] : frameCode).Split(':', 2);
                    string nmespace = DEFAULT_NAMESPACE;
                    if (2 == frameCodeComponents.Length && !frameCodeComponents[0].StartsWith("--")) nmespace = frameCodeComponents[0];
                    string fieldCode = frameCodeComponents[^1];

                    writer.Write("----"u8);

                    writer.Write(StreamUtils.EncodeBEInt32(nmespace.Length + 4 + 4 + 4));
                    writer.Write("mean"u8);
                    writer.Write(frameFlags);
                    writer.Write(Utils.Latin1Encoding.GetBytes(nmespace));

                    writer.Write(StreamUtils.EncodeBEInt32(fieldCode.Length + 4 + 4 + 4));
                    writer.Write("name"u8);
                    writer.Write(frameFlags);
                    writer.Write(Utils.Latin1Encoding.GetBytes(fieldCode));
                }
                else // Standard-looking metadata
                {
                    writer.Write(Utils.Latin1Encoding.GetBytes(frameCode));
                }
            }

            // == METADATA VALUE ==
            var frameSizePos2 = writer.BaseStream.Position;
            writer.Write(0); // Frame size placeholder to be rewritten in a few lines
            writer.Write("data"u8);

            int frameClass = 1;
            if (frameClasses_mp4.TryGetValue(frameCode, out var value1)) frameClass = value1;

            writer.Write(StreamUtils.EncodeBEInt32(frameClass));
            writer.Write(frameFlags);

            switch (frameClass)
            {
                // Special cases : gnre, trkn, disk
                case 0:
                    {
                        byte[] int16data;
                        switch (frameCode)
                        {
                            case "trkn":
                            case "disk":
                                {
                                    int16data = new byte[] { 0, 0 };
                                    writer.Write(int16data);
                                    int16data = StreamUtils.EncodeBEUInt16(TrackUtils.ExtractTrackNumber(text));
                                    writer.Write(int16data);
                                    int16data = StreamUtils.EncodeBEUInt16(TrackUtils.ExtractTrackTotal(text));
                                    writer.Write(int16data);
                                    if (frameCode.Equals("trkn")) writer.Write(int16data); // trkn field always has two more bytes than disk field....
                                    break;
                                }
                            case "gnre":
                                int16data = StreamUtils.EncodeBEUInt16(Convert.ToUInt16(text));
                                writer.Write(int16data);
                                break;
                        }

                        break;
                    }
                // UTF-8 text
                case 1:
                    {
                        string[] values = text.Split(Settings.InternalValueSeparator);
                        var first = true;
                        // Handle multiple values = repeat the 'data' atom
                        foreach (string value in values)
                        {
                            if (0 == value.Length) continue;
                            if (first) first = false;
                            else
                            {
                                finalFramePos = writer.BaseStream.Position;
                                writer.BaseStream.Seek(frameSizePos2, SeekOrigin.Begin);
                                writer.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(finalFramePos - frameSizePos2)));
                                writer.BaseStream.Seek(finalFramePos, SeekOrigin.Begin);

                                frameSizePos2 = writer.BaseStream.Position;
                                writer.Write(0); // Frame size placeholder to be rewritten in a few lines
                                writer.Write("data"u8);
                                writer.Write(StreamUtils.EncodeBEInt32(frameClass));
                                writer.Write(frameFlags);
                            }
                            writer.Write(Encoding.UTF8.GetBytes(value));
                        }

                        break;
                    }
                // int8-16-24-32, depending on the value
                case 21 when !Utils.IsNumeric(text, true):
                    LogDelegator.GetLogDelegate()(Log.LV_WARNING, "value " + text + " could not be converted to integer; ignoring");
                    writer.Write(0);
                    break;
                case 21:
                    {
                        int value = Convert.ToInt32(text);
                        switch (value)
                        {
                            case > short.MaxValue:
                            case < short.MinValue:
                                writer.Write(StreamUtils.EncodeBEInt32(value));
                                break;
                            // use int32 instead of int24 because Convert.ToInt24 doesn't exist
                            case > 127:
                            case < -127:
                                writer.Write(StreamUtils.EncodeBEInt16(Convert.ToInt16(text)));
                                break;
                            default:
                                writer.Write(Convert.ToByte(text));
                                break;
                        }
                        break;
                    }
                // uint8-16-24-32, depending on the value
                case 22 when !Utils.IsNumeric(text, true, false):
                    LogDelegator.GetLogDelegate()(Log.LV_WARNING, "value " + text + " could not be converted to unsigned integer; ignoring");
                    writer.Write(0);
                    break;
                case 22:
                    {
                        uint value = Convert.ToUInt32(text);
                        switch (value)
                        {
                            case > 0xffff:
                                writer.Write(StreamUtils.EncodeBEUInt32(value));
                                break;
                            // use int32 instead of int24 because Convert.ToUInt24 doesn't exist
                            case > 0xff:
                                writer.Write(StreamUtils.EncodeBEUInt16(Convert.ToUInt16(text)));
                                break;
                            default:
                                writer.Write(Convert.ToByte(text));
                                break;
                        }
                        break;
                    }
            }


            // Go back to frame size locations to write their actual size
            finalFramePos = writer.BaseStream.Position;
            writer.BaseStream.Seek(frameSizePos1, SeekOrigin.Begin);
            writer.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(finalFramePos - frameSizePos1)));
            writer.BaseStream.Seek(frameSizePos2, SeekOrigin.Begin);
            writer.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(finalFramePos - frameSizePos2)));
            writer.BaseStream.Seek(finalFramePos, SeekOrigin.Begin);
        }

        private static void writePictureFrame(BinaryWriter writer, byte[] pictureData, ImageFormat picFormat)
        {
            const int frameFlags = 0;

            var frameSizePos2 = writer.BaseStream.Position;
            writer.Write(0); // Frame size placeholder to be rewritten in a few lines
            writer.Write("data".ToCharArray());

            int frameClass = picFormat switch
            {
                ImageFormat.Jpeg => 13,
                ImageFormat.Png => 14,
                _ => 0
            };

            writer.Write(StreamUtils.EncodeBEInt32(frameClass));
            writer.Write(frameFlags);

            writer.Write(pictureData);

            // Go back to frame size locations to write their actual size
            var finalFramePos = writer.BaseStream.Position;
            writer.BaseStream.Seek(frameSizePos2, SeekOrigin.Begin);
            writer.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(finalFramePos - frameSizePos2)));
            writer.BaseStream.Seek(finalFramePos, SeekOrigin.Begin);
        }

        private int writeXtraFrames(TagData tag, BinaryWriter w)
        {
            IEnumerable<MetaFieldInfo> xtraTags = tag.AdditionalFields.Where(fi => (fi.TagType.Equals(MetaDataIOFactory.TagType.ANY) || fi.TagType.Equals(getImplementedTagType())) && !fi.MarkedForDeletion && fi.NativeFieldCode.ToLowerInvariant().StartsWith("wm/", StringComparison.OrdinalIgnoreCase));

            if (!xtraTags.Any()) return 0;

            // Start writing the atom
            var frameSizePos = w.BaseStream.Position;

            w.Write(0); // To be rewritten at the end of the method
            w.Write("Xtra"u8);

            // Write all fields
            foreach (MetaFieldInfo fieldInfo in xtraTags)
            {
                // Write the value of the "master" field contained in TagData
                string value = WMAHelper.getValueFromTagData(fieldInfo.NativeFieldCode, tag);
                // if no "master" field is set, write the extra field's own value
                if (string.IsNullOrEmpty(value)) value = fieldInfo.Value;

                bool isNumeric = false;
                // Hack to format popularity tag with the ASF convention rather than the convention that MP4 uses
                // so that it is parsed properly by Windows
                if ("wm/shareduserrating".Equals(fieldInfo.NativeFieldCode, StringComparison.InvariantCultureIgnoreCase))
                {
                    if (double.TryParse(value, out var popularity))
                    {
                        value = TrackUtils.EncodePopularity(popularity * 5, RC_ASF) + "";
                        isNumeric = true;
                    }
                    else continue;
                }

                WMAHelper.WriteField(w, fieldInfo.NativeFieldCode, value, isNumeric);
            }

            // Go back to frame size locations to write their actual size
            var finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(frameSizePos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - frameSizePos)));

            return xtraTags.Count();
        }

        private static int writeNeroChapters(BinaryWriter w, IList<ChapterInfo> chapters, bool capNeroChapters)
        {
            if (null == chapters || 0 == chapters.Count) return 0;

            int result = 0;

            result = chapters.Count;

            var frameSizePos = w.BaseStream.Position;
            w.Write(0); // To be rewritten at the end of the method
            w.Write("chpl"u8);

            w.Write([1, 0, 0, 0, 0]); // Version, flags and reserved byte

            int maxCount = capNeroChapters ? Math.Min(chapters.Count, 255) : chapters.Count;
            w.Write(StreamUtils.EncodeBEInt32(maxCount));

            for (int i = 0; i < maxCount; i++)
            {
                ChapterInfo chapter = chapters[i];
                w.Write(StreamUtils.EncodeBEUInt64((ulong)chapter.StartTime * 10000));
                var strData = Encoding.UTF8.GetBytes(chapter.Title);
                var strDataLength = (byte)Math.Min(255, strData.Length);
                w.Write(strDataLength);
                w.Write(strData, 0, strDataLength);
            }

            // Go back to frame size locations to write their actual size
            var finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(frameSizePos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - frameSizePos)));

            return result;
        }

        private static int writeQTChaptersTref(BinaryWriter w, int qtChapterTextTrackNum, int qtChapterPictureTrackNum, IList<ChapterInfo> chapters)
        {
            if (null == chapters || 0 == chapters.Count) return 0;

            long trefPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("tref"u8);

            writeQTChaptersChap(w, qtChapterTextTrackNum, qtChapterPictureTrackNum, chapters);

            long finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(trefPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - trefPos)));

            return 1;
        }

        private static int writeQTChaptersChap(BinaryWriter w, int qtChapterTextTrackNum, int qtChapterPictureTrackNum, ICollection<ChapterInfo> chapters)
        {
            if (null == chapters || 0 == chapters.Count) return 0;

            long chapPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("chap"u8);

            if (qtChapterTextTrackNum > 0)
                w.Write(StreamUtils.EncodeBEInt32(qtChapterTextTrackNum));

            bool shouldWriteChapterPics = anyWithPicture(chapters);
            if (qtChapterPictureTrackNum > 0 && shouldWriteChapterPics)
                w.Write(StreamUtils.EncodeBEInt32(qtChapterPictureTrackNum)); // As many pictures as there are chapters

            long finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(chapPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - chapPos)));
            w.BaseStream.Seek(finalFramePos, SeekOrigin.Begin);

            return 1;
        }

        private static int writeQTChaptersData(BinaryWriter w, ICollection<ChapterInfo> chapters)
        {
            if (null == chapters || 0 == chapters.Count) return 0;

            foreach (ChapterInfo chapter in chapters)
            {
                byte[] titleBytes = Encoding.UTF8.GetBytes(chapter.Title);
                w.Write(StreamUtils.EncodeBEInt16((short)titleBytes.Length));
                w.Write(titleBytes);
                // Magic sequence (always the same)
                w.Write(StreamUtils.EncodeBEInt32(12));
                w.Write("encd"u8);
                w.Write(StreamUtils.EncodeBEInt32(256));
            }

            foreach (ChapterInfo chapter in chapters)
            {
                if (chapter.Picture != null) w.Write(chapter.Picture.PictureData);
                else if (shouldCreateDynamicPicFor(chapters, chapter)) w.Write(Properties.Resources._1px_black);
            }

            return 1;
        }

        private int writeQTChaptersTrack(BinaryWriter w, int trackNum, IList<ChapterInfo> chapters, uint globalTimeScale, uint trackDurationMs, bool isText)
        {
            if (null == chapters || 0 == chapters.Count) return 0;
            if (!isText && !anyWithPicture(chapters)) return 0;

            IList<ChapterInfo> workingChapters = chapters;

            // Find largest dimensions and color depth among all chapter pictures
            short maxWidth = 0;
            short maxHeight = 0;
            int maxDepth = 0;
            if (!isText)
            {
                foreach (ChapterInfo chapter in workingChapters)
                {
                    var canGoDynamic = shouldCreateDynamicPicFor(chapters, chapter);
                    byte[] pictureData = chapter.Picture != null
                        ? chapter.Picture.PictureData
                        : canGoDynamic ? Properties.Resources._1px_black : Array.Empty<byte>();
                    ImageProperties props = ImageUtils.GetImageProperties(pictureData);
                    maxWidth = (short)Math.Min(Math.Max(props.Width, maxWidth), short.MaxValue);
                    maxHeight = (short)Math.Min(Math.Max(props.Height, maxHeight), short.MaxValue);
                    maxDepth = Math.Max(props.ColorDepth, maxDepth);
                }
            }

            // TRACK
            long trakPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("trak"u8);

            // TRACK HEADER BEGIN
            w.Write(StreamUtils.EncodeBEInt32(92)); // Standard size
            w.Write("tkhd"u8);

            w.Write((byte)0); // Version
            w.Write((short)0); // Flags(bytes 2,3)
            w.Write((byte)7); // Flags(byte 1) --> TrackEnabled = 1 ; TrackInMovie = 2 ; TrackInPreview = 4; TrackInPoster = 8

            w.Write(StreamUtils.EncodeBEUInt32(getMacDateNow())); // Creation date
            w.Write(StreamUtils.EncodeBEUInt32(getMacDateNow())); // Modification date

            w.Write(StreamUtils.EncodeBEInt32(trackNum)); // Track number

            w.Write(0); // Reserved

            w.Write(StreamUtils.EncodeBEUInt32(trackDurationMs / 1000 * globalTimeScale)); // Duration (sec)

            w.Write((long)0); // Reserved
            w.Write(StreamUtils.EncodeBEInt16((short)(isText ? 2 : 1))); // Layer
            w.Write((short)0); // Alternate group
            w.Write((short)0); // Volume
            w.Write((short)0); // Reserved

            // Matrix (keep values of sample file)
            w.Write(new byte[] { 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x40, 0, 0, 0 });

            w.Write(encodeBEFixedPoint32(maxWidth, 0)); // Width
            w.Write(encodeBEFixedPoint32(maxHeight, 0)); // Height

            // TRACK HEADER END


            // EDITS BEGIN (optional)
            if (isText && chapterTextTrackEdits != null) w.Write(chapterTextTrackEdits);
            if (!isText && chapterPictureTrackEdits != null) w.Write(chapterPictureTrackEdits);
            // EDITS END (optional)


            // MEDIA BEGIN
            long mdiaPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("mdia"u8);

            // MEDIA HEADER
            w.Write(StreamUtils.EncodeBEInt32(32)); // Standard size
            w.Write("mdhd"u8);
            w.Write(0); // Version and flags

            w.Write(StreamUtils.EncodeBEUInt32(getMacDateNow())); // Creation date
            w.Write(StreamUtils.EncodeBEUInt32(getMacDateNow())); // Modification date

            long trackTimescale = trackTimescales[trackNum];
            w.Write(StreamUtils.EncodeBEUInt32((uint)trackTimescale)); // Track timescale

            w.Write(StreamUtils.EncodeBEUInt32((uint)(trackDurationMs / 1000 * trackTimescale))); // Duration (sec)

            w.Write(new byte[] { 0x55, 0xc4 }); // Code for English - TODO : make that dynamic

            w.Write((short)0); // Quicktime quality
            // MEDIA HEADER END

            // MEDIA HANDLER
            long hdlrPos = w.BaseStream.Position;
            w.Write(0); // Temp; will be rewritten later
            w.Write("hdlr"u8);
            w.Write(0); // Version and flags

            w.Write(0); // Quicktime type
            if (isText)
                w.Write("text"u8); // Subtype
            else
                w.Write("vide"u8); // Subtype
            w.Write(0); // Reserved
            w.Write(0); // Reserved
            w.Write(0); // Reserved
            w.Write(Utils.Latin1Encoding.GetBytes(isText ? "Chapter titles\0" : "Chapter pictures\0")); // component name

            long minfPos = w.BaseStream.Position;
            w.BaseStream.Seek(hdlrPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEUInt32(Convert.ToUInt32(minfPos - hdlrPos)));
            // MEDIA HANDLER END

            // MEDIA INFORMATION
            w.BaseStream.Seek(minfPos, SeekOrigin.Begin);
            w.Write(0);
            w.Write("minf"u8);

            // BASE MEDIA INFORMATION HEADER
            if (isText)
            {
                w.Write(StreamUtils.EncodeBEInt32(76)); // Standard size
                w.Write("gmhd"u8);

                w.Write(StreamUtils.EncodeBEInt32(24)); // Standard size
                w.Write("gmin"u8);
                w.Write(0); // Version and flags
                w.Write(StreamUtils.EncodeBEInt16((short)64)); // Graphics mode
                w.Write([0x80, 0]); // Opcolor 1
                w.Write([0x80, 0]); // Opcolor 2
                w.Write([0x80, 0]); // Opcolor 3
                w.Write(0); // Balance + reserved

                w.Write(StreamUtils.EncodeBEInt32(44)); // Standard size
                if (isText)
                    w.Write("text"u8); // Subtype
                else
                    w.Write("vide"u8); // Subtype
                // Matrix (keep values of sample file)
                w.Write([0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x40, 0, 0, 0]);
            }
            else
            {
                w.Write(StreamUtils.EncodeBEInt32(20)); // Standard size
                w.Write("vmhd"u8);

                w.Write((byte)0); // Version
                w.Write((short)0); // Flags, bytes 2 and 3
                w.Write((byte)1); // Flags, byte 1
                w.Write((short)0); // Graphics mode
                w.Write((short)0); // OpColor R
                w.Write((short)0); // OpColor G
                w.Write((short)0); // OpColor B
            }
            // END BASE MEDIA INFORMATION HEADER


            // DATA INFORMATION
            w.Write(StreamUtils.EncodeBEInt32(36)); // Predetermined size
            w.Write("dinf"u8);

            // DATA REFERENCE
            w.Write(StreamUtils.EncodeBEInt32(28)); // Predetermined size
            w.Write("dref"u8);
            w.Write(0); // Version and flags
            w.Write(StreamUtils.EncodeBEInt32(1)); // Number of refs
            w.Write(StreamUtils.EncodeBEInt32(12)); // Entry length
            w.Write("url "u8); // Entry code
            w.Write(StreamUtils.EncodeBEInt32(1)); // Entry data

            // SAMPLE TABLE BEGIN
            long stblPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("stbl"u8);

            // SAMPLE DESCRIPTION
            long stsdPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("stsd"u8);
            w.Write(0); // Version and flags
            w.Write(StreamUtils.EncodeBEInt32(1)); // Number of descriptions

            long subtypePos = w.BaseStream.Position;
            w.Write(0);
            if (isText)
            {
                // General structure
                w.Write("text"u8); // Subtype ('text' for text; 'tx3g' for subtitles)
                w.Write(0); // Reserved
                w.Write((short)0); // Reserved
                w.Write(StreamUtils.EncodeBEInt16(1)); // Data reference index (TODO - is that dynamic ?)

                // Text sample properties
                w.Write(StreamUtils.EncodeBEInt32(1)); // Display flags
                w.Write(StreamUtils.EncodeBEInt32(1)); // Text justification
                w.Write(0); // Text background color
                w.Write((short)0); // Text background color
                w.Write((long)0); // Default text box
                w.Write((long)0); // Reserved
                w.Write((short)0); // Font number
                w.Write((short)0); // Font face
                w.Write((byte)0); // Reserved
                w.Write((short)0); // Reserved
                w.Write(0); // Foreground color
                w.Write((short)0); // Foreground color
                                   //            w.Write((byte)0); // No text
            }
            else
            {
                // General structure
                // TODO PNG support
                w.Write("jpeg"u8); // Subtype
                w.Write(0); // Reserved
                w.Write((short)0); // Reserved
                w.Write(StreamUtils.EncodeBEInt16(1)); // Data reference index (TODO - is that dynamic ?)

                // Video sample properties
                w.Write((short)0); // Version
                w.Write((short)0); // Revision level
                w.Write(0); // Vendor
                w.Write(0); // Temporal quality
                w.Write(0); // Spatial quality

                w.Write(StreamUtils.EncodeBEInt16(maxWidth)); // Width
                w.Write(StreamUtils.EncodeBEInt16(maxHeight)); // Height

                w.Write([0, 0x48, 0, 0]); // Horizontal resolution (32 bits fixed-point; reusing sample file data for now)
                w.Write([0, 0x48, 0, 0]); // Vertical resolution (32 bits fixed-point; reusing sample file data for now)
                w.Write(0); // Data size
                w.Write(StreamUtils.EncodeBEInt16(1)); // Frame count
                //w.Write("jpeg")); // Compressor name
                w.Write(0); // Compressor name
                /*
                w.Write(StreamUtils.EncodeBEInt16((short)Math.Min(maxDepth, short.MaxValue))); // Color depth
                w.Write(StreamUtils.EncodeBEInt16(-1)); // Color table
                */
                // Color depth and table (keep values of sample file)
                w.Write([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x18, 0xFF, 0xFF]);
            }
            long finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(stsdPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - stsdPos)));
            w.BaseStream.Seek(subtypePos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - subtypePos)));
            w.BaseStream.Seek(finalFramePos, SeekOrigin.Begin);

            // TIME TO SAMPLE START
            long sttsPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("stts"u8);
            w.Write(0); // Version and flags
            w.Write(StreamUtils.EncodeBEInt32(workingChapters.Count));
            foreach (ChapterInfo chapter in workingChapters)
            {
                w.Write(StreamUtils.EncodeBEUInt32(1));
                w.Write(StreamUtils.EncodeBEUInt32((uint)Math.Ceiling((chapter.EndTime - chapter.StartTime) * trackTimescale / 1000.0)));
            }
            finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(sttsPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - sttsPos)));
            w.BaseStream.Seek(finalFramePos, SeekOrigin.Begin);
            // TIME TO SAMPLE END

            // SAMPLE <-> CHUNK START
            long stscPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("stsc"u8);
            w.Write(0); // Version and flags
            w.Write(StreamUtils.EncodeBEInt32(1));
            // Attach all samples to 1st chunk
            w.Write(StreamUtils.EncodeBEInt32(1));
            w.Write(StreamUtils.EncodeBEInt32(workingChapters.Count));
            w.Write(StreamUtils.EncodeBEInt32(1));
            finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(stscPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - stscPos)));
            w.BaseStream.Seek(finalFramePos, SeekOrigin.Begin);
            // SAMPLE <-> CHUNK END

            // SAMPLE SIZE START
            long stszPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("stsz"u8);
            w.Write(0); // Version and flags
            w.Write(0); // Different block sizes
            w.Write(StreamUtils.EncodeBEInt32(workingChapters.Count));
            long totalTrackTxtSize = 0;
            foreach (ChapterInfo chapter in chapters)
            {
                long trackTxtSize = 2 + Encoding.UTF8.GetBytes(chapter.Title).Length + 12;
                totalTrackTxtSize += trackTxtSize;
                if (isText) w.Write(StreamUtils.EncodeBEUInt32((uint)trackTxtSize));
            }
            if (!isText)
            {
                foreach (ChapterInfo chapter in workingChapters)
                {
                    var canGoDynamic = shouldCreateDynamicPicFor(chapters, chapter);
                    byte[] pictureData = chapter.Picture != null
                        ? chapter.Picture.PictureData
                        : canGoDynamic ? Properties.Resources._1px_black : Array.Empty<byte>();
                    w.Write(StreamUtils.EncodeBEUInt32((uint)pictureData.Length));
                }
            }
            finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(stszPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - stszPos)));
            w.BaseStream.Seek(finalFramePos, SeekOrigin.Begin);
            // SAMPLE SIZE END

            // CHUNK OFFSET START
            long stcoPos = w.BaseStream.Position;
            w.Write(0);
            w.Write("stco"u8);
            w.Write(0); // Version and flags

            w.Write(StreamUtils.EncodeBEInt32(1));

            // Calculate chunk offset and feed it to FileStructureHelper as a header to the MDAT zone
            //   - Physically located in the TRAK zone
            //   - Child of the TRAK zone (i.e. won't be useful to process if the TRAK zone is deleted)
            // NB : Only works when QT track is located _before_ QT mdat
            string zoneId = isText ? ZONE_MP4_QT_CHAP_TXT_TRAK : ZONE_MP4_QT_CHAP_PIC_TRAK;
            string dataZoneId = ZONE_MP4_QT_CHAP_MDAT;
            Zone chapMdatZone = structureHelper.GetZone(dataZoneId);

            uint offset = (uint)(chapMdatZone.Offset + (isText ? 0 : totalTrackTxtSize));
            structureHelper.AddPostProcessingIndex(w.BaseStream.Position, offset, false, dataZoneId, zoneId, zoneId);
            w.Write(StreamUtils.EncodeBEUInt32(offset)); // TODO switch to co64 when needed ?

            finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(stcoPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - stcoPos)));
            w.BaseStream.Seek(finalFramePos, SeekOrigin.Begin);
            // SAMPLE <-> CHUNK END

            // SAMPLE TABLE END
            // MEDIA INFORMATION END
            // MEDIA END

            finalFramePos = w.BaseStream.Position;
            w.BaseStream.Seek(stblPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - stblPos)));

            w.BaseStream.Seek(minfPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - minfPos)));

            w.BaseStream.Seek(mdiaPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - mdiaPos)));

            w.BaseStream.Seek(trakPos, SeekOrigin.Begin);
            w.Write(StreamUtils.EncodeBEInt32((int)(finalFramePos - trakPos)));

            return 1;
        }
        private static int writeUuidFrame(TagData tag, string key, BinaryWriter w, IDictionary<string, string> customNamespaces, ReadWriteOptions parameters)
        {
            var keyNominal = key.Replace(" ", "");
            if (keyNominal.Length < 32)
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "uuid key should be 16-bit long");
                return 0;
            }
            if (!Utils.IsHex(keyNominal))
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "uuid key should be given in hexadecimal format");
                return 0;
            }

            byte[] data;
            if (keyNominal.Equals(XmpTag.UUID_XMP, StringComparison.OrdinalIgnoreCase))
            {
                using var mem = new MemoryStream();
                XmpTag.ToStream(mem, new TagHolder(tag), parameters, customNamespaces);
                data = mem.ToArray();
            }
            else
            {
                var info = tag.AdditionalFields.FirstOrDefault(f =>
                    UUID_PREFIX + keyNominal == f.NativeFieldCode && !f.MarkedForDeletion);
                if (null == info)
                {
                    LogDelegator.GetLogDelegate()(Log.LV_ERROR,
                        "Couldn't find uuid " + keyNominal + " inside additionalFields");
                    return 0;
                }
                data = Encoding.UTF8.GetBytes(info.Value);
            }

            uint size = 8 + 16 + (uint)data.Length;
            w.Write(StreamUtils.EncodeBEUInt32(size));
            w.Write("uuid"u8);
            w.Write(Utils.ParseHex(keyNominal));
            w.Write(data);

            return 1;
        }

        private int writeUuidFrames(TagData tag, BinaryWriter w, ReadWriteOptions parameters)
        {
            var existingUuids =
                structureHelper.ZoneNames
                    .Where(n => n.StartsWith(UUID_PREFIX, StringComparison.OrdinalIgnoreCase))
                    .Select(n => n[5..].Replace(" ", "").ToUpperInvariant());

            var extraUuids = tag.AdditionalFields
                .Where(f => f.TagType.Equals(MetaDataIOFactory.TagType.ANY) || f.TagType.Equals(getImplementedTagType()))
                .Where(f => !f.MarkedForDeletion)
                .Where(f => f.NativeFieldCode.StartsWith(UUID_PREFIX, StringComparison.OrdinalIgnoreCase))
                .Where(f => !existingUuids.Contains(f.NativeFieldCode[5..].Replace(" ", "").ToUpperInvariant()));

            var written = 0;
            foreach (var data in extraUuids)
            {
                written += writeUuidFrame(tag, data.NativeFieldCode[5..], w, customNamespaces, parameters);
            }

            // Scan AdditionalData for the need to write an XMP UUID if there's none already set
            if (!existingUuids.Contains(XmpTag.UUID_XMP))
            {
                foreach (MetaFieldInfo info in tag.AdditionalFields)
                {
                    // XMP data => create the corresponding UUID atom to host it
                    if (info.NativeFieldCode.StartsWith("xmp.", StringComparison.OrdinalIgnoreCase))
                    {
                        written += writeUuidFrame(tag, XmpTag.UUID_XMP, w, customNamespaces, parameters);
                        break;
                    }
                }
            }

            return written;
        }

        private static uint getMacDateNow()
        {
            DateTime date = DateTime.UtcNow;
            DateTime date1904 = DateTime.Parse("1/1/1904 0:00:00 AM");
            return (uint)date.Subtract(date1904).TotalSeconds;
        }

        private static byte[] encodeBEFixedPoint32(short intPart, short decPart)
        {
            return new[] {
                (byte)((intPart & 0xFF00) >> 8), (byte)(intPart & 0x00FF),
                (byte)((decPart & 0xFF00) >> 8), (byte)(decPart & 0x00FF)
            };
        }

        private static bool anyWithPicture(ICollection<ChapterInfo> chapters)
        {
            return chapters.Any(ch => ch.Picture != null && ch.Picture.PictureData.Length > 0);
        }

        private static bool shouldCreateDynamicPicFor(ICollection<ChapterInfo> chapters, ChapterInfo chapter)
        {
            if (chapter.Picture != null && chapter.Picture.PictureData.Length > 0) return false;
            var isFirst = !chapters.Any(ch => ch.StartTime < chapter.StartTime);
            if (!isFirst)
            {
                var chapterBefore = chapters.FirstOrDefault(ch => ch.StartTime < chapter.StartTime && ch.Picture != null && ch.Picture.PictureData.Length > 0);
                if (null == chapterBefore) return false;
            }
            var chapterAfter = chapters.FirstOrDefault(ch => ch.StartTime > chapter.StartTime && ch.Picture != null && ch.Picture.PictureData.Length > 0);
            return chapterAfter != null;
        }

        // reduce the useful MDAT to a few Kbs (for dev purposes only)

#pragma warning disable S125 // Sections of code should not be commented out
        /*
                public override bool Remove(Stream s)
                {
                    long chapDataSize = 0;
                    foreach (Zone zone in Zones)
                    {
                        if (zone.Name.Equals(ZONE_MP4_QT_CHAP_MDAT))
                        {
                            chapDataSize = zone.Size;
                            break;
                        }
                    }
                    s.BaseStream.Seek(AudioDataOffset, SeekOrigin.Begin);
                    long newSize = chapDataSize + 32000;
                    StreamUtils.WriteBEInt32(s, (int)newSize);
                    s.BaseStream.Seek(4 + newSize, SeekOrigin.Current);
                    StreamUtils.ShortenStream(s, AudioDataOffset + AudioDataSize, (uint)(AudioDataSize - newSize));

                    return true;
                }
                */

        private bool TryParseAudioData(Stream source, int stsdVersion)
        {
            Span<byte> data32 = stackalloc byte[4];
            Span<byte> data16 = data32[..2];

            source.Seek(6, SeekOrigin.Current); // SampleEntry / 6-byte reserved zone set to zero
            source.Seek(2, SeekOrigin.Current); // SampleEntry / Data reference index

            // AudioSampleEntry / 8-byte reserved zone, that starts with the version of the sound description on QuickTime files
            if (source.Read(data16) < 2) return false;
            ushort version = BinaryPrimitives.ReadUInt16BigEndian(data16);
            source.Seek(6, SeekOrigin.Current);

            if (source.Read(data16) < 2) return false;
            ushort channels = BinaryPrimitives.ReadUInt16BigEndian(data16); // Channel count
            ChannelsArrangement = GuessFromChannelNumber(channels);

            source.Seek(2, SeekOrigin.Current); // Sample size
            source.Seek(2, SeekOrigin.Current); // Quicktime stuff (should be length 4, but sampleRate doesn't work when it is...)

            if (source.Read(data32) < 4) return false;
            SampleRate = (int)BinaryPrimitives.ReadUInt32BigEndian(data32);
            source.Position += 2;

            // Version 1 of the ISO sample entry has no extra fields; it only exists within an stsd atom whose version is 1
            if (0 == stsdVersion && version is (1 or 2) && !TryParseQuickTimeExtension(source)) return false;

            return codecId switch
            {
                "mp4a" => TryParseMp4a(source),
                "alac" => TryParseAlac(source),
                "ac-3" => TryParseAc3(source),
                _ => true,
            };

            // QuickTime sound description V1 and V2
            bool TryParseQuickTimeExtension(Stream stream)
            {
                if (1 == version) stream.Seek(16, SeekOrigin.Current); // Samples per packet; bytes per packet, frame and sample
                else
                {
                    // The fields read above have constant values here (3 channels, 1 Hz); actual values are in the extension
                    Span<byte> extension = stackalloc byte[36];
                    if (stream.Read(extension) < extension.Length) return false;
                    SampleRate = (int)Math.Round(BinaryPrimitives.ReadDoubleBigEndian(extension.Slice(4, 8)));
                    ChannelsArrangement = GuessFromChannelNumber((int)BinaryPrimitives.ReadUInt32BigEndian(extension.Slice(12, 4)));
                }

                // Codec-specific atoms may be wrapped into a wave atom
                long position = stream.Position;
                if (0 == navigateToAtom(stream, "wave")) stream.Position = position;

                return true;
            }

            bool TryParseMp4a(Stream stream)
            {
                {
                    var (atomSize, headerSize) = navigateToAtomSize(stream, "esds");
                    if (atomSize == 0) return false;

                    var dataSize = atomSize - headerSize;
                    if (!TryParseEsdsAtom(stream, dataSize)) return false;
                }
                {
                    // btrt is an optional atom?
                    var (atomSize, headerSize) = navigateToAtomSize(stream, "btrt");
                    if (atomSize != 0)
                    {
                        var dataSize = atomSize - headerSize;
                        if (!TryParseBtrtAtom(stream, dataSize)) return false;
                    }
                }

                return true;
            }

            bool TryParseAlac(Stream source1)
            {
                var (atomSize, headerSize) = navigateToAtomSize(source1, "alac");
                if (atomSize == 0) return false;

                var dataSize = atomSize - headerSize;
                if (!this.TryParseAlacAtom(source1, dataSize)) return false;

                return true;
            }

            bool TryParseAc3(Stream source1)
            {
                {
                    var (atomSize, headerSize) = navigateToAtomSize(source1, "dac3");
                    if (atomSize == 0) return false;

                    var dataSize = atomSize - headerSize;
                    if (!TryParseDac3Atom(source1, dataSize)) return false;
                }
                {
                    // btrt is an optional atom?
                    var (atomSize, headerSize) = navigateToAtomSize(source1, "btrt");
                    if (atomSize != 0)
                    {
                        var dataSize = atomSize - headerSize;
                        if (!TryParseBtrtAtom(source1, dataSize)) return false;
                    }
                }

                return true;
            }
        }


        private const byte ES_DescrTag = 0x03;
        private const byte DecoderConfigDescrTag = 0x04;
        private const byte DecSpecificInfoTag = 0x05;

        private bool TryParseAlacAtom(Stream source, long dataSize)
        {
            if (dataSize < 27) return false;

            Span<byte> span = stackalloc byte[(int)dataSize];
            if (source.Read(span) != dataSize) return false;

            var sampleSize = span[9];
            if (sampleSize is not (16 or 20 or 24 or 32))
                return false; // Invalid sample size
            this.BitDepth = sampleSize;

            var channels = span[13];
            if (channels is < 1 or > 8)
                return false; // Invalid channel count
            ChannelsArrangement = ChannelsArrangements.GuessFromChannelNumber(channels == 7 ? 8 : channels);

            this.bitrate = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(20, 4));
            this.SampleRate = BinaryPrimitives.ReadInt32BigEndian(span.Slice(24, 4));
            this.CodecFamily = AudioDataIOFactory.CF_LOSSLESS;

            return true;
        }

        private bool TryParseEsdsAtom(Stream source, long dataSize)
        {
            if (dataSize < 4) return false;

            Span<byte> span = stackalloc byte[(int)dataSize];
            if (source.Read(span) != dataSize) return false;

            var offset = 4;
            if (span[offset++] != ES_DescrTag) return false;

            var esDescriptorSize = ReadDescriptorSize(span, ref offset);
            if ((esDescriptorSize + offset) > span.Length)
                return false;

            // Skip ES_ID (2 bytes) and flags (1 byte)
            offset += 3;

            // Find Decoder Config Descriptor
            if ((offset > span.Length) || (span[offset++] != DecoderConfigDescrTag))
                return false;

            var decoderConfigSize = ReadDescriptorSize(span, ref offset);
            if ((decoderConfigSize + offset) > span.Length)
                return false;

            // Read decoder config
            if ((span.Length - offset) < 13)
                return false;

            var objectTypeIndication = span[offset++];
            codecId = objectTypeIndication switch
            {
                0x40 => "AAC-LC",
                0x66 => "AAC Main",
                0x67 => "AAC-LC",
                0x68 => "AAC-SSR",
                0x69 => "AAC-LTP",
                0x6B => ".mp3",
                _ => "mp4a"
            };

            offset += 4; // streamType (1), bufferSizeDB (3)

            var maxBitrate = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(offset, 4));
            offset += 4;

            this.bitrate = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(offset, 4)); // Average bitrate
            offset += 4;

            bitrateTypeID = (maxBitrate == 0) || ((maxBitrate >= bitrate) && (maxBitrate <= (bitrate * 1.005)))
                ? MP4_BITRATE_TYPE_CBR
                : MP4_BITRATE_TYPE_VBR;

            // Find DecoderSpecificInfo (Audio Specific Config)
            if (((span.Length - offset) == 0) || (span[offset++] != DecSpecificInfoTag))
                return false;

            var audioSpecificConfigSize = ReadDescriptorSize(span, ref offset);
            if (audioSpecificConfigSize > (span.Length - offset))
                return false;

            if (audioSpecificConfigSize < 2)
                return false;

            var config = span.Slice(offset, audioSpecificConfigSize);

            int configPos = 0;
            uint audioObjectType = SpanUtils.ReadBitsBE(config, configPos, 5);
            configPos += 5;

            if (audioObjectType == 31)
            {
                //                audioObjectType = StreamUtils.ReadBits(config, configPos, 6, true);
                configPos += 6;
                //                audioObjectType += 32;
            }

            uint samplingFrequencyIndex = SpanUtils.ReadBitsBE(config, configPos, 4);
            configPos += 4;

            uint samplingFrequency;
            if (samplingFrequencyIndex == 15)
            {
                // Explicit 24-bit sample rate follows
                if (audioSpecificConfigSize - configPos < 24) return false;

                // Read 24-bit sample rate (bits 9-32)
                samplingFrequency = SpanUtils.ReadBitsBE(config, configPos, 24);
                configPos += 24;
            }
            else
            {
                // Use lookup table
                samplingFrequency = samplingFrequencyIndex < AAC.AAC_SAMPLE_RATE.Length
                    ? (uint)AAC.AAC_SAMPLE_RATE[samplingFrequencyIndex]
                    : 0;
            }
            SampleRate = (int)samplingFrequency;


            // Extract channelConfiguration (4 bits)
            int channels = (int)SpanUtils.ReadBitsBE(config, configPos, 4);

            ChannelsArrangement = GuessFromChannelNumber(channels == 7 ? 8 : channels);

            return true;

            static int ReadDescriptorSize(Span<byte> span, ref int offset)
            {
                var size = 0;
                var count = 0;

                while (((span.Length - offset) > 0) && (count < 4))
                {
                    var b = span[offset++];
                    size = (size << 7) | (b & 0x7F);
                    if ((b & 0x80) == 0)
                        break;
                    count++;
                }

                return size;
            }
        }

        private bool TryParseBtrtAtom(Stream source, long dataSize)
        {
            // BufferSizeDB, MaxBitrate, AvgBitrate
            if (dataSize < 12) return false;

            Span<byte> span = stackalloc byte[(int)dataSize];
            if (source.Read(span) != dataSize) return false;

            bitrate = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(8, 4)); // Average bitrate

            // TODO Does it make sense to do this here without knowing the codec?
            var maxBitrate = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(4, 4)); // Max bitrate
            bitrateTypeID = (maxBitrate == 0) || ((maxBitrate >= bitrate) && (maxBitrate <= (bitrate * 1.005)))
                ? MP4_BITRATE_TYPE_CBR
                : MP4_BITRATE_TYPE_VBR;

            return true;
        }

        private static readonly int[] Ac3Channels = { 2, 1, 2, 3, 3, 4, 4, 5 };

        private bool TryParseDac3Atom(Stream source, long dataSize)
        {
            Span<byte> span = stackalloc byte[(int)dataSize];
            if (source.Read(span) != dataSize) return false;

            var fscod = SpanUtils.ReadBitsBE(span, 0, 2); // Frame Size Code
            //var bsid = SpanUtils.ReadBitsBE(span, 2, 5); // Bit Stream Identification. should be <= 8?
            //var bsmod = SpanUtils.ReadBitsBE(span, 7, 3); // Bit Stream Mode
            var acmod = SpanUtils.ReadBitsBE(span, 10, 3); // Audio Config Mode
            var lfeon = SpanUtils.ReadBitsBE(span, 13, 1); // Low Frequency Effects Channel On
            var sampleRateCode = SpanUtils.ReadBitsBE(span, 14, 5);

            codecId = "ac-3";
            bitrate = AC3.BITRATES[sampleRateCode] * 1000;
            var channels = lfeon + Ac3Channels[acmod];
            ChannelsArrangement = ChannelsArrangements.GuessFromChannelNumber((int)channels);
            SampleRate = fscod switch
            {
                0 => 48000,
                1 => 44100,
                2 => 32000,
                _ => 0
            };

            return true;
        }

    }
#pragma warning restore S125 // Sections of code should not be commented out
}
