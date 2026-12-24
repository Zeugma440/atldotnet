using ATL.Logging;
using ATL.Registries;
using Commons;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using static ATL.AudioData.AudioDataManager;
using static ATL.ChannelsArrangements;

namespace ATL.AudioData.IO
{
    /// <summary>
    /// Class for MPEG Audio Layer files manipulation (extensions : .MP1, .MP2, .MP3)
    /// </summary>
	class MPEGaudio : IAudioDataIO
    {
#pragma warning disable S1144 // Unused private types or members should be removed
        // ReSharper disable UnusedMember.Local

        // Table for bit rates (KBit/s)
        private static readonly ushort[,,] MPEG_BIT_RATE = {
	       // For MPEG 2.5
		    {
                {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
                {0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0},
                {0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0},
                {0, 32, 48, 56, 64, 80, 96, 112, 128, 144, 160, 176, 192, 224, 256, 0}
            },
	       // Reserved
		    {
                {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
                {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
                {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
                {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0}
            },
	       // For MPEG 2
		    {
                {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
                {0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0},
                {0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0},
                {0, 32, 48, 56, 64, 80, 96, 112, 128, 144, 160, 176, 192, 224, 256, 0}
            },
	       // For MPEG 1
		    {
                {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
                {0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0},
                {0, 32, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 384, 0},
                {0, 32, 64, 96, 128, 160, 192, 224, 256, 288, 320, 352, 384, 416, 448, 0}
            }
        };

        // Sample rate codes
        private const byte MPEG_SAMPLE_RATE_LEVEL_3 = 0;                    // Level 3
        private const byte MPEG_SAMPLE_RATE_LEVEL_2 = 1;                    // Level 2
        private const byte MPEG_SAMPLE_RATE_LEVEL_1 = 2;                    // Level 1
        private const byte MPEG_SAMPLE_RATE_UNKNOWN = 3;              // Unknown value

        // Table for sample rates
        private static readonly ushort[,] MPEG_SAMPLE_RATE = {
            {11025, 12000, 8000, 0},                                   // For MPEG 2.5
		    {0, 0, 0, 0},                                                  // Reserved
		    {22050, 24000, 16000, 0},                                    // For MPEG 2
		    {44100, 48000, 32000, 0}                                     // For MPEG 1
    	};

        // VBR header ID for Xing/FhG
        private const string VBR_ID_XING = "Xing";                       // Xing VBR ID
        private const string VBR_ID_FHG = "VBRI";                         // FhG VBR ID

        // MPEG version codes
        private const byte MPEG_VERSION_2_5 = 0;                            // MPEG 2.5
        private const byte MPEG_VERSION_UNKNOWN = 1;                 // Unknown version
        private const byte MPEG_VERSION_2 = 2;                                // MPEG 2
        private const byte MPEG_VERSION_1 = 3;                                // MPEG 1

        // MPEG layer codes
        private const byte MPEG_LAYER_UNKNOWN = 0;                     // Unknown layer
        private const byte MPEG_LAYER_III = 1;                             // Layer III
        private const byte MPEG_LAYER_II = 2;                               // Layer II
        private const byte MPEG_LAYER_I = 3;                                 // Layer I

        private static readonly IDictionary<int, Tuple<short, byte>> codecsById = new Dictionary<int, Tuple<short, byte>>
        {
            {1, Format.MakeKey(AudioCodecs.MPEG, 3) },
            {2, Format.MakeKey(AudioCodecs.MPEG, 2) },
            {3, Format.MakeKey(AudioCodecs.MPEG, 1) }
        };


        // Channel mode codes
        private const byte MPEG_CM_STEREO = 0;                                // Stereo
        private const byte MPEG_CM_JOINT_STEREO = 1;                    // Joint Stereo
        private const byte MPEG_CM_DUAL_CHANNEL = 2;                    // Dual Channel
        private const byte MPEG_CM_MONO = 3;                                    // Mono
        private const byte MPEG_CM_UNKNOWN = 4;                         // Unknown mode

        // Extension mode codes (for Joint Stereo)
        private const byte MPEG_CM_EXTENSION_OFF = 0;        // IS and MS modes set off
        private const byte MPEG_CM_EXTENSION_IS = 1;             // Only IS mode set on
        private const byte MPEG_CM_EXTENSION_MS = 2;             // Only MS mode set on
        private const byte MPEG_CM_EXTENSION_ON = 3;          // IS and MS modes set on
        private const byte MPEG_CM_EXTENSION_UNKNOWN = 4;     // Unknown extension mode

        // Emphasis mode codes
        private const byte MPEG_EMPHASIS_NONE = 0;                              // None
        private const byte MPEG_EMPHASIS_5015 = 1;                          // 50/15 ms
        private const byte MPEG_EMPHASIS_UNKNOWN = 2;               // Unknown emphasis
        private const byte MPEG_EMPHASIS_CCIT = 3;                         // CCIT J.17

        // Emphasis names
        private static readonly string[] MPEG_EMPHASIS = ["None", "50/15 ms", "Unknown", "CCIT J.17"];

        // Encoder codes
        private const byte MPEG_ENCODER_UNKNOWN = 0;                // Unknown encoder
        private const byte MPEG_ENCODER_XING = 1;                              // Xing
        private const byte MPEG_ENCODER_FHG = 2;                                // FhG
        private const byte MPEG_ENCODER_LAME = 3;                              // LAME
        private const byte MPEG_ENCODER_BLADE = 4;                            // Blade
        private const byte MPEG_ENCODER_GOGO = 5;                              // GoGo
        private const byte MPEG_ENCODER_SHINE = 6;                            // Shine
        private const byte MPEG_ENCODER_QDESIGN = 7;                        // QDesign

        // Encoder names
        private static readonly string[] MPEG_ENCODER = ["Unknown", "Xing", "FhG", "LAME", "Blade", "GoGo", "Shine", "QDesign"];

#pragma warning restore S1144 // Unused private types or members should be removed
        // ReSharper restore UnusedMember.Local

        // Xing/FhG VBR header data
        public sealed class VBRData
        {
            public bool Found;                            // True if VBR header found
            public char[] ID = Array.Empty<char>();    // Header ID: "Xing" or "VBRI"
            public int Frames;                              // Total number of frames
            public int Bytes;                                // Total number of bytes
            public byte Scale;                                  // VBR scale (1..100)
            public string VendorID;                         // Vendor ID (if present)

            public void Reset()
            {
                Found = false;
                Array.Clear(ID, 0, ID.Length);
                Frames = 0;
                Bytes = 0;
                Scale = 0;
                VendorID = "";
            }
        }

        // MPEG frame header data
        [SuppressMessage("ReSharper", "NotAccessedField.Local")]
#pragma warning disable S4487
#pragma warning disable CS0414 // Field is assigned but its value is never used
        public sealed class FrameHeader
        {
            public bool Found;                                 // True if frame found
            public long Offset;                         // Frame position in the file
            private bool Xing;                                 // True if Xing encoder
            public byte VersionID;                                 // MPEG version ID
            public byte LayerID;                                     // MPEG layer ID
            private bool ProtectionBit;                    // True if protected by CRC
            public ushort BitRateID;                                   // Bit rate ID
            private ushort SampleRateID;                             // Sample rate ID
            private bool PaddingBit;                           // True if frame padded
            private bool PrivateBit;                              // Extra information
            public byte ModeID;                                    // Channel mode ID
            private byte ModeExtensionID;      // Mode extension ID (for Joint Stereo)
            private bool CopyrightBit;                    // True if audio copyrighted
            private bool OriginalBit;                        // True if original media
            private byte EmphasisID;                                    // Emphasis ID

            private int m_size;                                  // Frame size (bytes)

            public void Reset()
            {
                Found = false;
                Offset = 0;
                m_size = -1;
                Xing = false;

                VersionID = MPEG_VERSION_UNKNOWN;
                LayerID = 0;
                ProtectionBit = false;
                BitRateID = 0;
                SampleRateID = MPEG_SAMPLE_RATE_UNKNOWN;
                PaddingBit = false;
                PrivateBit = false;
                ModeID = MPEG_CM_UNKNOWN;
                ModeExtensionID = MPEG_CM_EXTENSION_UNKNOWN;
                CopyrightBit = false;
                OriginalBit = false;
                EmphasisID = MPEG_EMPHASIS_UNKNOWN;
            }

            public void LoadFromByteArray(ReadOnlySpan<byte> data)
            {
                VersionID = (byte)((data[1] >> 3) & 3);
                LayerID = (byte)((data[1] >> 1) & 3);
                ProtectionBit = (data[1] & 1) != 1;
                BitRateID = (ushort)(data[2] >> 4);
                SampleRateID = (ushort)((data[2] >> 2) & 3);
                PaddingBit = ((data[2] >> 1) & 1) == 1;
                PrivateBit = (data[2] & 1) == 1;
                ModeID = (byte)((data[3] >> 6) & 3);
                ModeExtensionID = (byte)((data[3] >> 4) & 3);
                CopyrightBit = ((data[3] >> 3) & 1) == 1;
                OriginalBit = ((data[3] >> 2) & 1) == 1;
                EmphasisID = (byte)(data[3] & 3);
                m_size = -1;
            }

            /// <summary>
            /// Get MPEG layer name
            /// </summary>
            public ushort BitRate => MPEG_BIT_RATE[VersionID, LayerID, BitRateID];
            public ushort SampleRate => MPEG_SAMPLE_RATE[VersionID, SampleRateID];
            public int Padding => PaddingBit ? 1 : 0;


            public int Size
            {
                get
                {
                    if (m_size >= 1) return m_size;

                    if (MPEG_LAYER_I == LayerID)
                    {
                        m_size = (int)((Math.Floor(Coefficient * BitRate * 1000.0 / SampleRate) + Padding) * 4);
                    }
                    else // Layers II and III
                    {
                        m_size = (int)Math.Floor(Coefficient * BitRate * 1000.0 / SampleRate) + Padding;
                    }

                    return m_size;
                }
            }

            /// <summary>
            /// Get frame size coefficient
            /// https://stackoverflow.com/a/62539671
            /// </summary>
            public byte Coefficient
            {
                get
                {
                    if (MPEG_VERSION_1 == VersionID) return MPEG_LAYER_I == LayerID ? (byte)12 : (byte)144;
                    return LayerID switch
                    {
                        MPEG_LAYER_I => 12,
                        MPEG_LAYER_II => 144,
                        _ => 72
                    };
                }
            }

            public byte VBRDeviation
            {
                get
                {
                    if (MPEG_VERSION_1 == VersionID) return ModeID != MPEG_CM_MONO ? (byte)36 : (byte)21;
                    return ModeID != MPEG_CM_MONO ? (byte)21 : (byte)13;
                }
            }

            public ChannelsArrangement ChannelsArrangement
            {
                get
                {
                    return ModeID switch
                    {
                        MPEG_CM_STEREO => STEREO,
                        MPEG_CM_JOINT_STEREO => JOINT_STEREO,
                        MPEG_CM_DUAL_CHANNEL => DUAL_MONO,
                        MPEG_CM_MONO => MONO,
                        _ => UNKNOWN
                    };
                }
            }

            public double Duration => Size * 1.0 / BitRate * 8.0;
        } // FrameHeader class
#pragma warning restore S4487
#pragma warning restore CS0414 // Field is assigned but its value is never used

        public sealed class FrameParsingResult
        {
            public long AudioDataSize;
            public float AvgBitrate;
            public int BitrateWeight; // Number of samples the average has been calculated against
        }

        private static readonly MetaDataIOFactory.TagType[] SUPPORTED_METAS = [MetaDataIOFactory.TagType.ID3V2, MetaDataIOFactory.TagType.APE, MetaDataIOFactory.TagType.ID3V1];

        private VBRData vbrData = new();
        private FrameHeader FirstFrame = new();
        private readonly AudioFormat masterAudioFormat;
        private float avgBitrate;


        // ---------- INFORMATIVE INTERFACE IMPLEMENTATIONS & MANDATORY OVERRIDES

        public bool IsVBR => vbrData.Found;
        public double BitRate => getBitRate();
        public int BitDepth => -1; // Irrelevant for lossy formats
        public double Duration => getDuration();
        public ChannelsArrangement ChannelsArrangement => FirstFrame.ChannelsArrangement;
        public int SampleRate => FirstFrame.SampleRate;
        public string FileName { get; }

        public long AudioDataOffset { get; set; }
        public long AudioDataSize { get; set; }

        public AudioFormat AudioFormat
        {
            get
            {
                var codec = getCodec(FirstFrame.LayerID);
                var audioFormat = AudioDataIOFactory.GetInstance().GetFromIds(masterAudioFormat.ContainerId, codec);
                if (null == audioFormat)
                {
                    audioFormat = new AudioFormat(masterAudioFormat);
                    audioFormat.SpecifyCodec(codec);
                    AudioDataIOFactory.GetInstance().RegisterFormat(audioFormat);
                }
                return audioFormat;
            }
        }
        public int CodecFamily => AudioDataIOFactory.CF_LOSSY;

        /// <inheritdoc/>
        public MetaDataIOFactory.TagType[] GetSupportedMetas() => SUPPORTED_METAS;
        /// <inheritdoc/>
        public bool IsNativeMetadataRich => false;


        // ---------- CONSTRUCTORS & INITIALIZERS

        protected void resetData()
        {
            vbrData.Reset();
            FirstFrame.Reset();
            AudioDataOffset = -1;
            AudioDataSize = 0;
            avgBitrate = 0;
        }

        public MPEGaudio(string filePath, AudioFormat format)
        {
            this.FileName = filePath;
            masterAudioFormat = format;
            resetData();
        }

        // ********************* Auxiliary functions & voids ********************

        private static Format getCodec(int codecId)
        {
            if (codecsById.TryGetValue(codecId, out Tuple<short, byte> value))
            {
                return CodecsRegistry.GetInstance().GetFormat(value.Item1, value.Item2);
            }
            return Format.UNKNOWN_FORMAT;
        }

        public static bool IsValidFrameHeader(ReadOnlySpan<byte> data)
        {
            if (data.Length < 4) return false;

            // Check for valid frame header
            return !(
                data[0] != 0xFF ||                                  // First 11 bits are set
                (data[1] & 0xE0) != 0xE0 ||                         // First 11 bits are set
                ((data[1] >> 3) & 3) == MPEG_VERSION_UNKNOWN ||     // MPEG version > 1
                ((data[1] >> 1) & 3) == MPEG_LAYER_UNKNOWN ||       // Layer I, II or III
                (data[2] & 0xF0) == 0xF0 ||                         // Bitrate index is not 'bad'
                (data[2] & 0xF0) == 0 ||                            // Bitrate index is not 'free'
                ((data[2] >> 2) & 3) == MPEG_SAMPLE_RATE_UNKNOWN || // Sampling rate is not 'reserved'
                (data[3] & 3) == MPEG_EMPHASIS_UNKNOWN              // Emphasis is not 'reserved'
                );
        }

        /// <summary>
        /// Get bit rate, calculate average bit rate if VBR header found
        /// </summary>
        private double getBitRate()
        {
            if (vbrData.Found && vbrData.Frames > 0)
                return Math.Round(
                            ((double)vbrData.Bytes / vbrData.Frames - FirstFrame.Padding) *
                            FirstFrame.SampleRate / FirstFrame.Coefficient
                            / 1000.0
                    );

            return avgBitrate;
        }

        private static VBRData getXingInfo(Stream source)
        {
            VBRData result = new VBRData();
            byte[] data = new byte[8];

            result.Found = true;
            result.ID = VBR_ID_XING.ToCharArray();
            source.Seek(4, SeekOrigin.Current);
            if (source.Read(data, 0, 8) < 8) return result;

            result.Frames =
                data[0] * 0x1000000 +
                data[1] * 0x10000 +
                data[2] * 0x100 +
                data[3];
            result.Bytes =
                data[4] * 0x1000000 +
                data[5] * 0x10000 +
                data[6] * 0x100 +
                data[7];

            source.Seek(103, SeekOrigin.Current);

            if (source.Read(data, 0, 1) < 1) return result;
            result.Scale = data[0];
            if (source.Read(data, 0, 8) < 8) return result;
            result.VendorID = Utils.Latin1Encoding.GetString(data, 0, 8);

            return result;
        }

        private static VBRData getFhGInfo(Stream source)
        {
            VBRData result = new VBRData();
            Span<byte> data = stackalloc byte[9];

            // Extract FhG VBR info at given position
            result.Found = true;
            result.ID = VBR_ID_FHG.ToCharArray();
            source.Seek(5, SeekOrigin.Current);
            if (source.Read(data) < 9) return result;

            result.Scale = data[0];
            result.Bytes =
                data[1] * 0x1000000 +
                data[2] * 0x10000 +
                data[3] * 0x100 +
                data[4];
            result.Frames =
                data[5] * 0x1000000 +
                data[6] * 0x10000 +
                data[7] * 0x100 +
                data[8];

            result.VendorID = "";

            return result;
        }

        private static VBRData findVBR(Stream source, long position)
        {
            Span<byte> data = stackalloc byte[4];

            // Check for VBR header at given position
            source.Seek(position, SeekOrigin.Begin);

            if (4 == source.Read(data))
            {
                string vbrId = Utils.Latin1Encoding.GetString(data);
                switch (vbrId)
                {
                    case VBR_ID_XING:
                        return getXingInfo(source);
                    case VBR_ID_FHG:
                        return getFhGInfo(source);
                }
            }

            var result = new VBRData();
            result.Reset();
            return result;
        }

        private double getDuration()
        {
            if (!FirstFrame.Found) return 0;
            if (avgBitrate < 0.1) return 0;

            if (vbrData.Found && vbrData.Frames > 0)
                return vbrData.Frames * FirstFrame.Coefficient * 8.0 * 1000.0 / FirstFrame.SampleRate;

            return AudioDataSize * 1.0 / avgBitrate * 8.0;
        }

        public static bool HasValidFrame(Stream source)
        {
            VBRData dummyVbr = null; // Skips bitrate check
            return findFirstFrame(source, ref dummyVbr, null).Found;
        }

        /// <summary>
        /// Find next MPEG frame starting from a given MPEG frame
        /// </summary>
        private static FrameHeader findNextFrame(Stream source, FrameHeader startingFrame, Span<byte> buffer)
        {
            FrameHeader result = new FrameHeader();
            result.Reset();

            source.Seek(startingFrame.Offset + startingFrame.Size, SeekOrigin.Begin);
            if (source.Read(buffer) < 4 || !IsValidFrameHeader(buffer)) return result;

            result.LoadFromByteArray(buffer);
            result.Offset = source.Position - 4;
            result.Found = true;
            return result;
        }

        /// <summary>
        /// Look for a first valid MPEG frame starting from current Stream position
        /// Stop if nothing found after looking on 30% of audio data size, starting from initial source position
        /// </summary>
        /// <param name="source">Stream to use</param>
        /// <param name="oVBR">VBR data, if any (may be null)</param>
        /// <param name="sizeInfo">File size info</param>
        /// <returns>MPEG frame header; Found property true if found; false if not</returns>
        private static FrameHeader findFirstFrame(Stream source, ref VBRData oVBR, SizeInfo sizeInfo)
        {
            FrameHeader result = new FrameHeader();
            Span<byte> buffer = stackalloc byte[4];
            Span<byte> singleBuffer = stackalloc byte[1];
            long sourceOffset = source.Position;

            if (source.Read(buffer) < 4) return result;
            result.Found = IsValidFrameHeader(buffer);

            /*
             * Many things can actually be found before a proper MP3 header :
             *    - Padding with 0x55, 0xAA and even 0xFF bytes
             *    - RIFF header declaring either MP3 or WAVE data
             *    - Xing encoder-specific frame
             *    - One of the above with a few "parasite" bytes before their own header
             *
             * The most solid way to deal with all of them is to "scan" the file until proper MP3 header is found.
             * This method may not the be fastest, but ensures audio data is actually detected, whatever garbage lies before
             */
            if (!result.Found && buffer[0] == buffer[1] && buffer[1] == buffer[2] && buffer[2] == buffer[3])
            {
                // "Quick win" for files starting with padding bytes
                // 4 identical bytes => file starts with padding bytes => Skip padding
                long paddingEndOffset = StreamUtils.TraversePadding(source);
                source.Seek(paddingEndOffset, SeekOrigin.Begin);

                // If padding uses 0xFF bytes, take one step back in case header lies there
                if (0xFF == buffer[0]) source.Seek(-1, SeekOrigin.Current);

                if (source.Read(buffer) < 4) return result;
                result.Found = IsValidFrameHeader(buffer);
            }

            long id3v2Size = sizeInfo?.ID3v2Size ?? 0;
            long limit = (long)Math.Round((source.Length - id3v2Size) * 0.3);
            limit += sourceOffset > 0 ? sourceOffset : id3v2Size;
            limit = Math.Min(limit, source.Length);
            int iterations = 0;
            while (source.Position < limit)
            {
                // If above method fails, blindly look for the first frame header
                // Look for the beginning of the header (2nd byte is variable, so it cannot be searched using a static value)
                while (!result.Found && source.Position < limit)
                {
                    do
                    {
                        // Just advance the stream
                        if (source.Read(singleBuffer) < 1) return result;
                    } while (singleBuffer[0] != 0xff && source.Position < limit);

                    source.Seek(-1, SeekOrigin.Current);
                    if (source.Read(buffer) < 4) break;
                    result.Found = IsValidFrameHeader(buffer);
                }

                // Valid header candidate found
                // => let's see if it is a legit MP3 header by using its Size descriptor to find the next header
                // which in turn should at least share the same version ID and layer
                if (result.Found)
                {
                    result.LoadFromByteArray(buffer);
                    result.Offset = source.Position - 4;

                    // One single frame to analyze
                    if (0 == iterations && source.Length <= result.Offset + result.Size) break;

                    FrameHeader nextFrame = findNextFrame(source, result, buffer);
                    result.Found = nextFrame.Found;

                    if (result.Found && result.LayerID == nextFrame.LayerID && result.VersionID == nextFrame.VersionID)
                    {
                        source.Seek(result.Offset + 4, SeekOrigin.Begin); // Success ! Go back to header candidate position
                        break;
                    }

                    // Restart looking for a candidate
                    source.Seek(result.Offset + 1, SeekOrigin.Begin);
                }
                else
                {
                    if (source.Position < limit) source.Seek(-3, SeekOrigin.Current);
                }

                result.Found = false;
                iterations++;
            }

            if (result.Found && oVBR != null)
            {
                // Look for VBR signature
                oVBR = findVBR(source, result.Offset + result.VBRDeviation);

                // If no VBR found, examine the next header to make sure mode and bitrate are consistent
                if (oVBR.Found) return result;

                FrameHeader nextFrame = findNextFrame(source, result, buffer);
                if (!nextFrame.Found) return result;

                bool sameBase = result.LayerID == nextFrame.LayerID && result.VersionID == nextFrame.VersionID;
                bool sameProperties = result.ModeID == nextFrame.ModeID && result.BitRateID == nextFrame.BitRateID;

                if (!sameBase) result.Found = false;
                else if (!sameProperties)
                {
                    // First and second headers contradict each other => sample the first 10 headers
                    // and get the most frequent mode and bitrate
                    List<FrameHeader> headers = new List<FrameHeader>
                    {
                        result,
                        nextFrame
                    };
                    for (int i = 0; i < 8; i++)
                    {
                        FrameHeader aFrame = findNextFrame(source, result, buffer);
                        if (aFrame.Found) headers.Add(aFrame);
                    }
                    byte finalModeId = headers.GroupBy(x => x.ModeID)
                        .Select(x => new { Mode = x.Key, Count = x.Count() })
                        .OrderByDescending(x => x.Count)
                        .First().Mode;
                    ushort finalBitrateId = headers.GroupBy(x => x.BitRateID)
                        .Select(x => new { BitRateID = x.Key, Count = x.Count() })
                        .OrderByDescending(x => x.Count)
                        .First().BitRateID;
                    result.ModeID = finalModeId;
                    result.BitRateID = finalBitrateId;
                }
            }

            return result;
        }

        private static FrameParsingResult parseExactAudioDataSize(BufferedBinaryReader reader, FrameHeader firstFrame)
        {
            Span<byte> buffer = stackalloc byte[4];
            var bitrates = new List<float> { firstFrame.BitRate };
            long topOffset = 0;
            reader.Seek(firstFrame.Offset, SeekOrigin.Begin);
            FrameHeader nextFrame = findNextFrame(reader, firstFrame, buffer);
            while (nextFrame.Found)
            {
                bitrates.Add(nextFrame.BitRate);
                topOffset = nextFrame.Offset + nextFrame.Size;
                nextFrame = findNextFrame(reader, nextFrame, buffer);
            }

            return new FrameParsingResult
            {
                AudioDataSize = topOffset - firstFrame.Offset,
                AvgBitrate = bitrates.Average(),
                BitrateWeight = bitrates.Count
            };
        }

        public bool Read(Stream source, SizeInfo sizeNfo, MetaDataIO.ReadTagParams readParams)
        {
            resetData();

            BufferedBinaryReader reader = new BufferedBinaryReader(source);

            reader.Seek(sizeNfo.ID3v2Size, SeekOrigin.Begin);
            FirstFrame = findFirstFrame(reader, ref vbrData, sizeNfo);

            if (!FirstFrame.Found)
            {
                resetData();
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "Could not detect MPEG Audio header starting @ " + sizeNfo.ID3v2Size);
                return false;
            }
            avgBitrate = FirstFrame.BitRate;
            AudioDataOffset = FirstFrame.Offset;

            // Raw audio data size
            AudioDataSize = sizeNfo.FileSize - sizeNfo.APESize - sizeNfo.ID3v1Size - AudioDataOffset;
            if (!readParams.Params.MP3_parseExactDuration) return true;

            var parsingResult = parseExactAudioDataSize(reader, FirstFrame);
            IList<FrameParsingResult> results = new List<FrameParsingResult> { parsingResult };
            var altSize = parsingResult.AudioDataSize;

            // If too much difference between rough size and precise size, look for other MPEG streams
            // (some files might have multiple streams, even if it's not spec-compliant)
            var failsafe = 20;
            while (AudioDataSize > altSize * 1.5 && failsafe-- > 0)
            {
                var nextFrame = findFirstFrame(reader, ref vbrData, sizeNfo);
                if (!nextFrame.Found) continue;

                parsingResult = parseExactAudioDataSize(reader, nextFrame);
                altSize += parsingResult.AudioDataSize;
                results.Add(parsingResult);
            }

            var weighedAverages = results.Sum(r => r.AvgBitrate * r.BitrateWeight);
            var allWeights = results.Sum(r => r.BitrateWeight);
            avgBitrate = weighedAverages / allWeights;

            AudioDataSize = altSize;

            return true;
        }
    }
}
