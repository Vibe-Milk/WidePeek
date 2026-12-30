using System.Runtime.InteropServices;
using WidePeek.Forms;

namespace WidePeek;

internal static class Program
{
    internal static readonly int ShowExistingInstanceMessage = RegisterWindowMessage("WidePeek_ShowExistingInstance");

    private static readonly IntPtr HWND_BROADCAST = new(0xFFFF);

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, @"Local\WidePeek_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            if (ShowExistingInstanceMessage != 0)
                PostMessage(HWND_BROADCAST, ShowExistingInstanceMessage, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string lpString);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}
