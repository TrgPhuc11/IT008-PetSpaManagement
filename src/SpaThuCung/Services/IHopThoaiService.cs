namespace SpaThuCung.Services;

/// <summary>Hộp thoại hỏi người dùng, để ViewModel không gọi MessageBox trực tiếp.</summary>
public interface IHopThoaiService
{
    /// <summary>Hỏi Có/Không; true nếu người dùng chọn Có.</summary>
    bool XacNhan(string noiDung, string tieuDe);

    /// <summary>Hỏi Có/Không/Huỷ; null nếu người dùng chọn Huỷ.</summary>
    bool? XacNhanHoacHuy(string noiDung, string tieuDe);

    /// <summary>
    /// Mở hộp thoại riêng ứng với ViewModel (kế thừa HopThoaiViewModel) và chờ đóng. Trả về true nếu xác nhận,
    /// false nếu huỷ; ViewModel không biết cửa sổ cụ thể nên kiểm thử được.
    /// </summary>
    bool? MoHopThoai(object viewModel);

    /// <summary>
    /// Mở cửa sổ phụ Lập phiếu (không chặn cửa sổ chính, chỉ một cửa sổ, nhiều phiếu dạng tab). Cửa sổ đang mở thì thêm một
    /// phiếu mới, phiếu đang nhập dở chuyển sang chờ. gioHen khác null thì đặt ngày giờ đó cho phiếu đang nhập.
    /// maNhap khác null thì mở tiếp phiếu nháp đó trong tab riêng. daLap được gọi mỗi lần lập xong một phiếu, daDong khi
    /// cửa sổ đóng (lần mở sau thay thế lần cũ).
    /// </summary>
    void MoCuaSoLapPhieu(DateTime? gioHen, Action<KetQuaLapPhieu> daLap, Action daDong, int? maNhap = null);

    /// <summary>
    /// Đóng cửa sổ Lập phiếu nếu đang mở (hỏi lưu tạm khi nhập dở). False nếu người dùng chọn nhập tiếp.
    /// </summary>
    bool DongCuaSoLapPhieu();

    /// <summary>Hộp thoại chọn thư mục; null nếu người dùng huỷ.</summary>
    string? ChonThuMuc(string tieuDe, string? thuMucBanDau);

    /// <summary>Hộp thoại mở một tệp (ví dụ boLoc "Tệp sao lưu (*.bak)|*.bak"); null nếu người dùng huỷ.</summary>
    string? ChonTep(string tieuDe, string boLoc, string? thuMucBanDau);

    /// <summary>Hộp thoại chọn một hoặc nhiều tệp ảnh (JPG, PNG, BMP); null nếu người dùng huỷ.</summary>
    string[]? ChonNhieuTepAnh(string tieuDe, bool nhieuTep = true);

    /// <summary>
    /// Ảnh đang có trong clipboard (ảnh chụp màn hình / ảnh đã copy, hoặc các tệp ảnh đã copy trong File Explorer),
    /// mỗi ảnh là nội dung tệp. Danh sách rỗng nếu clipboard không có ảnh.
    /// </summary>
    List<byte[]> LayAnhTuClipboard();

    /// <summary>Mở tệp bằng chương trình mặc định của Windows (ví dụ xem ảnh cỡ lớn).</summary>
    void MoTep(string duongDan);

    /// <summary>Thông báo có nút OK, chờ người dùng đóng.</summary>
    void ThongBao(string noiDung, string tieuDe);
}
