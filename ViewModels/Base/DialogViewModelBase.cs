using System;
using System.Windows.Input;
using MatrixIPSearchTool.ViewModels.Base;

namespace MatrixIPSearchTool.ViewModels.Base
{
    public abstract class DialogViewModelBase : ViewModelBase
    {
        public bool?   DialogResult { get; private set; }
        public event Action? RequestClose;

        protected void CloseWithResult(bool? result)
        {
            DialogResult = result;
            RequestClose?.Invoke();
        }

        public ICommand ConfirmCommand { get; protected set; } = null!;
        public ICommand CancelCommand  { get; protected set; } = null!;
    }
}
