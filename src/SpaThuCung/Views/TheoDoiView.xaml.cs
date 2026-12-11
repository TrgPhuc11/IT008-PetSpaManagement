using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

public partial class TheoDoiView : UserControl
{
    // Khớp DoCaoGio của LichNgayPanel trong XAML (56 px mỗi giờ).
    private const double DoCaoGio = 56;

    public TheoDoiView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Bấm đúp vào chỗ trống của một cột ngày: đổi vị trí bấm ra giờ rồi mở cửa sổ Lập phiếu chọn sẵn giờ đó.
    /// Bấm vào khối phiếu thì nút của khối đã xử lý nên không tới đây.
    /// </summary>
    private void CotNgay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2) return;
        if (sender is not FrameworkElement cot || cot.DataContext is not CotNgayLich ngay) return;
        if (DataContext is not TheoDoiViewModel vm) return;

        var y = e.GetPosition(cot).Y;
        vm.LapPhieuTaiO(ngay.Ngay, y / DoCaoGio * 60);
        e.Handled = true;
    }
}
