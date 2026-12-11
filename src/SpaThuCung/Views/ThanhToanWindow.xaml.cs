using SpaThuCung.ViewModels;

namespace SpaThuCung.Views;

public partial class ThanhToanWindow : Wpf.Ui.Controls.FluentWindow
{
    public ThanhToanWindow(ThanhToanViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.YeuCauDong += ketQua => DialogResult = ketQua;
    }
}
