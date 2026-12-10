using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>
/// Hộp thoại Phân công Groomer (UC13, BR10): chọn một Groomer có lịch đúng ca cho phiếu lập lúc chưa phân công,
/// hoặc đổi sang Groomer khác trước khi bắt đầu chăm sóc.
/// </summary>
public partial class PhanCongGroomerViewModel : HopThoaiViewModel
{
    private readonly ITheoDoiService _service;
    private readonly PhieuTheoDoiDto _phieu;

    public PhanCongGroomerViewModel(ITheoDoiService service, PhieuTheoDoiDto phieu, CaCuaGioHenDto ca)
    {
        _service = service;
        _phieu = phieu;
        TenCa = ca.Ca.TenCa;
        CacGroomer = ca.Groomer.OrderBy(x => x.PhutDaNhan).ToList();
        _groomerChon = CacGroomer.FirstOrDefault(x => x.MaNv != phieu.MaGroomer) ?? CacGroomer.FirstOrDefault();
    }

    public string TenCa { get; }

    public string TieuDe => $"Phân công Groomer cho {_phieu.TenThuCung}";

    public string MoTa => $"{_phieu.MaHienThi} · {_phieu.TrangThai} · hiện tại: {_phieu.GroomerHienThi}. "
                          + $"Chọn Groomer có lịch {TenCa}.";

    public IReadOnlyList<GroomerCaDto> CacGroomer { get; }

    [ObservableProperty]
    private GroomerCaDto? _groomerChon;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoi))]
    private string _loi = string.Empty;

    public bool CoLoi => !string.IsNullOrEmpty(Loi);

    /// <summary>Thông báo kết quả để màn Theo dõi hiển thị sau khi đóng.</summary>
    public string KetQuaThongBao { get; private set; } = string.Empty;

    [RelayCommand]
    private async Task XacNhanAsync()
    {
        if (GroomerChon is null)
        {
            Loi = "Chọn Groomer.";
            return;
        }

        var kq = await _service.PhanCongGroomerAsync(_phieu.MaPhieu, GroomerChon.MaNv);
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
