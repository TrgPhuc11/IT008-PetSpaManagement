using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

public partial class AnhPhieuWindow : Wpf.Ui.Controls.FluentWindow
{
    public AnhPhieuWindow(AnhPhieuViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.YeuCauDong += ketQua => DialogResult = ketQua;
    }
}
