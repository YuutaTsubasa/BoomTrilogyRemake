using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Assets.WiiU;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseTipChecks
{
    private const string FIRST_KEY = "ui_Tut_FirstRoad_01", FIRST_TEXT = "a8526f52", SECOND_KEY = "ui_Tut_FirstRoad_04", ROAD = "tip road";
    private const string USE = "Use $inputRoadMove to Evade Left and Right.", JUMP = "Press $inputRoadJump to Jump.";
    private const int FIRST_HIDE = 120, SECOND_HIDE = 60, SHOWN = 10, SECOND_SHOWN = 100, IMPORTED_HIDE = 240, ZERO = 0, ONE = 1;
    private const float FIRST_AT = 10, SECOND_AT = 40, SIDE = 3, DEPTH = 1, HEIGHT = 8, LENGTH = 128, WIDTH = 2, FEET = 1, NEAR_START = .5f, WINDOW = .25f;
    private const int HEADER = 16, ENTRIES = 2, HEX = 16, WORD = sizeof(uint), UNIT = sizeof(char);
    private const string MISSION = """
        <Mission>
          <Entity EntityId="1" Name="tip trigger" EntityClass="AreaTrigger" EntityGuid="tip"/>
          <Entity EntityId="2" Name="tip box" EntityClass="AreaBox" Pos="0,10,0"><Area BoxMin="-3,-4,0" BoxMax="3,4,8"><Entities><Entity Id="1"/></Entities></Area></Entity>
          <Entity EntityId="3" Name="far trigger" EntityClass="AreaTrigger" EntityGuid="far"/>
          <Entity EntityId="4" Name="far box" EntityClass="AreaBox" Pos="500,0,0"><Area BoxMin="-3,-4,0" BoxMax="3,4,8"><Entities><Entity Id="3"/></Entities></Area></Entity>
          <Entity EntityId="5" Name="second player trigger" EntityClass="AreaTrigger" EntityGuid="p2"/>
          <Entity EntityId="6" Name="second player box" EntityClass="AreaBox" Pos="0,40,0"><Area BoxMin="-3,-4,0" BoxMax="3,4,8"><Entities><Entity Id="5"/></Entities></Area></Entity>
          <Entity EntityId="7" EntityClass="Controller"><FlowGraph enabled="1"><Nodes>
            <Node Id="1" Class="entity:AreaTrigger" EntityGUID_64="tip"/>
            <Node Id="2" Class="UI:Functions:BRB_HUDManager:BRB_Tutorial_Show"><Inputs Key="@ui_Tut_FirstRoad_01"/></Node>
            <Node Id="3" Class="Time:Delay"><Inputs delay="4"/></Node>
            <Node Id="4" Class="Logic:Any"/>
            <Node Id="5" Class="UI:Functions:BRB_HUDManager:BRB_Tutorial_Hide"/>
            <Node Id="6" Class="entity:AreaTrigger" EntityGUID_64="far"/>
            <Node Id="7" Class="UI:Functions:BRB_HUDManager:BRB_Tutorial_Show"><Inputs Key="@ui_Tut_Far"/></Node>
            <Node Id="8" Class="Time:Delay"><Inputs delay="2"/></Node>
            <Node Id="9" Class="entity:AreaTrigger" EntityGUID_64="p2"/>
            <Node Id="10" Class="Math:Equal"/>
            <Node Id="11" Class="UI:Functions:BRB_HUDManager:BRB_Tutorial_Show"><Inputs Key="@ui_Tut_P2Road_02"/></Node>
          </Nodes><Edges>
            <Edge nodeIn="2" nodeOut="1" portIn="send" portOut="Enter" enabled="1"/>
            <Edge nodeIn="3" nodeOut="1" portIn="in" portOut="Enter" enabled="1"/>
            <Edge nodeIn="4" nodeOut="3" portIn="in1" portOut="out" enabled="1"/>
            <Edge nodeIn="5" nodeOut="4" portIn="send" portOut="out" enabled="1"/>
            <Edge nodeIn="7" nodeOut="6" portIn="send" portOut="Enter" enabled="1"/>
            <Edge nodeIn="8" nodeOut="6" portIn="in" portOut="Enter" enabled="1"/>
            <Edge nodeIn="5" nodeOut="8" portIn="send" portOut="out" enabled="1"/>
            <Edge nodeIn="10" nodeOut="9" portIn="A" portOut="Enter" enabled="1"/>
            <Edge nodeIn="11" nodeOut="10" portIn="send" portOut="false" enabled="1"/>
          </Edges></FlowGraph></Entity>
        </Mission>
        """;

    [TestMethod]
    public void EnteringShowsATipAndEveryPendingHideClearsWhicheverTipIsShown()
    {
        ChaseTip[] tips = [_Tip(FIRST_KEY, FIRST_AT, FIRST_HIDE), _Tip(SECOND_KEY, SECOND_AT, SECOND_HIDE)];
        var start = ChaseStoryChecks.Stage().Begin().State;
        var first = ChaseTip.Step(start with { Tick = SHOWN }, [.. tips], _Feet(FIRST_AT - SIDE), _Feet(FIRST_AT));
        Assert.AreEqual(FIRST_KEY, first.Tip);
        CollectionAssert.AreEqual(new[] { SHOWN + FIRST_HIDE }, first.TipHides.ToArray());

        var second = ChaseTip.Step(first with { Tick = SECOND_SHOWN }, [.. tips], _Feet(SECOND_AT - SIDE), _Feet(SECOND_AT));
        Assert.AreEqual(SECOND_KEY, second.Tip);
        var waiting = ChaseTip.Step(second with { Tick = SHOWN + FIRST_HIDE - ONE }, [.. tips], _Feet(SECOND_AT), _Feet(SECOND_AT));
        Assert.AreEqual(SECOND_KEY, waiting.Tip);
        var hidden = ChaseTip.Step(waiting with { Tick = SHOWN + FIRST_HIDE }, [.. tips], _Feet(SECOND_AT), _Feet(SECOND_AT));
        Assert.IsNull(hidden.Tip);
        CollectionAssert.AreEqual(new[] { SECOND_SHOWN + SECOND_HIDE }, hidden.TipHides.ToArray());
        var done = ChaseTip.Step(hidden with { Tick = SECOND_SHOWN + SECOND_HIDE }, [.. tips], _Feet(SECOND_AT), _Feet(SECOND_AT));
        Assert.IsTrue(done.TipHides.IsDefault);
    }

    [TestMethod]
    public void TheStoryShowsTipsAndSavesThemOnlyWhilePending()
    {
        var tip = new ChaseTip(FIRST_KEY, FIRST_TEXT, new(Vector3.UnitY * NEAR_START, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
            new(-DEPTH, -WINDOW, -DEPTH), new(DEPTH, WINDOW, DEPTH)), FIRST_HIDE);
        var stage = ChaseStoryChecks.Stage() with { Tips = [tip] };
        var story = stage.Begin();
        Assert.IsFalse(_Json(story.State).ContainsKey(_Name(nameof(ChaseStoryState.Tip))));
        Assert.IsFalse(_Json(story.State).ContainsKey(_Name(nameof(ChaseStoryState.TipHides))));
        Assert.IsTrue(story.FinishMovie(stage.Opening.Movie));
        story.Step(default);
        Assert.AreEqual(FIRST_KEY, story.State.Tip);

        using var slot = new MemoryStream();
        story.State.Write(slot);
        slot.Position = ZERO;
        var loaded = ChaseStoryState.Read(slot);
        Assert.AreEqual(story.State.Tip, loaded.Tip);
        CollectionAssert.AreEqual(story.State.TipHides.ToArray(), loaded.TipHides.ToArray());
        Assert.ThrowsExactly<InvalidDataException>(() => (stage with { Tips = [tip with { HideTicks = ZERO }] }).Begin());
    }

    [TestMethod]
    public void TheCookedStageKeepsItsTipsAndOlderStagesLoadWithout()
    {
        var tip = _Tip(FIRST_KEY, FIRST_AT, FIRST_HIDE);
        using var file = new MemoryStream();
        (ChaseStoryChecks.Stage() with { Tips = [tip] }).Write(file);
        file.Position = ZERO;
        var read = OpeningStage.Read(file).Tips.Single();
        Assert.AreEqual((tip.Key, tip.Text, tip.HideTicks, tip.Trigger.Position), (read.Key, read.Text, read.HideTicks, read.Trigger.Position));
        using var older = new MemoryStream();
        ChaseStoryChecks.Stage().Write(older);
        older.Position = ZERO;
        Assert.IsTrue(OpeningStage.Read(older).Tips.IsEmpty);
    }

    [TestMethod]
    public void TheImporterReadsRoadTipsWithTheirHideDelayAndSkipsGatedOrDistantOnes()
    {
        using var mission = new MemoryStream(Encoding.UTF8.GetBytes(MISSION));
        var tip = CryChaseTipImporter.Read(mission, [_Road()]).Single();
        Assert.AreEqual((FIRST_KEY, FIRST_TEXT, IMPORTED_HIDE), (tip.Key, tip.Text, tip.HideTicks));
        Assert.AreEqual(Vector3.UnitY * FIRST_AT, tip.Trigger.Position);
        const string DELAYED = """<Edge nodeIn="3" nodeOut="1" portIn="in" portOut="Enter" enabled="1"/>""";
        using var broken = new MemoryStream(Encoding.UTF8.GetBytes(MISSION.Replace(DELAYED, string.Empty, StringComparison.Ordinal)));
        Assert.ThrowsExactly<InvalidDataException>(() => CryChaseTipImporter.Read(broken, [_Road()]));
    }

    [TestMethod]
    public void TheStringTableIsKeyedByTheCrcOfTheKey()
    {
        Assert.AreEqual(FIRST_TEXT, LyricStringTable.Id(FIRST_KEY));
        var table = _Table([(FIRST_KEY, USE), (SECOND_KEY, JUMP)]);
        var text = LyricStringTable.Read(table);
        Assert.AreEqual(USE, text[LyricStringTable.Id(FIRST_KEY)]);
        Assert.AreEqual(JUMP, text[LyricStringTable.Id(SECOND_KEY)]);
        Assert.ThrowsExactly<InvalidDataException>(() => LyricStringTable.Read(_Table([(FIRST_KEY, USE), (FIRST_KEY, JUMP)])));
        Assert.ThrowsExactly<InvalidDataException>(() => LyricStringTable.Read(table.AsMemory(ZERO, table.Length - UNIT)));
    }

    private static byte[] _Table((string Key, string Text)[] rows)
    {
        var pool = rows.SelectMany(row => Encoding.BigEndianUnicode.GetBytes(row.Text + char.MinValue)).ToArray();
        var starts = Enumerable.Range(ZERO, rows.Length).Select(i => rows.Take(i).Sum(row => row.Text.Length + ONE)).ToArray();
        var header = new byte[HEADER + rows.Length * WORD * ENTRIES];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)rows.Length);
        Array.ForEach(Enumerable.Range(ZERO, rows.Length).ToArray(), i =>
        {
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(HEADER + i * WORD), Convert.ToUInt32(LyricStringTable.Id(rows[i].Key), HEX));
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(HEADER + (rows.Length + i) * WORD), (uint)starts[i]);
        });
        return [.. header, .. pool];
    }

    private static ChaseTip _Tip(string key, float at, int hide) => new(key, LyricStringTable.Id(key),
        new(Vector3.UnitY * at, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new(-SIDE, -DEPTH, ZERO), new(SIDE, DEPTH, HEIGHT)), hide);

    private static Vector3 _Feet(float y) => new(ZERO, y, FEET);

    private static RoadDefinition _Road()
    {
        var end = Vector3.UnitY * LENGTH;
        return new(ROAD, WIDTH, [new(Vector3.Zero, Vector3.Zero, Vector3.Zero, ZERO), new(end, end, end, ZERO)]);
    }

    private static JsonObject _Json(ChaseStoryState state)
    {
        using var slot = new MemoryStream();
        state.Write(slot);
        return JsonNode.Parse(slot.ToArray())!.AsObject();
    }

    private static string _Name(string property) => JsonNamingPolicy.CamelCase.ConvertName(property);
}
