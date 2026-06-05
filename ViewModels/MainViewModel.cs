using System.Linq;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using MatrixIPSearchTool.Commands;
using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.Services.Interfaces;
using MatrixIPSearchTool.ViewModels.Base;
using System.Threading.Tasks;
using System.Threading;
using System;

namespace MatrixIPSearchTool.ViewModels
{
    public enum DeviceTypeFilter { All, Camera, NVR }

    public class MainViewModel : ViewModelBase
    {
        private readonly IDeviceScanService _scanService;
        private readonly IDialogService     _dialogService;
        private readonly IToastService      _toastService;

        public ObservableCollection<DeviceInfo>  Devices         { get; } = new();
        public ObservableCollection<DeviceInfo>  SelectedDevices { get; } = new();
        public ObservableCollection<ToastMessage> Toasts         { get; }

        private readonly CollectionViewSource _devicesViewSource;
        public ICollectionView DevicesView => _devicesViewSource.View;

        private bool _isScanning;
        public bool IsScanning
        {
            get => _isScanning;
            set
            {
                SetField(ref _isScanning, value);
                ((AsyncRelayCommand)RefreshCommand).RaiseCanExecuteChanged();
            }
        }

        private string _scanStatusText = string.Empty;
        public string ScanStatusText
        {
            get => _scanStatusText;
            set => SetField(ref _scanStatusText, value);
        }


        private string _searchText = string.Empty;
        public string SearchText
        {
            get => _searchText;
            set { SetField(ref _searchText, value); DevicesView.Refresh(); }
        }

        private DeviceTypeFilter _deviceTypeFilter = DeviceTypeFilter.All;
        public DeviceTypeFilter DeviceTypeFilter
        {
            get => _deviceTypeFilter;
            set { SetField(ref _deviceTypeFilter, value); DevicesView.Refresh(); }
        }

        public int OnlineCount   => Devices.Count(d => d.Status == DeviceStatus.Online);
        public int SelectedCount => SelectedDevices.Count;

        private bool _isPanelOpen;
        public bool IsPanelOpen
        {
            get => _isPanelOpen;
            set => SetField(ref _isPanelOpen, value);
        }

        public NetworkPanelViewModel PanelViewModel { get; }

        private bool _isSettingsFlyoutOpen;
        public bool IsSettingsFlyoutOpen
        {
            get => _isSettingsFlyoutOpen;
            set => SetField(ref _isSettingsFlyoutOpen, value);
        }

        public SearchSettingsViewModel SearchSettingsViewModel { get; }

        public ICommand RefreshCommand         { get; }
        public ICommand ModifyNetworkCommand   { get; }
        public ICommand SetPasswordCommand     { get; }
        public ICommand UpgradeFirmwareCommand { get; }
        public ICommand OpenWebUICommand       { get; }
        public ICommand ToggleSettingsCommand  { get; }
        public ICommand ClearSearchCommand     { get; }

        // Window chrome commands (bound from TitleBarControl)
        public ICommand MinimizeCommand        { get; }
        public ICommand MaximizeRestoreCommand { get; }
        public ICommand CloseCommand           { get; }

        public MainViewModel(
            IDeviceScanService scanService,
            IDialogService dialogService,
            IToastService toastService,
            ObservableCollection<ToastMessage> toasts,
            NetworkPanelViewModel panelVm,
            SearchSettingsViewModel searchSettingsVm)
        {
            _scanService    = scanService;
            _dialogService  = dialogService;
            _toastService   = toastService;
            Toasts          = toasts;
            PanelViewModel  = panelVm;
            SearchSettingsViewModel = searchSettingsVm;

            _devicesViewSource = new CollectionViewSource { Source = Devices };
            _devicesViewSource.Filter += OnDevicesFilter;

            Devices.CollectionChanged         += (_, _) => RefreshFooter();
            SelectedDevices.CollectionChanged += (_, _) => RefreshFooter();

            PanelViewModel.CloseRequested += () => IsPanelOpen = false;

            RefreshCommand = new AsyncRelayCommand(
                _ => ExecuteRefreshAsync(),
                _ => !IsScanning);

            ModifyNetworkCommand = new RelayCommand(
                _ => OpenNetworkPanel(),
                _ => SelectedDevices.Any(d => d.Status == DeviceStatus.Online));

            SetPasswordCommand = new AsyncRelayCommand(
                _ => OpenSetPasswordDialogAsync(),
                _ => SelectedDevices.Count > 0);

            UpgradeFirmwareCommand = new AsyncRelayCommand(
                _ => OpenFirmwareDialogAsync(),
                _ => SelectedDevices.Any(d => d.Status == DeviceStatus.Online));

            OpenWebUICommand = new RelayCommand(
                _ => OpenWebUI(),
                _ => SelectedDevices.Count == 1 && SelectedDevices[0].Status == DeviceStatus.Online);

            ToggleSettingsCommand = new RelayCommand(_ =>
                IsSettingsFlyoutOpen = !IsSettingsFlyoutOpen);

            ClearSearchCommand = new RelayCommand(_ => SearchText = string.Empty);

            MinimizeCommand        = new RelayCommand(_ => Application.Current.MainWindow.WindowState = System.Windows.WindowState.Minimized);
            MaximizeRestoreCommand = new RelayCommand(_ =>
            {
                var w = Application.Current.MainWindow;
                w.WindowState = w.WindowState == System.Windows.WindowState.Maximized
                    ? System.Windows.WindowState.Normal
                    : System.Windows.WindowState.Maximized;
            });
            CloseCommand = new RelayCommand(_ => Application.Current.MainWindow.Close());
        }

        private void OnDevicesFilter(object sender, FilterEventArgs e)
        {
            if (e.Item is not DeviceInfo d) { e.Accepted = false; return; }

            bool typeMatch = DeviceTypeFilter switch
            {
                DeviceTypeFilter.Camera => d.Type == DeviceType.Camera,
                DeviceTypeFilter.NVR    => d.Type == DeviceType.NVR,
                _                       => true
            };

            bool textMatch = string.IsNullOrWhiteSpace(SearchText)
                || new[] { d.IpAddress, d.MacAddress, d.Name, d.Model }
                   .Any(f => f.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

            e.Accepted = typeMatch && textMatch;
        }

        private async Task ExecuteRefreshAsync()
        {
            IsScanning = true;
            ScanStatusText = "Scanning network…";
            try
            {
                // Clear before scan so UI shows "scanning" empty state
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    Devices.Clear();
                    SelectedDevices.Clear();
                });

                // onDeviceFound fires on a background thread → marshal to UI thread
                void OnDeviceFound(MatrixIPSearchTool.Models.DeviceInfo d)
                {
                    Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        if (!Devices.Any(x => x.IpAddress == d.IpAddress))
                        {
                            Devices.Add(d);
                            ScanStatusText = $"Found {Devices.Count} device(s)…";
                        }
                    });
                }

                var found = await Task.Run(() => _scanService.ScanAsync(CancellationToken.None, OnDeviceFound));

                // Final merge: add any that arrived after the callback race
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    foreach (var d in found)
                    {
                        if (!Devices.Any(x => x.IpAddress == d.IpAddress))
                            Devices.Add(d);
                    }
                });
                _toastService.Show($"Found {found.Count} device(s).", ToastType.Success);
            }
            catch (Exception ex)
            {
                _toastService.Show($"Scan failed: {ex.Message}", ToastType.Error);
            }
            finally { IsScanning = false; ScanStatusText = string.Empty; }
        }

        private void OpenNetworkPanel()
        {
            PanelViewModel.LoadDevices(SelectedDevices.ToList());
            IsPanelOpen = true;
        }

        private async Task OpenSetPasswordDialogAsync()
        {
            bool hasSingleOnline = SelectedDevices.Count == 1 && SelectedDevices[0].Status == DeviceStatus.Online;
            if (hasSingleOnline)
                await _dialogService.ShowChangePasswordAsync(SelectedDevices[0]);
            else
                await _dialogService.ShowSetPasswordAsync(SelectedDevices.ToList());
        }

        private async Task OpenFirmwareDialogAsync()
            => await _dialogService.ShowFirmwareUpgradeAsync(
                SelectedDevices.Where(d => d.Status == DeviceStatus.Online).ToList());

        private void OpenWebUI()
        {
            var d = SelectedDevices[0];
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = $"http://{d.IpAddress}:{d.HttpPort}",
                UseShellExecute = true
            });
        }

        private void RefreshFooter()
        {
            OnPropertyChanged(nameof(OnlineCount));
            OnPropertyChanged(nameof(SelectedCount));
        }
    }
}
