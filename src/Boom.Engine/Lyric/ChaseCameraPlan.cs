using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct RoadCameraAim(float AngleDegrees, float PitchDegrees, float Center, bool WorldAngle, bool Hold, bool Straight,
    float TransitionSeconds);

public readonly record struct FixedCameraShot(string Name, Vector3 Eye, Vector3 Forward, Vector3 Up, float FieldOfView,
    float LimitYawDegrees, float LimitPitchDegrees);

public readonly record struct ChaseCameraCue(string Name, ChaseTrigger Trigger, RoadCameraAim? Aim = null, float? Tether = null,
    float? ScreenCenter = null, FixedCameraShot? Fixed = null, string? Release = null)
{
    public bool Entered(Vector3 before, Vector3 after) => !Trigger.Contains(before) && Trigger.Contains(after);
}

public readonly record struct ChaseCameraPlan(RoadCameraAim StartAim, float StartTether, ImmutableArray<ChaseCameraCue> Cues)
{
    public ImmutableArray<ChaseCameraCue> Cues { get; init; } = Cues.IsDefault ? [] : Cues;

    public static ChaseCameraPlan Read(Stream stream) => JsonSerializer.Deserialize(stream, LyricJsonContext.CONFIGURED.ChaseCameraPlan);

    public void Write(Stream stream) => JsonSerializer.Serialize(stream, this, LyricJsonContext.CONFIGURED.ChaseCameraPlan);
}
