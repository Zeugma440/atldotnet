using System;
using System.IO;
using static ATL.AudioData.AudioDataManager;
using Commons;
using static ATL.ChannelsArrangements;
using System.Buffers.Binary;
using ATL.Registries;

namespace ATL.AudioData.IO
{
    /// <summary>
    /// Class for Quite OK Audio files manipulation (extension : .QOA)
    /// </summary>
	class QOA : IAudioDataIO
    {
        public static readonly byte[] QOA_ID = "qoaf"u8.ToArray();

        private static readonly MetaDataIOFactory.TagType[] SUPPORTED_METAS = []; // No clue


        // ---------- INFORMATIVE INTERFACE IMPLEMENTATIONS & MANDATORY OVERRIDES

        public int SampleRate {get; private set; }
        public bool IsVBR => false;
        public AudioFormat AudioFormat { get; }
        public int CodecFamily => AudioDataIOFactory.CF_LOSSY;
        public string FileName { get; }

        public double BitRate { get; private set; }

        public int BitDepth => -1; // Irrelevant for lossy formats
        public double Duration { get; private set; }

        public ChannelsArrangement ChannelsArrangement { get; private set; }

        /// <inheritdoc/>
        public MetaDataIOFactory.TagType[] GetSupportedMetas() => SUPPORTED_METAS;
        /// <inheritdoc/>
        public bool IsNativeMetadataRich => false;
        public long AudioDataOffset { get; set; }
        public long AudioDataSize { get; set; }


        // ---------- CONSTRUCTORS & INITIALIZERS

        private void resetData()
        {
            Duration = 0;
            BitRate = 0;

            AudioDataOffset = -1;
            AudioDataSize = 0;
        }

        public QOA(string filePath, AudioFormat format)
        {
            this.FileName = filePath;
            AudioFormat = AudioDataIOFactory.GetInstance().GetAudioFormatInstance(format, CodecsRegistry.GetInstance().GetFormat(AudioCodecs.QOA));
            resetData();
        }


        // ---------- SUPPORT METHODS

        public static bool IsValidHeader(ReadOnlySpan<byte> data)
        {
            return data.StartsWith(QOA_ID);
        }

        public bool Read(Stream source, SizeInfo sizeNfo, MetaDataIO.ReadTagParams readParams)
        {
            Span<byte> buffer = stackalloc byte[4];

            resetData();
            source.Seek(sizeNfo.ID3v2Size, SeekOrigin.Begin);

            if (source.Read(buffer[..4]) < 4) return false;
            if (!IsValidHeader(buffer)) return false;
            
            if (source.Read(buffer[..4]) < 4) return false;
            var samplesPerChannel = BinaryPrimitives.ReadUInt32BigEndian(buffer);

            AudioDataOffset = source.Position;
            AudioDataSize = sizeNfo.FileSize - sizeNfo.APESize - sizeNfo.ID3v1Size - AudioDataOffset;

            // Take a look at the first frame
            if (source.Read(buffer[..4]) < 4) return false;
            byte nbChannels = buffer[0];
            SampleRate = (int)SpanUtils.DecodeBEUInt24(buffer, 1); // Hz

            ChannelsArrangement = nbChannels switch {
                1 => MONO,
                2 => STEREO,
                3 => ISO_3_0_0,
                4 => ISO_2_2_0,
                5 => ISO_3_2_0,
                6 => ISO_3_2_1,
                7 => ISO_3_3_1,
                8 => ISO_3_4_1,
                _ => UNKNOWN,
            };

            Duration = samplesPerChannel / nbChannels * 1000.0 / SampleRate;
            BitRate = 8 * AudioDataSize / Duration;

            return true;
        }
    }
}
