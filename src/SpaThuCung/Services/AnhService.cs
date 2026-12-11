using System.Data;
using System.Globalization;
using System.IO;
using Microsoft.EntityFrameworkCore;
using SpaThuCung.Data;
using SpaThuCung.Models;

namespace SpaThuCung.Services;

public class AnhService : IAnhService
{
    private const string LoiKetNoi = "Không kết nối được cơ sở dữ liệu.";
    private const string LoiChuaDangNhap = "Phiên làm việc đã hết, hãy đăng nhập lại.";
    private const string LoiLuu = "Không lưu được, có thể dữ liệu vừa thay đổi ở máy khác. Hãy tải lại và thử lại.";
    private const string LoiKhongThayPhieu = "Không tìm thấy phiếu, hãy tải lại.";
    private const string LoiGhiTep = "Không ghi được tệp ảnh vào thư mục ảnh. Kiểm tra thư mục ảnh ở Cấu hình hệ thống.";

    /// <summary>Thư mục con chứa ảnh đại diện thú cưng, nằm trong thư mục ảnh.</summary>
    public const string ThuMucDaiDien = "ThuCung";

    private readonly IDbContextFactory<SpaDbContext> _dbFactory;
    private readonly IPhienLamViec _phien;

    public AnhService(IDbContextFactory<SpaDbContext> dbFactory, IPhienLamViec phien)
    {
        _dbFactory = dbFactory;
        _phien = phien;
    }

    // ---------- Hàm dùng chung (TheoDoiService, KhachHangService cũng gọi) ----------

    /// <summary>Đường dẫn đầy đủ của thư mục ảnh theo Cấu hình.</summary>
    public static async Task<string> DocThuMucAnhAsync(SpaDbContext db)
    {
        var thuMuc = await db.CauHinh.AsNoTracking()
            .Where(c => c.MaCauHinh == MaCauHinh.ThuMucAnh).Select(c => c.GiaTri).FirstOrDefaultAsync();
        return QuyTacCauHinh.DuongDanDayDu(thuMuc ?? QuyTacCauHinh.ThuMucAnhMacDinh);
    }

    /// <summary>Số ảnh tối thiểu và tối đa mỗi loại theo Cấu hình (mặc định 3 và 5).</summary>
    public static async Task<(int ToiThieu, int ToiDa)> DocGioiHanAsync(SpaDbContext db)
    {
        var ma = new[] { MaCauHinh.SoAnhToiThieu, MaCauHinh.SoAnhToiDa };
        var theoMa = await db.CauHinh.AsNoTracking().Where(c => ma.Contains(c.MaCauHinh))
            .ToDictionaryAsync(c => c.MaCauHinh, c => c.GiaTri);
        int Doc(string m, int macDinh) =>
            theoMa.TryGetValue(m, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var so)
                ? so : macDinh;
        var toiDa = Math.Max(1, Doc(MaCauHinh.SoAnhToiDa, 5));
        var toiThieu = Math.Clamp(Doc(MaCauHinh.SoAnhToiThieu, 3), 0, toiDa);
        return (toiThieu, toiDa);
    }

    /// <summary>Ghép thư mục ảnh với đường dẫn tương đối lưu trong CSDL; null nếu rỗng.</summary>
    public static string? DuongDanDayDu(string thuMucAnh, string? tuongDoi) =>
        string.IsNullOrWhiteSpace(tuongDoi) ? null : Path.Combine(thuMucAnh, tuongDoi);

    private static string TemThoiGian() => DateTime.Now.ToString("yyyyMMdd_HHmmssfff", CultureInfo.InvariantCulture);

    /// <summary>Ảnh Lúc nhận sửa được khi phiếu Đã nhận thú cưng (BR18).</summary>
    public static bool SuaDuocLucNhan(PhieuDichVu p) => p.TrangThai == TrangThaiPhieu.DaNhanThuCung;

    /// <summary>Ảnh Sau chăm sóc sửa được khi đang chăm sóc (chuẩn bị hoàn tất) hoặc Hoàn tất mà chưa trả (BR18).</summary>
    public static bool SuaDuocSauChamSoc(PhieuDichVu p) =>
        p.TrangThai == TrangThaiPhieu.DangThucHien || (p.TrangThai == TrangThaiPhieu.HoanTat && p.GioTra is null);

    // ---------- Ảnh của phiếu ----------

    public async Task<KetQua<AnhPhieuDto>> LayAnhPhieuAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap) return KetQua<AnhPhieuDto>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await db.PhieuDichVu.AsNoTracking()
                .Include(x => x.ThuCung).ThenInclude(t => t!.KhachHang)
                .Include(x => x.Groomer).Include(x => x.Long)
                .Include(x => x.HinhAnh)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua<AnhPhieuDto>.Loi(LoiKhongThayPhieu);

            var thuMuc = await DocThuMucAnhAsync(db);
            var (toiThieu, toiDa) = await DocGioiHanAsync(db);
            List<AnhDto> Loc(string loai) => p.HinhAnh.Where(a => a.LoaiAnh == loai).OrderBy(a => a.ThoiDiem).ThenBy(a => a.MaAnh)
                .Select(a => new AnhDto(a.MaAnh, a.LoaiAnh, Path.Combine(thuMuc, a.DuongDan), a.GhiChu, a.ThoiDiem)).ToList();

            var dto = (await TheoDoiService.TaoDtoAsync(db, new List<PhieuDichVu> { p }))[0];
            return KetQua<AnhPhieuDto>.Ok(new AnhPhieuDto(dto, Loc(LoaiAnh.LucNhan), Loc(LoaiAnh.SauChamSoc),
                toiThieu, toiDa, SuaDuocLucNhan(p), SuaDuocSauChamSoc(p)));
        }
        catch (Exception)
        {
            return KetQua<AnhPhieuDto>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> ThemAnhPhieuAsync(int maPhieu, string loaiAnh, IReadOnlyList<byte[]> cacAnh)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);
        if (!LoaiAnh.TatCa.Contains(loaiAnh)) return KetQua.Loi("Loại ảnh không hợp lệ.");
        if (cacAnh.Count == 0) return KetQua.Loi("Chưa chọn ảnh nào.");

        var daGhi = new List<string>();
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu.Include(x => x.ThuCung).Include(x => x.HinhAnh)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);

            var suaDuoc = loaiAnh == LoaiAnh.LucNhan ? SuaDuocLucNhan(p) : SuaDuocSauChamSoc(p);
            if (!suaDuoc)
                return KetQua.Loi(loaiAnh == LoaiAnh.LucNhan
                    ? "Ảnh lúc nhận chỉ thêm được khi phiếu đang ở Đã nhận thú cưng (chưa bắt đầu chăm sóc)."
                    : "Ảnh sau chăm sóc chỉ thêm được khi đang chăm sóc hoặc đã hoàn tất mà chưa trả thú cưng.");

            var (_, toiDa) = await DocGioiHanAsync(db);
            var dangCo = p.HinhAnh.Count(a => a.LoaiAnh == loaiAnh);
            if (dangCo + cacAnh.Count > toiDa)
                return KetQua.Loi($"Mỗi loại tối đa {toiDa} ảnh. Phiếu đã có {dangCo} ảnh {loaiAnh.ToLowerInvariant()}, "
                                  + $"chỉ thêm được {Math.Max(0, toiDa - dangCo)} ảnh nữa.");

            var thuMuc = await DocThuMucAnhAsync(db);
            var tienTo = loaiAnh == LoaiAnh.LucNhan ? "NHAN" : "SAU";
            var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
            var moi = new List<HinhAnhPhieu>();

            for (var i = 0; i < cacAnh.Count; i++)
            {
                var tuongDoi = Path.Combine(p.MaPhieu.ToString(CultureInfo.InvariantCulture), $"{tienTo}_{TemThoiGian()}_{i + 1}.jpg");
                var dayDu = Path.Combine(thuMuc, tuongDoi);
                var noiDung = cacAnh[i];
                try
                {
                    await Task.Run(() => XuLyAnh.LuuJpg(noiDung, dayDu));
                }
                catch (InvalidDataException ex)
                {
                    foreach (var t in daGhi) XuLyAnh.XoaTepAnToan(t);
                    return KetQua.Loi(cacAnh.Count > 1 ? $"Ảnh thứ {i + 1}: {ex.Message}" : ex.Message);
                }
                daGhi.Add(dayDu);

                var anh = new HinhAnhPhieu { LoaiAnh = loaiAnh, DuongDan = tuongDoi, ThoiDiem = bayGio };
                p.HinhAnh.Add(anh);
                moi.Add(anh);
            }

            p.NhatKy.Add(new NhatKyPhieu
            {
                MaNv = nv.MaNv,
                ThoiDiem = bayGio,
                HanhDong = HanhDongNhatKy.ThemAnh,
                NoiDung = $"Thêm {cacAnh.Count} ảnh {loaiAnh.ToLowerInvariant()}",
            });

            // Thú cưng chưa có ảnh đại diện: lấy ảnh lúc nhận đầu tiên.
            var thongBaoThem = string.Empty;
            if (loaiAnh == LoaiAnh.LucNhan && string.IsNullOrEmpty(p.ThuCung!.AnhDaiDien))
            {
                var daiDien = Path.Combine(ThuMucDaiDien, $"{p.MaThuCung}_{TemThoiGian()}.jpg");
                try
                {
                    var dich = Path.Combine(thuMuc, daiDien);
                    Directory.CreateDirectory(Path.GetDirectoryName(dich)!);
                    File.Copy(daGhi[0], dich);
                    daGhi.Add(dich);
                    p.ThuCung.AnhDaiDien = daiDien;
                    thongBaoThem = " Ảnh đầu tiên được dùng làm ảnh đại diện của thú cưng.";
                }
                catch (IOException)
                {
                    // không có ảnh đại diện cũng không sao
                }
            }

            await db.SaveChangesAsync();
            await gd.CommitAsync();
            daGhi.Clear();
            return KetQua.Ok($"Đã thêm {cacAnh.Count} ảnh {loaiAnh.ToLowerInvariant()} cho {p.ThuCung!.Ten}.{thongBaoThem}");
        }
        catch (UnauthorizedAccessException)
        {
            return KetQua.Loi(LoiGhiTep);
        }
        catch (IOException)
        {
            return KetQua.Loi(LoiGhiTep);
        }
        catch (DbUpdateException)
        {
            return KetQua.Loi(LoiLuu);
        }
        catch (InvalidOperationException)
        {
            return KetQua.Loi(LoiLuu);
        }
        catch (Exception)
        {
            return KetQua.Loi(LoiKetNoi);
        }
        finally
        {
            // Lưu CSDL không thành công thì dọn các tệp đã ghi.
            foreach (var t in daGhi) XuLyAnh.XoaTepAnToan(t);
        }
    }

    public async Task<KetQua> XoaAnhPhieuAsync(int maAnh)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var anh = await db.HinhAnhPhieu.Include(a => a.PhieuDichVu).FirstOrDefaultAsync(a => a.MaAnh == maAnh);
            if (anh is null) return KetQua.Loi("Không tìm thấy ảnh, hãy tải lại.");
            var p = anh.PhieuDichVu!;

            var suaDuoc = anh.LoaiAnh == LoaiAnh.LucNhan ? SuaDuocLucNhan(p) : SuaDuocSauChamSoc(p);
            if (!suaDuoc) return KetQua.Loi("Ảnh này giờ chỉ xem, không xoá được (phiếu đã qua bước chụp loại ảnh này).");
            if (p.TrangThai == TrangThaiPhieu.HoanTat)
            {
                var (toiThieu, _) = await DocGioiHanAsync(db);
                var conLai = await db.HinhAnhPhieu.CountAsync(a => a.MaPhieu == p.MaPhieu && a.LoaiAnh == anh.LoaiAnh) - 1;
                if (conLai < toiThieu)
                    return KetQua.Loi($"Phiếu đã hoàn tất nên phải giữ ít nhất {toiThieu} ảnh sau chăm sóc. Thêm ảnh mới trước rồi hãy xoá ảnh này.");
            }

            var thuMuc = await DocThuMucAnhAsync(db);
            var dayDu = Path.Combine(thuMuc, anh.DuongDan);
            db.HinhAnhPhieu.Remove(anh);
            p.NhatKy.Add(new NhatKyPhieu
            {
                MaNv = nv.MaNv,
                ThoiDiem = QuyTacPhieu.CatGiay(DateTime.Now),
                HanhDong = HanhDongNhatKy.XoaAnh,
                NoiDung = $"Xoá 1 ảnh {anh.LoaiAnh.ToLowerInvariant()} ({Path.GetFileName(anh.DuongDan)})",
            });
            await db.SaveChangesAsync();
            XuLyAnh.XoaTepAnToan(dayDu);
            return KetQua.Ok("Đã xoá ảnh.");
        }
        catch (DbUpdateException)
        {
            return KetQua.Loi(LoiLuu);
        }
        catch (Exception)
        {
            return KetQua.Loi(LoiKetNoi);
        }
    }

    // ---------- Ảnh đại diện ----------

    public async Task<KetQua> DatAnhDaiDienTuAnhPhieuAsync(int maAnh)
    {
        if (!_phien.DaDangNhap) return KetQua.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var anh = await db.HinhAnhPhieu.AsNoTracking().Include(a => a.PhieuDichVu)
                .FirstOrDefaultAsync(a => a.MaAnh == maAnh);
            if (anh is null) return KetQua.Loi("Không tìm thấy ảnh, hãy tải lại.");

            var thuMuc = await DocThuMucAnhAsync(db);
            var nguon = Path.Combine(thuMuc, anh.DuongDan);
            if (!File.Exists(nguon)) return KetQua.Loi("Không tìm thấy tệp ảnh trên máy.");
            var kq = await LuuDaiDienAsync(db, anh.PhieuDichVu!.MaThuCung, thuMuc, dich => File.Copy(nguon, dich));
            return new KetQua(kq.ThanhCong, kq.ThongBao);
        }
        catch (Exception)
        {
            return KetQua.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<string>> DatAnhDaiDienAsync(int maThuCung, byte[] anh)
    {
        if (!_phien.DaDangNhap) return KetQua<string>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var thuMuc = await DocThuMucAnhAsync(db);
            return await LuuDaiDienAsync(db, maThuCung, thuMuc, dich => XuLyAnh.LuuJpg(anh, dich));
        }
        catch (Exception)
        {
            return KetQua<string>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> XoaAnhDaiDienAsync(int maThuCung)
    {
        if (!_phien.DaDangNhap) return KetQua.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var tc = await db.ThuCung.FirstOrDefaultAsync(t => t.MaThuCung == maThuCung);
            if (tc is null) return KetQua.Loi("Không tìm thấy thú cưng, hãy tải lại.");
            if (string.IsNullOrEmpty(tc.AnhDaiDien)) return KetQua.Ok("Thú cưng chưa có ảnh đại diện.");

            var cu = DuongDanDayDu(await DocThuMucAnhAsync(db), tc.AnhDaiDien);
            tc.AnhDaiDien = null;
            await db.SaveChangesAsync();
            XuLyAnh.XoaTepAnToan(cu);
            return KetQua.Ok($"Đã bỏ ảnh đại diện của {tc.Ten}.");
        }
        catch (DbUpdateException)
        {
            return KetQua.Loi(LoiLuu);
        }
        catch (Exception)
        {
            return KetQua.Loi(LoiKetNoi);
        }
    }

    /// <summary>Ghi tệp ảnh đại diện mới (tên mới mỗi lần để màn hình không giữ ảnh cũ), cập nhật CSDL rồi xoá tệp cũ.</summary>
    private static async Task<KetQua<string>> LuuDaiDienAsync(SpaDbContext db, int maThuCung, string thuMuc, Action<string> ghiTep)
    {
        var tc = await db.ThuCung.FirstOrDefaultAsync(t => t.MaThuCung == maThuCung);
        if (tc is null) return KetQua<string>.Loi("Không tìm thấy thú cưng, hãy tải lại.");

        var tuongDoi = Path.Combine(ThuMucDaiDien, $"{maThuCung}_{TemThoiGian()}.jpg");
        var dich = Path.Combine(thuMuc, tuongDoi);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dich)!);
            await Task.Run(() => ghiTep(dich));
        }
        catch (InvalidDataException ex)
        {
            return KetQua<string>.Loi(ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return KetQua<string>.Loi(LoiGhiTep);
        }

        var cu = DuongDanDayDu(thuMuc, tc.AnhDaiDien);
        tc.AnhDaiDien = tuongDoi;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            XuLyAnh.XoaTepAnToan(dich);
            return KetQua<string>.Loi(LoiLuu);
        }
        XuLyAnh.XoaTepAnToan(cu);
        return KetQua<string>.Ok(dich, $"Đã đặt ảnh đại diện cho {tc.Ten}.");
    }
}
