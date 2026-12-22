using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

public partial class SuaPhieuWindow : Wpf.Ui.Controls.FluentWindow
{
    public SuaPhieuWindow(SuaPhieuViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.YeuCauDong += ketQua => DialogResult = ketQua;
    }
}
