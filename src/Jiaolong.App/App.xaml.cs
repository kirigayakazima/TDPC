using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Jiaolong.Core.Logging;

namespace Jiaolong.App;

public partial class App : Application
{
    private Mutex? _instance;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessWorkingSetSizeEx(IntPtr process, nint minSize, nint maxSize, uint flags);

    static App()
    {
        // Force software rendering before WPF initializes D3D9 so TDPC uses 0 MB GPU VRAM
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
    }

    public static void TrimSelfWorkingSet()
    {
        try
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
            SetProcessWorkingSetSizeEx(Process.GetCurrentProcess().Handle, -1, -1, 0);
        }
        catch { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        var instance = new Mutex(false, @"Local\TDPC.App");
        bool entered;
        try { entered = instance.WaitOne(0); }
        catch (AbandonedMutexException) { entered = true; }
        if (!entered)
        {
            instance.Dispose();
            Shutdown();
            return;
        }
        _instance = instance;
        base.OnStartup(e);

        AppDomain.CurrentDomain.UnhandledException += (s, ev) =>
        {
            if (ev.ExceptionObject is Exception ex)
            {
                FileLogger.Error("未捕获的全局异常 (AppDomain)", ex);
            }
        };

        DispatcherUnhandledException += (s, ev) =>
        {
            FileLogger.Error("未捕获的 UI 调度异常 (Dispatcher)", ev.Exception);
            ev.Handled = true;
            MessageBox.Show($"TDPC 遇到异常但已自动拦截：\n{ev.Exception.Message}\n\n详细信息已自动保存至日志文件。\n日志目录：{FileLogger.LogDirectory}",
                "TDPC 异常提示", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.ReleaseMutex();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
