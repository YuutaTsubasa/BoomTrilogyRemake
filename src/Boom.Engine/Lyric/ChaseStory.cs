using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public sealed class ChaseStory : Simulation<ChaseStoryState, ChaseInput>
{
    private const int START = 0, NEXT = 1;
    private readonly ChaseOpening _opening;
    private readonly OpeningChase _course;
    private readonly ImmutableDictionary<string, ChaseFilmCue> _films;
    private readonly ChaseRings? _rings;
    private readonly ChaseCameraPlan? _camera;
    private readonly ImmutableArray<ChaseTip> _tips;
    private readonly ImmutableArray<ChaseSequence> _sequences;
    public ChaseArrival? Arrival => State.Arrived ? _films[State.ExitMovie!].Arrival : null;
    public Vector3 Feet => Arrival?.Position ?? (State.Tick == START ? _opening.Destination : _course.FeetAt(State.Rider));

    public Vector3? RoadForward => Arrival != null ? null : _course.RoadForwardAt(State.Rider);

    public ChaseStory(ChaseOpening opening, OpeningChase course, IEnumerable<ChaseFilmCue> films, ChaseStoryState? saved = null, ChaseRings? rings = null,
        ChaseCameraPlan? camera = null, IEnumerable<ChaseTip>? tips = null, IEnumerable<ChaseSequence>? sequences = null)
        : base(_Begin(saved ?? new(course.State, START, opening.Movie, null, [], ImmutableSortedDictionary.Create<string, int>(StringComparer.Ordinal), null,
            START, Arrived: false, Rings: ImmutableSortedSet.Create<string>(StringComparer.Ordinal), RingCount: ChaseStoryState.STARTING_RINGS,
            Camera: null, Tip: null, TipHides: default, Sequences: null), course, camera))
    {
        _camera = camera;
        _opening = opening;
        _course = course;
        _rings = rings;
        _tips = tips?.ToImmutableArray() ?? [];
        _sequences = sequences?.ToImmutableArray() ?? [];
        _films = films.ToImmutableDictionary(cue => cue.Movie, StringComparer.Ordinal);
        if (_films.ContainsKey(opening.Movie) || State.Tick < START || State.Played.IsDefault || State.Scheduled == null || State.Rings == null || State.RingCount < ChaseStoryState.NO_RINGS
            || State.Movie != null && State.Movie != opening.Movie && !_films.ContainsKey(State.Movie)
            || State.Played.Any(name => !_films.ContainsKey(name))
            || State.Scheduled.Any(pair => !_films.ContainsKey(pair.Key) || State.Played.Contains(pair.Key))
            || State.ExitMovie != null && (!_films.TryGetValue(State.ExitMovie, out var exit) || exit.Arrival == null)
            || State.Arrived && State.ExitMovie == null || _tips.Any(tip => !tip.Valid) || _sequences.Any(sequence => !sequence.Valid)
            || State.Sequences?.Keys.Any(name => !_sequences.Any(sequence => sequence.Name == name)) == true)
            throw new InvalidDataException("Invalid opening story state or movie set.");

        _ = course.FeetAt(State.Rider);
        _ = _films.Values.Select(cue => cue.Resume).OfType<Vector3>().Select(course.Resume).ToArray();
    }

    public bool FinishMovie(string movie)
    {
        if (State.Movie == null || State.Movie != movie)
            return false;

        var music = movie == _opening.Movie ? _opening.Music : _films[movie].Music;
        var resumed = movie != _opening.Movie && _films[movie].Resume is {} point ? _Resume(State, point) : State;
        Publish(resumed with { Movie = null, Music = music ?? State.Music });
        return true;
    }

    public override ChaseStoryState Advance(ChaseStoryState state, ChaseInput input)
    {
        if (state.Movie != null || state.Arrived)
            return state;

        var next = checked(state.Tick + NEXT);
        if (state.ExitMovie != null && state.Tick >= state.ExitAt)
            return state with { Tick = next, Arrived = true };

        var before = state.Tick == START ? _opening.Destination : _course.FeetAt(state.Rider);
        var rider = _course.Advance(state.Rider, input);
        var after = _course.FeetAt(rider);
        var collected = _rings is {} placed ? state.Collect(placed.Collect(after, state.Rings)) : state;
        var played = ChaseSequence.Start(collected, _sequences, before, after);
        var shown = ChaseTip.Step(played, _tips, before, after);
        var camera = _camera is {} plan ? state.Camera?.Step(plan, before, after, _course.RoadForwardAt(rider)) : state.Camera;
        var scheduled = _films.Values.Aggregate(state.Scheduled, (pending, cue) =>
            !state.Played.Contains(cue.Movie) && !pending.ContainsKey(cue.Movie) && cue.Enter(before, after, state.Tick) is int due
                ? pending.Add(cue.Movie, due) : pending);
        var movie = scheduled.Where(pair => pair.Value <= state.Tick).OrderBy(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key).FirstOrDefault();
        if (movie == null)
            return shown with { Tick = next, Rider = rider, Scheduled = scheduled, Camera = camera };

        var arrival = _films[movie].Arrival;
        return shown with { Tick = next, Rider = rider, Movie = movie, Scheduled = scheduled.Remove(movie), Played = state.Played.Add(movie), Camera = camera,
            ExitMovie = arrival != null ? movie : state.ExitMovie, ExitAt = arrival is {} landing ? checked(state.Tick + landing.DelayTicks) : state.ExitAt };
    }

    private ChaseStoryState _Resume(ChaseStoryState state, Vector3 point)
    {
        var rider = _course.Resume(point);
        var camera = _camera is {} plan && state.Camera != null ? ChaseCamera.Start(plan, _course.RoadForwardAt(rider) ?? Vector3.UnitY) : state.Camera;
        return state with { Rider = rider, Camera = camera };
    }

    private static ChaseStoryState _Begin(ChaseStoryState state, OpeningChase course, ChaseCameraPlan? camera) =>
        camera is {} plan && state.Camera == null
            ? state with { Camera = ChaseCamera.Start(plan, course.RoadForwardAt(state.Rider) ?? Vector3.UnitY) }
            : state;
}
