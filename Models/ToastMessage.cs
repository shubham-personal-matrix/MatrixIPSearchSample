using System;

namespace MatrixIPSearchTool.Models
{
    public enum ToastType { Success, Warning, Error, Info }

    public class ToastMessage
    {
        public string    Message  { get; set; } = string.Empty;
        public ToastType Type     { get; set; }
        public DateTime  ShownAt  { get; set; } = DateTime.Now;
    }
}
