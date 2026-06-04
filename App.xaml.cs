using System;
using System.Collections.ObjectModel;
using System.Windows;
using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.Services;
using MatrixIPSearchTool.Services.Interfaces;
using MatrixIPSearchTool.ViewModels;
using MatrixIPSearchTool.Views;
using Microsoft.Extensions.DependencyInjection;

namespace MatrixIPSearchTool
{
    public partial class App : Application
    {
        public static IServiceProvider Services { get; private set; } = null!;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var toasts = new ObservableCollection<ToastMessage>();

            Services = new ServiceCollection()
                // Services
                .AddSingleton<IDeviceScanService, DeviceScanService>()
                .AddSingleton<INetworkConfigService, NetworkConfigService>()
                .AddSingleton<IPasswordService, PasswordService>()
                .AddSingleton<IFirmwareService, FirmwareService>()
                .AddSingleton<IDialogService, DialogService>()
                .AddSingleton<IToastService>(new ToastService(toasts))
                // Shared toast collection
                .AddSingleton(toasts)
                // ViewModels
                .AddTransient<NetworkPanelViewModel>()
                .AddTransient<SearchSettingsViewModel>()
                .AddSingleton<MainViewModel>()
                // Views
                .AddSingleton<MainWindow>()
                .BuildServiceProvider();

            Services.GetRequiredService<MainWindow>().Show();
        }
    }
}
