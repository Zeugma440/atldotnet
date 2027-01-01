using ATL.AudioData;
using ATL.AudioData.IO;
using static ATL.AudioData.MetaDataIOFactory;

namespace ATL.test.IO.MetaData
{
    [TestClass]
    public class AIF : MetaIOTest
    {
        public AIF()
        {
            emptyFile = "AIF/empty.aif";
            notEmptyFile = "AIF/aiff.aiff";
            tagType = MetaDataIOFactory.TagType.NATIVE;

            // Initialize specific test data
            testData = new TagHolder
            {
                Title = "woodblock",
                Artist = "Prosonus",
                Comment = "Popyright 0000, Prosonus",
                Copyright = "Copyright 1991, Prosonus"
            };

            supportsInternationalChars = false;
            supportsExtraEmbeddedPictures = false;
        }

        [TestMethod]
        public void TagIO_R_AIF_simple()
        {
            new ConsoleLogger();

            string location = TestUtils.GetResourceLocationRoot() + notEmptyFile;
            AudioDataManager theFile = new AudioDataManager(ATL.AudioData.AudioDataIOFactory.GetInstance().GetFromPath(location) );

            readExistingTagsOnFile(theFile, 0);
        }

        [TestMethod]
        public void TagIO_RW_AIF_Existing()
        {
            test_RW_Existing(notEmptyFile, 0, true, false); // Bit-per-bit comparison not possible yet due to field order differences
        }

        [TestMethod]
        public void TagIO_RW_AIF_Empty()
        {
            test_RW_Empty(emptyFile, true, true, true, true);
        }

        [TestMethod]
        public void TagIO_RW_AIF_ID3v2()
        {
            new ConsoleLogger();
            string testFileLocation = TestUtils.CopyAsTempTestFile("AIF/tiny.aiff");

            var track = new Track(testFileLocation);
            track.AdditionalFields["REPLAYGAIN_TRACK_GAIN"] = "-4.25 dB";
            track.AdditionalFields["REPLAYGAIN_TRACK_PEAK"] = "0.500000";
            Console.WriteLine(track.Save(TagType.ID3V2));

            var saved = new Track(testFileLocation);
            Assert.AreEqual(2, saved.AdditionalFields.Count);
            Assert.AreEqual("-4.25 dB",saved.AdditionalFields["REPLAYGAIN_TRACK_GAIN"]);
            Assert.AreEqual("0.500000", saved.AdditionalFields["REPLAYGAIN_TRACK_PEAK"]);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }
    }
}
