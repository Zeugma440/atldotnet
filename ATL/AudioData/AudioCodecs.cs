namespace ATL.AudioData
{
    /// <summary>
    /// Consts for all audio codecs present in CodecsRegistry
    /// </summary>
    public interface AudioCodecs
    {
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
        public const short MPEG = 1;
        public const short MPC = 3;
        public const short FLAC = 4;
        public const short APE = 5;
        public const short WMA = 6;
        public const short MIDI = 7;
        public const short AAC = 8;
        public const short AC3 = 9;
        public const short OptimFROG = 10;
        public const short WAVPack = 11;
        public const short PSF = 13;
        public const short SPC = 14;
        public const short DTS = 15;
        public const short TwinVQ = 16;
        public const short TrueAudio = 17;
        public const short DSF = 18;
        public const short TAK = 19;
        public const short MOD = 20;
        public const short S3M = 21;
        public const short XM = 22;
        public const short IT = 23;
        public const short AIFF = 24;
        public const short VGM = 25;
        public const short GYM = 26;
        public const short AA = 28;
        public const short ACELP = 28;
        public const short CAF = 29;
        public const short DFF = 31;
        public const short Auro = 32;
        public const short ALAC = 33;
        public const short AVS2P3 = 34;
        public const short AVS3P3 = 35;
        public const short DRA = 36;
        public const short G719 = 37;
        public const short G726 = 38;
        public const short MLP = 39;
        public const short APAC = 40;
        public const short SCL6 = 41;
        public const short AC4 = 42;
        public const short MPEGH = 43;
        public const short _3GPP = 44;
        public const short MS_PCM = 45;
        public const short Linear_PCM = 46;
        public const short MS_ADPCM = 47;
        public const short IEEE_FLOAT = 48;
        public const short ALAW = 49;
        public const short ULAW = 50;
        public const short DVI_IMA_ADPCM = 51;
        public const short G723 = 52;
        public const short GSM610 = 53;
        public const short G721 = 54;
        public const short MS_MPEG = 55;
        public const short Vorbis = 56;
        public const short OPUS = 57;
        public const short Speex = 58;
        public const short MACE = 59;
        public const short MPEG4 = 60;
        public const short QOA = 61;
        public const short GBS = 62;

        // Specific cases
        public const short Unknown = 0;
        public const short Protected = 254;
        public const short Other = 255; // Fallback
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member
    }
}
