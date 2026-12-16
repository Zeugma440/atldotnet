using System.IO;
using static ATL.AudioData.AudioDataManager;
using Commons;
using static ATL.ChannelsArrangements;
using System.Collections.Generic;
using System;
using System.Buffers.Binary;

namespace ATL.AudioData.IO
{
    /// <summary>
    /// Class for True Audio files manipulation (extensions : .TTA)
    ///
    /// NB : Only supports TTA1
    /// </summary>
	class TTA : IAudioDataIO
    {
        private static readonly byte[] TTA_SIGNATURE = Utils.Latin1Encoding.GetBytes("TTA1");

        private static readonly List<MetaDataIOFactory.TagType> SUPPORTED_METAS = new List<MetaDataIOFactory.TagType> { MetaDataIOFactory.TagType.ID3V2, MetaDataIOFactory.TagType.APE, MetaDataIOFactory.TagType.ID3V1 };

        // Private declarations
        private uint bitsPerSample;
        private uint sampleRate;
        private uint samplesSize;


        // Public declarations
        public uint Samples => samplesSize;

        // ---------- INFORMATIVE INTERFACE IMPLEMENTATIONS & MANDATORY OVERRIDES
        
        /// <inheritdoc/>
        public int SampleRate => (int)sampleRate;
        /// <inheritdoc/>
        public bool IsVBR => false;
        /// <inheritdoc/>
        public AudioFormat AudioFormat { get; }
        /// <inheritdoc/>
        public int CodecFamily => AudioDataIOFactory.CF_LOSSY;
        /// <inheritdoc/>
        public string FileName { get; }
        /// <inheritdoc/>
        public double BitRate { get; private set; }
        /// <inheritdoc/>
        public int BitDepth => (int)bitsPerSample;
        /// <inheritdoc/>
        public double Duration { get; private set; }
        /// <inheritdoc/>
        public ChannelsArrangement ChannelsArrangement { get; private set; }

        /// <inheritdoc/>
        public List<MetaDataIOFactory.TagType> GetSupportedMetas() => SUPPORTED_METAS;
        /// <inheritdoc/>
        public bool IsNativeMetadataRich => false;
        /// <inheritdoc/>
        public long AudioDataOffset { get; set; }
        /// <inheritdoc/>
        public long AudioDataSize { get; set; }


        // ---------- CONSTRUCTORS & INITIALIZERS

        private void resetData()
        {
            Duration = 0;
            BitRate = 0;

            bitsPerSample = 0;
            sampleRate = 0;
            samplesSize = 0;

            AudioDataOffset = -1;
            AudioDataSize = 0;
        }

        public TTA(string filePath, AudioFormat format)
        {
            this.FileName = filePath;
            AudioFormat = format;
            resetData();
        }


        // ---------- SUPPORT METHODS

        public static bool IsValidHeader(ReadOnlySpan<byte> data)
        {
            return data.StartsWith(TTA_SIGNATURE);
        }

        public bool Read(Stream source, SizeInfo sizeNfo, MetaDataIO.ReadTagParams readParams)
        {
            resetData();
            source.Seek(sizeNfo.ID3v2Size, SeekOrigin.Begin);

            bool result = false;

            byte[] buffer = new byte[4];
            if (source.Read(buffer, 0, buffer.Length) < buffer.Length) return false;
            if (IsValidHeader(buffer))
            {
                AudioDataOffset = source.Position - 4;
                AudioDataSize = sizeNfo.FileSize - sizeNfo.APESize - sizeNfo.ID3v1Size - AudioDataOffset;

                source.Seek(2, SeekOrigin.Current); // audio format
                if (source.Read(buffer, 0, 2) < 2) return false;
                ChannelsArrangement = GuessFromChannelNumber(BinaryPrimitives.ReadUInt16LittleEndian(buffer));
                if (source.Read(buffer, 0, 2) < 2) return false;
                bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(buffer);
                if (source.Read(buffer, 0, 4) < 4) return false;
                sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(buffer);
                if (source.Read(buffer, 0, 4) < 4) return false;
                samplesSize = BinaryPrimitives.ReadUInt32LittleEndian(buffer);
                source.Seek(4, SeekOrigin.Current); // CRC

                BitRate = (sizeNfo.FileSize - sizeNfo.TotalTagSize) * 8.0 / (samplesSize * 1000.0 / sampleRate);
                Duration = samplesSize * 1000.0 / sampleRate;

                result = true;
            }

            return result;
        }


    }
}
