using System.IO;
using SpaThuCung.Services;

namespace SpaThuCung.ViewModels;

/// <summary>
/// Đổi / bỏ ảnh đại diện của một thú cưng, dùng chung cho Lập phiếu và trang Thú cưng. Thành công thì cập nhật luôn
/// ThuCungDto.AnhDaiDien để giao diện vẽ lại, không phải tải lại danh sách. Trả null nếu người dùng huỷ chọn tệp.
/// </summary>
internal static class AnhDaiDienThuCung
{
    public static async Task<KetQua?> DoiAsync(IAnhService anh, IHopThoaiService hopThoai, ThuCungDto tc)
    {
        var tep = hopThoai.ChonNhieuTepAnh($"Chọn ảnh đại diện cho {tc.Ten}", nhieuTep: false);
        if (tep is null || tep.Length == 0) return null;

        var loi = XuLyAnh.KiemTraTep(tep[0]);
        if (loi is not null) return KetQua.Loi(loi);

        byte[] noiDung;
        try
        {
            noiDung = await File.ReadAllBytesAsync(tep[0]);
        }
        catch (Exception)
        {
            return KetQua.Loi($"Không đọc được tệp \"{Path.GetFileName(tep[0])}\".");
        }

        var kq = await anh.DatAnhDaiDienAsync(tc.MaThuCung, noiDung);
        if (kq.ThanhCong) tc.AnhDaiDien = kq.DuLieu;
        return new KetQua(kq.ThanhCong, kq.ThongBao);
    }

    public static async Task<KetQua?> BoAsync(IAnhService anh, IHopThoaiService hopThoai, ThuCungDto tc)
    {
        if (!hopThoai.XacNhan($"Bỏ ảnh đại diện của {tc.Ten}?", "Ảnh đại diện")) return null;
        var kq = await anh.XoaAnhDaiDienAsync(tc.MaThuCung);
        if (kq.ThanhCong) tc.AnhDaiDien = null;
        return kq;
    }
}
