using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace SpaThuCung.Views;

/// <summary>
/// Đổi đường dẫn tệp ảnh thành BitmapImage để hiển thị. Đọc hết vào bộ nhớ (OnLoad) để không khoá tệp, nhờ vậy xoá ảnh được
/// ngay. ConverterParameter là chiều rộng giải mã (ví dụ 300 cho ảnh thu nhỏ) để đỡ tốn bộ nhớ. Tệp không có thì trả null.
/// </summary>
public sealed class DuongDanAnhConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string duongDan || string.IsNullOrWhiteSpace(duongDan) || !File.Exists(duongDan)) return null;

        try
        {
            var anh = new BitmapImage();
            anh.BeginInit();
            anh.CacheOption = BitmapCacheOption.OnLoad;
            anh.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            anh.UriSource = new Uri(duongDan, UriKind.Absolute);
            if (parameter is not null && int.TryParse(parameter.ToString(), out var rong) && rong > 0) anh.DecodePixelWidth = rong;
            anh.EndInit();
            anh.Freeze();
            return anh;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
