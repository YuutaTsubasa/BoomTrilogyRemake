namespace Boom.Remake.Player;

internal interface TitleMovie : IDisposable
{
    PlayerTexture Texture { get; }
    bool Update(TimeSpan clock);
    int Wait(TimeSpan clock, int limit);
}
