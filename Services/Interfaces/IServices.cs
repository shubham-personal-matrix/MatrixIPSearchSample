using MatrixIPSearchTool.Models;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MatrixIPSearchTool.Services.Interfaces
{
    public interface IDeviceScanService
    {
        bool IsScanning { get; }

        /// <summary>
        /// Runs ONVIF WS-Discovery + UPnP SSDP multicast on every active NIC,
        /// then enriches each discovered endpoint via its ONVIF Device Service.
        /// Progress callback fires each time a new device is confirmed (for live
        /// "devices appearing as found" UX).
        /// </summary>
        Task<IReadOnlyList<DeviceInfo>> ScanAsync(
            CancellationToken cancellationToken,
            System.Action<DeviceInfo>? onDeviceFound = null);
    }

    public interface INetworkConfigService
    {
        Task ApplyAsync(List<DeviceInfo> devices, NetworkConfig config,
                        string password, CancellationToken ct);
    }

    public interface IPasswordService
    {
        Task SetPasswordAsync(List<DeviceInfo> devices, string newPassword, CancellationToken ct);
        Task ChangePasswordAsync(DeviceInfo device, string currentPassword,
                                 string newPassword, CancellationToken ct);
    }

    public interface IFirmwareService
    {
        Task UpgradeAsync(List<FirmwareUpgradeItem> items, string filePath,
                          string password, bool useSameCredentials,
                          CancellationToken cancellationToken);
    }

    public interface IDialogService
    {
        Task ShowSetPasswordAsync(List<DeviceInfo> devices);
        Task ShowChangePasswordAsync(DeviceInfo device);
        Task ShowFirmwareUpgradeAsync(List<DeviceInfo> devices);
    }

    public interface IToastService
    {
        void Show(string message, ToastType type, int durationMs = 4000);
    }
}
