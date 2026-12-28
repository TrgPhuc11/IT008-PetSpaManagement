using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SpaThuCung.Services;

/// <summary>
/// Đọc ảnh người dùng đưa vào (tệp JPG/PNG/BMP hoặc ảnh dán từ clipboard), xoay theo EXIF của điện thoại, thu nhỏ cạnh dài
/// tối đa 1280 px và lưu thành JPG (FR15). Dùng bộ giải mã ảnh có sẵn của WPF, không cần thư viện ngoài.
/// </summary>
public static class XuLyAnh
{
    public const int CanhDaiToiDa = 1280;
    public const int DungLuongToiDaMb = 20;
    public static readonly string[] DuoiHopLe = { ".jpg", ".jpeg", ".png", ".bmp" };

    /// <summary>Bộ lọc cho hộp thoại chọn tệp.</summary>
    public const string BoLocTep = "Ảnh (*.jpg; *.jpeg; *.png; *.bmp)|*.jpg;*.jpeg;*.png;*.bmp";

    /// <summary>Kiểm tra tệp trước khi đọc: đuôi và dung lượng. Trả null nếu hợp lệ.</summary>
    public static string? KiemTraTep(string duongDan)
    {
        var ten = Path.GetFileName(duongDan);
        if (!DuoiHopLe.Contains(Path.GetExtension(duongDan).ToLowerInvariant()))
            return $"Tệp \"{ten}\" không phải ảnh JPG, PNG hoặc BMP.";
        var info = new FileInfo(duongDan);
        if (!info.Exists) return $"Không tìm thấy tệp \"{ten}\".";
        if (info.Length > DungLuongToiDaMb * 1024L * 1024L) return $"Tệp \"{ten}\" lớn hơn {DungLuongToiDaMb} MB.";
        return null;
    }

    /// <summary>Thu nhỏ và lưu ảnh thành JPG tại duongDanDich (tạo thư mục nếu thiếu). Ném InvalidDataException nếu không đọc được ảnh.</summary>
    public static void LuuJpg(byte[] nguon, string duongDanDich)
    {
        if (nguon.Length > DungLuongToiDaMb * 1024L * 1024L)
            throw new InvalidDataException($"Ảnh lớn hơn {DungLuongToiDaMb} MB.");

        BitmapFrame frame;
        try
        {
            using var ms = new MemoryStream(nguon);
            var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            frame = decoder.Frames[0];
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException or IOException)
        {
            throw new InvalidDataException("Tệp không phải ảnh hoặc ảnh bị hỏng.", ex);
        }

        var goc = GocXoay(frame);
        var canhDai = Math.Max(frame.PixelWidth, frame.PixelHeight);
        var tiLe = canhDai > CanhDaiToiDa ? (double)CanhDaiToiDa / canhDai : 1.0;

        var bienDoi = new TransformGroup();
        bienDoi.Children.Add(new ScaleTransform(tiLe, tiLe));
        if (goc != 0) bienDoi.Children.Add(new RotateTransform(goc));

        BitmapSource anh = new TransformedBitmap(frame, bienDoi);
        if (anh.Format != PixelFormats.Bgr24) anh = new FormatConvertedBitmap(anh, PixelFormats.Bgr24, null, 0);
        anh.Freeze();

        var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
        encoder.Frames.Add(BitmapFrame.Create(anh));

        // WPF chỉ chuyển đổi ảnh lúc Save, nên định dạng lạ báo lỗi ở đây; ghi ra bộ nhớ trước để không để lại tệp rỗng.
        using var ketQua = new MemoryStream();
        try
        {
            encoder.Save(ketQua);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Không đọc được định dạng ảnh này, hãy lưu lại thành JPG rồi thử lại.", ex);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(duongDanDich)!);
        using var fs = new FileStream(duongDanDich, FileMode.CreateNew, FileAccess.Write);
        ketQua.WriteTo(fs);
    }

    /// <summary>Góc xoay theo thẻ Orientation của EXIF (ảnh chụp điện thoại thường nằm ngang nếu bỏ qua).</summary>
    private static double GocXoay(BitmapFrame frame)
    {
        try
        {
            if (frame.Metadata is BitmapMetadata md && md.ContainsQuery("System.Photo.Orientation")
                && md.GetQuery("System.Photo.Orientation") is ushort o)
            {
                return o switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 };
            }
        }
        catch (Exception)
        {
            // Ảnh không có hoặc hỏng metadata: giữ nguyên chiều.
        }
        return 0;
    }

    /// <summary>Xoá tệp nếu có, bỏ qua lỗi (tệp đang mở ở chương trình khác thì để lại).</summary>
    public static void XoaTepAnToan(string? duongDan)
    {
        if (string.IsNullOrEmpty(duongDan)) return;
        try
        {
            if (File.Exists(duongDan)) File.Delete(duongDan);
        }
        catch (Exception)
        {
            // không chặn thao tác chính
        }
    }
}
