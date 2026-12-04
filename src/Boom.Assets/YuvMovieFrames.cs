using System.Globalization;
using System.Text;

namespace Boom.Remake.Assets;

public sealed class YuvMovieFrames
{
    private const int FIRST = 0, KEY_LENGTH = 1, PAIR = 2, MAX_SIDE = 4096, MAX_RATE = 120, HEADER_LIMIT = 512, NEWLINE = 10, EOF = -1;
    private const double SECOND = 1d, MAX_FRAME_SECONDS = 1d;
    private const string LABEL = "YUV4MPEG2", FRAME = "FRAME", FULL_RANGE = "XCOLORRANGE=FULL";
    private const char WIDTH = 'W', HEIGHT = 'H', RATE = 'F', COLON = ':', SPACE = ' ';
    private static readonly string[] CHROMA = ["C420", "C420jpeg", "C420mpeg2", "C420paldv"];
    private readonly Stream _source;
    private readonly byte[] _pixels;
    public int ChromaWidth { get; }
    public int ChromaHeight { get; }
    public ReadOnlyMemory<byte> Pixels => _pixels;
    public int Width { get; }
    public int Height { get; }
    public double Seconds { get; }
    public bool FullRange { get; }

    public YuvMovieFrames(Stream source)
    {
        _source = source;
        var fields = (_Line() ?? string.Empty).Split(SPACE);
        if (fields.First() != LABEL || !fields.Intersect(CHROMA, StringComparer.Ordinal).Any())
            throw new InvalidDataException("The decoder did not return YUV420 movie frames.");

        Width = Number(Field(WIDTH));
        Height = Number(Field(HEIGHT));
        var rate = Field(RATE).Split(COLON);
        if (Width > MAX_SIDE || Height > MAX_SIDE || rate is not [var numerator, var denominator])
            throw new InvalidDataException("Invalid movie dimensions or frame rate.");

        Seconds = (double)Number(denominator) / Number(numerator);
        if (Seconds < SECOND / MAX_RATE || Seconds > MAX_FRAME_SECONDS)
            throw new InvalidDataException("Unsupported opening movie frame rate.");

        FullRange = fields.Contains(FULL_RANGE, StringComparer.Ordinal);
        ChromaWidth = Width / PAIR + Width % PAIR;
        ChromaHeight = Height / PAIR + Height % PAIR;
        _pixels = new byte[checked(Width * Height + PAIR * ChromaWidth * ChromaHeight)];

        string Field(char key) => fields.FirstOrDefault(field => field.StartsWith(key))?[KEY_LENGTH..]
            ?? throw new InvalidDataException($"Missing movie header field {key}.");
        static int Number(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > FIRST
            ? value : throw new InvalidDataException("Invalid movie header number.");
    }

    public bool Next()
    {
        var mark = _Line();
        if (mark == null)
            return false;

        if (mark != FRAME)
            throw new InvalidDataException("Invalid movie frame boundary.");

        _source.ReadExactly(_pixels);
        return true;
    }

    private string? _Line()
    {
        var bytes = new List<byte>();
        var ended = false;
        var done = Enumerable.Range(FIRST, HEADER_LIMIT).Any(_ =>
        {
            var next = _source.ReadByte();
            if (next == EOF)
            {
                if (bytes.Count != FIRST)
                    throw new EndOfStreamException("Truncated movie frame header.");

                ended = true;
                return true;
            }

            if (next == NEWLINE)
                return true;

            bytes.Add((byte)next);
            return false;
        });
        if (!done)
            throw new InvalidDataException("Movie frame header exceeds the supported length.");

        return ended ? null : Encoding.ASCII.GetString(bytes.ToArray());
    }
}
