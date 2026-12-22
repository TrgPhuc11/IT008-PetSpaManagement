using System.Globalization;
using System.IO;
using Microsoft.EntityFrameworkCore;
using SpaThuCung.Data;
using SpaThuCung.Models;

namespace SpaThuCung.Services;

public class CauHinhService : ICauHinhService
{
    private const string LoiKetNoi = "Không kết nối được cơ sở dữ liệu.";
    private const string LoiChuaDangNhap = "Phiên làm việc đã hết, hãy đăng nhập lại.";
    private const string LoiQuyen = "Chỉ Quản lý được chỉnh cấu hình hệ thống.";
    private const string LoiLuu = "Không lưu được vào cơ sở dữ liệu.";
    private const string LoiKhongTimCa = "Không tìm thấy ca làm việc, hãy tải lại.";

    private readonly IDbContextFactory<SpaDbContext> _dbFactory;
    private readonly IPhienLamViec _phien;

    public CauHinhService(IDbContextFactory<SpaDbContext> dbFactory, IPhienLamViec phien)
    {
        _dbFactory = dbFactory;
        _phien = phien;
    }

    // ---------- Thông số ----------

    public async Task<KetQua<ThongSoDto>> LayThongSoAsync()
    {
        if (!_phien.DaDangNhap) return KetQua<ThongSoDto>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var theoMa = await db.CauHinh.AsNoTracking().ToDictionaryAsync(x => x.MaCauHinh, x => x.GiaTri);

            var so = QuyTacCauHinh.ThongSoSo.ToDictionary(ts => ts.Ma, ts => DocSo(ts, theoMa.GetValueOrDefault(ts.Ma)));
            var thuMuc = theoMa.GetValueOrDefault(MaCauHinh.ThuMucAnh);
            if (string.IsNullOrWhiteSpace(thuMuc)) thuMuc = QuyTacCauHinh.ThuMucAnhMacDinh;

            return KetQua<ThongSoDto>.Ok(new ThongSoDto(so, thuMuc));
        }
        catch (Exception)
        {
            return KetQua<ThongSoDto>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> CapNhatAsync(ThongSoDto thongSo)
    {
        if (!_phien.LaQuanLy) return KetQua.Loi(LoiQuyen);

        foreach (var ts in QuyTacCauHinh.ThongSoSo)
        {
            if (!thongSo.GiaTriSo.TryGetValue(ts.Ma, out var v)) return KetQua.Loi($"Thiếu {ts.Ten.ToLowerInvariant()}.");
            var loi = QuyTacCauHinh.KiemTraSo(ts, v);
            if (loi is not null) return KetQua.Loi($"{ts.Ten}: {loi}");
        }

        if (thongSo.GiaTriSo[MaCauHinh.SoAnhToiThieu] > thongSo.GiaTriSo[MaCauHinh.SoAnhToiDa])
            return KetQua.Loi("Số ảnh tối thiểu mỗi loại không được lớn hơn số ảnh tối đa.");

        var loiThuMuc = QuyTacCauHinh.KiemTraThuMuc(thongSo.ThuMucAnh);
        if (loiThuMuc is not null) return KetQua.Loi($"Thư mục ảnh: {loiThuMuc}");
        var thuMuc = thongSo.ThuMucAnh.Trim();

        // Thư mục phải tạo và ghi được, để lúc chụp ảnh không bị lỗi.
        var loiGhi = KiemTraGhiThuMuc(thuMuc);
        if (loiGhi is not null) return KetQua.Loi(loiGhi);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var dangCo = await db.CauHinh.ToDictionaryAsync(x => x.MaCauHinh);

            foreach (var ts in QuyTacCauHinh.ThongSoSo)
                Gan(db, dangCo, ts.Ma, thongSo.GiaTriSo[ts.Ma].ToString(CultureInfo.InvariantCulture), ts.MoTa);
            Gan(db, dangCo, MaCauHinh.ThuMucAnh, thuMuc, "Thư mục lưu ảnh thú cưng; đường dẫn tương đối tính từ thư mục chương trình");

            try
            {
                // Một lần SaveChanges chạy trong một transaction: lỗi thì không thông số nào bị đổi.
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return KetQua.Loi(LoiLuu);
            }

            return KetQua.Ok("Đã lưu thông số. Các chức năng sẽ dùng giá trị mới ở lần xử lý sau.");
        }
        catch (Exception)
        {
            return KetQua.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<int>> LayGiaTriAsync(string maCauHinh)
    {
        var ts = QuyTacCauHinh.TimThongSo(maCauHinh);
        if (ts is null) return KetQua<int>.Loi($"Không có thông số số {maCauHinh}.");

        var kq = await LayThongSoAsync();
        return kq.ThanhCong ? KetQua<int>.Ok(kq.DuLieu!.GiaTriSo[ts.Ma]) : KetQua<int>.Loi(kq.ThongBao);
    }

    public async Task<KetQua<string>> LayThuMucAnhAsync()
    {
        var kq = await LayThongSoAsync();
        return kq.ThanhCong
            ? KetQua<string>.Ok(QuyTacCauHinh.DuongDanDayDu(kq.DuLieu!.ThuMucAnh))
            : KetQua<string>.Loi(kq.ThongBao);
    }

    // ---------- Số lồng ----------

    public async Task<KetQua<CauHinhLongDto>> LayCauHinhLongAsync()
    {
        if (!_phien.DaDangNhap) return KetQua<CauHinhLongDto>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var cacLong = await db.Long.AsNoTracking().Where(l => l.DangSuDung).ToListAsync();
            var dangGiu = await LayLongDangGiuAsync(db);
            int Dem(string loai) => cacLong.Count(l => l.LoaiLong == loai);
            int Giu(string loai) => cacLong.Count(l => l.LoaiLong == loai && dangGiu.Contains(l.MaLong));
            return KetQua<CauHinhLongDto>.Ok(new CauHinhLongDto(Dem(LoaiLong.DatLich), Dem(LoaiLong.WalkIn),
                Giu(LoaiLong.DatLich), Giu(LoaiLong.WalkIn)));
        }
        catch (Exception)
        {
            return KetQua<CauHinhLongDto>.Loi(LoiKetNoi);
        }
    }

    /// <summary>Mã các lồng đang giữ thú cưng (Đã nhận, Đang chăm sóc, Hoàn tất chưa trả).</summary>
    private static async Task<HashSet<int>> LayLongDangGiuAsync(SpaDbContext db)
    {
        var giuLong = QuyTacPhieu.TrangThaiGiuLong;
        var ds = await db.PhieuDichVu.AsNoTracking()
            .Where(p => p.MaLong != null
                        && (giuLong.Contains(p.TrangThai) || (p.TrangThai == TrangThaiPhieu.HoanTat && p.GioTra == null)))
            .Select(p => p.MaLong!.Value).ToListAsync();
        return ds.ToHashSet();
    }

    public async Task<KetQua> CapNhatSoLongAsync(int soDatLich, int soWalkIn)
    {
        if (!_phien.LaQuanLy) return KetQua.Loi(LoiQuyen);
        var loiDl = QuyTacCauHinh.KiemTraSoLong("Đặt lịch", soDatLich.ToString(CultureInfo.InvariantCulture), out _);
        if (loiDl is not null) return KetQua.Loi($"Số lồng Đặt lịch: {loiDl}");
        var loiWi = QuyTacCauHinh.KiemTraSoLong("Walk-in", soWalkIn.ToString(CultureInfo.InvariantCulture), out _);
        if (loiWi is not null) return KetQua.Loi($"Số lồng Walk-in: {loiWi}");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

            var tatCa = await db.Long.ToListAsync();
            var dangGiu = await LayLongDangGiuAsync(db);

            var loi = ApDungSoLong(db, tatCa, dangGiu, LoaiLong.DatLich, "L", soDatLich)
                      ?? ApDungSoLong(db, tatCa, dangGiu, LoaiLong.WalkIn, "W", soWalkIn);
            if (loi is not null) return KetQua.Loi(loi);

            await db.SaveChangesAsync();
            await gd.CommitAsync();
            return KetQua.Ok($"Đã lưu số lồng: {soDatLich} lồng Đặt lịch, {soWalkIn} lồng Walk-in.");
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
    }

    /// <summary>Đưa số lồng đang sử dụng của một loại về mong muốn; trả lỗi bằng chữ nếu không giảm được.</summary>
    private static string? ApDungSoLong(SpaDbContext db, List<Long> tatCa, HashSet<int> dangGiu, string loai, string tienTo, int mongMuon)
    {
        var cua = tatCa.Where(l => l.LoaiLong == loai).OrderBy(l => l.TenLong, StringComparer.Ordinal).ToList();
        var dangDung = cua.Where(l => l.DangSuDung).ToList();

        if (mongMuon < dangDung.Count)
        {
            var boBot = dangDung.Count - mongMuon;
            var trong = dangDung.Where(l => !dangGiu.Contains(l.MaLong)).OrderByDescending(l => l.TenLong, StringComparer.Ordinal).ToList();
            if (trong.Count < boBot)
            {
                var giu = dangDung.Count - trong.Count;
                return $"Không giảm lồng {loai} xuống {mongMuon} được: đang có {giu} lồng giữ thú cưng, "
                       + $"chỉ giảm được xuống còn {giu}. Chờ trả thú cưng rồi giảm sau.";
            }
            foreach (var l in trong.Take(boBot)) l.DangSuDung = false;
            return null;
        }

        var them = mongMuon - dangDung.Count;
        foreach (var l in cua.Where(l => !l.DangSuDung).Take(them))
        {
            l.DangSuDung = true;
            them--;
        }
        var so = tatCa.Select(l => l.TenLong)
            .Where(t => t.StartsWith(tienTo, StringComparison.Ordinal) && int.TryParse(t[tienTo.Length..], out _))
            .Select(t => int.Parse(t[tienTo.Length..], CultureInfo.InvariantCulture))
            .DefaultIfEmpty(0).Max();
        for (var i = 0; i < them; i++)
        {
            so++;
            db.Long.Add(new Long { TenLong = $"{tienTo}{so:00}", LoaiLong = loai, DangSuDung = true });
        }
        return null;
    }

    // ---------- Ca làm việc ----------

    public async Task<KetQua<List<CaLamViecDto>>> LayDanhSachCaAsync()
    {
        if (!_phien.DaDangNhap) return KetQua<List<CaLamViecDto>>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            return KetQua<List<CaLamViecDto>>.Ok(await DocCacCaAsync(db));
        }
        catch (Exception)
        {
            return KetQua<List<CaLamViecDto>>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<int>> ThemCaAsync(CaLamViecDto ca)
    {
        if (!_phien.LaQuanLy) return KetQua<int>.Loi(LoiQuyen);
        ca = ca with { MaCa = 0, TenCa = (ca.TenCa ?? string.Empty).Trim(), DangSuDung = true };

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var loi = QuyTacCauHinh.KiemTraCa(ca, await DocCacCaAsync(db));
            if (loi is not null) return KetQua<int>.Loi(loi);

            var moi = new CaLamViec { DangSuDung = true };
            GanCa(moi, ca);
            db.CaLamViec.Add(moi);

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Hai người cùng thêm một tên: ràng buộc UNIQUE chặn lại.
                return KetQua<int>.Loi(LoiLuu);
            }

            return KetQua<int>.Ok(moi.MaCa, $"Đã thêm {moi.TenCa}.");
        }
        catch (Exception)
        {
            return KetQua<int>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> SuaCaAsync(CaLamViecDto ca)
    {
        if (!_phien.LaQuanLy) return KetQua.Loi(LoiQuyen);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var tim = await db.CaLamViec.FirstOrDefaultAsync(x => x.MaCa == ca.MaCa);
            if (tim is null) return KetQua.Loi(LoiKhongTimCa);

            // Trạng thái lấy theo CSDL, không theo màn hình.
            ca = ca with { TenCa = (ca.TenCa ?? string.Empty).Trim(), DangSuDung = tim.DangSuDung };
            var loi = QuyTacCauHinh.KiemTraCa(ca, await DocCacCaAsync(db));
            if (loi is not null) return KetQua.Loi(loi);

            GanCa(tim, ca);

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return KetQua.Loi(LoiLuu);
            }

            return KetQua.Ok($"Đã lưu {tim.TenCa}. Xếp lịch và cảnh báo sẽ dùng giờ mới ở lần xử lý sau." + await LietKePhieuLechCaAsync(db));
        }
        catch (Exception)
        {
            return KetQua.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> DoiTrangThaiCaAsync(int maCa, bool dangSuDung)
    {
        if (!_phien.LaQuanLy) return KetQua.Loi(LoiQuyen);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var tim = await db.CaLamViec.FirstOrDefaultAsync(x => x.MaCa == maCa);
            if (tim is null) return KetQua.Loi(LoiKhongTimCa);
            if (tim.DangSuDung == dangSuDung) return KetQua.Ok();

            var cacCa = await DocCacCaAsync(db);
            if (dangSuDung)
            {
                var loi = QuyTacCauHinh.KiemTraChongGio(ToDto(tim) with { DangSuDung = true }, cacCa);
                if (loi is not null) return KetQua.Loi($"Không dùng lại được {tim.TenCa}: {loi}");
            }
            else if (!cacCa.Any(x => x.MaCa != maCa && x.DangSuDung))
            {
                return KetQua.Loi("Phải còn ít nhất một ca đang sử dụng.");
            }

            tim.DangSuDung = dangSuDung;

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return KetQua.Loi(LoiLuu);
            }

            return KetQua.Ok(dangSuDung ? $"Đã dùng lại {tim.TenCa}." : $"Đã ngừng sử dụng {tim.TenCa}." + await LietKePhieuLechCaAsync(db));
        }
        catch (Exception)
        {
            return KetQua.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> XoaCaAsync(int maCa)
    {
        if (!_phien.LaQuanLy) return KetQua.Loi(LoiQuyen);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var tim = await db.CaLamViec.FirstOrDefaultAsync(x => x.MaCa == maCa);
            if (tim is null) return KetQua.Loi(LoiKhongTimCa);

            // FR14, BR09: ca đã có lịch làm việc không xoá được, chỉ ngừng sử dụng.
            if (await db.LichLamViec.AnyAsync(x => x.MaCa == maCa))
                return KetQua.Loi($"{tim.TenCa} đã có lịch làm việc nên không xoá được, chỉ ngừng sử dụng.");

            if (tim.DangSuDung && !await db.CaLamViec.AnyAsync(x => x.MaCa != maCa && x.DangSuDung))
                return KetQua.Loi("Phải còn ít nhất một ca đang sử dụng.");

            db.CaLamViec.Remove(tim);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Vừa có người xếp lịch vào ca này: khoá ngoại chặn lại.
                return KetQua.Loi($"Không xoá được {tim.TenCa}: ca vừa được xếp lịch, hãy tải lại.");
            }

            return KetQua.Ok($"Đã xoá {tim.TenCa}." + await LietKePhieuLechCaAsync(db));
        }
        catch (Exception)
        {
            return KetQua.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<CaLamViecDto?>> XacDinhCaAsync(TimeSpan gioHen)
    {
        var kq = await LayDanhSachCaAsync();
        return kq.ThanhCong
            ? KetQua<CaLamViecDto?>.Ok(QuyTacCauHinh.XacDinhCa(kq.DuLieu!, gioHen))
            : KetQua<CaLamViecDto?>.Loi(kq.ThongBao);
    }

    // ---------- Hàm phụ ----------

    /// <summary>
    /// Câu nhắc các phiếu Đã đặt lịch sắp tới có giờ hẹn không còn thuộc ca nào để Lễ tân dời lịch (FR14); rỗng nếu không có.
    /// </summary>
    private static async Task<string> LietKePhieuLechCaAsync(SpaDbContext db)
    {
        var cacCa = await DocCacCaAsync(db);
        var bayGio = DateTime.Now;
        var phieu = await db.PhieuDichVu.AsNoTracking()
            .Where(p => p.TrangThai == TrangThaiPhieu.DaDatLich && p.NgayGioHen > bayGio)
            .OrderBy(p => p.NgayGioHen)
            .Select(p => new { p.MaPhieu, p.NgayGioHen, p.ThuCung!.Ten })
            .ToListAsync();
        var lech = phieu.Where(p => QuyTacCauHinh.XacDinhCa(cacCa, p.NgayGioHen.TimeOfDay) is null)
            .Select(p => $"{QuyTacPhieu.MaHienThi(p.MaPhieu)} {p.Ten} ({QuyTacPhieu.NgayGio(p.NgayGioHen)})").ToList();
        return lech.Count == 0
            ? string.Empty
            : $" Lưu ý: {lech.Count} phiếu có giờ hẹn không còn thuộc ca nào, hãy vào Lịch hẹn để dời lịch: {string.Join(", ", lech)}.";
    }

    private static async Task<List<CaLamViecDto>> DocCacCaAsync(SpaDbContext db) =>
        (await db.CaLamViec.AsNoTracking().OrderBy(x => x.GioBatDau).ThenBy(x => x.MaCa).ToListAsync())
            .Select(ToDto).ToList();

    private static CaLamViecDto ToDto(CaLamViec x) =>
        new(x.MaCa, x.TenCa, x.GioBatDau, x.GioKetThuc, x.PhutVuotChoPhep, x.SoLeTan, x.SoGroomer, x.DangSuDung);

    private static void GanCa(CaLamViec dich, CaLamViecDto nguon)
    {
        dich.TenCa = nguon.TenCa;
        dich.GioBatDau = nguon.GioBatDau;
        dich.GioKetThuc = nguon.GioKetThuc;
        dich.PhutVuotChoPhep = nguon.PhutVuotChoPhep;
        dich.SoLeTan = nguon.SoLeTan;
        dich.SoGroomer = nguon.SoGroomer;
    }

    private static int DocSo(DinhNghiaThongSo ts, string? giaTri) =>
        int.TryParse(giaTri, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && QuyTacCauHinh.KiemTraSo(ts, v) is null
            ? v
            : ts.MacDinh;

    private static void Gan(SpaDbContext db, Dictionary<string, CauHinh> dangCo, string ma, string giaTri, string moTa)
    {
        if (dangCo.TryGetValue(ma, out var dong))
        {
            dong.GiaTri = giaTri;
            return;
        }
        db.CauHinh.Add(new CauHinh { MaCauHinh = ma, GiaTri = giaTri, MoTa = moTa });
    }

    /// <summary>Tạo thư mục nếu chưa có và thử ghi một tệp tạm; trả lỗi nếu không được.</summary>
    private static string? KiemTraGhiThuMuc(string thuMuc)
    {
        var duongDan = thuMuc;
        try
        {
            duongDan = QuyTacCauHinh.DuongDanDayDu(thuMuc);
            Directory.CreateDirectory(duongDan);
            var thu = Path.Combine(duongDan, $".kiem-tra-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(thu, string.Empty);
            File.Delete(thu);
            return null;
        }
        catch (Exception)
        {
            return $"Không tạo hoặc ghi được vào thư mục {duongDan}. Chọn thư mục khác.";
        }
    }
}
