using System.Security.Cryptography;

namespace MapoMyslacz.Core.Editing;

/// <summary>
/// Odcisk pliku z chwili odczytu albo zapisu — pozwala zauważyć, że ktoś inny (drugie okno, inny komputer przez
/// folder w chmurze) zmienił go w międzyczasie. Sama nowa data to za mało: programy synchronizujące potrafią ją
/// zmienić bez zmiany treści, więc rozstrzyga skrót zawartości.
/// </summary>
public sealed record FileStamp(long Length, DateTime WriteTimeUtc, string Hash)
{
    /// <summary>Odcisk obecnej zawartości (null — pliku nie ma albo nie da się go odczytać).</summary>
    public static FileStamp? Of(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            var time = info.LastWriteTimeUtc;
            var bytes = File.ReadAllBytes(path);
            return new FileStamp(bytes.Length, time, Convert.ToHexString(SHA256.HashData(bytes)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Czy plik ma teraz inną treść. Brak pliku to nie zmiana — zapis po prostu utworzy go na nowo.</summary>
    public bool IsOutdated(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || (info.Length == Length && info.LastWriteTimeUtc == WriteTimeUtc)) return false;
        return Of(path) is { } now && now.Hash != Hash;
    }
}
