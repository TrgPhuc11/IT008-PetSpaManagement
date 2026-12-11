using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaThuCung.Models;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>Hộp thoại Thanh toán (UC16, BR17): kiểm tra dịch vụ và tổng tiền, chọn Tiền mặt hoặc Chuyển khoản.</summary>
public partial class ThanhToanViewModel : HopThoaiViewModel
{
    private readonly ITheoDoiService _service;
    private readonly PhieuTheoDoiDto _phieu;

    public ThanhToanViewModel(ITheoDoiService service, PhieuTheoDoiDto phieu, IReadOnlyList<DongNhanDto> dong)
    {
        _service = service;
        _phieu = phieu;
        CacDong = dong;
    }

    public string TieuDe => $"Thanh toán: {_phieu.TenThuCung}";

    public string MoTa => $"{_phieu.MaHienThi} · {_phieu.KhachHienThi} · {_phieu.TrangThaiHienThi}";

    /// <summary>Các dịch vụ của phiếu (tên, đơn giá).</summary>
    public IReadOnlyList<DongNhanDto> CacDong { get; }

    public string TongTienHienThi => _phieu.TongTienHienThi;

    [ObservableProperty]
    private bool _tienMat = true;

    [ObservableProperty]
    private bool _chuyenKhoan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoi))]
    private string _loi = string.Empty;

    public bool CoLoi => !string.IsNullOrEmpty(Loi);

    public string KetQuaThongBao { get; private set; } = string.Empty;

    [RelayCommand]
    private async Task XacNhanAsync()
    {
        Loi = string.Empty;
        var kq = await _service.ThanhToanAsync(_phieu.MaPhieu,
            TienMat ? TrangThaiThanhToan.TienMat : TrangThaiThanhToan.ChuyenKhoan);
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
