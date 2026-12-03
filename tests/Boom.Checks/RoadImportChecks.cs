using System.Numerics;
using System.Text;
using System.Text.Json;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class RoadImportChecks
{
    private const string NAME = "test road";
    private const string EXPLICIT_WIDTH = "Width=\"8\"", OPEN = "<Mission><Objects>", CLOSE = "</Objects></Mission>";
    private const string OBJECT = """
        <Object Type="Road" Name="test road" Pos="88,0,0" Width="8">
          <Road><Points><Point Pos="0,0,0" Forw="0,4,0"/><Point Pos="0,12,0" Back="0,8,0" Angle="25"/></Points></Road>
        </Object>
        """;
    private const int START = 0, END = 1;
    private const float HALF_WIDTH = 4, DEFAULT_HALF_WIDTH = 1, RUN = 12, BANK = 25;

    [TestMethod]
    public void ImportedRoadCanBePlayedFromJsonAlone()
    {
        using var input = _Mission(OBJECT);
        var source = CryRoadImporter.Read(input, NAME);
        using var cooked = new MemoryStream();
        source.Write(cooked);
        cooked.Position = START;
        var road = RoadDefinition.Read(cooked);
        Assert.AreEqual(NAME, road.Name);
        Assert.AreEqual(HALF_WIDTH, road.HalfWidth);
        Assert.AreEqual(Vector3.Zero, road.Points[START].Incoming);
        Assert.AreEqual(Vector3.UnitY * HALF_WIDTH, road.Points[START].Outgoing);
        Assert.AreEqual(Vector3.UnitY * (RUN - HALF_WIDTH), road.Points[END].Incoming);
        Assert.AreEqual(Vector3.UnitY * RUN, road.Points[END].Outgoing);
        Assert.AreEqual(BANK, road.Points[END].BankDegrees);
        Assert.AreEqual(Vector3.UnitY * RUN, road.Path.At(road.Path.Length).Position);
    }

    [TestMethod]
    [DataRow("Width=\"8\"", "Width=\"-1\"")]
    [DataRow("0,4,0", "0,none,0")]
    [DataRow("0,4,0", "0,0")]
    [DataRow("Angle=\"25\"", "Angle=\"NaN\"")]
    [DataRow("Pos=\"0,12,0\"", "Index=\"1\"")]
    [DataRow("Type=\"Road\"", "Type=\"Entity\"")]
    public void MalformedSourceCannotProduceARoad(string oldValue, string replacement)
    {
        using var mission = _Mission(OBJECT.Replace(oldValue, replacement, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => CryRoadImporter.Read(mission, NAME));
    }

    [TestMethod]
    public void DuplicateNamesFailAndMissingWidthDefaultsToTwo()
    {
        using var duplicate = _Mission(OBJECT + OBJECT);
        Assert.ThrowsExactly<InvalidDataException>(() => CryRoadImporter.Read(duplicate, NAME));
        using var implicitWidth = _Mission(OBJECT.Replace(EXPLICIT_WIDTH, string.Empty, StringComparison.Ordinal));
        Assert.AreEqual(DEFAULT_HALF_WIDTH, CryRoadImporter.Read(implicitWidth, NAME).HalfWidth);
    }

    [TestMethod]
    public void IncompleteCookedCoordinatesCannotBecomeAZeroVector()
    {
        const string COOKED = """
            {"name":"road","halfWidth":1,"points":[{"position":[1,2],"incoming":[0,0,0],"outgoing":[0,0,0],"bankDegrees":0}]}
            """;
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(COOKED));
        Assert.ThrowsExactly<JsonException>(() => RoadDefinition.Read(input));
    }

    private static MemoryStream _Mission(string objects) =>
        new(Encoding.UTF8.GetBytes(OPEN + objects + CLOSE));
}
