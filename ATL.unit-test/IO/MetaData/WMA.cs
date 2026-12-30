using ATL.AudioData;
using ATL.AudioData.IO;
using Commons;
using static ATL.PictureInfo;

namespace ATL.test.IO.MetaData
{
    /*
     * IMPLEMENTED USE CASES
     *  
     *  1. Single metadata fields
     *                                Read  | Add   | Remove
     *  Supported textual field     |   x   |  x    | x
     *  Unsupported textual field   |   x   |  x    | x
     *  Supported picture           |   x   |  x    | x
     *  Unsupported picture         |   x   |  x    | x
     *  
     *  2. General behaviour
     *  
     *  Whole tag removal
     *  
     *  Conservation of unmodified tag items after tag editing
     *  Conservation of unsupported tag field after tag editing
     *  Conservation of supported pictures after tag editing
     *  Conservation of unsupported pictures after tag editing
     *  
     *  3. Specific behaviour
     *  
     *  Remove single supported picture (from normalized type and index)
     *  Remove single unsupported picture (with multiple pictures; checking if removing pic 2 correctly keeps pics 1 and 3)
     *
     */

    /*
     * TODO
     * 
     * FUNCTIONAL
     * 
     * Individual picture removal (from index > 1)
     * 
     * Test multiplicity of field names
     * 
     * 
     * TECHNICAL
     * 
     * Exact picture data conservation after tag editing
     * 
     * 
    */


    [TestClass]
    public class WMA : MetaIOTest
    {
        public WMA()
        {
            emptyFile = "WMA/empty_full.wma";
            notEmptyFile = "WMA/wma.wma";
            tagType = MetaDataIOFactory.TagType.NATIVE;
            titleFieldCode = "WM/TITLE";

            testData.Conductor = null;
            testData.Date = DateTime.MinValue;
            testData.SortAlbum = "SortAlbum";
            testData.SortArtist = "SortArtist";
            testData.SortTitle = "SortTitle";
            testData.Group = "Group";
            testData.PublishingDate = DateTime.Parse("1998-07-21");
            testData.AudioSourceUrl = "https://somewhe.re";
        }

        [TestMethod]
        public void TagIO_R_WMA_simple()
        {
            new ConsoleLogger();

            string location = TestUtils.GetResourceLocationRoot() + notEmptyFile;
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            readExistingTagsOnFile(theFile);
        }

        [TestMethod]
        public void TagIO_RW_WMA_Empty()
        {
            new ConsoleLogger();

            // Source : totally metadata-free WMA
            string location = TestUtils.GetResourceLocationRoot() + emptyFile;
            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));


            // Check that it is indeed metadata-free
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.NativeTag);
            Assert.IsFalse(theFile.NativeTag.Exists);

            // Construct a new tag
            TagHolder theTag = new TagHolder();
            theTag.Title = "Test !!";
            theTag.Album = "Album";
            theTag.Artist = "Artist";
            theTag.AlbumArtist = "Mike";
            theTag.Comment = "This is a test";
            theTag.Date = DateTime.Parse("2008/01/01");
            theTag.Genre = "Merengue";
            theTag.TrackNumber = "1";
            theTag.TrackTotal = 1;
            theTag.DiscNumber = 2;
            theTag.Composer = "Me";
            theTag.Popularity = 2.0f / 5;
            theTag.Copyright = "父";
            theTag.Conductor = "John Johnson Jr.";
            theTag.AudioSourceUrl = "https://anywhe.re";

            // Add the new tag and check that it has been indeed added with all the correct information
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.NATIVE, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.NativeTag);
            Assert.IsTrue(theFile.NativeTag.Exists);

            Assert.AreEqual("Test !!", theFile.NativeTag.Title);
            Assert.AreEqual("Album", theFile.NativeTag.Album);
            Assert.AreEqual("Artist", theFile.NativeTag.Artist);
            Assert.AreEqual("Mike", theFile.NativeTag.AlbumArtist);
            Assert.AreEqual("This is a test", theFile.NativeTag.Comment);
            Assert.AreEqual(2008, theFile.NativeTag.Date.Year);
            Assert.AreEqual("Merengue", theFile.NativeTag.Genre);
            Assert.AreEqual("1", theFile.NativeTag.TrackNumber);
            Assert.AreEqual(2, theFile.NativeTag.DiscNumber);
            Assert.AreEqual((float)(2.0 / 5), theFile.NativeTag.Popularity);
            Assert.AreEqual("Me", theFile.NativeTag.Composer);
            Assert.AreEqual("父", theFile.NativeTag.Copyright);
            Assert.AreEqual("John Johnson Jr.", theFile.NativeTag.Conductor);
            Assert.AreEqual("https://anywhe.re", theFile.NativeTag.AudioSourceUrl);


            // Setting a standard field using additional fields shouldn't be possible
            theTag.Title = "THE TITLE";

            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, tagType, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            var meta = theFile.getMeta(tagType);
            Assert.IsNotNull(meta);
            Assert.IsTrue(meta.Exists);

            Assert.AreEqual("THE TITLE", meta.Title);

            theTag.AdditionalFields = new Dictionary<string, string> { { titleFieldCode, "THAT TITLE" } };

            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, tagType, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            meta = theFile.getMeta(tagType);
            Assert.IsNotNull(meta);
            Assert.IsTrue(meta.Exists);

            Assert.AreEqual("THE TITLE", meta.Title);


            // Remove the tag and check that it has been indeed removed
            Assert.IsTrue(theFile.RemoveTagFromFile(MetaDataIOFactory.TagType.NATIVE, parameters));

            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.NativeTag);
            Assert.IsFalse(theFile.NativeTag.Exists);


            // Check that the resulting file (working copy that has been tagged, then untagged) remains identical to the original file (i.e. no byte lost nor added)
            FileInfo originalFileInfo = new FileInfo(location);
            FileInfo testFileInfo = new FileInfo(testFileLocation);

            Assert.AreEqual(originalFileInfo.Length, testFileInfo.Length);

            string originalMD5 = TestUtils.GetFileMD5Hash(location);
            string testMD5 = TestUtils.GetFileMD5Hash(testFileLocation);

            Assert.IsTrue(originalMD5.Equals(testMD5));

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_WMA_Empty_NonWM()
        {
            new ConsoleLogger();

            // Source : WMA with remaining non-WM metadata used for playback (isVBR, DeviceConformanceTemplate, WMFSDKxxx)
            string location = TestUtils.GetResourceLocationRoot() + "WMA/empty_non-WMFields.wma";
            string testFileLocation = TestUtils.CopyAsTempTestFile("WMA/empty_non-WMFields.wma");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Check that it is indeed tag-free
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.NativeTag);

            // Construct a new tag
            TagHolder theTag = new TagHolder();
            theTag.Title = "Test !!";
            theTag.Album = "Album";
            theTag.Artist = "Artist";
            theTag.AlbumArtist = "Mike";
            theTag.Comment = "This is a test";
            theTag.Date = DateTime.Parse("2008/01/01");
            theTag.Genre = "Merengue";
            theTag.TrackNumber = "1";
            theTag.TrackTotal = 1;
            theTag.DiscNumber = 2;
            theTag.Composer = "Me";
            theTag.Copyright = "父";
            theTag.Conductor = "John Johnson Jr.";
            theTag.AudioSourceUrl = "https://anywhe.re";

            // Add the new tag and check that it has been indeed added with all the correct information
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.NATIVE, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.NativeTag);
            Assert.IsTrue(theFile.NativeTag.Exists);

            Assert.AreEqual("Test !!", theFile.NativeTag.Title);
            Assert.AreEqual("Album", theFile.NativeTag.Album);
            Assert.AreEqual("Artist", theFile.NativeTag.Artist);
            Assert.AreEqual("Mike", theFile.NativeTag.AlbumArtist);
            Assert.AreEqual("This is a test", theFile.NativeTag.Comment);
            Assert.AreEqual(2008, theFile.NativeTag.Date.Year);
            Assert.AreEqual("Merengue", theFile.NativeTag.Genre);
            Assert.AreEqual("1", theFile.NativeTag.TrackNumber);
            Assert.AreEqual(2, theFile.NativeTag.DiscNumber);
            Assert.AreEqual("Me", theFile.NativeTag.Composer);
            Assert.AreEqual("父", theFile.NativeTag.Copyright);
            Assert.AreEqual("John Johnson Jr.", theFile.NativeTag.Conductor);
            Assert.AreEqual("https://anywhe.re", theFile.NativeTag.AudioSourceUrl);


            // Remove the tag and check that it has been indeed removed
            parameters.ASF_keepNonWMFieldsWhenRemovingTag = true;
            Assert.IsTrue(theFile.RemoveTagFromFile(MetaDataIOFactory.TagType.NATIVE, parameters));

            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.NativeTag);


            // Check that the resulting file (working copy that has been tagged, then untagged) remains identical to the original file (i.e. no byte lost nor added)
            FileInfo originalFileInfo = new FileInfo(location);
            FileInfo testFileInfo = new FileInfo(testFileLocation);

            Assert.AreEqual(originalFileInfo.Length, testFileInfo.Length);

            string originalMD5 = TestUtils.GetFileMD5Hash(location);
            string testMD5 = TestUtils.GetFileMD5Hash(testFileLocation);

            Assert.IsTrue(originalMD5.Equals(testMD5));

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_WMA_Existing()
        {
            new ConsoleLogger();

            // Source : MP3 with existing tag incl. unsupported picture (Conductor); unsupported field (WM/Mood)
            string testFileLocation = TestUtils.CopyAsTempTestFile(notEmptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Add a new supported field and a new supported picture
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters));

            TagHolder theTag = new TagHolder();
            theTag.Conductor = "John Jackman";

            PictureInfo picInfo = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic1.jpg"), PictureInfo.PIC_TYPE.Back);
            var testPics = theTag.EmbeddedPictures;
            testPics.Add(picInfo);
            theTag.EmbeddedPictures = testPics;


            // Add the new tag and check that it has been indeed added with all the correct information
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.NATIVE, parameters).GetAwaiter().GetResult());

            readExistingTagsOnFile(theFile, 3);

            // Additional supported field
            Assert.AreEqual("John Jackman", theFile.NativeTag.Conductor);

#pragma warning disable CA1416
            foreach (PictureInfo pic in theFile.NativeTag.EmbeddedPictures)
            {
                if (pic.PicType.Equals(PIC_TYPE.Back))
                {
                    Assert.AreEqual(0x04, pic.NativePicCode);
                    var imgProps = ImageUtils.GetImageProperties(pic.PictureData);
                    Assert.AreEqual(ImageFormat.Jpeg, imgProps.Format);
                    Assert.AreEqual(900, imgProps.Width);
                    Assert.AreEqual(600, imgProps.Height);
                    break;
                }
            }
#pragma warning restore CA1416

            // Remove the additional supported field
            theTag = new TagHolder();
            theTag.Conductor = "";

            // Remove additional picture
            picInfo = new PictureInfo(PictureInfo.PIC_TYPE.Back);
            picInfo.MarkedForDeletion = true;
            testPics.Add(picInfo);
            theTag.EmbeddedPictures = testPics;

            // Add the new tag and check that it has been indeed added with all the correct information
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.NATIVE, parameters).GetAwaiter().GetResult());

            readExistingTagsOnFile(theFile);

            // Additional removed field
            Assert.AreEqual("", theFile.NativeTag.Conductor);


            // Check that the resulting file (working copy that has been tagged, then untagged) remains identical to the original file (i.e. no byte lost nor added)
            /* Not possible yet due to zone order differences
                        FileInfo originalFileInfo = new FileInfo(location);
                        FileInfo testFileInfo = new FileInfo(testFileLocation);

                        Assert.AreEqual(originalFileInfo.Length, testFileInfo.Length);

                        string originalMD5 = TestUtils.GetFileMD5Hash(location);
                        string testMD5 = TestUtils.GetFileMD5Hash(testFileLocation);

                        Assert.IsTrue(originalMD5.Equals(testMD5));
            */
            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_WMA_Unsupported_Empty()
        {
            // Source : tag-free file
            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Check that it is indeed tag-free
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.NativeTag);
            Assert.IsFalse(theFile.NativeTag.Exists);


            // Add new unsupported fields
            TagData theTag = new TagData();
            theTag.AdditionalFields.Add(new MetaFieldInfo(MetaDataIOFactory.TagType.NATIVE, "TEST", "This is a test 父"));
            theTag.AdditionalFields.Add(new MetaFieldInfo(MetaDataIOFactory.TagType.NATIVE, "TEST2", "This is another test 父"));

            // Add new unsupported pictures
            PictureInfo picInfo = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic1.jpg"), PIC_TYPE.Unsupported, MetaDataIOFactory.TagType.NATIVE, 0xAA);
            theTag.Pictures.Add(picInfo);
            picInfo = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic2.jpg"), PIC_TYPE.Unsupported, MetaDataIOFactory.TagType.NATIVE, 0xAB);
            theTag.Pictures.Add(picInfo);


            theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.NATIVE, parameters).GetAwaiter().GetResult();

            parameters.ReadAllMetaFrames = true;
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.NativeTag);
            Assert.IsTrue(theFile.NativeTag.Exists);

            Assert.AreEqual(2, theFile.NativeTag.AdditionalFields.Count);

            Assert.IsTrue(theFile.NativeTag.AdditionalFields.Keys.Contains("TEST"));
            Assert.AreEqual("This is a test 父", theFile.NativeTag.AdditionalFields["TEST"]);

            Assert.IsTrue(theFile.NativeTag.AdditionalFields.Keys.Contains("TEST2"));
            Assert.AreEqual("This is another test 父", theFile.NativeTag.AdditionalFields["TEST2"]);

            Assert.AreEqual(2, theFile.NativeTag.EmbeddedPictures.Count);

#pragma warning disable CA1416
            byte found = 0;
            foreach (PictureInfo pic in theFile.NativeTag.EmbeddedPictures)
            {
                if (pic.PicType.Equals(PIC_TYPE.Unsupported) && pic.NativePicCode.Equals(0xAA))
                {
                    var imgProps = ImageUtils.GetImageProperties(pic.PictureData);
                    Assert.AreEqual(ImageFormat.Jpeg, imgProps.Format);
                    Assert.AreEqual(900, imgProps.Width);
                    Assert.AreEqual(600, imgProps.Height);
                    found++;
                }
                else if (pic.PicType.Equals(PIC_TYPE.Unsupported) && pic.NativePicCode.Equals(0xAB))
                {
                    var imgProps = ImageUtils.GetImageProperties(pic.PictureData);
                    Assert.AreEqual(ImageFormat.Jpeg, imgProps.Format);
                    Assert.AreEqual(900, imgProps.Width);
                    Assert.AreEqual(290, imgProps.Height);
                    found++;
                }
            }
            Assert.AreEqual(2, found);
#pragma warning restore CA1416

            // Remove the additional unsupported field
            theTag = new TagData();
            MetaFieldInfo fieldInfo = new MetaFieldInfo(MetaDataIOFactory.TagType.NATIVE, "TEST");
            fieldInfo.MarkedForDeletion = true;
            theTag.AdditionalFields.Add(fieldInfo);

            // Remove additional picture
            picInfo = new PictureInfo(MetaDataIOFactory.TagType.NATIVE, 0xAA);
            picInfo.MarkedForDeletion = true;
            theTag.Pictures.Add(picInfo);

            // Add the new tag and check that it has been indeed added with all the correct information
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.NATIVE, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.NativeTag);
            Assert.IsTrue(theFile.NativeTag.Exists);

            // Additional removed field
            Assert.AreEqual(1, theFile.NativeTag.AdditionalFields.Count);
            Assert.IsTrue(theFile.NativeTag.AdditionalFields.Keys.Contains("TEST2"));
            Assert.AreEqual("This is another test 父", theFile.NativeTag.AdditionalFields["TEST2"]);

            // Pictures
            Assert.AreEqual(1, theFile.NativeTag.EmbeddedPictures.Count);

#pragma warning disable CA1416
            found = 0;
            foreach (PictureInfo pic in theFile.NativeTag.EmbeddedPictures)
            {
                if (pic.PicType.Equals(PIC_TYPE.Unsupported) && pic.NativePicCode.Equals(0xAB))
                {
                    var imgProps = ImageUtils.GetImageProperties(pic.PictureData);
                    Assert.AreEqual(ImageFormat.Jpeg, imgProps.Format);
                    Assert.AreEqual(900, imgProps.Width);
                    Assert.AreEqual(290, imgProps.Height);
                    found++;
                }
            }
            Assert.AreEqual(1, found);
#pragma warning restore CA1416

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_WMA_Unsupported_Classes_1_6()
        {
            // Source : file with classes 1 and 6 fields (MediaClassPrimaryID, LeakyBucketPairs)
            string testFileLocation = TestUtils.CopyAsTempTestFile("WMA/classes1&6.wma");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            string mediaClassPrimaryIdValue64 = "vH1g0SPj4kuGoUikKihEHg==";
            string leakyValue64 = "AADAXQAAEY8kADB1AAB3mhwAyK8AAP/+EQCQ4gAAtz0NAADCAQBpEgUAgKkDAEbIAAAwVwUAzAAAACChBwCPAAAAkCMLAGIAAABAQg8ARwAAAMBcFQAzAAAAIAsgACIAAABAS0wADgAAAICWmAAHAAAA";

            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.NativeTag);
            Assert.IsTrue(theFile.NativeTag.Exists);

            Assert.AreEqual(mediaClassPrimaryIdValue64, theFile.NativeTag.AdditionalFields["WM/MediaClassPrimaryID"]);
            Assert.AreEqual(leakyValue64, theFile.NativeTag.AdditionalFields["ASFLeakyBucketPairs"]);

            TagHolder theTag = new TagHolder();
            theTag.Conductor = "John Jackman";

            // Add the new tag and check that it has been indeed added with all the correct information
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.NATIVE, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.NativeTag);
            Assert.IsTrue(theFile.NativeTag.Exists);

            Assert.AreEqual(mediaClassPrimaryIdValue64, theFile.NativeTag.AdditionalFields["WM/MediaClassPrimaryID"]);
            Assert.AreEqual(leakyValue64, theFile.NativeTag.AdditionalFields["ASFLeakyBucketPairs"]);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_WMA_PublisherSortAndOriginalFields()
        {
            new ConsoleLogger();

            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            Track theTrack = new Track(testFileLocation)
            {
                Publishers = ["publisher"],
                SortAlbumArtists = ["sort album artist"],
                OriginalArtists = ["original artist"],
                OriginalAlbum = "original album"
            };
            Assert.IsTrue(theTrack.Save());

            theTrack = new Track(testFileLocation);
            Assert.AreEqual("publisher", theTrack.Publishers.Single());
            Assert.AreEqual("sort album artist", theTrack.SortAlbumArtists.Single());
            Assert.AreEqual("original artist", theTrack.OriginalArtists.Single());
            Assert.AreEqual("original album", theTrack.OriginalAlbum);
            Assert.AreEqual(0, theTrack.AdditionalFields.Count);

            // Fields must be saved using the names other taggers use
            string fileContents = System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(testFileLocation));
            string fileContentsOdd = System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(testFileLocation)[1..]);
            foreach (string name in new[] { "WM/Publisher", "WM/AlbumArtistSortOrder", "WM/OriginalArtist", "WM/OriginalAlbumTitle" })
                Assert.IsTrue(fileContents.Contains(name + "\0") || fileContentsOdd.Contains(name + "\0"), name);

            // Removal
            theTrack.Publishers = [];
            theTrack.SortAlbumArtists = [];
            theTrack.OriginalArtists = [];
            theTrack.OriginalAlbum = "";
            Assert.IsTrue(theTrack.Save());

            theTrack = new Track(testFileLocation);
            Assert.AreEqual(0, theTrack.Publishers.Count);
            Assert.AreEqual(0, theTrack.SortAlbumArtists.Count);
            Assert.AreEqual(0, theTrack.OriginalArtists.Count);
            Assert.AreEqual("", theTrack.OriginalAlbum);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        [DataRow("WMA/classes1&6.wma", "1")]
        [DataRow("WMA/wma.wma", "0")]
        public void TagIO_RW_WMA_BooleanFields(string resource, string expectedValue)
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile(resource);
            var theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));
            var parameters = new ReadWriteOptions { ReadAllMetaFrames = true };

            AssertBooleanFields();
            var track = new Track(testFileLocation) { Title = "Updated title" };
            Assert.IsTrue(track.Save());
            AssertBooleanFields();

            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);

            void AssertBooleanFields()
            {
                Assert.IsTrue(theFile.ReadFromFile(parameters));
                var metadata = theFile.NativeTag as ATL.AudioData.IO.WMA;
                Assert.IsNotNull(metadata);

                // These files store IsVBR both for the whole file and for the audio stream.
                var fields = metadata.GetAdditionalFields().Where(field => field.NativeFieldCode == "IsVBR").ToArray();
                Assert.AreEqual(expectedValue, fields.Single(field => field.StreamNumber == 0).Value);
                Assert.AreEqual(expectedValue, fields.Single(field => field.StreamNumber == 1).Value);
            }
        }

        [TestMethod]
        public void TagIO_R_WMA_Rating()
        {
            assumeRatingInFile("_Ratings/windows7/0.wma", 0, MetaDataIOFactory.TagType.NATIVE, true);
            assumeRatingInFile("_Ratings/windows7/1.wma", 1.0 / 5, MetaDataIOFactory.TagType.NATIVE);
            assumeRatingInFile("_Ratings/windows7/2.wma", 2.0 / 5, MetaDataIOFactory.TagType.NATIVE);
            assumeRatingInFile("_Ratings/windows7/3.wma", 3.0 / 5, MetaDataIOFactory.TagType.NATIVE);
            assumeRatingInFile("_Ratings/windows7/4.wma", 4.0 / 5, MetaDataIOFactory.TagType.NATIVE);
            assumeRatingInFile("_Ratings/windows7/5.wma", 1, MetaDataIOFactory.TagType.NATIVE);
        }

        [TestMethod]
        public void TagIO_RW_WMA_ID3v1()
        {
            test_RW_Cohabitation(MetaDataIOFactory.TagType.NATIVE, MetaDataIOFactory.TagType.ID3V1);
        }

        [TestMethod]
        public void TagIO_RW_WMA_ID3v2()
        {
            test_RW_Cohabitation(MetaDataIOFactory.TagType.NATIVE, MetaDataIOFactory.TagType.ID3V2);
        }

        [TestMethod]
        public void TagIO_RW_WMA_APE()
        {
            test_RW_Cohabitation(MetaDataIOFactory.TagType.NATIVE, MetaDataIOFactory.TagType.APE);
        }

        [TestMethod]
        public void TagIO_RW_WMA_AdditionalFieldsCase()
        {
            additionalFieldsCase(emptyFile, MetaDataIOFactory.TagType.NATIVE);
        }
    }
}
