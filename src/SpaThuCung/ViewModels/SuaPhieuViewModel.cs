using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>
/// Hộp thoại Sửa phiếu (UC11, BR08, BR15): thêm, bớt dịch vụ và sửa cân nặng. Đổi cân nặng thì tra lại giá mọi dịch vụ;
/// không đổi thì dịch vụ đã có trong phiếu giữ giá lúc lập.
/// </summary>
public partial class SuaPhieuViewModel : HopThoaiViewModel
{
    private readonly ITheoDoiService _service;
    private readonly PhieuTheoDoiDto _phieu;
    private int _lanTraGia;

    // Cân nặng ứng với giá đang hiện.
    private decimal _kgDaTra;

    public SuaPhieuViewModel(ITheoDoiService service, PhieuTheoDoiDto phieu, ThongTinSuaDto thongTin)
    {
        _service = service;
        _phieu = phieu;
        _kgDaTra = thongTin.CanNang;
        _canNang = QuyTacDichVu.KgHienThi(thongTin.CanNang);

        foreach (var g in thongTin.Gia)
        {
            var dong = new DichVuPhieuViewModel(g, TinhTong);
            if (thongTin.Dong.FirstOrDefault(x => x.MaDv == g.MaDv) is { } cu)
            {
                dong.Chon = true;
                if (dong.NhapTay)
                {
                    dong.GiaNhap = cu.DonGia.ToString("0", CultureInfo.InvariantCulture);
                    dong.ThoiLuongNhap = cu.ThoiLuong.ToString(CultureInfo.InvariantCulture);
                    dong.GhiChu = cu.GhiChu ?? string.Empty;
                }
            }
            CacDichVu.Add(dong);
        }
        TinhTong();
    }

    public string TieuDe => $"Sửa phiếu: {_phieu.TenThuCung}";

    public string MoTa => $"{_phieu.MaHienThi} · {_phieu.KhachHienThi} · hẹn {_phieu.GioHenHienThi}. "
                          + "Đổi giờ hẹn thì dùng Dời lịch, đổi người làm thì dùng Phân công Groomer.";

    public string TongCu => $"{_phieu.TongTienHienThi} · {_phieu.TongThoiGian} phút";

    public ObservableCollection<DichVuPhieuViewModel> CacDichVu { get; } = new();

    [ObservableProperty]
    private string _tongMoi = string.Empty;

    private void TinhTong()
    {
        var chon = CacDichVu.Where(x => x.Chon).ToList();
        TongMoi = $"{QuyTacDichVu.TienHienThi(chon.Sum(x => x.DonGia ?? 0))} đ · {chon.Sum(x => x.ThoiLuong ?? 0)} phút";
    }

    [ObservableProperty]
    private string _canNang;

    partial void OnCanNangChanged(string value) => _ = TraGiaAsync();

    /// <summary>Tra lại giá theo ô cân nặng; false nếu cân nặng sai hoặc không tra được (đã ghi vào Loi).</summary>
    private async Task<bool> TraGiaAsync()
    {
        var lan = ++_lanTraGia;
        if (!DongGiaViewModel.DocKg(CanNang, out var kg) || QuyTacKhachHang.KiemTraCanNang(kg) is not null)
        {
            Loi = "Cân nặng phải là số kg lớn hơn 0, ví dụ 4,5.";
            return false;
        }

        var kq = await _service.LayThongTinSuaAsync(_phieu.MaPhieu, kg);
        if (lan != _lanTraGia) return false;
        if (!kq.ThanhCong)
        {
            Loi = kq.ThongBao;
            return false;
        }

        Loi = string.Empty;
        var cu = CacDichVu.ToDictionary(x => x.MaDv);
        CacDichVu.Clear();
        foreach (var g in kq.DuLieu!.Gia)
        {
            var dong = new DichVuPhieuViewModel(g, TinhTong);
            if (cu.TryGetValue(g.MaDv, out var dongCu)) dong.ChepTu(dongCu);
            CacDichVu.Add(dong);
        }
        _kgDaTra = kg;
        TinhTong();
        return true;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoi))]
    private string _loi = string.Empty;

    public bool CoLoi => !string.IsNullOrEmpty(Loi);

    public string KetQuaThongBao { get; private set; } = string.Empty;

    [RelayCommand]
    private async Task XacNhanAsync()
    {
        if (!DongGiaViewModel.DocKg(CanNang, out var kg) || kg != _kgDaTra)
        {
            // Giá trên form chưa theo cân nặng vừa gõ: tra lại rồi để người dùng xem tổng mới trước khi lưu.
            if (await TraGiaAsync()) Loi = "Giá vừa được tra lại theo cân nặng mới, kiểm tra rồi bấm Lưu lần nữa.";
            return;
        }

        var dong = new List<DongDichVuNhap>();
        foreach (var d in CacDichVu.Where(x => x.Chon))
        {
            var loi = d.ThuChuyen(out var nhap);
            if (loi is not null)
            {
                Loi = loi;
                return;
            }
            dong.Add(nhap!);
        }

        var kq = await _service.SuaPhieuAsync(_phieu.MaPhieu, kg, dong);
        if (!kq.ThanhCong)
        {
            Loi = kq.ThongBao;
            return;
        }
        KetQuaThongBao = kq.ThongBao;
        Dong(true);
    }

    [RelayCommand]
    private void Huy() => Dong(false);
}
