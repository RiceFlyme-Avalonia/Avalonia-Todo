using System.Diagnostics;
using System.Text;
using Microsoft.Win32;
using Todo.Core;

namespace Todo.Core;

/// <summary>
/// 待办命令执行器，复刻 AU3 <c>_TODORUN</c>：
/// 解析命令前缀标签（au3/ps1/py/bat/hta/vbs + 管理员/位宽标记），区分「脚本文件」与「临时正文」，
/// 按类型构造进程命令行，需要管理员时单独提权（runas），输出经日志回调回填。
/// </summary>
public static class TodoRunner
{
    /// <summary>标签前缀解析表：前缀 → 类型 / 是否管理员 / 是否 x64。</summary>
    private static readonly (string Tag, string Kind, bool Admin, bool X64)[] Tags =
    {
        ("#au3#",  "au3", false, false),
        ("#au3x#", "au3", false, true),
        ("#au3a#", "au3", true,  false),
        ("#au3ax#","au3", true,  true),
        ("#ps1#",  "ps1", false, false),
        ("#ps1a#", "ps1", true,  false),
        ("#py#",   "py",  false, false),
        ("#pya#",  "py",  true,  false),
        ("#bat#",  "bat", false, false),
        ("#bata#", "bat", true,  false),
        ("#hta#",  "hta", false, false),
        ("#htaa#", "hta", true,  false),
        ("#vbs#",  "vbs", false, false),
        ("#vbsa#", "vbs", true,  false),
    };

    /// <summary>
    /// 执行一条待办命令。
    /// </summary>
    /// <param name="item">待办条目（读取 Command / Name / Func）。</param>
    /// <param name="log">日志回写回调（线程安全由调用方保证）。</param>
    /// <returns>进程退出码；0 视为成功，非 0 失败；无法定位解释器返回 1。</returns>
    public static int Run(TodoItem item, Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(item.Command))
        {
            log("命令为空，未执行。");
            return 1;
        }

        string cmd = item.Command.Replace("{CRLF}", Environment.NewLine);
        if (!cmd.Contains("\\"))
            cmd = cmd.Replace("\n", Environment.NewLine);

        // 解析前缀标签
        string kind = "raw", body = cmd;
        bool admin = false, x64 = false;
        foreach (var t in Tags)
        {
            if (cmd.StartsWith(t.Tag, StringComparison.Ordinal))
            {
                kind = t.Kind;
                admin = t.Admin;
                x64 = t.X64;
                body = cmd[t.Tag.Length..];
                break;
            }
        }

        string scriptFile = "";
        bool isFile = body.StartsWith("#FILE#", StringComparison.Ordinal);
        if (isFile)
            scriptFile = body["#FILE#".Length..];

        log($"════ 开始执行「{item.Name}」 ════");

        ProcessStartInfo? psi;
        try
        {
            psi = BuildStartInfo(kind, body, scriptFile, isFile, admin, x64, log);
        }
        catch (Exception ex)
        {
            log($"准备执行失败：{ex.Message}");
            return 1;
        }

        if (psi == null)
            return 1; // 解释器缺失，日志已写

        if (admin)
            log("以管理员权限运行（请在 UAC 弹窗中点击“是”确认）…");

        try
        {
            using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            var outBuf = new StringBuilder();
            proc.OutputDataReceived += (_, e) =>
            {
                if (e.Data != null) { outBuf.AppendLine(e.Data); log(e.Data); }
            };
            proc.ErrorDataReceived += (_, e) =>
            {
                if (e.Data != null) { outBuf.AppendLine(e.Data); log(e.Data); }
            };

            if (!proc.Start())
            {
                log("进程启动失败。");
                return 1;
            }

            if (!psi.RedirectStandardOutput && !psi.RedirectStandardError)
            {
                proc.WaitForExit();
                return proc.ExitCode;
            }

            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            proc.WaitForExit();
            return proc.ExitCode;
        }
        catch (Exception ex)
        {
            log($"执行异常：{ex.Message}");
            return 1;
        }
    }

    /// <summary>cmd.exe 路径：取 ComSpec 环境变量，回退 cmd.exe。</summary>
    private static string CmdExe => Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";

    /// <summary>
    /// 放弃并卸载系统当前所有已挂载的 WIM 映像（复刻 AU3 放弃页「卸载所有已挂载映像」按钮）。
    /// 需要管理员权限；返回退出码，0 视为成功。
    /// </summary>
    public static int DiscardAllMounted(Action<string> log)
    {
        string pwsh = FindPwsh();
        if (string.IsNullOrEmpty(pwsh))
        {
            log("当前环境未找到 PowerShell 运行时（pwsh-min），无法卸载已挂载映像。");
            return 1;
        }
        const string script =
            "Import-Module DISM -ErrorAction SilentlyContinue;" +
            "Get-WindowsImage -Mounted | ForEach-Object { Dismount-WindowsImage -Path $_.Path -Discard }";
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = pwsh,
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"{script}\"",
                Verb = "runas",
                UseShellExecute = true,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            if (proc == null) { log("无法启动 PowerShell。"); return 1; }
            proc.WaitForExit(30000);
            return proc.ExitCode;
        }
        catch (Exception ex)
        {
            log($"卸载全部挂载映像失败：{ex.Message}");
            return 1;
        }
    }

    /// <summary>按命令类型构造进程启动信息。</summary>
    private static ProcessStartInfo? BuildStartInfo(
        string kind, string body, string scriptFile, bool isFile,
        bool admin, bool x64, Action<string> log)
    {
        var psi = new ProcessStartInfo
        {
            UseShellExecute = admin, // 提权必须 ShellExecute；非提权走隐藏重定向
            CreateNoWindow = !admin,
            RedirectStandardOutput = !admin,
            RedirectStandardError = !admin,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            Verb = admin ? "runas" : "",
            WorkingDirectory = TodoStore.ResolveOutputRoot(),
        };

        switch (kind)
        {
            case "au3":
            {
                string au3 = FindAu3();
                if (au3 == "")
                {
                    log("未找到 AutoIt3.exe，无法运行 AU3 命令。");
                    return null;
                }
                if (x64)
                {
                    string au3x = au3.Replace("AutoIt3.exe", "AutoIt3_x64.exe", StringComparison.OrdinalIgnoreCase);
                    if (File.Exists(au3x)) au3 = au3x;
                }
                string target = isFile ? scriptFile : WriteTempBody(".au3", body);
                psi.FileName = au3;
                psi.Arguments = $"\"{target}\"";
                break;
            }
            case "ps1":
            {
                string pwsh = FindPwsh();
                if (string.IsNullOrEmpty(pwsh))
                {
                    log("未找到 PowerShell 运行时（pwsh-min），无法执行 ps1 脚本；请在完整系统中运行或携带 pwsh-min。");
                    return null;
                }
                string target = isFile ? scriptFile : WriteTempBody(".ps1", body);
                psi.FileName = pwsh;
                psi.Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{target}\"";
                break;
            }
            case "py":
            {
                string py = FindPython();
                if (py == "")
                {
                    log("未找到 Python（请安装 Python 并确认注册表 InstallPath）。");
                    return null;
                }
                string target = isFile ? scriptFile : WriteTempBody(".py", body);
                psi.FileName = py;
                psi.Arguments = $"\"{target}\"";
                break;
            }
            case "bat":
            {
                string target = isFile ? scriptFile : WriteTempBody(".bat", body);
                psi.FileName = CmdExe;
                psi.Arguments = $"/c \"{target}\"";
                break;
            }
            case "hta":
            {
                string target = isFile ? scriptFile : WriteTempBody(".hta", body);
                psi.FileName = "mshta.exe";
                psi.Arguments = $"\"{target}\"";
                break;
            }
            case "vbs":
            {
                string target = isFile ? scriptFile : WriteTempBody(".vbs", body);
                psi.FileName = "cscript";
                psi.Arguments = $"//nologo \"{target}\"";
                break;
            }
            default:
            {
                // 原始命令（Dism / wimlib 等）：替换 {wimlib} 占位为实际 wimlib 路径
                string wim = FindWimlib();
                string raw = body.Replace("{wimlib}", wim);
                psi.FileName = CmdExe;
                psi.Arguments = $"/c {raw}";
                break;
            }
        }

        return psi;
    }

    /// <summary>正文写入临时脚本文件，返回路径。</summary>
    private static string WriteTempBody(string ext, string body)
    {
        string path = Path.Combine(Path.GetTempPath(), $"todo_body_{Guid.NewGuid():N}{ext}");
        File.WriteAllText(path, body, new UTF8Encoding(false));
        return path;
    }

    /// <summary>PowerShell 解释器：非 PE 优先系统 powershell；PE 按 pwsh-min 查找链解析，缺失返回空串。</summary>
    private static string FindPwsh() => PwshHost.Resolve() ?? "";

    /// <summary>AutoIt3 路径：注册表 InstallPath（HKLM 64/32 + HKCU）→ 常见安装目录。</summary>
    private static string FindAu3()
    {
        var hives = new (RegistryHive Hive, RegistryView View, string[] SubKeys)[]
        {
            (RegistryHive.LocalMachine, RegistryView.Registry64, new[] { @"SOFTWARE\AutoIt v3", @"SOFTWARE\WOW6432Node\AutoIt v3" }),
            (RegistryHive.LocalMachine, RegistryView.Registry32, new[] { @"SOFTWARE\AutoIt v3", @"SOFTWARE\WOW6432Node\AutoIt v3" }),
            (RegistryHive.CurrentUser, RegistryView.Default, new[] { @"SOFTWARE\AutoIt v3" }),
        };
        foreach (var (hive, view, subs) in hives)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                foreach (var sub in subs)
                {
                    using var k = baseKey.OpenSubKey(sub);
                    var dir = k?.GetValue("InstallDir") as string;
                    if (string.IsNullOrWhiteSpace(dir)) continue;
                    if (!dir.EndsWith("\\")) dir += "\\";
                    string exe = dir + "AutoIt3.exe";
                    if (File.Exists(exe)) return exe;
                }
            }
            catch { /* 注册表不可读则跳过 */ }
        }

        string[] common =
        {
            @"C:\Program Files\AU3\AutoIt3.exe",
            @"C:\Program Files (x86)\AutoIt3\AutoIt3.exe",
            @"C:\AutoIt3\AutoIt3.exe",
        };
        foreach (var c in common)
            if (File.Exists(c)) return c;
        return "";
    }

    /// <summary>Python 路径：注册表 InstallPath → where 探测。</summary>
    private static string FindPython()
    {
        string[] subKeys =
        {
            @"SOFTWARE\Python\PythonCore",
            @"SOFTWARE\WOW6432Node\Python\PythonCore",
        };
        foreach (var sub in subKeys)
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(sub)
                    ?? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32).OpenSubKey(sub);
                if (k == null) continue;
                foreach (var ver in k.GetSubKeyNames())
                {
                    using var vk = k.OpenSubKey(ver + @"\InstallPath");
                    var dir = vk?.GetValue("InstallPath") as string;
                    if (!string.IsNullOrWhiteSpace(dir))
                    {
                        if (!dir.EndsWith("\\")) dir += "\\";
                        string exe = dir + "python.exe";
                        if (File.Exists(exe)) return exe;
                    }
                }
            }
            catch { /* 跳过不可读项 */ }
        }

        // where python 兜底
        try
        {
            var psi = new ProcessStartInfo(CmdExe, "/c where python")
            {
                RedirectStandardOutput = true,
                CreateNoWindow = true,
                UseShellExecute = false,
            };
            using var p = Process.Start(psi);
            if (p != null)
            {
                string outp = p.StandardOutput.ReadToEnd();
                foreach (var line in outp.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    string cand = line.Trim();
                    if (File.Exists(cand)) return cand;
                }
            }
        }
        catch { /* 兜底失败返回空 */ }
        return "";
    }

    /// <summary>wimlib-imagex 路径（工程内 config\wimlib）；缺失返回空串，命令内 {wimlib} 被置空。</summary>
    private static string FindWimlib()
    {
        string root = TodoStore.ResolveOutputRoot();
        string exe = Path.Combine(root, "config", "wimlib", "wimlib-imagex.exe");
        return File.Exists(exe) ? exe : "";
    }
}
