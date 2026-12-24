namespace ATL.AudioData
{
    public interface MetadataTypes
    {
        public const byte ID3V1 = (byte)MetaDataIOFactory.TagType.ID3V1;
        public const byte ID3V2 = (byte)MetaDataIOFactory.TagType.ID3V2;
        public const byte APE = (byte)MetaDataIOFactory.TagType.APE;
        public const byte Native = (byte)MetaDataIOFactory.TagType.NATIVE;
        public const byte Vorbis = 4;

        // Specific cases
        public const byte Other = 255; // Fallback
    }
}
