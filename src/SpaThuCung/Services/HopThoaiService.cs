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

    public HopThoaiService(IServiceProvider sp)
    {
        _sp = sp;
    }

    public void MoCuaSoLapPhieu(DateTime? gioHen, Action<KetQuaLapPhieu> daLap)
    {
        _khiLapPhieu = daLap;

        if (_cuaSoLapPhieu is null)
        {
            var vm = _sp.GetRequiredService<LapPhieuViewModel>();
            vm.DaLapPhieu += kq => _khiLapPhieu?.Invoke(kq);

            var cuaSo = new LapPhieuWindow(vm);
            var chu = Application.Current?.MainWindow;
            if (chu is not null && chu.IsLoaded) cuaSo.Owner = chu;
            cuaSo.DatCanhPhai(chu);
            cuaSo.Closed += (_, _) =>
            {
                _cuaSoLapPhieu = null;
                _khiLapPhieu = null;
            };
            _cuaSoLapPhieu = cuaSo;
            if (gioHen is DateTime g) vm.DatGioHen(g);
            cuaSo.Show();
        }
        else if (gioHen is DateTime g)
        {
            _cuaSoLapPhieu.ViewModel.DatGioHen(g);
        }

        if (_cuaSoLapPhieu.WindowState == WindowState.Minimized) _cuaSoLapPhieu.WindowState = WindowState.Normal;
        _cuaSoLapPhieu.Activate();
    }
    public bool XacNhan(string noiDung, string tieuDe)
    {
        var chu = Application.Current?.MainWindow;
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

    public void ThongBao(string noiDung, string tieuDe)
    {
        var chu = Application.Current?.MainWindow;
        if (chu is not null)
            MessageBox.Show(chu, noiDung, tieuDe, MessageBoxButton.OK, MessageBoxImage.Information);
        else
            MessageBox.Show(noiDung, tieuDe, MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
