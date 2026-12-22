namespace SpaThuCung.Services;

/// <summary>Groomer có lịch đúng ngày, đúng ca (BR10), kèm tổng số phút các phiếu đã nhận trong ca (BR11).</summary>
public sealed record GroomerCaDto(int MaNv, string HoTen, int PhutDaNhan)
{
    public string HienThi => $"{HoTen} · đã nhận {PhutDaNhan} phút";
}

/// <summary>Ca chứa giờ hẹn và các Groomer của ca đó trong ngày hẹn.</summary>
public sealed record CaCuaGioHenDto(DateTime GioHen, CaLamViecDto Ca, List<GroomerCaDto> Groomer);

/// <summary>Một lồng đang trống.</summary>
public sealed record LongTrongDto(int MaLong, string TenLong, string LoaiLong);

/// <summary>
/// Một dịch vụ trong phiếu gửi lên để lưu. NhapTay = false thì Service tự tra giá, thời lượng theo loài và cân nặng
/// (DonGia, ThoiLuong bị bỏ qua); NhapTay = true thì dùng DonGia, ThoiLuong và bắt buộc có GhiChu (BR08).
/// </summary>
public sealed record DongDichVuNhap(int MaDv, bool NhapTay, decimal? DonGia, int? ThoiLuong, string? GhiChu);

/// <summary>
/// Phiếu mới (UC10). Đặt lịch: NgayGioHen là giờ hẹn, MaLong bỏ qua, MaGroomer tuỳ chọn.
/// Walk-in: giờ hẹn là lúc lưu (NgayGioHen bỏ qua), bắt buộc MaLong (lồng Walk-in trống), MaGroomer tuỳ chọn.
/// MaNhap: phiếu nháp được hoàn tất thành phiếu này, xoá cùng lúc với việc lưu phiếu.
/// </summary>
public sealed record PhieuMoi(
    int MaThuCung,
    string NguonTiepNhan,
    DateTime? NgayGioHen,
    decimal CanNang,
    int? MaGroomer,
    int? MaLong,
    IReadOnlyList<DongDichVuNhap> DichVu,
    int? MaNhap = null);

/// <summary>Một phiếu nháp trong danh sách ở màn Lịch hẹn.</summary>
public sealed record PhieuNhapDto(int MaNhap, string MoTa, DateTime ThoiDiem, string NguoiLuu)
{
    public string LucLuu => $"Lưu lúc {QuyTacPhieu.NgayGio(ThoiDiem)} · {NguoiLuu}";
}

/// <summary>
/// Các ô đang nhập của phiếu nháp, giữ nguyên chữ người dùng gõ vì có thể chưa hợp lệ. Khách và thú cưng mới chưa bấm lưu
/// thì nằm ở KhachMoi, ThuCungMoi. Không giữ lồng Walk-in: mở lại thì chọn lồng đang trống lúc đó.
/// </summary>
public sealed record NoiDungNhap(
    int? MaKh,
    KhachMoiNhap? KhachMoi,
    int? MaThuCung,
    ThuCungMoiNhap? ThuCungMoi,
    string CanNang,
    bool LaDatLich,
    DateTime? NgayHen,
    TimeSpan? GioHen,
    int? MaGroomer,
    IReadOnlyList<DichVuNhapDo> DichVu);

public sealed record KhachMoiNhap(string HoTen, string Sdt);

public sealed record ThuCungMoiNhap(string Ten, string Loai, string CanNang, bool DaTiemPhong);

public sealed record DichVuNhapDo(int MaDv, string Gia, string ThoiLuong, string GhiChu);

/// <summary>Kết quả lập phiếu.</summary>
public sealed record KetQuaLapPhieu(int MaPhieu, string TrangThai, DateTime NgayGioHen, decimal TongTien, int TongThoiGian)
{
    /// <summary>Mã dạng PDV0001.</summary>
    public string MaHienThi => QuyTacPhieu.MaHienThi(MaPhieu);
}
