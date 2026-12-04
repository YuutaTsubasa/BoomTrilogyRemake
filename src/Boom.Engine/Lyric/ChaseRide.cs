namespace Boom.Remake.Engine.Lyric;

public readonly record struct ChaseInput(float Side, bool Jump);

public sealed record ChaseRide(string Road, float Distance, float Lane, float Lift, float LiftSpeed);
