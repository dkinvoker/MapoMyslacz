using FlaUI.Core.WindowsAPI;

namespace MapoMyslacz.UiTests;

/// <summary>Wersja 1.5: prezentacja (F5) i ostrzeżenie przy zapisie pliku zmienionego poza oknem.</summary>
[Collection("UI")]
public sealed class PresentationSafetyUiTests
{
    // kolejność prezentacji: Korzeń → Alfa → Beta → Gamma (prowadzi do niej strzałka z Bety)
    private const string Story = """
        { "format": "MapoMyslacz", "title": "Test interfejsu", "view": { "x": 0, "y": 0, "zoom": 1 },
          "nodes": [
            { "id": "root", "text": "Korzen", "x": 0, "y": 0 },
            { "id": "alfa", "text": "Alfa", "x": 260, "y": 0, "parent": "root", "note": "Sekret prowadzacego" },
            { "id": "beta", "text": "Beta", "x": 260, "y": 110, "parent": "root" },
            { "id": "gamma", "text": "Gamma", "x": -280, "y": 200 } ],
          "links": [ { "id": "l1", "from": "beta", "to": "gamma" } ] }
        """;

    [UiFact]
    public void F5_StepsThroughMap_WithoutChangingIt_AndRestoresWindow()
    {
        using var app = new AppSession(Story);
        app.Click(260, 110); // Beta
        var window = app.Window.BoundingRectangle;

        app.Press(VirtualKeyShort.F5);
        Thread.Sleep(1200);
        Assert.Equal("1 / 4", app.TextOf("PresentCounter"));
        Assert.True(app.Window.BoundingRectangle.Width > window.Width);
        app.Press(VirtualKeyShort.RIGHT);
        Assert.Equal("2 / 4", app.TextOf("PresentCounter"));
        app.Press(VirtualKeyShort.KEY_N);
        Assert.Equal("Sekret prowadzacego", app.TextOf("PresentNote"));
        app.Click(0, 0); // klik — dalej
        Assert.Equal("3 / 4", app.TextOf("PresentCounter"));

        // pisanie, usuwanie i skróty nie mogą zmienić mapy
        app.Type("xyz");
        app.Press(VirtualKeyShort.DELETE);
        app.Press(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_T);
        app.Press(VirtualKeyShort.ESCAPE);
        Thread.Sleep(800);
        Assert.Equal(window, app.Window.BoundingRectangle);

        app.Press(VirtualKeyShort.SHIFT, VirtualKeyShort.F5); // od zaznaczonej Bety
        Thread.Sleep(1200);
        Assert.Equal("3 / 4", app.TextOf("PresentCounter"));
        app.Press(VirtualKeyShort.ESCAPE);
        Thread.Sleep(800);

        app.Click(260, 0); // widok wrócił na miejsce: w tym punkcie znowu jest Alfa
        app.Press(VirtualKeyShort.DELETE);
        var map = app.SaveAndRead();
        Assert.Null(map.Sheets);
        Assert.Equal(["root", "beta", "gamma"], map.Nodes.Select(n => n.Id));
        Assert.Equal((0d, 0d, 1d), (map.View!.X, map.View.Y, map.View.Zoom));
    }

    [UiFact]
    public void Save_WhenFileChangedElsewhere_AsksBeforeOverwriting()
    {
        using var app = new AppSession(Story);
        app.Click(260, 0);
        app.Press(VirtualKeyShort.DELETE);
        var other = Story.Replace("Gamma", "Zmiana z drugiego okna");
        File.WriteAllText(app.MapPath, other);

        app.Press(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_S);
        Thread.Sleep(800);
        app.Press(VirtualKeyShort.ESCAPE); // „Anuluj”
        Thread.Sleep(500);
        Assert.Equal(other, File.ReadAllText(app.MapPath));

        app.Press(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_S);
        Thread.Sleep(800);
        app.ClickElement("SecondaryButton"); // „Nadpisz”
        Thread.Sleep(800);
        Assert.DoesNotContain(MapSerializer.Load(app.MapPath).Nodes, n => n.Id == "alfa");
        // nadpisana wersja jest w historii
        var history = Path.Combine(Path.GetDirectoryName(app.MapPath)!, "dane", "history");
        Assert.Contains(Directory.EnumerateFiles(history, "*.mapo", SearchOption.AllDirectories), f => File.ReadAllText(f) == other);
    }

    [UiFact]
    public void Settings_ChangedByOtherWindow_SurviveSave()
    {
        using var app = new AppSession(Story);
        var path = Path.Combine(Path.GetDirectoryName(app.MapPath)!, "dane", "settings.json");
        File.WriteAllText(path, """{ "CheckForUpdates": false, "AutoSaveMinutes": 5, "RecentFiles": [ "C:\\inna.mapo" ] }""");
        app.Click(260, 0);
        app.Press(VirtualKeyShort.DELETE);
        app.SaveAndRead(); // zapis dopisuje mapę do ostatnio otwieranych
        var saved = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
        Assert.Equal(5, (int)saved["AutoSaveMinutes"]!);
        Assert.Equal([app.MapPath, "C:\\inna.mapo"], saved["RecentFiles"]!.AsArray().Select(n => (string)n!));
    }
}
