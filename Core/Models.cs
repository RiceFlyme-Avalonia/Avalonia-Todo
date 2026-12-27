using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Todo.Core;

/// <summary>
/// 待办事项条目。字段对齐 AU3 <c>uTodoUI.au3</c> / <c>uWinBase.au3</c> 的 TODO 持久化口径：
/// 名称 / 说明 / 命令 / 功能 / 参数。参数串由命令构建器按控件顺序以 <c>|</c> 分隔编码。
/// </summary>
public class TodoItem : INotifyPropertyChanged
{
    private bool _isChecked;

    /// <summary>清单内稳定标识（持久化用，避免重排后错乱；对齐 AU3 章节名「待办N」）。</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>待办名称（必填）。</summary>
    public string Name { get; set; } = "";

    /// <summary>简要说明（可自动生成，可手工覆盖）。</summary>
    public string Desc { get; set; } = "";

    /// <summary>构建后的命令行（带标签前缀，执行器据此解析类型/权限/位宽）。</summary>
    public string Command { get; set; } = "";

    /// <summary>功能类型名（如 挂载映像 / Powershell命令），用于回填命令构建器表单。</summary>
    public string Func { get; set; } = "";

    /// <summary>命令构建器各控件参数，<c>|</c> 分隔；多行文内以 {CRLF} 占位。</summary>
    public string Params { get; set; } = "";

    /// <summary>列表勾选态（不持久化，仅界面使用）。</summary>
    [JsonIgnore]
    public bool IsChecked
    {
        get => _isChecked;
        set { _isChecked = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>待办配置根（预留界面偏好；当前清单直接序列化 TodoItem 列表）。</summary>
public class TodoConfig
{
    /// <summary>待办事项清单（按列表顺序）。</summary>
    public List<TodoItem> Items { get; set; } = new();
}
