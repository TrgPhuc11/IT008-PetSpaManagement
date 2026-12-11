namespace SpaThuCung.Services;

/// <summary>
/// Ảnh thú cưng (FR15, UC21, BR18): ảnh Lúc nhận và Sau chăm sóc của phiếu, ảnh đại diện của thú cưng.
/// Tệp lưu trong thư mục ảnh (Cấu hình), CSDL chỉ lưu đường dẫn tương đối. Mọi nhân viên đã đăng nhập dùng được.
/// </summary>
public interface IAnhService
{
    /// <summary>Ảnh của phiếu kèm số ảnh tối thiểu, tối đa và quyền thêm/xoá theo trạng thái phiếu.</summary>
    Task<KetQua<AnhPhieuDto>> LayAnhPhieuAsync(int maPhieu);

    /// <summary>
    /// Thêm ảnh (nội dung tệp ảnh) vào phiếu: kiểm tra trạng thái, không vượt số tối đa; thu nhỏ, lưu tệp theo mã phiếu,
    /// thêm dòng HinhAnhPhieu, ghi nhật ký Thêm ảnh. Thú cưng chưa có ảnh đại diện thì ảnh Lúc nhận đầu tiên thành ảnh đại diện.
    /// </summary>
    Task<KetQua> ThemAnhPhieuAsync(int maPhieu, string loaiAnh, IReadOnlyList<byte[]> cacAnh);

    /// <summary>Xoá một ảnh của phiếu (khi loại ảnh đó còn sửa được), xoá cả tệp, ghi nhật ký Xoá ảnh.</summary>
    Task<KetQua> XoaAnhPhieuAsync(int maAnh);

    /// <summary>Lấy một ảnh của phiếu làm ảnh đại diện cho thú cưng của phiếu.</summary>
    Task<KetQua> DatAnhDaiDienTuAnhPhieuAsync(int maAnh);

    /// <summary>Đặt ảnh đại diện cho thú cưng từ nội dung một tệp ảnh (thay ảnh cũ, xoá tệp cũ); DuLieu là đường dẫn đầy đủ mới.</summary>
    Task<KetQua<string>> DatAnhDaiDienAsync(int maThuCung, byte[] anh);

    /// <summary>Bỏ ảnh đại diện của thú cưng (xoá tệp).</summary>
    Task<KetQua> XoaAnhDaiDienAsync(int maThuCung);
}
