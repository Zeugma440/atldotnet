using ATL.AudioData;
using Commons;
using static ATL.ChannelsArrangements;
using static ATL.AudioData.AudioDataIOFactory;

namespace ATL.test.IO
{
    [TestClass]
    public class AudioData
    {
        [TestMethod]
        public void Audio_FallbackToDummy()
        {
            IAudioDataIO theReader = GetInstance().GetFromPath(TestUtils.GetResourceLocationRoot() + "MP3/01 - Title Screen.xyz");
            Assert.IsInstanceOfType(theReader, typeof(ATL.AudioData.IO.DummyReader));
        }

        private void testGenericAudio(
            string resource,
            short containerId,
            short codecId,
            int duration,
            int bitrate,
            int bitDepth,
            int samplerate,
            bool isVbr,
            int codecFamily,
            ChannelsArrangement channelsArrangement,
            string formatName,
            long audioDataOffset,
            long audioDataSize,
            ReadWriteOptions? parameters = null,
            bool testStream = true,
            int alternate = 0)
        {
            new ConsoleLogger();

            string theResource = TestUtils.GetResourceLocationRoot() + resource;
            ReadWriteOptions parms = parameters ?? new ReadWriteOptions();

            // Test detect format from file name
            testReader(GetInstance().GetFromPath(theResource, alternate), null, containerId, codecId, duration, bitrate, bitDepth, samplerate, isVbr, codecFamily, channelsArrangement, formatName, audioDataOffset, audioDataSize, parms);

            // Test detect format from stream
            if (!testStream) return;

            using FileStream fs = new FileStream(theResource, FileMode.Open, FileAccess.Read, FileShare.Read);
            testReader(GetInstance().GetFromStream(fs), fs, containerId, codecId, duration, bitrate, bitDepth, samplerate, isVbr, codecFamily, channelsArrangement, formatName, audioDataOffset, audioDataSize, parms);
        }

        private void testReader(
            IAudioDataIO theReader,
            Stream stream,
            int containerId,
            int codecId,
            int duration,
            int bitrate,
            int bitDepth,
            int samplerate,
            bool isVbr,
            int codecFamily,
            ChannelsArrangement channelsArrangement,
            string formatName,
            long audioDataOffset,
            long audioDataSize,
            ReadWriteOptions parameters)
        {
            Assert.IsNotInstanceOfType(theReader, typeof(ATL.AudioData.IO.DummyReader));

            AudioDataManager manager = new AudioDataManager(theReader, stream);
            manager.ReadFromFile(parameters);

            Assert.AreEqual(containerId, theReader.AudioFormat.ContainerId);
            Assert.AreEqual(codecId, theReader.AudioFormat.DataFormat.MainID);

            Assert.AreEqual(duration, (int)Math.Round(theReader.Duration));
            Assert.AreEqual(bitrate, (int)Math.Round(theReader.BitRate));
            Assert.AreEqual(bitDepth, theReader.BitDepth);
            Assert.AreEqual(samplerate, theReader.SampleRate);
            Assert.AreEqual(isVbr, theReader.IsVBR);
            Assert.AreEqual(codecFamily, theReader.CodecFamily);
            Assert.AreEqual(channelsArrangement, theReader.ChannelsArrangement);
            Assert.AreEqual(formatName, theReader.AudioFormat.Name);
            Assert.AreEqual(audioDataOffset, theReader.AudioDataOffset);
            Assert.AreEqual(audioDataSize, theReader.AudioDataSize);
        }

#pragma warning disable S2699 // Tests should include assertions
        [TestMethod]
        public void Audio_Mpeg()
        {
            ReadWriteOptions parameters = new ReadWriteOptions() { MP3_parseExactDuration = false };
            // MPEG1 Layer 1
            testGenericAudio("MP3/mp1Layer1.mp1", CID_MPEG, AudioCodecs.MPEG, 522, 384, -1, 44100, false, CF_LOSSY, STEREO, "MPEG-1 Audio (Layer I)", 0, 25080, parameters);
            // MPEG1 Layer 2
            testGenericAudio("MP3/mp1Layer2.mp1", CID_MPEG, AudioCodecs.MPEG, 758, 384, -1, 44100, false, CF_LOSSY, STEREO, "MPEG-1 Audio (Layer II)", 0, 36362, parameters);
            // MPEG2 Layer 1
            testGenericAudio("MP3/mp2Layer1.mp2", CID_MPEG, AudioCodecs.MPEG, 1411, 128, -1, 22050, false, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer I)", 0, 22572, parameters);
            // MPEG2 Layer 2
            testGenericAudio("MP3/mp2Layer2.mp2", CID_MPEG, AudioCodecs.MPEG, 1296, 160, -1, 24000, false, CF_LOSSY, STEREO, "MPEG-1 Audio (Layer II)", 0, 25920, parameters);

            // VBR
            testGenericAudio("MP3/01 - Title Screen.mp3", CID_MPEG, AudioCodecs.MPEG, 3866, 129, -1, 44100, true, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer III)", 2048, 62342, parameters);
            // Malpositioned header
            testGenericAudio("MP3/headerPatternIsNotHeader.mp3", CID_MPEG, AudioCodecs.MPEG, 139, 192, -1, 44100, false, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer III)", 1252, 3340, parameters);
            // Malpositioned header 2
            testGenericAudio("MP3/truncated_frame.mp3", CID_MPEG, AudioCodecs.MPEG, 498, 320, -1, 48000, false, CF_LOSSY, STEREO, "MPEG-1 Audio (Layer III)", 954, 19908, parameters);
            // Fake header + garbage before actual header
            testGenericAudio("MP3/garbage_before_header.mp3", CID_MPEG, AudioCodecs.MPEG, 6142, 64, -1, 24000, false, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer III)", 141, 49139, parameters);
            // Ghost data after the last frame
            testGenericAudio("MP3/ghost_data_after_last_frame.mp3", CID_MPEG, AudioCodecs.MPEG, 1258, 112, -1, 44100, false, CF_LOSSY, MONO, "MPEG-1 Audio (Layer III)", 0, 17607, parameters);
            // Contradictory frames
            testGenericAudio("MP3/different_bitrates_modes.mp3", CID_MPEG, AudioCodecs.MPEG, 6439, 128, -1, 44100, false, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer III)", 45, 103025, parameters);

            parameters.MP3_parseExactDuration = true;

            // MPEG1 Layer 1
            testGenericAudio("MP3/mp1Layer1.mp1", CID_MPEG, AudioCodecs.MPEG, 522, 384, -1, 44100, false, CF_LOSSY, STEREO, "MPEG-1 Audio (Layer I)", 0, 25080, parameters);
            // MPEG1 Layer 2
            testGenericAudio("MP3/mp1Layer2.mp1", CID_MPEG, AudioCodecs.MPEG, 758, 384, -1, 44100, false, CF_LOSSY, STEREO, "MPEG-1 Audio (Layer II)", 0, 36362, parameters);
            // MPEG2 Layer 1
            testGenericAudio("MP3/mp2Layer1.mp2", CID_MPEG, AudioCodecs.MPEG, 1411, 128, -1, 22050, false, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer I)", 0, 22572, parameters);
            // MPEG2 Layer 2
            testGenericAudio("MP3/mp2Layer2.mp2", CID_MPEG, AudioCodecs.MPEG, 1296, 160, -1, 24000, false, CF_LOSSY, STEREO, "MPEG-1 Audio (Layer II)", 0, 25920, parameters);

            // VBR
            testGenericAudio("MP3/01 - Title Screen.mp3", CID_MPEG, AudioCodecs.MPEG, 3866, 129, -1, 44100, true, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer III)", 2048, 62342, parameters);
            // Malpositioned header
            testGenericAudio("MP3/headerPatternIsNotHeader.mp3", CID_MPEG, AudioCodecs.MPEG, 156, 192, -1, 44100, false, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer III)", 1252, 3756, parameters);
            // Malpositioned header 2
            testGenericAudio("MP3/truncated_frame.mp3", CID_MPEG, AudioCodecs.MPEG, 504, 320, -1, 48000, false, CF_LOSSY, STEREO, "MPEG-1 Audio (Layer III)", 954, 20160, parameters);
            // Fake header + garbage before actual header
            testGenericAudio("MP3/garbage_before_header.mp3", CID_MPEG, AudioCodecs.MPEG, 6144, 64, -1, 24000, false, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer III)", 141, 49152, parameters);
            // Ghost data after the last frame
            testGenericAudio("MP3/ghost_data_after_last_frame.mp3", CID_MPEG, AudioCodecs.MPEG, 209, 112, -1, 44100, false, CF_LOSSY, MONO, "MPEG-1 Audio (Layer III)", 0, 2925, parameters);
            // Contradictory frames
            testGenericAudio("MP3/different_bitrates_modes.mp3", CID_MPEG, AudioCodecs.MPEG, 6439, 128, -1, 44100, false, CF_LOSSY, JOINT_STEREO, "MPEG-1 Audio (Layer III)", 45, 103025, parameters);
        }

        [TestMethod]
        public void Audio_MP4()
        {
            testGenericAudio("MP4/mp4.m4a", CID_MP4, AudioCodecs.AAC, 14053, 75, -1, 48000, true, CF_LOSSY, ISO_3_4_1, "MPEG-4 Part 14 / Advanced Audio Coding LC", 25754, 131704);
            testGenericAudio("MP4/ALAC.m4a", CID_MP4, AudioCodecs.ALAC, 181192, 1411, 16, 44100, true, CF_LOSSLESS, STEREO, "MPEG-4 Part 14 / Apple lossless audio", 17174, 1130);
            // Bitrate is 0 as the MDAT has been manually truncated => too little data for a long duration
            testGenericAudio("MP4/fragmented.mp4", CID_MP4, AudioCodecs.AAC, 87211, 0, -1, 48000, false, CF_LOSSY, MONO, "MPEG-4 Part 14 / Advanced Audio Coding LC", 18828, 2252);

            testGenericAudio("MP4/ac3.mp4", CID_MP4, AudioCodecs.AC3, 10016, 192, -1, 48000, false, CF_LOSSY, STEREO, "MPEG-4 Part 14 / Dolby AC-3", 48, 240388);
            testGenericAudio("MP4/male_amr122DTX.3gpp", CID_MP4, AudioCodecs._3GPP, 32200, 8, -1, 8000, true, CF_LOSSY, MONO, "MPEG-4 Part 14 / 3GPP", 1342, 31795);
        }

        [TestMethod]
        public void Audio_MP4_QuickTimeSoundDescription()
        {
            // V1 : 16 more bytes, then the esds atom inside a wave atom
            testMp4SoundDescription("MP4/qt_v1_aac.mov", "Advanced Audio Coding LC", -1, 48000, STEREO, CF_LOSSY);
            // V2 : actual sample rate and channels are in the extra fields, then the alac atom inside a wave atom
            testMp4SoundDescription("MP4/qt_v2_alac.mov", "Apple lossless audio", 24, 96000, STEREO, CF_LOSSLESS);
        }

        [TestMethod]
        public void Audio_MP4_IsoSampleEntryV1()
        {
            // Same version number as QuickTime V1, but without its 16 extra bytes
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP4/mp4.m4a");
            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open, FileAccess.ReadWrite))
            {
                Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("stsd")));
                fs.WriteByte(1); // Version of the stsd atom
                Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("mp4a")));
                fs.Seek(9, SeekOrigin.Current);
                fs.WriteByte(1); // Version of the sample entry
            }

            testMp4SoundDescription(testFileLocation, "Advanced Audio Coding LC", -1, 48000, ISO_3_4_1, CF_LOSSY);

            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        private static void testMp4SoundDescription(string resource, string codecName, int bitDepth, int sampleRate, ChannelsArrangement channels, int codecFamily)
        {
            Track track = new Track(Path.IsPathRooted(resource) ? resource : TestUtils.GetResourceLocationRoot() + resource);

            Assert.AreEqual("MPEG-4 Part 14 / " + codecName, track.AudioFormat.Name);
            Assert.AreEqual(bitDepth, track.BitDepth);
            Assert.AreEqual(sampleRate, track.SampleRate);
            Assert.AreEqual(channels, track.ChannelsArrangement);
            Assert.AreEqual(codecFamily, track.CodecFamily);
        }

        [TestMethod]
        public void Audio_AAC_ADTS()
        {
            // should be 7646 ms as well
            testGenericAudio("AAC/adts_CBR88_8s.aac", CID_AAC, AudioCodecs.AAC, 7742, 88, -1, 44100, false, CF_LOSSY, STEREO, "Advanced Audio Coding", 0, 85022);
            // VBR : bitrate and duration are computed using all frames (36 frames x 1024 samples / 8000 Hz = 4608 ms)
            testGenericAudio("_Ratings/empty/0.aac", CID_AAC, AudioCodecs.AAC, 4608, 13, -1, 8000, true, CF_LOSSY, MONO, "Advanced Audio Coding", 0, 7346);
        }

        [TestMethod]
        public void Audio_AAC_ADIF()
        {
            // should be 7646 ms as well
            testGenericAudio("AAC/adif_CBR88_8s.aac", CID_AAC, AudioCodecs.AAC, 7729, 88, -1, 44100, false, CF_LOSSY, STEREO, "Advanced Audio Coding", 0, 85014);
        }

        [TestMethod]
        public void Audio_WMA()
        {
            testGenericAudio("WMA/wma.wma", CID_WMA, AudioCodecs.WMA, 14439, 9, 16, 8000, false, CF_LOSSY, MONO, "Windows Media Audio", 18313, 16269);
        }

        [TestMethod]
        public void Audio_OGG()
        {
            testGenericAudio("OGG/ogg.ogg", CID_OGG, AudioCodecs.Vorbis, 33003, 69, -1, 22050, true, CF_LOSSY, STEREO, "OGG / Vorbis", 23125, 278029);
        }

        [TestMethod]
        public void Audio_Opus()
        {
            testGenericAudio("OPUS/opus.opus", CID_OGG, AudioCodecs.OPUS, 30959, 33, -1, 48000, true, CF_LOSSY, STEREO, "OGG / Opus Interactive Audio Codec", 19479, 126225);
        }

        [TestMethod]
        public void Audio_FLAC()
        {
            testGenericAudio("FLAC/flac.flac", CID_FLAC, AudioCodecs.FLAC, 5176, 694, 16, 44100, true, CF_LOSSLESS, STEREO, "Free Lossless Audio Codec", 18030, 448997);
            testGenericAudio("OGG/embedded-flac.ogg", CID_OGG, AudioCodecs.FLAC, 5176, 635, 16, 44100, true, CF_LOSSLESS, STEREO, "OGG / Free Lossless Audio Codec", 397, 410863);
        }

        [TestMethod]
        public void Audio_MPC()
        {
            testGenericAudio("MPC/SV8.mpc", CID_MPC, AudioCodecs.MPC, 7646, 127, -1, 44100, true, CF_LOSSY, JOINT_STEREO_MID_SIDE, "Musepack / MPEGplus", 4, 121061);
            // should be 7646 ms as well
            testGenericAudio("MPC/SV7.mpc", CID_MPC, AudioCodecs.MPC, 7654, 131, -1, 44100, true, CF_LOSSY, JOINT_STEREO, "Musepack / MPEGplus", 0, 125432);
            // should be 7646 ms as well; <V7 won't be detected from stream
            testGenericAudio("MPC/SV5.mp+", CID_MPC, AudioCodecs.MPC, 7654, 112, -1, 44100, true, CF_LOSSY, JOINT_STEREO, "Musepack / MPEGplus", 0, 107160, testStream: false);
            // should be 7646 ms as well
            testGenericAudio("MPC/SV4.mp+", CID_MPC, AudioCodecs.MPC, 7654, 112, -1, 44100, true, CF_LOSSY, JOINT_STEREO, "Musepack / MPEGplus", 0, 107156, testStream: false);
        }

        [TestMethod]
        public void Audio_AC3()
        {
            testGenericAudio("AC3/empty.ac3", CID_AC3, AudioCodecs.AC3, 4969, 128, -1, 44100, false, CF_LOSSY, STEREO, "Dolby Digital", 0, 79508);
        }

        [TestMethod]
        public void Audio_DTS()
        {
            testGenericAudio("DTS/dts.dts", CID_DTS, AudioCodecs.DTS, 9834, 1536, 24, 96000, false, CF_LOSSY, ISO_3_2_1, "Digital Theatre System", 0, 1888194);
        }

        [TestMethod]
        public void Audio_DSF_DSD()
        {
            testGenericAudio("DSF/dsf.dsf", CID_DSF, AudioCodecs.DSF, 3982, 5671, 1, 2822400, false, CF_LOSSLESS, STEREO, "Direct Stream Digital Interchange File Format (Sony)", 80, 2809868);
            testGenericAudio("DSF/dff.dff", CID_DFF, AudioCodecs.DFF, 50, 5645, 1, 2822400, false, CF_LOSSLESS, STEREO, "Direct Stream Digital Stream File (Philips)", 130, 35280);
        }

        [TestMethod]
        public void Audio_IT()
        {
            testGenericAudio("IT/empty.it", CID_IT, AudioCodecs.IT, 475505, 1, -1, 0, false, CF_SEQ_WAV, STEREO, "Impulse Tracker", 32, 578264);
            testGenericAudio("IT/it.it", CID_IT, AudioCodecs.IT, 42292, 1, -1, 0, false, CF_SEQ_WAV, STEREO, "Impulse Tracker", 32, 22623);
            testGenericAudio("IT/hasInstruments.it", CID_IT, AudioCodecs.IT, 68092, 1, -1, 0, false, CF_SEQ_WAV, STEREO, "Impulse Tracker", 32, 51781);
        }

        [TestMethod]
        public void Audio_Midi()
        {
            testGenericAudio("MID/ataezou - I (HEART) RUEAMATASU.mid", CID_MIDI, AudioCodecs.MIDI, 66497, 0, -1, 0, false, CF_SEQ, STEREO, "Musical Instruments Digital Interface", 14, 21264);
            testGenericAudio("MID/TRANSIT1.MID", CID_MIDI, AudioCodecs.MIDI, 104950, 0, -1, 0, false, CF_SEQ, STEREO, "Musical Instruments Digital Interface", 14, 7087);
            testGenericAudio("MID/ROQ.MID", CID_MIDI, AudioCodecs.MIDI, 503602, 0, -1, 0, false, CF_SEQ, STEREO, "Musical Instruments Digital Interface", 14, 59375);
            // This one has a track header position issue
            testGenericAudio("MID/yoru-uta.mid", CID_MIDI, AudioCodecs.MIDI, 251182, 0, -1, 0, false, CF_SEQ, STEREO, "Musical Instruments Digital Interface", 14, 13298);
            // This one has 'sequencer data' and 'smpte offset' events
            testGenericAudio("MID/memory.mid", CID_MIDI, AudioCodecs.MIDI, 300915, 0, -1, 0, false, CF_SEQ, STEREO, "Musical Instruments Digital Interface", 14, 93597);
            // This one has 'channel prefix', 'poly pressure' and 'channel pressure' events
            testGenericAudio("MID/villg.mid", CID_MIDI, AudioCodecs.MIDI, 100059, 0, -1, 0, false, CF_SEQ, STEREO, "Musical Instruments Digital Interface", 14, 21660);
            // This one has 'program change repeat' and 'channel pressure repeat' events
            testGenericAudio("MID/chron.mid", CID_MIDI, AudioCodecs.MIDI, 323953, 0, -1, 0, false, CF_SEQ, STEREO, "Musical Instruments Digital Interface", 14, 56129);
        }

        [TestMethod]
        public void Audio_MOD()
        {
            // No distinctive header
            testGenericAudio("MOD/empty.mod", CID_MOD, AudioCodecs.MOD, 158976, 0, -1, 0, false, CF_SEQ_WAV, STEREO, "Tracker Module / ProTracker", 20, 42042, testStream: false);
            // No distinctive header
            testGenericAudio("MOD/mod.mod", CID_MOD, AudioCodecs.MOD, 330240, 0, -1, 0, false, CF_SEQ_WAV, STEREO, "Tracker Module / ProTracker", 20, 99986, testStream: false);
        }

        [TestMethod]
        public void Audio_Ape()
        {
            testGenericAudio("APE/ape.ape", CID_APE, AudioCodecs.APE, 7646, 652, 16, 44100, false, CF_LOSSLESS, STEREO, "Monkey's Audio", 0, 623078);
            testGenericAudio("APE/v394.ape", CID_APE, AudioCodecs.APE, 7646, 599, 16, 44100, false, CF_LOSSLESS, STEREO, "Monkey's Audio", 0, 572806);
        }

        [TestMethod]
        public void Audio_S3M()
        {
            // No distinctive header
            testGenericAudio("S3M/empty.s3m", CID_S3M, AudioCodecs.S3M, 126720, 0, -1, 0, false, CF_SEQ_WAV, STEREO, "ScreamTracker Module / OpenMPT", 32, 13936, testStream: false);
            // No distinctive header
            testGenericAudio("S3M/s3m.s3m", CID_S3M, AudioCodecs.S3M, 404846, 2, -1, 0, false, CF_SEQ_WAV, STEREO, "ScreamTracker Module", 32, 626624, testStream: false);
            // This one contains extra instructions
            // No distinctive header
            testGenericAudio("S3M/s3m2.s3m", CID_S3M, AudioCodecs.S3M, 9796, 2, -1, 0, false, CF_SEQ_WAV, STEREO, "ScreamTracker Module", 32, 17870, testStream: false);
            // This one contains yet other extra instructions
            // No distinctive header
            testGenericAudio("S3M/s3m3.s3m", CID_S3M, AudioCodecs.S3M, 475070, 1, -1, 0, false, CF_SEQ_WAV, STEREO, "ScreamTracker Module", 32, 375488, testStream: false);
        }

        [TestMethod]
        public void Audio_XM()
        {
            testGenericAudio("XM/empty.xm", CID_XM, AudioCodecs.XM, 55172, 1, -1, 0, false, CF_SEQ_WAV, STEREO, "Extended Module / OpenMPT 1.26.14.00", 60, 55729);
            testGenericAudio("XM/xm.xm", CID_XM, AudioCodecs.XM, 260667, 2, -1, 0, false, CF_SEQ_WAV, STEREO, "Extended Module / FastTracker v2.00", 60, 430062);
        }

        [TestMethod]
        public void Audio_DSF_PSF()
        {
            testGenericAudio("PSF/psf.psf", CID_PSF, AudioCodecs.PSF, 159000, 10, -1, 44100, false, CF_SEQ_WAV, STEREO, "Portable Sound Format / Playstation", 0, 204788);
            testGenericAudio("PSF/nolength.PSF", CID_PSF, AudioCodecs.PSF, 180000, 13, -1, 44100, false, CF_SEQ_WAV, STEREO, "Portable Sound Format / Playstation", 0, 287437);
            testGenericAudio("PSF/08 Game Over.minincsf", CID_PSF, AudioCodecs.PSF, 60000, 0, -1, 44100, false, CF_SEQ_WAV, STEREO, "Portable Sound Format / Nintendo DS", 0, 20);
            testGenericAudio("DSF/adgpp_PLAY_01_05.dsf", CID_PSF, AudioCodecs.PSF, 26200, 0, -1, 44100, false, CF_SEQ_WAV, STEREO, "Portable Sound Format / Dreamcast", 0, 30, testStream: true, alternate: 1);
        }

        [TestMethod]
        public void Audio_SPC()
        {
            testGenericAudio("SPC/spc.spc", CID_SPC, AudioCodecs.SPC, 69, 7635, -1, 32000, false, CF_SEQ_WAV, STEREO, "SPC700 Sound Files", 209, 65852);
        }

        [TestMethod]
        public void Audio_VQF()
        {
            testGenericAudio("VQF/vqf.vqf", CID_VQF, AudioCodecs.TwinVQ, 120130, 20, -1, 22050, false, CF_LOSSY, MONO, "TwinVQ", 174, 300332);
        }

        [TestMethod]
        public void Audio_TAK()
        {
            testGenericAudio("TAK/003 BlackBird.tak", CID_TAK, AudioCodecs.TAK, 6082, 634, 16, 44100, false, CF_LOSSLESS, STEREO, "Tom's lossless Audio Kompressor", 0, 476797);
        }

        [TestMethod]
        public void Audio_WAV()
        {
            testGenericAudio("WAV/wav.wav", CID_WAV, AudioCodecs.MS_PCM, 7646, 1411, 16, 44100, false, CF_LOSSLESS, STEREO, "PCM (uncompressed audio) / Microsoft PCM (uncompressed)", 44, 1348720);
            testGenericAudio("WAV/rifx.wav", CID_WAV, AudioCodecs.Unknown, 150, 2117, 24, 44100, false, CF_LOSSLESS, STEREO, "PCM (uncompressed audio) / Unknown", 80, 39690);
            testGenericAudio("WAV/cortissimo.wav", CID_WAV, AudioCodecs.IEEE_FLOAT, 187, 6144, 32, 96000, false, CF_LOSSLESS, STEREO, "PCM (uncompressed audio) / IEEE float", 80, 143544);
        }

        [TestMethod]
        public void Audio_WV()
        {
            // V3 won't be auto-detected from data stream
            testGenericAudio("WV/losslessv3.WV", CID_WAVPACK, AudioCodecs.WAVPack, 7646, 659, -1, 44100, false, CF_LOSSLESS, STEREO, "WAVPack", 44, 629811, testStream: false);
            testGenericAudio("WV/lossyv3.WV", CID_WAVPACK, AudioCodecs.WAVPack, 7646, 342, 4, 44100, false, CF_LOSSY, STEREO, "WAVPack", 44, 326945, testStream: false);
            testGenericAudio("WV/lossyv440.wv", CID_WAVPACK, AudioCodecs.WAVPack, 7646, 206, 16, 44100, false, CF_LOSSY, STEREO, "WAVPack", 132, 196658);
            testGenericAudio("WV/losslessv4.wv", CID_WAVPACK, AudioCodecs.WAVPack, 6082, 645, 16, 44100, false, CF_LOSSLESS, STEREO, "WAVPack", 154, 490420);
            // Mono, 8 bits per sample
            testGenericAudio("WV/mono_8bit.wv", CID_WAVPACK, AudioCodecs.WAVPack, 100, 121, 8, 48000, false, CF_LOSSLESS, MONO, "WAVPack", 32, 1516);
            // Six channels in three blocks, sample rate stored in a sub-block
            testGenericAudio("WV/5.1_37800hz.wv", CID_WAVPACK, AudioCodecs.WAVPack, 100, 322, 16, 37800, false, CF_LOSSLESS, ISO_3_2_1, "WAVPack", 32, 4026);
        }

        [TestMethod]
        public void Audio_OFR()
        {
            testGenericAudio("OFR/BlackBird.ofr", CID_OFR, AudioCodecs.OptimFROG, 6082, 620, 16, 44100, false, CF_LOSSLESS, STEREO, "OptimFROG", 0, 471627);
        }

        [TestMethod]
        public void Audio_TTA()
        {
            testGenericAudio("TTA/BlackBird.tta", CID_TTA, AudioCodecs.TrueAudio, 6082, 659, 16, 44100, false, CF_LOSSY, STEREO, "True Audio", 0, 501282);
        }

        [TestMethod]
        public void Audio_AIFF()
        {
            testGenericAudio("AIF/aiff_empty.aif", CID_AIFF, AudioCodecs.AIFF, 2937, 512, 32, 8000, false, CF_LOSSLESS, STEREO, "Audio Interchange File Format", 120, 187960);
        }

        [TestMethod]
        public void Audio_AIFC()
        {
            testGenericAudio("AIF/aifc_tagged.aif", CID_AIFF, AudioCodecs.AIFF, 2937, 128, 8, 8000, false, CF_LOSSY, STEREO, "Audio Interchange File Format", 146, 47002);
        }

        [TestMethod]
        public void Audio_VGM()
        {
            testGenericAudio("VGM/vgm.vgm", CID_VGM, AudioCodecs.VGM, 86840, 1, -1, 44100, false, CF_SEQ_WAV, STEREO, "Video Game Music", 4, 7708);
            // Can't autodetect that
            testGenericAudio("VGM/vgz.vgz", CID_VGM, AudioCodecs.VGM, 232584, 3, -1, 44100, false, CF_SEQ_WAV, STEREO, "Video Game Music", 4, 589589, testStream: false);
        }

        [TestMethod]
        public void Audio_GYM()
        {
            testGenericAudio("GYM/gym.gym", CID_GYM, AudioCodecs.GYM, 73000, 37, -1, 44100, false, CF_SEQ_WAV, STEREO, "Genesis YM2612", 428, 341133);
        }

        [TestMethod]
        public void Audio_AA()
        {
            testGenericAudio("AA/aa.aa", CID_AA, AudioCodecs.AA, 2967, 1, -1, 8500, false, CF_LOSSY, MONO, "Audible (legacy) / Acelp.net", 26806, 3152173);
        }

        [TestMethod]
        public void Audio_CAF()
        {
            testGenericAudio("CAF/caf.caf", CID_CAF, AudioCodecs.Linear_PCM, 3235, 176, 8, 11025, false, CF_LOSSLESS, STEREO, "Apple Core Audio / Linear PCM (uncompressed)", 4080, 71340);
            // No bit depth in the header of compressed formats
            testGenericAudio("CAF/alac.caf", CID_CAF, AudioCodecs.ALAC, 200, 141, -1, 44100, true, CF_LOSSLESS, STEREO, "Apple Core Audio / Apple lossless audio", 136, 3541);
        }

        [TestMethod]
        public void Audio_MKA()
        {
            testGenericAudio("MKA/mka.mka", CID_MKA, AudioCodecs.MPEG, 3422, 128, -1, 44100, false, CF_LOSSY, STEREO, "Matroska / MPEG-1 Audio (Layer II)", 459, 69016);
            testGenericAudio("MKA/no_info_duration.webm", CID_MKA, AudioCodecs.OPUS, 7159, 126, 0, 48000, false, CF_LOSSY, MONO, "Matroska / Opus Interactive Audio Codec", 167, 112605);
            // Audio track without the "default" flag
            testGenericAudio("MKA/flac_not_default.mka", CID_MKA, AudioCodecs.FLAC, 500, 482, 24, 48000, false, CF_LOSSLESS, STEREO, "Matroska / Free Lossless Audio Codec", 503, 30100);
            // Audio track after a video track
            testGenericAudio("MKA/video_first.mka", CID_MKA, AudioCodecs.Linear_PCM, 600, 297, 16, 22050, false, CF_LOSSLESS, MONO, "Matroska / Linear PCM (uncompressed)", 721, 22271);
        }

        [TestMethod]
        public void Audio_SPX()
        {
            testGenericAudio("SPX/empty.spx", CID_OGG, AudioCodecs.Speex, 15675, 9, -1, 8000, false, CF_LOSSY, MONO, "OGG / Speex", 156, 17010);
            testGenericAudio("SPX/stereo.spx", CID_OGG, AudioCodecs.Speex, 8715, 17, -1, 8000, false, CF_LOSSY, STEREO, "OGG / Speex", 322, 18119);
        }

        [TestMethod]
        public void Audio_QOA()
        {
            testGenericAudio("QOA/Indoor_fan_off.qoa", CID_QOA, AudioCodecs.QOA, 7656, 155, -1, 48000, false, CF_LOSSY, MONO, "Quite OK Audio", 8, 148736);
            testGenericAudio("QOA/58_guitar_sarasate_stereo.qoa", CID_QOA, AudioCodecs.QOA, 8000, 570, -1, 44100, false, CF_LOSSY, STEREO, "Quite OK Audio", 8, 570000);
        }

        [TestMethod]
        public void Audio_GBS()
        {
            testGenericAudio("GBS/DMG-F4-USA.gbs", CID_GBS, AudioCodecs.GBS, 0, -1, 16, -1, false, CF_SYNTHESIZED, STEREO, "GameBoy Sound", 0, 4780);
            testGenericAudio("GBS/DMG-XA-NOE.gbs", CID_GBS, AudioCodecs.GBS, 0, -1, 16, -1, false, CF_SYNTHESIZED, STEREO, "GameBoy Sound", 0, 16613);
        }
#pragma warning restore S2699 // Tests should include assertions
    }
}