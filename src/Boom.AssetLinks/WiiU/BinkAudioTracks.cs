using System.Globalization;
using Boom.Remake.IO;

namespace Boom.Remake.Assets.WiiU;

public static class BinkAudioTracks
{
    private const int TRACK_COUNT = 40, TABLE = 48, VOICES = 5, STEMS = 10, FIRST_BED = 6;
    private const int WORD = sizeof(int), START = 0, STEREO_BIT = 13, ONE_BIT = 1;
    private const string FILTER = "-filter_complex", FILTER_THREADS = "-filter_complex_threads", ONE_THREAD = "1", MAP = "-map", ORIGINAL = "1:a?";
    private const string DOWNMIX = "amerge=inputs=6,pan=stereo|FL<0.8*c0+0.5*c1+c2+0.2*c3|FR<0.8*c0+0.2*c3+0.5*c4+c5";
    private const string STREAM = "[1:a:{0}]", MIX = "[mix{0}]";
    private const string METADATA = "-metadata:s:a:{0}", LANGUAGE = "language=", BITRATE = "-b:a:{0}", STEREO_RATE = "256k";
    private static readonly string[] LANGUAGES = ["eng", "fra", "deu", "ita", "spa"];
    private const char SEPARATE = ';';
    private static readonly byte[] REVISION = "KB2i"u8.ToArray();
    private static readonly int[] IDS = [..Enumerable.Range(START, VOICES), ..Enumerable.Range(FIRST_BED, VOICES)];

    public static int[] ReadStemIds(Stream file)
    {
        using var input = new BinaryReader(file, System.Text.Encoding.UTF8, leaveOpen: true);
        if (!input.ReadBytes(REVISION.Length).AsSpan().SequenceEqual(REVISION))
            return [];

        file.Position = TRACK_COUNT;
        if (input.ReadUInt32() != STEMS)
            return [];

        file.Position = TABLE + STEMS * WORD;
        var mono = Enumerable.Range(START, STEMS).Select(_ =>
        {
            input.ReadUInt16();
            return BitHelper.ReadField(input.ReadUInt16(), STEREO_BIT, ONE_BIT) == START;
        }).ToArray();
        var ids = Enumerable.Range(START, STEMS).Select(_ => input.ReadInt32()).ToArray();
        return mono.Contains(false) || !ids.Order().SequenceEqual(IDS) ? [] : ids;
    }

    internal static string[] Options(Stream file)
    {
        var ids = ReadStemIds(file);
        if (ids.Length == START)
            return [MAP, ORIGINAL];

        string Source(int id) => string.Format(CultureInfo.InvariantCulture, STREAM, Array.IndexOf(ids, id));
        var beds = string.Concat(Enumerable.Range(FIRST_BED, VOICES).Select(Source));
        var mixes = Enumerable.Range(START, VOICES).Select(id => string.Format(CultureInfo.InvariantCulture, MIX, id)).ToArray();
        var filters = mixes.Select((label, id) => Source(id) + beds + DOWNMIX + label);
        var languages = LANGUAGES.SelectMany((code, index) => new[] { string.Format(CultureInfo.InvariantCulture, METADATA, index), LANGUAGE + code,
            string.Format(CultureInfo.InvariantCulture, BITRATE, index), STEREO_RATE });
        return [FILTER_THREADS, ONE_THREAD, FILTER, string.Join(SEPARATE, filters), ..mixes.SelectMany(label => new[] { MAP, label }), MAP, ORIGINAL, ..languages];
    }
}
