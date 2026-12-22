namespace SpaThuCung.Services;

/// <summary>
/// Vòng đời phiếu sau khi lập: theo dõi thú cưng (UC15), lịch hẹn theo ngày, nhận thú cưng, chuyển trạng thái, đổi lồng (UC14, FR09).
/// Thanh toán (UC16) và trả thú cưng. Mọi nhân viên đã đăng nhập dùng được.
/// </summary>
public interface ITheoDoiService
{
    /// <summary>Phiếu Đã nhận thú cưng, Đang thực hiện chăm sóc và Hoàn tất chăm sóc chờ khách đón (chưa trả thú cưng).</summary>
    Task<KetQua<List<PhieuTheoDoiDto>>> LayDangOTiemAsync();

    /// <summary>
    /// Phiếu có giờ hẹn trong tuần chứa một ngày (thứ Hai đến Chủ nhật), lọc theo trạng thái nếu có (null = tất cả),
    /// kèm khung giờ mở cửa để vẽ lịch tuần.
    /// </summary>
    Task<KetQua<LichTuanDto>> LayLichTuanAsync(DateTime ngay, string? trangThai);

    /// <summary>
    /// Tra cứu: phiếu khớp tên khách, SĐT hoặc tên thú cưng, gần tuần đang xem nhất (ưu tiên tuần sau, không có thì tuần trước);
    /// DuLieu = null nếu không phiếu nào khớp.
    /// </summary>
    Task<KetQua<PhieuTheoDoiDto?>> TimPhieuGanNhatAsync(string tuKhoa, DateTime thuHaiTuanDangXem);

    /// <summary>Dữ liệu cho hộp thoại Dời lịch / Báo trễ của một phiếu Đã đặt lịch.</summary>
    Task<KetQua<ThongTinDoiGioDto>> LayThongTinDoiGioAsync(int maPhieu);

    /// <summary>
    /// Dời lịch (UC11, BR15): phiếu Đã đặt lịch sang giờ hẹn mới. Phải trước giờ hẹn cũ ít nhất "thời hạn dời lịch" giờ
    /// (trừ khi doKhachBaoTre: dời sang ngày khác vì báo trễ làm giờ xong vượt giờ đóng cửa). Giờ mới sau hiện tại,
    /// theo mốc 15 phút, trong ca, đặt trước tối đa 60 ngày, giờ xong dự kiến không vượt giờ đóng cửa cộng mức cho phép.
    /// Groomer không có lịch đúng ca mới thì bỏ phân công. Ghi nhật ký.
    /// </summary>
    Task<KetQua> DoiLichAsync(int maPhieu, DateTime gioHenMoi, bool doKhachBaoTre);

    /// <summary>
    /// Khách báo trễ (BR15): mỗi phiếu một lần, giờ hẹn cộng thêm số phút khách báo (9:00 trễ 15 phút thành 9:15),
    /// không áp thời hạn dời lịch. Giờ xong dự kiến vượt giờ đóng cửa cộng mức cho phép thì báo lỗi để dời sang ngày khác.
    /// </summary>
    Task<KetQua> BaoTreAsync(int maPhieu, int phutTre);

    /// <summary>
    /// Huỷ phiếu (BR12): Đã đặt lịch, hoặc Đã nhận thú cưng chưa thanh toán, bắt buộc lý do. Chuyển sang Đã huỷ (trạng thái cuối),
    /// trả lồng đang giữ, không tính Không đến, không phạt. Ghi nhật ký.
    /// </summary>
    Task<KetQua> HuyPhieuAsync(int maPhieu, string lyDo);

    /// <summary>
    /// Xoá hẳn một phiếu (kèm chi tiết, nhật ký, ảnh) để dọn dữ liệu thử hoặc phiếu khách không đến. Chỉ phiếu chưa nhận thú cưng
    /// (Đã đặt lịch, Đã huỷ, Không đến) và chưa thanh toán; phiếu đã nhận thú cưng có lồng, giờ nhận, thanh toán nên không xoá.
    /// </summary>
    Task<KetQua> XoaPhieuAsync(int maPhieu);

    /// <summary>Mọi lồng kèm tình trạng Trống / Đang dùng (BR13).</summary>
    Task<KetQua<List<LongTinhTrangDto>>> LayTinhTrangLongAsync();

    /// <summary>Dữ liệu cho form nhận thú cưng của một phiếu Đã đặt lịch đến đúng ngày hẹn.</summary>
    Task<KetQua<NhanThongTinDto>> LayThongTinNhanAsync(int maPhieu);

    /// <summary>Tra lại giá, thời lượng các dịch vụ của phiếu theo cân nặng thực tế (BR14).</summary>
    Task<KetQua<List<DongGiaMoiDto>>> TraGiaLaiAsync(int maPhieu, decimal canNang);

    /// <summary>
    /// Nhận thú cưng (BR10, BR13, BR14, BR15): Đã đặt lịch → Đã nhận thú cưng. Ghi giờ nhận thực tế (giờ hẹn gốc giữ nguyên),
    /// cân nặng, giá, Groomer, lồng và nhật ký. Cân nặng mới cũng được cập nhật vào hồ sơ thú cưng.
    /// </summary>
    Task<KetQua> NhanThuCungAsync(NhanThuCungMoi yeuCau);

    /// <summary>
    /// Đã nhận thú cưng → Đang thực hiện chăm sóc (BR16): phiếu phải có Groomer, Groomer không có phiếu khác đang thực hiện,
    /// đã vào ca, và nếu khách đến sớm thì không còn phiếu hẹn sớm hơn của Groomer đang chờ (BR14). Ghi giờ bắt đầu.
    /// </summary>
    Task<KetQua> BatDauChamSocAsync(int maPhieu);

    /// <summary>Đang thực hiện chăm sóc → Hoàn tất chăm sóc. Thú cưng ở lại lồng chờ khách đón.</summary>
    Task<KetQua> HoanTatChamSocAsync(int maPhieu);

    /// <summary>Các dịch vụ của phiếu kèm đơn giá, để kiểm tra trước khi thanh toán (UC16).</summary>
    Task<KetQua<List<DongNhanDto>>> LayDichVuCuaPhieuAsync(int maPhieu);

    /// <summary>
    /// Thanh toán (UC16, BR17): phiếu Đã nhận thú cưng, Đang thực hiện chăm sóc hoặc Hoàn tất chưa trả, chưa thanh toán.
    /// Ghi phương thức (Tiền mặt / Chuyển khoản) và chuyển sang Đã thanh toán.
    /// </summary>
    Task<KetQua> ThanhToanAsync(int maPhieu, string phuongThuc);

    /// <summary>
    /// Trả thú cưng (BR13, BR17): phiếu Hoàn tất chăm sóc, đã thanh toán, chưa trả. Ghi giờ trả, lồng được trả, ghi nhật ký.
    /// </summary>
    Task<KetQua> TraThuCungAsync(int maPhieu);

    /// <summary>Lồng trống có thể đổi sang cho phiếu: phiếu Walk-in chỉ dùng lồng Walk-in, phiếu đặt lịch dùng cả hai loại (BR13).</summary>
    Task<KetQua<List<LongTrongDto>>> LayLongDeDoiAsync(int maPhieu);

    /// <summary>Đổi lồng cho phiếu đang giữ thú cưng, ghi nhật ký (BR13).</summary>
    Task<KetQua> DoiLongAsync(int maPhieu, int maLongMoi);

    /// <summary>
    /// Ca và các Groomer có thể phân công cho phiếu (UC13, BR10): phiếu Đã đặt lịch theo ca của giờ hẹn,
    /// phiếu Đã nhận thú cưng theo ca đang diễn ra.
    /// </summary>
    Task<KetQua<CaCuaGioHenDto>> LayGroomerDePhanCongAsync(int maPhieu);

    /// <summary>
    /// Phân công hoặc đổi Groomer cho phiếu Đã đặt lịch / Đã nhận thú cưng (phiếu lập lúc chưa phân công), ghi nhật ký Đổi Groomer.
    /// Thông báo kèm cảnh báo quá tải (BR11) nếu có, không chặn.
    /// </summary>
    Task<KetQua> PhanCongGroomerAsync(int maPhieu, int maGroomer);

    /// <summary>Mô tả các phiếu Đã đặt lịch quá giờ hẹn từ "thời gian chờ" phút trở lên, chưa chuyển Không đến (BR12).</summary>
    Task<KetQua<List<string>>> LayQuaHenAsync();

    /// <summary>Chuyển các phiếu quá hạn sang Không đến, ghi nhật ký không có nhân viên (BR12); trả mô tả các phiếu vừa chuyển.</summary>
    Task<KetQua<List<string>>> TuChuyenKhongDenAsync();

    /// <summary>Phiếu có ngày hẹn trong khoảng (tính cả hai đầu), lọc trạng thái nếu có, mới nhất trước (UC17).</summary>
    Task<KetQua<List<PhieuTheoDoiDto>>> LayLichSuAsync(DateTime tuNgay, DateTime denNgay, string? trangThai);

    /// <summary>Nhật ký của một phiếu, mới nhất trước (UC17, BR15).</summary>
    Task<KetQua<List<NhatKyDto>>> LayNhatKyAsync(int maPhieu);

    /// <summary>Dịch vụ, giá để sửa phiếu theo cân nặng (null = cân nặng đang lưu trên phiếu) và các dòng hiện có (UC11).</summary>
    Task<KetQua<ThongTinSuaDto>> LayThongTinSuaAsync(int maPhieu, decimal? canNang);

    /// <summary>
    /// Đổi dịch vụ, cân nặng của phiếu Đã đặt lịch hoặc Đã nhận thú cưng chưa thanh toán (UC11, BR08, BR15). Đổi cân nặng thì tra
    /// lại giá mọi dòng và cập nhật hồ sơ thú cưng; không đổi thì dòng cũ giữ giá lúc lập. Ghi nhật ký.
    /// </summary>
    Task<KetQua> SuaPhieuAsync(int maPhieu, decimal canNang, IReadOnlyList<DongDichVuNhap> cacDong);
}
