using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaThuCung.Models;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>Một lựa chọn Groomer trong form ("Chưa phân công" có Groomer = null).</summary>
public sealed record LuaChonGroomer(GroomerCaDto? Groomer, string HienThi);

/// <summary>Một mốc giờ hẹn chọn được, hiển thị 12 tiếng ví dụ "09:15 AM".</summary>
public sealed record MocGio(TimeSpan Gio)
{
    public string HienThi => QuyTacPhieu.Gio12(Gio);
}

/// <summary>
/// Màn Lập phiếu (UC10, FR07, mọi nhân viên): tìm hoặc thêm khách, chọn hoặc thêm thú cưng, cảnh báo khách bị cờ (BR05),
/// chọn dịch vụ với giá và thời lượng tra theo loài, cân nặng (BR08); Đặt lịch chọn ngày giờ theo ca và Groomer (UC12, UC13),
/// Walk-in gán lồng Walk-in trống (BR13). Groomer tuỳ chọn ở cả hai nguồn: để "Chưa phân công" rồi phân công sau (UC13).
/// Cảnh báo quá tải (BR11) chỉ hỏi lại, không chặn.
/// </summary>
public partial class LapPhieuViewModel : ObservableObject, ICoTaiDuLieu
{
    private const int SoKhachHienToiDa = 50;
    private const string TieuDeHoi = "Lập phiếu";

    private readonly IKhachHangService _khachHang;
    private readonly IAnhService _anh;
    private readonly IDichVuService _dichVu;
    private readonly IPhieuService _phieu;
    private readonly ICauHinhService _cauHinh;
    private readonly IHopThoaiService _hopThoai;

    private List<KhachHangDto> _tatCaKhach = new();
    private List<CaLamViecDto> _cacCa = new();
    private CaCuaGioHenDto? _caHienTai;

    // Tăng mỗi lần gửi yêu cầu, để bỏ kết quả của yêu cầu cũ về muộn.
    private int _lanTraGia;
    private int _lanTaiCa;
    private int _lanKiemTraThuCung;

    public LapPhieuViewModel(IKhachHangService khachHang, IDichVuService dichVu, IPhieuService phieu,
        ICauHinhService cauHinh, IHopThoaiService hopThoai, IAnhService anh)
    {
        _anh = anh;
        _khachHang = khachHang;
        _dichVu = dichVu;
        _phieu = phieu;
        _cauHinh = cauHinh;
        _hopThoai = hopThoai;
        _tcMoiLoai = LoaiThuCung.Cho;
        _ngayHen = DateTime.Today;
    }

    public IReadOnlyList<string> CacLoai { get; } = LoaiThuCung.TatCa;

    /// <summary>Báo cho nơi mở form (cửa sổ Lập phiếu từ Lịch hẹn) biết vừa lập xong một phiếu, để tải lại lịch.</summary>
    public event Action<KetQuaLapPhieu>? DaLapPhieu;

    // ---------- Vị trí trong hàng đợi (HangDoiPhieuViewModel) ----------

    /// <summary>Lập xong và form đã trống lại, để hàng đợi chuyển sang phiếu đang chờ.</summary>
    public event Action<LapPhieuViewModel>? DaXong;

    /// <summary>Số thứ tự trong cửa sổ, dùng đặt tên khi chưa chọn khách.</summary>
    public int SoThuTu { get; set; } = 1;

    /// <summary>Phiếu đang hiện trên cửa sổ; các phiếu còn lại đang chờ.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrangThaiHangDoi))]
    private bool _dangMo;

    public string TrangThaiHangDoi => DangMo ? "Đang nhập" : "Đang chờ";

    /// <summary>Ví dụ "Võ Thị Bích · Bông", chưa chọn khách thì "Phiếu 2".</summary>
    public string TenPhieu => KhachChon is null
        ? $"Phiếu {SoThuTu}"
        : KhachChon.HoTen + (ThuCungChon is null ? string.Empty : $" · {ThuCungChon.Ten}");

    // Giờ hẹn được yêu cầu chọn sẵn (bấm đúp ô trống trên lịch); áp dụng sau khi tải xong mốc giờ.
    private DateTime? _gioHenYeuCau;

    /// <summary>
    /// Chọn sẵn Đặt lịch với ngày và mốc giờ gần nhất không trước giờ đã cho (mở từ ô trống trên lịch hẹn).
    /// Gọi trước khi tải dữ liệu thì để dành, tải xong mới áp dụng.
    /// </summary>
    public void DatGioHen(DateTime gio)
    {
        _gioHenYeuCau = gio;
        if (CacMocGio.Count > 0) ApDungGioHenYeuCau();
    }

    private void ApDungGioHenYeuCau()
    {
        if (_gioHenYeuCau is not DateTime gio) return;
        _gioHenYeuCau = null;

        LaDatLich = true;
        NgayHen = gio.Date;
        GioHenChon = CacMocGio.FirstOrDefault(x => x.Gio >= gio.TimeOfDay) ?? CacMocGio.LastOrDefault();
    }

    // ---------- Hộp thông báo chung ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoThongBao))]
    private string _thongBao = string.Empty;

    [ObservableProperty]
    private LoaiThongBao _loaiThongBao;

    public bool CoThongBao => !string.IsNullOrEmpty(ThongBao);

    public void HienThongBao(string noiDung, LoaiThongBao loai)
    {
        LoaiThongBao = loai;
        ThongBao = noiDung;
    }

    // ---------- 1. Khách hàng ----------

    public ObservableCollection<KhachHangDto> KetQuaKhach { get; } = new();

    /// <summary>
    /// Dòng đang chọn trong danh sách kết quả tìm. Tách khỏi KhachChon để gõ tìm tiếp (danh sách đổi) không làm mất khách đã chọn.
    /// </summary>
    [ObservableProperty]
    private KhachHangDto? _khachTrongDanhSach;

    partial void OnKhachTrongDanhSachChanged(KhachHangDto? value)
    {
        if (value is null || value.MaKh == KhachChon?.MaKh) return;
        if (!XacNhanDoiKhach(value.HoTen))
        {
            HoanTacChonKhach();
            return;
        }
        KhachChon = value;
    }

    /// <summary>
    /// Phiếu đang nhập đã có dữ liệu người dùng nhập: dịch vụ đã chọn, cân nặng đã sửa hoặc đang thêm thú cưng.
    /// Chỉ chọn thú cưng (hoặc thú cưng tự chọn khi khách có một con) thì chưa tính, đổi khách không cần hỏi.
    /// </summary>
    private bool CoDuLieuPhieu =>
        DangThemThuCung
        || CacDichVu.Any(x => x.Chon)
        || (ThuCungChon is not null && CanNang != ThuCungChon.CanNangHienThi);

    /// <summary>
    /// Đang nhập phiếu cho một khách mà chọn khách khác: hỏi trước, vì thú cưng, cân nặng và dịch vụ đã chọn sẽ bị xoá.
    /// Chưa chọn khách hoặc phiếu chưa có gì thì đổi luôn.
    /// </summary>
    private bool XacNhanDoiKhach(string tenKhachMoi)
    {
        if (KhachChon is null || !CoDuLieuPhieu) return true;
        return _hopThoai.XacNhan(
            $"Phiếu đang nhập cho {KhachChon.HoTen}. Đổi sang {tenKhachMoi}?" + Environment.NewLine
            + "Thú cưng, cân nặng và các dịch vụ đã chọn sẽ bị xoá để nhập lại.", TieuDeHoi);
    }

    /// <summary>Không đổi khách: đưa dòng chọn trong danh sách về khách cũ (đặt sau khi ListBox cập nhật xong).</summary>
    private void HoanTacChonKhach()
    {
        void DatLai() => KhachTrongDanhSach = KetQuaKhach.FirstOrDefault(x => x.MaKh == KhachChon?.MaKh);
        var ngCanh = SynchronizationContext.Current;
        if (ngCanh is null) DatLai();
        else ngCanh.Post(_ => DatLai(), null);
    }

    [ObservableProperty]
    private string _tuKhoaKhach = string.Empty;

    partial void OnTuKhoaKhachChanged(string value) => LocKhach();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoKhach))]
    [NotifyPropertyChangedFor(nameof(CoCanhBaoKhach))]
    [NotifyPropertyChangedFor(nameof(CanhBaoKhach))]
    [NotifyPropertyChangedFor(nameof(ThongTinKhach))]
    [NotifyPropertyChangedFor(nameof(TenPhieu))]
    [NotifyCanExecuteChangedFor(nameof(MoThemThuCungCommand))]
    private KhachHangDto? _khachChon;

    public bool CoKhach => KhachChon is not null;

    /// <summary>BR05: khách có số lần Không đến từ ngưỡng cảnh báo trở lên. Chỉ cảnh báo, không chặn.</summary>
    public bool CoCanhBaoKhach => KhachChon?.CoCanhBao == true;

    public string CanhBaoKhach => KhachChon is { CoCanhBao: true } k
        ? $"Lưu ý: {k.HoTen} đã không đến {k.SoLanKhongDen} lần. Nên gọi xác nhận trước giờ hẹn; vẫn lập phiếu được."
        : string.Empty;

    public string ThongTinKhach => KhachChon is null
        ? "Chưa chọn khách"
        : $"{KhachChon.HoTen} · {KhachChon.Sdt}"
          + (KhachChon.SoLanKhongDen > 0 ? $" · không đến {KhachChon.SoLanKhongDen} lần" : string.Empty);

    partial void OnKhachChonChanged(KhachHangDto? oldValue, KhachHangDto? newValue)
    {
        // Đổi từ khách này sang khách khác: bỏ các dịch vụ đã chọn (chưa chọn khách mà chọn dịch vụ trước thì giữ).
        if (oldValue is not null)
            foreach (var d in CacDichVu) d.Chon = false;

        DangThemThuCung = false;
        ThuCungChon = null;
        CacThuCung.Clear();
        NapDichVuChuaCoThuCung();
        if (newValue is not null) _taiThuCung = TaiThuCungAsync(newValue.MaKh, _maThuCungNhap);
    }

    /// <summary>"Danh sách khách" khi ô tìm trống, "Kết quả tìm kiếm" khi đang gõ.</summary>
    [ObservableProperty]
    private string _tieuDeDanhSachKhach = "Danh sách khách";

    private void LocKhach()
    {
        var tuKhoa = TimKiemChu.BoDau(TuKhoaKhach.Trim());
        KetQuaKhach.Clear();

        // Chưa gõ gì: hiện mọi khách, khách vừa lập phiếu gần nhất lên đầu để chọn nhanh.
        if (tuKhoa.Length == 0)
        {
            TieuDeDanhSachKhach = "Danh sách khách";
            foreach (var k in _tatCaKhach
                         .OrderByDescending(x => x.GanNhat ?? DateTime.MinValue).ThenByDescending(x => x.MaKh))
                KetQuaKhach.Add(k);
            return;
        }

        TieuDeDanhSachKhach = "Kết quả tìm kiếm";
        foreach (var k in _tatCaKhach.Where(x => TimKiemChu.Khop(tuKhoa, x.HoTen, x.Sdt, x.MaHienThi)).Take(SoKhachHienToiDa))
            KetQuaKhach.Add(k);
    }

    // Thêm khách nhanh (UC10 bước 1: chưa có thì tạo hồ sơ mới).

    [ObservableProperty]
    private bool _dangThemKhach;

    [ObservableProperty]
    private string _khachMoiHoTen = string.Empty;

    [ObservableProperty]
    private string _khachMoiSdt = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoiKhachMoi))]
    private string _loiKhachMoi = string.Empty;

    public bool CoLoiKhachMoi => !string.IsNullOrEmpty(LoiKhachMoi);

    [RelayCommand]
    private void MoThemKhach()
    {
        if (!XacNhanDoiKhach("khách mới")) return;

        // Ô tìm đang là số thì điền sẵn vào SĐT, là chữ thì điền vào họ tên.
        var tk = TuKhoaKhach.Trim();
        var laSo = tk.Length > 0 && tk.All(c => char.IsDigit(c) || c == ' ');
        KhachMoiSdt = laSo ? tk.Replace(" ", string.Empty) : string.Empty;
        KhachMoiHoTen = laSo ? string.Empty : tk;
        LoiKhachMoi = string.Empty;
        DangThemKhach = true;
    }

    [RelayCommand]
    private void HuyThemKhach() => DangThemKhach = false;

    [RelayCommand]
    private async Task LuuKhachMoiAsync()
    {
        var nhap = new KhachHangNhap(KhachMoiHoTen, KhachMoiSdt, null);
        var loi = QuyTacKhachHang.KiemTraHoTen(nhap.HoTen) ?? QuyTacKhachHang.KiemTraSdt(nhap.Sdt);
        if (loi is not null)
        {
            LoiKhachMoi = loi;
            return;
        }

        var kq = await _khachHang.ThemKhachAsync(nhap);
        if (!kq.ThanhCong)
        {
            LoiKhachMoi = kq.ThongBao;
            return;
        }

        DangThemKhach = false;
        await TaiKhachAsync();
        KhachChon = _tatCaKhach.FirstOrDefault(x => x.MaKh == kq.DuLieu!.MaKh);
        TuKhoaKhach = KhachChon?.Sdt ?? string.Empty;
        KhachTrongDanhSach = KhachChon;
        HienThongBao(kq.ThongBao, kq.DuLieu!.DaCoHoSo ? LoaiThongBao.CanhBao : LoaiThongBao.ThanhCong);
    }

    // ---------- 2. Thú cưng ----------

    public ObservableCollection<ThuCungDto> CacThuCung { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoThuCung))]
    [NotifyPropertyChangedFor(nameof(TenPhieu))]
    [NotifyCanExecuteChangedFor(nameof(DoiAnhDaiDienCommand))]
    private ThuCungDto? _thuCungChon;

    /// <summary>Đặt hoặc đổi ảnh đại diện của thú cưng đang chọn (giúp nhận ra thú cưng khi tìm, FR15).</summary>
    [RelayCommand(CanExecute = nameof(CoThuCung))]
    private async Task DoiAnhDaiDienAsync()
    {
        if (ThuCungChon is not { } tc) return;
        var kq = await AnhDaiDienThuCung.DoiAsync(_anh, _hopThoai, tc);
        if (kq is not null) HienThongBao(kq.ThongBao, kq.ThanhCong ? LoaiThongBao.ThanhCong : LoaiThongBao.Loi);
    }

    public bool CoThuCung => ThuCungChon is not null;

    /// <summary>Lý do không lập được phiếu cho thú cưng đang chọn (chưa tiêm phòng, đang có phiếu); rỗng nếu được.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoiThuCung))]
    private string _loiThuCung = string.Empty;

    public bool CoLoiThuCung => !string.IsNullOrEmpty(LoiThuCung);

    /// <summary>Nhắc thú cưng đang có phiếu khác (không chặn): mỗi ngày chỉ một phiếu, ngày khác vẫn lập được (BR06).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoGhiChuThuCung))]
    private string _ghiChuThuCung = string.Empty;

    public bool CoGhiChuThuCung => !string.IsNullOrEmpty(GhiChuThuCung);

    /// <summary>Cân nặng lúc lập phiếu (mặc định lấy từ hồ sơ, sửa được nếu vừa cân lại).</summary>
    [ObservableProperty]
    private string _canNang = string.Empty;

    partial void OnThuCungChonChanged(ThuCungDto? value)
    {
        LoiThuCung = string.Empty;
        GhiChuThuCung = string.Empty;
        // Dịch vụ luôn hiện sẵn; đổi thú cưng thì giá cũ bị xoá cho đến khi tra lại (giữ dịch vụ đã chọn).
        NapDichVuChuaCoThuCung();
        if (value is null)
        {
            CanNang = string.Empty;
            return;
        }

        if (!value.DaTiemPhong)
            LoiThuCung = $"{value.Ten} chưa được xác nhận tiêm phòng nên chưa lập phiếu được (BR06). "
                         + "Xác nhận ở trang Thú cưng rồi quay lại cửa sổ này.";
        else
            _ = KiemTraPhieuDangCoAsync(value.MaThuCung);

        // Đổi CanNang sẽ tra giá; cùng giá trị thì tra trực tiếp.
        var kg = value.CanNangHienThi;
        if (CanNang == kg) _ = TraGiaAsync();
        else CanNang = kg;
    }

    partial void OnCanNangChanged(string value) => _ = TraGiaAsync();

    private async Task TaiThuCungAsync(int maKh, int? chonMa)
    {
        var kq = await _khachHang.LayDanhSachThuCungAsync(maKh);
        if (KhachChon?.MaKh != maKh) return;
        if (!kq.ThanhCong)
        {
            HienThongBao(kq.ThongBao, LoaiThongBao.Loi);
            return;
        }

        CacThuCung.Clear();
        foreach (var tc in kq.DuLieu!) CacThuCung.Add(tc);

        ThuCungChon = chonMa is int ma
            ? CacThuCung.FirstOrDefault(x => x.MaThuCung == ma)
            : CacThuCung.Count == 1 ? CacThuCung[0] : null;
    }

    private async Task KiemTraPhieuDangCoAsync(int maThuCung)
    {
        var lan = ++_lanKiemTraThuCung;
        var kq = await _phieu.TimPhieuDangHoatDongAsync(maThuCung);
        var tc = ThuCungChon;
        if (lan != _lanKiemTraThuCung || tc is null || tc.MaThuCung != maThuCung) return;

        if (!kq.ThanhCong) LoiThuCung = kq.ThongBao;
        else if (kq.DuLieu is not null)
            GhiChuThuCung = $"{tc.Ten} {kq.DuLieu}. Vẫn lập thêm phiếu được cho ngày khác (mỗi ngày một phiếu).";
    }

    // Thêm thú cưng nhanh (UC10 bước 2).

    [ObservableProperty]
    private bool _dangThemThuCung;

    [ObservableProperty]
    private string _tcMoiTen = string.Empty;

    [ObservableProperty]
    private string _tcMoiLoai;

    [ObservableProperty]
    private string _tcMoiCanNang = string.Empty;

    [ObservableProperty]
    private bool _tcMoiDaTiemPhong;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoiThuCungMoi))]
    private string _loiThuCungMoi = string.Empty;

    public bool CoLoiThuCungMoi => !string.IsNullOrEmpty(LoiThuCungMoi);

    [RelayCommand(CanExecute = nameof(CoKhach))]
    private void MoThemThuCung()
    {
        TcMoiTen = string.Empty;
        TcMoiLoai = LoaiThuCung.Cho;
        TcMoiCanNang = string.Empty;
        TcMoiDaTiemPhong = false;
        LoiThuCungMoi = string.Empty;
        DangThemThuCung = true;
    }

    [RelayCommand]
    private void HuyThemThuCung() => DangThemThuCung = false;

    [RelayCommand]
    private async Task LuuThuCungMoiAsync()
    {
        var khach = KhachChon;
        if (khach is null) return;

        if (!DongGiaViewModel.DocKg(TcMoiCanNang, out var kg))
        {
            LoiThuCungMoi = "Cân nặng phải là số kg, ví dụ 4,5.";
            return;
        }

        var nhap = new ThuCungNhap(khach.MaKh, TcMoiTen, TcMoiLoai, kg, TcMoiDaTiemPhong, null);
        var loi = QuyTacKhachHang.KiemTraTenThuCung(nhap.Ten)
                  ?? QuyTacKhachHang.KiemTraLoai(nhap.Loai)
                  ?? QuyTacKhachHang.KiemTraCanNang(nhap.CanNang);
        if (loi is not null)
        {
            LoiThuCungMoi = loi;
            return;
        }

        var kq = await _khachHang.ThemThuCungAsync(nhap);
        if (!kq.ThanhCong)
        {
            LoiThuCungMoi = kq.ThongBao;
            return;
        }

        DangThemThuCung = false;
        HienThongBao(kq.ThongBao, LoaiThongBao.ThanhCong);
        await TaiThuCungAsync(khach.MaKh, kq.DuLieu);
    }

    // ---------- 3. Dịch vụ ----------

    public ObservableCollection<DichVuPhieuViewModel> CacDichVu { get; } = new();

    private const string GhiChuChuaCoThuCung = "Bấm chọn dịch vụ trước hoặc sau đều được. Chọn thú cưng để tính giá và tổng tiền.";

    [ObservableProperty]
    private string _ghiChuDichVu = GhiChuChuaCoThuCung;

    /// <summary>Các dịch vụ đang cung cấp (mã, tên), tải một lần để hiện sẵn khi chưa chọn thú cưng.</summary>
    private List<(int MaDv, string TenDv)> _dsDichVu = new();

    /// <summary>Hiện danh sách dịch vụ chưa có giá (chưa chọn thú cưng), giữ các dịch vụ đã bấm chọn.</summary>
    private void NapDichVuChuaCoThuCung()
    {
        var cu = CacDichVu.ToDictionary(x => x.MaDv);
        CacDichVu.Clear();
        foreach (var (maDv, tenDv) in _dsDichVu)
        {
            var dong = DichVuPhieuViewModel.ChuaCoThuCung(maDv, tenDv, TinhTong);
            if (cu.TryGetValue(maDv, out var dongCu) && dongCu.Chon) dong.Chon = true;
            CacDichVu.Add(dong);
        }

        GhiChuDichVu = GhiChuChuaCoThuCung;
        TinhTong();
    }

    [ObservableProperty]
    private string _tongTienHienThi = "0";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TomTatThoiGian))]
    private string _tongThoiLuongHienThi = "0 phút";

    /// <summary>Ví dụ "20 phút · Dự kiến xong lúc 09:20 AM".</summary>
    public string TomTatThoiGian =>
        TongThoiLuongHienThi + (GioXongDuKien.Length > 0 ? $" · {GioXongDuKien}" : string.Empty);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TomTatThoiGian))]
    private string _gioXongDuKien = string.Empty;

    /// <summary>Tổng thời lượng các dịch vụ đã chọn (dòng nhập tay chưa hợp lệ tính 0).</summary>
    private int _tongPhut;

    private async Task TraGiaAsync()
    {
        var tc = ThuCungChon;
        var lan = ++_lanTraGia;
        if (tc is null) return;

        if (!DongGiaViewModel.DocKg(CanNang, out var kg) || QuyTacKhachHang.KiemTraCanNang(kg) is not null)
        {
            GhiChuDichVu = "Cân nặng phải là số kg lớn hơn 0, ví dụ 4,5.";
            return;
        }

        var kq = await _dichVu.TraGiaAsync(tc.Loai, kg);
        if (lan != _lanTraGia || ThuCungChon?.MaThuCung != tc.MaThuCung) return;
        if (!kq.ThanhCong)
        {
            GhiChuDichVu = kq.ThongBao;
            return;
        }

        // Giữ lựa chọn và ô nhập tay của các dịch vụ khi tra lại theo cân nặng mới.
        var cu = CacDichVu.ToDictionary(x => x.MaDv);
        CacDichVu.Clear();
        foreach (var g in kq.DuLieu!)
        {
            var dong = new DichVuPhieuViewModel(g, TinhTong);
            if (cu.TryGetValue(g.MaDv, out var dongCu)) dong.ChepTu(dongCu);
            CacDichVu.Add(dong);
        }

        GhiChuDichVu = CacDichVu.Count == 0
            ? "Chưa có dịch vụ nào đang cung cấp."
            : $"Giá theo {tc.Loai} {QuyTacDichVu.KgHienThi(kg)} kg. Không có khoảng cân phù hợp thì nhập tay và ghi lý do.";
        TinhTong();
    }

    private void TinhTong()
    {
        var chon = CacDichVu.Where(x => x.Chon).ToList();
        TongTienHienThi = QuyTacDichVu.TienHienThi(chon.Sum(x => x.DonGia ?? 0));
        _tongPhut = chon.Sum(x => x.ThoiLuong ?? 0);
        TongThoiLuongHienThi = $"{_tongPhut} phút";
        CapNhatCanhBao();
    }

    // ---------- 4. Tiếp nhận ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LaWalkIn))]
    private bool _laDatLich = true;

    public bool LaWalkIn
    {
        get => !LaDatLich;
        set => LaDatLich = !value;
    }

    partial void OnLaDatLichChanged(bool value) => _ = TaiCaVaLongAsync();

    [ObservableProperty]
    private DateTime? _ngayHen;

    partial void OnNgayHenChanged(DateTime? value) => _ = TaiCaVaLongAsync();

    public ObservableCollection<MocGio> CacMocGio { get; } = new();

    [ObservableProperty]
    private MocGio? _gioHenChon;

    partial void OnGioHenChonChanged(MocGio? value) => _ = TaiCaVaLongAsync();

    public ObservableCollection<LuaChonGroomer> CacGroomer { get; } = new();

    [ObservableProperty]
    private LuaChonGroomer? _groomerChon;

    partial void OnGroomerChonChanged(LuaChonGroomer? value) => CapNhatCanhBao();

    public ObservableCollection<LongTrongDto> CacLongTrong { get; } = new();

    [ObservableProperty]
    private LongTrongDto? _longChon;

    /// <summary>Ví dụ "Ca sáng 08:00–14:30 · 2 Groomer có lịch" hoặc lý do không xếp được.</summary>
    [ObservableProperty]
    private string _thongTinCa = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoiCa))]
    private string _loiCa = string.Empty;

    public bool CoLoiCa => !string.IsNullOrEmpty(LoiCa);

    [ObservableProperty]
    private string _thongTinLong = string.Empty;

    /// <summary>Cảnh báo không chặn (BR11), mỗi dòng một cảnh báo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoCanhBaoQuaTai))]
    private string _canhBaoQuaTai = string.Empty;

    public bool CoCanhBaoQuaTai => !string.IsNullOrEmpty(CanhBaoQuaTai);

    [RelayCommand]
    private Task LamMoiTiepNhanAsync() => TaiCaVaLongAsync();

    /// <summary>Giờ hẹn theo lựa chọn hiện tại: Walk-in là bây giờ; Đặt lịch là ngày + mốc giờ đã chọn.</summary>
    private DateTime? GioHenHienTai()
    {
        if (LaWalkIn) return QuyTacPhieu.CatGiay(DateTime.Now);
        if (NgayHen is null || GioHenChon is null) return null;
        return NgayHen.Value.Date + GioHenChon.Gio;
    }

    private async Task TaiCaVaLongAsync()
    {
        var lan = ++_lanTaiCa;
        _caHienTai = null;
        LoiCa = string.Empty;
        ThongTinCa = string.Empty;

        var gioHen = GioHenHienTai();
        var maGroomerCu = GroomerChon?.Groomer?.MaNv;
        var maLongCu = LongChon?.MaLong;

        if (gioHen is null)
        {
            NapGroomer(null, maGroomerCu);
            ThongTinCa = "Chọn ngày và giờ hẹn.";
            return;
        }

        var kqCa = await _phieu.LayCaVaGroomerAsync(gioHen.Value);
        List<LongTrongDto>? longTrong = null;
        string? loiLong = null;
        if (LaWalkIn)
        {
            var kqLong = await _phieu.LayLongTrongAsync(LoaiLong.WalkIn);
            if (kqLong.ThanhCong) longTrong = kqLong.DuLieu;
            else loiLong = kqLong.ThongBao;
        }
        if (lan != _lanTaiCa) return;

        if (!kqCa.ThanhCong)
        {
            LoiCa = kqCa.ThongBao;
            NapGroomer(null, maGroomerCu);
        }
        else
        {
            _caHienTai = kqCa.DuLieu!;
            var ca = _caHienTai.Ca;
            ThongTinCa = $"{ca.TenCa} {QuyTacPhieu.Gio12(ca.GioBatDau)}–{QuyTacPhieu.Gio12(ca.GioKetThuc)} · "
                         + $"{_caHienTai.Groomer.Count} Groomer có lịch"
                         + (LaWalkIn ? $" · giờ tiếp nhận {QuyTacPhieu.Gio12(gioHen.Value)}" : string.Empty);
            // Ca chưa có Groomer trong lịch vẫn lập phiếu được (Groomer phân công sau), chỉ nhắc ở dòng thông tin.
            if (_caHienTai.Groomer.Count == 0)
                ThongTinCa += " (chưa có Groomer trong lịch, phân công sau)";
            NapGroomer(_caHienTai, maGroomerCu);
        }

        CacLongTrong.Clear();
        if (LaWalkIn)
        {
            foreach (var l in longTrong ?? new List<LongTrongDto>()) CacLongTrong.Add(l);
            LongChon = CacLongTrong.FirstOrDefault(x => x.MaLong == maLongCu) ?? CacLongTrong.FirstOrDefault();
            ThongTinLong = loiLong
                           ?? (CacLongTrong.Count == 0
                               ? "Đã hết lồng Walk-in trống, không nhận được khách Walk-in (BR13)."
                               : $"Còn {CacLongTrong.Count} lồng Walk-in trống.");
        }
        else
        {
            LongChon = null;
            ThongTinLong = string.Empty;
        }

        CapNhatCanhBao();
    }

    private void NapGroomer(CaCuaGioHenDto? ca, int? maGiuLai)
    {
        CacGroomer.Clear();
        // Lập phiếu chưa cần phân công Groomer (cả Đặt lịch lẫn Walk-in); phân công sau ở màn Theo dõi (UC13).
        CacGroomer.Add(new LuaChonGroomer(null, "Chưa phân công"));
        foreach (var g in ca?.Groomer ?? new List<GroomerCaDto>())
            CacGroomer.Add(new LuaChonGroomer(g, g.HienThi));

        GroomerChon = CacGroomer.FirstOrDefault(x => x.Groomer?.MaNv == maGiuLai && maGiuLai is not null)
                      ?? CacGroomer[0];
    }

    private void CapNhatCanhBao()
    {
        var gioHen = GioHenHienTai();
        if (_caHienTai is null || gioHen is null)
        {
            CanhBaoQuaTai = string.Empty;
            GioXongDuKien = string.Empty;
            return;
        }

        GioXongDuKien = _tongPhut > 0
            ? $"Dự kiến xong lúc {QuyTacPhieu.Gio12(gioHen.Value.AddMinutes(_tongPhut))}"
            : string.Empty;
        CanhBaoQuaTai = string.Join(Environment.NewLine,
            QuyTacPhieu.CanhBaoQuaTai(_caHienTai.Ca, gioHen.Value, _tongPhut, GroomerChon?.Groomer));
    }

    // ---------- Tải dữ liệu, lưu ----------

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LuuCommand))]
    private bool _dangLuu;

    public async Task TaiDuLieuAsync()
    {
        var kqCa = await _cauHinh.LayDanhSachCaAsync();
        if (!kqCa.ThanhCong)
        {
            HienThongBao(kqCa.ThongBao, LoaiThongBao.Loi);
            return;
        }
        _cacCa = kqCa.DuLieu!;
        CacMocGio.Clear();
        foreach (var t in QuyTacPhieu.CacMocGio(_cacCa)) CacMocGio.Add(new MocGio(t));

        var kqDv = await _dichVu.LayDanhSachAsync();
        if (kqDv.ThanhCong)
        {
            _dsDichVu = kqDv.DuLieu!.Where(x => !x.NgungCungCap).Select(x => (x.MaDv, x.TenDv)).ToList();
            NapDichVuChuaCoThuCung();
        }
        else HienThongBao(kqDv.ThongBao, LoaiThongBao.Loi);

        if (!await TaiKhachAsync()) return;
        if (_gioHenYeuCau is not null) ApDungGioHenYeuCau();
        else ChonMocGioMacDinh();
        await TaiCaVaLongAsync();
        _daTai = true;
    }

    private bool _daTai;

    /// <summary>
    /// Quay lại phiếu đang chờ: tải lại khách, ca và lồng trống, vì phiếu khác có thể vừa thêm khách hoặc lấy mất lồng.
    /// Những gì đã nhập giữ nguyên.
    /// </summary>
    public async Task QuayLaiAsync()
    {
        if (!_daTai || _dangMoNhap || DangLuu) return;
        await TaiKhachAsync();
        KhachTrongDanhSach = KetQuaKhach.FirstOrDefault(x => x.MaKh == KhachChon?.MaKh);
        await TaiCaVaLongAsync();
    }

    /// <summary>
    /// Cửa sổ vừa được mở lại: thú cưng đang chọn chưa tiêm phòng thì đọc lại hồ sơ, vì người dùng có thể vừa sang
    /// trang Thú cưng xác nhận. Chọn lại đúng khách đó không tải lại nên phải tự làm ở đây.
    /// </summary>
    public async Task TaiLaiNeuChuaTiemPhongAsync()
    {
        if (ThuCungChon is not { DaTiemPhong: false } tc || _dangMoNhap || DangLuu) return;
        var kg = CanNang;
        await TaiThuCungAsync(tc.MaKh, tc.MaThuCung);
        if (ThuCungChon?.MaThuCung == tc.MaThuCung) CanNang = kg;
    }

    private async Task<bool> TaiKhachAsync()
    {
        var kq = await _khachHang.LayDanhSachKhachAsync();
        if (!kq.ThanhCong)
        {
            HienThongBao(kq.ThongBao, LoaiThongBao.Loi);
            return false;
        }
        _tatCaKhach = kq.DuLieu!;
        LocKhach();
        return true;
    }

    /// <summary>Mốc giờ đầu tiên sau bây giờ của ngày đang chọn (hôm nay) hoặc mốc đầu ngày.</summary>
    private void ChonMocGioMacDinh()
    {
        var ngay = NgayHen?.Date ?? DateTime.Today;
        var bayGio = DateTime.Now;
        GioHenChon = CacMocGio.FirstOrDefault(x => ngay + x.Gio > bayGio);
        if (GioHenChon is null && CacMocGio.Count > 0 && ngay == DateTime.Today)
        {
            // Hôm nay đã hết giờ làm: chuyển sang ngày mai.
            NgayHen = DateTime.Today.AddDays(1);
            GioHenChon = CacMocGio[0];
        }
    }

    private bool CoTheLuu() => !DangLuu;

    [RelayCommand(CanExecute = nameof(CoTheLuu))]
    private async Task LuuAsync()
    {
        ThongBao = string.Empty;

        var tc = ThuCungChon;
        if (KhachChon is null || tc is null)
        {
            HienThongBao("Chọn khách và thú cưng.", LoaiThongBao.Loi);
            return;
        }
        if (CoLoiThuCung)
        {
            HienThongBao(LoiThuCung, LoaiThongBao.Loi);
            return;
        }
        if (!DongGiaViewModel.DocKg(CanNang, out var kg) || QuyTacKhachHang.KiemTraCanNang(kg) is not null)
        {
            HienThongBao("Cân nặng phải là số kg lớn hơn 0, ví dụ 4,5.", LoaiThongBao.Loi);
            return;
        }

        var chon = CacDichVu.Where(x => x.Chon).ToList();
        if (chon.Count == 0)
        {
            HienThongBao("Chọn ít nhất một dịch vụ.", LoaiThongBao.Loi);
            return;
        }
        var dong = new List<DongDichVuNhap>();
        foreach (var d in chon)
        {
            var loi = d.ThuChuyen(out var nhap);
            if (loi is not null)
            {
                HienThongBao(loi, LoaiThongBao.Loi);
                return;
            }
            dong.Add(nhap!);
        }

        var gioHen = GioHenHienTai();
        if (gioHen is null)
        {
            HienThongBao("Chọn ngày và giờ hẹn.", LoaiThongBao.Loi);
            return;
        }
        if (CoLoiCa)
        {
            HienThongBao(LoiCa, LoaiThongBao.Loi);
            return;
        }
        if (LaWalkIn && LongChon is null)
        {
            HienThongBao("Chọn lồng Walk-in trống.", LoaiThongBao.Loi);
            return;
        }

        // BR11: chỉ cảnh báo, người dùng quyết định có lưu không.
        if (CoCanhBaoQuaTai
            && !_hopThoai.XacNhan(CanhBaoQuaTai + Environment.NewLine + Environment.NewLine + "Vẫn lập phiếu?", TieuDeHoi))
            return;

        var phieu = new PhieuMoi(tc.MaThuCung, LaWalkIn ? NguonTiepNhan.WalkIn : NguonTiepNhan.DatLich,
            LaWalkIn ? null : gioHen, kg, GroomerChon?.Groomer?.MaNv, LaWalkIn ? LongChon!.MaLong : null, dong, _maNhap);

        DangLuu = true;
        try
        {
            var kq = await _phieu.LapPhieuAsync(phieu);
            if (!kq.ThanhCong)
            {
                HienThongBao(kq.ThongBao, LoaiThongBao.Loi);
                // Lồng, Groomer có thể vừa đổi ở máy khác.
                await TaiCaVaLongAsync();
                return;
            }

            var r = kq.DuLieu!;
            var thongBao = $"{kq.ThongBao} Tổng {QuyTacDichVu.TienHienThi(r.TongTien)} đ, {r.TongThoiGian} phút.";
            var coCo = CoCanhBaoKhach;
            DaLapPhieu?.Invoke(r);
            await LamLaiAsync();
            HienThongBao(thongBao, coCo ? LoaiThongBao.CanhBao : LoaiThongBao.ThanhCong);
        }
        finally
        {
            DangLuu = false;
        }
        DaXong?.Invoke(this);
    }

    /// <summary>Xoá form để lập phiếu mới (giữ ngày hẹn và nguồn tiếp nhận).</summary>
    [RelayCommand]
    private async Task LamLaiAsync()
    {
        ThongBao = string.Empty;
        _maNhap = null;
        _nhapGoc = null;
        DangThemKhach = false;
        DangThemThuCung = false;
        TuKhoaKhach = string.Empty;
        CacDichVu.Clear();
        KhachChon = null;
        KhachTrongDanhSach = null;
        NapDichVuChuaCoThuCung();
        await TaiKhachAsync();
        ChonMocGioMacDinh();
        await TaiCaVaLongAsync();
    }

    // ---------- Phiếu nháp ----------

    // Phiếu nháp đang mở và nội dung của nó lúc mở, để biết người dùng có sửa gì không.
    private int? _maNhap;

    /// <summary>Phiếu nháp đang mở trong form này, null nếu là phiếu mới.</summary>
    public int? MaNhap => _maNhap;

    private string? _nhapGoc;
    private bool _dangMoNhap;

    // Thú cưng cần chọn khi tải thú cưng của khách trong phiếu nháp, và lần tải đó để chờ xong.
    private int? _maThuCungNhap;
    private Task _taiThuCung = Task.CompletedTask;

    /// <summary>Người dùng đã nhập gì đó (chọn khách, dịch vụ hoặc đang thêm khách).</summary>
    public bool CoNhapDo =>
        KhachChon is not null
        || CacDichVu.Any(x => x.Chon)
        || (DangThemKhach && (KhachMoiHoTen + KhachMoiSdt).Trim().Length > 0);

    private NoiDungNhap TaoNoiDungNhap() => new(
        KhachChon?.MaKh,
        DangThemKhach ? new KhachMoiNhap(KhachMoiHoTen, KhachMoiSdt) : null,
        ThuCungChon?.MaThuCung,
        DangThemThuCung ? new ThuCungMoiNhap(TcMoiTen, TcMoiLoai, TcMoiCanNang, TcMoiDaTiemPhong) : null,
        CanNang, LaDatLich, NgayHen, GioHenChon?.Gio, GroomerChon?.Groomer?.MaNv,
        CacDichVu.Where(x => x.Chon).Select(x => new DichVuNhapDo(x.MaDv, x.GiaNhap, x.ThoiLuongNhap, x.GhiChu)).ToList());

    /// <summary>Có nội dung nhập dở chưa được lưu (phiếu nháp mở ra mà chưa sửa gì thì không tính).</summary>
    public bool CoThayDoiChuaLuu =>
        !_dangMoNhap && CoNhapDo && _nhapGoc != JsonSerializer.Serialize(TaoNoiDungNhap());

    /// <summary>Hỏi lưu tạm khi đóng phiếu lúc nhập dở. False nếu phải giữ phiếu mở.</summary>
    public bool XacNhanDong()
    {
        if (DangLuu)
        {
            HienThongBao("Đang lưu phiếu, chờ lưu xong rồi đóng.", LoaiThongBao.CanhBao);
            return false;
        }
        if (!CoThayDoiChuaLuu) return true;

        var chon = _hopThoai.XacNhanHoacHuy(
            "Phiếu chưa hoàn tất. Lưu tạm để làm tiếp sau?" + Environment.NewLine + Environment.NewLine
            + "Có (Yes): lưu vào mục Phiếu nháp ở màn Lịch hẹn, chưa lên lịch." + Environment.NewLine
            + (_maNhap is null ? "Không (No): bỏ những gì đã nhập." : "Không (No): bỏ thay đổi, giữ phiếu nháp như cũ.") + Environment.NewLine
            + "Huỷ (Cancel): quay lại nhập tiếp.", TieuDeHoi);
        if (chon is null) return false;
        return chon == false || LuuTam();
    }

    /// <summary>Lưu những gì đã nhập thành phiếu nháp. Lỗi thì báo trên form và trả về false.</summary>
    public bool LuuTam()
    {
        var noiDung = TaoNoiDungNhap();
        var khach = KhachChon?.HoTen ?? (DangThemKhach && KhachMoiHoTen.Trim().Length > 0 ? KhachMoiHoTen.Trim() : "Chưa chọn khách");
        var hen = LaWalkIn ? "Walk-in" : GioHenHienTai() is DateTime g ? $"hẹn {QuyTacPhieu.NgayGio(g)}" : "chưa chọn giờ";
        var moTa = $"{khach} · {ThuCungChon?.Ten ?? "chưa chọn thú cưng"} · {hen}";

        // Chờ lưu xong mới cho đóng, vì cửa sổ có thể đang đóng theo ứng dụng.
        var kq = Task.Run(() => _phieu.LuuNhapAsync(_maNhap, moTa, noiDung)).GetAwaiter().GetResult();
        if (!kq.ThanhCong) HienThongBao($"Chưa lưu tạm được: {kq.ThongBao}", LoaiThongBao.Loi);
        return kq.ThanhCong;
    }

    /// <summary>Điền lại form từ phiếu nháp (gọi sau TaiDuLieuAsync). Giá, Groomer, lồng lấy theo hiện tại.</summary>
    public async Task MoNhapAsync(int maNhap)
    {
        _dangMoNhap = true;
        try
        {
            var kq = await _phieu.LayNhapAsync(maNhap);
            if (!kq.ThanhCong)
            {
                HienThongBao(kq.ThongBao, LoaiThongBao.Loi);
                return;
            }
            var nd = kq.DuLieu!;

            _maThuCungNhap = nd.MaThuCung;
            KhachChon = _tatCaKhach.FirstOrDefault(x => x.MaKh == nd.MaKh);
            await _taiThuCung;
            _maThuCungNhap = null;
            if (KhachChon?.MaKh != nd.MaKh || (nd.MaThuCung is not null && ThuCungChon is null))
            {
                // Không gắn với phiếu nháp nữa, để lần lưu tạm sau không ghi đè mất nội dung cũ.
                HienThongBao("Không tải được khách hoặc thú cưng của phiếu nháp, hãy đóng cửa sổ và mở lại.", LoaiThongBao.Loi);
                return;
            }
            KhachTrongDanhSach = KetQuaKhach.FirstOrDefault(x => x.MaKh == nd.MaKh);

            if (nd.KhachMoi is { } k)
                (KhachMoiHoTen, KhachMoiSdt, DangThemKhach) = (k.HoTen, k.Sdt, true);
            if (nd.ThuCungMoi is { } t)
                (TcMoiTen, TcMoiLoai, TcMoiCanNang, TcMoiDaTiemPhong, DangThemThuCung) = (t.Ten, t.Loai, t.CanNang, t.DaTiemPhong, true);

            if (ThuCungChon is not null)
            {
                CanNang = nd.CanNang;
                await TraGiaAsync();
            }
            foreach (var d in nd.DichVu)
            {
                if (CacDichVu.FirstOrDefault(x => x.MaDv == d.MaDv) is not { } dong) continue;
                (dong.Chon, dong.GiaNhap, dong.ThoiLuongNhap, dong.GhiChu) = (true, d.Gia, d.ThoiLuong, d.GhiChu);
            }

            LaDatLich = nd.LaDatLich;
            NgayHen = nd.NgayHen;
            GioHenChon = CacMocGio.FirstOrDefault(x => x.Gio == nd.GioHen);
            await TaiCaVaLongAsync();
            GroomerChon = CacGroomer.FirstOrDefault(x => x.Groomer?.MaNv == nd.MaGroomer) ?? CacGroomer[0];

            _maNhap = maNhap;
            _nhapGoc = JsonSerializer.Serialize(TaoNoiDungNhap());
        }
        finally
        {
            _dangMoNhap = false;
        }
    }
}
