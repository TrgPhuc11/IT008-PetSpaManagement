using System.Windows;
using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

/// <summary>
/// Cửa sổ Lập phiếu mở từ tab Lịch hẹn (không chặn cửa sổ chính). Mở lần đầu thì đặt sát mép phải cửa sổ chính
/// để vẫn thấy lịch tuần bên trái.
/// </summary>
public partial class LapPhieuWindow : Wpf.Ui.Controls.FluentWindow
{
    public LapPhieuWindow(LapPhieuViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.TaiDuLieuAsync();
    }

    public LapPhieuViewModel ViewModel { get; }

    /// <summary>Đặt cửa sổ ở mép phải của cửa sổ chủ (hoặc vùng làm việc của màn hình khi cửa sổ chủ đang phóng to).</summary>
    public void DatCanhPhai(Window? chu)
    {
        var vung = SystemParameters.WorkArea;
        double trai = vung.Left, tren = vung.Top, rong = vung.Width, cao = vung.Height;
        if (chu is not null && chu.WindowState == WindowState.Normal)
        {
            trai = chu.Left;
            tren = chu.Top;
            rong = chu.ActualWidth;
            cao = chu.ActualHeight;
        }

        Height = Math.Min(Height, Math.Max(MinHeight, cao - 16));
        Left = Math.Max(vung.Left, trai + rong - Width - 8);
        Top = Math.Max(vung.Top, tren + 8);
    }
}
