using System;
using System.Linq;
using System.Net;

namespace MatrixIPSearchTool.Helpers
{
    public static class IPAddressHelper
    {
        public static bool IsValid(string ip)
            => IPAddress.TryParse(ip, out var addr) && addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
    }

    public static class PasswordStrengthHelper
    {
        /// <summary>Returns 0-4: 0=empty, 1=weak, 2=fair, 3=good, 4=strong</summary>
        public static int Calculate(string password)
        {
            if (string.IsNullOrEmpty(password)) return 0;
            int score = 0;
            if (password.Length >= 8)  score++;
            if (password.Length >= 12) score++;
            if (password.Any(char.IsUpper) && password.Any(char.IsLower)) score++;
            if (password.Any(char.IsDigit)) score++;
            if (password.Any(c => !char.IsLetterOrDigit(c))) score++;
            return Math.Min(score, 4);
        }
    }
}
