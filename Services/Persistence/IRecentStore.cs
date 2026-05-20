using System.Collections.Generic;
using WinQuick.Models;

namespace WinQuick.Services.Persistence
{
    public interface IRecentStore
    {
        List<RecentEntry> LoadRecent();
        void SaveRecent(List<RecentEntry> recent);
        void AddRecent(string nodeName);
    }
}
