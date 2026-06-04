using MatrixIPSearchTool.Helpers;
using MatrixIPSearchTool.Commands;
using MatrixIPSearchTool.Helpers;
using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.Services.Interfaces;
using MatrixIPSearchTool.ViewModels.Base;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using System;

namespace MatrixIPSearchTool.ViewModels
{
    public class SetPasswordDialogViewModel : DialogViewModelBase
    {
        private readonly IPasswordService _passwordService;
        private readonly IToastService    _toastService;
        private readonly List<DeviceInfo> _devices;

        private string _newPassword = string.Empty;
        public string NewPassword
        {
            get => _newPassword;
            set
            {
                SetField(ref _newPassword, value);
                PasswordStrength = PasswordStrengthHelper.Calculate(value);
            }
        }

        private string _confirmPassword = string.Empty;
        public string ConfirmPassword
        {
            get => _confirmPassword;
            set => SetField(ref _confirmPassword, value);
        }

        private int _passwordStrength;
        public int PasswordStrength
        {
            get => _passwordStrength;
            set => SetField(ref _passwordStrength, value);
        }

        public string Title { get; }

        public SetPasswordDialogViewModel(IPasswordService passwordService, IToastService toastService, List<DeviceInfo> devices)
        {
            _passwordService = passwordService;
            _toastService    = toastService;
            _devices         = devices;
            Title            = devices.Count == 1 ? $"Set Password — {devices[0].Name}" : $"Set Password — {devices.Count} Devices";

            ConfirmCommand = new AsyncRelayCommand(_ => ExecuteSetAsync());
            CancelCommand  = new Commands.RelayCommand(_ => CloseWithResult(false));
        }

        private async Task ExecuteSetAsync()
        {
            if (NewPassword != ConfirmPassword)
            {
                _toastService.Show("Passwords do not match.", ToastType.Warning);
                return;
            }
            try
            {
                await _passwordService.SetPasswordAsync(_devices, NewPassword, CancellationToken.None);
                _toastService.Show("Password set successfully.", ToastType.Success);
                CloseWithResult(true);
            }
            catch (Exception ex)
            {
                _toastService.Show($"Failed to set password: {ex.Message}", ToastType.Error);
            }
        }
    }

    public class ChangePasswordDialogViewModel : DialogViewModelBase
    {
        private readonly IPasswordService _passwordService;
        private readonly IToastService    _toastService;
        private readonly DeviceInfo       _device;

        private string _currentPassword = string.Empty;
        public string CurrentPassword { get => _currentPassword; set => SetField(ref _currentPassword, value); }

        private string _newPassword = string.Empty;
        public string NewPassword
        {
            get => _newPassword;
            set
            {
                SetField(ref _newPassword, value);
                PasswordStrength = PasswordStrengthHelper.Calculate(value);
            }
        }

        private string _confirmPassword = string.Empty;
        public string ConfirmPassword { get => _confirmPassword; set => SetField(ref _confirmPassword, value); }

        private int _passwordStrength;
        public int PasswordStrength { get => _passwordStrength; set => SetField(ref _passwordStrength, value); }

        public string Title => $"Change Password — {_device.Name}";

        public ChangePasswordDialogViewModel(IPasswordService passwordService, IToastService toastService, DeviceInfo device)
        {
            _passwordService = passwordService;
            _toastService    = toastService;
            _device          = device;

            ConfirmCommand = new AsyncRelayCommand(_ => ExecuteChangeAsync());
            CancelCommand  = new Commands.RelayCommand(_ => CloseWithResult(false));
        }

        private async Task ExecuteChangeAsync()
        {
            if (NewPassword != ConfirmPassword)
            {
                _toastService.Show("Passwords do not match.", ToastType.Warning);
                return;
            }
            try
            {
                await _passwordService.ChangePasswordAsync(_device, CurrentPassword, NewPassword, CancellationToken.None);
                _toastService.Show("Password changed successfully.", ToastType.Success);
                CloseWithResult(true);
            }
            catch (Exception ex)
            {
                _toastService.Show($"Failed: {ex.Message}", ToastType.Error);
            }
        }
    }
}
