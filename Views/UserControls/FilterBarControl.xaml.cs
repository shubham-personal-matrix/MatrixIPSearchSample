using System.Windows;
using System.Windows.Controls;
using MatrixIPSearchTool.ViewModels;

namespace MatrixIPSearchTool.Views.UserControls
{
    public partial class FilterBarControl : UserControl
    {
        public FilterBarControl() => InitializeComponent();

        private MainViewModel? VM => Window.GetWindow(this)?.DataContext as MainViewModel;

        private void RbAll_Checked(object sender, System.Windows.RoutedEventArgs e)
        {
            var vm = VM; if (vm != null) vm.DeviceTypeFilter = DeviceTypeFilter.All;
        }

        private void RbCamera_Checked(object sender, System.Windows.RoutedEventArgs e)
        {
            var vm = VM; if (vm != null) vm.DeviceTypeFilter = DeviceTypeFilter.Camera;
        }

        private void RbNVR_Checked(object sender, System.Windows.RoutedEventArgs e)
        {
            var vm = VM; if (vm != null) vm.DeviceTypeFilter = DeviceTypeFilter.NVR;
        }
    }
}
