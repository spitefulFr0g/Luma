using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Luma;

public record Photo(string Date, string Title, string Location, string Credit, string? BingId)
{
    public string ArchiveUrl => $"https://bing.npanuhin.me/US/en/{Date}.jpg";
}

public record Picture(byte[] Bytes, bool Archive);

public sealed class WallpaperFeed(HttpClient client)
{
    const string Bing = "https://www.bing.com/HPImageArchive.aspx?format=js&idx=0&n=8&mkt=en-US";
    const string Archive = "https://raw.githubusercontent.com/npanuhin/Bing-Wallpaper-Archive/master/api/US/en.json";
    const int Megabyte = 1024 * 1024;

    static string Field(JsonElement row, string key) =>
        row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!.Trim() : "";

    static bool ValidId(string? id) => id != null && Regex.IsMatch(id, @"^OHR\.[a-zA-Z0-9_.-]{1,160}$");
    public static bool ValidDate(string date) =>
        DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    public static Photo[] Parse(byte[] bytes, bool archive)
    {
        using var doc = JsonDocument.Parse(bytes);
        var rows = archive ? doc.RootElement : doc.RootElement.GetProperty("images");
        var photos = new List<Photo>();
        foreach (var row in rows.EnumerateArray())
        {
            if (archive)
            {
                string day = Field(row, "date");
                if (!ValidDate(day)) continue;
                photos.Add(new(day, Field(row, "caption"), Field(row, "title"), Field(row, "copyright"), null));
            }
            else
            {
                if (!DateOnly.TryParseExact(Field(row, "startdate"), "yyyyMMdd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) continue;
                string id = Field(row, "urlbase").Replace("/th?id=", "");
                if (!ValidId(id)) continue;
                string text = Field(row, "copyright");
                int split = text.LastIndexOf("(©", StringComparison.Ordinal);
                string place = split < 0 ? text : text[..split].Trim();
                string credit = split < 0 ? "" : text[(split + 1)..].TrimEnd(')');
                photos.Add(new(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Field(row, "title"), place, credit, id));
            }
        }
        if (photos.Count == 0) throw new InvalidDataException("No wallpapers in feed.");
        return photos.OrderByDescending(p => p.Date, StringComparer.Ordinal).DistinctBy(p => p.Date).Take(8).ToArray();
    }

    public async Task<Photo[]> LatestAsync(CancellationToken token = default)
    {
        try { return Parse(await GetAsync(Bing, Megabyte, 8, token), false); }
        catch (Exception e) when (Recoverable(e, token))
        {
            return Parse(await GetAsync(Archive, 16 * Megabyte, 25, token), true);
        }
    }

    static bool Recoverable(Exception e, CancellationToken token) =>
        !token.IsCancellationRequested && e is HttpRequestException or IOException or InvalidDataException
            or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException;

    public async Task<Picture> DownloadAsync(Photo photo, bool thumbnail = false, CancellationToken token = default)
    {
        if (!ValidDate(photo.Date)) throw new InvalidDataException();
        if (ValidId(photo.BingId))
        {
            string[] sizes = thumbnail ? ["400x240"] : ["UHD", "1920x1080"];
            foreach (string size in sizes)
            {
                try
                {
                    var data = await JpegAsync($"https://www.bing.com/th?id={photo.BingId}_{size}.jpg", 12, token);
                    return new(data, false);
                }
                catch (HttpRequestException e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound) { }
                catch (Exception e) when (Recoverable(e, token)) { break; }
            }
        }
        return new(await JpegAsync(photo.ArchiveUrl, 25, token), true);
    }

    async Task<byte[]> JpegAsync(string url, int seconds, CancellationToken token)
    {
        var data = await GetAsync(url, 24 * Megabyte, seconds, token);
        if (data.Length < 512 || data[0] != 255 || data[1] != 216 || data[2] != 255 ||
            data[^2] != 255 || data[^1] != 217) throw new InvalidDataException("Invalid JPEG.");
        return data;
    }

    async Task<byte[]> GetAsync(string url, int limit, int seconds, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException();
        await using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(buffer, timeout.Token)) > 0)
        {
            if (output.Length + read > limit) throw new InvalidDataException();
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }
}
