using System.Diagnostics;
using System.IO;
using System.Windows;

namespace MoveBreak
{
    internal partial class SetupWindow : Window
    {
        internal SetupWindow()
        {
            InitializeComponent();
            Destination.Text = Installation.Folder;
            VersionLabel.Text = $"Version {App.AppVersion}";
            Startup.IsChecked = AppSettings.Load().StartWithWindows;
            if (File.Exists(Installation.Executable))
            {
                Heading.Text = "Update MoveBreak";
                var installed = FileVersionInfo.GetVersionInfo(Installation.Executable);
                VersionLabel.Text = $"{installed.FileMajorPart}.{installed.FileMinorPart}.{installed.FileBuildPart} \u2192 {App.AppVersion}";
                Install.Content = "Update";
                Notice.Text = "Updating will close MoveBreak. Save any open settings first.";
                Launch.Content = "Launch MoveBreak after updating";
                StartMenu.IsChecked = File.Exists(Installation.MenuLink);
                Desktop.IsChecked = File.Exists(Installation.DesktopLink);
            }
        }

        private void OnInstall(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}
