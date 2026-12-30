using ATL.Playlist;

namespace ATL.test.IO.Playlist
{
    [TestClass]
    public class M3UIO : PlaylistIOTest
    {
        [TestMethod]
        public void PLIO_R_M3U_simple()
        {
            PLIO_R("playlist_simple.m3u", TestUtils.GetResourceLocationRoot(), 2);
        }

        [TestMethod]
        public void PLIO_R_M3U_extended()
        {
            var replacements = new List<KeyValuePair<string, string>>();
            var resourceRoot = TestUtils.GetResourceLocationRoot(false);

            // No disk path => on Windows this skips drive name, e.g. "C:" (not required on *nix)
            var noDiskPath = Path.DirectorySeparatorChar != '\\'
                ? resourceRoot
                : resourceRoot.Substring(2, resourceRoot.Length - 2);

            replacements.Add(new KeyValuePair<string, string>("$PATH", resourceRoot));
            replacements.Add(new KeyValuePair<string, string>("$NODISK_PATH", noDiskPath));

            PLIO_R("playlist_fullPath.m3u", replacements, 4);
        }

        [TestMethod]
        [Timeout(10000)]
        [DataRow("#EXTM3U\n\n#EXTINF:12,Artist - Song\n$PATH\n\n$PATH\n\n", "Song")] // Blank lines
        [DataRow("#EXTM3U\n#EXTINF:12,\n$PATH\n$PATH\n", "")] // No title
        [DataRow("#EXTM3U\n#EXTINF:12\n$PATH\n$PATH\n", "")] // No comma
        [DataRow("#EXTM3U\n#EXTINF\n$PATH\n$PATH\n", "")] // No duration
        public void PLIO_R_M3U_incompleteLines(string content, string expectedTitle)
        {
            string audioPath = TestUtils.GetResourceLocationRoot() + "MP3/empty.mp3";
            string testFileLocation = TestUtils.CreateTempTestFile("test.m3u");
            try
            {
                File.WriteAllText(testFileLocation, content.Replace("$PATH", audioPath));

                IPlaylistIO pls = PlaylistIOFactory.GetInstance().GetPlaylistIO(testFileLocation);

                Assert.AreEqual(2, pls.FilePaths.Count);
                foreach (string s in pls.FilePaths) Assert.AreEqual(Path.GetFullPath(audioPath), Path.GetFullPath(s));
                Assert.AreEqual(2, pls.Tracks.Count);
                Assert.AreEqual(expectedTitle.Length > 0 ? expectedTitle : new Track(audioPath).Title, pls.Tracks[0].Title);
            }
            finally
            {
                if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
            }
        }

        [TestMethod]
        [DataRow("#EXTINF:123,Earth, Wind & Fire - September", "Earth, Wind & Fire", "September")]
        [DataRow("#EXTINF:-1,Exclusively Earth, Wind & Fire", "", "Exclusively Earth, Wind & Fire")]
        [DataRow("#EXTINF:200.5,Artist - Song: Live, 1999", "Artist", "Song: Live, 1999")]
        [DataRow("#EXTINF:-1 tvg-name=\"a, b\" tvg-logo=\"http://a.b/c.png\",Artist - Song", "Artist", "Song")] // Attributes
        [DataRow("#EXTINF:-1 tvg-name=\"a,Artist - Song", "Artist", "Song")] // Unclosed quote
        public void PLIO_R_M3U_commaColon(string line, string expectedArtist, string expectedTitle)
        {
            string audioPath = TestUtils.GetResourceLocationRoot() + "MP3/empty.mp3";
            string testFileLocation = TestUtils.CreateTempTestFile("test.m3u");
            try
            {
                File.WriteAllText(testFileLocation, "#EXTM3U\n" + line + "\n" + audioPath + "\n");

                IPlaylistIO pls = PlaylistIOFactory.GetInstance().GetPlaylistIO(testFileLocation);

                Assert.AreEqual(1, pls.Tracks.Count);
                Assert.AreEqual(expectedArtist, pls.Tracks[0].Artist);
                Assert.AreEqual(expectedTitle, pls.Tracks[0].Title);
            }
            finally
            {
                if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
            }
        }

        [TestMethod]
        public void PLIO_W_M3U_Simple()
        {
            string testFileLocation = TestUtils.CreateTempTestFile("test.m3u");
            try
            {
                ReadWriteOptions parameters = new ReadWriteOptions()
                {
                    M3U_useExtendedFormat = false,
                    PlaylistWriteAbsolutePath = true
                };

                IPlaylistIO pls = PlaylistIOFactory.GetInstance().GetPlaylistIO(testFileLocation);
                pls.FilePaths = pathsToWrite;
                pls.Save(parameters);

                using (FileStream fs = new FileStream(testFileLocation, FileMode.Open))
                {
                    // Test if the default UTF-8 BOM has been written at the beginning of the file
                    byte[] bom = new byte[3];
                    Assert.AreEqual(3, fs.Read(bom, 0, 3));
                    Assert.IsTrue(bom.SequenceEqual(PlaylistIO.BOM_UTF8));
                    fs.Seek(0, SeekOrigin.Begin);

                    using (StreamReader sr = new StreamReader(fs))
                    {
                        foreach (string s in pathsToWrite) Assert.AreEqual(s, sr.ReadLine());
                        Assert.IsTrue(sr.EndOfStream);
                    }
                }

                IList<string> filePaths = pls.FilePaths;
                Assert.AreEqual(pathsToWrite.Count, filePaths.Count);
                for (int i = 0; i < pathsToWrite.Count; i++) Assert.IsTrue(filePaths[i].EndsWith(pathsToWrite[i]));
            }
            finally
            {
                if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
            }
        }

        [TestMethod]
        public void PLIO_W_M3U_Extended()
        {
            string testFileLocation = TestUtils.CreateTempTestFile("test.m3u");
            ReadWriteOptions parameters = new ReadWriteOptions()
            {
                M3U_useExtendedFormat = true,
                PlaylistWriteAbsolutePath = true
            };

            IPlaylistIO pls = PlaylistIOFactory.GetInstance().GetPlaylistIO(testFileLocation);

            // Path writing + absolute formatting
            pls.FilePaths = pathsToWrite;
            pls.Save(parameters);

            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open))
            using (StreamReader sr = new StreamReader(fs))
            {
                Assert.AreEqual("#EXTM3U", sr.ReadLine());
                foreach (string s in pathsToWrite)
                {
                    var t = new Track(s);
                    var duration = (t.Duration > 0) ? t.Duration : -1;
                    Assert.AreEqual("#EXTINF:" + duration + "," + t.Title, sr.ReadLine());
                    Assert.AreEqual(s, sr.ReadLine());
                }
                Assert.IsTrue(sr.EndOfStream);
            }

            IList<string> filePaths = pls.FilePaths;
            Assert.AreEqual(pathsToWrite.Count, filePaths.Count);
            for (int i = 0; i < pathsToWrite.Count; i++) Assert.IsTrue(filePaths[i].EndsWith(pathsToWrite[i]));

            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);


            // Track writing + relative formatting
            parameters.PlaylistWriteAbsolutePath = false;

            testFileLocation = TestUtils.CreateTempTestFile("test.m3u");
            pls = PlaylistIOFactory.GetInstance().GetPlaylistIO(testFileLocation);
            pls.Tracks = tracksToWrite;
            pls.Save(parameters);

            using (FileStream fs = new FileStream(testFileLocation, FileMode.Open))
            using (StreamReader sr = new StreamReader(fs))
            {
                Assert.AreEqual("#EXTM3U", sr.ReadLine());
                foreach (Track t in tracksToWrite)
                {
                    string line = "#EXTINF:" + (t.Duration > 0 ? t.Duration : -1) + ",";
                    if (t.Artists.Count > 0) line += string.Join(";", t.Artists) + " - ";
                    line += t.Title;
                    Assert.AreEqual(line, sr.ReadLine());
                    Assert.AreEqual(TestUtils.MakePathRelative(testFileLocation, t.Path), sr.ReadLine());
                }
                Assert.IsTrue(sr.EndOfStream);
            }

            IList<Track> tracks = pls.Tracks;
            Assert.AreEqual(tracksToWrite.Count, tracks.Count);
            for (int i = 0; i < tracksToWrite.Count; i++) Assert.AreEqual(tracksToWrite[i].Path, tracks[i].Path);
            Assert.IsTrue(tracks[0].Duration > 0);
            Assert.IsTrue(tracks[1].Duration > 0);

            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);


            // Reloading to append
            testFileLocation = TestUtils.CreateTempTestFile("test.m3u");

            for (int i = 0; i < 2; i++)
            {
                pls = PlaylistIOFactory.GetInstance().GetPlaylistIO(testFileLocation);
                var trks = new List<Track>(pls.Tracks);
                trks.Add(tracksToWrite[i]);
                pls.Tracks = trks;
                pls.Save(parameters);

                using (FileStream fs = new FileStream(testFileLocation, FileMode.Open))
                using (StreamReader sr = new StreamReader(fs))
                {
                    Assert.AreEqual("#EXTM3U", sr.ReadLine());
                    for (int j = 0; j <= i; j++)
                    {
                        var t = tracksToWrite[j];
                        string line = "#EXTINF:" + (t.Duration > 0 ? t.Duration : -1) + ",";
                        if (t.Artists.Count > 0) line += string.Join(";", t.Artists) + " - ";
                        line += t.Title;
                        Assert.AreEqual(line, sr.ReadLine());
                        Assert.AreEqual(TestUtils.MakePathRelative(testFileLocation, t.Path), sr.ReadLine());
                    }
                    Assert.IsTrue(sr.EndOfStream);
                }
            }

            if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
        }

        [TestMethod]
        public void PLIO_PLIO_RW_Absolute_Relative_Path_M3U()
        {
            var testFileLocation = PLIO_RW_Absolute_Relative_Path("m3u");
            try
            {
                int nbEntries = 1;

                using (FileStream fs = new FileStream(testFileLocation, FileMode.Open))
                using (StreamReader sr = new StreamReader(fs))
                {
                    Assert.AreEqual("#EXTM3U", sr.ReadLine());

                    for (int i = 0; i < 4; i++)
                    {
                        var title = sr.ReadLine() ?? "";
                        if (2 == nbEntries) Assert.IsTrue(title.EndsWith(NEW_TITLE));

                        string? path;
                        switch (nbEntries)
                        {
                            case 1:
                                path = remoteFilePath1;
                                break;
                            case 2:
                                path = localFilePath1;
                                break;
                            case 3:
                                path = TestUtils.MakePathRelative(testFileLocation, localFilePath2);
                                break;
                            case 4:
                                path = remoteFilePath2;
                                break;
                            default:
                                path = "";
                                break;
                        }
                        Assert.AreEqual(path, sr.ReadLine());
                        nbEntries++;
                    }
                }
                Assert.AreEqual(5, nbEntries);
            }
            finally
            {
                if (Settings.DeleteAfterSuccess) File.Delete(testFileLocation);
            }
        }
    }
}
