using DCST4.ViewModels;
using System.Windows;

namespace DCST4
{
    /// <summary>The settings of the Performance tab, apart from the test and the mix. Nothing changes until OK.</summary>
    public partial class PerformanceSettingsDialog : Window
    {
        private readonly PerformanceSettingsViewModel _settings;

        public PerformanceSettingsDialog(PerformanceSettingsViewModel settings)
        {
            InitializeComponent();
            // Room for the title bar, the note and the buttons below the groups.
            SettingsScroller.MaxHeight = SystemParameters.WorkArea.Height - 160;
            _settings = settings;
            DataContext = settings;
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            var problem = _settings.Apply();
            if (problem != null)
            {
                MessageBox.Show(this, problem, "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            DialogResult = true;
        }

        private void BrowseDiskFolderButton_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select a folder on the disk to measure. DCST4 makes a folder in it and deletes it afterwards.",
                SelectedPath = _settings.DiskFolder,
            })
            {
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _settings.DiskFolder = dialog.SelectedPath;
                    DiskFolderBox.Text = dialog.SelectedPath;
                }
            }
        }
    }
}
