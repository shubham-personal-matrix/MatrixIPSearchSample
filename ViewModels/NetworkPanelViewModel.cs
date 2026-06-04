using MatrixIPSearchTool.Helpers;
using System.ComponentModel;
using System.Windows.Input;
using MatrixIPSearchTool.Commands;
using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.Services.Interfaces;
using MatrixIPSearchTool.ViewModels.Base;
using System.Collections.Generic;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;

namespace MatrixIPSearchTool.ViewModels
{
    public class NetworkPanelViewModel : ViewModelBase, IDataErrorInfo
    {
        private readonly INetworkConfigService _networkConfigService;
        private readonly IToastService         _toastService;

        private List<DeviceInfo> _devices = new();

        private bool _isBulkMode;
        public bool IsBulkMode
        {
            get => _isBulkMode;
            private set => SetField(ref _isBulkMode, value);
        }

        private string _panelTitle = "Network Configuration";
        public string PanelTitle
        {
            get => _panelTitle;
            set => SetField(ref _panelTitle, value);
        }

        private bool _isDhcp;
        public bool IsDhcp
        {
            get => _isDhcp;
            set
            {
                SetField(ref _isDhcp, value);
                OnPropertyChanged(nameof(IsStaticEnabled));
            }
        }

        public bool IsStaticEnabled => !IsDhcp;

        private string _ipAddress = string.Empty;
        public string IpAddress
        {
            get => _ipAddress;
            set { SetField(ref _ipAddress, value); OnPropertyChanged(nameof(Error)); }
        }

        private string _subnetMask = "255.255.255.0";
        public string SubnetMask
        {
            get => _subnetMask;
            set => SetField(ref _subnetMask, value);
        }

        private string _gateway = string.Empty;
        public string Gateway
        {
            get => _gateway;
            set => SetField(ref _gateway, value);
        }


        private string _primaryDns = string.Empty;
        public string PrimaryDns
        {
            get => _primaryDns;
            set => SetField(ref _primaryDns, value);
        }

        private string _secondaryDns = string.Empty;
        public string SecondaryDns
        {
            get => _secondaryDns;
            set => SetField(ref _secondaryDns, value);
        }

        private string _adminPassword = string.Empty;
        public string AdminPassword
        {
            get => _adminPassword;
            set => SetField(ref _adminPassword, value);
        }

        private bool _isApplying;
        public bool IsApplying
        {
            get => _isApplying;
            set => SetField(ref _isApplying, value);
        }

        public ICommand ApplyCommand { get; }
        public ICommand CloseCommand { get; }

        public event Action? CloseRequested;

        public NetworkPanelViewModel(INetworkConfigService networkConfigService, IToastService toastService)
        {
            _networkConfigService = networkConfigService;
            _toastService         = toastService;

            ApplyCommand = new AsyncRelayCommand(_ => ApplyAsync(), _ => !IsApplying);
            CloseCommand = new RelayCommand(_ => CloseRequested?.Invoke());
        }

        public void LoadDevices(List<DeviceInfo> devices)
        {
            _devices   = devices;
            IsBulkMode = devices.Count > 1;

            PanelTitle = IsBulkMode
                ? $"Network Config — {devices.Count} devices"
                : $"Network Config — {devices.FirstOrDefault()?.Name ?? "Device"}";

            var first = devices.FirstOrDefault();
            if (first != null)
            {
                IsDhcp     = first.IsDhcp;
                IpAddress  = IsBulkMode ? string.Empty : first.IpAddress;
                SubnetMask = first.SubnetMask;
                Gateway    = first.Gateway;
                PrimaryDns  = first.Dns;
            }

            AdminPassword = string.Empty;
        }

        private async Task ApplyAsync()
        {
            if (this[nameof(IpAddress)] != string.Empty && !IsDhcp)
            {
                _toastService.Show("Please enter a valid IP address.", ToastType.Warning);
                return;
            }

            IsApplying = true;
            try
            {
                var config = new NetworkConfig
                {
                    DhcpEnabled = IsDhcp,
                    IpAddress  = IpAddress,
                    SubnetMask = SubnetMask,
                    Gateway    = Gateway,
                    PrimaryDns = "",
                    SecondaryDns = ""
                };
                await _networkConfigService.ApplyAsync(_devices, config, AdminPassword, CancellationToken.None);
                _toastService.Show("Network config applied successfully.", ToastType.Success);
                CloseRequested?.Invoke();
            }
            catch (Exception ex)
            {
                _toastService.Show($"Apply failed: {ex.Message}", ToastType.Error);
            }
            finally { IsApplying = false; }
        }

        // IDataErrorInfo
        public string Error => string.Empty;
        public string this[string columnName]
        {
            get
            {
                if (columnName == nameof(IpAddress) && !IsDhcp && !IsBulkMode)
                {
                    if (string.IsNullOrWhiteSpace(IpAddress))
                        return "IP address is required.";
                    if (!IPAddressHelper.IsValid(IpAddress))
                        return "Enter a valid IPv4 address.";
                }
                return string.Empty;
            }
        }
    }
}
