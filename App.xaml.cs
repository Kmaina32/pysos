using Microsoft.UI.Xaml;
using Microsoft.UI.Dispatching;

namespace MatrixWinUI;

public partial class App : Application
{
    private const string TracePath = @"C:\Users\gmain\Documents\Codex\2026-12-12\i-x20\work\startup-trace.txt";
    private Window? _window;
    public App()
    {
        Mark("App constructor entered");
        try { InitializeComponent(); Mark("App XAML initialized"); }
        catch (Exception ex) { ReportStartupError(ex); return; }
        var queue = DispatcherQueue.GetForCurrentThread();
        Mark("Dispatcher queue acquired");
        if (!queue.TryEnqueue(() => { Mark("Deferred callback entered"); EnsureMainWindow(); })) { Mark("Queue rejected callback"); EnsureMainWindow(); }
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        EnsureMainWindow();
    }

    private void EnsureMainWindow()
    {
        Mark("EnsureMainWindow entered");
        if (_window is not null) { Mark("Window already exists"); return; }
        try { _window = new MainWindow(); Mark("MainWindow constructed"); _window.Activate(); Mark("Window activated"); }
        catch (Exception ex) { ReportStartupError(ex); }
    }
    private static void Mark(string text) { try { File.AppendAllText(TracePath, text + Environment.NewLine); } catch { } }

    private static void ReportStartupError(Exception ex)
    {
        try
        {
            var properties = string.Join(Environment.NewLine, ex.GetType().GetProperties().Select(p => $"{p.Name}: {p.GetValue(ex)}"));
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "startup-error.txt"), $"{ex}{Environment.NewLine}HRESULT: 0x{ex.HResult:X8}{Environment.NewLine}{properties}{Environment.NewLine}Inner: {ex.InnerException}");
            File.WriteAllText(TracePath.Replace("startup-trace.txt", "startup-error-work.txt"), ex.ToString());
        }
        catch { }
        try { _ = MessageBoxW(IntPtr.Zero, ex.Message, "Matrix could not start", 0x10); } catch { }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr window, string message, string title, uint type);
}

