using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.Services.Interfaces;

namespace MatrixIPSearchTool.Services
{
    public class NetworkConfigService : INetworkConfigService
    {
        public async Task ApplyAsync(List<DeviceInfo> devices, NetworkConfig config, string password, CancellationToken ct)
        {
            await Task.Delay(1500, ct); // simulate apply
            foreach (var d in devices)
            {
                d.IsDhcp = config.DhcpEnabled;
                d.IpAddress  = config.DhcpEnabled ? d.IpAddress : config.IpAddress;
                d.SubnetMask = config.SubnetMask;
                d.Gateway    = config.Gateway;
                d.Dns = config.PrimaryDns;
            }
        }
    }

    public class PasswordService : IPasswordService
    {
        public async Task SetPasswordAsync(List<DeviceInfo> devices, string newPassword, CancellationToken ct)
            => await Task.Delay(1000, ct);

        public async Task ChangePasswordAsync(DeviceInfo device, string currentPassword, string newPassword, CancellationToken ct)
            => await Task.Delay(1000, ct);
    }

    public class FirmwareService : IFirmwareService
    {
        public async Task UpgradeAsync(List<FirmwareUpgradeItem> items, string filePath, string password,
                                       bool useSameCredentials, CancellationToken cancellationToken)
        {
            foreach (var item in items)
            {
                item.Status = FirmwareUpgradeStatus.Uploading;
                item.Message = "Uploading firmware...";
                await Task.Delay(1500, cancellationToken);
                item.ProgressPercent = 50;

                item.Status = FirmwareUpgradeStatus.Rebooting;
                item.Message = "Rebooting device...";
                await Task.Delay(1000, cancellationToken);
                item.ProgressPercent = 100;

                item.Status = FirmwareUpgradeStatus.Success;
                item.Message = "Upgrade complete.";
            }
        }
    }

    public class ToastService : IToastService
    {
        private readonly System.Collections.ObjectModel.ObservableCollection<ToastMessage> _toasts;

        public ToastService(System.Collections.ObjectModel.ObservableCollection<ToastMessage> toasts)
            => _toasts = toasts;

        public void Show(string message, ToastType type, int durationMs = 4000)
        {
            var toast = new ToastMessage { Message = message, Type = type };
            System.Windows.Application.Current.Dispatcher.Invoke(() => _toasts.Add(toast));
            Task.Delay(durationMs).ContinueWith(_ =>
                System.Windows.Application.Current.Dispatcher.Invoke(() => _toasts.Remove(toast)));
        }
    }
}
