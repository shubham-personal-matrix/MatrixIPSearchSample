using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MatrixIPSearchTool.Models
{
    public enum FirmwareUpgradeStatus { Pending, Uploading, Rebooting, Success, AuthFailed, Failed }

    public class FirmwareUpgradeItem : INotifyPropertyChanged
    {
        public DeviceInfo Device { get; set; } = null!;
        public string FirmwareFileName { get; set; } = string.Empty;

        private FirmwareUpgradeStatus _status = FirmwareUpgradeStatus.Pending;
        public FirmwareUpgradeStatus Status
        {
            get => _status;
            set { _status = value; OnPropertyChanged(); OnPropertyChanged(nameof(StatusText)); }
        }

        private string _message = "Pending";
        public string Message
        {
            get => _message;
            set { _message = value; OnPropertyChanged(); }
        }

        private int _progressPercent;
        public int ProgressPercent
        {
            get => _progressPercent;
            set { _progressPercent = value; OnPropertyChanged(); }
        }

        public string StatusText => Status switch
        {
            FirmwareUpgradeStatus.Pending    => "⏳ Pending",
            FirmwareUpgradeStatus.Uploading  => "⬆ Uploading",
            FirmwareUpgradeStatus.Rebooting  => "🔄 Rebooting",
            FirmwareUpgradeStatus.Success    => "✓ Success",
            FirmwareUpgradeStatus.AuthFailed => "✗ Auth Failed",
            FirmwareUpgradeStatus.Failed     => "✗ Failed",
            _                                => "Unknown"
        };

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
