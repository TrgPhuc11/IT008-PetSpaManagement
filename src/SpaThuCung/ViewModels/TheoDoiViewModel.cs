using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaThuCung.Models;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>
/// Một lựa chọn trong ComboBox lọc trạng thái; TrangThai = null nghĩa là tất cả. Loc là điều kiện lọc thêm
/// không theo một trạng thái (đang ở tiệm, chưa phân công Groomer).
/// </summary>
public sealed record LuaChonTrangThaiPhieu(string? TrangThai, string HienThi, Func<PhieuTheoDoiDto, bool>? Loc = null);

/// <summary>
/// Màn Lịch hẹn (UC11, UC14, UC15, UC16, FR09): lịch tuần như Google Calendar, tra cứu, tình trạng lồng. Bấm vào một phiếu
/// để làm mọi thao tác của vòng đời phiếu: nhận thú cưng, phân công Groomer, bắt đầu / hoàn tất chăm sóc, đổi lồng, thanh toán,
/// trả thú cưng, dời lịch, báo trễ, huỷ, xoá.
/// </summary>
public partial class TheoDoiViewModel : ObservableObject, ICoTaiDuLieu
{
    private readonly ITheoDoiService _service;
    private readonly IHopThoaiService _hopThoai;
    private readonly IAnhService _anh;
    private readonly IPhieuService _phieu;

    // Tăng mỗi lần tải hoặc tìm, để bỏ kết quả của lần cũ về muộn.
    private int _lanTaiLich;
    private int _lanTimGoiY;

    // Phiếu cần chọn sẵn sau khi tải tuần (nhảy tới phiếu gợi ý, hoặc giữ phiếu vừa dời).
    private int? _maCanChon;

    private PhieuTheoDoiDto? _phieuGoiY;

    public TheoDoiViewModel(ITheoDoiService service, IHopThoaiService hopThoai, IAnhService anh, IPhieuService phieu)
    {
        _service = service;
        _hopThoai = hopThoai;
        _anh = anh;
        _phieu = phieu;

        CacTrangThai = new List<LuaChonTrangThaiPhieu>
            {
                new(null, "Tất cả trạng thái"),
                new(null, "Đang ở tiệm", p => p.DangOTiem),
                new(null, "Chưa phân công", p => p.CoThePhanCong && p.MaGroomer is null),
            }
            .Concat(TrangThaiPhieu.TatCa.Select(t => new LuaChonTrangThaiPhieu(t, t)))
            .ToList();
        _trangThaiLoc = CacTrangThai[0];
        _ngayTrongTuan = DateTime.Today;
    }

    // Giờ mở cửa của khung lịch đang vẽ, để đổi vị trí bấm trên lịch ra giờ.
    private TimeSpan _gioMo = TimeSpan.FromHours(8);

    public IReadOnlyList<LuaChonTrangThaiPhieu> CacTrangThai { get; }

    /// <summary>Phiếu có thú cưng đang ở tiệm (mọi ngày), để đếm và nhắc thú cưng của ngày trước chưa trả.</summary>
    public ObservableCollection<PhieuTheoDoiDto> DangOTiem { get; } = new();

    [ObservableProperty]
    private string _tomTatDangOTiem = string.Empty;

    /// <summary>7 cột ngày (thứ Hai đến Chủ nhật) của tuần đang xem.</summary>
    public ObservableCollection<CotNgayLich> CotNgay { get; } = new();

    /// <summary>Nhãn giờ bên trái lịch, mỗi giờ một dòng.</summary>
    public ObservableCollection<string> NhanGio { get; } = new();

    public ObservableCollection<LongTinhTrangDto> LongDatLich { get; } = new();

    public ObservableCollection<LongTinhTrangDto> LongWalkIn { get; } = new();

    // ---------- Thông báo ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoThongBao))]
    private string _thongBao = string.Empty;

    [ObservableProperty]
    private LoaiThongBao _loaiThongBao;

    public bool CoThongBao => !string.IsNullOrEmpty(ThongBao);

    private void HienThongBao(string noiDung, LoaiThongBao loai)
    {
        LoaiThongBao = loai;
        ThongBao = noiDung;
    }

    // ---------- Tóm tắt lồng ----------

    [ObservableProperty]
    private string _tomTatLongDatLich = string.Empty;

    [ObservableProperty]
    private string _tomTatLongWalkIn = string.Empty;

    // ---------- Chọn tuần, lọc, tra cứu ----------

    /// <summary>Một ngày bất kỳ trong tuần đang xem.</summary>
    [ObservableProperty]
    private DateTime _ngayTrongTuan;

    partial void OnNgayTrongTuanChanged(DateTime value) => _ = TaiLichAsync();

    [ObservableProperty]
    private string _tieuDeTuan = string.Empty;

    /// <summary>Số giờ của khung lịch (từ giờ mở cửa đến giờ đóng cửa cộng mức lố), để vẽ chiều cao.</summary>
    [ObservableProperty]
    private int _soGio = 10;

    [ObservableProperty]
    private string _tomTatTuan = string.Empty;

    [ObservableProperty]
    private LuaChonTrangThaiPhieu _trangThaiLoc;

    partial void OnTrangThaiLocChanged(LuaChonTrangThaiPhieu value) => _ = TaiLichAsync();

    /// <summary>Từ khoá tra cứu: tên khách, SĐT hoặc tên thú cưng. Khối khớp nổi bật, khối khác mờ đi.</summary>
    [ObservableProperty]
    private string _tuKhoa = string.Empty;

    partial void OnTuKhoaChanged(string value) => CapNhatKhop();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoGoiY))]
    private string _goiY = string.Empty;

    public bool CoGoiY => !string.IsNullOrEmpty(GoiY);

    [RelayCommand]
    private void TuanTruoc() => NgayTrongTuan = NgayTrongTuan.AddDays(-7);

    [RelayCommand]
    private void TuanSau() => NgayTrongTuan = NgayTrongTuan.AddDays(7);

    [RelayCommand]
    private void TuanNay() => NgayTrongTuan = DateTime.Today;

    /// <summary>Nhảy tới tuần có phiếu khớp gần nhất và chọn phiếu đó.</summary>
    [RelayCommand]
    private void NhayDenGoiY()
    {
        var phieu = _phieuGoiY;
        if (phieu is null) return;
        _maCanChon = phieu.MaPhieu;
        TrangThaiLoc = CacTrangThai[0]; // bỏ lọc để chắc thấy phiếu
        NgayTrongTuan = phieu.NgayGioHen;
    }

    [RelayCommand]
    private void ChonKhoi(KhoiLich? khoi)
    {
        if (khoi is not null) PhieuChon = khoi.Phieu;
    }

    /// <summary>Bấm vào lồng đang dùng: nhảy tới tuần của phiếu đang giữ lồng và chọn phiếu đó.</summary>
    [RelayCommand]
    private async Task ChonLongAsync(LongTinhTrangDto? l)
    {
        if (l?.MaPhieu is not int ma || l.NgayGioHen is not DateTime hen) return;
        _maCanChon = ma;
        TrangThaiLoc = CacTrangThai[0]; // bỏ lọc để chắc thấy phiếu
        if (QuyTacPhieu.DauTuan(hen) != QuyTacPhieu.DauTuan(NgayTrongTuan)) NgayTrongTuan = hen;
        else await TaiLichAsync();
    }

    // ---------- Phiếu đang chọn ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoPhieuChon))]
    [NotifyCanExecuteChangedFor(nameof(NhanThuCungCommand))]
    [NotifyCanExecuteChangedFor(nameof(BatDauCommand))]
    [NotifyCanExecuteChangedFor(nameof(HoanTatCommand))]
    [NotifyCanExecuteChangedFor(nameof(DoiLongCommand))]
    [NotifyCanExecuteChangedFor(nameof(PhanCongGroomerCommand))]
    [NotifyCanExecuteChangedFor(nameof(DoiLichCommand))]
    [NotifyCanExecuteChangedFor(nameof(BaoTreCommand))]
    [NotifyCanExecuteChangedFor(nameof(XoaPhieuCommand))]
    [NotifyCanExecuteChangedFor(nameof(HuyPhieuCommand))]
    [NotifyCanExecuteChangedFor(nameof(SuaPhieuCommand))]
    [NotifyCanExecuteChangedFor(nameof(ThanhToanCommand))]
    [NotifyCanExecuteChangedFor(nameof(TraThuCungCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoAnhCommand))]
    [NotifyPropertyChangedFor(nameof(GhiChuThaoTac))]
    private PhieuTheoDoiDto? _phieuChon;

    partial void OnPhieuChonChanged(PhieuTheoDoiDto? value)
    {
        foreach (var cot in CotNgay)
            foreach (var k in cot.Khoi)
                k.DangChon = value is not null && k.Phieu.MaPhieu == value.MaPhieu;
    }

    public bool CoPhieuChon => PhieuChon is not null;

    /// <summary>Lời nhắc dưới các nút của bảng chi tiết, nói rõ vì sao nút nào đó khoá.</summary>
    public string GhiChuThaoTac => PhieuChon switch
    {
        null => string.Empty,
        { TrangThai: TrangThaiPhieu.DaDatLich } p when p.NgayGioHen.Date == DateTime.Today =>
            "Khách đến thì bấm Nhận thú cưng, giờ bắt đầu tính từ lúc nhận." + (p.DaBaoTre ? " Phiếu đã báo trễ 1 lần." : ""),
        { TrangThai: TrangThaiPhieu.DaDatLich } p =>
            "Chỉ nhận thú cưng đúng ngày hẹn." + (p.DaBaoTre ? " Phiếu đã báo trễ 1 lần." : ""),
        { TrangThai: TrangThaiPhieu.DaNhanThuCung, DuAnhNhan: false } p =>
            $"Cần ít nhất {p.SoAnhToiThieu} ảnh lúc nhận mới bắt đầu chăm sóc được. Thanh toán được trước hoặc sau khi chăm sóc.",
        { TrangThai: TrangThaiPhieu.DaNhanThuCung } => "Groomer rảnh thì bấm Bắt đầu chăm sóc. Thanh toán được trước hoặc sau khi chăm sóc.",
        { TrangThai: TrangThaiPhieu.DangThucHien } p =>
            $"Groomer báo xong thì bấm Hoàn tất chăm sóc, chụp ít nhất {p.SoAnhToiThieu} ảnh sau chăm sóc để hoàn tất.",
        { ChoKhachDon: true, DaThanhToan: false } => "Khách thanh toán xong mới trả thú cưng được.",
        { ChoKhachDon: true } => "Khách đến đón thì bấm Trả thú cưng, lồng sẽ trống lại.",
        { TrangThai: TrangThaiPhieu.HoanTat } p => $"Đã trả thú cưng lúc {p.GioTraHienThi}.",
        _ => "Phiếu này đã đóng, không còn thao tác.",
    };

    // ---------- Tải dữ liệu ----------

    public async Task TaiDuLieuAsync()
    {
        await TaiDangOTiemAsync();
        await TaiNhapAsync();
        await TaiLichAsync();
    }

    [RelayCommand]
    private async Task TaiLaiAsync()
    {
        PhieuChon = null;
        await TaiDuLieuAsync();
    }

    private async Task TaiDangOTiemAsync()
    {
        var kq = await _service.LayDangOTiemAsync();
        if (!kq.ThanhCong)
        {
            HienThongBao(kq.ThongBao, LoaiThongBao.Loi);
            return;
        }

        DangOTiem.Clear();
        foreach (var p in kq.DuLieu!) DangOTiem.Add(p);
        var truocHomNay = DangOTiem.Count(p => p.NgayGioHen.Date < DateTime.Today);
        TomTatDangOTiem = DangOTiem.Count == 0
            ? "Không có thú cưng nào đang ở tiệm."
            : $"{DangOTiem.Count} thú cưng đang ở tiệm"
              + (truocHomNay > 0 ? $", {truocHomNay} từ ngày trước chưa trả (bấm lồng để xem)." : ".");

        var long_ = await _service.LayTinhTrangLongAsync();
        if (!long_.ThanhCong)
        {
            HienThongBao(long_.ThongBao, LoaiThongBao.Loi);
            return;
        }

        LongDatLich.Clear();
        LongWalkIn.Clear();
        foreach (var l in long_.DuLieu!)
            (l.LoaiLong == LoaiLong.DatLich ? LongDatLich : LongWalkIn).Add(l);
        TomTatLongDatLich = $"Lồng Đặt lịch: {LongDatLich.Count(x => x.Trong)}/{LongDatLich.Count} trống";
        TomTatLongWalkIn = $"Lồng Walk-in: {LongWalkIn.Count(x => x.Trong)}/{LongWalkIn.Count} trống";
    }

    private async Task TaiLichAsync()
    {
        var lan = ++_lanTaiLich;
        var kq = await _service.LayLichTuanAsync(NgayTrongTuan, TrangThaiLoc.TrangThai);
        if (lan != _lanTaiLich) return;

        if (!kq.ThanhCong)
        {
            HienThongBao(kq.ThongBao, LoaiThongBao.Loi);
            return;
        }

        var tuan = kq.DuLieu!;
        if (TrangThaiLoc.Loc is { } loc) tuan = tuan with { Phieu = tuan.Phieu.Where(loc).ToList() };
        DungLich(tuan);
    }

    /// <summary>Dựng 7 cột ngày và các khối phiếu: vị trí theo giờ hẹn, phiếu trùng giờ xếp cạnh nhau (mỗi phiếu một làn).</summary>
    private void DungLich(LichTuanDto tuan)
    {
        _gioMo = tuan.GioMo;
        var soGio = Math.Max(1, (int)Math.Ceiling((tuan.GioDong - tuan.GioMo).TotalHours));
        SoGio = soGio;
        NhanGio.Clear();
        for (var i = 0; i < soGio; i++) NhanGio.Add(QuyTacPhieu.Gio(tuan.GioMo + TimeSpan.FromHours(i)));

        CotNgay.Clear();
        var bayGio = DateTime.Now;
        for (var d = 0; d < 7; d++)
        {
            var ngay = tuan.ThuHai.AddDays(d);
            var phutBayGio = ngay.Date == bayGio.Date ? (bayGio.TimeOfDay - tuan.GioMo).TotalMinutes : -1;
            if (phutBayGio < 0 || phutBayGio > soGio * 60) phutBayGio = -1;

            var cot = new CotNgayLich(ngay, phutBayGio);
            var khoi = tuan.Phieu.Where(p => p.NgayGioHen.Date == ngay.Date)
                .Select(p => new KhoiLich(p,
                    Math.Max(0, (int)(p.NgayGioHen.TimeOfDay - tuan.GioMo).TotalMinutes),
                    Math.Max(30, p.TongThoiGian)))
                .OrderBy(k => k.TopPhut).ThenBy(k => k.DoDaiPhut)
                .ToList();
            XepLan(khoi);
            foreach (var k in khoi) cot.Khoi.Add(k);
            CotNgay.Add(cot);
        }

        var a = tuan.ThuHai;
        var b = tuan.ThuHai.AddDays(6);
        TieuDeTuan = $"{a:d/M} – {b:d/M/yyyy}";

        if (_maCanChon is int ma)
        {
            _maCanChon = null;
            PhieuChon = tuan.Phieu.FirstOrDefault(p => p.MaPhieu == ma);
        }
        else if (PhieuChon is not null)
        {
            // Giữ phiếu đang chọn nếu vẫn còn trong tuần (đối tượng mới sau khi tải lại).
            PhieuChon = tuan.Phieu.FirstOrDefault(p => p.MaPhieu == PhieuChon.MaPhieu);
        }
        OnPhieuChonChanged(PhieuChon);
        CapNhatKhop();
    }

    /// <summary>
    /// Xếp làn cho các khối cùng ngày (đã sắp theo giờ): các khối nối tiếp nhau thành một cụm, trong cụm mỗi khối vào làn
    /// đầu tiên còn trống, số làn của cụm là chiều rộng chia đều.
    /// </summary>
    private static void XepLan(List<KhoiLich> khoi)
    {
        var cum = new List<KhoiLich>();
        var lan = new List<int>(); // phút kết thúc của khối cuối mỗi làn
        var cumHetLuc = -1;

        void ChotCum()
        {
            foreach (var k in cum) k.SoLan = lan.Count;
            cum.Clear();
            lan.Clear();
        }

        foreach (var k in khoi)
        {
            if (cum.Count > 0 && k.TopPhut >= cumHetLuc) ChotCum();

            var i = lan.FindIndex(hetLuc => hetLuc <= k.TopPhut);
            if (i < 0)
            {
                i = lan.Count;
                lan.Add(0);
            }
            lan[i] = k.TopPhut + k.DoDaiPhut;
            k.Lan = i;
            cumHetLuc = cum.Count == 0 ? lan[i] : Math.Max(cumHetLuc, lan[i]);
            cum.Add(k);
        }
        ChotCum();
    }

    /// <summary>Đánh dấu khối khớp từ khoá tra cứu; không có khối nào khớp thì tìm phiếu khớp ở tuần khác để gợi ý.</summary>
    private void CapNhatKhop()
    {
        var tuKhoa = TimKiemChu.BoDau(TuKhoa.Trim());
        var tong = 0;
        var khop = 0;
        foreach (var k in CotNgay.SelectMany(c => c.Khoi))
        {
            tong++;
            var ok = TimKiemChu.Khop(tuKhoa, k.Phieu.TenThuCung, k.Phieu.TenKhach, k.Phieu.Sdt);
            k.Khop = ok;
            k.NoiBat = tuKhoa.Length > 0 && ok;
            if (ok) khop++;
        }

        TomTatTuan = tuKhoa.Length == 0 ? $"{tong} phiếu trong tuần" : $"{khop} phiếu khớp trong tuần";

        var lan = ++_lanTimGoiY;
        GoiY = string.Empty;
        _phieuGoiY = null;
        if (tuKhoa.Length > 0 && khop == 0) _ = TimGoiYAsync(lan);
    }

    private async Task TimGoiYAsync(int lan)
    {
        await Task.Delay(300); // chờ người dùng gõ xong
        if (lan != _lanTimGoiY) return;

        var kq = await _service.TimPhieuGanNhatAsync(TuKhoa, QuyTacPhieu.DauTuan(NgayTrongTuan));
        if (lan != _lanTimGoiY || !kq.ThanhCong) return;

        _phieuGoiY = kq.DuLieu;
        GoiY = kq.DuLieu is null
            ? "Không có phiếu nào khớp từ khoá."
            : $"Không có phiếu khớp trong tuần này. Gần nhất: {kq.DuLieu.TenThuCung} ({kq.DuLieu.TenKhach}), "
              + $"{kq.DuLieu.NgayGioHen:dd/MM/yyyy} lúc {QuyTacPhieu.Gio(kq.DuLieu.NgayGioHen)}.";
        OnPropertyChanged(nameof(CoNutNhay));
    }

    /// <summary>Có phiếu gợi ý để nhảy tới.</summary>
    public bool CoNutNhay => _phieuGoiY is not null;

    // ---------- Thao tác trên phiếu ----------

    private bool CoTheNhan() => PhieuChon?.CoTheNhan == true;

    private bool CoTheBatDau() => PhieuChon?.CoTheBatDau == true;

    private bool CoTheHoanTat() => PhieuChon?.CoTheHoanTat == true;

    private bool CoTheDoiLong() => PhieuChon?.CoTheDoiLong == true;

    private bool CoThePhanCong() => PhieuChon?.CoThePhanCong == true;

    /// <summary>Phân công Groomer cho phiếu lập lúc chưa phân công, hoặc đổi Groomer (UC13).</summary>
    [RelayCommand(CanExecute = nameof(CoThePhanCong))]
    private async Task PhanCongGroomerAsync()
    {
        var phieu = PhieuChon;
        if (phieu is null) return;

        var ca = await _service.LayGroomerDePhanCongAsync(phieu.MaPhieu);
        if (!ca.ThanhCong)
        {
            HienThongBao(ca.ThongBao, LoaiThongBao.Loi);
            return;
        }

        var vm = new PhanCongGroomerViewModel(_service, phieu, ca.DuLieu!);
        if (_hopThoai.MoHopThoai(vm) == true)
        {
            HienThongBao(vm.KetQuaThongBao, vm.KetQuaThongBao.Contains("Lưu ý:") ? LoaiThongBao.CanhBao : LoaiThongBao.ThanhCong);
            await TaiDuLieuAsync();
        }
    }

    [RelayCommand(CanExecute = nameof(CoTheNhan))]
    private async Task NhanThuCungAsync()
    {
        var phieu = PhieuChon;
        if (phieu is null) return;

        var tt = await _service.LayThongTinNhanAsync(phieu.MaPhieu);
        if (!tt.ThanhCong)
        {
            HienThongBao(tt.ThongBao, LoaiThongBao.Loi);
            return;
        }

        var vm = new NhanThuCungViewModel(_service, tt.DuLieu!);
        if (_hopThoai.MoHopThoai(vm) == true)
        {
            HienThongBao(vm.KetQuaThongBao, vm.CoCanhBaoSauNhan ? LoaiThongBao.CanhBao : LoaiThongBao.ThanhCong);
            _maCanChon = phieu.MaPhieu;
            await TaiDuLieuAsync();

            // Nhận xong thì chụp ảnh lúc nhận luôn (BR18: đủ ảnh mới bắt đầu chăm sóc được).
            await MoHopThoaiAnhAsync(phieu.MaPhieu, CheDoAnh.Xem);
        }
    }

    /// <summary>Bắt đầu chăm sóc; chưa đủ ảnh lúc nhận thì mở hộp thoại ảnh để chụp thêm rồi bắt đầu từ đó (BR18).</summary>
    [RelayCommand(CanExecute = nameof(CoTheBatDau))]
    private async Task BatDauAsync()
    {
        var phieu = PhieuChon;
        if (phieu is null) return;
        if (!phieu.DuAnhNhan)
        {
            await MoHopThoaiAnhAsync(phieu.MaPhieu, CheDoAnh.BatDau);
            return;
        }
        await ChayAsync(_service.BatDauChamSocAsync(phieu.MaPhieu));
    }

    /// <summary>Hoàn tất chăm sóc: mở hộp thoại để chụp ảnh sau chăm sóc (đủ số tối thiểu) rồi hoàn tất (BR18).</summary>
    [RelayCommand(CanExecute = nameof(CoTheHoanTat))]
    private Task HoanTatAsync() => PhieuChon is { } p ? MoHopThoaiAnhAsync(p.MaPhieu, CheDoAnh.HoanTat) : Task.CompletedTask;

    // ---------- Ảnh thú cưng ----------

    private bool CoTheXemAnh() => PhieuChon?.CoAnh == true;

    [RelayCommand(CanExecute = nameof(CoTheXemAnh))]
    private Task MoAnhAsync() => PhieuChon is { } p ? MoHopThoaiAnhAsync(p.MaPhieu, CheDoAnh.Xem) : Task.CompletedTask;

    /// <summary>Mở hộp thoại ảnh của phiếu; làm xong bước chính hoặc có thay đổi ảnh thì tải lại lịch và giữ phiếu đang chọn.</summary>
    private async Task MoHopThoaiAnhAsync(int maPhieu, CheDoAnh cheDo)
    {
        var vm = new AnhPhieuViewModel(_anh, _service, _hopThoai, maPhieu, cheDo);
        var loi = await vm.TaiAsync();
        if (loi is not null)
        {
            HienThongBao(loi, LoaiThongBao.Loi);
            return;
        }

        var ok = _hopThoai.MoHopThoai(vm) == true;
        if (ok && !string.IsNullOrEmpty(vm.KetQuaThongBao)) HienThongBao(vm.KetQuaThongBao, LoaiThongBao.ThanhCong);
        if (ok || vm.DaThayDoi)
        {
            _maCanChon = maPhieu;
            await TaiDuLieuAsync();
        }
    }

    [RelayCommand(CanExecute = nameof(CoTheDoiLong))]
    private async Task DoiLongAsync()
    {
        var phieu = PhieuChon;
        if (phieu is null) return;

        var ds = await _service.LayLongDeDoiAsync(phieu.MaPhieu);
        if (!ds.ThanhCong)
        {
            HienThongBao(ds.ThongBao, LoaiThongBao.Loi);
            return;
        }
        if (ds.DuLieu!.Count == 0)
        {
            HienThongBao("Hiện không còn lồng trống nào để đổi.", LoaiThongBao.CanhBao);
            return;
        }

        var vm = new DoiLongViewModel(_service, phieu, ds.DuLieu);
        if (_hopThoai.MoHopThoai(vm) == true)
        {
            HienThongBao(vm.KetQuaThongBao, LoaiThongBao.ThanhCong);
            await TaiDuLieuAsync();
        }
    }

    private bool CoTheDoiLich() => PhieuChon?.CoTheDoiLich == true;

    private bool CoTheBaoTre() => PhieuChon?.CoTheBaoTre == true;

    [RelayCommand(CanExecute = nameof(CoTheDoiLich))]
    private Task DoiLichAsync() => MoDoiGioAsync(CheDoGioHen.DoiLich);

    [RelayCommand(CanExecute = nameof(CoTheBaoTre))]
    private Task BaoTreAsync() => MoDoiGioAsync(CheDoGioHen.BaoTre);

    private async Task MoDoiGioAsync(CheDoGioHen cheDo)
    {
        var phieu = PhieuChon;
        if (phieu is null) return;

        var tt = await _service.LayThongTinDoiGioAsync(phieu.MaPhieu);
        if (!tt.ThanhCong)
        {
            HienThongBao(tt.ThongBao, LoaiThongBao.Loi);
            return;
        }

        var vm = new DoiGioHenViewModel(_service, tt.DuLieu!, cheDo);
        if (_hopThoai.MoHopThoai(vm) != true) return;

        var canhBao = vm.KetQuaThongBao.Contains("Lưu ý:") || vm.KetQuaThongBao.Contains("chuyển về Chưa phân công");
        HienThongBao(vm.KetQuaThongBao, canhBao ? LoaiThongBao.CanhBao : LoaiThongBao.ThanhCong);

        // Nhảy tới tuần có phiếu vừa đổi giờ và chọn lại phiếu đó.
        _maCanChon = phieu.MaPhieu;
        var moi = vm.GioHenMoiSauKhiLuu ?? phieu.NgayGioHen;
        if (QuyTacPhieu.DauTuan(moi) != QuyTacPhieu.DauTuan(NgayTrongTuan)) NgayTrongTuan = moi;
        else await TaiLichAsync();
    }

    // ---------- Lập phiếu (cửa sổ phụ) ----------

    /// <summary>Mở cửa sổ Lập phiếu bên cạnh lịch; lập xong thì lịch tự tải lại và chọn phiếu mới.</summary>
    [RelayCommand]
    private void MoLapPhieu() => _hopThoai.MoCuaSoLapPhieu(null, KhiDaLapPhieu, KhiDongLapPhieu);

    /// <summary>
    /// Bấm đúp vào chỗ trống của một cột ngày: mở cửa sổ Lập phiếu chọn sẵn ngày đó và mốc giờ tại chỗ bấm
    /// (phút tính từ giờ mở cửa, làm tròn xuống mốc 15 phút).
    /// </summary>
    public void LapPhieuTaiO(DateTime ngay, double phutTuGioMo)
    {
        var phut = Math.Max(0, (int)phutTuGioMo / QuyTacPhieu.BuocGioHen * QuyTacPhieu.BuocGioHen);
        _hopThoai.MoCuaSoLapPhieu(ngay.Date + _gioMo + TimeSpan.FromMinutes(phut), KhiDaLapPhieu, KhiDongLapPhieu);
    }

    private async void KhiDaLapPhieu(KetQuaLapPhieu kq)
    {
        HienThongBao($"Đã lập phiếu {QuyTacPhieu.MaHienThi(kq.MaPhieu)} lúc {QuyTacPhieu.NgayGio(kq.NgayGioHen)}.", LoaiThongBao.ThanhCong);
        _maCanChon = kq.MaPhieu;
        await TaiDangOTiemAsync();
        await TaiNhapAsync();
        TrangThaiLoc = CacTrangThai[0];
        if (QuyTacPhieu.DauTuan(kq.NgayGioHen) != QuyTacPhieu.DauTuan(NgayTrongTuan)) NgayTrongTuan = kq.NgayGioHen;
        else await TaiLichAsync();
    }

    private async void KhiDongLapPhieu() => await TaiNhapAsync();

    // ---------- Phiếu nháp ----------

    /// <summary>Phiếu nhập dở đã lưu tạm, chưa nằm trên lịch.</summary>
    public ObservableCollection<PhieuNhapDto> CacNhap { get; } = new();

    private async Task TaiNhapAsync()
    {
        var kq = await _phieu.LayDanhSachNhapAsync();
        if (!kq.ThanhCong)
        {
            HienThongBao(kq.ThongBao, LoaiThongBao.Loi);
            return;
        }
        CacNhap.Clear();
        foreach (var n in kq.DuLieu!) CacNhap.Add(n);
    }

    [RelayCommand]
    private void MoNhap(PhieuNhapDto nhap) => _hopThoai.MoCuaSoLapPhieu(null, KhiDaLapPhieu, KhiDongLapPhieu, nhap.MaNhap);

    [RelayCommand]
    private async Task XoaNhapAsync(PhieuNhapDto nhap)
    {
        if (!_hopThoai.XacNhan($"Xoá phiếu nháp \"{nhap.MoTa}\"? Không khôi phục được.", "Xoá phiếu nháp")) return;
        var kq = await _phieu.XoaNhapAsync(nhap.MaNhap);
        HienThongBao(kq.ThongBao, kq.ThanhCong ? LoaiThongBao.ThanhCong : LoaiThongBao.Loi);
        await TaiNhapAsync();
    }

    /// <summary>Hệ thống vừa tự chuyển Không đến một số phiếu: báo và tải lại lịch.</summary>
    public async Task SauKhiKhongDenAsync(string cacPhieu)
    {
        HienThongBao($"Quá giờ hẹn, đã chuyển sang Không đến: {cacPhieu}.", LoaiThongBao.CanhBao);
        await TaiDuLieuAsync();
    }

    // ---------- Sửa phiếu ----------

    private bool CoTheSua() => PhieuChon?.CoTheSua == true;

    /// <summary>Đổi dịch vụ, cân nặng (UC11). Giờ hẹn và Groomer đổi bằng Dời lịch, Phân công Groomer.</summary>
    [RelayCommand(CanExecute = nameof(CoTheSua))]
    private async Task SuaPhieuAsync()
    {
        var phieu = PhieuChon;
        if (phieu is null) return;

        var tt = await _service.LayThongTinSuaAsync(phieu.MaPhieu, null);
        if (!tt.ThanhCong)
        {
            HienThongBao(tt.ThongBao, LoaiThongBao.Loi);
            return;
        }

        var vm = new SuaPhieuViewModel(_service, phieu, tt.DuLieu!);
        if (_hopThoai.MoHopThoai(vm) != true) return;
        HienThongBao(vm.KetQuaThongBao, vm.KetQuaThongBao.Contains("Lưu ý:") ? LoaiThongBao.CanhBao : LoaiThongBao.ThanhCong);
        await TaiDuLieuAsync();
    }

    // ---------- Huỷ phiếu ----------

    private bool CoTheHuy() => PhieuChon?.CoTheHuy == true;

    /// <summary>Huỷ phiếu (khách không dời, đổi ý trước khi đến): hỏi lý do, giữ phiếu ở trạng thái Đã huỷ.</summary>
    [RelayCommand(CanExecute = nameof(CoTheHuy))]
    private async Task HuyPhieuAsync()
    {
        var phieu = PhieuChon;
        if (phieu is null) return;

        var vm = new HuyPhieuViewModel(_service, phieu);
        if (_hopThoai.MoHopThoai(vm) != true) return;

        HienThongBao(vm.KetQuaThongBao, LoaiThongBao.ThanhCong);
        _maCanChon = phieu.MaPhieu;
        await TaiDuLieuAsync();
    }

    // ---------- Xoá phiếu ----------

    private bool CoTheXoa() => PhieuChon?.CoTheXoa == true;

    /// <summary>
    /// Xoá hẳn phiếu nhập nhầm: chỉ phiếu Đã đặt lịch, chưa thanh toán và chưa tới giờ hẹn (BR20). Hỏi xác nhận trước vì không hoàn tác được.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CoTheXoa))]
    private async Task XoaPhieuAsync()
    {
        var phieu = PhieuChon;
        if (phieu is null) return;
        if (!_hopThoai.XacNhan(
                $"Xoá hẳn phiếu {phieu.MaHienThi} của {phieu.TenThuCung} ({phieu.TenKhach}), hẹn {phieu.GioHenHienThi}?"
                + Environment.NewLine + "Phiếu, dịch vụ và nhật ký của phiếu sẽ bị xoá, không khôi phục được.",
                "Xoá phiếu"))
            return;

        var kq = await _service.XoaPhieuAsync(phieu.MaPhieu);
        HienThongBao(kq.ThongBao, kq.ThanhCong ? LoaiThongBao.ThanhCong : LoaiThongBao.Loi);
        if (kq.ThanhCong) await TaiLaiAsync();
    }

    // ---------- Thanh toán, trả thú cưng ----------

    private bool CoTheThanhToan() => PhieuChon?.CoTheThanhToan == true;

    private bool CoTheTra() => PhieuChon?.CoTheTra == true;

    /// <summary>Thanh toán (UC16): xem lại dịch vụ, tổng tiền, chọn phương thức.</summary>
    [RelayCommand(CanExecute = nameof(CoTheThanhToan))]
    private async Task ThanhToanAsync()
    {
        var phieu = PhieuChon;
        if (phieu is null) return;

        var dong = await _service.LayDichVuCuaPhieuAsync(phieu.MaPhieu);
        if (!dong.ThanhCong)
        {
            HienThongBao(dong.ThongBao, LoaiThongBao.Loi);
            return;
        }

        var vm = new ThanhToanViewModel(_service, phieu, dong.DuLieu!);
        if (_hopThoai.MoHopThoai(vm) != true) return;
        HienThongBao(vm.KetQuaThongBao, LoaiThongBao.ThanhCong);
        await TaiDuLieuAsync();
    }

    /// <summary>
    /// Trả thú cưng cho khách (BR17): Hoàn tất và đã thanh toán. Hiện ảnh lúc nhận và sau chăm sóc cạnh nhau cho khách xem
    /// (UC14, UC21), bấm Trả thú cưng thì ghi giờ trả, lồng trống lại.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CoTheTra))]
    private Task TraThuCungAsync() => PhieuChon is { } p ? MoHopThoaiAnhAsync(p.MaPhieu, CheDoAnh.TraThuCung) : Task.CompletedTask;

    private async Task ChayAsync(Task<KetQua> viec)
    {
        var kq = await viec;
        HienThongBao(kq.ThongBao, kq.ThanhCong ? LoaiThongBao.ThanhCong : LoaiThongBao.Loi);
        if (kq.ThanhCong) await TaiDuLieuAsync();
    }
}
