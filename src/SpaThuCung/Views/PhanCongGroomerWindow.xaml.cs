using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

public partial class PhanCongGroomerWindow : Wpf.Ui.Controls.FluentWindow
{
    public PhanCongGroomerWindow(PhanCongGroomerViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.YeuCauDong += ketQua => DialogResult = ketQua;
    }
}
