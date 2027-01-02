using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using SpaThuCung.ViewModels;
using SpaThuCung.Views;

namespace SpaThuCung.Services;

public class HopThoaiService : IHopThoaiService
{
    private readonly IServiceProvider _sp;

    // Cửa sổ Lập phiếu đang mở (nếu có) và nơi cần báo khi lập xong phiếu.
    private LapPhieuWindow? _cuaSoLapPhieu;
    private Action<KetQuaLapPhieu>? _khiLapPhieu;
    private Action? _khiDongLapPhieu;

    public HopThoaiService(IServiceProvider sp)
    {
        _sp = sp;
    }

    public void MoCuaSoLapPhieu(DateTime? gioHen, Action<KetQuaLapPhieu> daLap, Action daDong, int? maNhap = null)
    {
        _khiLapPhieu = daLap;
        _khiDongLapPhieu = daDong;

        if (_cuaSoLapPhieu is null)
        {
            var vm = _sp.GetRequiredService<HangDoiPhieuViewModel>();
            vm.DaLapPhieu += kq => _khiLapPhieu?.Invoke(kq);

            var cuaSo = new LapPhieuWindow(vm);
            var chu = Application.Current?.MainWindow;
            if (chu is not null && chu.IsLoaded) cuaSo.Owner = chu;
            cuaSo.DatCanhPhai(chu);
            cuaSo.Closed += (_, _) =>
            {
                _cuaSoLapPhieu = null;
                _khiLapPhieu = null;
                _khiDongLapPhieu?.Invoke();
                _khiDongLapPhieu = null;
            };
            _cuaSoLapPhieu = cuaSo;
            cuaSo.Show();
        }

        var hangDoi = _cuaSoLapPhieu.ViewModel;
        if (maNhap is int ma) _ = hangDoi.MoNhapAsync(ma);
        else if (gioHen is DateTime g) hangDoi.DatGioHen(g);
        else hangDoi.ThemPhieuCommand.Execute(null);

        if (_cuaSoLapPhieu.WindowState == WindowState.Minimized) _cuaSoLapPhieu.WindowState = WindowState.Normal;
        _cuaSoLapPhieu.Activate();
    }

    public bool DongCuaSoLapPhieu()
    {
        if (_cuaSoLapPhieu is null) return true;
        if (_cuaSoLapPhieu.ViewModel.DangHoi) return false;
        _cuaSoLapPhieu.Activate();
        _cuaSoLapPhieu.Close();
        return _cuaSoLapPhieu is null;
    }

    /// <summary>Cửa sổ đang dùng (có thể là hộp thoại hoặc cửa sổ Lập phiếu), để câu hỏi hiện đúng trên nó và khoá nó lại.</summary>
    private static Window? CuaSoDangDung =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;

    public bool? XacNhanHoacHuy(string noiDung, string tieuDe)
    {
        var chu = CuaSoDangDung;
        var kq = chu is not null
            ? MessageBox.Show(chu, noiDung, tieuDe, MessageBoxButton.YesNoCancel, MessageBoxImage.Question)
            : MessageBox.Show(noiDung, tieuDe, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return kq switch { MessageBoxResult.Yes => true, MessageBoxResult.No => false, _ => null };
    }

    public bool XacNhan(string noiDung, string tieuDe)
    {
        var chu = CuaSoDangDung;
        var kq = chu is not null
            ? MessageBox.Show(chu, noiDung, tieuDe, MessageBoxButton.YesNo, MessageBoxImage.Question)
            : MessageBox.Show(noiDung, tieuDe, MessageBoxButton.YesNo, MessageBoxImage.Question);
        return kq == MessageBoxResult.Yes;
    }

    public bool? MoHopThoai(object viewModel)
    {
        Window cuaSo = viewModel switch
        {
            XungDotDinhMucViewModel vm => new XungDotDinhMucWindow(vm),
            LapLichTuanViewModel vm => new LapLichTuanWindow(vm),
            NhanThuCungViewModel vm => new NhanThuCungWindow(vm),
            DoiLongViewModel vm => new DoiLongWindow(vm),
            PhanCongGroomerViewModel vm => new PhanCongGroomerWindow(vm),
            DoiGioHenViewModel vm => new DoiGioHenWindow(vm),
            HuyPhieuViewModel vm => new HuyPhieuWindow(vm),
            SuaPhieuViewModel vm => new SuaPhieuWindow(vm),
            ThanhToanViewModel vm => new ThanhToanWindow(vm),
            AnhPhieuViewModel vm => new AnhPhieuWindow(vm),
            _ => throw new ArgumentException("Chưa có hộp thoại cho ViewModel này.", nameof(viewModel)),
        };

        var chu = Application.Current?.MainWindow;
        if (chu is not null && chu.IsLoaded) cuaSo.Owner = chu;
        return cuaSo.ShowDialog();
    }

    public string? ChonThuMuc(string tieuDe, string? thuMucBanDau)
    {
        var hop = new Microsoft.Win32.OpenFolderDialog { Title = tieuDe, Multiselect = false };
        if (!string.IsNullOrWhiteSpace(thuMucBanDau) && System.IO.Directory.Exists(thuMucBanDau))
            hop.InitialDirectory = thuMucBanDau;

        var chu = Application.Current?.MainWindow;
        var ok = chu is not null ? hop.ShowDialog(chu) : hop.ShowDialog();
        return ok == true ? hop.FolderName : null;
    }

    public string? ChonTep(string tieuDe, string boLoc, string? thuMucBanDau)
    {
        var hop = new Microsoft.Win32.OpenFileDialog
        {
            Title = tieuDe,
            Filter = boLoc,
            Multiselect = false,
            CheckFileExists = true,
        };
        if (!string.IsNullOrWhiteSpace(thuMucBanDau) && System.IO.Directory.Exists(thuMucBanDau))
            hop.InitialDirectory = thuMucBanDau;

        var chu = Application.Current?.MainWindow;
        var ok = chu is not null ? hop.ShowDialog(chu) : hop.ShowDialog();
        return ok == true ? hop.FileName : null;
    }

    public string[]? ChonNhieuTepAnh(string tieuDe, bool nhieuTep = true)
    {
        var hop = new Microsoft.Win32.OpenFileDialog
        {
            Title = tieuDe,
            Filter = XuLyAnh.BoLocTep,
            Multiselect = nhieuTep,
            CheckFileExists = true,
        };
        var chu = CuaSoDangDung;
        var ok = chu is not null ? hop.ShowDialog(chu) : hop.ShowDialog();
        return ok == true ? hop.FileNames : null;
    }

    public List<byte[]> LayAnhTuClipboard()
    {
        var ds = new List<byte[]>();
        try
        {
            if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } anh)
            {
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(anh));
                using var ms = new System.IO.MemoryStream();
                encoder.Save(ms);
                ds.Add(ms.ToArray());
            }
            else if (Clipboard.ContainsFileDropList())
            {
                foreach (var tep in Clipboard.GetFileDropList())
                {
                    if (tep is not null && XuLyAnh.KiemTraTep(tep) is null) ds.Add(System.IO.File.ReadAllBytes(tep));
                }
            }
        }
        catch (Exception)
        {
            // Clipboard đang bị chương trình khác giữ hoặc ảnh hỏng: coi như không có ảnh.
        }
        return ds;
    }

    public void MoTep(string duongDan)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(duongDan) { UseShellExecute = true });
        }
        catch (Exception)
        {
            ThongBao("Không mở được tệp ảnh trên máy này.", "Xem ảnh");
        }
    }

    public void ThongBao(string noiDung, string tieuDe)
    {
        var chu = CuaSoDangDung;
        if (chu is not null)
            MessageBox.Show(chu, noiDung, tieuDe, MessageBoxButton.OK, MessageBoxImage.Information);
        else
            MessageBox.Show(noiDung, tieuDe, MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
