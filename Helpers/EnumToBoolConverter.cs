using System;
using Microsoft.UI.Xaml.Data;

namespace WinQuick.Helpers
{
    // 枚举值 ↔ RadioButton IsChecked 双向绑定转换器
    // 用法: IsChecked="{x:Bind ViewModel.SelectedMode, Converter={StaticResource EnumToBoolConverter}, ConverterParameter=Local}"
    public class EnumToBoolConverter : IValueConverter
    {
        // 枚举 → bool：值等于 parameter 时返回 true
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            return value?.ToString() == parameter?.ToString();
        }

        // bool → 枚举：勾选时将 parameter 解析回枚举值
        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            if (value is true && parameter is string s)
                return Enum.Parse(targetType, s);
            return Microsoft.UI.Xaml.DependencyProperty.UnsetValue;
        }
    }
}
