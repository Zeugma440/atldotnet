#nullable enable
using ATL.AudioData.IO;
using ATL.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace ATL.AudioData
{
    /// <summary>
    /// Factory for audio data readers
    /// </summary>
    public class AudioDataIOFactory : Factory<AudioFormat>
    {
        // Codec families
        /// <summary>
        /// Streamed, lossy data
        /// </summary>
        public const byte CF_LOSSY = 0;
        /// <summary>
        /// Streamed, lossless data
        /// </summary>
        public const byte CF_LOSSLESS = 1;
        /// <summary>
        /// Sequenced with embedded sound library
        /// </summary>
        public const byte CF_SEQ_WAV = 2;
        /// <summary>
        /// Sequenced with codec or hardware-dependent sound library
        /// </summary>
        public const byte CF_SEQ = 3;
        /// <summary>
        /// The file synthesizes its own sounds
        /// </summary>
        public const byte CF_SYNTHESIZED = 4;

        /// <summary>
        /// Max number of alternate formats having the same file extension
        /// </summary>
        public const byte MAX_ALTERNATES = 2;

        internal const string IN_MEMORY = "in-memory";

        // Codec IDs
#pragma warning disable CS1591 // Missing XML comment
        public const byte CID_MPEG = 1;
        public const byte CID_OGG = 2;
        public const byte CID_MPC = 3;
        public const byte CID_FLAC = 4;
        public const byte CID_APE = 5;
        public const byte CID_WMA = 6;
        public const byte CID_MIDI = 7;
        public const byte CID_AAC = 8;
        public const byte CID_AC3 = 9;
        public const byte CID_OFR = 10;
        public const byte CID_WAVPACK = 11;
        public const byte CID_WAV = 12;
        public const byte CID_PSF = 13;
        public const byte CID_SPC = 14;
        public const byte CID_DTS = 15;
        public const byte CID_VQF = 16;
        public const byte CID_TTA = 17;
        public const byte CID_DSF = 18;
        public const byte CID_TAK = 19;
        public const byte CID_MOD = 20;
        public const byte CID_S3M = 21;
        public const byte CID_XM = 22;
        public const byte CID_IT = 23;
        public const byte CID_AIFF = 24;
        public const byte CID_VGM = 25;
        public const byte CID_GYM = 26;
        public const byte CID_MP4 = 27;
        public const byte CID_AA = 28;
        public const byte CID_CAF = 29;
        public const byte CID_MKA = 30;
        public const byte CID_DFF = 31;
        public const byte CID_QOA = 32;
        public const byte CID_GBS = 33;
#pragma warning restore CS1591 // Missing XML comment

        // The instance of this factory
        private static AudioDataIOFactory? theFactory = null;

        private static readonly Lock singletonLockable = new();
        private static readonly Lock fbiLockable = new();

        private readonly Dictionary<int, AudioFormat> formatsById = [];

        // ------------------------------------------------------------------------------------------

        /// <summary>
        /// Gets the instance of this factory (Singleton pattern)
        /// </summary>
        /// <returns>Instance of the AudioReaderFactory of the application</returns>
        public static AudioDataIOFactory GetInstance()
        {
            if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException("Big-endian based platforms are not supported by ATL");

            lock (singletonLockable)
            {
                if (null != theFactory) return theFactory;
                theFactory = new AudioDataIOFactory
                {
                    formatListByExt = new Dictionary<string, IList<AudioFormat>>(),
                    formatListByMime = new Dictionary<string, IList<AudioFormat>>()
                };

                AudioFormat tempFmt = new AudioFormat(CID_MPEG, "MPEG-1 Audio", "MPEG");
                tempFmt.AddMimeType("audio/mp3");
                tempFmt.AddMimeType("audio/mpeg");
                tempFmt.AddMimeType("audio/x-mpeg");
                tempFmt.AddExtension(".mp1");
                tempFmt.AddExtension(".mp2");
                tempFmt.AddExtension(".mp3");
                tempFmt.CheckHeader = MPEGaudio.IsValidFrameHeader;
                tempFmt.SearchHeader = MPEGaudio.HasValidFrame;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_OGG, "OGG", "OGG");
                tempFmt.AddMimeType("audio/ogg");
                tempFmt.AddMimeType("audio/vorbis");
                tempFmt.AddMimeType("audio/opus");
                tempFmt.AddMimeType("audio/ogg;codecs=opus");
                tempFmt.AddMimeType("audio/speex");
                tempFmt.AddMimeType("audio/x-speex");
                tempFmt.AddExtension(".ogg");
                tempFmt.AddExtension(".oga");
                tempFmt.AddExtension(".opus");
                tempFmt.AddExtension(".spx");
                tempFmt.CheckHeader = Ogg.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_MPC, "Musepack / MPEGplus", "MPC");
                tempFmt.AddMimeType("audio/x-musepack");
                tempFmt.AddMimeType("audio/musepack");
                tempFmt.AddExtension(".mp+");
                tempFmt.AddExtension(".mpc");
                tempFmt.CheckHeader = MPEGplus.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_WMA, "Windows Media Audio", "WMA");
                tempFmt.AddMimeType("audio/x-ms-wma");
                tempFmt.AddMimeType("video/x-ms-asf");
                tempFmt.AddExtension(".asf");
                tempFmt.AddExtension(".wma");
                tempFmt.CheckHeader = WMA.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_AAC, "Advanced Audio Coding", "AAC");
                tempFmt.AddMimeType("audio/aac");
                tempFmt.AddExtension(".aac");
                tempFmt.CheckHeader = AAC.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_MP4, "MPEG-4 Part 14", "MPEG-4");
                tempFmt.AddMimeType("audio/mp4");
                tempFmt.AddMimeType("audio/mp4a-latm");
                tempFmt.AddMimeType("audio/vnd.audible.aax");
                tempFmt.AddExtension(".mp4");
                tempFmt.AddExtension(".m4a");
                tempFmt.AddExtension(".m4b");
                tempFmt.AddExtension(".m4p");
                tempFmt.AddExtension(".m4r");
                tempFmt.AddExtension(".m4v");
                tempFmt.AddExtension(".aax");
                tempFmt.AddExtension(".3gp");
                tempFmt.AddExtension(".3gpp");
                tempFmt.AddExtension(".mov");
                tempFmt.CheckHeader = MP4.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_AC3, "Dolby Digital", "Dolby");
                tempFmt.AddMimeType("audio/ac3");
                tempFmt.AddExtension(".ac3");
                tempFmt.CheckHeader = AC3.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_DTS, "Digital Theatre System", "DTS");
                tempFmt.AddMimeType("audio/vnd.dts");
                tempFmt.AddMimeType("audio/vnd.dts.hd");
                tempFmt.AddExtension(".dts");
                tempFmt.CheckHeader = DTS.IsValidHeader;
                tempFmt.Readable = false;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_VQF, "TwinVQ");
                tempFmt.AddExtension(".vqf");
                tempFmt.AddMimeType("audio/x-twinvq");
                tempFmt.CheckHeader = TwinVQ.IsValidHeader;
                tempFmt.Readable = false;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_FLAC, "Free Lossless Audio Codec", "FLAC");
                tempFmt.AddMimeType("audio/flac");
                tempFmt.AddMimeType("audio/x-flac");
                tempFmt.AddMimeType("audio/x-ogg");
                tempFmt.AddExtension(".flac");
                tempFmt.CheckHeader = FlacHelper.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_APE, "Monkey's Audio", "APE");
                tempFmt.AddMimeType("audio/ape");
                tempFmt.AddMimeType("audio/x-ape");
                tempFmt.AddExtension(".ape");
                tempFmt.CheckHeader = APE.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_OFR, "OptimFROG");
                tempFmt.AddMimeType("audio/ofr");
                tempFmt.AddMimeType("audio/x-ofr");
                tempFmt.AddExtension(".ofr");
                tempFmt.AddExtension(".ofs");
                tempFmt.CheckHeader = OptimFrog.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_WAVPACK, "WAVPack");
                tempFmt.AddMimeType("audio/x-wavpack");
                tempFmt.AddMimeType("audio/wavpack");
                tempFmt.AddExtension(".wv");
                tempFmt.CheckHeader = WAVPack.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_WAV, "PCM (uncompressed audio)", "WAV");
                tempFmt.AddMimeType("audio/x-wav");
                tempFmt.AddMimeType("audio/wav");
                tempFmt.AddExtension(".wav");
                tempFmt.AddExtension(".bwf");
                tempFmt.AddExtension(".bwav");
                tempFmt.CheckHeader = WAV.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_MIDI, "Musical Instruments Digital Interface", "MIDI");
                tempFmt.AddMimeType("audio/mid");
                tempFmt.AddExtension(".mid");
                tempFmt.AddExtension(".midi");
                tempFmt.CheckHeader = Midi.IsValidHeader;
                tempFmt.SearchHeader = Midi.FindValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_DSF, "Direct Stream Digital Interchange File Format (Sony)", "DSF");
                tempFmt.AddMimeType("audio/dsf");
                tempFmt.AddMimeType("audio/x-dsf");
                tempFmt.AddMimeType("audio/dsd");
                tempFmt.AddMimeType("audio/x-dsd");
                tempFmt.AddExtension(".dsf");
                tempFmt.AddExtension(".dsd");
                tempFmt.CheckHeader = DSF.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_DFF, "Direct Stream Digital Stream File (Philips)", "DFF");
                tempFmt.AddMimeType("audio/dff");
                tempFmt.AddMimeType("audio/x-dff");
                tempFmt.AddExtension(".dff");
                tempFmt.CheckHeader = DFF.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_PSF, "Portable Sound Format", "PSF");
                tempFmt.AddMimeType("audio/psf");   // Unofficial
                tempFmt.AddMimeType("audio/x-psf"); // Unofficial
                tempFmt.AddExtension(".psf");
                tempFmt.AddExtension(".psf1");
                tempFmt.AddExtension(".minipsf");
                tempFmt.AddExtension(".minipsf1");
                tempFmt.AddExtension(".psf2");
                tempFmt.AddExtension(".minipsf2");
                tempFmt.AddExtension(".ssf");
                tempFmt.AddExtension(".minissf");
                tempFmt.AddExtension(".dsf");
                tempFmt.AddExtension(".minidsf");
                tempFmt.AddExtension(".gsf");
                tempFmt.AddExtension(".minigsf");
                tempFmt.AddExtension(".qsf");
                tempFmt.AddExtension(".miniqsf");
                tempFmt.AddExtension(".ncsf");
                tempFmt.AddExtension(".minincsf");
                tempFmt.AddExtension(".usf");
                tempFmt.AddExtension(".miniusf");
                tempFmt.AddExtension(".2sf");
                tempFmt.AddExtension(".mini2sf");
                tempFmt.CheckHeader = PSF.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_SPC, "SPC700 Sound Files", "SPC");
                tempFmt.AddMimeType("audio/spc");   // Unofficial
                tempFmt.AddMimeType("audio/x-spc"); // Unofficial
                tempFmt.AddExtension(".spc");
                tempFmt.CheckHeader = SPC.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_TTA, "True Audio");
                tempFmt.AddMimeType("audio/tta");
                tempFmt.AddMimeType("audio/x-tta");
                tempFmt.AddExtension(".tta");
                tempFmt.CheckHeader = TTA.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_TAK, "Tom's lossless Audio Kompressor", "TAK");
                tempFmt.AddMimeType("audio/tak");   // Unofficial
                tempFmt.AddMimeType("audio/x-tak"); // Unofficial
                tempFmt.AddExtension(".tak");
                tempFmt.CheckHeader = TAK.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_MOD, "Tracker Module", "MOD");
                tempFmt.AddMimeType("audio/x-mod");
                tempFmt.AddExtension(".mod");
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_S3M, "ScreamTracker Module", "S3M");
                tempFmt.AddMimeType("audio/s3m");
                tempFmt.AddMimeType("audio/x-s3m");
                tempFmt.AddExtension(".s3m");
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_XM, "Extended Module", "XM");
                tempFmt.AddMimeType("audio/xm");
                tempFmt.AddMimeType("audio/x-xm");
                tempFmt.AddExtension(".xm");
                tempFmt.CheckHeader = XM.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_IT, "Impulse Tracker", "IT");
                tempFmt.AddMimeType("audio/it");
                tempFmt.AddExtension(".it");
                tempFmt.CheckHeader = IT.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_AIFF, "Audio Interchange File Format", "AIFF");
                tempFmt.AddMimeType("audio/x-aiff");
                tempFmt.AddExtension(".aif");
                tempFmt.AddExtension(".aiff");
                tempFmt.AddExtension(".aifc");
                tempFmt.AddExtension(".snd");
                tempFmt.CheckHeader = AIFF.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_VGM, "Video Game Music", "VGM");
                tempFmt.AddMimeType("audio/vgm");   // Unofficial
                tempFmt.AddMimeType("audio/x-vgm"); // Unofficial
                tempFmt.AddExtension(".vgm");
                tempFmt.AddExtension(".vgz");
                tempFmt.CheckHeader = VGM.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_GYM, "Genesis YM2612", "GYM");
                tempFmt.AddMimeType("audio/gym");   // Unofficial
                tempFmt.AddMimeType("audio/x-gym"); // Unofficial
                tempFmt.AddExtension(".gym");
                tempFmt.CheckHeader = GYM.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_AA, "Audible (legacy)", "AA");
                tempFmt.AddMimeType("audio/audible");
                tempFmt.AddMimeType("audio/x-pn-audibleaudio");
                tempFmt.CheckHeader = AA.IsValidHeader;
                tempFmt.AddExtension(".aa");
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_CAF, "Apple Core Audio", "CAF");
                tempFmt.AddMimeType("audio/x-caf");
                tempFmt.AddExtension(".caf");
                tempFmt.CheckHeader = CAF.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_MKA, "Matroska", "MKA");
                tempFmt.AddMimeType("audio/x-matroska");
                tempFmt.AddMimeType("audio/webm");
                tempFmt.AddExtension(".mka");
                tempFmt.AddExtension(".weba");
                tempFmt.AddExtension(".webm");
                tempFmt.CheckHeader = MKA.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_QOA, "Quite OK Audio", "QOA");
                tempFmt.AddMimeType("audio/qoa"); // Unofficial
                tempFmt.AddMimeType("audio/x-qoa"); // Unofficial
                tempFmt.AddExtension(".qoa");
                tempFmt.CheckHeader = QOA.IsValidHeader;
                theFactory.addFormat(tempFmt);

                tempFmt = new AudioFormat(CID_GBS, "GameBoy Sound", "GBS");
                tempFmt.AddMimeType("audio/gbs"); // Unofficial
                tempFmt.AddMimeType("audio/x-gbs"); // Unofficial
                tempFmt.AddExtension(".gbs");
                tempFmt.CheckHeader = GBS.IsValidHeader;
                theFactory.addFormat(tempFmt);
            }

            return theFactory;
        }

        /// <summary>
        /// Get the proper IAudioDataIO to exploit the file at the given path,
        /// or a dummy object if no proper IAudioDataIO has been found
        /// </summary>
        /// <param name="path">Path of the file to exploit</param>
        /// <param name="alternate">Index of the alternate format to use (for internal use only)</param>
        /// <returns>Appropriate IAudioDataIO to exploit the file at the given path, or dummy object if no proper IAudioDataIO has been found</returns>
        public IAudioDataIO GetFromPath(string path, int alternate = 0)
        {
            IList<AudioFormat> formats = getFormatsFromPath(path);
            AudioFormat theFormat;
            if (formats != null && formats.Count > alternate)
                theFormat = formats[alternate];
            else
            {
                LogDelegator.GetLogDelegate()(Log.LV_WARNING, "Unrecognized file extension : " + path);
                theFormat = new AudioFormat(Format.UNKNOWN_FORMAT);
            }

            return GetFromFormat(path, theFormat);
        }

        /// <summary>
        /// Get the proper IAudioDataIO to exploit the data of the given Mime-type,
        /// or a dummy object if no proper IAudioDataIO has been found
        /// </summary>
        /// <param name="mimeType">Mime-type of the data to exploit</param>
        /// <param name="path">Path of the file to exploit</param>
        /// <param name="alternate">Index of the alternate format to use (for internal use only)</param>
        /// <returns>Appropriate IAudioDataIO to exploit the data of the given Mime-type, or dummy object if no proper IAudioDataIO has been found</returns>
        public IAudioDataIO GetFromMimeType(string mimeType, string path, int alternate = 0)
        {
            var formats = mimeType.StartsWith('.') ? getFormatsFromPath(mimeType) : getFormatsFromMimeType(mimeType);

            AudioFormat theFormat;
            if (formats != null && formats.Count > alternate)
                theFormat = new AudioFormat(formats[alternate]);
            else
            {
                LogDelegator.GetLogDelegate()(Log.LV_WARNING, "Unrecognized MIME type : " + mimeType);
                theFormat = new AudioFormat(Format.UNKNOWN_FORMAT);
            }

            return GetFromFormat(path, theFormat);
        }

        /// <summary>
        /// Get the proper IAudioDataIO to exploit the data of the given Stream,
        /// or a dummy object if no proper IAudioDataIO has been found
        /// </summary>
        /// <param name="s">Stream to exploit</param>
        /// <returns>Appropriate IAudioDataIO to exploit the data of the given Stream, or dummy object if no proper IAudioDataIO has been found</returns>
        public IAudioDataIO GetFromStream(Stream s)
        {
            // TODO : memorize initial offset?
            s.Seek(0, SeekOrigin.Begin);
            Span<byte> data = stackalloc byte[32];
            long offset = 0;
            bool hasID3v2 = false;
            if (s.Read(data) < 32) return GetFromFormat(IN_MEMORY, new AudioFormat(Format.UNKNOWN_FORMAT));
            // Hardcoded case of ID3v2 as it is the sole standard metadata system to appear at the beginning of file
            // NB : useful to detect files tagged with ID3v2 even though their format isn't compatible (e.g. MP4/M4A)
            if (ID3v2.IsValidHeader(data))
            {
                hasID3v2 = true;

                var data2 = data[6..10]; // bytes 6-9 only
                int id3v2Size = SpanUtils.DecodeSynchSafeInt32(data2) + 10;  // 10 being the size of the header
                s.Seek(id3v2Size, SeekOrigin.Begin);
                offset = s.Position;
                if (s.Read(data) < 32) return GetFromFormat(IN_MEMORY, new AudioFormat(Format.UNKNOWN_FORMAT));
            }
            try
            {
                List<AudioFormat> expensiveFormats = new List<AudioFormat>();
                foreach (AudioFormat f in getFormats())
                {
                    if (f.CheckHeader != null && f.CheckHeader(data)) return checkFromFormat(IN_MEMORY, f, hasID3v2);
                    if (f.SearchHeader != null) expensiveFormats.Add(f);
                }
                foreach (AudioFormat f in expensiveFormats)
                {
                    s.Seek(offset, SeekOrigin.Begin);
                    if (f.SearchHeader(s)) return checkFromFormat(IN_MEMORY, f, hasID3v2);
                }
                return GetFromFormat(IN_MEMORY, new AudioFormat(Format.UNKNOWN_FORMAT));
            }
            finally
            {
                s.Seek(0, SeekOrigin.Begin);
            }
        }
        private static IAudioDataIO checkFromFormat(string path, AudioFormat theFormat, bool hasID3v2)
        {
            var result = GetFromFormat(path, theFormat);
            if (hasID3v2 && !result.GetSupportedMetas().Contains(MetaDataIOFactory.TagType.ID3V2))
                LogDelegator.GetLogDelegate()(Log.LV_WARNING, result.AudioFormat.Name + " file illegally tagged with ID3v2");
            return result;
        }


        /// <summary>
        /// Get the IAudioDataIO to exploit the data of the given path, using the given format
        /// </summary>
        /// <param name="path">Absolute path to the file to exploit</param>
        /// <param name="theFormat">Format to use</param>
        /// <returns>Appropriate IAudioDataIO to exploit the data of the given path, using the given format</returns>
        public static IAudioDataIO GetFromFormat(string path, AudioFormat theFormat)
        {
            // Use container format ID if different than audio data format ID
            var id = theFormat.ContainerId != theFormat.DataFormat.MainID ? theFormat.ContainerId : theFormat.DataFormat.MainID;
            return id switch
            {
                CID_MPEG => new MPEGaudio(path, theFormat),
                CID_AAC => new AAC(path, theFormat),
                CID_MP4 => new MP4(path, theFormat),
                CID_WMA => new WMA(path, theFormat),
                CID_OGG => new Ogg(path, theFormat),
                CID_FLAC => new FLAC(path, theFormat),
                CID_MPC => new MPEGplus(path, theFormat),
                CID_AC3 => new AC3(path, theFormat),
                CID_DSF => new DSF(path, theFormat),
                CID_DTS => new DTS(path, theFormat),
                CID_IT => new IT(path, theFormat),
                CID_MIDI => new Midi(path, theFormat),
                CID_MOD => new MOD(path, theFormat),
                CID_APE => new APE(path, theFormat),
                CID_OFR => new OptimFrog(path, theFormat),
                CID_WAVPACK => new WAVPack(path, theFormat),
                CID_WAV => new WAV(path, theFormat),
                CID_PSF => new PSF(path, theFormat),
                CID_SPC => new SPC(path, theFormat),
                CID_TAK => new TAK(path, theFormat),
                CID_S3M => new S3M(path, theFormat),
                CID_XM => new XM(path, theFormat),
                CID_TTA => new TTA(path, theFormat),
                CID_VQF => new TwinVQ(path, theFormat),
                CID_AIFF => new AIFF(path, theFormat),
                CID_VGM => new VGM(path, theFormat),
                CID_GYM => new GYM(path, theFormat),
                CID_AA => new AA(path, theFormat),
                CID_CAF => new CAF(path, theFormat),
                CID_MKA => new MKA(path, theFormat),
                CID_DFF => new DFF(path, theFormat),
                CID_QOA => new QOA(path, theFormat),
                CID_GBS => new GBS(path, theFormat),
                _ => new DummyReader(path)
            };
        }

        /// <summary>
        /// Get the AudioFormat instance corresponding to the given container ID and codec
        /// </summary>
        private AudioFormat? GetFromIds(byte containerId, short formatMainId, byte formatSubId)
        {
            lock (fbiLockable) {
                if (!formatsById.TryGetValue(AudioFormat.AssembleIds(containerId, formatMainId, formatSubId), out AudioFormat? value)) return null;
                return value;
            }
        }

        /// <summary>
        /// Get the AudioFormat instance corresponding to the given combined container and codec
        /// </summary>
        public AudioFormat GetAudioFormatInstance(AudioFormat container, Format codec)
        {
            lock (fbiLockable) {
                var audioFormat = GetFromIds(container.ContainerId, codec.MainID, codec.SubID);
                if (null == audioFormat)
                {
                    audioFormat = new AudioFormat(container);
                    audioFormat.SpecifyCodec(codec);
                    lock (singletonLockable)
                    {
                        // Register the given AudioFormat instance to the cache
                        formatsById[audioFormat.UniqueID] = audioFormat;
                    }
                }
                return audioFormat;
            }
        }
    }
}
