using ATL.AudioData;
using ATL.AudioData.IO;

namespace ATL.test.IO.MetaData
{
    [TestClass]
    public class GBS : MetaIOTest
    {
        public GBS()
        {
            emptyFile = "GBS/empty.gbs";
            notEmptyFile = "GBS/gbs.gbs";
            tagType = MetaDataIOFactory.TagType.NATIVE;

            canMetaNotExist = false;
            supportsExtraEmbeddedPictures = false;

            // Initialize specific test data
            testData = new TagHolder
            {
                Title = "4-in-1 Fun Pak",
                Artist = "Marshall Parker",
                Copyright = "1992 Interplay"
            };
        }

        [TestMethod]
        public void TagIO_R_GBS_simple()
        {
            new ConsoleLogger();

            string location = TestUtils.GetResourceLocationRoot() + notEmptyFile;
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            readExistingTagsOnFile(theFile);
        }

        [TestMethod]
        public void TagIO_RW_GBS_Empty()
        {
            test_RW_Empty(emptyFile, true, true, true, true);
        }

        [TestMethod]
        public void tagIO_RW_GBS_Existing()
        {
            test_RW_Existing(notEmptyFile, 0, true, true);
        }
    }
}
