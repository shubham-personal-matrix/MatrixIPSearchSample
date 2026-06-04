using MatrixIPSearchTool.Models;
using MatrixIPSearchTool.ViewModels.Base;

namespace MatrixIPSearchTool.ViewModels
{
    public class SearchSettingsViewModel : ViewModelBase
    {
        private string _startIp = "192.168.1.1";
        public string StartIp
        {
            get => _startIp;
            set => SetField(ref _startIp, value);
        }

        private string _endIp = "192.168.1.254";
        public string EndIp
        {
            get => _endIp;
            set => SetField(ref _endIp, value);
        }

        private int _timeoutMs = 3000;
        public int TimeoutMs
        {
            get => _timeoutMs;
            set => SetField(ref _timeoutMs, value);
        }

        private bool _scanAllPorts;
        public bool ScanAllPorts
        {
            get => _scanAllPorts;
            set => SetField(ref _scanAllPorts, value);
        }

        //public SearchSettings ToModel() => new()
        //{
        //    StartIp      = StartIp,
        //    EndIp        = EndIp,
        //    TimeoutMs    = TimeoutMs,
        //    ScanAllPorts = ScanAllPorts
        //};
    }
}
