using System;

namespace WinQuick.Models
{
    public class RecentEntry
    {
        public string Name { get; set; } = string.Empty;
        public DateTime LastConnected { get; set; }
        public int ConnectCount { get; set; }
    }
}
