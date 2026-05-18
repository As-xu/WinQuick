using System;
using Microsoft.UI.Xaml.Data;

namespace WinQuick.Helpers
{
    public class EnumToBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            return value?.ToString() == parameter?.ToString();
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            if (value is true && parameter is string s)
                return Enum.Parse(targetType, s);
            return null!;
        }
    }
}
