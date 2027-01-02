using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

/// <summary>
/// Cửa sổ Lập phiếu mở từ tab Lịch hẹn (không chặn cửa sổ chính). Mở lần đầu thì đặt sát mép phải cửa sổ chính
/// để vẫn thấy lịch tuần bên trái.
/// </summary>
public partial class LapPhieuWindow : Wpf.Ui.Controls.FluentWindow
{
    public LapPhieuWindow(HangDoiPhieuViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        Activated += (_, _) => _ = viewModel.DangChon?.TaiLaiNeuChuaTiemPhongAsync();
    }

    public HangDoiPhieuViewModel ViewModel { get; }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Ô cân nặng chỉ cập nhật khi rời ô, bấm X ngay sau khi gõ thì chưa rời ô.
        (Keyboard.FocusedElement as TextBox)?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();

        e.Cancel = !ViewModel.XacNhanDong();
        base.OnClosing(e);

        // Đưa cửa sổ chính lên TRƯỚC khi cửa sổ này bị huỷ. Để Windows tự chọn (nhất là sau hộp hỏi lưu tạm) thì có lúc
        // nó đưa ứng dụng khác lên, cửa sổ chính tụt ra sau như bị thu xuống.
        if (!e.Cancel) Owner?.Activate();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (Owner is not { } chu) return;

        // Kiểm tra lại sau khi cửa sổ đã huỷ xong; bỏ qua nếu cửa sổ chính cũng đang đóng.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!chu.IsVisible) return;
            if (chu.WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(chu);
            chu.Activate();
        });
    }

    // Chừa thanh tiêu đề của cửa sổ chủ: hai nút X nằm chồng lên nhau thì bấm đúp là đóng luôn cả ứng dụng.
    private const double ChuaThanhTieuDe = 44;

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

        // Luôn nằm trọn trong vùng làm việc, kể cả khi cửa sổ chủ bị kéo lệch ra ngoài hoặc lớn hơn màn hình.
        var caoCon = Math.Min(cao, vung.Bottom - Math.Max(tren, vung.Top)) - ChuaThanhTieuDe - 8;
        Height = Math.Min(Height, Math.Max(MinHeight, caoCon));
        Left = Math.Max(vung.Left, Math.Min(trai + rong, vung.Right) - Width - 8);
        Top = Math.Max(vung.Top, Math.Min(tren + ChuaThanhTieuDe, vung.Bottom - Height));
    }
}
