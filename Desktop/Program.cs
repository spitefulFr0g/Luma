namespace Luma;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var first = new Mutex(true, @"Local\Luma.Bing.Wallpapers", out bool owner);
        if (!owner)
        {
            EventWaitHandle.TryOpenExisting(@"Local\Luma.Show", out var signal);
            signal?.Set();
            signal?.Dispose();
            return;
        }
        try
        {
            using var app = new TrayApp(args.Contains("--tray"));
            Application.Run(app);
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "Luma", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
