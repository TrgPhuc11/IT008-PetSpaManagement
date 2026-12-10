using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SpaThuCung.Views;

/// <summary>
/// Bảng vẽ một cột ngày của lịch tuần: mỗi khối đặt theo phút tính từ giờ mở cửa (TopPhut) và độ dài (DoDaiPhut), phiếu trùng giờ
/// đứng cạnh nhau theo làn (Lan trên SoLan). Tự vẽ vạch mỗi giờ và vạch giờ hiện tại.
/// </summary>
public class LichNgayPanel : Panel
{
    private const double KhoangLe = 2;
    private const double CaoToiThieu = 28;

    public static readonly DependencyProperty TopPhutProperty = DangKyGanKem("TopPhut", 0);
    public static readonly DependencyProperty DoDaiPhutProperty = DangKyGanKem("DoDaiPhut", 60);
    public static readonly DependencyProperty LanProperty = DangKyGanKem("Lan", 0);
    public static readonly DependencyProperty SoLanProperty = DangKyGanKem("SoLan", 1);

    public static readonly DependencyProperty SoGioProperty = DependencyProperty.Register(
        nameof(SoGio), typeof(int), typeof(LichNgayPanel),
        new FrameworkPropertyMetadata(10, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DoCaoGioProperty = DependencyProperty.Register(
        nameof(DoCaoGio), typeof(double), typeof(LichNgayPanel),
        new FrameworkPropertyMetadata(56.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Vị trí vạch giờ hiện tại (phút từ giờ mở cửa); âm nghĩa là không vẽ.</summary>
    public static readonly DependencyProperty PhutBayGioProperty = DependencyProperty.Register(
        nameof(PhutBayGio), typeof(double), typeof(LichNgayPanel),
        new FrameworkPropertyMetadata(-1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MauVachGioProperty = DependencyProperty.Register(
        nameof(MauVachGio), typeof(Brush), typeof(LichNgayPanel),
        new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty DangKyGanKem(string ten, int macDinh) =>
        DependencyProperty.RegisterAttached(ten, typeof(int), typeof(LichNgayPanel),
            new FrameworkPropertyMetadata(macDinh, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static int GetTopPhut(DependencyObject d) => (int)d.GetValue(TopPhutProperty);

    public static void SetTopPhut(DependencyObject d, int v) => d.SetValue(TopPhutProperty, v);

    public static int GetDoDaiPhut(DependencyObject d) => (int)d.GetValue(DoDaiPhutProperty);

    public static void SetDoDaiPhut(DependencyObject d, int v) => d.SetValue(DoDaiPhutProperty, v);

    public static int GetLan(DependencyObject d) => (int)d.GetValue(LanProperty);

    public static void SetLan(DependencyObject d, int v) => d.SetValue(LanProperty, v);

    public static int GetSoLan(DependencyObject d) => (int)d.GetValue(SoLanProperty);

    public static void SetSoLan(DependencyObject d, int v) => d.SetValue(SoLanProperty, v);

    public int SoGio
    {
        get => (int)GetValue(SoGioProperty);
        set => SetValue(SoGioProperty, value);
    }

    public double DoCaoGio
    {
        get => (double)GetValue(DoCaoGioProperty);
        set => SetValue(DoCaoGioProperty, value);
    }

    public double PhutBayGio
    {
        get => (double)GetValue(PhutBayGioProperty);
        set => SetValue(PhutBayGioProperty, value);
    }

    public Brush MauVachGio
    {
        get => (Brush)GetValue(MauVachGioProperty);
        set => SetValue(MauVachGioProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var rong = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        var cao = Math.Max(1, SoGio) * DoCaoGio;
        foreach (UIElement con in InternalChildren)
        {
            var soLan = Math.Max(1, GetSoLan(con));
            var caoKhoi = Math.Max(CaoToiThieu, GetDoDaiPhut(con) / 60.0 * DoCaoGio - KhoangLe);
            con.Measure(new Size(Math.Max(0, rong / soLan - 2 * KhoangLe), caoKhoi));
        }
        return new Size(rong, cao);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement con in InternalChildren)
        {
            var soLan = Math.Max(1, GetSoLan(con));
            var lan = Math.Clamp(GetLan(con), 0, soLan - 1);
            var rongLan = finalSize.Width / soLan;
            var y = GetTopPhut(con) / 60.0 * DoCaoGio;
            var caoKhoi = Math.Max(CaoToiThieu, GetDoDaiPhut(con) / 60.0 * DoCaoGio - KhoangLe);
            con.Arrange(new Rect(lan * rongLan + KhoangLe, y, Math.Max(0, rongLan - 2 * KhoangLe), caoKhoi));
        }
        return finalSize;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var but = new Pen(MauVachGio, 1);
        for (var i = 0; i <= SoGio; i++)
        {
            var y = Math.Round(i * DoCaoGio) + 0.5;
            dc.DrawLine(but, new Point(0, y), new Point(ActualWidth, y));
        }

        if (PhutBayGio >= 0)
        {
            var y = PhutBayGio / 60.0 * DoCaoGio;
            var butDo = new Pen(new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B)), 2);
            dc.DrawLine(butDo, new Point(0, y), new Point(ActualWidth, y));
            dc.DrawEllipse(butDo.Brush, null, new Point(3, y), 4, 4);
        }
    }
}
