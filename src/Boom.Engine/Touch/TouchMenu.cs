using System.Diagnostics.CodeAnalysis;

namespace Boom.Remake.Engine.Touch;

public sealed class TouchMenu<T> where T : notnull
{
    private const int NONE = -1;
    private readonly TouchZone<T>[] _zones;
    private long? _finger;
    private int _zoneIndex = NONE;
    private bool _inside;

    public TouchMenu(IEnumerable<TouchZone<T>> zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        _zones = zones.ToArray();
    }

    public bool Down(long fingerId, TouchPoint point)
    {
        if (_finger.HasValue)
            return false;

        var hit = _Hit(point);
        if (hit == NONE)
            return false;

        _finger = fingerId;
        _zoneIndex = hit;
        _inside = true;
        return true;
    }

    public void Move(long fingerId, TouchPoint point)
    {
        if (_finger != fingerId)
            return;

        _inside = _zones[_zoneIndex].Bounds.Contains(point);
    }

    public bool TryUp(long fingerId, TouchPoint point, [NotNullWhen(true)] out T? action)
    {
        if (_finger != fingerId)
        {
            action = default;
            return false;
        }

        var zone = _zones[_zoneIndex];
        var confirmed = zone.Bounds.Contains(point);
        Reset();
        if (!confirmed)
        {
            action = default;
            return false;
        }

        action = zone.Action;
        return true;
    }

    public bool TryActive([NotNullWhen(true)] out T? action)
    {
        if (!_finger.HasValue || !_inside)
        {
            action = default;
            return false;
        }

        action = _zones[_zoneIndex].Action;
        return true;
    }

    public void Cancel(long fingerId)
    {
        if (_finger != fingerId)
            return;

        Reset();
    }

    public void Reset()
    {
        _finger = null;
        _zoneIndex = NONE;
        _inside = false;
    }

    private int _Hit(TouchPoint point) => _zones
        .Select((zone, index) => (zone, index))
        .Where(entry => entry.zone.Bounds.Contains(point))
        .Select(entry => entry.index)
        .DefaultIfEmpty(NONE)
        .First();
}
