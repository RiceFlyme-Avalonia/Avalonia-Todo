using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Todo.Core;

namespace Todo.Views;

/// <summary>
/// 待办添加/编辑对话框：复刻 AU3 <c>_TODOADDGUI</c> 命令构建器。
/// 三大类（映像管理 / 文件管理 / 运行命令）联动切换表单页，收集字段后由 <see cref="TodoCommandBuilder"/> 生成命令。
/// </summary>
public partial class TodoEditorDialog : UserControl
{
    private enum FieldKind { Text, Multi, Check, Combo }
    private enum Browse { None, Wim, Esd, Dir, SaveImage, FileMulti, Ps1, Bat, Py, Au3 }

    private sealed record FieldDef(
        int Index, string Label, FieldKind Kind, Browse Browse,
        string[]? Options = null, int IndexField = -1, string? Default = null);

    private readonly TodoItem? _editing;
    private readonly string[] _fields = new string[TodoCommandBuilder.FieldCount];
    private readonly Dictionary<int, Control> _fieldControls = new();

    /// <summary>保存完成事件：新增返回 <see cref="TodoItem"/>；编辑返回 true。</summary>
    public event Action<object?>? Saved;

    /// <summary>名称/说明是否被用户手工改过；未改过则随功能自动填充（对齐 AU3 BNAMECUSTOM/BDESCCUSTOM）。</summary>
    private bool _nameCustom, _descCustom;
    private bool _suppressName, _suppressDesc;

    /// <summary>UserControl 无 StorageProvider，从顶层窗口取。</summary>
    private IStorageProvider? StorageProvider => TopLevel.GetTopLevel(this)?.StorageProvider;

    private static readonly Dictionary<string, FieldDef[]> FormByFunc = new()
    {
        // ===== 映像管理 =====
        [TodoCommandBuilder.FMount] = new[]
        {
            new FieldDef(0, "源映像路径", FieldKind.Text, Browse.Wim, IndexField: 1),
            new FieldDef(1, "索引", FieldKind.Combo, Browse.None),
            new FieldDef(2, "挂载路径", FieldKind.Text, Browse.Dir),
        },
        [TodoCommandBuilder.FConvert] = new[]
        {
            new FieldDef(3, "源映像路径", FieldKind.Text, Browse.Esd, IndexField: 4),
            new FieldDef(4, "索引", FieldKind.Combo, Browse.None),
            new FieldDef(23, "压缩率", FieldKind.Combo, Browse.None, new[] { "none", "fast", "normal", "max", "lzms" }, Default: "fast"),
            new FieldDef(5, "新映像路径", FieldKind.Text, Browse.SaveImage),
        },
        [TodoCommandBuilder.FInfo] = new[]
        {
            new FieldDef(6, "源映像路径", FieldKind.Text, Browse.Esd, IndexField: 7),
            new FieldDef(7, "索引", FieldKind.Combo, Browse.None),
        },
        [TodoCommandBuilder.FCommit] = new[]
        {
            new FieldDef(8, "挂载路径", FieldKind.Text, Browse.Dir),
        },
        [TodoCommandBuilder.FDiscard] = new[]
        {
            new FieldDef(9, "挂载路径", FieldKind.Text, Browse.Dir),
        },
        [TodoCommandBuilder.FCapture] = new[]
        {
            new FieldDef(10, "源文件夹", FieldKind.Text, Browse.Dir),
            new FieldDef(11, "新建映像路径", FieldKind.Text, Browse.SaveImage),
            new FieldDef(12, "名称", FieldKind.Text, Browse.None),
            new FieldDef(13, "描述", FieldKind.Text, Browse.None),
        },
        [TodoCommandBuilder.FApply] = new[]
        {
            new FieldDef(14, "源映像路径", FieldKind.Text, Browse.Esd, IndexField: 15),
            new FieldDef(15, "索引", FieldKind.Combo, Browse.None),
            new FieldDef(16, "释放路径", FieldKind.Text, Browse.Dir),
        },
        [TodoCommandBuilder.FDeleteIdx] = new[]
        {
            new FieldDef(17, "源映像路径", FieldKind.Text, Browse.Esd, IndexField: 18),
            new FieldDef(18, "索引", FieldKind.Combo, Browse.None),
        },
        [TodoCommandBuilder.FRenameIdx] = new[]
        {
            new FieldDef(19, "源映像路径", FieldKind.Text, Browse.Esd, IndexField: 20),
            new FieldDef(20, "索引", FieldKind.Combo, Browse.None),
            new FieldDef(21, "名称", FieldKind.Text, Browse.None),
            new FieldDef(22, "描述", FieldKind.Text, Browse.None),
        },

        // ===== 文件管理 =====
        [TodoCommandBuilder.FCopyFile] = new[]
        {
            new FieldDef(24, "源文件路径", FieldKind.Text, Browse.FileMulti),
            new FieldDef(25, "目标文件路径", FieldKind.Text, Browse.SaveImage),
            new FieldDef(26, "覆盖已存在的文件", FieldKind.Check, Browse.None),
            new FieldDef(27, "创建目标目录", FieldKind.Check, Browse.None),
        },
        [TodoCommandBuilder.FCopyDir] = new[]
        {
            new FieldDef(28, "源文件夹路径", FieldKind.Text, Browse.Dir),
            new FieldDef(29, "目标文件夹路径", FieldKind.Text, Browse.Dir),
            new FieldDef(30, "覆盖已存在的文件", FieldKind.Check, Browse.None),
        },
        [TodoCommandBuilder.FMoveFile] = new[]
        {
            new FieldDef(31, "源文件路径", FieldKind.Text, Browse.FileMulti),
            new FieldDef(32, "目标文件路径", FieldKind.Text, Browse.SaveImage),
            new FieldDef(33, "覆盖已存在的文件", FieldKind.Check, Browse.None),
            new FieldDef(34, "创建目标目录", FieldKind.Check, Browse.None),
        },
        [TodoCommandBuilder.FMoveDir] = new[]
        {
            new FieldDef(35, "源文件夹路径", FieldKind.Text, Browse.Dir),
            new FieldDef(36, "目标文件夹路径", FieldKind.Text, Browse.Dir),
            new FieldDef(37, "覆盖已存在的文件", FieldKind.Check, Browse.None),
        },
        [TodoCommandBuilder.FWriteFile] = new[]
        {
            new FieldDef(38, "文件路径", FieldKind.Text, Browse.None),
            new FieldDef(39, "文本数据", FieldKind.Multi, Browse.None),
        },
        [TodoCommandBuilder.FMkDir] = new[]
        {
            new FieldDef(40, "文件夹路径", FieldKind.Text, Browse.None),
        },

        // ===== 运行命令 =====
        [TodoCommandBuilder.FPs] = new[]
        {
            new FieldDef(51, "脚本路径", FieldKind.Text, Browse.Ps1),
            new FieldDef(41, "命令内容", FieldKind.Multi, Browse.None),
            new FieldDef(45, "管理员权限", FieldKind.Check, Browse.None),
        },
        [TodoCommandBuilder.FCmd] = new[]
        {
            new FieldDef(52, "脚本路径", FieldKind.Text, Browse.Bat),
            new FieldDef(42, "命令内容", FieldKind.Multi, Browse.None),
            new FieldDef(46, "脚本类型", FieldKind.Combo, Browse.None, new[] { "cmd", "bat", "hta", "com", "vbs" }, Default: "cmd"),
            new FieldDef(47, "管理员权限", FieldKind.Check, Browse.None),
        },
        [TodoCommandBuilder.FPy] = new[]
        {
            new FieldDef(53, "脚本路径", FieldKind.Text, Browse.Py),
            new FieldDef(43, "命令内容", FieldKind.Multi, Browse.None),
            new FieldDef(48, "管理员权限", FieldKind.Check, Browse.None),
        },
        [TodoCommandBuilder.FAu3] = new[]
        {
            new FieldDef(54, "脚本路径", FieldKind.Text, Browse.Au3),
            new FieldDef(44, "命令内容", FieldKind.Multi, Browse.None),
            new FieldDef(49, "管理员权限", FieldKind.Check, Browse.None),
            new FieldDef(50, "位宽", FieldKind.Combo, Browse.None, new[] { "x86", "x64" }, Default: "x86"),
        },
    };

    private static readonly (string Category, string[] Funcs)[] Categories =
    {
        ("映像管理", TodoCommandBuilder.ImageFuncs),
        ("文件管理", TodoCommandBuilder.FileFuncs),
        ("运行命令", TodoCommandBuilder.CmdFuncs),
    };

    public TodoEditorDialog()
    {
        InitializeComponent();
        WireEvents();
        InitForm();
    }

    /// <summary>编辑模式：传入待办条目；新增模式传 null。</summary>
    public TodoEditorDialog(TodoItem? editing) : this()
    {
        _editing = editing;
        if (editing == null) return;

        // 回填字段参数；功能类型缺失时从命令标签识别
        string func = string.IsNullOrWhiteSpace(editing.Func)
            ? TodoCommandBuilder.FuncFromCommand(editing.Command)
            : editing.Func;
        var fields = TodoCommandBuilder.DecodeParams(editing.Params);
        TodoCommandBuilder.FillFromCommand(func, editing.Command, fields); // 老数据命令兜底回填
        for (int i = 0; i < fields.Length; i++) _fields[i] = fields[i];

        SelectFunc(func);

        txtName.Text = editing.Name;
        txtDesc.Text = editing.Desc;
        _nameCustom = _descCustom = true;
        btnSave.Content = "保存修改并返回待办事项";
    }

    private void CloseEditor(object? result)
    {
        IsVisible = false;
        Saved?.Invoke(result);
    }

    private void WireEvents()
    {
        cmbCategory.SelectionChanged += OnCategoryChanged;
        cmbFunc.SelectionChanged += OnFuncChanged;
        txtName.TextChanged += (_, _) => { if (!_suppressName) _nameCustom = true; };
        txtDesc.TextChanged += (_, _) => { if (!_suppressDesc) _descCustom = true; };
        btnCancel.Click += (_, _) => CloseEditor(null);
        btnSave.Click += OnSaveClick;
    }

    private void InitForm()
    {
        cmbCategory.ItemsSource = Categories.Select(c => c.Category).ToList();
        cmbCategory.SelectedIndex = 0;
    }

    private void OnCategoryChanged(object? sender, SelectionChangedEventArgs e)
    {
        var cat = cmbCategory.SelectedItem as string ?? Categories[0].Category;
        var pair = Categories.First(c => c.Category == cat);
        cmbFunc.ItemsSource = pair.Funcs;
        cmbFunc.SelectedIndex = 0;
    }

    private void OnFuncChanged(object? sender, SelectionChangedEventArgs e) => RebuildForm();

    private string CurrentFunc => cmbFunc.SelectedItem as string ?? TodoCommandBuilder.ImageFuncs[0];

    private void SelectFunc(string func)
    {
        var pair = Categories.FirstOrDefault(c => c.Funcs.Contains(func));
        if (pair.Category == null) pair = Categories[0];
        cmbCategory.SelectedIndex = Array.IndexOf(Categories.Select(c => c.Category).ToArray(), pair.Category);
        cmbFunc.ItemsSource = pair.Funcs;
        cmbFunc.SelectedItem = func;
        RebuildForm();
    }

    /// <summary>按当前功能重建表单控件行，并回填已有字段值。</summary>
    private void RebuildForm()
    {
        formPanel.Children.Clear();
        _fieldControls.Clear();

        if (!FormByFunc.TryGetValue(CurrentFunc, out var defs)) return;

        foreach (var def in defs)
        {
            Control control = def.Kind switch
            {
                FieldKind.Multi => new TextBox
                {
                    AcceptsReturn = true,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                    MinHeight = 110,
                    Text = _fields[def.Index],
                },
                FieldKind.Check => new CheckBox
                {
                    Content = def.Label,
                    IsChecked = _fields[def.Index] == "是",
                },
                FieldKind.Combo => new ComboBox
                {
                    IsEditable = true,
                    MinHeight = 28,
                    ItemsSource = def.Options,
                    SelectedItem = Preset(def),
                },
                _ => new TextBox { Text = _fields[def.Index] },
            };

            _fieldControls[def.Index] = control;

            if (def.Kind == FieldKind.Check)
            {
                formPanel.Children.Add(control);
                continue;
            }

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("110,*,Auto"),
                ColumnSpacing = 10,
            };
            var label = new TextBlock { Text = def.Label, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            Grid.SetColumn(label, 0);
            Grid.SetColumn(control, 1);
            row.Children.Add(label);
            row.Children.Add(control);

            if (def.Browse != Browse.None)
            {
                var btn = new Button { Classes = { "FlatButton" }, Content = "浏览…", Padding = new Thickness(12, 6), MinWidth = 80 };
                var defCapture = def;
                btn.Click += async (_, _) => await OnBrowseClick(defCapture);
                Grid.SetColumn(btn, 2);
                row.Children.Add(btn);
            }

            formPanel.Children.Add(row);
        }

        // 放弃并卸载页：附加「卸载所有已挂载映像」动作按钮（对齐 AU3 B5B）
        if (CurrentFunc == TodoCommandBuilder.FDiscard)
        {
            var unmountBtn = new Button
            {
                Classes = { "FlatButton" },
                Content = "卸载所有已挂载映像",
                Padding = new Thickness(12, 8),
                MinWidth = 220,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            };
            unmountBtn.Click += async (_, _) => await OnUnmountAllClick();
            formPanel.Children.Add(unmountBtn);
        }

        RefreshDefaults();
    }

    /// <summary>Combo 回填值：优先已有字段，缺省取表单默认值。</summary>
    private string? Preset(FieldDef def)
    {
        string v = def.Index < _fields.Length ? _fields[def.Index] : "";
        return !string.IsNullOrEmpty(v) ? v : def.Default;
    }

    /// <summary>未手工改过的名称/说明随当前功能与字段自动刷新（对齐 AU3 切换功能后的默认回填）。</summary>
    private void RefreshDefaults()
    {
        if (!_nameCustom)
        {
            _suppressName = true;
            txtName.Text = CurrentFunc;
            _suppressName = false;
        }
        if (!_descCustom)
        {
            _suppressDesc = true;
            txtDesc.Text = TodoCommandBuilder.AutoDesc(CurrentFunc, _fields);
            _suppressDesc = false;
        }
    }

    private async Task OnBrowseClick(FieldDef def)
    {
        string? picked = def.Browse switch
        {
            Browse.Wim => await PickFile(new[] { new FilePickerFileType("WIM 映像") { Patterns = new[] { "*.wim" } } }, false),
            Browse.Esd => await PickFile(new[] { new FilePickerFileType("WIM/ESD 映像") { Patterns = new[] { "*.wim", "*.esd" } } }, false),
            Browse.SaveImage => await PickSaveImage(),
            Browse.FileMulti => await PickFile(new[] { new FilePickerFileType("所有文件") { Patterns = new[] { "*.*" } } }, true),
            Browse.Ps1 => await PickFile(new[] { new FilePickerFileType("PowerShell 脚本") { Patterns = new[] { "*.ps1" } } }, false),
            Browse.Bat => await PickFile(new[] { new FilePickerFileType("脚本文件") { Patterns = new[] { "*.cmd", "*.bat", "*.hta", "*.com", "*.vbs" } } }, false),
            Browse.Py => await PickFile(new[] { new FilePickerFileType("Python 脚本") { Patterns = new[] { "*.py" } } }, false),
            Browse.Au3 => await PickFile(new[] { new FilePickerFileType("AU3 脚本") { Patterns = new[] { "*.au3" } } }, false),
            _ => await PickFolder(),
        };

        if (!string.IsNullOrWhiteSpace(picked) && _fieldControls.TryGetValue(def.Index, out var control))
        {
            if (control is TextBox tb) tb.Text = picked;
            else if (control is ComboBox cb) cb.SelectedItem = picked;
        }

        // 映像类浏览：读取索引列表填充关联索引下拉（对齐 AU3 _TODOPICKIMAGE）
        if (def.IndexField >= 0 && !string.IsNullOrWhiteSpace(picked) &&
            _fieldControls.TryGetValue(def.IndexField, out var idxControl) && idxControl is ComboBox idxCombo)
        {
            var indexes = WimIndexReader.ReadIndexes(picked);
            var items = new List<string>();
            bool allowAll = CurrentFunc is TodoCommandBuilder.FConvert or TodoCommandBuilder.FInfo;
            if (allowAll) items.Add("All");
            items.AddRange(indexes.Select(i => $"{i.Idx} - {i.Name}"));
            idxCombo.ItemsSource = items;
            string current = _fields[def.IndexField];
            idxCombo.SelectedItem = string.IsNullOrEmpty(current) ? (items.Count > 0 ? items[0] : null) : current;
        }

        if (!string.IsNullOrWhiteSpace(picked))
        {
            _fields[def.Index] = picked;
            RefreshDefaults();
        }
    }

    private async Task<string?> PickFile(IReadOnlyList<FilePickerFileType> filters, bool multi)
    {
        var sp = StorageProvider;
        if (sp == null) return null;
        var opts = new FilePickerOpenOptions { FileTypeFilter = filters, AllowMultiple = multi, Title = "选择文件" };
        var files = await sp.OpenFilePickerAsync(opts);
        if (files.Count == 0) return null;
        if (!multi) return files[0].Path.LocalPath;
        // 多选：路径加引号空格分隔，对齐 AU3 多文件命令
        return string.Join(" ", files.Select(f => "\"" + f.Path.LocalPath + "\""));
    }

    private async Task<string?> PickSaveImage()
    {
        var sp = StorageProvider;
        if (sp == null) return null;
        var opts = new FilePickerSaveOptions
        {
            Title = "选择保存位置",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("映像文件") { Patterns = new[] { "*.wim", "*.esd" } },
            },
        };
        var file = await sp.SaveFilePickerAsync(opts);
        return file?.Path.LocalPath;
    }

    private async Task OnUnmountAllClick()
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner == null) return;
        var confirm = await ConfirmDialog.ShowAsync(owner, "放弃并卸载",
            "即将放弃并卸载当前系统所有已挂载的 WIM 映像。\n未提交的更改将丢失，确定继续吗？");
        if (!confirm) return;

        int code = TodoRunner.DiscardAllMounted(_ => { });
        string msg = code == 0
            ? "所有已挂载的 WIM 映像已放弃并卸载。"
            : $"卸载操作未完全成功（退出码 {code}）。\n如无管理员权限，请右键以管理员身份运行工具箱后重试。";
        await ConfirmDialog.ShowAsync(owner, "放弃并卸载", msg);
    }

    private async Task<string?> PickFolder()
    {
        var sp = StorageProvider;
        if (sp == null) return null;
        var opts = new FolderPickerOpenOptions { Title = "选择文件夹", AllowMultiple = false };
        var folders = await sp.OpenFolderPickerAsync(opts);
        return folders.Count == 0 ? null : folders[0].Path.LocalPath;
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        // 收集字段
        foreach (var kv in _fieldControls)
        {
            _fields[kv.Key] = kv.Value switch
            {
                CheckBox chk => chk.IsChecked == true ? "是" : "否",
                ComboBox cb => cb.SelectedItem as string ?? "",
                TextBox tb => tb.Text ?? "",
                _ => "",
            };
        }

        string func = CurrentFunc;
        string cmd = TodoCommandBuilder.BuildCommand(func, _fields, out string error);
        if (!string.IsNullOrEmpty(error))
        {
            var owner = TopLevel.GetTopLevel(this) as Window;
            if (owner != null)
                _ = ConfirmDialog.ShowAsync(owner, "添加待办", error);
            return;
        }

        string name = (txtName.Text ?? "").Trim();
        if (string.IsNullOrEmpty(name)) name = func; // 名称留空时默认取功能名（对齐 AU3）

        string desc = (txtDesc.Text ?? "").Trim();
        if (string.IsNullOrEmpty(desc)) desc = TodoCommandBuilder.AutoDesc(func, _fields);

        if (_editing != null)
        {
            _editing.Name = name;
            _editing.Desc = desc;
            _editing.Command = cmd;
            _editing.Func = func;
            _editing.Params = TodoCommandBuilder.EncodeParams(_fields);
        }
        else
        {
            var item = new TodoItem
            {
                Name = name,
                Desc = desc,
                Command = cmd,
                Func = func,
                Params = TodoCommandBuilder.EncodeParams(_fields),
            };
            CloseEditor(item);
            return;
        }

        CloseEditor(true);
    }
}
