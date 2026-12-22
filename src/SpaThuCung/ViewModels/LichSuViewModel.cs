using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaThuCung.Models;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>
/// Màn Lịch sử dịch vụ (UC17, FR11, mọi nhân viên): tìm phiếu theo khách hoặc thú cưng, lọc trạng thái và khoảng ngày hẹn;
/// chọn phiếu để xem dịch vụ, ảnh và nhật ký. Chỉ xem.
/// </summary>
public partial class LichSuViewModel : ObservableObject, ICoTaiDuLieu
{
    private readonly ITheoDoiService _service;
    private readonly IAnhService _anh;
    private readonly IHopThoaiService _hopThoai;

    private List<PhieuTheoDoiDto> _tatCa = new();
    private int _lanTai;

    public LichSuViewModel(ITheoDoiService service, IAnhService anh, IHopThoaiService hopThoai)
    {
        _service = service;
        _anh = anh;
        _hopThoai = hopThoai;
        CacTrangThai = TrangThaiPhieu.TatCa.Select(t => new LuaChonTrangThaiPhieu(t, t))
            .Prepend(new LuaChonTrangThaiPhieu(null, "Tất cả trạng thái")).ToList();
        _trangThaiLoc = CacTrangThai[0];
        _denNgay = DateTime.Today;
        _tuNgay = DateTime.Today.AddMonths(-3);
    }

    public IReadOnlyList<LuaChonTrangThaiPhieu> CacTrangThai { get; }

    public ObservableCollection<PhieuTheoDoiDto> DanhSach { get; } = new();

    [ObservableProperty]
    private DateTime? _tuNgay;

    partial void OnTuNgayChanged(DateTime? value) => _ = TaiDuLieuAsync();

    [ObservableProperty]
    private DateTime? _denNgay;

    partial void OnDenNgayChanged(DateTime? value) => _ = TaiDuLieuAsync();

    [ObservableProperty]
    private LuaChonTrangThaiPhieu _trangThaiLoc;

    partial void OnTrangThaiLocChanged(LuaChonTrangThaiPhieu value) => _ = TaiDuLieuAsync();

    [ObservableProperty]
    private string _tuKhoa = string.Empty;

    partial void OnTuKhoaChanged(string value) => Loc();

    [ObservableProperty]
    private string _tomTat = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoLoi))]
    private string _loi = string.Empty;

    public bool CoLoi => !string.IsNullOrEmpty(Loi);

    [RelayCommand]
    public async Task TaiDuLieuAsync()
    {
        var lan = ++_lanTai;
        if (TuNgay is not DateTime tu || DenNgay is not DateTime den || tu > den)
        {
            Loi = "Chọn từ ngày không sau đến ngày.";
            return;
        }

        var kq = await _service.LayLichSuAsync(tu, den, TrangThaiLoc.TrangThai);
        if (lan != _lanTai) return;
        Loi = kq.ThanhCong ? string.Empty : kq.ThongBao;
        if (!kq.ThanhCong) return;
        _tatCa = kq.DuLieu!;
        Loc();
    }

    private void Loc()
    {
        var tk = TimKiemChu.BoDau(TuKhoa.Trim());
        var ma = PhieuChon?.MaPhieu;
        DanhSach.Clear();
        foreach (var p in _tatCa.Where(p => TimKiemChu.Khop(tk, p.TenKhach, p.Sdt, p.TenThuCung, p.MaHienThi))) DanhSach.Add(p);
        TomTat = DanhSach.Count == 0 ? "Không có phiếu phù hợp" : $"{DanhSach.Count} phiếu";
        PhieuChon = DanhSach.FirstOrDefault(p => p.MaPhieu == ma);
    }

    // ---------- Chi tiết phiếu đang chọn ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoPhieuChon))]
    private PhieuTheoDoiDto? _phieuChon;

    public bool CoPhieuChon => PhieuChon is not null;

    public ObservableCollection<DongNhanDto> DichVu { get; } = new();

    public ObservableCollection<AnhDto> CacAnh { get; } = new();

    public ObservableCollection<NhatKyDto> NhatKy { get; } = new();

    partial void OnPhieuChonChanged(PhieuTheoDoiDto? value) => _ = TaiChiTietAsync(value);

    private async Task TaiChiTietAsync(PhieuTheoDoiDto? phieu)
    {
        DichVu.Clear();
        CacAnh.Clear();
        NhatKy.Clear();
        if (phieu is null) return;

        var dv = await _service.LayDichVuCuaPhieuAsync(phieu.MaPhieu);
        var anh = await _anh.LayAnhPhieuAsync(phieu.MaPhieu);
        var nk = await _service.LayNhatKyAsync(phieu.MaPhieu);
        if (!ReferenceEquals(phieu, PhieuChon)) return;

        Loi = !dv.ThanhCong ? dv.ThongBao : !anh.ThanhCong ? anh.ThongBao : nk.ThongBao;
        foreach (var d in dv.DuLieu ?? new List<DongNhanDto>()) DichVu.Add(d);
        if (anh.DuLieu is { } a)
            foreach (var x in a.LucNhan.Concat(a.SauChamSoc)) CacAnh.Add(x);
        foreach (var n in nk.DuLieu ?? new List<NhatKyDto>()) NhatKy.Add(n);
    }

    [RelayCommand]
    private void MoAnh(AnhDto anh) => _hopThoai.MoTep(anh.DuongDan);
}
