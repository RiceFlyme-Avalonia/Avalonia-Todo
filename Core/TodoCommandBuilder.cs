using System.Text.RegularExpressions;

namespace Todo.Core;

/// <summary>
/// 待办命令构建器，复刻 AU3 <c>_TODOBUILDCMD / _TODOFUNCFROMCMD / _TODOAUTODESC</c>：
/// 由功能类型与表单字段生成带标签前缀的命令行；识别既有命令的功能类型；按字段自动生成简要说明。
/// 字段顺序与 AU3 <c>$AALLINPUTS</c> 一一对应（共 55 项），复选框字段存「是 / 否」。
/// </summary>
public static class TodoCommandBuilder
{
    /// <summary>字段总数（对齐 AU3 $AALLINPUTS 长度）。</summary>
    public const int FieldCount = 55;

    // ---- 映像管理功能名 ----
    public const string FMount = "挂载映像";
    public const string FConvert = "格式转换";
    public const string FInfo = "查看映像信息";
    public const string FCommit = "提交更改";
    public const string FDiscard = "放弃并卸载";
    public const string FCapture = "捕获文件夹到映像";
    public const string FApply = "释放/应用映像";
    public const string FDeleteIdx = "删除指定索引";
    public const string FRenameIdx = "修改指定索引名称与描述";

    // ---- 文件管理功能名 ----
    public const string FCopyFile = "复制文件";
    public const string FCopyDir = "复制文件夹";
    public const string FMoveFile = "移动文件";
    public const string FMoveDir = "移动文件夹";
    public const string FWriteFile = "生成文件";
    public const string FMkDir = "新建文件夹";

    // ---- 运行命令功能名 ----
    public const string FPs = "Powershell命令";
    public const string FCmd = "cmd命令";
    public const string FPy = "Python命令";
    public const string FAu3 = "AU3命令";

    /// <summary>三大类功能列表（分类联动下拉用）。</summary>
    public static readonly string[] ImageFuncs =
        { FMount, FConvert, FInfo, FCommit, FDiscard, FCapture, FApply, FDeleteIdx, FRenameIdx };
    public static readonly string[] FileFuncs =
        { FCopyFile, FCopyDir, FMoveFile, FMoveDir, FWriteFile, FMkDir };
    public static readonly string[] CmdFuncs =
        { FPs, FCmd, FPy, FAu3 };

    private static string S(string[] f, int i) => i < f.Length ? (f[i] ?? "") : "";
    private static bool IsOn(string[] f, int i) => S(f, i) == "是";

    /// <summary>从显示文本（如「1 - 名称」）提取索引数字，取不到返回 0。</summary>
    public static int IndexNum(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        var m = Regex.Match(text, @"(\d+)");
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }

    /// <summary>识别命令对应的功能类型（复刻 _TODOFUNCFROMCMD）。</summary>
    public static string FuncFromCommand(string cmd)
    {
        if (cmd.StartsWith("#ps1a") || cmd.StartsWith("#ps1#")) return FPs;
        if (cmd.StartsWith("#bata") || cmd.StartsWith("#bat#")) return FCmd;
        if (cmd.StartsWith("#htaa") || cmd.StartsWith("#hta#")) return FCmd;
        if (cmd.StartsWith("#vbsa") || cmd.StartsWith("#vbs#")) return FCmd;
        if (cmd.StartsWith("#pya") || cmd.StartsWith("#py#")) return FPy;
        if (cmd.StartsWith("#au3ax") || cmd.StartsWith("#au3a") ||
            cmd.StartsWith("#au3x") || cmd.StartsWith("#au3#")) return FAu3;

        if (cmd.Contains("/Mount-Wim")) return FMount;
        if (cmd.Contains("/Commit-Wim")) return FCommit;
        if (cmd.Contains("/Unmount-Wim")) return FDiscard;
        if (cmd.Contains(" export ")) return FConvert;
        if (cmd.Contains(" info ")) return FInfo;
        if (cmd.Contains(" capture ")) return FCapture;
        if (cmd.Contains(" apply ")) return FApply;
        if (cmd.Contains(" delete ")) return FDeleteIdx;
        if (cmd.Contains(" image-info ")) return FRenameIdx;
        return FMount;
    }

    /// <summary>生成命令行；字段缺失时返回空串并通过 <paramref name="error"/> 给出原因。</summary>
    public static string BuildCommand(string func, string[] f, out string error)
    {
        error = "";
        switch (func)
        {
            case FMount:
                if (string.IsNullOrWhiteSpace(S(f, 0)) || string.IsNullOrWhiteSpace(S(f, 2)))
                { error = "请选择源映像和挂载路径。"; return ""; }
                return $"Dism /Mount-Wim /ImageFile:\"{S(f, 0)}\" /Index:{IndexNum(S(f, 1))} /MountDir:\"{S(f, 2)}\"";

            case FConvert:
            {
                string idx = S(f, 4);
                string idxArg = (!idx.Equals("All", StringComparison.OrdinalIgnoreCase) && IndexNum(idx) > 0)
                    ? $" {IndexNum(idx)}" : "";
                return $"{{wimlib}} export \"{S(f, 3)}\" \"{S(f, 5)}\"{idxArg} --compress={S(f, 23).ToLowerInvariant()}";
            }
            case FInfo:
            {
                string idx = S(f, 7);
                string idxArg = (!idx.Equals("All", StringComparison.OrdinalIgnoreCase) && IndexNum(idx) > 0)
                    ? $" {IndexNum(idx)}" : "";
                return $"{{wimlib}} info \"{S(f, 6)}\"{idxArg}";
            }
            case FCommit:
                return $"Dism /Commit-Wim /MountDir:\"{S(f, 8)}\"";

            case FDiscard:
                return $"Dism /Unmount-Wim /MountDir:\"{S(f, 9)}\" /Discard";

            case FCapture:
                if (string.IsNullOrWhiteSpace(S(f, 12)))
                { error = "请填写映像名称。"; return ""; }
            {
                string cmd = $"{{wimlib}} capture \"{S(f, 10)}\" \"{S(f, 11)}\" --name=\"{S(f, 12)}\"";
                if (!string.IsNullOrWhiteSpace(S(f, 13))) cmd += $" --description=\"{S(f, 13)}\"";
                return cmd;
            }
            case FApply:
                if (string.IsNullOrWhiteSpace(S(f, 14)) || string.IsNullOrWhiteSpace(S(f, 16)))
                { error = "请选择源映像和释放路径。"; return ""; }
                return $"{{wimlib}} apply \"{S(f, 14)}\" {IndexNum(S(f, 15))} \"{S(f, 16)}\"";

            case FDeleteIdx:
                return $"{{wimlib}} delete \"{S(f, 17)}\" {IndexNum(S(f, 18))}";

            case FRenameIdx:
                if (string.IsNullOrWhiteSpace(S(f, 21)))
                { error = "请填写索引名称。"; return ""; }
            {
                string cmd = $"{{wimlib}} image-info \"{S(f, 19)}\" {IndexNum(S(f, 20))} --image-name=\"{S(f, 21)}\"";
                if (!string.IsNullOrWhiteSpace(S(f, 22))) cmd += $" --image-description=\"{S(f, 22)}\"";
                return cmd;
            }

            case FCopyFile:
                if (string.IsNullOrWhiteSpace(S(f, 24)) || string.IsNullOrWhiteSpace(S(f, 25)))
                { error = "请填写源文件和目标文件路径。"; return ""; }
            {
                int flag = 0;
                if (IsOn(f, 26)) flag |= 1;
                if (IsOn(f, 27)) flag |= 8;
                return MultiCmd("FileCopy", S(f, 24), S(f, 25), flag);
            }
            case FCopyDir:
                if (string.IsNullOrWhiteSpace(S(f, 28)) || string.IsNullOrWhiteSpace(S(f, 29)))
                { error = "请填写源文件夹和目标文件夹路径。"; return ""; }
                return $"#au3#DirCopy(\"{Q(S(f, 28))}\", \"{Q(S(f, 29))}\", {(IsOn(f, 30) ? 1 : 0)})";

            case FMoveFile:
                if (string.IsNullOrWhiteSpace(S(f, 31)) || string.IsNullOrWhiteSpace(S(f, 32)))
                { error = "请填写源文件和目标文件路径。"; return ""; }
            {
                int flag = 0;
                if (IsOn(f, 33)) flag |= 1;
                if (IsOn(f, 34)) flag |= 8;
                return MultiCmd("FileMove", S(f, 31), S(f, 32), flag);
            }
            case FMoveDir:
                if (string.IsNullOrWhiteSpace(S(f, 35)) || string.IsNullOrWhiteSpace(S(f, 36)))
                { error = "请填写源文件夹和目标文件夹路径。"; return ""; }
                return $"#au3#DirMove(\"{Q(S(f, 35))}\", \"{Q(S(f, 36))}\", {(IsOn(f, 37) ? 1 : 0)})";

            case FWriteFile:
                if (string.IsNullOrWhiteSpace(S(f, 38)))
                { error = "请填写文件路径。"; return ""; }
            {
                string data = Q(S(f, 39)).Replace("\r\n", "{CRLF}").Replace("\r", "{CRLF}").Replace("\n", "{CRLF}");
                return "#au3#Local $hF = FileOpen(\"" + Q(S(f, 38)) + "\", 2){CRLF}" +
                       "If $hF <> -1 Then FileWrite($hF, \"" + data + "\"){CRLF}FileClose($hF)";
            }
            case FMkDir:
                if (string.IsNullOrWhiteSpace(S(f, 40)))
                { error = "请填写文件夹路径。"; return ""; }
                return $"#au3#DirCreate(\"{Q(S(f, 40))}\")";

            case FPs:
                if (string.IsNullOrWhiteSpace(S(f, 41)) && string.IsNullOrWhiteSpace(S(f, 51)))
                { error = "请填写 PowerShell 命令，或选择脚本文件。"; return ""; }
            {
                string tag = IsOn(f, 45) ? "#ps1a#" : "#ps1#";
                return !string.IsNullOrWhiteSpace(S(f, 51))
                    ? tag + "#FILE#" + S(f, 51)
                    : Wrap(S(f, 41), tag);
            }
            case FCmd:
                if (string.IsNullOrWhiteSpace(S(f, 42)) && string.IsNullOrWhiteSpace(S(f, 52)))
                { error = "请填写 cmd 命令，或选择脚本文件。"; return ""; }
            {
                string kind = S(f, 46) switch { "hta" => "hta", "vbs" => "vbs", _ => "bat" };
                string tag = "#" + kind + "#";
                if (IsOn(f, 47)) tag = "#" + kind + "a#";
                return !string.IsNullOrWhiteSpace(S(f, 52))
                    ? tag + "#FILE#" + S(f, 52)
                    : Wrap(S(f, 42), tag);
            }
            case FPy:
                if (string.IsNullOrWhiteSpace(S(f, 43)) && string.IsNullOrWhiteSpace(S(f, 53)))
                { error = "请填写 Python 命令，或选择脚本文件。"; return ""; }
            {
                string tag = IsOn(f, 48) ? "#pya#" : "#py#";
                return !string.IsNullOrWhiteSpace(S(f, 53))
                    ? tag + "#FILE#" + S(f, 53)
                    : Wrap(S(f, 43), tag);
            }
            case FAu3:
                if (string.IsNullOrWhiteSpace(S(f, 44)) && string.IsNullOrWhiteSpace(S(f, 54)))
                { error = "请填写 AU3 命令，或选择脚本文件。"; return ""; }
            {
                string tag = S(f, 50) == "x64" ? "#au3x#" : "#au3#";
                if (IsOn(f, 49)) tag = tag == "#au3x#" ? "#au3ax#" : "#au3a#";
                return !string.IsNullOrWhiteSpace(S(f, 54))
                    ? tag + "#FILE#" + S(f, 54)
                    : Wrap(S(f, 44), tag);
            }

            default:
                error = "未知功能类型。";
                return "";
        }
    }

    /// <summary>多源文件命令：源含引号时拆成字符串数组循环执行（复刻 _TODOMULTICMD）。</summary>
    private static string MultiCmd(string fn, string src, string dst, int flag)
    {
        if (src.Contains("\""))
        {
            string srcQ = Q(src);
            return "#au3#Local $aSrc = StringRegExp(\"" + srcQ + "\", \"([^\"]+)\", 3){CRLF}" +
                   "If UBound($aSrc) > 0 Then{CRLF}For $iS = 0 To UBound($aSrc) - 1{CRLF}" +
                   fn + "($aSrc[$iS], \"" + Q(dst) + "\", " + flag + "){CRLF}Next{CRLF}EndIf";
        }
        return $"#au3#{fn}(\"{Q(src)}\", \"{Q(dst)}\", {flag})";
    }

    private static string Wrap(string body, string tag) =>
        tag + body.Replace("\r\n", "{CRLF}").Replace("\r", "{CRLF}").Replace("\n", "{CRLF}");

    /// <summary>双引号转义为两个双引号（复刻 _Q）。</summary>
    private static string Q(string s) => s.Replace("\"", "\"\"");

    /// <summary>按字段自动生成简要说明（复刻 _TODOAUTODESC），超长截断 100 字。</summary>
    public static string AutoDesc(string func, string[] f)
    {
        string desc = func switch
        {
            FMount => $"挂载映像 {S(f, 0)}（索引 {S(f, 1)}）到 {S(f, 2)}",
            FConvert => $"格式转换 {S(f, 3)}（索引 {S(f, 4)}，压缩 {S(f, 23)}）→ {S(f, 5)}",
            FInfo => $"查看映像信息 {S(f, 6)}（索引 {S(f, 7)}）",
            FCommit => $"提交更改并卸载 {S(f, 8)}",
            FDiscard => $"放弃更改并卸载 {S(f, 9)}",
            FCapture => $"捕获文件夹 {S(f, 10)} → {S(f, 11)}（名称：{S(f, 12)}）",
            FApply => $"释放/应用映像 {S(f, 14)}（索引 {S(f, 15)}）到 {S(f, 16)}",
            FDeleteIdx => $"删除 {S(f, 17)} 的索引 {S(f, 18)}",
            FRenameIdx => $"修改 {S(f, 19)} 索引 {S(f, 20)} 的名称/描述（新名称：{S(f, 21)}）",
            FCopyFile => $"复制文件 {S(f, 24)} → {S(f, 25)}（覆盖：{(IsOn(f, 26) ? "是" : "否")}，创建目录：{(IsOn(f, 27) ? "是" : "否")}）",
            FCopyDir => $"复制文件夹 {S(f, 28)} → {S(f, 29)}（覆盖：{(IsOn(f, 30) ? "是" : "否")}）",
            FMoveFile => $"移动文件 {S(f, 31)} → {S(f, 32)}（覆盖：{(IsOn(f, 33) ? "是" : "否")}，创建目录：{(IsOn(f, 34) ? "是" : "否")}）",
            FMoveDir => $"移动文件夹 {S(f, 35)} → {S(f, 36)}（覆盖：{(IsOn(f, 37) ? "是" : "否")}）",
            FWriteFile => $"生成文件 {S(f, 38)}",
            FMkDir => $"新建文件夹 {S(f, 40)}",
            FPs => !string.IsNullOrWhiteSpace(S(f, 51)) ? $"运行 PowerShell 脚本：{S(f, 51).Trim()}" : $"运行 PowerShell 命令：{S(f, 41)}" + (IsOn(f, 45) ? "（管理员权限）" : ""),
            FCmd => !string.IsNullOrWhiteSpace(S(f, 52)) ? $"运行 cmd 脚本：{S(f, 52).Trim()}" : $"运行 cmd 命令：{S(f, 42)}" + (IsOn(f, 47) ? "（管理员权限）" : ""),
            FPy => !string.IsNullOrWhiteSpace(S(f, 53)) ? $"运行 Python 脚本：{S(f, 53).Trim()}" : $"运行 Python 命令：{S(f, 43)}" + (IsOn(f, 48) ? "（管理员权限）" : ""),
            FAu3 => !string.IsNullOrWhiteSpace(S(f, 54)) ? $"运行 AU3 脚本：{S(f, 54).Trim()}" : $"运行 AU3 命令：{S(f, 44)}" + (IsOn(f, 49) ? "（管理员权限）" : "") + (S(f, 50) == "x64" ? "（x64 位）" : ""),
            _ => func,
        };

        desc = desc.Trim();
        return desc.Length > 100 ? desc[..100] : desc;
    }

    /// <summary>字段数组编码为 <c>|</c> 分隔参数串（多行以 {CRLF} 占位）。</summary>
    public static string EncodeParams(string[] f)
    {
        var parts = new string[f.Length];
        for (int i = 0; i < f.Length; i++)
        {
            string v = S(f, i);
            parts[i] = v.Replace("\r\n", "{CRLF}").Replace("\r", "{CRLF}").Replace("\n", "{CRLF}");
        }
        return string.Join("|", parts);
    }

    /// <summary>解码参数串为字段数组（对齐 AU3 回填时的 {CRLF} / \n 还原）。</summary>
    public static string[] DecodeParams(string? encoded)    {
        var f = new string[FieldCount];
        for (int i = 0; i < f.Length; i++) f[i] = "";
        if (string.IsNullOrWhiteSpace(encoded)) return f;

        var parts = encoded.Split('|');
        for (int i = 0; i < parts.Length && i < f.Length; i++)
        {
            string v = parts[i].Replace("{CRLF}", Environment.NewLine);
            if (!v.Contains("\\")) v = v.Replace("\n", Environment.NewLine);
            f[i] = v;
        }
        return f;
    }

    /// <summary>
    /// 从既有命令正则回填字段（复刻 AU3 <c>_TODOFILLFROMCMD</c>），用于 Params 缺失的老数据兜底。
    /// 仅填充命令可解析出的字段，已有的非空字段不覆盖。
    /// </summary>
    public static void FillFromCommand(string func, string? cmd, string[] f)
    {
        if (string.IsNullOrWhiteSpace(cmd)) return;
        string s = cmd.Replace("{wimlib}", "");

        string? G(string pattern) =>
            Regex.Match(s, pattern, RegexOptions.IgnoreCase) is { Success: true } m ? m.Groups[1].Value : null;

        void Set(int i, string? v)
        {
            if (i < f.Length && !string.IsNullOrEmpty(v) && string.IsNullOrEmpty(f[i])) f[i] = v;
        }

        switch (func)
        {
            case FMount:
                Set(0, G("/ImageFile:\"([^\"]*)\""));
                Set(1, G("/Index:(\\d+)"));
                Set(2, G("/MountDir:\"([^\"]*)\""));
                break;
            case FConvert:
            {
                var m = Regex.Match(s, "export \"([^\"]*)\" \"([^\"]*)\"(?:\\s+(\\d+))?", RegexOptions.IgnoreCase);
                if (m.Success) { Set(3, m.Groups[1].Value); Set(5, m.Groups[2].Value); Set(4, m.Groups[3].Value); }
                Set(23, G("--compress=(\\S+)"));
                break;
            }
            case FInfo:
            {
                var m = Regex.Match(s, "info \"([^\"]*)\"(?:\\s+(\\d+))?", RegexOptions.IgnoreCase);
                if (m.Success) { Set(6, m.Groups[1].Value); Set(7, m.Groups[2].Value); }
                break;
            }
            case FCommit:
                Set(8, G("/MountDir:\"([^\"]*)\""));
                break;
            case FDiscard:
                Set(9, G("/MountDir:\"([^\"]*)\""));
                break;
            case FCapture:
            {
                var m = Regex.Match(s, "capture \"([^\"]*)\" \"([^\"]*)\"", RegexOptions.IgnoreCase);
                if (m.Success) { Set(10, m.Groups[1].Value); Set(11, m.Groups[2].Value); }
                Set(12, G("--name=\"([^\"]*)\""));
                Set(13, G("--description=\"([^\"]*)\""));
                break;
            }
            case FApply:
            {
                var m = Regex.Match(s, "apply \"([^\"]*)\"\\s+(\\d+)\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase);
                if (m.Success) { Set(14, m.Groups[1].Value); Set(15, m.Groups[2].Value); Set(16, m.Groups[3].Value); }
                break;
            }
            case FDeleteIdx:
            {
                var m = Regex.Match(s, "delete \"([^\"]*)\"\\s+(\\d+)", RegexOptions.IgnoreCase);
                if (m.Success) { Set(17, m.Groups[1].Value); Set(18, m.Groups[2].Value); }
                break;
            }
            case FRenameIdx:
            {
                var m = Regex.Match(s, "image-info \"([^\"]*)\"\\s+(\\d+)", RegexOptions.IgnoreCase);
                if (m.Success) { Set(19, m.Groups[1].Value); Set(20, m.Groups[2].Value); }
                Set(21, G("--image-name=\"([^\"]*)\""));
                Set(22, G("--image-description=\"([^\"]*)\""));
                break;
            }
            case FPs:
                StripCommand(s, "#ps1a#", "#ps1#", out string psBody, out bool psAdmin);
                Set(45, psAdmin ? "是" : "否");
                SplitFileBody(psBody, 51, 41, f);
                break;
            case FCmd:
                FillCmdCommand(s, f);
                break;
            case FPy:
                StripCommand(s, "#pya#", "#py#", out string pyBody, out bool pyAdmin);
                Set(48, pyAdmin ? "是" : "否");
                SplitFileBody(pyBody, 53, 43, f);
                break;
            case FAu3:
                FillAu3Command(s, f);
                break;
        }
    }

    /// <summary>剥离标签前缀，返回正文与是否管理员。</summary>
    private static void StripCommand(string s, string adminTag, string plainTag, out string body, out bool admin)
    {
        if (s.StartsWith(adminTag, StringComparison.Ordinal)) { body = s[adminTag.Length..]; admin = true; }
        else if (s.StartsWith(plainTag, StringComparison.Ordinal)) { body = s[plainTag.Length..]; admin = false; }
        else { body = s; admin = false; }
    }

    /// <summary>#FILE# 前缀 → 脚本路径字段；否则正文 → 命令内容字段。</summary>
    private static void SplitFileBody(string body, int fileField, int bodyField, string[] f)
    {
        if (body.StartsWith("#FILE#", StringComparison.Ordinal))
            SetField(f, fileField, body["#FILE#".Length..]);
        else
            SetField(f, bodyField, body);
    }

    private static void SetField(string[] f, int i, string v)
    {
        if (i < f.Length && string.IsNullOrEmpty(f[i])) f[i] = v;
    }

    /// <summary>cmd/hta/vbs 标签回填：类型、管理员、脚本路径或正文。</summary>
    private static void FillCmdCommand(string s, string[] f)
    {
        string? kind = null; bool admin = false; string? body = null;
        if (s.StartsWith("#htaa#", StringComparison.Ordinal)) { kind = "hta"; admin = true; body = s[6..]; }
        else if (s.StartsWith("#vbsa#", StringComparison.Ordinal)) { kind = "vbs"; admin = true; body = s[6..]; }
        else if (s.StartsWith("#bata#", StringComparison.Ordinal)) { kind = "cmd"; admin = true; body = s[6..]; }
        else if (s.StartsWith("#hta#", StringComparison.Ordinal)) { kind = "hta"; body = s[5..]; }
        else if (s.StartsWith("#vbs#", StringComparison.Ordinal)) { kind = "vbs"; body = s[5..]; }
        else if (s.StartsWith("#bat#", StringComparison.Ordinal)) { kind = "cmd"; body = s[5..]; }
        if (kind == null) return;
        SetField(f, 46, kind);
        SetField(f, 47, admin ? "是" : "否");
        SplitFileBody(body!, 52, 42, f);
    }

    /// <summary>AU3 标签回填：管理员、位宽、脚本路径或正文。</summary>
    private static void FillAu3Command(string s, string[] f)
    {
        bool admin = false; string? width = null; string? body = null;
        if (s.StartsWith("#au3ax#", StringComparison.Ordinal)) { admin = true; width = "x64"; body = s[7..]; }
        else if (s.StartsWith("#au3a#", StringComparison.Ordinal)) { admin = true; width = "x86"; body = s[6..]; }
        else if (s.StartsWith("#au3x#", StringComparison.Ordinal)) { width = "x64"; body = s[6..]; }
        else if (s.StartsWith("#au3#", StringComparison.Ordinal)) { width = "x86"; body = s[5..]; }
        if (body == null) return;
        SetField(f, 49, admin ? "是" : "否");
        SetField(f, 50, width!);
        SplitFileBody(body, 54, 44, f);
    }
}
