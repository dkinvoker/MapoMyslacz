using MapoMyslacz.Core.Editing;
using System.Text.Json.Nodes;

namespace MapoMyslacz.Tests;

/// <summary>Kolejność prezentacji, wykrywanie zmian pliku poza oknem i łączenie ustawień kilku okien.</summary>
public sealed class PresentationSafetyTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mapo-test-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static Presentation Show(MindMap map, string? startAt = null) => new(new MapIndex(map), startAt);

    // ------------------------------------------------------------------ prezentacja

    [Fact]
    public void Steps_GoDepthFirst_ThenFollowArrows() =>
        Assert.Equal(["root", "a", "free", "b", "b1"], Show(TestData.Tree()).Steps);

    [Fact]
    public void Steps_ReadRightSideTopDown_ThenLeft()
    {
        var map = new MindMap();
        map.Nodes.Add(new Node { Id = "r" });
        map.Nodes.Add(new Node { Id = "left", Parent = "r", X = -200, Y = -50 });
        map.Nodes.Add(new Node { Id = "low", Parent = "r", X = 200, Y = 50 });
        map.Nodes.Add(new Node { Id = "high", Parent = "r", X = 200, Y = -50 });
        Assert.Equal(["r", "high", "low", "left"], Show(map).Steps);
    }

    [Fact]
    public void Steps_StartWithTitle_ThenMainTopic_EvenWhenLooseTilesPointAtIt()
    {
        var map = new MindMap();
        map.Nodes.Add(new Node { Id = "loose", Y = 300 });
        map.Nodes.Add(new Node { Id = "main" });
        map.Nodes.Add(new Node { Id = "child", Parent = "main", X = 200 });
        map.Nodes.Add(new Node { Id = "title", Y = -300, Style = new NodeStyle { Shape = NodeShape.None } });
        map.Links.Add(new Link { Id = "1", From = "loose", To = "main" });
        Assert.Equal(["title", "main", "child", "loose"], Show(map).Steps);
    }

    [Fact]
    public void Steps_SkipCollapsedBranches()
    {
        var map = TestData.Tree();
        map.Get("b").Collapsed = true;
        Assert.Equal(["root", "a", "free", "b"], Show(map).Steps);
    }

    [Fact]
    public void Steps_ArrowLoop_ShowsEveryTileOnce()
    {
        var map = new MindMap();
        foreach (var id in new[] { "x", "y", "z" }) map.Nodes.Add(new Node { Id = id });
        map.Links.Add(new Link { Id = "1", From = "x", To = "y" });
        map.Links.Add(new Link { Id = "2", From = "y", To = "z" });
        map.Links.Add(new Link { Id = "3", From = "z", To = "x" });
        Assert.Equal(["x", "y", "z"], Show(map).Steps);
    }

    [Fact]
    public void Steps_VeryDeepChain_DoesNotOverflow()
    {
        var map = new MindMap();
        for (int i = 0; i < 20_000; i++) map.Nodes.Add(new Node { Id = $"n{i}", Parent = i == 0 ? null : $"n{i - 1}" });
        Assert.Equal(20_000, Show(map).Steps.Count);
    }

    [Fact]
    public void Stepping_StopsAtBothEnds()
    {
        var p = Show(TestData.Tree());
        Assert.False(p.Previous());
        Assert.Equal(["root"], p.Revealed);
        Assert.True(p.Next());
        Assert.Equal(["root", "a"], p.Revealed);
        Assert.True(p.Last());
        Assert.True(p.AtEnd);
        Assert.False(p.Next());
        Assert.True(p.First());
        Assert.Equal("root", p.Current);
    }

    [Fact]
    public void Branches_AreSkippedAndRevisitedWhole()
    {
        var p = Show(TestData.Tree(), startAt: "a");
        Assert.Equal(["root", "a"], p.Revealed);
        Assert.True(p.NextBranch());                 // z „free”, do którego prowadzi strzałka z A
        Assert.Equal("b", p.Current);
        Assert.Contains("free", p.Revealed);
        Assert.True(p.PreviousBranch());
        Assert.Equal("a", p.Current);
        Assert.True(p.PreviousBranch());
        Assert.Equal("root", p.Current);
        Assert.False(p.PreviousBranch());
    }

    [Fact]
    public void EmptyMap_HasNothingToShow()
    {
        var p = Show(new MindMap());
        Assert.Null(p.Current);
        Assert.False(p.Next() || p.Previous() || p.NextBranch() || p.PreviousBranch() || p.First() || p.Last());
    }

    // ------------------------------------------------------------------ plik zmieniony poza oknem

    private string SavedMap()
    {
        var path = Path.Combine(_dir, "mapa.mapo");
        MapSerializer.Save(TestData.Tree(), path);
        return path;
    }

    [Fact]
    public void ChangedOnDisk_SeesSaveFromOtherWindow_AndForgetsAfterOwnSave()
    {
        var path = SavedMap();
        var mine = MapDocument.Open(path);
        var other = MapDocument.Open(path);
        Assert.False(mine.ChangedOnDisk);

        other.Sheets[0].Edit(m => m.Get("a").Text = "Zmiana z drugiego okna");
        other.Save(path, _ => null);
        Assert.True(mine.ChangedOnDisk);
        Assert.False(other.ChangedOnDisk);

        mine.Save(path, _ => null);
        Assert.False(mine.ChangedOnDisk);
        Assert.True(other.ChangedOnDisk);
    }

    [Fact]
    public void ChangedOnDisk_IgnoresNewDateAndMissingFile()
    {
        var path = SavedMap();
        var doc = MapDocument.Open(path);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(1)); // np. synchronizacja z chmurą
        Assert.False(doc.ChangedOnDisk);
        File.Delete(path);
        Assert.False(doc.ChangedOnDisk);
        Assert.False(new MapDocument().ChangedOnDisk);
    }

    // ------------------------------------------------------------------ ustawienia kilku okien

    private static JsonObject Json(string s) => JsonNode.Parse(s)!.AsObject();

    [Fact]
    public void SettingsMerge_KeepsChangesOfBothWindows()
    {
        var merged = SettingsMerge.Merge(
            baseline: Json("""{ "Grid": false, "Minutes": 1, "Skipped": "v1", "Styles": [] }"""),
            current: Json("""{ "Grid": true, "Minutes": 1, "Styles": [] }"""),
            disk: Json("""{ "Grid": false, "Minutes": 5, "Skipped": "v1", "Styles": [ { "Name": "Las" } ] }"""));
        Assert.True(JsonNode.DeepEquals(Json("""{ "Grid": true, "Minutes": 5, "Styles": [ { "Name": "Las" } ] }"""), merged));
    }
}
