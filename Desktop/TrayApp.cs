using System.Diagnostics;
using System.Globalization;

namespace Luma;

internal sealed class TrayApp : ApplicationContext
{
    static readonly string Root = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Luma");
    static readonly string Settings = Path.Combine(Root, "settings.json");
    readonly Library library = Library.Load(Settings);
    readonly HttpClient http = new();
    readonly WallpaperFeed feed;
    readonly NotifyIcon tray;
    readonly ContextMenuStrip menu = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1000 };
    readonly EventWaitHandle reopen = new(false, EventResetMode.AutoReset, @"Local\Luma.Show");
    readonly SemaphoreSlim previewSlots = new(3);
    readonly Dictionary<Photo, Task<Picture>> pending = [];
    Panel? panel;
    bool busy, offline, openSettings, customPending, firstTick = true;
    DateTimeOffset nextCleanup;
    DateTimeOffset retryAt;
    string? error;
    (Photo Photo, Picture Picture)? cached;

    public TrayApp(bool startHidden)
    {
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"Luma/{typeof(TrayApp).Assembly.GetName().Version!.ToString(3)}");
        feed = new(http);
        menu.Items.Add("Open Luma");
        using var icons = typeof(TrayApp).Assembly.GetManifestResourceStream("Luma.luma.ico")!;
        tray = new NotifyIcon
        {
            Icon = new Icon(icons, SystemInformation.SmallIconSize),
            Text = "Luma • Bing daily wallpaper",
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowPanel(); };
        menu.Opening += (_, args) => { BuildMenu(); args.Cancel = false; };
        timer.Tick += (_, _) =>
        {
            if (reopen.WaitOne(0) || (firstTick && !startHidden)) ShowPanel();
            firstTick = false;
            var now = DateTimeOffset.Now;
            if (!busy && library.Daily && now >= retryAt && library.Schedule.Due(now))
                Run(Refresh);
            else if (!busy && now >= nextCleanup)
            {
                nextCleanup = now.AddHours(6);
                if (library.KeepDays > 0 && library.Downloads.Count > 0)
                    Run(() => { library.Prune(now, Windows.Current); return Task.CompletedTask; });
            }
        };
        timer.Start();
    }

    string TimeLabel => library.Schedule.LocalTime.ToString("HH:mm", CultureInfo.InvariantCulture);
    string CurrentDate
    {
        get
        {
            var active = Windows.Current;
            return library.Downloads.LastOrDefault(d =>
                string.Equals(d.Path, active, StringComparison.OrdinalIgnoreCase))?.Date ?? "";
        }
    }
    string ScheduleLabel => !library.Daily ? "Manual only" : library.Schedule.Mode switch
    {
        "time" => "Daily at " + TimeLabel, "six" => "Every 6 hours", _ => "Every hour"
    };
    static string Retention(int days) => days switch { 0 => "Forever", 1 => "1 day", _ => days + " days" };

    void BuildMenu()
    {
        while (menu.Items.Count > 0)
        {
            var item = menu.Items[0];
            menu.Items.RemoveAt(0);
            item.Dispose();
        }
        void Add(string title, Action click, bool enabled = true) =>
            menu.Items.Add(title, null, (_, _) => click()).Enabled = enabled;
        void Group(string name, IEnumerable<(string Text, string Value, bool Active)> options)
        {
            var group = new ToolStripMenuItem(name);
            foreach (var option in options)
                group.DropDownItems.Add(new ToolStripMenuItem(option.Text, null,
                    (_, _) => Handle(option.Value)) { Checked = option.Active });
            group.Enabled = !busy;
            menu.Items.Add(group);
        }
        Add("Open Luma", () => ShowPanel());
        Add("Set latest wallpaper", () => Run(() => Refresh(true)), !busy);
        Add("Previous wallpaper", () => Step(1), !busy && library.Photos.Length > 1);
        Add("Next wallpaper", () => Step(-1), !busy && library.Photos.Length > 1);
        menu.Items.Add(new ToolStripSeparator());
        Group("Schedule", [
            ("Every hour", "schedule:hourly", ScheduleLabel == "Every hour"),
            ("Every 6 hours", "schedule:six", ScheduleLabel == "Every 6 hours"),
            ($"Daily at {TimeLabel}…", "custom", library.Daily && library.Schedule.Mode == "time"),
            ("Manual only", "schedule:manual", !library.Daily)]);
        Group("Keep wallpapers", new[] { 1, 7, 14, 30, 90, 0 }.Select(days =>
            (Retention(days), "keep:" + days, library.KeepDays == days)));
        Add("Choose download folder…", () => Handle("browse"), !busy);
        Add("Open download folder", () => Handle("folder"));
        Add("Settings", () => ShowPanel(true));
        menu.Items.Add(new ToolStripSeparator());
        Add("Quit Luma", ExitThread);
    }

    void Step(int offset)
    {
        var photos = library.Photos;
        int index = Math.Max(0, Array.FindIndex(photos, p => p.Date == CurrentDate));
        var next = photos[(index + offset + photos.Length) % photos.Length];
        Run(() => Apply(next));
        panel?.Send(new { select = next.Date });
    }

    void ShowPanel(bool settings = false, bool custom = false)
    {
        openSettings = settings;
        customPending = custom;
        if (panel == null)
        {
            panel = new Panel(Root);
            panel.Command += Handle;
            panel.FormClosed += (_, _) => panel = null;
            panel.Show();
        }
        panel.Activate();
        UpdatePanel();
        if (panel.Ready) CompleteOpen();
        if (library.Photos.Length == 0 && !busy && (!library.Daily || !library.Schedule.Due(DateTimeOffset.Now)))
            Run(() => Refresh(previewOnly: true));
    }

    void CompleteOpen()
    {
        openSettings = false;
        if (customPending) panel?.Send(new { custom = true });
        customPending = false;
    }

    void UpdatePanel()
    {
        panel?.Send(new
        {
            state = new
            {
                library.Photos, library.Folder, library.KeepDays, library.Daily,
                mode = library.Schedule.Mode, time = TimeLabel, schedule = ScheduleLabel,
                startup = Windows.Startup, current = CurrentDate, busy, error, offline,
                settings = openSettings, today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                archive = library.Downloads.Any(d => d.Path == library.AppliedPath && d.Archive)
            }
        });
    }

    void Handle(string command)
    {
        var parts = command.Split(':', 2);
        string value = parts.Length > 1 ? parts[1] : "";
        var photo = library.Photos.FirstOrDefault(p => p.Date == value);
        switch (parts[0])
        {
            case "ready": UpdatePanel(); CompleteOpen(); return;
            case "close": panel?.Close(); return;
            case "custom": ShowPanel(true, true); return;
            case "thumb" or "preview":
                if (photo != null && panel != null) Preview(panel, photo, parts[0] == "thumb");
                return;
        }
        Run(async () =>
        {
            switch (parts[0])
            {
                case "apply" when photo != null: await Apply(photo); break;
                case "refresh": await Refresh(previewOnly: true); break;
                case "keep" when int.TryParse(value, out var days) && days is 0 or 1 or 7 or 14 or 30 or 90:
                    library.KeepDays = days;
                    library.Prune(DateTimeOffset.UtcNow, Windows.Current);
                    break;
                case "daily": library.Daily = !library.Daily; break;
                case "schedule" when value is "hourly" or "six" or "manual":
                    library.Daily = value != "manual";
                    if (library.Daily) library.Schedule.Mode = value;
                    break;
                case "time" when TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var time):
                    library.Schedule.LocalTime = time;
                    library.Schedule.Mode = "time";
                    library.Daily = true;
                    break;
                case "startup": Windows.Startup = !Windows.Startup; break;
                case "folder":
                    Directory.CreateDirectory(library.Folder);
                    Process.Start(new ProcessStartInfo(library.Folder) { UseShellExecute = true });
                    break;
                case "browse":
                    using (var picker = new FolderBrowserDialog { InitialDirectory = library.Folder,
                        Description = "Choose where Luma saves new wallpapers", UseDescriptionForTitle = true })
                    {
                        if (picker.ShowDialog(panel) == DialogResult.OK)
                            library.Folder = picker.SelectedPath;
                    }
                    break;
            }
        });
    }

    async void Run(Func<Task> operation)
    {
        if (busy) return;
        busy = true;
        error = null;
        UpdatePanel();
        try
        {
            await operation();
            library.Save(Settings);
        }
        catch (Exception ex)
        {
            retryAt = DateTimeOffset.Now.AddMinutes(15);
            error = ex switch
            {
                HttpRequestException or OperationCanceledException or InvalidDataException =>
                    "Couldn’t load the wallpaper. Check your connection and retry.",
                UnauthorizedAccessException or IOException => "Can’t save files. Choose a writable folder.",
                _ => ex.Message
            };
            if (panel == null)
                tray.ShowBalloonTip(5000, "Luma", error, ToolTipIcon.Warning);
        }
        finally { busy = false; UpdatePanel(); }
    }

    Task Refresh() => Refresh(false);
    async Task Refresh(bool force = false, bool previewOnly = false)
    {
        nextCleanup = DateTimeOffset.Now.AddHours(6);
        library.Prune(DateTimeOffset.UtcNow, Windows.Current);
        try { offline = !library.Accept(await feed.LatestAsync()); }
        catch { offline = true; throw; }
        if (offline) throw new InvalidDataException();
        UpdatePanel();
        if (!previewOnly)
        {
            if (force || library.ShouldApply) await Apply(library.Photos[0]);
            library.Schedule.Checked(DateTimeOffset.Now);
        }
        retryAt = default;
    }

    async Task Apply(Photo photo)
    {
        var image = await FullImage(photo);
        var saved = library.Find(photo);
        if (saved == null || Library.Read(saved) == null)
            saved = library.Store(photo, image, DateTimeOffset.UtcNow);
        library.Save(Settings);
        Windows.Apply(saved.Path);
        library.AppliedPath = saved.Path;
        library.LastDaily = library.Photos[0].Date;
        library.Prune(DateTimeOffset.UtcNow, Windows.Current);
    }

    async Task<Picture> FullImage(Photo photo)
    {
        if (cached is { } entry && entry.Photo == photo) return entry.Picture;
        if (pending.TryGetValue(photo, out var task)) return await task;
        try
        {
            pending[photo] = Load();
            var result = await pending[photo];
            cached = (photo, result);
            return result;
        }
        finally { pending.Remove(photo); }

        async Task<Picture> Load()
        {
            var file = library.Find(photo);
            if (file != null && Library.Read(file) is { } data) return new Picture(data, file.Archive);
            var image = await feed.DownloadAsync(photo);
            await Task.Run(() => Windows.Resize(image.Bytes, 160)); // Decode before saving or applying.
            return image;
        }
    }

    async void Preview(Panel target, Photo photo, bool thumb)
    {
        var token = target.Lifetime;
        try
        {
            await previewSlots.WaitAsync(token);
            try
            {
                var image = thumb && library.Find(photo) == null && !pending.ContainsKey(photo)
                    ? await feed.DownloadAsync(photo, true, token) : await FullImage(photo);
                var bytes = await Task.Run(() => Windows.Resize(image.Bytes, thumb ? 200 : 1440), token);
                target.Send(new { photo.Date, thumb, image.Archive, data = Convert.ToBase64String(bytes) });
            }
            finally { previewSlots.Release(); }
        }
        catch (Exception) { target.Send(new { photo.Date, thumb, failed = true }); }
    }

    protected override void ExitThreadCore()
    {
        timer.Stop();
        panel?.Close();
        tray.Visible = false;
        tray.Icon?.Dispose();
        tray.Dispose();
        menu.Dispose();
        timer.Dispose();
        reopen.Dispose();
        http.Dispose();
        base.ExitThreadCore();
    }
}
