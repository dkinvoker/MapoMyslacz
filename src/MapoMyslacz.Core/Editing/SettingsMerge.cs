using System.Text.Json.Nodes;

namespace MapoMyslacz.Core.Editing;

/// <summary>
/// Zapis ustawień przy kilku otwartych oknach: każde okno (osobny proces) ma własną kopię ustawień, więc zapis całości
/// cofałby zmiany zrobione w innym oknie. Do pliku trafia tylko to, co zmieniło to okno.
/// </summary>
public static class SettingsMerge
{
    /// <param name="baseline">Ustawienia tego okna z ostatniego odczytu albo zapisu.</param>
    /// <param name="current">Ustawienia tego okna teraz.</param>
    /// <param name="disk">Obecna zawartość pliku (być może zapisana przez inne okno).</param>
    public static JsonObject Merge(JsonObject baseline, JsonObject current, JsonObject disk)
    {
        var result = (JsonObject)disk.DeepClone();
        foreach (var name in baseline.Select(p => p.Key).Union(current.Select(p => p.Key)).ToList())
        {
            var now = current[name];
            if (JsonNode.DeepEquals(baseline[name], now)) continue;
            if (now is null) result.Remove(name); // puste wartości nie są zapisywane
            else result[name] = now.DeepClone();
        }
        return result;
    }
}
