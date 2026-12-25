using System;
using System.IO;
using Commons;
using static ATL.ChannelsArrangements;

namespace ATL.AudioData.IO
{
    /// <summary>
    /// Class for Advanced Audio Coding files manipulation (extensions : .AAC)
    ///
    /// Implementation notes
    ///
    ///     1. LATM and LOAS/LATM support is missing
    ///
    /// </summary>
	class AAC : IAudioDataIO
    {
        private const string UNKNOWN = "Unknown";

        private const string ADIF_HEADER = "ADIF";

        // Header type codes
        public const byte AAC_HEADER_TYPE_UNKNOWN = 0;                       // Unknown
        public const byte AAC_HEADER_TYPE_ADIF = 1;                          // ADIF
        public const byte AAC_HEADER_TYPE_ADTS = 2;                          // ADTS

        // Header type names
        public static readonly string[] AAC_HEADER_TYPE = [UNKNOWN, ADIF_HEADER, "ADTS"];

        // MPEG version codes
        public const byte AAC_MPEG_VERSION_UNKNOWN = 0;                      // Unknown
        public const byte AAC_MPEG_VERSION_2 = 1;                            // MPEG-2
        public const byte AAC_MPEG_VERSION_4 = 2;                            // MPEG-4

        // MPEG version names
        public static readonly string[] AAC_MPEG_VERSION = [UNKNOWN, "MPEG-2", "MPEG-4"];

        // Profile codes
        public const byte AAC_PROFILE_UNKNOWN = 0;                           // Unknown
        public const byte AAC_PROFILE_MAIN = 1;                              // Main
        public const byte AAC_PROFILE_LC = 2;                                // LC
        public const byte AAC_PROFILE_SSR = 3;                               // SSR
        public const byte AAC_PROFILE_LTP = 4;                               // LTP

        // Profile names
        public static readonly string[] AAC_PROFILE = [UNKNOWN, "AAC Main", "AAC LC", "AAC SSR", "AAC LTP"];

        // Bit rate type codes
        public const byte AAC_BITRATE_TYPE_UNKNOWN = 0;                      // Unknown
        public const byte AAC_BITRATE_TYPE_CBR = 1;                          // CBR
        public const byte AAC_BITRATE_TYPE_VBR = 2;                          // VBR

        // Bit rate type names
        public static readonly string[] AAC_BITRATE_TYPE = [UNKNOWN, "CBR", "VBR"];

        // Sample rate values
        public static readonly int[] AAC_SAMPLE_RATE = [96000, 88200, 64000, 48000, 44100, 32000, 24000, 22050, 16000, 12000, 11025, 8000, 7350, 0, 0, 0];

        private static readonly MetaDataIOFactory.TagType[] SUPPORTED_METAS = [MetaDataIOFactory.TagType.ID3V2, MetaDataIOFactory.TagType.APE, MetaDataIOFactory.TagType.NATIVE, MetaDataIOFactory.TagType.ID3V1];

        private byte headerTypeID;
        private byte bitrateTypeID;
        private double bitrate;

        private AudioDataManager.SizeInfo sizeInfo;


        // ---------- INFORMATIVE INTERFACE IMPLEMENTATIONS & MANDATORY OVERRIDES

        // IAudioDataIO
        /// <inheritdoc/>
        public bool IsVBR => AAC_BITRATE_TYPE_VBR == bitrateTypeID;

        /// <inheritdoc/>
        public AudioFormat AudioFormat { get; }
        /// <inheritdoc/>
        public int CodecFamily => AudioDataIOFactory.CF_LOSSY;
        /// <inheritdoc/>
        public double BitRate => bitrate / 1000.0;
        /// <inheritdoc/>
        public double Duration => getDuration();
        /// <inheritdoc/>
        public int SampleRate { get; private set; }

        /// <inheritdoc/>
        public int BitDepth => -1; // Irrelevant for lossy formats
        /// <inheritdoc/>
        public string FileName { get; }

        /// <inheritdoc/>
        public MetaDataIOFactory.TagType[] GetSupportedMetas() => SUPPORTED_METAS;
        /// <inheritdoc/>
        public bool IsNativeMetadataRich => false;
        /// <inheritdoc/>
        public ChannelsArrangement ChannelsArrangement { get; private set; }

        /// <inheritdoc/>
        public long AudioDataOffset { get; set; }
        /// <inheritdoc/>
        public long AudioDataSize { get; set; }


        // ---------- CONSTRUCTORS & INITIALIZERS

        protected void resetData()
        {
            headerTypeID = AAC_HEADER_TYPE_UNKNOWN;
            bitrateTypeID = AAC_BITRATE_TYPE_UNKNOWN;

            bitrate = 0;
            SampleRate = 0;
            AudioDataOffset = -1;
            AudioDataSize = 0;
        }

        public AAC(string fileName, AudioFormat format)
        {
            this.FileName = fileName;
            AudioFormat = format;
            resetData();
        }

        // ********************** Private functions & procedures *********************

        // Calculate duration time
        private double getDuration()
        {
            if (Utils.ApproxEquals(bitrate, 0)) return 0;
            return 8.0 * (sizeInfo.FileSize - sizeInfo.TotalTagSize) * 1000 / bitrate;
        }

        public static bool IsValidHeader(ReadOnlySpan<byte> data)
        {
            var headerTypeID = recognizeHeaderType(data);
            // Read header data
            if (AAC_HEADER_TYPE_ADIF == headerTypeID) return true;
            else if (AAC_HEADER_TYPE_ADTS == headerTypeID)
            {
                if (SpanUtils.ReadBits(data, 0, 8) != 0xFF) return false;
                if (SpanUtils.ReadBits(data, 12, 4) != 0xF) return false;
                if (SpanUtils.ReadBits(data, 9, 2) != 0) return false;  // Make sure Layer is 0
                return true;
            }
            else return false;
        }

        private static byte recognizeHeaderType(ReadOnlySpan<byte> data)
        {
            if (data.Length < 4) return AAC_BITRATE_TYPE_UNKNOWN;

            if (ADIF_HEADER.Equals(Utils.Latin1Encoding.GetString(data[..4])))
            {
                return AAC_HEADER_TYPE_ADIF;
            }

            if (0xFF == data[0] && 0xF0 == (data[1] & 0xF0)) return AAC_HEADER_TYPE_ADTS;

            return AAC_BITRATE_TYPE_UNKNOWN;
        }

        // Get header type of the file
        private byte recognizeHeaderType(Stream source)
        {
            Span<byte> header = stackalloc byte[4];

            source.Seek(sizeInfo.ID3v2Size, SeekOrigin.Begin);
            if (source.Read(header) < header.Length) return AAC_HEADER_TYPE_UNKNOWN;

            byte result = recognizeHeaderType(header);
            if (result != AAC_BITRATE_TYPE_UNKNOWN)
            {
                AudioDataOffset = source.Position - 4;
                AudioDataSize = sizeInfo.FileSize - sizeInfo.APESize - sizeInfo.ID3v1Size - AudioDataOffset;
            }
            return result;
        }

        // Read ADIF header data
        private bool readADIF(Stream source)
        {
            Span<byte> buffer = stackalloc byte[16];
            source.Seek(sizeInfo.ID3v2Size + 4, SeekOrigin.Begin);
            if (source.Read(buffer) != 16) return false;

            var spanPos = 0;
            if (0 == SpanUtils.ReadBitsBE(buffer, spanPos, 1)) spanPos += 3;
            else
            {
                // TODO make that section of the file readable / editable through IMetaDataIO
                // var copyrightId = StreamUtils.ReadBitsBE(span, spanPos + 1, 8);
                // var copyrightNumber = StreamUtils.ReadBitsBE(span, spanPos + 9, 64);
                spanPos += 75;
            }

            // Bitstream type
            if (0 == SpanUtils.ReadBitsBE(buffer, spanPos, 1)) bitrateTypeID = AAC_BITRATE_TYPE_CBR;
            else bitrateTypeID = AAC_BITRATE_TYPE_VBR;
            spanPos++;

            bitrate = SpanUtils.ReadBitsBE(buffer, spanPos, 23);
            spanPos += 23;

            // var nbConfigElts = StreamUtils.ReadBitsBE(span, spanPos, 4);  unused
            spanPos += 4;

            if (AAC_BITRATE_TYPE_CBR == bitrateTypeID) spanPos += 20;

            // First config element
            spanPos += 6;

            uint channels = 1;
            SampleRate = AAC_SAMPLE_RATE[SpanUtils.ReadBitsBE(buffer, spanPos, 4)];
            spanPos += 4;
            channels += SpanUtils.ReadBitsBE(buffer, spanPos, 4); // Front channels
            spanPos += 4;
            channels += SpanUtils.ReadBitsBE(buffer, spanPos, 4); // Side channels
            spanPos += 4;
            channels += SpanUtils.ReadBitsBE(buffer, spanPos, 4); // Back channels
            spanPos += 4;
            channels += SpanUtils.ReadBitsBE(buffer, spanPos, 2); // LFE channels

            ChannelsArrangement = GuessFromChannelNumber((int)channels);

            return ChannelsArrangement != ChannelsArrangements.UNKNOWN;
        }

        // Read ADTS sequence data
        private bool readADTS(Stream source)
        {
            int frames = 0;
            long totalSize = 0;
            Span<byte> buffer = stackalloc byte[8];

            do
            {
                // Go to the beginning of the current frame
                source.Seek(sizeInfo.ID3v2Size + totalSize, SeekOrigin.Begin);
                if (source.Read(buffer) != 8) break;

                var spanPos = 0;
                if (SpanUtils.ReadBitsBE(buffer, spanPos, 12) != 0xFFF) break;
                spanPos += 12;
                spanPos += 1;

                if (SpanUtils.ReadBitsBE(buffer, spanPos, 2) != 0) break; // Make sure Layer is 0
                spanPos += 5;

                SampleRate = AAC_SAMPLE_RATE[SpanUtils.ReadBitsBE(buffer, spanPos, 4)];
                spanPos += 5;

                uint channels = SpanUtils.ReadBitsBE(buffer, spanPos, 3);
                ChannelsArrangement = GuessFromChannelNumber((int)channels);
                spanPos += 7;

                uint frameSize = SpanUtils.ReadBitsBE(buffer, spanPos, 13); // aac_frame_length, header included
                if (frameSize < 7) break; // Smaller than its own header => invalid frame
                totalSize += frameSize;
                spanPos += 13;

                if (0x7FF == SpanUtils.ReadBitsBE(buffer, spanPos, 11))
                    bitrateTypeID = AAC_BITRATE_TYPE_VBR;
                else
                    bitrateTypeID = AAC_BITRATE_TYPE_CBR;

                frames++;

                if (AAC_BITRATE_TYPE_CBR == bitrateTypeID) break;
            }
            while (source.Length > sizeInfo.ID3v2Size + totalSize);

            if (0 == frames) return false;
            bitrate = (int)Math.Round(8 * totalSize / 1024.0 / frames * SampleRate);

            return true;
        }

        // Read data from file

        public bool Read(Stream source, AudioDataManager.SizeInfo sizeNfo, MetaDataIO.ReadTagParams readParams)
        {
            this.sizeInfo = sizeNfo;

            return read(source, readParams);
        }

        protected bool read(Stream source, MetaDataIO.ReadTagParams readParams)
        {
            resetData();

            headerTypeID = recognizeHeaderType(source);
            // Read header data
            if (AAC_HEADER_TYPE_ADIF == headerTypeID) return readADIF(source);
            else if (AAC_HEADER_TYPE_ADTS == headerTypeID) return readADTS(source);
            else return false;
        }
    }
}
