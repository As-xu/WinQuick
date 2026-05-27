using System.Collections.Generic;

namespace WinQuick.Helpers
{
    // 国家名称关键词 → (标准化国家名, 国旗)，用于节点列表按地区分组
    // 按名称中的中文国名匹配，而非国旗 emoji（国旗往往是中转服务器位置，不是实际国家）
    public static class CountryFlagHelper
    {
        private static readonly Dictionary<string, (string country, string flag)> CountryMap = new()
        {
            ["香港"] = ("香港", "🇭🇰"),
            ["美国"] = ("美国", "🇺🇸"),
            ["日本"] = ("日本", "🇯🇵"),
            ["台湾"] = ("台湾", "🇹🇼"),
            ["新加坡"] = ("新加坡", "🇸🇬"),
        };

        public static (string country, string flag) Extract(string name)
        {
            foreach (var kv in CountryMap)
            {
                if (name.Contains(kv.Key))
                    return kv.Value;
            }
            return ("其他国家", "🌏");
        }
    }
}
