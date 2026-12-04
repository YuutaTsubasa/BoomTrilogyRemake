using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseSegmentChecks
{
    private readonly record struct Envelope(ChaseSegment Rider);

    private const string ROAD = """{"$type":"road","ride":{"road":"sample","distance":2,"lane":1,"lift":4,"liftSpeed":3}}""";
    private const string FLIGHT = """{"$type":"flight","start":[1,2,3],"frame":5}""";
    private const string UNKNOWN = """{"$type":"other"}""", NULL = "null";
    private const string ENVELOPE = """{"rider":""" + ROAD + "}";

    [TestMethod]
    [DataRow(ROAD)]
    [DataRow(FLIGHT)]
    public void LoadsAndEmitsTheExistingTaggedSave(string json)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var segment = ChaseSegment.Read(input);
        Assert.IsTrue(json == ROAD ? segment is ChaseSegment.Riding : segment is ChaseSegment.Flying);
        using var output = new MemoryStream();
        segment.Write(output);
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(output.ToArray())));
    }

    [TestMethod]
    public void PreservesTheCaseTagInsideASavedRecord()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var envelope = JsonSerializer.Deserialize<Envelope>(ENVELOPE, options)!;
        Assert.IsTrue(envelope.Rider is ChaseSegment.Riding);
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(ENVELOPE), JsonSerializer.SerializeToNode(envelope, options)));
    }

    [TestMethod]
    public void RejectsUnknownAndEmptyCases()
    {
        using var unknown = new MemoryStream(Encoding.UTF8.GetBytes(UNKNOWN));
        Assert.ThrowsExactly<JsonException>(() => ChaseSegment.Read(unknown));
        using var empty = new MemoryStream(Encoding.UTF8.GetBytes(NULL));
        Assert.ThrowsExactly<InvalidDataException>(() => ChaseSegment.Read(empty));
        using var output = new MemoryStream();
        ChaseSegment missing = default;
        Assert.ThrowsExactly<InvalidDataException>(() => missing.Write(output));
    }
}
