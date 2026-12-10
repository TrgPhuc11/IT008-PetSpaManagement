using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using SpaThuCung.Models;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>Bộ màu của một khối phiếu trên lịch tuần, theo trạng thái.</summary>
public static class MauKhoiLich
{
    private static SolidColorBrush Tao(byte r, byte g, byte b)
    {
        var cop = new SolidColorBrush(Color.FromRgb(r, g, b));
        cop.Freeze();
        return cop;
    }

    private static readonly (Brush Nen, Brush Vach, Brush Chu) DaDatLich = (Tao(0xF6, 0xE4, 0xD6), Tao(0xA9, 0x48, 0x1F), Tao(0x5A, 0x2A, 0x12));
    private static readonly (Brush Nen, Brush Vach, Brush Chu) DaNhan = (Tao(0xFD, 0xF1, 0xCC), Tao(0xC9, 0xA2, 0x27), Tao(0x6B, 0x4E, 0x00));
    private static readonly (Brush Nen, Brush Vach, Brush Chu) DangLam = (Tao(0xE6, 0xF0, 0xDA), Tao(0x5E, 0x8F, 0x3A), Tao(0x33, 0x56, 0x1E));
    private static readonly (Brush Nen, Brush Vach, Brush Chu) HoanTat = (Tao(0xEC, 0xE9, 0xE4), Tao(0x9A, 0x90, 0x82), Tao(0x4A, 0x40, 0x36));
    private static readonly (Brush Nen, Brush Vach, Brush Chu) HuyHoacKhongDen = (Tao(0xFB, 0xE3, 0xE0), Tao(0xC2, 0x5B, 0x5B), Tao(0xA4, 0x26, 0x2C));

    public static (Brush Nen, Brush Vach, Brush Chu) Theo(string trangThai) => trangThai switch
    {
        TrangThaiPhieu.DaDatLich => DaDatLich,
        TrangThaiPhieu.DaNhanThuCung => DaNhan,
        TrangThaiPhieu.DangThucHien => DangLam,
        TrangThaiPhieu.HoanTat => HoanTat,
        _ => HuyHoacKhongDen,
    };
}

/// <summary>Một khối phiếu trên lịch tuần: vị trí (phút tính từ giờ mở cửa), làn khi trùng giờ, màu, trạng thái chọn và khớp tra cứu.</summary>
public partial class KhoiLich : ObservableObject
{
    /// <summary>Từ chiều cao này trở lên (phút) khối mới hiện thêm dòng tên khách.</summary>
    private const int PhutHienDongKhach = 70;

    public KhoiLich(PhieuTheoDoiDto phieu, int topPhut, int doDaiPhut)
    {
        Phieu = phieu;
        TopPhut = topPhut;
        DoDaiPhut = doDaiPhut;
        (Nen, Vach, ChuMau) = MauKhoiLich.Theo(phieu.TrangThai);
    }

    public PhieuTheoDoiDto Phieu { get; }

    public int TopPhut { get; }

    public int DoDaiPhut { get; }

    /// <summary>Làn và số làn: phiếu trùng giờ đứng cạnh nhau, mỗi phiếu một làn.</summary>
    public int Lan { get; set; }

    public int SoLan { get; set; } = 1;

    public Brush Nen { get; }

    public Brush Vach { get; }

    public Brush ChuMau { get; }

    public string TenThuCung => Phieu.TenThuCung;

    public string TenKhach => Phieu.TenKhach;

    public string GioHienThi =>
        $"{QuyTacPhieu.Gio(Phieu.NgayGioHen)}–{QuyTacPhieu.Gio(Phieu.NgayGioHen.AddMinutes(Phieu.TongThoiGian))}";

    public bool HienTenKhach => SoLan == 1 && DoDaiPhut >= PhutHienDongKhach;

    /// <summary>Phiếu huỷ hoặc Không đến thì gạch tên thú cưng.</summary>
    public bool GachNgang => Phieu.TrangThai is TrangThaiPhieu.DaHuy or TrangThaiPhieu.KhongDen;

    public string MoTa => $"{Phieu.TenThuCung}, {Phieu.TenKhach}, {Phieu.GioHenHienThi}, {Phieu.TrangThaiHienThi}";

    [ObservableProperty]
    private bool _dangChon;

    /// <summary>Có khớp từ khoá tra cứu không (không tra cứu thì mọi khối đều khớp).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DoMo))]
    private bool _khop = true;

    /// <summary>Đang tra cứu và khối này khớp: viền nổi bật.</summary>
    [ObservableProperty]
    private bool _noiBat;

    /// <summary>Khối không khớp tra cứu thì mờ đi.</summary>
    public double DoMo => Khop ? 1.0 : 0.28;
}

/// <summary>Một cột ngày của lịch tuần.</summary>
public sealed class CotNgayLich
{
    private static readonly string[] TenThu = { "T2", "T3", "T4", "T5", "T6", "T7", "CN" };

    public CotNgayLich(DateTime ngay, double phutBayGio)
    {
        Ngay = ngay;
        PhutBayGio = phutBayGio;
        LaHomNay = ngay.Date == DateTime.Today;
    }

    public DateTime Ngay { get; }

    public string TenThuHienThi => TenThu[((int)Ngay.DayOfWeek + 6) % 7];

    public int So => Ngay.Day;

    public bool LaHomNay { get; }

    /// <summary>Vị trí vạch giờ hiện tại (phút từ giờ mở cửa); âm nếu không phải hôm nay hoặc ngoài khung giờ.</summary>
    public double PhutBayGio { get; }

    public ObservableCollection<KhoiLich> Khoi { get; } = new();
}
