using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>
/// Hàng đợi các phiếu đang lập trong cửa sổ Lập phiếu, dạng tab: mỗi tab là một form riêng. Đang nhập dở phiếu này vẫn mở
/// thêm được phiếu khác, phiếu cũ nằm chờ và giữ nguyên nội dung. Lập xong một phiếu thì chuyển sang phiếu chờ lâu nhất.
/// </summary>
public partial class HangDoiPhieuViewModel : ObservableObject
{
    private readonly IServiceProvider _sp;
    private readonly IHopThoaiService _hopThoai;
    private int _soCuoi;

    public HangDoiPhieuViewModel(IServiceProvider sp, IHopThoaiService hopThoai)
    {
        _sp = sp;
        _hopThoai = hopThoai;
        CacPhieu.CollectionChanged += (_, _) => OnPropertyChanged(nameof(NhieuPhieu));
    }

    public ObservableCollection<LapPhieuViewModel> CacPhieu { get; } = new();

    /// <summary>Có từ hai phiếu trở lên thì từng tab mới có nút đóng.</summary>
    public bool NhieuPhieu => CacPhieu.Count > 1;

    /// <summary>Vừa lập xong một phiếu bất kỳ trong hàng đợi.</summary>
    public event Action<KetQuaLapPhieu>? DaLapPhieu;

    /// <summary>Đang hiện câu hỏi lưu tạm, không được đóng thêm lần nữa.</summary>
    public bool DangHoi { get; private set; }

    [ObservableProperty]
    private LapPhieuViewModel? _dangChon;

    partial void OnDangChonChanged(LapPhieuViewModel? oldValue, LapPhieuViewModel? newValue)
    {
        if (oldValue is not null) oldValue.DangMo = false;
        if (newValue is null) return;
        newValue.DangMo = true;
        _ = newValue.QuayLaiAsync();
    }

    /// <summary>Mở phiếu mới; phiếu đang nhập dở chuyển sang chờ. Đã có sẵn phiếu trống thì dùng phiếu đó.</summary>
    [RelayCommand]
    private void ThemPhieu() => MoPhieuTrong();

    private LapPhieuViewModel MoPhieuTrong()
    {
        var phieu = CacPhieu.FirstOrDefault(x => !x.CoNhapDo && x.MaNhap is null && !x.DangLuu && !_nhapDangMo.ContainsKey(x));
        if (phieu is null)
        {
            phieu = TaoPhieu();
            _ = phieu.TaiDuLieuAsync();
        }
        DangChon = phieu;
        return phieu;
    }

    private LapPhieuViewModel TaoPhieu()
    {
        var phieu = _sp.GetRequiredService<LapPhieuViewModel>();
        phieu.SoThuTu = ++_soCuoi;
        phieu.DaLapPhieu += kq => DaLapPhieu?.Invoke(kq);
        phieu.DaXong += KhiXong;
        CacPhieu.Add(phieu);
        return phieu;
    }

    /// <summary>Bấm đúp ô trống trên lịch: đặt giờ cho phiếu đang nhập, chưa có phiếu nào thì mở phiếu mới.</summary>
    public void DatGioHen(DateTime gio) => (DangChon ?? MoPhieuTrong()).DatGioHen(gio);

    /// <summary>Mở tiếp phiếu nháp trong tab riêng; phiếu nháp đang mở sẵn thì chuyển tới tab đó.</summary>
    public async Task MoNhapAsync(int maNhap)
    {
        if (CacPhieu.FirstOrDefault(x => x.MaNhap == maNhap || _nhapDangMo.GetValueOrDefault(x) == maNhap) is { } daMo)
        {
            DangChon = daMo;
            return;
        }

        var cacPhieuTrong = CacPhieu.Where(x => !x.CoNhapDo && x.MaNhap is null && !x.DangLuu && !_nhapDangMo.ContainsKey(x)).ToList();
        var phieu = TaoPhieu();
        _nhapDangMo[phieu] = maNhap;
        DangChon = phieu;
        foreach (var trong in cacPhieuTrong) BoPhieu(trong);
        await phieu.TaiDuLieuAsync();
        await phieu.MoNhapAsync(maNhap);
        _nhapDangMo.Remove(phieu);
    }

    // Phiếu nháp đang tải (chưa có MaNhap), để bấm Làm tiếp hai lần không mở thành hai tab.
    private readonly Dictionary<LapPhieuViewModel, int> _nhapDangMo = new();

    /// <summary>Lập xong mà còn phiếu chờ: bỏ tab vừa xong, chuyển sang phiếu chờ lâu nhất và hiện kết quả ở đó.</summary>
    private void KhiXong(LapPhieuViewModel phieu)
    {
        if (CacPhieu.Count < 2) return;
        var dangXem = DangChon == phieu;
        BoPhieu(phieu);
        if (dangXem) DangChon?.HienThongBao(phieu.ThongBao, phieu.LoaiThongBao);
    }

    private void BoPhieu(LapPhieuViewModel phieu)
    {
        // Chọn tab khác trước rồi mới bỏ, để ListBox không tự đặt lựa chọn về null.
        if (DangChon == phieu) DangChon = CacPhieu.FirstOrDefault(x => x != phieu);
        CacPhieu.Remove(phieu);
    }

    /// <summary>Đóng một phiếu trong hàng đợi, nhập dở thì hỏi lưu tạm.</summary>
    [RelayCommand]
    private void DongPhieu(LapPhieuViewModel phieu)
    {
        if (DangHoi || CacPhieu.Count < 2) return;
        var dangXem = DangChon;
        if (phieu.CoThayDoiChuaLuu) DangChon = phieu; // cho thấy phiếu đang được hỏi

        DangHoi = true;
        try
        {
            if (!phieu.XacNhanDong()) return;
        }
        finally
        {
            DangHoi = false;
        }

        if (dangXem != phieu) DangChon = dangXem;
        BoPhieu(phieu);
    }

    /// <summary>
    /// Đóng cả cửa sổ: một phiếu nhập dở thì hỏi riêng phiếu đó, nhiều phiếu thì hỏi chung một lần.
    /// False nếu phải giữ cửa sổ mở.
    /// </summary>
    public bool XacNhanDong()
    {
        if (DangHoi) return false;
        DangHoi = true;
        try
        {
            var chuaLuu = CacPhieu.Where(x => x.DangLuu || x.CoThayDoiChuaLuu).ToList();
            if (chuaLuu.Count == 0) return true;
            if (chuaLuu.Count == 1 || chuaLuu.Any(x => x.DangLuu))
            {
                var phieu = chuaLuu.FirstOrDefault(x => x.DangLuu) ?? chuaLuu[0];
                DangChon = phieu;
                return phieu.XacNhanDong();
            }

            var xuongDong = Environment.NewLine;
            var chon = _hopThoai.XacNhanHoacHuy(
                $"Còn {chuaLuu.Count} phiếu chưa hoàn tất:" + xuongDong
                + string.Join(xuongDong, chuaLuu.Select(x => "- " + x.TenPhieu)) + xuongDong + xuongDong
                + "Có (Yes): lưu tạm tất cả vào mục Phiếu nháp ở màn Lịch hẹn." + xuongDong
                + "Không (No): bỏ những gì đã nhập." + xuongDong
                + "Huỷ (Cancel): quay lại nhập tiếp.", "Lập phiếu");
            if (chon is null) return false;
            if (chon == false) return true;

            foreach (var phieu in chuaLuu)
            {
                if (!phieu.LuuTam())
                {
                    DangChon = phieu;
                    return false;
                }
                // Đã lưu thì bỏ khỏi hàng đợi, để phiếu sau lưu lỗi mà đóng lại lần nữa cũng không lưu trùng.
                BoPhieu(phieu);
            }
            return true;
        }
        finally
        {
            DangHoi = false;
        }
    }
}
