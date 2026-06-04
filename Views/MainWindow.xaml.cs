using System.Windows;
using MatrixIPSearchTool.ViewModels;

namespace MatrixIPSearchTool.Views
{
    public partial class MainWindow : Window
    {
        public MainWindow(MainViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
        }
    }
}
