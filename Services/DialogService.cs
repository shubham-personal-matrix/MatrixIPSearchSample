using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.Services.Interfaces;
using MatrixIPSearchTool.ViewModels;
using MatrixIPSearchTool.Views.Dialogs;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MatrixIPSearchTool.Services
{
    public class DialogService : IDialogService
    {
        private readonly IPasswordService _passwordService;
        private readonly IFirmwareService _firmwareService;
        private readonly IToastService    _toastService;

        public DialogService(IPasswordService passwordService, IFirmwareService firmwareService, IToastService toastService)
        {
            _passwordService = passwordService;
            _firmwareService = firmwareService;
            _toastService    = toastService;
        }

        public Task ShowSetPasswordAsync(List<DeviceInfo> devices)
        {
            var vm  = new SetPasswordDialogViewModel(_passwordService, _toastService, devices);
            var win = new SetPasswordDialog { DataContext = vm };
            vm.RequestClose += () => win.Close();
            win.ShowDialog();
            return Task.CompletedTask;
        }

        public Task ShowChangePasswordAsync(DeviceInfo device)
        {
            var vm  = new ChangePasswordDialogViewModel(_passwordService, _toastService, device);
            var win = new ChangePasswordDialog { DataContext = vm };
            vm.RequestClose += () => win.Close();
            win.ShowDialog();
            return Task.CompletedTask;
        }

        public Task ShowFirmwareUpgradeAsync(List<DeviceInfo> devices)
        {
            var vm  = new FirmwareUpgradeDialogViewModel(_firmwareService, _toastService, devices);
            var win = new FirmwareUpgradeDialog { DataContext = vm };
            vm.RequestClose += () => win.Close();
            win.ShowDialog();
            return Task.CompletedTask;
        }
    }
}
