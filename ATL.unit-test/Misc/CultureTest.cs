using System.Globalization;
using ATL.AudioData;

namespace ATL.test
{
    /// <summary>
    /// Turkish casing maps 'i' to 'İ' and 'I' to 'ı', so field names and extensions must not be cased using the current culture
    /// </summary>
    [TestClass]
    public class CultureTest
    {
        private static T runWithCulture<T>(string culture, Func<T> action)
        {
            CultureInfo previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                return action();
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        private static string describe(string path)
        {
            Track theTrack = new Track(path);
            var fields = theTrack.AdditionalFields.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + "=" + string.Join(",", f.Value));
            return string.Join("|", theTrack.AudioFormat.ShortName, theTrack.Title, string.Join(",", theTrack.Artists), theTrack.Album, string.Join(",", theTrack.Genres),
                string.Join(",", theTrack.Publishers), string.Join(",", theTrack.Conductors), string.Join(",", theTrack.Composers), theTrack.TrackNumber, string.Join(";", fields));
        }

        [TestMethod]
        [DataRow("WMA/wma.wma")]
        [DataRow("MID/chron.mid")]
        [DataRow("MKA/mka.mka")]
        public void Culture_Turkish_Read(string resource)
        {
            string path = TestUtils.GetResourceLocationRoot() + resource;
            Assert.AreEqual(runWithCulture("en-US", () => describe(path)), runWithCulture("tr-TR", () => describe(path)));
        }

        [TestMethod]
        [DataRow(".MID")]
        [DataRow(".AIFF")]
        public void Culture_Turkish_UppercaseExtension(string extension)
        {
            Assert.IsTrue(runWithCulture("tr-TR", () => AudioDataIOFactory.GetInstance().getFormatsFromPath("file" + extension)!.Any()));
        }

        [TestMethod]
        [DataRow("WMA/empty_full.wma")]
        [DataRow("OGG/empty.ogg")]
        public void Culture_Turkish_Write(string resource)
        {
            Assert.AreEqual(writeAndDescribe("en-US", resource), writeAndDescribe("tr-TR", resource));
        }

        private static string writeAndDescribe(string culture, string resource)
        {
            string path = TestUtils.CopyAsTempTestFile(resource);
            runWithCulture(culture, () =>
            {
                Track theTrack = new Track(path)
                {
                    Title = "title",
                    Artists = ["artist"],
                    TrackNumber = 2
                };
                return theTrack.Save();
            });

            string result = runWithCulture("en-US", () => describe(path));
            StringAssert.Contains(result, "|title|artist|");
            if (Settings.DeleteAfterSuccess) File.Delete(path);
            return result;
        }
    }
}
