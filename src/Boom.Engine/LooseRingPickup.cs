using System.Numerics;

namespace Boom.Remake.Engine;

public enum LooseRingContact { Active, Recovered, Expired }

public sealed class LooseRingPickup
{
    private const float MIN_REACH = 0f;
    private readonly int _delay, _lifetime;
    private readonly float _reachSquared;
    private readonly Vector3 _offset;

    public LooseRingPickup(int delayTicks, int lifetimeTicks, Vector3 playerOffset, float reach)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(delayTicks);
        ArgumentOutOfRangeException.ThrowIfLessThan(lifetimeTicks, delayTicks);
        if (!float.IsFinite(reach) || reach < MIN_REACH)
            throw new ArgumentOutOfRangeException(nameof(reach));

        if (!float.IsFinite(playerOffset.X) || !float.IsFinite(playerOffset.Y) || !float.IsFinite(playerOffset.Z))
            throw new ArgumentOutOfRangeException(nameof(playerOffset));

        (_delay, _lifetime, _offset, _reachSquared) = (delayTicks, lifetimeTicks, playerOffset, reach * reach);
    }

    public LooseRingContact At(long age, Vector3 ring, Vector3 playerFeet, bool mayCollect)
    {
        if (age >= _lifetime)
            return LooseRingContact.Expired;

        return age >= _delay && mayCollect && Vector3.DistanceSquared(ring, playerFeet + _offset) <= _reachSquared
            ? LooseRingContact.Recovered : LooseRingContact.Active;
    }
}
