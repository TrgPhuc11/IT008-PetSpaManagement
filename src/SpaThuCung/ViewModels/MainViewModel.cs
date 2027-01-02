using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using SpaThuCung.Services;
using Wpf.Ui.Controls;

namespace SpaThuCung.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IPhienLamViec _phien;
    private readonly IDieuHuongCuaSo _dieuHuong;
    private readonly IServiceProvider _sp;
    private readonly IHopThoaiService _hopThoai;
    private readonly ITheoDoiService _theoDoi;
    private SaoLuuViewModel? _saoLuu;
    private bool _daHuy;

    public MainViewModel(IPhienLamViec phien, IDieuHuongCuaSo dieuHuong, IServiceProvider sp, IHopThoaiService hopThoai,
        ITheoDoiService theoDoi)
    {
        _phien = phien;
        _dieuHuong = dieuHuong;
        _sp = sp;
        _hopThoai = hopThoai;
        _theoDoi = theoDoi;

        // Một ListBox duy nhất: "Quản lý" là nhãn nhóm không chọn được, chỉ có khi là Quản lý.
        var ds = new List<MucMenu>
        {
            new("Lịch hẹn", LoaiMuc.TheoDoi, SymbolRegular.ClipboardTaskListLtr24),
            new("Khách hàng", LoaiMuc.KhachHang, SymbolRegular.PersonBoard24),
            new("Thú cưng", LoaiMuc.ThuCung, SymbolRegular.AnimalDog24),
            new("Lịch sử dịch vụ", LoaiMuc.LichSu, SymbolRegular.History24),
            new("Dịch vụ & bảng giá", LoaiMuc.DichVu, SymbolRegular.Tag24),
        };
        if (_phien.LaQuanLy)
        {
            ds.Add(new MucMenu("Quản lý", LoaiMuc.TieuDeNhom));
            ds.Add(new MucMenu("Quản lý nhân viên", LoaiMuc.NhanVien, SymbolRegular.People24));
            ds.Add(new MucMenu("Lịch làm việc", LoaiMuc.LichLamViec, SymbolRegular.CalendarLtr24));
            ds.Add(new MucMenu("Thống kê doanh thu", LoaiMuc.ThongKe, SymbolRegular.DataBarVertical24));
            ds.Add(new MucMenu("Cấu hình hệ thống", LoaiMuc.CauHinh, SymbolRegular.Settings24));
            ds.Add(new MucMenu("Sao lưu & phục hồi", LoaiMuc.SaoLuu, SymbolRegular.Database24));
        }
        DanhSachMenu = ds;

        _phien.ThongTinThayDoi += KhiThongTinThayDoi;

        // Vào là mở Lịch hẹn.
        MucDangChon = ds[0];
    }

    public IReadOnlyList<MucMenu> DanhSachMenu { get; }

    public string HoTen => _phien.NhanVienHienTai?.HoTen ?? string.Empty;

    public string VaiTro => _phien.NhanVienHienTai?.VaiTro ?? string.Empty;

    /// <summary>Menu trái đang mở rộng (232px) hay thu gọn chỉ còn icon (52px). Chỉ trong phiên.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MenuThuGon))]
    [NotifyPropertyChangedFor(nameof(ChieuRongMenu))]
    private bool _menuMoRong = true;

    public bool MenuThuGon => !MenuMoRong;

    public GridLength ChieuRongMenu => new(MenuMoRong ? 232 : 52);

    [RelayCommand]
    private void DoiTrangThaiMenu() => MenuMoRong = !MenuMoRong;

    [ObservableProperty]
    private MucMenu? _mucDangChon;

    /// <summary>ViewModel của màn hình đang hiển thị (View ghép bằng DataTemplate).</summary>
    [ObservableProperty]
    private object? _manHinhHienTai;

    partial void OnMucDangChonChanged(MucMenu? value)
    {
        if (value is null || value.LaTieuDe) return;
        _ = MoManHinhAsync(value);
    }

    private async Task MoManHinhAsync(MucMenu muc)
    {
        object? vm = null;
        if (muc.Loai == LoaiMuc.TheoDoi)
            vm = _sp.GetRequiredService<TheoDoiViewModel>();
        else if (muc.Loai == LoaiMuc.KhachHang)
            vm = _sp.GetRequiredService<KhachHangViewModel>();
        else if (muc.Loai == LoaiMuc.ThuCung)
            vm = _sp.GetRequiredService<ThuCungViewModel>();
        else if (muc.Loai == LoaiMuc.LichSu)
            vm = _sp.GetRequiredService<LichSuViewModel>();
        else if (muc.Loai == LoaiMuc.DichVu)
            vm = _sp.GetRequiredService<DichVuViewModel>();
        else if (muc.Loai == LoaiMuc.NhanVien && _phien.LaQuanLy)
            vm = _sp.GetRequiredService<NhanVienViewModel>();
        else if (muc.Loai == LoaiMuc.LichLamViec && _phien.LaQuanLy)
            vm = _sp.GetRequiredService<LichLamViecViewModel>();
        else if (muc.Loai == LoaiMuc.CauHinh && _phien.LaQuanLy)
            vm = _sp.GetRequiredService<CauHinhViewModel>();
        else if (muc.Loai == LoaiMuc.ThongKe && _phien.LaQuanLy)
            vm = _sp.GetRequiredService<ThongKeViewModel>();
        else if (muc.Loai == LoaiMuc.SaoLuu && _phien.LaQuanLy)
            vm = _saoLuu is { DangXuLy: true } ? _saoLuu : _saoLuu = _sp.GetRequiredService<SaoLuuViewModel>();

        if (vm is null) return;

        ManHinhHienTai = vm;

        if (vm is ICoTaiDuLieu coDuLieu)
        {
            try
            {
                await coDuLieu.TaiDuLieuAsync();
            }
            catch (Exception)
            {
                // ViewModel tự hiển thị lỗi tải dữ liệu; không để async void làm sập app.
            }
        }
    }

    private void KhiThongTinThayDoi()
    {
        OnPropertyChanged(nameof(HoTen));
        OnPropertyChanged(nameof(VaiTro));
    }

    public void Dispose()
    {
        if (_daHuy) return;
        _daHuy = true;
        _phien.ThongTinThayDoi -= KhiThongTinThayDoi;
    }

    private const string TieuDeKhongDen = "Phiếu quá giờ hẹn";
    private bool _dangQuet;

    /// <summary>
    /// Tự chuyển Không đến các phiếu quá thời gian chờ (UC14, BR12): chạy lúc vào ứng dụng rồi mỗi phút một lần.
    /// Lỗi kết nối thì bỏ qua, lần sau quét lại.
    /// </summary>
    public async Task QuetKhongDenAsync(bool lucMoApp)
    {
        if (_dangQuet || _daHuy || _saoLuu is { DangXuLy: true }) return;
        _dangQuet = true;
        try
        {
            var kq = await _theoDoi.TuChuyenKhongDenAsync();
            if (!kq.ThanhCong || kq.DuLieu!.Count == 0) return;

            if (lucMoApp)
                _hopThoai.ThongBao($"{kq.DuLieu.Count} phiếu quá giờ hẹn đã được chuyển sang Không đến:\n\n{LietKe(kq.DuLieu)}", TieuDeKhongDen);
            if (ManHinhHienTai is TheoDoiViewModel lich) await lich.SauKhiKhongDenAsync(string.Join(", ", kq.DuLieu));
        }
        finally
        {
            _dangQuet = false;
        }
    }

    /// <summary>Trước khi tắt ứng dụng: còn phiếu quá hạn chưa chuyển thì hỏi xác nhận chuyển Không đến (BR12).</summary>
    public void HoiKhongDenTruocKhiTat()
    {
        // Chờ đồng bộ vì cửa sổ đang đóng; mất kết nối thì không giữ người dùng lại, lần mở sau quét lại.
        var doc = Task.Run(_theoDoi.LayQuaHenAsync);
        if (!doc.Wait(TimeSpan.FromSeconds(3)) || doc.Result.DuLieu is not { Count: > 0 } ds) return;
        if (!_hopThoai.XacNhan($"{ds.Count} phiếu đã quá giờ hẹn mà khách chưa đến:\n\n{LietKe(ds)}\n\nChuyển sang Không đến?", TieuDeKhongDen)) return;

        var kq = Task.Run(_theoDoi.TuChuyenKhongDenAsync).GetAwaiter().GetResult();
        if (!kq.ThanhCong) _hopThoai.ThongBao(kq.ThongBao, TieuDeKhongDen);
    }

    private static string LietKe(List<string> ds) =>
        string.Join("\n", ds.Take(10)) + (ds.Count > 10 ? $"\nvà {ds.Count - 10} phiếu khác (xem ở Lịch sử dịch vụ)" : string.Empty);

    /// <summary>
    /// Trước khi tắt app hoặc đăng xuất. False nếu đang sao lưu / phục hồi (tắt giữa chừng làm hỏng CSDL đang ghi đè),
    /// hoặc còn phiếu nhập dở và người dùng chọn nhập tiếp.
    /// </summary>
    public bool ChuanBiThoat()
    {
        if (_saoLuu is { DangXuLy: true })
        {
            _hopThoai.ThongBao("Đang sao lưu hoặc phục hồi dữ liệu, chờ xong rồi thoát.", "Sao lưu và phục hồi");
            return false;
        }
        return _hopThoai.DongCuaSoLapPhieu();
    }

    [RelayCommand]
    private void DoiMatKhau() => _dieuHuong.MoDoiMatKhau();

    [RelayCommand]
    private void DangXuat()
    {
        if (!ChuanBiThoat()) return;
        Dispose();
        _phien.DangXuat();
        _dieuHuong.VeDangNhap();
    }
}
