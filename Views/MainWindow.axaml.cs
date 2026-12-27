using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Todo.Core;

namespace Todo.Views;

public partial class MainWindow : Window
{
    private readonly TodoConfig _config = new();
    private readonly ObservableCollection<TodoItem> _todos = new();

    /// <summary>是否正在后台执行任务（执行期间禁用操作按钮）。</summary>
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();

        lstTodos.ItemsSource = _todos;
        LoadPersistedConfig();
        WireEvents();
        RefreshTip();
    }

    // ===================== 配置持久化 =====================

    private void LoadPersistedConfig()
    {
        var saved = TodoStore.Load();
        _config.Items = saved.Items;
        _todos.Clear();
        foreach (var t in _config.Items) _todos.Add(t);
    }

    private void SaveConfig()
    {
        _config.Items = _todos.ToList();
        TodoStore.Save(_config);
    }

    // ===================== 事件接线 =====================

    private void WireEvents()
    {
        btnAdd.Click += OnAddClick;
        btnRunSelected.Click += OnRunSelectedClick;

        radAll.Click += OnSelectAll;
        radNone.Click += OnSelectNone;
        radInv.Click += OnSelectInverse;

        ctxRun.Click += OnRunSelectedClick;
        ctxEdit.Click += OnEditClick;
        ctxCopy.Click += OnCopyClick;
        ctxUp.Click += OnMoveUpClick;
        ctxDown.Click += OnMoveDownClick;
        ctxDelete.Click += OnDeleteClick;
    }

    private void OnTodoCtxOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        bool hasSel = lstTodos.SelectedItem is TodoItem;
        ctxRun.IsEnabled = hasSel;
        ctxEdit.IsEnabled = hasSel;
        ctxCopy.IsEnabled = hasSel;
        ctxUp.IsEnabled = hasSel;
        ctxDown.IsEnabled = hasSel;
        ctxDelete.IsEnabled = hasSel;
    }

    // ===================== 清单操作 =====================

    private void OnAddClick(object? sender, RoutedEventArgs e) => OpenEditor(null);

    private void OnEditClick(object? sender, RoutedEventArgs e)
    {
        if (lstTodos.SelectedItem is not TodoItem item) return;
        OpenEditor(item);
    }

    /// <summary>在主窗内嵌覆盖层打开编辑器；editing 为 null 表示新增。</summary>
    private void OpenEditor(TodoItem? editing)
    {
        var editor = new TodoEditorDialog(editing);
        editor.Saved += OnEditorSaved;
        editorHost.Content = editor;
        editorOverlay.IsVisible = true;
    }

    private void OnEditorSaved(object? result)
    {
        editorHost.Content = null;
        editorOverlay.IsVisible = false;

        if (result is TodoItem t)
            _todos.Add(t);
        else if (result is not bool)
            return;

        SaveConfig();
        RefreshTip();
    }

    private void OnCopyClick(object? sender, RoutedEventArgs e)
    {
        if (lstTodos.SelectedItem is not TodoItem src) return;
        var copy = new TodoItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = src.Name + " - 副本",
            Desc = src.Desc,
            Command = src.Command,
            Func = src.Func,
            Params = src.Params,
        };
        int idx = _todos.IndexOf(src);
        _todos.Insert(idx + 1, copy);
        SaveConfig();
        RefreshTip();
    }

    private void OnMoveUpClick(object? sender, RoutedEventArgs e)
    {
        if (lstTodos.SelectedItem is not TodoItem item) return;
        int idx = _todos.IndexOf(item);
        if (idx <= 0) return;
        _todos.Move(idx, idx - 1);
        SaveConfig();
    }

    private void OnMoveDownClick(object? sender, RoutedEventArgs e)
    {
        if (lstTodos.SelectedItem is not TodoItem item) return;
        int idx = _todos.IndexOf(item);
        if (idx < 0 || idx >= _todos.Count - 1) return;
        _todos.Move(idx, idx + 1);
        SaveConfig();
    }

    private async void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (lstTodos.SelectedItem is not TodoItem item) return;
        var confirm = await ConfirmDialog.ShowAsync(this, "删除待办",
            $"确定删除待办「{item.Name}」吗？\n删除后不可恢复。");
        if (!confirm) return;
        _todos.Remove(item);
        SaveConfig();
        RefreshTip();
    }

    // ===================== 选择态 =====================

    private void OnSelectAll(object? sender, RoutedEventArgs e)
    {
        foreach (var t in _todos) t.IsChecked = true;
        radAll.IsChecked = false;
    }

    private void OnSelectNone(object? sender, RoutedEventArgs e)
    {
        foreach (var t in _todos) t.IsChecked = false;
        radNone.IsChecked = false;
    }

    private void OnSelectInverse(object? sender, RoutedEventArgs e)
    {
        foreach (var t in _todos) t.IsChecked = !t.IsChecked;
        radInv.IsChecked = false;
    }

    // ===================== 执行 =====================

    private async void OnRunSelectedClick(object? sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var picked = _todos.Where(t => t.IsChecked).ToList();
        if (picked.Count == 0)
        {
            AppendLog("请先在列表中勾选要执行的待办任务（点击待办前的复选框）。");
            return;
        }

        _busy = true;
        SetButtonsEnabled(false);
        txtLog.Clear();

        int fail = 0;
        await Task.Run(() =>
        {
            foreach (var item in picked)
            {
                int code = TodoRunner.Run(item, AppendLog);
                if (code != 0) fail++;
            }
        });

        string summary = fail == 0
            ? "本轮待办已全部执行成功。"
            : $"本轮待办执行结束（其中 {fail} 项失败或中断）。";
        AppendLog(summary);

        _busy = false;
        SetButtonsEnabled(true);
    }

    private void SetButtonsEnabled(bool enabled)
    {
        btnAdd.IsEnabled = enabled;
        btnRunSelected.IsEnabled = enabled;
    }

    // ===================== 提示与日志 =====================

    private void RefreshTip()
    {
        string tip = $"共 {_todos.Count} 条待办任务。";
        tip += _todos.Count > 0
            ? "勾选后点「顺序执行选中的待办」即可运行（按列表顺序执行）。"
            : "点「添加待办」创建第一条任务。";
        lblTip.Text = tip;
    }

    private void AppendLog(string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            txtLog.Text += message + Environment.NewLine;
        });
    }
}
