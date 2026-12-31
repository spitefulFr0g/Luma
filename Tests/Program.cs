using System.Net;
using System.Text;
using Luma;

static void Check(bool ok, string name)
{
    if (!ok) throw new Exception("Failed: " + name);
    Console.WriteLine("Passed: " + name);
}

var bing = """{"images":[{"startdate":"20250102","urlbase":"/th?id=OHR.Trip_US","copyright":"Somewhere (© Artist)","title":"Trip"}]}""";
var backup = """[{"date":"2025-01-01","title":"A"},{"date":"2025-01-02","title":"Somewhere","caption":"Trip","copyright":"© Artist","url":"https://example.invalid/ignored"}]""";
var photo = WallpaperFeed.Parse(Encoding.UTF8.GetBytes(bing), false).Single();
Check(photo.Credit == "© Artist" && photo.Location == "Somewhere", "Bing attribution");
var jpeg = new byte[600];
jpeg[0] = jpeg[2] = jpeg[^2] = 255;
jpeg[1] = 216;
jpeg[^1] = 217;
var handler = new FakeHandler(uri => uri.Host switch
{
    "www.bing.com" when uri.AbsolutePath == "/th" => new StringContent("Blocked by firewall"),
    "raw.githubusercontent.com" => new StringContent(backup),
    "bing.npanuhin.me" when uri.AbsolutePath == "/US/en/2025-01-02.jpg" => new ByteArrayContent(jpeg),
    _ => null
});
using var http = new HttpClient(handler);
var feed = new WallpaperFeed(http);
var list = await feed.LatestAsync();
Check(list.Length == 2 && list[0].Date == photo.Date && list[0].BingId == null, "blocked Bing feed");
Check((await feed.DownloadAsync(list[0])).Archive, "archive image without Bing");
Check((await feed.DownloadAsync(photo)).Archive, "blocked individual image returning HTML");
Check((await feed.DownloadAsync(photo, true)).Archive, "blocked thumbnail");

string root = Path.Combine(Path.GetTempPath(), $"Luma.Tests-{Guid.NewGuid():N}");
try
{
    var library = new Library { Folder = root, KeepDays = 7, Photos = list };
    Check(library.ShouldApply, "first launch");
    library.LastDaily = list[0].Date;
    Check(!library.ShouldApply && !library.Accept([list[1]]), "no same-day reset or stale rollback");
    library.Daily = false;
    library.Accept([photo with { Date = "2025-01-03" }]);
    Check(!library.ShouldApply, "updates paused");
    library.Daily = true;
    Check(library.ShouldApply, "new day");
    var now = DateTimeOffset.UtcNow;
    Download Add(int age) => library.Store(photo, new(jpeg, false), now.AddDays(-age));
    var old = Add(7);
    var changed = Add(10);
    var current = Add(20);
    var active = Add(22);
    var fresh = Add(6);
    var unrelated = Path.Combine(root, "Luma-2021-01-01.jpg");
    File.WriteAllText(unrelated, "user");
    File.WriteAllText(changed.Path, "edited");
    library.AppliedPath = current.Path;
    string settings = Path.Combine(root, "settings.json");
    library.Save(settings);
    library = Library.Load(settings);
    library.Prune(now, active.Path);
    Check(!File.Exists(old.Path) && File.Exists(fresh.Path), "age threshold and persistence");
    Check(File.Exists(current.Path) && File.Exists(active.Path), "protect current wallpapers");
    Check(File.ReadAllText(unrelated) == "user" && File.ReadAllText(changed.Path) == "edited", "protect other files");
    library.KeepDays = 0;
    library.Prune(now.AddDays(90), null);
    Check(File.Exists(fresh.Path), "forever mode");
}
finally { if (Directory.Exists(root)) Directory.Delete(root, true); }

var morning = new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.FromHours(-5));
var plan = new Schedule { Mode = "time" };
Check(plan.Due(morning.AddHours(-2)), "launch before scheduled time");
plan.Checked(morning.AddHours(-2));
Check(!plan.Due(morning.AddMinutes(-1)) && plan.Due(morning), "custom local time");
plan.Checked(morning);
Check(!plan.Due(morning.AddHours(1)) && plan.Due(morning.AddDays(1).AddHours(2)), "once per day and catch-up");
var midnight = morning.AddHours(16);
Check(plan.Due(midnight), "local midnight");
plan.Checked(midnight);
Check(!plan.Due(midnight.AddMinutes(1)) && plan.Due(midnight.AddHours(8)), "new day plus scheduled time");
var yesterday = morning.AddDays(-1).AddHours(13);
plan.Checked(yesterday);
Check(plan.Due(morning.AddHours(-1)), "overnight resume before 8 AM");
plan.Checked(morning.AddHours(-1));
Check(!plan.Due(morning.AddMinutes(-5)) && plan.Due(morning), "keep the 8 AM check after early resume");
Check(plan.Due(morning.AddHours(1)), "catch up on a missed same-day check");
plan.Checked(yesterday);
Check(plan.Due(morning.AddHours(1)), "overnight resume at 9 AM");
plan.Checked(morning.AddHours(1));
Check(!plan.Due(morning.AddHours(1).AddSeconds(1)) && !plan.Due(morning.AddHours(12)),
    "late resume also satisfies scheduled run without a duplicate");
plan.Mode = "six";
plan.Checked(morning);
Check(!plan.Due(morning.AddHours(5)) && plan.Due(morning.AddHours(6)), "six-hour interval");

plan.Checked(midnight.AddMinutes(-1));
Check(plan.Due(midnight), "midnight overrides interval");
var restart = System.Text.Json.JsonSerializer.Deserialize<Schedule>(System.Text.Json.JsonSerializer.Serialize(plan))!;
Check(restart.Due(midnight.AddMinutes(-1)), "same-day restart");

if (args.Contains("--live"))
{
    foreach (bool block in new[] { false, true })
    {
        using var live = new HttpClient(new LiveHandler(block));
        var service = new WallpaperFeed(live);
        var photos = await service.LatestAsync();
        var full = await service.DownloadAsync(photos[0]);
        var thumb = await service.DownloadAsync(photos[0], true);
        Check(photos.Length == 8 && (photos[0].BingId == null) == block && full.Archive == block &&
            full.Bytes.Length > 50000 && thumb.Bytes.Length > 1000,
            $"live {photos[0].Date} (Bing blocked: {block}), {full.Bytes.Length} bytes");
    }
}

sealed class FakeHandler(Func<Uri, HttpContent?> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var body = respond(request.RequestUri!);
        return Task.FromResult(new HttpResponseMessage(body == null ? HttpStatusCode.Forbidden : HttpStatusCode.OK)
            { Content = body });
    }
}

sealed class LiveHandler(bool block) : DelegatingHandler(new HttpClientHandler())
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
        block && request.RequestUri!.Host == "www.bing.com"
            ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden))
            : base.SendAsync(request, token);
}
