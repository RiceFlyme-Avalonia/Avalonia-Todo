using Avalonia.Controls;

namespace Todo.Views;

/// <summary>通用确认对话框：是 / 否。ShowDialog<bool> 返回 true=是，false=否。</summary>
public partial class ConfirmDialog : Window
{
    public string Message
    {
        get => lblMessage.Text ?? "";
        set => lblMessage.Text = value;
    }

    public ConfirmDialog()
    {
        InitializeComponent();
        btnYes.Click += (_, _) => Close(true);
        btnNo.Click += (_, _) => Close(false);
    }

    /// <summary>以模态方式弹出确认框，返回用户选择（true=是）。</summary>
    public static async Task<bool> ShowAsync(Window owner, string title, string message)
    {
        var dlg = new ConfirmDialog { Title = title, Message = message };
        return await dlg.ShowDialog<bool>(owner);
    }
}
