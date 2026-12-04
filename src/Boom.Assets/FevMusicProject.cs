namespace Boom.Remake.Assets;

public sealed class FevMusicProject(ReadOnlyMemory<byte> file)
{
    private readonly FevEventProject _project = new(file, musicOnly: true);
    public string Bank => _project.Bank;
    public string Sample(string name) => _project.Sample(name);
}
