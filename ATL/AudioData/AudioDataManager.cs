using ATL.AudioData.IO;
using ATL.Logging;
using Commons;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static ATL.AudioData.IO.MetaDataIO;
using static ATL.AudioData.MetaDataIOFactory;

namespace ATL.AudioData
{
    /// <summary>
    /// Handles high-level basic operations on the given audio file, calling Metadata readers when needed
    /// </summary>
    public partial class AudioDataManager
    {
        // Settings to use when opening any FileStream
        // NB : These settings are optimal according to performance tests on the dev environment
        private static int bufferSize = 2048;
        private static FileOptions fileOptions = FileOptions.RandomAccess;

        /// <summary>
        /// Set file options to use when opening any FileStream
        /// </summary>
        /// <param name="options">FileOptions to use when opening any FileStream</param>
        public static void SetFileOptions(FileOptions options)
        {
            fileOptions = options;
        }

        /// <summary>
        /// Set I/O buffer size to use when opening any FileStream
        /// </summary>
        /// <param name="bufSize">I/O buffer size to use when opening any FileStream</param>
        public static void SetBufferSize(int bufSize)
        {
            bufferSize = bufSize;
        }

        /// <summary>
        /// Contains various useful information about the size of an audio file and its components
        /// </summary>
        public class SizeInfo
        {
            private readonly IDictionary<TagType, long> TagSizes = new Dictionary<TagType, long>();
            private readonly IDictionary<TagType, bool> TagWarnings = new Dictionary<TagType, bool>();
            private long audioDataSize = -1;

            /// <summary>
            /// Reset all data
            /// </summary>
            public void ResetData() { FileSize = 0; TagSizes.Clear(); }

            /// <summary>
            /// Set the size for the given TagType, in bytes
            /// </summary>
            /// <param name="type">Tag type to set the size for</param>
            /// <param name="size">Size to set (bytes)</param>
            public void SetSize(TagType type, long size)
            {
                TagSizes[type] = size;
            }

            /// <summary>
            /// Set warning status for the given TagType
            /// </summary>
            /// <param name="type">Tag type to set the warning for</param>
            /// <param name="warning">Warning to set</param>
            public void SetWarning(TagType type, bool warning)
            {
                TagWarnings[type] = warning;
            }

            /// <summary>
            /// Indicate wether the given TagType has been read with warnings
            /// </summary>
            public bool HasWarning(TagType type)
            {
                return TagWarnings.ContainsKey(type) && TagWarnings[type];
            }

            /// <summary>
            /// True if the ID3v2 tag is embedded; false if on its default location (beginning of file)
            /// </summary>
            public bool IsID3v2Embedded { get; set; } = false;

            /// <summary>
            /// Size of the ID3v1 tag (bytes)
            /// </summary>
            public long ID3v1Size => TagSizes.ContainsKey(TagType.ID3V1) ? TagSizes[TagType.ID3V1] : 0;

            /// <summary>
            /// Size of the ID3v2 tag (bytes)
            /// </summary>
            public long ID3v2Size => TagSizes.ContainsKey(TagType.ID3V2) ? TagSizes[TagType.ID3V2] : 0;
            /// <summary>
            /// Size of the APE tag (bytes)
            /// </summary>
            public long APESize => TagSizes.ContainsKey(TagType.APE) ? TagSizes[TagType.APE] : 0;

            /// <summary>
            /// Size of the native tag (bytes)
            /// </summary>
            public long NativeSize => TagSizes.ContainsKey(TagType.NATIVE) ? TagSizes[TagType.NATIVE] : 0;
            /// <summary>
            /// Total size of all tags (bytes)
            /// </summary>
            public long TotalTagSize => ID3v1Size + ID3v2Size + APESize + NativeSize;

            /// <summary>
            /// Size of the entire file (bytes)
            /// </summary>
            public long FileSize { get; set; }
            /// <summary>
            /// Offset of the audio data (bytes)
            /// </summary>
            public long AudioDataOffset { get; set; } = -1;
            /// <summary>
            /// Size of the audio data (bytes)
            /// </summary>
            public long AudioDataSize
            {
                get
                {
                    if (audioDataSize <= 0) return FileSize - TotalTagSize;
                    return audioDataSize;
                }
                set => audioDataSize = value;
            }
        }

        private readonly IAudioDataIO audioDataIO;
        private readonly Stream stream;

        private readonly SizeInfo sizeInfo = new();


        private string fileName => audioDataIO.FileName;

        /// <summary>
        /// ID3v1 tag data
        /// </summary>
        public IMetaDataIO ID3v1 { get; private set; } = new ID3v1();

        /// <summary>
        /// ID3v2 tag data
        /// </summary>
        public IMetaDataIO ID3v2 { get; private set; } = new ID3v2();

        /// <summary>
        /// APE tag data
        /// </summary>
        public IMetaDataIO APEtag { get; private set; } = new APEtag();

        /// <summary>
        /// Native tag data
        /// </summary>
        public IMetaDataIO NativeTag { get; private set; }

        /// <summary>
        /// Create a new instance using the given IAudioDataIO and the given IProgress
        /// </summary>
        /// <param name="audioDataReader">Audio data reader to use</param>
        internal AudioDataManager(IAudioDataIO audioDataReader)
        {
            this.audioDataIO = audioDataReader;
            this.stream = null;
        }

        /// <summary>
        /// Create a new instance using the given IAudioDataIO, the given data Stream and the given IProgress
        /// </summary>
        /// <param name="audioDataReader">Audio data reader to use</param>
        /// <param name="stream">Data stream to use</param>
        internal AudioDataManager(IAudioDataIO audioDataReader, Stream stream)
        {
            this.audioDataIO = audioDataReader;
            this.stream = stream;
        }


        // ====================== METHODS =========================

        private void resetData()
        {
            sizeInfo.ResetData();
        }

        /// <summary>
        /// Indicate whether the current audio file contains a tag from the given type
        /// </summary>
        /// <param name="type">Tag type whose presence to check</param>
        /// <returns>True if the current audio file contains a tag of the given type; false if not</returns>
        public bool HasMeta(TagType type)
        {
            return type switch
            {
                TagType.ID3V1 => ID3v1 is { Exists: true },
                TagType.ID3V2 => ID3v2 is { Exists: true },
                TagType.APE => APEtag is { Exists: true },
                TagType.NATIVE => NativeTag is { Exists: true },
                _ => false
            };
        }

        /// <summary>
        /// Indicate wether the given TagType has been read with warnings
        /// </summary>
        public bool HasWarning(TagType type)
        {
            return sizeInfo.HasWarning(type);
        }

        /// <summary>
        /// Indicate whether the current file supports native tagging
        /// </summary>
        /// <returns>True if the current file supports native tagging; false if it doesn't</returns>
        public bool HasNativeMeta()
        {
            return isMetaSupported(TagType.NATIVE);
        }

        private bool isMetaSupported(TagType meta)
        {
            return audioDataIO.GetSupportedMetas().Contains(meta);
        }

        /// <summary>
        /// List the available tag types of the current file
        /// </summary>
        /// <returns>List of tag types available in the current file</returns>
        public ISet<TagType> getAvailableMetas()
        {
            ISet<TagType> result = new HashSet<TagType>();
            foreach (var tagType in from TagType tagType in Enum.GetValues<TagType>()
                                    where HasMeta(tagType)
                                    select tagType)
            {
                result.Add(tagType);
            }

            return result;
        }

        /// <summary>
        /// List the tag types supported by the format of the current file
        /// </summary>
        /// <returns>Tag types supported by the format of the current file</returns>
        public ISet<TagType> getSupportedMetas()
        {
            ISet<TagType> result = new HashSet<TagType>();
            foreach (var tagType in from TagType tagType in Enum.GetValues<TagType>()
                                    where isMetaSupported(tagType)
                                    select tagType)
            {
                result.Add(tagType);
            }

            return result;
        }

        /// <summary>
        /// List the tag types recommended for the format of the current file
        /// </summary>
        /// <returns>Tag types recommended for the format of the current file</returns>
        public ISet<TagType> getRecommendedMetas()
        {
            ISet<TagType> result = new HashSet<TagType>();
            var supportedMetas = audioDataIO.GetSupportedMetas();
            switch (supportedMetas.Length)
            {
                case <= 0:
                    break;
                case 1:
                    result.Add(supportedMetas[0]);
                    break;
                default:
                    {
                        switch (audioDataIO)
                        {
                            // TODO this is ugly (see #249)
                            case OptimFrog:
                                result.Add(TagType.APE);
                                break;
                            case WAV:
                                result.Add(TagType.ID3V2);
                                result.Add(TagType.NATIVE);
                                break;
                            default:
                                {
                                    var id3v2Exists = supportedMetas.Contains(TagType.ID3V2);
                                    bool isNativeRich = audioDataIO.IsNativeMetadataRich && Array.Exists(supportedMetas, meta => meta == TagType.NATIVE);
                                    foreach (var meta in supportedMetas.Where(meta => meta != TagType.ID3V1))
                                    {
                                        switch (meta)
                                        {
                                            case TagType.NATIVE when isNativeRich:
                                            // If poor native metadata
                                            case TagType.ID3V2 when !isNativeRich:
                                            // If no ID3v2 support and poor native metadata
                                            case TagType.APE when !id3v2Exists && !isNativeRich:
                                                result.Add(meta);
                                                break;
                                        }
                                    }

                                    break;
                                }
                        }

                        break;
                    }
            }

            return result;
        }

        /// <summary>
        /// Return metadata from the given tag type from the current file
        /// </summary>
        /// <param name="type">Tag type to retrieve metadata from</param>
        /// <returns>Metadata I/O for the given tag type</returns>
        public IMetaDataIO getMeta(TagType type)
        {
            return type switch
            {
                TagType.ID3V1 => ID3v1,
                TagType.ID3V2 => ID3v2,
                TagType.APE => APEtag,
                TagType.NATIVE when NativeTag != null => NativeTag,
                _ => new DummyTag()
            };
        }

        /// <summary>
        /// Set the given metadata to the current file
        /// NB : Operates on RAM; doesn't save the file on disk. To do so, use UpdateTagInFile
        /// </summary>
        /// <param name="meta">Metadata to set</param>
        public void setMeta(IMetaDataIO meta)
        {
            if (meta is ID3v1)
            {
                ID3v1 = meta;
                sizeInfo.SetSize(TagType.ID3V1, ID3v1.Size);
            }
            else if (meta is ID3v2)
            {
                ID3v2 = meta;
                sizeInfo.SetSize(TagType.ID3V2, ID3v2.Size);
            }
            else if (meta is APEtag)
            {
                APEtag = meta;
                sizeInfo.SetSize(TagType.APE, APEtag.Size);
            }
            else
            {
                NativeTag = meta;
                sizeInfo.SetSize(TagType.NATIVE, NativeTag.Size);
            }
        }

        /// <summary>
        /// Read all metadata from the current file
        /// </summary>
        /// <param name="parameters">Parameters governing read/write behaviour</param>
        /// <param name="readEmbeddedPictures">True if embedded pictures should be read; false if not (faster, less memory)</param>
        /// <returns>True if the operation succeeds; false if an issue happened (in that case, the problem is logged on screen + in a Log)</returns>
        public bool ReadFromFile(ReadWriteOptions parameters, bool readEmbeddedPictures = false)
        {
            bool result;
            LogDelegator.GetLocateDelegate()(fileName);

            resetData();

            try
            {
                // Open file, read first block of data and search for a frame		  
                Stream s = stream ?? new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize, fileOptions);
                try
                {
                    result = read(s, parameters, readEmbeddedPictures);
                }
                finally
                {
                    if (null == stream) s.Close();
                }
            }
            catch (Exception e)
            {
                Utils.TraceException(e);
                result = false;
            }

            return result;
        }

        /// <summary>
        /// Update metadata of current file and save it to disk
        /// Pre-requisite : ReadFromFile must have been called before
        /// </summary>
        /// <param name="theTag">Metadata to save</param>
        /// <param name="tagType">TagType to save the given metadata with</param>
        /// <param name="parameters">Parameters governing read/write behaviour</param>
        /// <param name="targetPath">Target path to save the data to (default : null = use current file)</param>
        /// <param name="targetStream">Target Stream to save the data to (default : null = use current Stream)</param>
        /// <param name="writeProgress">ProgressManager to report with (optional)</param>
        /// <returns>True if the operation succeeds; false if an issue happened (in that case, the problem is logged on screen + in a Log)</returns>
        [Zomp.SyncMethodGenerator.CreateSyncVersion]
        public async Task<bool> UpdateTagInFileAsync(
            TagData theTag,
            TagType tagType,
            ReadWriteOptions parameters,
            string targetPath = null,
            Stream targetStream = null,
            ProgressManager writeProgress = null)
        {
            bool result = true;
            if (null == targetPath && null == targetStream)
            {
                targetPath = fileName;
                targetStream = stream;
            }

            LogDelegator.GetLocateDelegate()(targetPath);
            theTag.DurationMs = audioDataIO.Duration;

            if (isMetaSupported(tagType) || HasMeta(tagType)) // Update supported _and_ present tagging systems
            {
                try
                {
                    var metaIO = getMeta(tagType);

                    var s = targetStream ?? new FileStream(targetPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None, bufferSize, fileOptions | FileOptions.Asynchronous);
                    try
                    {
                        // If current file can embed metadata, do a 1st pass to detect embedded metadata position
                        handleEmbedder(s, metaIO, parameters);

                        ProgressToken<float> progress = writeProgress?.CreateProgressToken();
                        var args = new WriteTagParams(parameters)
                        {
                            ExtraID3v2PaddingDetection = isMetaSupported(TagType.ID3V2)
                        };
                        result = await metaIO.WriteAsync(s, theTag, args, progress);
                        if (result) setMeta(metaIO);
                    }
                    finally
                    {
                        if (null == targetStream) s.Close();
                    }
                }
                catch (Exception e)
                {
                    Utils.TraceException(e);
                    result = false;
                }
            }
            else
            {
                LogDelegator.GetLogDelegate()(Log.LV_DEBUG, "Tag type " + tagType + " not supported");
            }

            return result;
        }

        private void handleEmbedder(
            Stream r,
            IMetaDataIO metaIO,
            ReadWriteOptions parameters)
        {
            if (audioDataIO is not IMetaDataEmbedder embedder) return;

            ReadTagParams readParams = new ReadTagParams(parameters)
            {
                PrepareForWriting = true
            };

            read(r, readParams);
            metaIO.SetEmbedder(embedder);

            sizeInfo.IsID3v2Embedded = embedder.HasEmbeddedID3v2 > 0;
        }

        /// <summary>
        /// Remove the tagging from the given type (i.e. the whole technical structure, not only values) from the current file
        /// </summary>
        /// <param name="tagType">Type of the tagging to be removed</param>
        /// <param name="parameters">Parameters governing read/write behaviour</param>
        /// <param name="progressManager">ProgressManager to report with (optional)</param>
        /// <returns>True if the operation succeeds; false if an issue happened (in that case, the problem is logged on screen + in a Log)</returns>
        [Zomp.SyncMethodGenerator.CreateSyncVersion]
        public async Task<bool> RemoveTagFromFileAsync(TagType tagType, ReadWriteOptions parameters, ProgressManager progressManager = null)
        {
            bool result;
            LogDelegator.GetLocateDelegate()(fileName);

            try
            {
                var s = stream ?? new FileStream(fileName, FileMode.Open, FileAccess.ReadWrite, FileShare.None, bufferSize, fileOptions | FileOptions.Asynchronous);
                try
                {
                    result = read(s, parameters, prepareForWriting: true, prepareForRemoving: true);

                    IMetaDataIO metaIO = getMeta(tagType);

                    // If current file can embed metadata, do a 1st pass to detect embedded metadata position
                    if (audioDataIO is IMetaDataEmbedder embedder)
                    {
                        metaIO.SetEmbedder(embedder);
                        sizeInfo.IsID3v2Embedded = embedder.HasEmbeddedID3v2 > 0;
                    }

                    var args = new WriteTagParams(parameters)
                    {
                        ExtraID3v2PaddingDetection = isMetaSupported(TagType.ID3V2)
                    };
                    if (metaIO.Exists) await metaIO.RemoveAsync(s, args);
                }
                finally
                {
                    if (null == stream) s.Close();
                }
            }
            catch (Exception e)
            {
                Utils.TraceException(e);
                result = false;
            }

            return result;
        }

        private bool read(
            Stream source,
            ReadWriteOptions parameters,
            bool readEmbeddedPictures = false,
            bool prepareForWriting = false,
            bool prepareForRemoving = false)
        {
            ReadTagParams readParams = new ReadTagParams(parameters, readEmbeddedPictures)
            {
                PrepareForWriting = prepareForWriting,
                PrepareForRemoving = prepareForRemoving
            };

            return read(source, readParams);
        }

        private bool read(Stream source, ReadTagParams readParams)
        {
            sizeInfo.ResetData();
            sizeInfo.FileSize = source.Length;

            if (isMetaSupported(TagType.ID3V1) && ID3v1.Read(source, readParams) != IMetaDataIO.ReadStatus.KO)
            {
                sizeInfo.SetSize(TagType.ID3V1, ID3v1.Size);
            }

            // Try to read ID3v2 everywhere, as any file can be 'illegally' tagged with it
            // Reset data from ID3v2 tag structure
            ID3v2.Clear();
            // Test for ID3v2 regardless of it being supported, to properly handle files with illegal ID3v2 tags
            source.Position = 0;
            Span<byte> data = stackalloc byte[32];
            if (32 == source.Read(data) && IO.ID3v2.IsValidHeader(data))
            {
                source.Position = 0;
                readParams.ExtraID3v2PaddingDetection = isMetaSupported(TagType.ID3V2);
                var status = ID3v2.Read(source, readParams);
                if (status != IMetaDataIO.ReadStatus.KO) sizeInfo.SetSize(TagType.ID3V2, ID3v2.Size);
                sizeInfo.SetWarning(TagType.ID3V2, status == IMetaDataIO.ReadStatus.WARNING);
            }
            source.Position = 0;

            if (isMetaSupported(TagType.APE) && APEtag.Read(source, readParams) != IMetaDataIO.ReadStatus.KO)
            {
                sizeInfo.SetSize(TagType.APE, APEtag.Size);
            }

            bool result;
            if (isMetaSupported(TagType.NATIVE) && audioDataIO is IMetaDataIO io)
            {
                NativeTag = io;
                result = audioDataIO.Read(source, sizeInfo, readParams);

                if (result) sizeInfo.SetSize(TagType.NATIVE, NativeTag.Size);
            }
            else
            {
                readParams.ReadTag = false;
                result = audioDataIO.Read(source, sizeInfo, readParams);
            }

            if (audioDataIO is IMetaDataEmbedder { HasEmbeddedID3v2: > 0 } embedder)
            {
                // Embedded ID3v2 tag detected while reading
                readParams.Offset = embedder.HasEmbeddedID3v2;
                if (ID3v2.Read(source, readParams) != IMetaDataIO.ReadStatus.KO) sizeInfo.SetSize(TagType.ID3V2, ID3v2.Size);
            }

            sizeInfo.AudioDataOffset = audioDataIO.AudioDataOffset;
            if (audioDataIO.AudioDataSize > 0) sizeInfo.AudioDataSize = audioDataIO.AudioDataSize;

            return result;
        }
    }
}
