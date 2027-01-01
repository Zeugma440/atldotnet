using System;
using System.IO;
using ATL.Logging;
using static ATL.AudioData.AudioDataManager;
using Commons;
using System.Text;
using static ATL.ChannelsArrangements;
using static ATL.TagData;
using ATL.Registries;
using System.Threading.Tasks;

namespace ATL.AudioData.IO
{
    /// <summary>
    /// Class for GameBoy Sound files manipulation (extensions : .GBS)
    /// </summary>
    partial class GBS : MetaDataIO, IAudioDataIO
    {
        private static readonly byte[] GBS_SIGNATURE = "GBS"u8.ToArray();
        
        private static readonly MetaDataIOFactory.TagType[] SUPPORTED_METAS = [MetaDataIOFactory.TagType.NATIVE];


        // Standard fields
        private SizeInfo sizeInfo;


        // ---------- INFORMATIVE INTERFACE IMPLEMENTATIONS & MANDATORY OVERRIDES

        // AudioDataIO
        /// <inheritdoc/>
        public int SampleRate => -1; // Irrelevant for that format
        /// <inheritdoc/>
        public bool IsVBR => false;
        /// <inheritdoc/>
        public AudioFormat AudioFormat { get; }
        /// <inheritdoc/>
        public int CodecFamily => AudioDataIOFactory.CF_SYNTHESIZED;
        /// <inheritdoc/>
        public string FileName { get; }
        /// <inheritdoc/>
        public double BitRate => -1; // Can't be calculated as audio data has to be eun with a GameBoy emulator
        /// <inheritdoc/>
        public int BitDepth => 16;
        /// <inheritdoc/>
        public double Duration => 0; // Can't be calculated as audio data has to be eun with a GameBoy emulator
        /// <inheritdoc/>
        public ChannelsArrangement ChannelsArrangement => STEREO;
        /// <inheritdoc/>
        public long AudioDataOffset { get; set; }
        /// <inheritdoc/>
        public long AudioDataSize { get; set; }
        /// <inheritdoc/>
        public MetaDataIOFactory.TagType[] GetSupportedMetas() => SUPPORTED_METAS;
        /// <inheritdoc/>
        public bool IsNativeMetadataRich => false;
        /// <inheritdoc/>
        protected override bool supportsAdditionalFields => false;

        // IMetaDataIO
        protected override int getDefaultTagOffset()
        {
            return TO_BUILTIN;
        }
        protected override MetaDataIOFactory.TagType getImplementedTagType()
        {
            return MetaDataIOFactory.TagType.NATIVE;
        }
        protected override Field getFrameMapping(string zone, string ID, byte tagVersion)
        {
            throw new NotImplementedException();
        }


        // ---------- CONSTRUCTORS & INITIALIZERS

        private void resetData()
        {
            // Reset variables
            AudioDataOffset = -1;
            AudioDataSize = 0;

            ResetData();
        }

        public GBS(string filePath, AudioFormat format)
        {
            this.FileName = filePath;
            AudioFormat = AudioDataIOFactory.GetInstance().GetAudioFormatInstance(format, CodecsRegistry.GetInstance().GetFormat(AudioCodecs.GBS));
            resetData();
        }

        public static bool IsValidHeader(ReadOnlySpan<byte> data)
        {
            return data.StartsWith(GBS_SIGNATURE);
        }


        // === PRIVATE METHODS ===

        private static bool readHeader(BufferedBinaryReader source)
        {
            if (!IsValidHeader(source.ReadBytes(GBS_SIGNATURE.Length)))
            {
                LogDelegator.GetLogDelegate()(Log.LV_ERROR, "Not a GBS file");
                return false;
            }
            return true;
        }


        // === PUBLIC METHODS ===

        public bool Read(Stream source, SizeInfo sizeNfo, ReadTagParams readParams)
        {
            sizeInfo = sizeNfo;

            return read(source, readParams) != IMetaDataIO.ReadStatus.KO;
        }

        protected override IMetaDataIO.ReadStatus read(Stream source, ReadTagParams readParams)
        {
            resetData();
            AudioDataOffset = 0;
            AudioDataSize = sizeInfo.FileSize; // Can't really separate header data from audio data

            source.Seek(0, SeekOrigin.Begin);
            BufferedBinaryReader bufferedSource = new BufferedBinaryReader(source); // Optimize parsing speed

            if (!readHeader(bufferedSource)) return IMetaDataIO.ReadStatus.KO;

            bufferedSource.Seek(13, SeekOrigin.Current); // Version, Number of songs, First song, Adresses, Timer bytes

            if (readParams.PrepareForWriting)
            {
                structureHelper.AddZone(bufferedSource.Position, 96, isDeletable:false, resizable:false);
            }
            string str = Utils.StripEndingZeroChars(Encoding.UTF8.GetString(bufferedSource.ReadBytes(32))).Trim();
            tagData.IntegrateValue(Field.TITLE, str);
            str = Utils.StripEndingZeroChars(Encoding.UTF8.GetString(bufferedSource.ReadBytes(32))).Trim();
            tagData.IntegrateValue(Field.ARTIST, str);
            str = Utils.StripEndingZeroChars(Encoding.UTF8.GetString(bufferedSource.ReadBytes(32))).Trim();
            tagData.IntegrateValue(Field.COPYRIGHT, str);

            return IMetaDataIO.ReadStatus.OK;
        }

        protected override int write(TagData tag, Stream s, string zone, WriteTagParams writeParams)
        {
            StreamUtils.WriteBytes(s, Utils.BuildStrictLengthStringBytes(tag[Field.TITLE], 32, 0, Encoding.UTF8));
            StreamUtils.WriteBytes(s, Utils.BuildStrictLengthStringBytes(tag[Field.ARTIST], 32, 0, Encoding.UTF8));
            StreamUtils.WriteBytes(s, Utils.BuildStrictLengthStringBytes(tag[Field.COPYRIGHT], 32, 0, Encoding.UTF8));
            return 3;
        }

         // Specific implementation for conservation of fields that are required for playback
        [Zomp.SyncMethodGenerator.CreateSyncVersion]
        public override async Task<bool> RemoveAsync(Stream s, WriteTagParams args)
        {
            TagData tag = prepareRemove();
            return await WriteAsync(s, tag, args);
        }

        private TagData prepareRemove()
        {
            TagData result = new TagData();
            result.IntegrateValue(Field.TITLE, "");
            result.IntegrateValue(Field.ARTIST, "");
            result.IntegrateValue(Field.COPYRIGHT, "");
            return result;
        }
    }

}
