using System.Collections.Generic;

namespace WinQuick.Models
{
    // Git 配置方案：一组完整的 git config 键值对，一键切换改写全部配置
    public class GitProfile
    {
        public string Name { get; set; } = string.Empty;               // 方案名，如 "工作" / "开源"
        public Dictionary<string, string> Config { get; set; } = new(); // 如 {"user.name":"John", "core.autocrlf":"true"}
    }

    // 编辑弹窗中单行键值对
    public class GitConfigEntry
    {
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }
}
