using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MatrixIPSearchTool.Models
{
    public enum DeviceStatus { Online, Uninitialized, Offline }
    public enum DeviceType   { Camera, NVR, Unknown }

    public class DeviceInfo : INotifyPropertyChanged
    {
        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public string IpAddress       { get; set; } = string.Empty;
        public string MacAddress      { get; set; } = string.Empty;
        public string Name            { get; set; } = string.Empty;
        public string BrandName       { get; set; } = string.Empty;
        public string Model           { get; set; } = string.Empty;
        public string FirmwareVersion { get; set; } = string.Empty;
        public string SerialNumber    { get; set; } = string.Empty;
        public DeviceType   Type      { get; set; } = DeviceType.Camera;
        public DeviceStatus Status    { get; set; } = DeviceStatus.Offline;
        public int  HttpPort          { get; set; } = 80;
        public int  SdkPort           { get; set; } = 37777;
        public bool IsDhcp            { get; set; }
        public string SubnetMask      { get; set; } = "255.255.255.0";
        public string Gateway         { get; set; } = string.Empty;
        public string Dns             { get; set; } = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class NetworkConfig
    {
        public string IpAddress      { get; set; } = string.Empty;
        public string SubnetMask     { get; set; } = string.Empty;
        public string Gateway        { get; set; } = string.Empty;
        public string PrimaryDns     { get; set; } = string.Empty;
        public string SecondaryDns   { get; set; } = string.Empty;
        public bool   DhcpEnabled    { get; set; }
        public string AdminPassword  { get; set; } = string.Empty;
        public string StartIpAddress { get; set; } = string.Empty;
    }
}
