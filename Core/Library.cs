using System.Security.Cryptography;
using System.Text.Json;

namespace Luma;

public record Download(string Path, string Date, string Digest, DateTimeOffset SavedAt, bool Archive);

public sealed class Library
{
    public string Folder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Luma");
    public Schedule Schedule { get; init; } = new();
    public bool Daily { get; set; } = true;
    public int KeepDays { get; set; } = 30;
    public string? LastDaily { get; set; }
    public string? AppliedPath { get; set; }
    public List<Download> Downloads { get; init; } = [];
    public Photo[] Photos { get; set; } = [];

    public bool ShouldApply => Daily && Photos.Length > 0 &&
        string.CompareOrdinal(Photos[0].Date, LastDaily) > 0;

    public bool Accept(Photo[] incoming)
    {
        if (Photos.Length > 0 && string.CompareOrdinal(Photos[0].Date, incoming[0].Date) > 0)
            return false; // A lagging archive must never roll the desktop back.
        Photos = incoming;
        return true;
    }

    public static Library Load(string path)
    {
        if (!File.Exists(path)) return new();
        try { return JsonSerializer.Deserialize<Library>(File.ReadAllBytes(path)) ?? new(); }
        catch (JsonException)
        {
            File.Move(path, path + $".{Guid.NewGuid():N}.broken");
            return new();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path + ".tmp", JsonSerializer.SerializeToUtf8Bytes(this));
        File.Move(path + ".tmp", path, true);
    }

    static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    static string Digest(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

    public Download Store(Photo photo, Picture picture, DateTimeOffset now)
    {
        if (!WallpaperFeed.ValidDate(photo.Date)) throw new InvalidDataException();
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, $"Luma-{photo.Date}.jpg");
        if (File.Exists(path))
            path = Path.Combine(Folder, $"Luma-{photo.Date}-{Guid.NewGuid():N}.jpg");
        string temp = path + ".part";
        using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            stream.Write(picture.Bytes);
        File.Move(temp, path);
        var file = new Download(path, photo.Date, Digest(picture.Bytes), now, picture.Archive);
        Downloads.Add(file);
        return file;
    }

    public Download? Find(Photo photo) => Downloads.LastOrDefault(d =>
        d.Date == photo.Date && Same(Path.GetDirectoryName(d.Path), Folder) && File.Exists(d.Path));

    public static byte[]? Read(Download file)
    {
        var bytes = File.ReadAllBytes(file.Path);
        return Digest(bytes) == file.Digest ? bytes : null;
    }

    public void Prune(DateTimeOffset now, string? desktopPath)
    {
        if (KeepDays <= 0) return;
        foreach (var file in Downloads.ToArray())
        {
            if (now - file.SavedAt < TimeSpan.FromDays(KeepDays) ||
                Same(file.Path, AppliedPath) || Same(file.Path, desktopPath) ||
                !Same(Path.GetDirectoryName(file.Path), Folder) ||
                !Path.GetFileName(file.Path).StartsWith("Luma-", StringComparison.Ordinal) ||
                !file.Path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                if (File.Exists(file.Path) && Read(file) != null) File.Delete(file.Path);
                Downloads.Remove(file);
            }
            catch (IOException) { } // Locked files are retried on the next refresh.
            catch (UnauthorizedAccessException) { }
        }
    }
}
