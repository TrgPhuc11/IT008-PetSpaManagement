using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

public partial class HuyPhieuWindow : Wpf.Ui.Controls.FluentWindow
{
    public HuyPhieuWindow(HuyPhieuViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.YeuCauDong += ketQua => DialogResult = ketQua;
    }
}
