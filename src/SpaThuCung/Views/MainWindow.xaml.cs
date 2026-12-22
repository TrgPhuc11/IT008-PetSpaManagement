using System.Windows.Interop;
using System.Windows.Threading;
using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        // Phiếu đang nhập dở thì hỏi lưu tạm trước khi thoát.
        Closing += (_, e) =>
        {
            e.Cancel = !viewModel.DongCuaSoLapPhieu();
            if (!e.Cancel) viewModel.HoiKhongDenTruocKhiTat();
        };

        // Đang mở hộp thoại (ví dụ đang nhận thú cưng của chính phiếu sắp quá hạn) thì để lần sau quét.
        var dongHo = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        dongHo.Tick += async (_, _) =>
        {
            if (!ComponentDispatcher.IsThreadModal) await viewModel.QuetKhongDenAsync(false);
        };
        Loaded += async (_, _) =>
        {
            dongHo.Start();
            await viewModel.QuetKhongDenAsync(true);
        };
        Closed += (_, _) => dongHo.Stop();

        // Huỷ đăng ký lắng nghe phiên làm việc khi cửa sổ đóng.
        Closed += (_, _) => viewModel.Dispose();
    }
}
