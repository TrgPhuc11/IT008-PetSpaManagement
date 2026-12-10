using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>Hộp thoại đổi giờ hẹn dùng cho hai việc: Dời lịch (UC11) hoặc Khách báo trễ (BR15).</summary>
public enum CheDoGioHen
{
    DoiLich,
    BaoTre,
}

/// <summary>
/// Hộp thoại Dời lịch / Báo trễ cho một phiếu Đã đặt lịch. Dời lịch: chọn ngày và giờ mới theo mốc trong ca.
/// Báo trễ: chọn số phút khách báo trễ, giờ hẹn cộng thêm số phút đó; nếu giờ xong dự kiến vượt giờ đóng cửa cộng mức cho phép
/// thì chuyển sang chọn ngày khác (không áp thời hạn dời lịch). Huỷ phiếu chưa có ở đợt này.
/// </summary>
public partial class DoiGioHenViewModel : HopThoaiViewModel
{
    private readonly ITheoDoiService _service;
    private readonly ThongTinDoiGioDto _thongTin;
    private readonly PhieuTheoDoiDto _phieu;
    private readonly TimeSpan? _gioXongToiDa;

    public DoiGioHenViewModel(ITheoDoiService service, ThongTinDoiGioDto thongTin, CheDoGioHen cheDo)
    {
        _service = service;
        _thongTin = thongTin;
        _phieu = thongTin.Phieu;
        CheDo = cheDo;
        _gioXongToiDa = QuyTacPhieu.GioXongToiDa(thongTin.CacCa);

        CacMocGio = QuyTacPhieu.CacMocGio(thongTin.CacCa).Select(t => new MocGio(t)).ToList();
        CacPhutTre = Enumerable.Range(1, QuyTacPhieu.PhutBaoTreToiDa / QuyTacPhieu.BuocGioHen)
            .Select(i => i * QuyTacPhieu.BuocGioHen).ToList();

        _phutTreChon = CacPhutTre[0];
        // Ngày gợi ý không được trước hôm nay (ô chọn ngày chỉ nhận từ hôm nay trở đi).
        var homNay = DateTime.Today;
        var ngayHen = _phieu.NgayGioHen.Date < homNay ? homNay : _phieu.NgayGioHen.Date;
        _ngayMoi = cheDo == CheDoGioHen.DoiLich ? ngayHen : ngayHen.AddDays(1);
        _gioMoiChon = CacMocGio.FirstOrDefault(x => x.Gio == _phieu.NgayGioHen.TimeOfDay) ?? CacMocGio.FirstOrDefault();
        CapNhatXemTruoc();
    }

    public CheDoGioHen CheDo { get; }

    public bool LaBaoTre => CheDo == CheDoGioHen.BaoTre;

    public string TieuDe => (LaBaoTre ? "Khách báo trễ: " : "Dời lịch: ") + _phieu.TenThuCung;

    public string MoTa => $"{_phieu.MaHienThi} · giờ hẹn hiện tại {_phieu.GioHenHienThi}. " + (LaBaoTre
        ? "Mỗi phiếu chỉ báo trễ một lần. Giờ hẹn sẽ sửa thành giờ khách báo, ví dụ 9:00 trễ 15 phút thành 9:15."
        : $"Dời lịch phải trước giờ hẹn ít nhất {_thongTin.ThoiHanDoiLichGio} giờ. Giờ hẹn mới chọn theo mốc trong ca.");

    public IReadOnlyList<int> CacPhutTre { get; }

    public IReadOnlyList<MocGio> CacMocGio { get; }

    public DateTime NgayBatDau => DateTime.Today;

    public DateTime NgayCuoi => DateTime.Today.AddDays(QuyTacPhieu.SoNgayDatTruocToiDa);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NutXacNhan))]
    private int _phutTreChon;

    partial void OnPhutTreChonChanged(int value) => CapNhatXemTruoc();

    [ObservableProperty]
    private DateTime? _ngayMoi;

    [ObservableProperty]
    private MocGio? _gioMoiChon;

    /// <summary>Báo trễ làm giờ xong dự kiến vượt giờ đóng cửa cộng mức cho phép: phải chọn ngày khác.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HienChonNgay))]
    [NotifyPropertyChangedFor(nameof(NutXacNhan))]
    private bool _vuotGioDong;

    /// <summary>Hiện ô chọn ngày và giờ: khi dời lịch, hoặc khi báo trễ phải dời sang ngày khác.</summary>
    public bool HienChonNgay => !LaBaoTre || VuotGioDong;

    public string NutXacNhan => !LaBaoTre ? "Dời lịch" : VuotGioDong ? "Dời sang ngày khác" : "Xác nhận báo trễ";

    [ObservableProperty]
    private string _xemTruoc = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoi))]
    private string _loi = string.Empty;

    public bool CoLoi => !string.IsNullOrEmpty(Loi);

    /// <summary>Thông báo kết quả để màn Theo dõi hiển thị sau khi đóng.</summary>
    public string KetQuaThongBao { get; private set; } = string.Empty;

    /// <summary>Giờ hẹn sau khi lưu, để màn Theo dõi nhảy tới tuần có phiếu.</summary>
    public DateTime? GioHenMoiSauKhiLuu { get; private set; }

    private void CapNhatXemTruoc()
    {
        if (!LaBaoTre)
        {
            XemTruoc = string.Empty;
            return;
        }

        var moi = _phieu.NgayGioHen.AddMinutes(PhutTreChon);
        var xong = moi.AddMinutes(_phieu.TongThoiGian);
        var gioiHan = _gioXongToiDa is null ? (DateTime?)null : moi.Date + _gioXongToiDa.Value;
        VuotGioDong = gioiHan is not null && xong > gioiHan;
        XemTruoc = VuotGioDong
            ? $"Giờ hẹn mới {QuyTacPhieu.Gio12(moi)}, giờ xong dự kiến {QuyTacPhieu.Gio12(xong)} vượt giờ đóng cửa cộng mức cho phép "
              + $"({QuyTacPhieu.Gio12(gioiHan!.Value)}). Hỏi khách dời sang ngày khác bên dưới; nếu khách không dời thì huỷ phiếu (không tính Không đến)."
            : $"Giờ hẹn mới {QuyTacPhieu.Gio12(moi)}, giờ xong dự kiến {QuyTacPhieu.Gio12(xong)}.";
    }

    [RelayCommand]
    private async Task XacNhanAsync()
    {
        Loi = string.Empty;

        KetQua kq;
        DateTime? gioMoi = null;
        if (LaBaoTre && !VuotGioDong)
        {
            kq = await _service.BaoTreAsync(_phieu.MaPhieu, PhutTreChon);
            gioMoi = _phieu.NgayGioHen.AddMinutes(PhutTreChon);
        }
        else
        {
            if (NgayMoi is null || GioMoiChon is null)
            {
                Loi = "Chọn ngày và giờ mới.";
                return;
            }

            gioMoi = NgayMoi.Value.Date + GioMoiChon.Gio;
            kq = await _service.DoiLichAsync(_phieu.MaPhieu, gioMoi.Value, doKhachBaoTre: LaBaoTre);
        }

        if (!kq.ThanhCong)
        {
            Loi = kq.ThongBao;
            return;
        }

        KetQuaThongBao = kq.ThongBao;
        GioHenMoiSauKhiLuu = gioMoi;
        Dong(true);
    }

    [RelayCommand]
    private void Huy() => Dong(false);
}
