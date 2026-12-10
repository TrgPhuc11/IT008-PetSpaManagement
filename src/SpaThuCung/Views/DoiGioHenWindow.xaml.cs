using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

public partial class DoiGioHenWindow : Wpf.Ui.Controls.FluentWindow
{
    public DoiGioHenWindow(DoiGioHenViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Title = viewModel.LaBaoTre ? "Khách báo trễ" : "Dời lịch";
        viewModel.YeuCauDong += ketQua => DialogResult = ketQua;
    }
}
