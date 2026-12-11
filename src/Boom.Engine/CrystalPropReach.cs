namespace Boom.Remake.Engine;

internal static class CrystalPropReach
{
    private const float PLANE_REACH = 9f;

    internal static bool OnPlane(float? actor, float prop) => MathF.Abs(actor.GetValueOrDefault() - prop) < PLANE_REACH;
}
