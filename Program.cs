using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Avalonia;

namespace Todo;

/// <summary>
/// Avalonia 桌面宿主入口：代码页注册 → 单实例互斥锁 → 进入 Avalonia 生命周期。
/// 锁名与工具箱 / 播放器 / UUP / PE 工具相互独立。
/// </summary>
internal static class Program
{
    // 字段类型用 object 占位，实际 Mutex 在 Main 中创建，避免类型加载期提前解析 System.Threading。
    private static object? _instanceMutex;

    /// <summary>崩溃日志：未处理异常写 exe 旁 crash.log，便于绿色环境诊断。</summary>
    static Program()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            try
            {
                File.WriteAllText(
                    Path.Combine(AppContext.BaseDirectory, "crash.log"),
                    e.ExceptionObject?.ToString() ?? "null");
            }
            catch { /* 日志失败不覆盖主流程 */ }
        };
    }

    [STAThread]
    public static int Main(string[] args)
    {
        // 注册 GBK(936) 等代码页：解码系统命令输出需要（.NET 默认仅内置 UTF-8）
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        // 独立单实例锁；重复运行时唤醒已运行实例的主窗口，再结束第二实例
        _instanceMutex = new Mutex(true, "RiceFlyme_Todo_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            WakeExistingInstance();
            return 0;
        }

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    /// <summary>唤醒已运行实例的主窗口（SW_RESTORE + SetForegroundWindow），第二实例随后退出。</summary>
    private static void WakeExistingInstance()
    {
        try
        {
            var peerPids = new HashSet<uint>();
            string pname = Process.GetCurrentProcess().ProcessName;
            foreach (var pr in Process.GetProcessesByName(pname))
            {
                if (pr.Id != Environment.ProcessId) peerPids.Add((uint)pr.Id);
            }
            if (peerPids.Count == 0) return;

            IntPtr firstTitled = IntPtr.Zero, firstVisible = IntPtr.Zero, firstAny = IntPtr.Zero;
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out uint wpid);
                if (!peerPids.Contains(wpid)) return true;
                if (h == IntPtr.Zero) return true;
                if (firstAny == IntPtr.Zero) firstAny = h;
                var sb = new StringBuilder(256);
                GetWindowText(h, sb, sb.Capacity);
                if (sb.Length > 0 && firstTitled == IntPtr.Zero) firstTitled = h;
                if (IsWindowVisible(h) && firstVisible == IntPtr.Zero) firstVisible = h;
                return true;
            }, IntPtr.Zero);

            IntPtr target = firstVisible != IntPtr.Zero ? firstVisible
                          : firstTitled != IntPtr.Zero ? firstTitled
                          : firstAny;
            if (target == IntPtr.Zero) return;
            ShowWindow(target, 9); // SW_RESTORE
            SetForegroundWindow(target);
        }
        catch { /* 唤醒失败不影响第二实例退出 */ }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
