using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaThuCung.Models;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>Hộp thoại ảnh mở để làm gì: chỉ xem/thêm ảnh, hoặc thêm ảnh rồi làm luôn bước tiếp theo của phiếu.</summary>
public enum CheDoAnh
{
    /// <summary>Xem và thêm/xoá ảnh (loại nào còn sửa được).</summary>
    Xem,

    /// <summary>Đủ ảnh lúc nhận rồi bấm Bắt đầu chăm sóc.</summary>
    BatDau,

    /// <summary>Chụp ảnh sau chăm sóc rồi bấm Hoàn tất chăm sóc.</summary>
    HoanTat,

    /// <summary>Cho khách xem ảnh lúc nhận và sau chăm sóc cạnh nhau rồi Trả thú cưng.</summary>
    TraThuCung,
}

/// <summary>
/// Hộp thoại Ảnh thú cưng của một phiếu (UC21, FR15, BR18): hai cột Lúc nhận / Sau chăm sóc, thêm ảnh bằng chọn tệp hoặc dán
/// (Ctrl+V), xoá ảnh chụp lỗi, đặt làm ảnh đại diện, bấm ảnh để xem cỡ lớn. Theo chế độ có thêm nút làm bước tiếp theo.
/// </summary>
public partial class AnhPhieuViewModel : HopThoaiViewModel
{
    private readonly IAnhService _anh;
    private readonly ITheoDoiService _theoDoi;
    private readonly IHopThoaiService _hopThoai;
    private readonly int _maPhieu;

    public AnhPhieuViewModel(IAnhService anh, ITheoDoiService theoDoi, IHopThoaiService hopThoai, int maPhieu, CheDoAnh cheDo)
    {
        _anh = anh;
        _theoDoi = theoDoi;
        _hopThoai = hopThoai;
        _maPhieu = maPhieu;
        CheDo = cheDo;
    }

    public CheDoAnh CheDo { get; }

    public ObservableCollection<AnhDto> LucNhan { get; } = new();

    public ObservableCollection<AnhDto> SauChamSoc { get; } = new();

    [ObservableProperty]
    private string _tieuDe = "Ảnh thú cưng";

    [ObservableProperty]
    private string _moTa = string.Empty;

    [ObservableProperty]
    private string? _anhDaiDien;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoThemLucNhan))]
    private bool _suaDuocLucNhan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoThemSauChamSoc))]
    private bool _suaDuocSauChamSoc;

    [ObservableProperty]
    private string _tomTatLucNhan = string.Empty;

    [ObservableProperty]
    private string _tomTatSauChamSoc = string.Empty;

    private int _toiThieu;
    private int _toiDa;

    /// <summary>Còn thêm được ảnh lúc nhận (sửa được và chưa đủ số tối đa).</summary>
    public bool CoThemLucNhan => SuaDuocLucNhan && LucNhan.Count < _toiDa;

    public bool CoThemSauChamSoc => SuaDuocSauChamSoc && SauChamSoc.Count < _toiDa;

    /// <summary>Có thay đổi ảnh trong lần mở này (màn lịch cần tải lại).</summary>
    public bool DaThayDoi { get; private set; }

    public string KetQuaThongBao { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoThongBao))]
    private string _thongBao = string.Empty;

    [ObservableProperty]
    private bool _thongBaoLaLoi;

    public bool CoThongBao => !string.IsNullOrEmpty(ThongBao);

    private void Bao(string noiDung, bool loi)
    {
        ThongBaoLaLoi = loi;
        ThongBao = noiDung;
    }

    [ObservableProperty]
    private bool _dangXuLy;

    // ---------- Nút chính theo chế độ ----------

    public bool CoNutChinh => CheDo != CheDoAnh.Xem;

    public string ChuNutChinh => CheDo switch
    {
        CheDoAnh.BatDau => "Bắt đầu chăm sóc",
        CheDoAnh.HoanTat => "Hoàn tất chăm sóc",
        CheDoAnh.TraThuCung => "Trả thú cưng",
        _ => string.Empty,
    };

    public string ChuNutDong => CheDo == CheDoAnh.Xem ? "Đóng" : "Để sau";

    /// <summary>Lời nhắc dưới nút chính: thiếu bao nhiêu ảnh.</summary>
    [ObservableProperty]
    private string _ghiChuNutChinh = string.Empty;

    private bool CoTheLamNutChinh() => !DangXuLy && CheDo switch
    {
        CheDoAnh.BatDau => LucNhan.Count >= _toiThieu,
        CheDoAnh.HoanTat => SauChamSoc.Count >= _toiThieu,
        CheDoAnh.TraThuCung => true,
        _ => false,
    };

    [RelayCommand(CanExecute = nameof(CoTheLamNutChinh))]
    private async Task LamNutChinhAsync()
    {
        DangXuLy = true;
        try
        {
            var kq = CheDo switch
            {
                CheDoAnh.BatDau => await _theoDoi.BatDauChamSocAsync(_maPhieu),
                CheDoAnh.HoanTat => await _theoDoi.HoanTatChamSocAsync(_maPhieu),
                CheDoAnh.TraThuCung => await _theoDoi.TraThuCungAsync(_maPhieu),
                _ => KetQua.Loi("Không có thao tác."),
            };
            if (!kq.ThanhCong)
            {
                Bao(kq.ThongBao, true);
                return;
            }

            KetQuaThongBao = kq.ThongBao;
            Dong(true);
        }
        finally
        {
            DangXuLy = false;
        }
    }

    partial void OnDangXuLyChanged(bool value) => LamNutChinhCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private void DongHopThoai() => Dong(DaThayDoi);

    // ---------- Tải ----------

    /// <summary>Tải ảnh của phiếu; trả thông báo lỗi nếu không tải được (để màn gọi không mở hộp thoại).</summary>
    public async Task<string?> TaiAsync()
    {
        var kq = await _anh.LayAnhPhieuAsync(_maPhieu);
        if (!kq.ThanhCong) return kq.ThongBao;

        var d = kq.DuLieu!;
        _toiThieu = d.ToiThieu;
        _toiDa = d.ToiDa;
        var p = d.Phieu;
        TieuDe = CheDo switch
        {
            CheDoAnh.BatDau => $"Ảnh lúc nhận: {p.TenThuCung}",
            CheDoAnh.HoanTat => $"Ảnh sau chăm sóc: {p.TenThuCung}",
            CheDoAnh.TraThuCung => $"Trả thú cưng: {p.TenThuCung}",
            _ => $"Ảnh thú cưng: {p.TenThuCung}",
        };
        MoTa = CheDo switch
        {
            CheDoAnh.TraThuCung => $"{p.MaHienThi} · {p.KhachHienThi}. Cho khách xem ảnh lúc nhận và sau chăm sóc rồi bấm Trả thú cưng.",
            CheDoAnh.HoanTat => $"{p.MaHienThi} · Groomer {p.GroomerHienThi}. Chụp ảnh thú cưng sau khi chăm sóc xong "
                                + $"(ít nhất {_toiThieu}, tối đa {_toiDa}) rồi bấm Hoàn tất chăm sóc.",
            CheDoAnh.BatDau => $"{p.MaHienThi} · Groomer {p.GroomerHienThi}. Cần ít nhất {_toiThieu} ảnh lúc nhận "
                               + "(tình trạng da, lông, vết thương...) trước khi bắt đầu chăm sóc.",
            _ => $"{p.MaHienThi} · {p.TrangThaiHienThi} · {p.KhachHienThi}",
        };
        AnhDaiDien = p.AnhDaiDien;
        SuaDuocLucNhan = d.SuaDuocLucNhan;
        SuaDuocSauChamSoc = d.SuaDuocSauChamSoc;

        LucNhan.Clear();
        foreach (var a in d.LucNhan) LucNhan.Add(a);
        SauChamSoc.Clear();
        foreach (var a in d.SauChamSoc) SauChamSoc.Add(a);
        CapNhatTomTat();
        return null;
    }

    private void CapNhatTomTat()
    {
        string TomTat(int co, bool sua) =>
            $"{co}/{_toiDa} ảnh" + (_toiThieu > 0 && sua && co < _toiThieu ? $" · cần thêm ít nhất {_toiThieu - co}" : "")
                               + (!sua ? " · chỉ xem" : "");
        TomTatLucNhan = TomTat(LucNhan.Count, SuaDuocLucNhan);
        TomTatSauChamSoc = TomTat(SauChamSoc.Count, SuaDuocSauChamSoc);

        var thieu = CheDo switch
        {
            CheDoAnh.BatDau => _toiThieu - LucNhan.Count,
            CheDoAnh.HoanTat => _toiThieu - SauChamSoc.Count,
            _ => 0,
        };
        GhiChuNutChinh = thieu > 0 ? $"Thêm ít nhất {thieu} ảnh nữa để {ChuNutChinh.ToLowerInvariant()}." : string.Empty;

        OnPropertyChanged(nameof(CoThemLucNhan));
        OnPropertyChanged(nameof(CoThemSauChamSoc));
        LamNutChinhCommand.NotifyCanExecuteChanged();
    }

    // ---------- Thêm, xoá ảnh ----------

    /// <summary>Loại ảnh Ctrl+V dán vào: theo chế độ, hoặc loại đang sửa được.</summary>
    private string LoaiDanMacDinh => CheDo switch
    {
        CheDoAnh.BatDau => LoaiAnh.LucNhan,
        CheDoAnh.HoanTat => LoaiAnh.SauChamSoc,
        _ => SuaDuocLucNhan ? LoaiAnh.LucNhan : LoaiAnh.SauChamSoc,
    };

    [RelayCommand]
    private async Task ChonTepAsync(string? loai)
    {
        if (loai is null || !SuaDuoc(loai)) return;
        var tep = _hopThoai.ChonNhieuTepAnh($"Chọn ảnh {loai.ToLowerInvariant()} (tối đa {ConThem(loai)} ảnh)");
        if (tep is null || tep.Length == 0) return;

        var noiDung = new List<byte[]>();
        foreach (var t in tep)
        {
            var loi = XuLyAnh.KiemTraTep(t);
            if (loi is not null)
            {
                Bao(loi, true);
                return;
            }
            try
            {
                noiDung.Add(await File.ReadAllBytesAsync(t));
            }
            catch (Exception)
            {
                Bao($"Không đọc được tệp \"{Path.GetFileName(t)}\".", true);
                return;
            }
        }
        await ThemAsync(loai, noiDung);
    }

    [RelayCommand]
    private async Task DanAnhAsync(string? loai)
    {
        loai ??= LoaiDanMacDinh;
        if (!SuaDuoc(loai))
        {
            Bao("Phiếu ở trạng thái này không thêm được ảnh nữa, chỉ xem.", true);
            return;
        }
        var ds = _hopThoai.LayAnhTuClipboard();
        if (ds.Count == 0)
        {
            Bao("Clipboard chưa có ảnh. Hãy copy ảnh (hoặc tệp ảnh trong File Explorer) rồi bấm Dán ảnh hoặc Ctrl+V.", true);
            return;
        }
        await ThemAsync(loai, ds);
    }

    private bool SuaDuoc(string loai) => loai == LoaiAnh.LucNhan ? SuaDuocLucNhan : SuaDuocSauChamSoc;

    private int ConThem(string loai) => Math.Max(0, _toiDa - (loai == LoaiAnh.LucNhan ? LucNhan.Count : SauChamSoc.Count));

    private async Task ThemAsync(string loai, List<byte[]> noiDung)
    {
        DangXuLy = true;
        try
        {
            var kq = await _anh.ThemAnhPhieuAsync(_maPhieu, loai, noiDung);
            if (!kq.ThanhCong)
            {
                Bao(kq.ThongBao, true);
                return;
            }
            DaThayDoi = true;
            await TaiAsync();
            Bao(kq.ThongBao, false);
        }
        finally
        {
            DangXuLy = false;
        }
    }

    [RelayCommand]
    private async Task XoaAsync(AnhDto? anh)
    {
        if (anh is null) return;
        if (!_hopThoai.XacNhan("Xoá ảnh này? Tệp ảnh cũng bị xoá khỏi máy.", "Xoá ảnh")) return;

        var kq = await _anh.XoaAnhPhieuAsync(anh.MaAnh);
        if (!kq.ThanhCong)
        {
            Bao(kq.ThongBao, true);
            return;
        }
        DaThayDoi = true;
        await TaiAsync();
        Bao(kq.ThongBao, false);
    }

    [RelayCommand]
    private async Task DatDaiDienAsync(AnhDto? anh)
    {
        if (anh is null) return;
        var kq = await _anh.DatAnhDaiDienTuAnhPhieuAsync(anh.MaAnh);
        if (!kq.ThanhCong)
        {
            Bao(kq.ThongBao, true);
            return;
        }
        DaThayDoi = true;
        await TaiAsync();
        Bao(kq.ThongBao, false);
    }

    [RelayCommand]
    private void MoAnh(AnhDto? anh)
    {
        if (anh is not null) _hopThoai.MoTep(anh.DuongDan);
    }
}
