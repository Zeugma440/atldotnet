using BenchmarkDotNet.Attributes;

namespace ATL.benchmark
{
    [MemoryDiagnoser]
//    [InliningDiagnoser]
    public class SimpleReading
    {
        [Params(@"D:\temp\mp3", @"D:\temp\m4a-mp4", @"D:\temp\wav", @"D:\temp\flac")]
        public string path;

        private readonly FileFinder ff = new FileFinder();

        [Benchmark]
        public void mem_ATL()
        {
            if (File.Exists(path))
            {
                Track t = new Track(path);
            }
            else if (Directory.Exists(path))
            {
                ff.FF_BrowseATLAudioFiles(path, false, false, true);
            }
        }
    }
}
