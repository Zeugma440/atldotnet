using ATL.AudioData;
using ATL.AudioData.IO;
using Commons;
using static ATL.PictureInfo;

namespace ATL.test.IO.MetaData
{
    /*
     * TODO TECHNICAL TESTS
     * 
     * Add a standard unsupported field => persisted as standard field in tag
     * Add a non-standard unsupported field => persisted as TXXX field
     * 
    */
    [TestClass]
    public class ID3v2 : MetaIOTest
    {
        public ID3v2()
        {
            emptyFile = "MP3/empty.mp3";
            notEmptyFile = "MP3/id3v2.3_UTF16.mp3";

            testData.PublishingDate = DateTime.Parse("1997-06-22T05:05:05");
            testData.SortAlbum = "SortAlbum";
            testData.SortAlbumArtist = "SortAlbumArtist";
            testData.SortArtist = "SortArtist";
            testData.SortTitle = "SortTitle";
            testData.Group = "Group";
            testData.SeriesTitle = "SeriesTitle";
            testData.SeriesPart = "2";
            testData.LongDescription = "LongDescription";
            testData.BPM = 0;
            testData.InvolvedPeople = "me" + ATL.Settings.InternalValueSeparator + "him" + ATL.Settings.InternalValueSeparator + "you" + ATL.Settings.InternalValueSeparator + "her";
            testData.OriginalReleaseDate = new DateTime(2003, 03, 23);

            tagType = MetaDataIOFactory.TagType.ID3V2;
            titleFieldCode = "TIT2";
            var pics = testData.EmbeddedPictures;
            foreach (PictureInfo pic in pics) pic.TagType = tagType;
            testData.EmbeddedPictures = pics;
        }

        [TestMethod]
        public void TagIO_R_ID3v22_simple()
        {
            string location = TestUtils.GetResourceLocationRoot() + "MP3/ID3v2.2 ANSI charset only.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            // Supported fields
            Assert.AreEqual("noTagnoTag", theFile.ID3v2.Title);
            Assert.AreEqual("ALBUM!", theFile.ID3v2.Album);
            Assert.AreEqual("ARTIST", theFile.ID3v2.Artist);
            Assert.AreEqual("ALBUMARTIST", theFile.ID3v2.AlbumArtist);
            Assert.AreEqual("I have no IDE and i must code", theFile.ID3v2.Comment);
            Assert.AreEqual(1997, theFile.ID3v2.Date.Year);
            Assert.AreEqual("House", theFile.ID3v2.Genre);
            Assert.AreEqual("1", theFile.ID3v2.TrackNumber);
            Assert.AreEqual(2, theFile.ID3v2.TrackTotal);
            Assert.AreEqual("COMP!", theFile.ID3v2.Composer);
            Assert.AreEqual(2, theFile.ID3v2.DiscNumber);
            Assert.AreEqual(3, theFile.ID3v2.DiscTotal);

            // Pictures
            Assert.AreEqual(1, theFile.ID3v2.EmbeddedPictures.Count);

#pragma warning disable CA1416
            byte found = 0;
            foreach (PictureInfo pic in theFile.ID3v2.EmbeddedPictures)
            {
                if (pic.PicType.Equals(PictureInfo.PIC_TYPE.Generic)) // Supported picture
                {
                    var imgProps = ImageUtils.GetImageProperties(pic.PictureData);
                    Assert.AreEqual(ImageFormat.Jpeg, imgProps.Format);
                    Assert.AreEqual(552, imgProps.Width);
                    Assert.AreEqual(656, imgProps.Height);
                    found++;
                }
            }
            Assert.AreEqual(1, found);
#pragma warning restore CA1416
        }

        [TestMethod]
        public void TagIO_R_ID3v22_UTF16()
        {
            // Source : MP3 with existing tag incl. unsupported picture (Conductor); unsupported field (MOOD)
            String location = TestUtils.GetResourceLocationRoot() + "MP3/ID3v2.2 UTF16.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            IMetaDataIO theMeta = theFile.ID3v2;

            Assert.IsNotNull(theMeta);
            Assert.IsTrue(theMeta.Exists);

            ((MetaDataHolder)theMeta).tagData.ToMap();

            // Supported fields
            Assert.AreEqual("bébé", theFile.ID3v2.Title);
            Assert.AreEqual("ALBUM!", theFile.ID3v2.Album);
            Assert.AreEqual("父", theFile.ID3v2.Artist);
            Assert.AreEqual("ALBUMARTIST", theFile.ID3v2.AlbumArtist);
            Assert.AreEqual("I have no IDE and i must code bébé 父", theFile.ID3v2.Comment);
            Assert.AreEqual(1997, theFile.ID3v2.Date.Year);
            Assert.AreEqual("House", theFile.ID3v2.Genre);
            Assert.AreEqual("1", theFile.ID3v2.TrackNumber);
            Assert.AreEqual(2, theFile.ID3v2.TrackTotal);
            Assert.AreEqual("COMP!", theFile.ID3v2.Composer);
            Assert.AreEqual(2, theFile.ID3v2.DiscNumber);
            Assert.AreEqual(3, theFile.ID3v2.DiscTotal);

            // Pictures
            Assert.AreEqual(1, theFile.ID3v2.EmbeddedPictures.Count);

#pragma warning disable CA1416
            byte found = 0;
            foreach (PictureInfo pic in theFile.ID3v2.EmbeddedPictures)
            {
                if (pic.PicType.Equals(PictureInfo.PIC_TYPE.Generic)) // Supported picture
                {
                    var imgProps = ImageUtils.GetImageProperties(pic.PictureData);
                    Assert.AreEqual(ImageFormat.Jpeg, imgProps.Format);
                    Assert.AreEqual(552, imgProps.Width);
                    Assert.AreEqual(656, imgProps.Height);
                    found++;
                }
            }
            Assert.AreEqual(1, found);
#pragma warning restore CA1416
        }

        [TestMethod]
        public void TagIO_R_ID3v22_3pictures()
        {
            // Source : MP3 with existing tag incl. unsupported picture (Conductor); unsupported field (MOOD)
            String location = TestUtils.GetResourceLocationRoot() + "MP3/ID3v2.2 3 pictures.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);


            // Pictures
            Assert.AreEqual(3, theFile.ID3v2.EmbeddedPictures.Count);

#pragma warning disable CA1416
            byte found = 0;
            foreach (PictureInfo pic in theFile.ID3v2.EmbeddedPictures)
            {
                if (pic.PicType.Equals(PictureInfo.PIC_TYPE.Generic)) // Supported picture
                {
                    var imgProps = ImageUtils.GetImageProperties(pic.PictureData);
                    Assert.AreEqual(ImageFormat.Png, imgProps.Format);
                    Assert.AreEqual(256, imgProps.Width);
                    Assert.AreEqual(256, imgProps.Height);
                    found++;
                }
            }
            Assert.AreEqual(3, found);
#pragma warning restore CA1416
        }

        [TestMethod]
        public void TagIO_R_ID3v23_UTF16()
        {
            // Source : MP3 with existing tag incl. unsupported picture (Conductor); unsupported field (MOOD)
            string location = TestUtils.GetResourceLocationRoot() + "MP3/id3v2.3_UTF16.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            try
            {
                testData.Date = DateTime.Parse("1997-06-20T04:04:00"); // No seconds in ID3v2.3
                testData.PublishingDate = DateTime.MinValue; // No publishing date in ID3v2.3
                testData.OriginalReleaseDate = new DateTime(2003, 01, 01); // Only year in ID3v2.3
                testData.BPM = 440;
                readExistingTagsOnFile(theFile);
            }
            finally
            {
                testData.Date = DateTime.Parse("1997-06-20T04:04:04");
                testData.PublishingDate = DateTime.Parse("1997-06-22T05:05:05");
                testData.OriginalReleaseDate = new DateTime(2003, 03, 23);
                testData.BPM = 0;
            }
        }

        [TestMethod]
        public void TagIO_R_ID3v24_UTF8()
        {
            // Source : MP3 with existing tag incl. unsupported picture (Conductor); unsupported field (MOOD)
            String location = TestUtils.GetResourceLocationRoot() + "MP3/id3v2.4_UTF8.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            readExistingTagsOnFile(theFile);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_Multiple_Genres()
        {
            // Expected values
            IList<string> expectedGenres = new List<string>
            {
                "Rock",
                "Pop",
                "Country"
            };

            R_ID3v2_Multiple_Genres(TestUtils.GetResourceLocationRoot() + "MP3/id3v2.4_multipleGenres.mp3", expectedGenres);
            R_ID3v2_Multiple_Genres(TestUtils.GetResourceLocationRoot() + "MP3/id3v2.3_UTF16_multipleGenres.mp3", expectedGenres);
            R_ID3v2_Multiple_Genres(TestUtils.GetResourceLocationRoot() + "MP3/id3v2.3_ISO_multipleGenres.mp3", expectedGenres);
        }

        private static void R_ID3v2_Multiple_Genres(string location, IList<string> expectedGenres)
        {
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            // Check if the two fields are indeed accessible
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters, false));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            IList<string> actualGenres = theFile.ID3v2.Genre.Split(ATL.Settings.InternalValueSeparator);
            Assert.AreEqual(expectedGenres.Count, actualGenres.Count);

            for (int i = 0; i < expectedGenres.Count; i++)
                Assert.AreEqual(expectedGenres[i], actualGenres[i]);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_Lyrics_Multiple()
        {
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(TestUtils.GetResourceLocationRoot() + "MP3/id3v2.3_3lyrics_LRC_A2.mp3"));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters, false));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            checkLyricsMultiple(theFile.ID3v2);
        }

        private static void checkLyricsMultiple(IMetaData meta)
        {
            bool hasLRC = false;
            bool hasLRCA2 = false;
            bool hasNativeSynch = false;
            Assert.AreEqual(3, meta.Lyrics.Count);

            for (int i = 0; i < 3; i++)
            {
                if (LyricsInfo.LyricsFormat.LRC == meta.Lyrics[i].Format)
                {
                    hasLRC = true;
                    Assert.AreEqual(59, meta.Lyrics[i].SynchronizedLyrics.Count);
                }
                if (LyricsInfo.LyricsFormat.LRC_A2 == meta.Lyrics[i].Format)
                {
                    hasLRCA2 = true;
                    Assert.AreEqual(81, meta.Lyrics[i].SynchronizedLyrics.Count);
                    Assert.AreEqual(5, meta.Lyrics[i].SynchronizedLyrics[3].Beats.Count);
                }
                if (LyricsInfo.LyricsFormat.SYNCHRONIZED == meta.Lyrics[i].Format) // SYLT with all beats flatted out
                {
                    hasNativeSynch = true;
                    Assert.AreEqual(197, meta.Lyrics[i].SynchronizedLyrics.Count);
                }
            }
            Assert.IsTrue(hasLRC);
            Assert.IsTrue(hasLRCA2);
            Assert.IsTrue(hasNativeSynch);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_Lyrics_Beats()
        {
            new ConsoleLogger();
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(TestUtils.GetResourceLocationRoot() + "MP3/id3v2.3_3lyrics_LRC_A2.mp3"));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters, false));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual(LyricsInfo.LyricsFormat.LRC_A2, theFile.ID3v2.Lyrics[1].Format);
            Assert.IsTrue(theFile.ID3v2.Lyrics[1].SynchronizedLyrics.Count > 0);

            var line = theFile.ID3v2.Lyrics[1].SynchronizedLyrics[3];
            Assert.AreEqual(5, line.Beats.Count);
            Assert.AreEqual("I'm wishing on a star", line.Text);
            Assert.AreEqual(28581, line.TimestampStart);
            Assert.AreEqual("I'm", line.Beats[0].Text);
            Assert.AreEqual(28581, line.Beats[0].TimestampStart);
            Assert.AreEqual(28981, line.Beats[0].TimestampEnd);
            Assert.AreEqual("wishing", line.Beats[1].Text);
            Assert.AreEqual(28981, line.Beats[1].TimestampStart);
            Assert.AreEqual(29797, line.Beats[1].TimestampEnd);
        }


        [TestMethod]
        public void TagIO_R_ID3v23_TXXX_MultipleValues()
        {
            // Source : ID3v2.3 with two fields using different ways of separating values :
            //   Composer : '/'
            //   Album Artist : `\0'
            String location = TestUtils.GetResourceLocationRoot() + "MP3/id3v2.3_multiple_values_null.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            // Check if field and value are read properly
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            string[] values = theFile.ID3v2.Composer.Split(ATL.Settings.InternalValueSeparator);
            Assert.AreEqual(2, values.Length);
            Assert.AreEqual("PDQ Bach", values[0]);
            Assert.AreEqual("Schickele, Peter", values[1]);

            values = theFile.ID3v2.AlbumArtist.Split(ATL.Settings.InternalValueSeparator);
            Assert.AreEqual(2, values.Length);
            Assert.AreEqual("PDQ Bach", values[0]);
            Assert.AreEqual("Schickele, Peter", values[1]);
        }

        [TestMethod]
        public void TagIO_R_ID3v24_TXXX_MultipleValues()
        {
            // Source : ID3v2.4 with TXXX MOOD field with multiple values
            String location = TestUtils.GetResourceLocationRoot() + "MP3/id3v2.4_TXXX_multipleValues.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            // Check if field and value are read properly
            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            string[] values = theFile.ID3v2.AdditionalFields["MOOD"].Split(ATL.Settings.InternalValueSeparator);
            Assert.AreEqual(3, values.Length);
            Assert.AreEqual("first", values[0]);
            Assert.AreEqual("second", values[1]);
            Assert.AreEqual("third", values[2]);
        }

        [TestMethod]
        public void TagIO_RW_ID3v24_SlashIsNotASeparator()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);

            // ID3v2.4 separates multiple values with '\0'; '/' is a regular character
            Track track = new Track(testFileLocation);
            track.Artist = "AC/DC";
            track.Composer = "Lennon/McCartney;George Martin";
            Assert.IsTrue(track.Save());

            // Save twice to make sure values stay the same
            for (int i = 0; i < 2; i++)
            {
                track = new Track(testFileLocation);
                Assert.AreEqual("ID3v2.4", track.MetadataFormats[0].Name);
                Assert.AreEqual("AC/DC", track.Artist);
                Assert.AreEqual("Lennon/McCartney;George Martin", track.Composer);
                Assert.IsTrue(track.Save());
            }

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_TXXX_MultipleValues()
        {
            // Source : ID3v2 with TXXX MOOD field with multiple values
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.4_TXXX_multipleValues.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // 2- Add and read
            TagData theTag = new TagData();
            theTag.AdditionalFields = new List<MetaFieldInfo>();
            MetaFieldInfo info = new MetaFieldInfo(MetaDataIOFactory.TagType.ID3V2, "MOOD", "a" + ATL.ReadWriteOptions.DefaultDisplayValueSeparator + "b" + ATL.ReadWriteOptions.DefaultDisplayValueSeparator + "c");
            theTag.AdditionalFields.Add(info);

            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, tagType, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            string[] values = theFile.ID3v2.AdditionalFields["MOOD"].Split(ATL.Settings.InternalValueSeparator);
            Assert.AreEqual(3, values.Length);
            Assert.AreEqual("a", values[0]);
            Assert.AreEqual("b", values[1]);
            Assert.AreEqual("c", values[2]);

            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_WXXX_UnicodeNoDesc()
        {
            // Source : ID3v2 with COM field with unicode encoding on the content description, without any content description
            String location = TestUtils.GetResourceLocationRoot() + "MP3/ID3v2.4-WXX-UnicodeMarkerWithoutDescription.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            // Check if the two fields are indeed accessible
            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual("http://remix.evillich.com", theFile.ID3v2.AdditionalFields["WXXX"].Split(ATL.Settings.InternalValueSeparator)[1]);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_WXXX_ManualUpdate()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.4_UTF8.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            TagData theTag = new TagData();
            theTag.AdditionalFields = new List<MetaFieldInfo>();
            MetaFieldInfo info = new MetaFieldInfo(MetaDataIOFactory.TagType.ID3V2, "WXXX", "http://justtheurl.com");
            theTag.AdditionalFields.Add(info);

            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, tagType, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.getMeta(tagType));
            IMetaDataIO meta = theFile.getMeta(tagType);
            Assert.IsTrue(meta.Exists);

            Assert.IsTrue(meta.AdditionalFields.ContainsKey("WXXX"));
            Assert.AreEqual("http://justtheurl.com", meta.AdditionalFields["WXXX"].Split(ATL.Settings.InternalValueSeparator)[1]);

            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v24_Extended()
        {
            ArrayLogger logger = new ArrayLogger();

            // Source : MP3 with extended tag properties (tag restrictions)
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.4_UTF8_extendedTag.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            try
            {
                testData.PublishingDate = DateTime.MinValue; // Don't wanna re-edit the test file manually to add this one; it has been tested elsewhere

                // Check that the presence of an extended tag does not disrupt field reading
                readExistingTagsOnFile(theFile);

                ReadWriteOptions parameters = new ReadWriteOptions()
                {
                    ID3v2_useExtendedHeaderRestrictions = true
                };

                // Insert a very long field while tag restrictions specify that string shouldn't be longer than 30 characters
                TagHolder theTag = new TagHolder();
                theTag.Conductor = "Veeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeery long field";

                // Insert a large picture while tag restrictions specify that pictures shouldn't be larger than 64x64pixels AND tag size shouldn't be larger than 4 KB
                var testPics = new List<PictureInfo>();
                PictureInfo picInfo = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic1.jpg"), PictureInfo.PIC_TYPE.Back);
                testPics.Add(picInfo);
                theTag.EmbeddedPictures = testPics;

                // Insert a gif picture while tag restrictions specify that pictures should be either jpeg or png
                picInfo = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic1.gif"), PictureInfo.PIC_TYPE.Back);
                testPics.Add(picInfo);
                theTag.EmbeddedPictures = testPics;

                // Insert 20 garbage fields to raise the number of field above maximum required fields (30)
                var testAddFields = new Dictionary<string, string>
                {
                    { "GA01", "aaa" },
                    { "GA02", "aaa" },
                    { "GA03", "aaa" },
                    { "GA04", "aaa" },
                    { "GA05", "aaa" },
                    { "GA06", "aaa" },
                    { "GA07", "aaa" },
                    { "GA08", "aaa" },
                    { "GA09", "aaa" },
                    { "GA10", "aaa" },
                    { "GA11", "aaa" },
                    { "GA12", "aaa" },
                    { "GA13", "aaa" },
                    { "GA14", "aaa" },
                    { "GA15", "aaa" },
                    { "GA16", "aaa" },
                    { "GA17", "aaa" },
                    { "GA18", "aaa" },
                    { "GA19", "aaa" },
                    { "GA20", "aaa" }
                };
                theTag.AdditionalFields = testAddFields;


                // Add the new tag and check that it has been indeed added with all the correct information
                Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());

                // Get rid of the working copy
                if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
            }
            finally
            {
                testData.PublishingDate = DateTime.Parse("1997-06-22T05:05:05");
            }

            bool isAlertFieldLength = false;
            bool isAlertTagSize = false;
            bool isAlertNbFrames = false;
            bool isAlertPicDimension = false;
            bool isAlertPicType = false;

            foreach (Logging.Log.LogItem logItem in logger.Items)
            {
                if (logItem.Message.Contains("is longer than authorized")) isAlertFieldLength = true;
                if (logItem.Message.StartsWith("Tag is too large")) isAlertTagSize = true;
                if (logItem.Message.StartsWith("Tag has too many frames")) isAlertNbFrames = true;
                if (logItem.Message.EndsWith("does not respect ID3v2 restrictions (exactly 64x64)")) isAlertPicDimension = true;
                if (logItem.Message.EndsWith("does not respect ID3v2 restrictions (jpeg or png required)")) isAlertPicType = true;
            }

            Assert.IsTrue(isAlertFieldLength);
            Assert.IsTrue(isAlertTagSize);
            Assert.IsTrue(isAlertNbFrames);
            Assert.IsTrue(isAlertPicDimension);
            Assert.IsTrue(isAlertPicType);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Empty()
        {
            test_RW_Empty(emptyFile, true, true, true, true);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Existing()
        {
            // Final size and hash checks NOT POSSIBLE YET mainly due to tag order and padding differences
            test_RW_Existing(notEmptyFile, 2, true, false, false);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Unsupported_Empty()
        {
            test_RW_Unsupported_Empty(emptyFile);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_NonStandardField()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/empty.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Add a field outside ID3v2 standards
            TagData theTag = new TagData();
            theTag.AdditionalFields = new List<MetaFieldInfo>();
            MetaFieldInfo info = new MetaFieldInfo(MetaDataIOFactory.TagType.ID3V2, "BLAHBLAH", "heyheyhey");
            theTag.AdditionalFields.Add(info);

            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, tagType, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.IsTrue(theFile.ID3v2.AdditionalFields.ContainsKey("BLAHBLAH"));
            Assert.AreEqual("heyheyhey", theFile.ID3v2.AdditionalFields["BLAHBLAH"]);

            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        private static void checkTrackDiscZeroes(FileStream fs)
        {
            fs.Seek(0, SeekOrigin.Begin);
            Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("TPOS")));
            fs.Seek(7, SeekOrigin.Current);
            string s = StreamUtils.ReadNullTerminatedString(fs, System.Text.Encoding.ASCII);
            Assert.AreEqual("03/04", s);

            fs.Seek(0, SeekOrigin.Begin);
            Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("TRCK")));
            fs.Seek(7, SeekOrigin.Current);
            s = StreamUtils.ReadNullTerminatedString(fs, System.Text.Encoding.ASCII);
            Assert.AreEqual("06/06", s);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_UpdateKeepTrackDiscZeroes()
        {
            StreamDelegate dlg = checkTrackDiscZeroes;
            test_RW_UpdateTrackDiscZeroes("MP3/id3v2.4_UTF8.mp3", dlg, new ReadWriteOptions()
            {
                UseLeadingZeroes = false,
                OverrideExistingLeadingZeroesFormat = false
            });
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_UpdateFormatTrackDiscZeroes()
        {
            StreamDelegate dlg = checkTrackDiscZeroes;
            test_RW_UpdateTrackDiscZeroes("MP3/id3v2.4_UTF8_singleDigitTrackTags.mp3", dlg, new ReadWriteOptions()
            {
                UseLeadingZeroes = true,
                OverrideExistingLeadingZeroesFormat = true
            });
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_iTunCommentFields()
        {
            new ConsoleLogger();

            // Source : MP3 with existing tag incl. comment fields (iTunNORM, iTunPGAP)
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.2_iTunNORM-iTunPGAP.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Check if the two fields are indeed accessible
            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual(3, theFile.ID3v2.AdditionalFields.Count);

            int found = 0;
            foreach (KeyValuePair<string, string> field in theFile.ID3v2.AdditionalFields)
            {
                if (field.Key.Equals("iTunNORM"))
                {
                    Assert.AreEqual(" 00000099 000000A2 000002F0 000002F4 0000002E 0000002E 00002E6E 00002C5C 00000017 00000017", field.Value); // Why an empty space at the beginning ?!
                    found++;
                }
                else if (field.Key.Equals("iTunPGAP"))
                {
                    Assert.AreEqual("1", field.Value);
                    found++;
                }
            }
            Assert.AreEqual(2, found);


            // Check if they are persisted as comment fields when editing the tag
            TagData theTag = new TagData();
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());

            // For this we need to open the file in binary mode and check that the two fields belong to a comment field
            byte[] readBytes = new byte[4];
            byte[] expected = Utils.Latin1Encoding.GetBytes("COMM");

            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open, FileAccess.Read))
            {
                Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("iTunNORM")));
                fs.Seek(-22, SeekOrigin.Current);
                Assert.AreEqual(4, fs.Read(readBytes, 0, 4));
                Assert.IsTrue(expected.SequenceEqual(readBytes));

                fs.Seek(0, SeekOrigin.Begin);
                Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("iTunPGAP")));
                fs.Seek(-22, SeekOrigin.Current);
                Assert.AreEqual(4, fs.Read(readBytes, 0, 4));
                Assert.IsTrue(expected.SequenceEqual(readBytes));
            }

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_FieldCodev22Tov24()
        {
            new ConsoleLogger();

            // Source : MP3 with existing unsupported fields : RVA & TBP
            String testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.2_iTunNORM-iTunPGAP.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Check if the two fields are indeed accessible
            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual(1997, theFile.ID3v2.Date.Year);

            int found = 0;
            string rvaValue = "";
            foreach (KeyValuePair<string, string> field in theFile.ID3v2.AdditionalFields)
            {
                if (field.Key.Equals("RVA"))
                {
                    rvaValue = field.Value;
                    found++;
                }
            }
            Assert.AreEqual(1, found);

            // Check if they are persisted with proper ID3v2.4 field codes when editing the tag
            TagData theTag = new TagData();
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            // 1/ Check if values are the same
            found = 0;
            foreach (KeyValuePair<string, string> field in theFile.ID3v2.AdditionalFields)
            {
                if (field.Key.Equals("RVA2"))
                {
                    Assert.AreEqual(rvaValue, field.Value);
                    found++;
                }
            }
            Assert.AreEqual(1, found);

            Assert.AreEqual(1997, theFile.ID3v2.Date.Year);


            // 2/ Check if they are indeed persisted as "classic" ID3v2 fields, and not as sub-codes inside a TXXX field
            byte[] readBytes = new byte[4];
            byte[] expected = Utils.Latin1Encoding.GetBytes("TXXX");

            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open, FileAccess.Read))
            {
                Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("RVA2")));
                fs.Seek(-15, SeekOrigin.Current);
                Assert.AreEqual(4, fs.Read(readBytes, 0, 4));
                Assert.IsFalse(expected.SequenceEqual(readBytes));

                fs.Seek(0, SeekOrigin.Begin);


                expected = Utils.Latin1Encoding.GetBytes("TDRC");

                Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("1997")));
                fs.Seek(-15, SeekOrigin.Current);
                Assert.AreEqual(4, fs.Read(readBytes, 0, 4));
                Assert.IsTrue(expected.SequenceEqual(readBytes));
            }

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Chapters_v3()
        {
            TagIO_RW_ID3v2_Chapters(3);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Chapters_v4()
        {
            TagIO_RW_ID3v2_Chapters(4);
        }

        private void TagIO_RW_ID3v2_Chapters(byte tagSubVersion)
        {
            new ConsoleLogger();

            // Source : empty MP3
            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true, ID3v2_tagSubVersion = tagSubVersion };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsFalse(theFile.ID3v2.Exists);

            Dictionary<uint, ChapterInfo> expectedChaps = new Dictionary<uint, ChapterInfo>();

            TagHolder theTag = new TagHolder();
            theTag.ChaptersTableDescription = "Content֍";
            IList<ChapterInfo> testChapters = new List<ChapterInfo>();
            ChapterInfo ch = new ChapterInfo();
            ch.StartTime = 123;
            ch.StartOffset = 456;
            ch.EndTime = 789;
            ch.EndOffset = 101112;
            ch.UniqueID = "";
            ch.Title = "aaa";
            ch.Subtitle = "bbb";
            ch.Url = new ChapterInfo.UrlInfo("ccc", "ddd");
            ch.Picture = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic1.jpeg"));

            testChapters.Add(ch);
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 1230;
            ch.StartOffset = 4560;
            ch.EndTime = 7890;
            ch.EndOffset = 1011120;
            ch.UniqueID = "002";
            ch.Title = "aaa0";
            ch.Subtitle = "bbb0";
            ch.Url = new ChapterInfo.UrlInfo("ccc", "ddd0");

            testChapters.Add(ch);
            expectedChaps.Add(ch.StartTime, ch);

            theTag.Chapters = testChapters;

            // Check if they are persisted properly
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual("Content֍", theFile.ID3v2.ChaptersTableDescription);
            Assert.AreEqual(2, theFile.ID3v2.Chapters.Count);

            // Check if values are the same
            int found = 0;
            foreach (ChapterInfo chap in theFile.ID3v2.Chapters)
            {
                if (expectedChaps.ContainsKey(chap.StartTime))
                {
                    found++;
                    if (1 == found) Assert.AreNotEqual(chap.UniqueID, expectedChaps[chap.StartTime].UniqueID); // ID of first chapter was empty; ATL has generated a random ID for it
                    else Assert.AreEqual(chap.UniqueID, expectedChaps[chap.StartTime].UniqueID);
                    Assert.AreEqual(chap.StartTime, expectedChaps[chap.StartTime].StartTime);
                    Assert.AreEqual(chap.StartOffset, expectedChaps[chap.StartTime].StartOffset);
                    Assert.AreEqual(chap.EndOffset, expectedChaps[chap.StartTime].EndOffset);
                    Assert.AreEqual(chap.Title, expectedChaps[chap.StartTime].Title);
                    Assert.AreEqual(chap.Subtitle, expectedChaps[chap.StartTime].Subtitle);
                    if (expectedChaps[chap.StartTime].Url != null)
                    {
                        Assert.AreEqual(chap.Url.Url, expectedChaps[chap.StartTime].Url.Url);
                        Assert.AreEqual(chap.Url.Description, expectedChaps[chap.StartTime].Url.Description);
                    }
                    if (expectedChaps[chap.StartTime].Picture != null)
                    {
                        Assert.IsNotNull(chap.Picture);
                        Assert.AreEqual(expectedChaps[chap.StartTime].Picture.PictureHash, chap.Picture.PictureHash);
                    }
                }
                else
                {
                    System.Console.WriteLine(chap.StartTime);
                }
            }
            Assert.AreEqual(2, found);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Chapters_CTOCEdgeCases()
        {
            new ConsoleLogger();

            // Source : empty MP3
            String testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Case 1. Setting Track.ChaptersTableDescription alone without setting any chapter shouldn't write any CTOC frame
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsFalse(theFile.ID3v2.Exists);

            TagHolder theTag = new TagHolder();
            theTag.ChaptersTableDescription = "aaa";

            // Check if they are persisted properly
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsFalse(theFile.ID3v2.Exists);

            // Read the file itself and check that no CTOC frame has been written
            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open))
            {
                Assert.IsFalse(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("CTOC")));
            }


            //Case 2. If Settings.ID3v2_alwaysWriteCTOCFrame to true and at least 1 chapter without setting Track.ChaptersTableDescription shouldn't write any TIT2 subframe

            // Set a chapter but no description
            ChapterInfo ch = new ChapterInfo();
            ch.StartTime = 123;
            ch.StartOffset = 456;
            ch.EndTime = 789;
            ch.EndOffset = 101112;
            ch.UniqueID = "";
            ch.Subtitle = "bbb";
            theTag.ChaptersTableDescription = "";
            theTag.Chapters = new List<ChapterInfo> { ch };

            // Check if they are persisted properly
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            // Read the file itself
            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open))
            {
                Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("CTOC")));
                Assert.IsFalse(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("TIT2")));
            }

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Chapters_Existing()
        {
            new ConsoleLogger();

            // Source : MP3 with existing tag incl. chapters
            String testFileLocation = TestUtils.CopyAsTempTestFile("MP3/chapters.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Check if the two fields are indeed accessible
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual("toplevel toc", theFile.ID3v2.ChaptersTableDescription);
            Assert.AreEqual(9, theFile.ID3v2.Chapters.Count);

            Dictionary<uint, ChapterInfo> expectedChaps = new Dictionary<uint, ChapterInfo>();

            ChapterInfo ch = new ChapterInfo();
            ch.StartTime = 0;
            ch.Title = "Intro";
            ch.Url = new ChapterInfo.UrlInfo("chapter url", "https://auphonic.com/");
            ch.Picture = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "MP3/chapterImage1.jpg"));
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 15000;
            ch.Title = "Creating a new production";
            ch.Url = new ChapterInfo.UrlInfo("chapter url", "https://auphonic.com/engine/upload/");
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 22000;
            ch.Title = "Sound analysis";
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 34000;
            ch.Title = "Adaptive leveler";
            ch.Url = new ChapterInfo.UrlInfo("chapter url", "https://auphonic.com/audio_examples%23leveler");
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 45000;
            ch.Title = "Global loudness normalization";
            ch.Url = new ChapterInfo.UrlInfo("chapter url", "https://auphonic.com/audio_examples%23loudnorm");
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 60000;
            ch.Title = "Audio restoration algorithms";
            ch.Url = new ChapterInfo.UrlInfo("chapter url", "https://auphonic.com/audio_examples%23denoise");
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 76000;
            ch.Title = "Output file formats";
            ch.Url = new ChapterInfo.UrlInfo("chapter url", "http://auphonic.com/blog/5/");
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 94000;
            ch.Title = "External services";
            ch.Url = new ChapterInfo.UrlInfo("chapter url", "http://auphonic.com/blog/16/");
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 111500;
            ch.Title = "Get a free account!";
            ch.Url = new ChapterInfo.UrlInfo("chapter url", "https://auphonic.com/accounts/register");
            expectedChaps.Add(ch.StartTime, ch);

            int found = 0;
            foreach (ChapterInfo chap in theFile.ID3v2.Chapters)
            {
                if (expectedChaps.ContainsKey(chap.StartTime))
                {
                    found++;
                    Assert.AreEqual(chap.StartTime, expectedChaps[chap.StartTime].StartTime);
                    Assert.AreEqual(chap.Title, expectedChaps[chap.StartTime].Title);
                    if (expectedChaps[chap.StartTime].Url != null)
                    {
                        Assert.AreEqual(chap.Url.Url, expectedChaps[chap.StartTime].Url.Url);
                        Assert.AreEqual(chap.Url.Description, expectedChaps[chap.StartTime].Url.Description);
                    }
                    if (expectedChaps[chap.StartTime].Picture != null)
                    {
                        Assert.IsNotNull(chap.Picture);
                        Assert.AreEqual(expectedChaps[chap.StartTime].Picture.PictureHash, chap.Picture.PictureHash);
                    }
                }
                else
                {
                    System.Console.WriteLine(chap.StartTime);
                }
            }
            Assert.AreEqual(9, found);


            // Modify elements
            TagHolder theTag = new TagHolder();
            theTag.ChaptersTableDescription = "Content֍";
            expectedChaps.Clear();

            IList<ChapterInfo> testChapters = new List<ChapterInfo>();
            ch = new ChapterInfo();
            ch.StartTime = 123;
            ch.StartOffset = 456;
            ch.EndOffset = 101112;
            ch.UniqueID = "";
            ch.Title = "aaa";
            ch.Subtitle = "bbb";
            ch.Url = new ChapterInfo.UrlInfo("ccc", "ddd");
            ch.Picture = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic1.jpeg"));

            testChapters.Add(ch);
            expectedChaps.Add(ch.StartTime, ch);

            ch = new ChapterInfo();
            ch.StartTime = 1230;
            ch.StartOffset = 4560;
            ch.EndOffset = 1011120;
            ch.UniqueID = "002";
            ch.Title = "aaa0";
            ch.Subtitle = "bbb0";
            ch.Url = new ChapterInfo.UrlInfo("ccc", "ddd0");

            testChapters.Add(ch);
            expectedChaps.Add(ch.StartTime, ch);

            theTag.Chapters = testChapters;

            // Check if they are persisted properly
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual("Content֍", theFile.ID3v2.ChaptersTableDescription);
            Assert.AreEqual(2, theFile.ID3v2.Chapters.Count);

            // Check if values are the same
            found = 0;
            foreach (ChapterInfo chap in theFile.ID3v2.Chapters)
            {
                if (expectedChaps.ContainsKey(chap.StartTime))
                {
                    found++;
                    if (1 == found) Assert.AreNotEqual(chap.UniqueID, expectedChaps[chap.StartTime].UniqueID); // ID of first chapter was empty; ATL has generated a random ID for it
                    else Assert.AreEqual(chap.UniqueID, expectedChaps[chap.StartTime].UniqueID);
                    Assert.AreEqual(chap.StartTime, expectedChaps[chap.StartTime].StartTime);
                    Assert.AreEqual(chap.StartOffset, expectedChaps[chap.StartTime].StartOffset);
                    Assert.AreEqual(chap.EndOffset, expectedChaps[chap.StartTime].EndOffset);
                    Assert.AreEqual(chap.Title, expectedChaps[chap.StartTime].Title);
                    Assert.AreEqual(chap.Subtitle, expectedChaps[chap.StartTime].Subtitle);
                    if (expectedChaps[chap.StartTime].Url != null)
                    {
                        Assert.AreEqual(expectedChaps[chap.StartTime].Url.Url, chap.Url.Url);
                        Assert.AreEqual(expectedChaps[chap.StartTime].Url.Description, chap.Url.Description);
                    }
                    if (expectedChaps[chap.StartTime].Picture != null)
                    {
                        Assert.IsNotNull(chap.Picture);
                        Assert.AreEqual(expectedChaps[chap.StartTime].Picture.PictureHash, chap.Picture.PictureHash);
                    }
                }
                else
                {
                    System.Console.WriteLine(chap.StartTime);
                }
            }
            Assert.AreEqual(2, found);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_UrlFrames()
        {
            new ConsoleLogger();

            // Source : MP3 with existing tag incl. chapters
            String testFileLocation = TestUtils.CopyAsTempTestFile("MP3/chapters.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Check if the two fields are indeed accessible
            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.IsTrue(theFile.ID3v2.AdditionalFields.ContainsKey("WPUB"));
            Assert.AreEqual("http://auphonic.com/", theFile.ID3v2.AdditionalFields["WPUB"]);

            // Check if URLs are persisted properly, i.e. without encoding byte
            TagData theTag = new TagData();
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            // 1/ Check value through ATL
            Assert.IsTrue(theFile.ID3v2.AdditionalFields.ContainsKey("WPUB"));
            Assert.AreEqual("http://auphonic.com/", theFile.ID3v2.AdditionalFields["WPUB"]);

            // 2/ Check absence of encoding field in the file itself
            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open, FileAccess.Read))
            {
                Assert.IsTrue(StreamUtils.FindSequence(fs, Utils.Latin1Encoding.GetBytes("WPUB")));
                fs.Seek(6, SeekOrigin.Current);
                Assert.IsTrue(fs.ReadByte() > 10); // i.e. byte is not a 'text encoding descriptor'
            }

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_Rating()
        {
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/0.mp3", 0, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/0.5.mp3", 0.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/1.mp3", 1.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/1.5.mp3", 1.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/2.mp3", 2.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/2.5.mp3", 2.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/3.mp3", 3.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/3.5.mp3", 3.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/4.mp3", 4.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/4.5.mp3", 4.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/mediaMonkey_4.1.19.1859/5.mp3", 1, MetaDataIOFactory.TagType.ID3V2);

            assumeRatingInFile("_Ratings/musicBee_3.1.6512/0.mp3", 0, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/0.5.mp3", 0.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/1.mp3", 1.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/1.5.mp3", 1.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/2.mp3", 2.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/2.5.mp3", 2.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/3.mp3", 3.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/3.5.mp3", 3.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/4.mp3", 4.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/4.5.mp3", 4.5 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/musicBee_3.1.6512/5.mp3", 1, MetaDataIOFactory.TagType.ID3V2);

            assumeRatingInFile("_Ratings/windows7/0.mp3", 0, MetaDataIOFactory.TagType.ID3V2, true);
            assumeRatingInFile("_Ratings/windows7/1.mp3", 1.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/windows7/2.mp3", 2.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/windows7/3.mp3", 3.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/windows7/4.mp3", 4.0 / 5, MetaDataIOFactory.TagType.ID3V2);
            assumeRatingInFile("_Ratings/windows7/5.mp3", 1, MetaDataIOFactory.TagType.ID3V2);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_HugeTrackAlbumNum()
        {
            string location = TestUtils.GetResourceLocationRoot() + "MP3/hugeAlbumTrackNumber.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            Assert.IsTrue(theFile.ReadFromFile(new ReadWriteOptions()));

            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual(0, theFile.ID3v2.DiscNumber); // Out of bounds
            Assert.AreEqual("90000A", theFile.ID3v2.TrackNumber);

            location = TestUtils.GetResourceLocationRoot() + "MP3/hugeAlbumTrackNumber2.mp3";
            Track t = new Track(location);

            Assert.AreEqual(0, t.DiscNumber); // Out of bounds
            Assert.AreEqual(0, t.TrackNumber); // Out of bounds
            Assert.AreEqual("0912458947909354089479", t.TrackNumberStr);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Lyrics_Unsynched()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/ID3v2.4-USLT_JP_eng.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Read
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.IsTrue(theFile.ID3v2.Lyrics[0].UnsynchronizedLyrics.StartsWith("JAPANESE:\r\n\r\n煙と雲\r\n\r\n世の中を"));

            // Write unsynched lyrics
            TagData theTag = new TagData();
            theTag.Lyrics = new List<LyricsInfo>() { new LyricsInfo() };
            theTag.Lyrics[0].LanguageCode = "rus";
            theTag.Lyrics[0].Description = "anthem";
            theTag.Lyrics[0].UnsynchronizedLyrics = "Государственный гимн\r\nРоссийской Федерации";


            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.AreEqual(theTag.Lyrics[0].LanguageCode, theFile.ID3v2.Lyrics[0].LanguageCode);
            Assert.AreEqual(theTag.Lyrics[0].Description, theFile.ID3v2.Lyrics[0].Description);
            Assert.AreEqual(theTag.Lyrics[0].UnsynchronizedLyrics, theFile.ID3v2.Lyrics[0].UnsynchronizedLyrics);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Lyrics_Synched_From_Code()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/ID3v2.4-SYLT_cn.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Read
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual("eng", theFile.ID3v2.Lyrics[0].LanguageCode);
            Assert.AreEqual("CompuPhase SYLT Editor", theFile.ID3v2.Lyrics[0].Description);
            Assert.AreEqual(LyricsInfo.LyricsType.LYRICS, theFile.ID3v2.Lyrics[0].ContentType);
            Assert.AreEqual(58, theFile.ID3v2.Lyrics[0].SynchronizedLyrics.Count);

            Assert.AreEqual("成都", theFile.ID3v2.Lyrics[0].SynchronizedLyrics[0].Text);
            Assert.AreEqual(1340, theFile.ID3v2.Lyrics[0].SynchronizedLyrics[0].TimestampStart);


            // Write
            TagData theTag = new TagData
            {
                Lyrics = new List<LyricsInfo> { new() }
            };
            theTag.Lyrics[0].ContentType = LyricsInfo.LyricsType.LYRICS;
            theTag.Lyrics[0].LanguageCode = "jap";
            theTag.Lyrics[0].Description = "song";
            theTag.Lyrics[0].SynchronizedLyrics.Add(new LyricsInfo.LyricsPhrase(12000, "世の"));
            theTag.Lyrics[0].SynchronizedLyrics.Add(new LyricsInfo.LyricsPhrase(18000, "中を"));

            parameters.ReadAllMetaFrames = false;
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.AreEqual(theTag.Lyrics[0].ContentType, theFile.ID3v2.Lyrics[0].ContentType);
            Assert.AreEqual(theTag.Lyrics[0].LanguageCode, theFile.ID3v2.Lyrics[0].LanguageCode);
            Assert.AreEqual(theTag.Lyrics[0].Description, theFile.ID3v2.Lyrics[0].Description);
            Assert.AreEqual(theTag.Lyrics[0].SynchronizedLyrics.Count, theFile.ID3v2.Lyrics[0].SynchronizedLyrics.Count);
            for (int i = 0; i < theTag.Lyrics[0].SynchronizedLyrics.Count; i++)
            {
                Assert.AreEqual(theTag.Lyrics[0].SynchronizedLyrics[i].TimestampStart, theFile.ID3v2.Lyrics[0].SynchronizedLyrics[i].TimestampStart);
                Assert.AreEqual(theTag.Lyrics[0].SynchronizedLyrics[i].Text, theFile.ID3v2.Lyrics[0].SynchronizedLyrics[i].Text);
            }

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Lyrics_Synched_From_LRC_A2()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/empty.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            TagData theTag = new TagData();
            theTag.Lyrics = new List<LyricsInfo> { new() };
            theTag.Lyrics[0].UnsynchronizedLyrics = "[00:28.581]<00:28.581>I'm <00:28.981>wishing <00:29.797>on <00:30.190>a <00:30.629>star<00:31.575>\r\n[00:31.877]<00:31.877>And <00:32.245>trying <00:33.109>to <00:33.525>believe<00:34.845>\r\n";

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            var lyrics = theFile.ID3v2.Lyrics[0];
            Assert.AreEqual(LyricsInfo.LyricsFormat.LRC_A2, lyrics.Format);
            Assert.AreEqual(2, lyrics.SynchronizedLyrics.Count);
            Assert.AreEqual(28581, lyrics.SynchronizedLyrics[0].TimestampStart);
            Assert.AreEqual("I'm wishing on a star", lyrics.SynchronizedLyrics[0].Text);
            Assert.AreEqual(5, lyrics.SynchronizedLyrics[0].Beats.Count);
            Assert.AreEqual("I'm", lyrics.SynchronizedLyrics[0].Beats[0].Text);
            Assert.AreEqual(28581, lyrics.SynchronizedLyrics[0].Beats[0].TimestampStart);
            Assert.AreEqual(28981, lyrics.SynchronizedLyrics[0].Beats[0].TimestampEnd);
            Assert.AreEqual("wishing", lyrics.SynchronizedLyrics[0].Beats[1].Text);
            Assert.AreEqual(28981, lyrics.SynchronizedLyrics[0].Beats[1].TimestampStart);
            Assert.AreEqual(29797, lyrics.SynchronizedLyrics[0].Beats[1].TimestampEnd);

            // Save again using the lyrics that have been read (timestamps are rounded to centiseconds)
            theTag.Lyrics = theFile.ID3v2.Lyrics;
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            lyrics = theFile.ID3v2.Lyrics[0];
            Assert.AreEqual("star", lyrics.SynchronizedLyrics[0].Beats[4].Text);
            Assert.AreEqual(30630, lyrics.SynchronizedLyrics[0].Beats[4].TimestampStart);
            Assert.AreEqual(31580, lyrics.SynchronizedLyrics[0].Beats[4].TimestampEnd);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        [DataRow("<01:05.00>word<01:06.00>", 65000, 66000)]
        [DataRow("<1:05.00>word<1:06.00>", 65000, 66000)]
        [DataRow("<09:59.50>word<10:00.50>", 599500, 600500)]
        [DataRow("<10:05.00>word<10:06.00>", 605000, 606000)]
        [DataRow("<59:59.99>word<60:00.00>", 3599990, 3600000)]
        [DataRow("<60:00.00>word<60:01.00>", 3600000, 3601000)]
        public void Lyrics_LRC_A2_BeatMinutes(string line, int expectedStart, int expectedEnd)
        {
            LyricsInfo lyrics = new LyricsInfo();
            lyrics.Parse("[00:01.00]first line\n[01:00.00]" + line);

            // As read, then as read again after formatting
            for (int i = 0; i < 2; i++)
            {
                Assert.AreEqual(LyricsInfo.LyricsFormat.LRC_A2, lyrics.Format);
                Assert.AreEqual(1, lyrics.SynchronizedLyrics[1].Beats.Count);
                Assert.AreEqual(expectedStart, lyrics.SynchronizedLyrics[1].Beats[0].TimestampStart);
                Assert.AreEqual(expectedEnd, lyrics.SynchronizedLyrics[1].Beats[0].TimestampEnd);
                lyrics.Parse(lyrics.FormatSynch());
            }
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Lyrics_Synched_From_SRT()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/empty.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            TagData theTag = new TagData();
            theTag.Lyrics = new List<LyricsInfo>() { new LyricsInfo() };
            theTag.Lyrics[0].UnsynchronizedLyrics = "1\r\n00:00:16,612 --> 00:00:19,376\r\nSenator, we're making\r\nour final approach into Coruscant.\r\n\r\n2\r\n00:00:19,482 --> 00:00:21,609\r\nVery good, Lieutenant.\r\n";

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            checkSRT(theFile.ID3v2);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Lyrics_SRT()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.3_USLT_srt.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            checkSRT(theFile.ID3v2);

            // Blind update
            Assert.IsTrue(theFile.UpdateTagInFileAsync(new TagData(), MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            // Check if subtitle data is still intact ater update
            checkSRT(theFile.ID3v2);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        private static void checkSRT(IMetaData meta)
        {
            Assert.AreEqual(1, meta.Lyrics.Count);
            var lyrics = meta.Lyrics[0];
            Assert.AreEqual(LyricsInfo.LyricsFormat.SRT, lyrics.Format);
            Assert.AreEqual(2, lyrics.SynchronizedLyrics.Count);
            Assert.AreEqual(16612, lyrics.SynchronizedLyrics[0].TimestampStart);
            Assert.AreEqual(19376, lyrics.SynchronizedLyrics[0].TimestampEnd);
            Assert.AreEqual("Senator, we're making\nour final approach into Coruscant.", lyrics.SynchronizedLyrics[0].Text);
            Assert.AreEqual(19482, lyrics.SynchronizedLyrics[1].TimestampStart);
            Assert.AreEqual(21609, lyrics.SynchronizedLyrics[1].TimestampEnd);
            Assert.AreEqual("Very good, Lieutenant.", lyrics.SynchronizedLyrics[1].Text);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Lyrics_Multiple()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.3_3lyrics_LRC_A2.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Blind update
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.UpdateTagInFileAsync(new TagData(), MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            // Check if subtitle data is still intact ater update
            checkLyricsMultiple(theFile.ID3v2);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Invalidv4SizeDesc()
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.4_CTOC_invalidSizeDesc.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // Read
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = false };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual(61, theFile.ID3v2.Chapters.Count);
            Assert.AreEqual("Chapter 61", theFile.ID3v2.Chapters[60].Title);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_WriteID3v2_3()
        {
            try
            {
                string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.4_UTF8.mp3");
                AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

                // Check if the two fields are indeed accessible
                ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true, ID3v2_tagSubVersion = 3 };
                Assert.IsTrue(theFile.ReadFromFile(parameters, true));
                Assert.IsNotNull(theFile.ID3v2);
                Assert.IsTrue(theFile.ID3v2.Exists);

                readExistingTagsOnFile(theFile);

                // Check if they are persisted with proper ID3v2.3 field codes when editing the tag
                MetaFieldInfo urlLinkMeta = new MetaFieldInfo(MetaDataIOFactory.TagType.ID3V2, "WOAR", "http://moar.minera.ls");
                KeyValuePair<string, string> urlLinkAdd = new KeyValuePair<string, string>("WOAR", "http://moar.minera.ls");
                TagData theTag = new TagData();
                theTag.AdditionalFields.Add(urlLinkMeta);
                Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());

                Assert.IsTrue(theFile.ReadFromFile(parameters, true));

                testData.Date = DateTime.Parse("1997-06-20T04:04:00"); // No seconds in ID3v2.3
                testData.PublishingDate = DateTime.MinValue; // No publising date in ID3v2.3
                testData.OriginalReleaseDate = new DateTime(2003, 01, 01); // Only year in ID3v2.3
                testData.AdditionalFields.Add(urlLinkAdd);
                readExistingTagsOnFile(theFile);

                // Get rid of the working copy
                if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
            }
            finally
            {
                testData.Date = DateTime.Parse("1997-06-20T04:04:04");
                testData.PublishingDate = DateTime.Parse("1997-06-22T05:05:05");
                testData.OriginalReleaseDate = new DateTime(2003, 03, 23);
            }
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Multiple_Genres()
        {
            string writtenGenre = "Rock" + ATL.ReadWriteOptions.DefaultDisplayValueSeparator + "Pop" + ATL.ReadWriteOptions.DefaultDisplayValueSeparator + "Country";
            string expectedGenre = writtenGenre.Replace(ATL.ReadWriteOptions.DefaultDisplayValueSeparator, ATL.Settings.InternalValueSeparator);

            new ConsoleLogger();

            // Source : empty MP3
            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsFalse(theFile.ID3v2.Exists);

            TagHolder newTag = new TagHolder();
            newTag.Genre = writtenGenre;

            theFile.UpdateTagInFileAsync(newTag.tagData, tagType, parameters).GetAwaiter().GetResult();

            parameters.ReadAllMetaFrames = false;
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.getMeta(tagType));
            IMetaDataIO meta = theFile.getMeta(tagType);
            Assert.IsTrue(meta.Exists);

            Assert.AreEqual(expectedGenre, meta.Genre);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v24_Multiple_Values()
        {
            string writtenValues = "AA" + ATL.ReadWriteOptions.DefaultDisplayValueSeparator + "BB" + ATL.ReadWriteOptions.DefaultDisplayValueSeparator + "CC";
            string expectedValues = writtenValues.Replace(ATL.ReadWriteOptions.DefaultDisplayValueSeparator, ATL.Settings.InternalValueSeparator);

            new ConsoleLogger();

            // Source : empty MP3
            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            testMultipleValues(theFile, writtenValues, expectedValues, 4);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v23_Multiple_Values()
        {
            string writtenValues = "AA" + ATL.ReadWriteOptions.DefaultDisplayValueSeparator + "BB" + ATL.ReadWriteOptions.DefaultDisplayValueSeparator + "CC";
            string expectedValues = writtenValues.Replace(ATL.ReadWriteOptions.DefaultDisplayValueSeparator, ATL.Settings.InternalValueSeparator);

            new ConsoleLogger();

            // Source : empty MP3
            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            testMultipleValues(theFile, writtenValues, expectedValues, 3);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        private void testMultipleValues(AudioDataManager theFile, string writtenValues, string expectedValues, byte tagSubVersion)
        {
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true, ID3v2_tagSubVersion = tagSubVersion };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));
            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsFalse(theFile.ID3v2.Exists);

            TagHolder newTag = new TagHolder();
            newTag.Composer = writtenValues;

            theFile.UpdateTagInFileAsync(newTag.tagData, tagType, parameters).GetAwaiter().GetResult();

            parameters.ReadAllMetaFrames = false;
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.getMeta(tagType));
            IMetaDataIO meta = theFile.getMeta(tagType);
            Assert.IsTrue(meta.Exists);

            Assert.AreEqual(expectedValues, meta.Composer);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_Picture_Description()
        {
            string picDescription = "now that's a nice pic!";
            new ConsoleLogger();

            // Source : empty MP3
            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            // 1- Save new
            TagData theTag = new TagData();
            theTag.Pictures = new List<PictureInfo>();
            // 0x03 : front cover according to ID3v2 conventions
            PictureInfo pic = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic1.jpeg"), PIC_TYPE.Unsupported, tagType, 0x03);
            pic.Description = picDescription;
            theTag.Pictures.Add(pic);

            ReadWriteOptions parameters = new ReadWriteOptions();
            theFile.UpdateTagInFileAsync(theTag, tagType, parameters).GetAwaiter().GetResult();

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.getMeta(tagType));
            IMetaDataIO meta = theFile.getMeta(tagType);
            Assert.IsTrue(meta.Exists);

            Assert.AreEqual(1, meta.EmbeddedPictures.Count);
            pic = meta.EmbeddedPictures[0];
            Assert.AreEqual(picDescription, pic.Description);


            // 2- Update
            theTag.Pictures[0].Description = picDescription + "!!";
            theFile.UpdateTagInFileAsync(theTag, tagType, parameters).GetAwaiter().GetResult();

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.getMeta(tagType));
            meta = theFile.getMeta(tagType);
            Assert.IsTrue(meta.Exists);

            Assert.AreEqual(1, meta.EmbeddedPictures.Count);
            pic = meta.EmbeddedPictures[0];
            Assert.AreEqual(picDescription + "!!", pic.Description);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_AdditionalDateField()
        {
            DateTime now = DateTime.Now;
            new ConsoleLogger();

            // Source : empty MP3
            string testFileLocation = TestUtils.CopyAsTempTestFile(emptyFile);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            TagHolder theTag = new TagHolder();
            theTag.AdditionalFields = new Dictionary<string, string>
            {
                { "TEST", MetaDataHolder.DATETIME_PREFIX + now.ToFileTime() }
            };
            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            theFile.UpdateTagInFileAsync(theTag.tagData, tagType, parameters).GetAwaiter().GetResult();

            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.getMeta(tagType));
            IMetaDataIO meta = theFile.getMeta(tagType);
            Assert.IsTrue(meta.Exists);

            Assert.AreEqual(1, meta.AdditionalFields.Count);
            Assert.IsTrue(meta.AdditionalFields.ContainsKey("TEST"));
            Assert.AreEqual(TrackUtils.FormatISOTimestamp(now), meta.AdditionalFields["TEST"]);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_PRIV_Existing()
        {
            new ConsoleLogger();

            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.4_PRIV_multipleValues.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            AudioDataManager theFile2 = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));
            TagHolder theTag = new TagHolder();
            theTag.Comment = "something";
            Assert.IsTrue(theFile2.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile2.ReadFromFile(parameters, true));

            Assert.AreEqual(theFile.ID3v2.AdditionalFields.Count, theFile2.ID3v2.AdditionalFields.Count);
            foreach (var v in theFile.ID3v2.AdditionalFields)
            {
                Assert.IsTrue(theFile2.ID3v2.AdditionalFields.ContainsKey(v.Key));
                Assert.AreEqual(theFile2.ID3v2.AdditionalFields[v.Key], v.Value);
            }

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_GEOB_mime_fileName()
        {
            new ConsoleLogger();

            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/GEOB_mime_fileName.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            AudioDataManager theFile2 = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));
            TagHolder theTag = new TagHolder();
            theTag.Title = "edited";
            Assert.IsTrue(theFile2.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile2.ReadFromFile(parameters, true));

            byte[] buffer = new byte[16];
            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                fs.Seek(62, SeekOrigin.Begin);
                Assert.AreEqual(16, fs.Read(buffer, 0, 16));
                Assert.AreEqual("application/c2pa", Utils.Latin1Encoding.GetString(buffer));
                fs.Seek(1, SeekOrigin.Current);
                Assert.AreEqual(4, fs.Read(buffer, 0, 4));
                Assert.AreEqual("c2pa", Utils.Latin1Encoding.GetString(buffer, 0, 4));
            }

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_COM_language()
        {
            new ConsoleLogger();

            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/comm_eng.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            AudioDataManager theFile2 = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));
            TagHolder theTag = new TagHolder();
            theTag.Title = "ATL 393 repro";
            Assert.IsTrue(theFile2.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile2.ReadFromFile(parameters, true));

            byte[] buffer = new byte[3];
            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                fs.Seek(46, SeekOrigin.Begin);
                Assert.AreEqual(buffer.Length, fs.Read(buffer));
                Assert.AreEqual("eng", Utils.Latin1Encoding.GetString(buffer));
            }

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_Year_Arabic()
        {
            new ConsoleLogger();

            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/id3v2.4_TDRC_arabic.mp3");
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.AreEqual(1441, theFile.ID3v2.Date.Year);


            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_ExtendedHeader()
        {
            // ID3v2.4
            String location = TestUtils.GetResourceLocationRoot() + "MP3/extHeader_S5_v24_all.mp3";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            ReadWriteOptions parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual("L'inversion des pôles", theFile.ID3v2.Title);
            Assert.AreEqual("Mass Hysteria", theFile.ID3v2.Artist);

            // ID3v2.3
            location = TestUtils.GetResourceLocationRoot() + "MP3/extHeader_S7_v23_ext_crc.mp3";
            theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            // Supported fields
            Assert.AreEqual("L'inversion des pôles", theFile.ID3v2.Title);
            Assert.AreEqual("Mass Hysteria", theFile.ID3v2.Artist);
        }

        [TestMethod]
        public void TagIO_R_ID3v2_UnsynchPics()
        {
            // ID3v2.3 with two unsynch pics and a binary custom field (MCDI) with unsynched data
            string location = TestUtils.GetResourceLocationRoot() + "FLAC/id3v2.3_unsynch_2pics.flac";
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(location));

            ReadWriteOptions parameters = new ReadWriteOptions() { ReadAllMetaFrames = true };
            Assert.IsTrue(theFile.ReadFromFile(parameters, true));

            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual("Offenbach", theFile.ID3v2.Composer);
            Assert.AreEqual("Natalie Dessay, Roberto Alagna, Etc.; Kent Nagano: Lyon National Opera Orchestra & Chorus", theFile.ID3v2.Comment);
            Assert.IsTrue(theFile.ID3v2.AdditionalFields.ContainsKey("MCDI"));
            Assert.AreEqual(179, theFile.ID3v2.AdditionalFields["MCDI"].Length);

            Assert.AreEqual(2, theFile.ID3v2.EmbeddedPictures.Count);
            Assert.AreEqual(PIC_TYPE.Front, theFile.ID3v2.EmbeddedPictures[0].PicType);
            Assert.AreEqual(244121652, theFile.ID3v2.EmbeddedPictures[0].GetHashCode());
            Assert.AreEqual(PIC_TYPE.Back, theFile.ID3v2.EmbeddedPictures[1].PicType);
            Assert.AreEqual(227344033, theFile.ID3v2.EmbeddedPictures[1].GetHashCode());
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_KeepDatePrecision()
        {
            iD3v2_KeepDatePrecision("MP3/ID3v2.4-SYLT_cn.mp3", 3);
            iD3v2_KeepDatePrecision("MP3/ID3v2.4_dates_as_years.mp3", 2);
            iD3v2_KeepDatePrecision("MP3/ID3v2.4_dates_as_months.mp3", 1);
            iD3v2_KeepDatePrecision("MP3/id3v2.4_UTF8.mp3", 0);
        }

        private void iD3v2_KeepDatePrecision(string file, byte precision)
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile(file);
            AudioDataManager theFile = new AudioDataManager(AudioDataIOFactory.GetInstance().GetFromPath(testFileLocation));

            var parameters = new ReadWriteOptions();
            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual(precision, theFile.ID3v2.DatePrecision);
            Assert.AreEqual(precision, theFile.ID3v2.OriginalReleaseDatePrecision);
            Assert.AreEqual(precision, theFile.ID3v2.PublishingDatePrecision);

            TagHolder theTag = new TagHolder();
            theTag.Title = "ATL 460 repro";
            Assert.IsTrue(theFile.UpdateTagInFileAsync(theTag.tagData, MetaDataIOFactory.TagType.ID3V2, parameters).GetAwaiter().GetResult());
            Assert.IsTrue(theFile.ReadFromFile(parameters));

            Assert.IsNotNull(theFile.ID3v2);
            Assert.IsTrue(theFile.ID3v2.Exists);

            Assert.AreEqual(precision, theFile.ID3v2.DatePrecision);
            Assert.AreEqual(precision, theFile.ID3v2.OriginalReleaseDatePrecision);
            Assert.AreEqual(precision, theFile.ID3v2.PublishingDatePrecision);

            // Get rid of the working copy
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_ID3v1()
        {
            test_RW_Cohabitation(MetaDataIOFactory.TagType.ID3V2, MetaDataIOFactory.TagType.ID3V1);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_APE()
        {
            test_RW_Cohabitation(MetaDataIOFactory.TagType.ID3V2, MetaDataIOFactory.TagType.APE);
        }

        [TestMethod]
        public void TagIO_RW_ID3v2_AdditionalFieldsCase()
        {
            additionalFieldsCase(emptyFile, MetaDataIOFactory.TagType.ID3V2);
        }
    }
}
