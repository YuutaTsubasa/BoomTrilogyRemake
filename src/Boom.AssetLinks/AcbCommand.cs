namespace Boom.Remake.Assets;

internal static class AcbCommand
{
    public const string LIST = "list-acb";
    private const int EMPTY = 0;

    public static void List(string path)
    {
        var cues = new AcbCueSheet(File.ReadAllBytes(path));
        Array.ForEach(cues.Names.ToArray(), cue =>
        {
            var waves = cues.Waves(cue);
            var duration = cues.Duration(cue);
            if (waves.Count == EMPTY)
                Console.WriteLine($"{cue}\t{duration}\t\t");

            Array.ForEach(waves.ToArray(), wave => Console.WriteLine($"{cue}\t{duration}\t{wave.Id}\t{(wave.Streamed ? "streamed" : "embedded")}"));
        });
    }
}
