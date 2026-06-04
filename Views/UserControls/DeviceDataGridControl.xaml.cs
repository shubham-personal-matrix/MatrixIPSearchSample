using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.ViewModels;

namespace MatrixIPSearchTool.Views.UserControls
{
    public partial class DeviceDataGridControl : UserControl
    {
        public DeviceDataGridControl()
        {
            InitializeComponent();
        }

        private MainViewModel? GetVM()
            => DataContext as MainViewModel
            ?? Window.GetWindow(this)?.DataContext as MainViewModel;

        private void DeviceGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var vm = GetVM();
            if (vm == null) return;

            foreach (DeviceInfo item in e.RemovedItems.OfType<DeviceInfo>())
            {
                vm.SelectedDevices.Remove(item);
                item.IsSelected = false;
            }
            foreach (DeviceInfo item in e.AddedItems.OfType<DeviceInfo>())
            {
                if (!vm.SelectedDevices.Contains(item))
                {
                    vm.SelectedDevices.Add(item);
                    item.IsSelected = true;
                }
            }
        }

        private void SelectAllBox_Click(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox cb)
            {
                if (cb.IsChecked == true)
                    DeviceGrid.SelectAll();
                else
                    DeviceGrid.UnselectAll();
            }
        }
    }
}
