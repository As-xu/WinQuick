using System.Collections.Generic;

namespace WinQuick.Helpers
{
    // 国旗 emoji → 国家名称映射，用于节点列表按地区分组
    public static class CountryFlagHelper
    {
        private static readonly Dictionary<string, string> FlagToCountry = new()
        {
            ["🇭🇰"] = "香港", ["🇨🇳"] = "台湾", ["🇯🇵"] = "日本",
            ["🇰🇷"] = "韩国", ["🇸🇬"] = "新加坡", ["🇺🇸"] = "美国",
            ["🇬🇧"] = "英国", ["🇫🇷"] = "法国", ["🇩🇪"] = "德国",
            ["🇦🇺"] = "澳洲", ["🇳🇱"] = "荷兰", ["🇮🇳"] = "印度",
            ["🇹🇷"] = "土耳其", ["🇨🇦"] = "加拿大", ["🇷🇺"] = "俄罗斯",
            ["🇲🇾"] = "马来西亚", ["🇹🇭"] = "泰国", ["🇻🇳"] = "越南",
            ["🇵🇭"] = "菲律宾", ["🇦🇷"] = "阿根廷", ["🇲🇽"] = "墨西哥",
            ["🇮🇩"] = "印尼",
        };

        public static (string country, string flag) Extract(string name)
        {
            foreach (var kv in FlagToCountry)
            {
                if (name.Contains(kv.Key))
                    return (kv.Value, kv.Key);
            }
            return ("其他地区", "🌏");
        }
    }
}
