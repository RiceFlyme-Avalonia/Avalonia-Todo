using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Todo.Core;

/// <summary>映像内索引条目：索引号 + 映像名称（对齐 AU3 _GETIMAGEINDEXES 返回）。</summary>
public sealed record WimIndex(int Idx, string Name);

/// <summary>
/// 映像索引读取器，复刻 AU3 <c>_GETIMAGEINDEXES</c>：优先工程内 wimlib-imagex <c>info</c>，
/// 失败回退 DISM <c>/Get-WimInfo</c>；解析中英文「Index/索引」「Name/名称」行。
/// </summary>
public static class WimIndexReader
{
    /// <summary>wimlib-imagex 完整路径（工程内 config\wimlib）；缺失返回空串。</summary>
    public static string FindWimlibExe()
    {
        string root = TodoStore.ResolveOutputRoot();
        string exe = Path.Combine(root, "config", "wimlib", "wimlib-imagex.exe");
        return File.Exists(exe) ? exe : "";
    }

    /// <summary>读取映像全部索引；读取失败返回空列表（调用方按“读取失败”提示处理）。</summary>
    public static List<WimIndex> ReadIndexes(string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath)) return new();

        string wim = FindWimlibExe();
        if (!string.IsNullOrEmpty(wim))
        {
            var list = Parse(RunCapture(wim, $"info \"{imagePath}\""));
            if (list.Count > 0) return list;
        }

        // DISM 兜底
        string comspec = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
        var dism = Parse(RunCapture(comspec, $"/c dism /Get-WimInfo /WimFile:\"{imagePath}\" /English"));
        return dism;
    }

    private static string RunCapture(string fileName, string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                UseShellExecute = false,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi);
            if (p == null) return "";
            string outp = p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            return outp;
        }
        catch { return ""; }
    }

    /// <summary>从命令输出解析索引与名称，兼容中英文键名。</summary>
    private static List<WimIndex> Parse(string text)
    {
        var list = new List<WimIndex>();
        if (string.IsNullOrWhiteSpace(text)) return list;

        int current = -1;
        string currentName = "";
        foreach (var raw in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            var idx = Regex.Match(line, @"^(?:Index|索引)\s*:\s*(\d+)", RegexOptions.IgnoreCase);
            if (idx.Success)
            {
                if (current >= 0) list.Add(new WimIndex(current, currentName));
                current = int.Parse(idx.Groups[1].Value);
                currentName = "";
                continue;
            }

            var name = Regex.Match(line, @"^(?:Name|名称)\s*:\s*(.+)", RegexOptions.IgnoreCase);
            if (name.Success && current >= 0 && string.IsNullOrEmpty(currentName))
                currentName = name.Groups[1].Value.Trim();
        }
        if (current >= 0) list.Add(new WimIndex(current, currentName));
        return list;
    }
}
