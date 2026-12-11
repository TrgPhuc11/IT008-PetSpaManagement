using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>Hộp thoại Huỷ phiếu (BR12): bắt buộc lý do, phiếu chuyển sang Đã huỷ và trả lồng, không tính Không đến.</summary>
public partial class HuyPhieuViewModel : HopThoaiViewModel
{
    private readonly ITheoDoiService _service;
    private readonly PhieuTheoDoiDto _phieu;

    public HuyPhieuViewModel(ITheoDoiService service, PhieuTheoDoiDto phieu)
    {
        _service = service;
        _phieu = phieu;
    }

    public string TieuDe => $"Huỷ phiếu: {_phieu.TenThuCung}";

    public string MoTa =>
        $"{_phieu.MaHienThi} · {_phieu.TrangThaiHienThi} · hẹn {_phieu.GioHenHienThi}. "
        + "Phiếu chuyển sang Đã huỷ (không sửa lại được), lồng đang giữ được trả, không tính Không đến và không phạt. "
        + "Nếu khách chỉ muốn đổi giờ thì dùng Dời lịch.";

    [ObservableProperty]
    private string _lyDo = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoi))]
    private string _loi = string.Empty;

    public bool CoLoi => !string.IsNullOrEmpty(Loi);

    public string KetQuaThongBao { get; private set; } = string.Empty;

    [RelayCommand]
    private async Task XacNhanAsync()
    {
        Loi = string.Empty;
        var kq = await _service.HuyPhieuAsync(_phieu.MaPhieu, LyDo);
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
