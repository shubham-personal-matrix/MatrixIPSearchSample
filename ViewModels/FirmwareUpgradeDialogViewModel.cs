using System.Linq;
using System.Collections.ObjectModel;
using System.Windows.Input;
using MatrixIPSearchTool.Commands;
using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.Services.Interfaces;
using MatrixIPSearchTool.ViewModels.Base;
using Microsoft.Win32;
using System.Threading.Tasks;
using System.Collections.Generic;
using System;
using System.Threading;

namespace MatrixIPSearchTool.ViewModels
{
    public class FirmwareUpgradeDialogViewModel : DialogViewModelBase
    {
        private readonly IFirmwareService _firmwareService;
        private readonly IToastService    _toastService;

        public ObservableCollection<FirmwareUpgradeItem> UpgradeItems { get; } = new();

        private string _firmwareFilePath = string.Empty;
        public string FirmwareFilePath
        {
            get => _firmwareFilePath;
            set { SetField(ref _firmwareFilePath, value); OnPropertyChanged(nameof(HasFirmwareFile)); OnPropertyChanged(nameof(FirmwareFileName)); }
        }

        public string FirmwareFileName => string.IsNullOrEmpty(FirmwareFilePath)
            ? "No file selected"
            : System.IO.Path.GetFileName(FirmwareFilePath);

        public bool HasFirmwareFile => !string.IsNullOrEmpty(FirmwareFilePath);

        private string _adminPassword = string.Empty;
        public string AdminPassword { get => _adminPassword; set => SetField(ref _adminPassword, value); }

        private bool _useSameCredentials = true;
        public bool UseSameCredentials { get => _useSameCredentials; set => SetField(ref _useSameCredentials, value); }

        private bool _isUpgrading;
        public bool IsUpgrading { get => _isUpgrading; set => SetField(ref _isUpgrading, value); }

        private bool _isComplete;
        public bool IsComplete { get => _isComplete; set => SetField(ref _isComplete, value); }

        private bool _showRebootWarning;
        public bool ShowRebootWarning { get => _showRebootWarning; set => SetField(ref _showRebootWarning, value); }

        private string _summaryText = string.Empty;
        public string SummaryText { get => _summaryText; set => SetField(ref _summaryText, value); }

        private bool _hasAuthError;
        public bool HasAuthError { get => _hasAuthError; set => SetField(ref _hasAuthError, value); }

        private string _authError = string.Empty;
        public string AuthError { get => _authError; set => SetField(ref _authError, value); }

        public bool CanClose => !IsUpgrading;

        public ICommand BrowseFirmwareCommand { get; }
        public ICommand ClearFirmwareCommand  { get; }
        public ICommand UpgradeCommand        { get; }
        public ICommand ConfirmRebootCommand  { get; }
        public ICommand CancelRebootCommand   { get; }

        public FirmwareUpgradeDialogViewModel(IFirmwareService firmwareService, IToastService toastService, List<DeviceInfo> devices)
        {
            _firmwareService = firmwareService;
            _toastService    = toastService;

            foreach (var d in devices)
                UpgradeItems.Add(new FirmwareUpgradeItem { Device = d });

            BrowseFirmwareCommand = new RelayCommand(_ => BrowseFirmware());
            ClearFirmwareCommand  = new RelayCommand(_ => FirmwareFilePath = string.Empty);
            UpgradeCommand        = new RelayCommand(_ => ShowRebootWarning = true, _ => HasFirmwareFile && !IsUpgrading);
            ConfirmRebootCommand  = new AsyncRelayCommand(_ => ExecuteUpgradeAsync());
            CancelRebootCommand   = new RelayCommand(_ => ShowRebootWarning = false);
            ConfirmCommand        = new RelayCommand(_ => CloseWithResult(true));
            CancelCommand         = new RelayCommand(_ => CloseWithResult(false), _ => CanClose);
        }

        private void BrowseFirmware()
        {
            var dlg = new OpenFileDialog
            {
                Title  = "Select Firmware File",
                Filter = "Firmware files (*.bin;*.img;*.fw)|*.bin;*.img;*.fw|All files (*.*)|*.*"
            };
            if (dlg.ShowDialog() == true)
                FirmwareFilePath = dlg.FileName;
        }

        private async Task ExecuteUpgradeAsync()
        {
            ShowRebootWarning = false;
            IsUpgrading = true;
            OnPropertyChanged(nameof(CanClose));

            foreach (var item in UpgradeItems)
                item.Status = FirmwareUpgradeStatus.Pending;

            try
            {
                await _firmwareService.UpgradeAsync(
                    UpgradeItems.ToList(), FirmwareFilePath, AdminPassword, UseSameCredentials, CancellationToken.None);

                int success = UpgradeItems.Count(i => i.Status == FirmwareUpgradeStatus.Success);
                int failed  = UpgradeItems.Count - success;
                SummaryText = $"Upgrade complete: {success} succeeded, {failed} failed.";
                IsComplete  = true;
                _toastService.Show(SummaryText, failed == 0 ? ToastType.Success : ToastType.Warning);
            }
            catch (Exception ex)
            {
                _toastService.Show($"Upgrade error: {ex.Message}", ToastType.Error);
            }
            finally
            {
                IsUpgrading = false;
                OnPropertyChanged(nameof(CanClose));
            }
        }
    }
}
