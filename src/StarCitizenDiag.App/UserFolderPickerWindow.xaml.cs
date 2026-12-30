using System.Windows;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App;

public partial class UserFolderPickerWindow : Window
{
    private readonly IReadOnlyList<UserFolderInfo> _folders;
    public UserFolderInfo? Selected { get; private set; }

    public UserFolderPickerWindow(IReadOnlyList<UserFolderInfo> folders)
    {
        InitializeComponent();
        _folders = folders;
        foreach (var folder in folders)
            FolderList.Items.Add($"{folder.Path}   ({folder.SizeMB} MB)");
        if (FolderList.Items.Count > 0)
            FolderList.SelectedIndex = 0;
    }

    private void Choose_Click(object sender, RoutedEventArgs e)
    {
        if (FolderList.SelectedIndex < 0)
            return;
        Selected = _folders[FolderList.SelectedIndex];
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
