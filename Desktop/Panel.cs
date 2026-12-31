using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;

namespace Luma;

internal sealed class Panel : Form
{
    readonly WebView2 browser = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(17, 31, 44) };
    readonly CancellationTokenSource closed = new();
    public CancellationToken Lifetime { get; }
    public event Action<string>? Command;
    public bool Ready { get; private set; }

    public Panel(string root)
    {
        Lifetime = closed.Token;
        Text = "Luma";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = browser.DefaultBackgroundColor;
        browser.CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = Path.Combine(root, "WebView") };
        Controls.Add(browser);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        double scale = Math.Min(DeviceDpi / 96d, Math.Min((area.Width - 24) / 584d, (area.Height - 24) / 550d));
        Size = new Size((int)(584 * scale), (int)(550 * scale));
        Location = new Point(area.Right - Width - 12, area.Bottom - Height - 12);
        Windows.Round(Handle);
        Initialize();
    }

    async void Initialize()
    {
        try
        {
            await browser.EnsureCoreWebView2Async();
            if (Lifetime.IsCancellationRequested) return;
            var web = browser.CoreWebView2;
            web.Settings.AreDefaultContextMenusEnabled = false;
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.IsZoomControlEnabled = false;
            web.Settings.IsStatusBarEnabled = false;
            web.Settings.AreBrowserAcceleratorKeysEnabled = false;
            web.Settings.IsNonClientRegionSupportEnabled = true;
            web.NewWindowRequested += (_, args) => args.Handled = true;
            web.NavigationStarting += (_, args) => args.Cancel = Ready;
            web.WebMessageReceived += (_, args) =>
            {
                var message = args.TryGetWebMessageAsString();
                if (message == "ready") Ready = true;
                Command?.Invoke(message);
            };
            using var stream = typeof(Panel).Assembly.GetManifestResourceStream("Luma.Panel.html")!;
            using var reader = new StreamReader(stream);
            using var mark = typeof(Panel).Assembly.GetManifestResourceStream("Luma.mark.png")!;
            using var png = new MemoryStream();
            mark.CopyTo(png);
            web.NavigateToString(reader.ReadToEnd().Replace("ICON_BASE64", Convert.ToBase64String(png.ToArray())));
        }
        catch (Exception ex)
        {
            if (Lifetime.IsCancellationRequested) return;
            MessageBox.Show("Install or repair Microsoft Edge WebView2 Runtime to use the preview.\n" + ex.Message, "Luma");
            Close();
        }
    }

    public void Send(object data)
    {
        if (Ready && !Lifetime.IsCancellationRequested)
            browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(data, JsonSerializerOptions.Web));
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Ready = false;
        closed.Cancel();
        base.OnFormClosed(e);
        closed.Dispose();
    }
}
