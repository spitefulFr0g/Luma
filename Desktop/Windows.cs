using Microsoft.Win32;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Luma;

internal static class Windows
{
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetParameter(uint action, uint value, string path, uint flags);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode)]
    static extern bool GetParameter(uint action, uint length, StringBuilder path, uint flags);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);

    public static void Round(IntPtr handle)
    {
        int preference = 2;
        DwmSetWindowAttribute(handle, 33, ref preference, sizeof(int));
    }

    public static string? Current
    {
        get
        {
            var path = new StringBuilder(32768);
            return GetParameter(0x73, (uint)path.Capacity, path, 0) ? path.ToString() : null;
        }
    }

    public static void Apply(string path)
    {
        if (!SetParameter(0x14, 0, path, 3))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string RunValue => $"\"{Environment.ProcessPath}\" --tray";
    public static bool Startup
    {
        get
        {
            try { return Registry.CurrentUser.OpenSubKey(RunKey)?.GetValue("Luma") as string == RunValue; }
            catch (UnauthorizedAccessException) { return false; }
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue("Luma", RunValue);
            else key.DeleteValue("Luma", false);
        }
    }

    public static byte[] Resize(byte[] bytes, int width)
    {
        using var input = new MemoryStream(bytes);
        using var image = Image.FromStream(input, false, true);
        if (image.Width > 8192 || image.Height > 8192 || image.Width < 100)
            throw new InvalidDataException("Unexpected photo dimensions.");
        using var bitmap = new Bitmap(image, width, Math.Max(1, width * image.Height / image.Width));
        using var output = new MemoryStream();
        bitmap.Save(output, System.Drawing.Imaging.ImageFormat.Jpeg);
        return output.ToArray();
    }
}
