using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using MapoMyslacz.Core.Editing;

namespace MapoMyslacz.Services;

/// <summary>Ustawienia użytkownika w %LOCALAPPDATA%\MapoMyslacz\settings.json.</summary>
public sealed class AppSettings
{
    /// <summary>Sprawdzaj przy starcie (najwyżej raz dziennie), czy na GitHubie jest nowa wersja.</summary>
    public bool CheckForUpdates { get; set; } = true;
    public DateTime? LastUpdateCheck { get; set; }

    /// <summary>Wersja, o której użytkownik powiedział „pomiń” — nie przypominamy o niej.</summary>
    public string? SkippedVersion { get; set; }

    /// <summary>Ostatnio otwierane mapy (najnowsza pierwsza).</summary>
    public List<string> RecentFiles { get; set; } = [];

    /// <summary>Panel właściwości po prawej stronie.</summary>
    public bool ShowProperties { get; set; } = true;

    /// <summary>Minimapa w rogu płótna (gdy mapa nie mieści się w oknie).</summary>
    public bool ShowMinimap { get; set; } = true;

    /// <summary>Delikatna siatka kropek na płótnie.</summary>
    public bool ShowGrid { get; set; }

    /// <summary>
    /// Nowe kafelki z Tab, Enter i kółka „+” łączone strzałką zamiast gałęzi drzewa (swobodne kafelki ze strzałką,
    /// którą można wyginać i podpisywać).
    /// </summary>
    public bool ChildrenAsArrows { get; set; }

    /// <summary>Przyciąganie przeciąganego kafelka do krawędzi i środków sąsiadów (linie pomocnicze).</summary>
    public bool SnapToNeighbors { get; set; } = true;

    /// <summary>Przyciąganie środka kafelka do kropek siatki, gdy siatka jest widoczna.</summary>
    public bool SnapToGrid { get; set; } = true;

    /// <summary>Co ile minut niezapisane zmiany trafiają do autozapisu.</summary>
    public int AutoSaveMinutes { get; set; } = 1;

    /// <summary>Motyw nowych map (id z MapThemes; brak — domyślny).</summary>
    public string? NewMapTheme { get; set; }

    /// <summary>Własne gotowe style („Zapisz styl zaznaczonego kafelka”) — dostępne we wszystkich mapach.</summary>
    public List<CustomStyle> CustomStyles { get; set; } = [];

    /// <summary>Ostatnie ustawienia druku/PDF (zapamiętywane między uruchomieniami).</summary>
    public Core.Export.PrintOptions Print { get; set; } = new();

    public int WindowWidth { get; set; }
    public int WindowHeight { get; set; }
    public bool WindowMaximized { get; set; }

    public void AddRecent(string path)
    {
        ReloadLists();
        RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, path);
        if (RecentFiles.Count > 12) RecentFiles.RemoveRange(12, RecentFiles.Count - 12);
        Save();
    }

    // ------------------------------------------------------------------ zapis

    private static string FilePath => Path.Combine(AppInfo.DataFolder, "settings.json");

    private static AppSettings? _current;

    public static AppSettings Current => _current ??= Load();

    /// <summary>Stan z ostatniego odczytu albo zapisu — po nim widać, co zmieniło to okno.</summary>
    private JsonObject _baseline = [];

    private JsonObject ToJson() => JsonSerializer.SerializeToNode(this, SettingsJson.Default.AppSettings)!.AsObject();

    private static AppSettings? Read()
    {
        if (!File.Exists(FilePath)) return null;
        return JsonSerializer.Deserialize(File.ReadAllText(FilePath), SettingsJson.Default.AppSettings);
    }

    private static AppSettings Load()
    {
        AppSettings? s = null;
        try
        {
            s = Read();
        }
        catch (JsonException)
        {
            // uszkodzony plik — zaczynamy od domyślnych, ale zostaje kopia (są w nim np. własne style)
            try { File.Copy(FilePath, FilePath + ".uszkodzony", overwrite: true); } catch { }
        }
        catch
        {
            // brak dostępu — domyślne
        }
        s ??= new AppSettings();
        s._baseline = s.ToJson();
        return s;
    }

    /// <summary>
    /// Świeże listy (ostatnie mapy, własne style) z pliku — mogło je zmienić inne okno programu. Wołane przed zmianą
    /// listy, bo do pliku trafia ona w całości.
    /// </summary>
    public void ReloadLists()
    {
        try
        {
            if (Read() is not { } disk) return;
            RecentFiles = disk.RecentFiles;
            CustomStyles = disk.CustomStyles;
            var now = ToJson();
            foreach (var list in new[] { nameof(RecentFiles), nameof(CustomStyles) }) _baseline[list] = now[list]?.DeepClone();
        }
        catch
        {
            // zostają listy z pamięci
        }
    }

    /// <summary>Zapisuje to, co zmieniło to okno — zmiany z innych okien programu zostają (<see cref="SettingsMerge"/>).</summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppInfo.DataFolder);
            using var mutex = new Mutex(false, "MapoMyslacz.settings");
            bool owned = false;
            try
            {
                try { owned = mutex.WaitOne(1000); }
                catch (AbandonedMutexException) { owned = true; }

                var current = ToJson();
                AppSettings? disk = null;
                try { disk = Read(); } catch (JsonException) { }
                var merged = disk is null ? current : SettingsMerge.Merge(_baseline, current, disk.ToJson());
                // przez plik tymczasowy — przerwany zapis nie niszczy ustawień
                var temp = $"{FilePath}.{Environment.ProcessId}.tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(merged.Deserialize(SettingsJson.Default.AppSettings)!, SettingsJson.Default.AppSettings));
                File.Move(temp, FilePath, overwrite: true);
                _baseline = current;
            }
            finally
            {
                if (owned) mutex.ReleaseMutex();
            }
        }
        catch
        {
            // brak zapisu ustawień nie może zablokować pracy
        }
    }
}

/// <summary>Własny gotowy styl kafelka.</summary>
public sealed class CustomStyle
{
    public string Name { get; set; } = "";
    public Core.Model.NodeStyle Style { get; set; } = new();
}

[JsonSourceGenerationOptions(WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AppSettings))]
internal partial class SettingsJson : JsonSerializerContext
{
}
