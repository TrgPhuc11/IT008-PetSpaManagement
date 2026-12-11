namespace SpaThuCung.Services;

/// <summary>Một ảnh của phiếu: DuongDan là đường dẫn đầy đủ trên máy để hiển thị.</summary>
public sealed record AnhDto(int MaAnh, string LoaiAnh, string DuongDan, string? GhiChu, DateTime ThoiDiem)
{
    public string ThoiDiemHienThi => QuyTacPhieu.NgayGio(ThoiDiem);
}

/// <summary>
/// Ảnh của một phiếu theo hai loại (FR15, BR18) kèm giới hạn và quyền sửa theo trạng thái:
/// ảnh Lúc nhận sửa khi phiếu Đã nhận thú cưng; ảnh Sau chăm sóc sửa khi đang chăm sóc hoặc Hoàn tất chưa trả.
/// </summary>
public sealed record AnhPhieuDto(
    PhieuTheoDoiDto Phieu,
    List<AnhDto> LucNhan,
    List<AnhDto> SauChamSoc,
    int ToiThieu,
    int ToiDa,
    bool SuaDuocLucNhan,
    bool SuaDuocSauChamSoc);
