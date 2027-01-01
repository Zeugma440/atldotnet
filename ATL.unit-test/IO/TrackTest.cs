
namespace ATL.test.IO
{
    [TestClass]
    public class TrackTest
    {
        [TestMethod]
        public void Track_CopyMetaTo()
        {
            Track track = new Track();
            track.Title = "aaa";
            track.Year = 1997;
            var fields = new Dictionary<string, string>
            {
                { "AA", "bb" },
                { "CC", "dd" }
            };
            track.AdditionalFields = fields;
            PictureInfo referencePic = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic1.jpeg"), PictureInfo.PIC_TYPE.Front);
            PictureInfo picture1 = referencePic;
            track.EmbeddedPictures.Add(picture1);
            LyricsInfo info = new LyricsInfo
            {
                UnsynchronizedLyrics = "lalala"
            };
            var lyrics = new List<LyricsInfo>() { info };
            track.Lyrics = lyrics;

            // Test initial file is empty
            string testFileLocation = TestUtils.CopyAsTempTestFile("MP3/empty.mp3");
            Track track2 = new Track(testFileLocation);

            Assert.AreEqual("", track2.Artist);
            Assert.AreEqual(0, track2.Year);
            Assert.AreEqual(0, track2.AdditionalFields.Count);
            Assert.AreEqual(0, track2.EmbeddedPictures.Count);
            Assert.AreEqual(false, track2.Lyrics.Count > 0);

            // Test in-memory data after copy
            track.CopyMetadataTo(track2);
            testCopiedMetadata(track2, referencePic, lyrics);

            // Test deep copy
            track.AdditionalFields["CC"] = "ee";
            track.EmbeddedPictures[0] = PictureInfo.fromBinaryData(File.ReadAllBytes(TestUtils.GetResourceLocationRoot() + "_Images/pic2.jpeg"), PictureInfo.PIC_TYPE.Front);
            testCopiedMetadata(track2, referencePic, lyrics);

            // Test after saving
            track2.Save();
            testCopiedMetadata(track2, referencePic, lyrics);

            // Get rid of the working file
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        private void testCopiedMetadata(Track track, PictureInfo refPic, IList<LyricsInfo> refLyrics)
        {
            Assert.AreEqual("aaa", track.Title);
            Assert.AreEqual(1997, track.Year);
            Assert.AreEqual(2, track.AdditionalFields.Count);
            Assert.AreEqual("bb", track.AdditionalFields["AA"]);
            Assert.AreEqual("dd", track.AdditionalFields["CC"]);
            Assert.AreEqual(1, track.EmbeddedPictures.Count);
            PictureInfo image = track.EmbeddedPictures[0];
            Assert.AreEqual(refPic.PictureHash, image.PictureHash);
            Assert.AreEqual(refLyrics.Count, track.Lyrics.Count);
            for (int i = 0; i < refLyrics.Count; i++)
            {
                Assert.AreEqual(refLyrics[i].UnsynchronizedLyrics, track.Lyrics[i].UnsynchronizedLyrics);
            }
        }

        [TestMethod]
        [DataRow("MP3/empty.mp3")]
        [DataRow("FLAC/empty.flac")]
        [DataRow("OGG/empty.ogg")]
        [DataRow("WMA/empty_full.wma")]
        [DataRow("MKA/empty.mka")]
        public void Track_LeadingZeroesOver99(string resource)
        {
            string testFileLocation = TestUtils.CopyAsTempTestFile(resource);

            Track track = new Track(testFileLocation);
            track.TrackNumberStr = "01";
            track.TrackTotal = 120;
            Assert.IsTrue(track.Save());

            // Saving without any change must keep the total
            track = new Track(testFileLocation);
            Assert.IsTrue(track.Save());
            track = new Track(testFileLocation);
            Assert.AreEqual("01", track.TrackNumberStr);
            Assert.AreEqual(120, track.TrackTotal);

            // Use more digits than the existing format
            track.TrackNumber = 100;
            Assert.IsTrue(track.Save());
            track = new Track(testFileLocation);
            Assert.AreEqual(100, track.TrackNumber);
            Assert.AreEqual(120, track.TrackTotal);

            // Get rid of the working file
            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }
    }
}
