namespace SpaThuCung.Models;

/// <summary>Phiếu nhập dở được lưu tạm (bảng PhieuNhap). Chưa phải phiếu dịch vụ: không lên lịch, không giữ lồng, xoá được.</summary>
public class PhieuNhap
{
    public int MaNhap { get; set; }

    /// <summary>Nhân viên lưu tạm gần nhất.</summary>
    public int MaNv { get; set; }

    /// <summary>Tóm tắt để nhận ra phiếu trong danh sách, ví dụ "Nguyễn An · Milu · hẹn 09:00 25/12/2026".</summary>
    public string MoTa { get; set; } = string.Empty;

    /// <summary>JSON của NoiDungNhap.</summary>
    public string NoiDung { get; set; } = string.Empty;

    public DateTime ThoiDiem { get; set; }

    public NhanVien? NhanVien { get; set; }
}
