using System.Data;
using System.IO;
using Microsoft.EntityFrameworkCore;
using SpaThuCung.Data;
using SpaThuCung.Models;

namespace SpaThuCung.Services;

public class TheoDoiService : ITheoDoiService
{
    private const string LoiKetNoi = "Không kết nối được cơ sở dữ liệu.";
    private const string LoiChuaDangNhap = "Phiên làm việc đã hết, hãy đăng nhập lại.";
    private const string LoiLuu = "Không lưu được, có thể dữ liệu vừa thay đổi ở máy khác. Hãy tải lại và thử lại.";
    private const string LoiKhongThayPhieu = "Không tìm thấy phiếu, hãy tải lại.";

    private readonly IDbContextFactory<SpaDbContext> _dbFactory;
    private readonly IPhienLamViec _phien;

    public TheoDoiService(IDbContextFactory<SpaDbContext> dbFactory, IPhienLamViec phien)
    {
        _dbFactory = dbFactory;
        _phien = phien;
    }

    // ---------- Danh sách ----------

    public async Task<KetQua<List<PhieuTheoDoiDto>>> LayDangOTiemAsync()
    {
        if (!_phien.DaDangNhap) return KetQua<List<PhieuTheoDoiDto>>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var coMat = new[] { TrangThaiPhieu.DaNhanThuCung, TrangThaiPhieu.DangThucHien };
            var ds = await TruyVanPhieu(db)
                .Where(p => coMat.Contains(p.TrangThai) || (p.TrangThai == TrangThaiPhieu.HoanTat && p.GioTra == null))
                .OrderBy(p => p.NgayGioHen)
                .ToListAsync();
            return KetQua<List<PhieuTheoDoiDto>>.Ok(await TaoDtoAsync(db, ds));
        }
        catch (Exception)
        {
            return KetQua<List<PhieuTheoDoiDto>>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<LichTuanDto>> LayLichTuanAsync(DateTime ngay, string? trangThai)
    {
        if (!_phien.DaDangNhap) return KetQua<LichTuanDto>.Loi(LoiChuaDangNhap);
        if (trangThai is not null && !TrangThaiPhieu.TatCa.Contains(trangThai))
            return KetQua<LichTuanDto>.Loi("Trạng thái không hợp lệ.");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var thuHai = QuyTacPhieu.DauTuan(ngay);
            var den = thuHai.AddDays(7);
            var truyVan = TruyVanPhieu(db).Where(p => p.NgayGioHen >= thuHai && p.NgayGioHen < den);
            if (trangThai is not null) truyVan = truyVan.Where(p => p.TrangThai == trangThai);
            var ds = await truyVan.OrderBy(p => p.NgayGioHen).ThenBy(p => p.MaPhieu).ToListAsync();

            var (gioMo, gioDong) = QuyTacPhieu.KhungGioLich(await DocCacCaAsync(db));
            // Phiếu nằm ngoài mọi ca (ca vừa đổi giờ, ngừng dùng) vẫn phải hiện đúng giờ để dời lịch.
            foreach (var p in ds)
            {
                var gio = TimeSpan.FromHours(p.NgayGioHen.Hour);
                if (gio < gioMo) gioMo = gio;
                if (gio >= gioDong) gioDong = gio + TimeSpan.FromHours(1);
            }
            return KetQua<LichTuanDto>.Ok(new LichTuanDto(thuHai, gioMo, gioDong, await TaoDtoAsync(db, ds)));
        }
        catch (Exception)
        {
            return KetQua<LichTuanDto>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<PhieuTheoDoiDto?>> TimPhieuGanNhatAsync(string tuKhoa, DateTime thuHaiTuanDangXem)
    {
        if (!_phien.DaDangNhap) return KetQua<PhieuTheoDoiDto?>.Loi(LoiChuaDangNhap);
        var tk = TimKiemChu.BoDau(tuKhoa.Trim());
        if (tk.Length == 0) return KetQua<PhieuTheoDoiDto?>.Ok(null);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var tatCa = await db.PhieuDichVu.AsNoTracking()
                .Select(p => new
                {
                    p.MaPhieu,
                    p.NgayGioHen,
                    Ten = p.ThuCung!.Ten,
                    Khach = p.ThuCung.KhachHang!.HoTen,
                    Sdt = p.ThuCung.KhachHang.Sdt,
                })
                .ToListAsync();
            var khop = tatCa.Where(x => TimKiemChu.Khop(tk, x.Ten, x.Khach, x.Sdt)).ToList();

            var sau = thuHaiTuanDangXem.AddDays(7);
            var chon = khop.Where(x => x.NgayGioHen >= sau).OrderBy(x => x.NgayGioHen).FirstOrDefault()
                       ?? khop.Where(x => x.NgayGioHen < thuHaiTuanDangXem).OrderByDescending(x => x.NgayGioHen).FirstOrDefault();
            if (chon is null) return KetQua<PhieuTheoDoiDto?>.Ok(null);

            var phieu = await TruyVanPhieu(db).FirstAsync(x => x.MaPhieu == chon.MaPhieu);
            return KetQua<PhieuTheoDoiDto?>.Ok((await TaoDtoAsync(db, new List<PhieuDichVu> { phieu }))[0]);
        }
        catch (Exception)
        {
            return KetQua<PhieuTheoDoiDto?>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<List<LongTinhTrangDto>>> LayTinhTrangLongAsync()
    {
        if (!_phien.DaDangNhap) return KetQua<List<LongTinhTrangDto>>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var giuLong = QuyTacPhieu.TrangThaiGiuLong;
            var dangGiu = await db.PhieuDichVu.AsNoTracking()
                .Where(p => p.MaLong != null
                            && (giuLong.Contains(p.TrangThai) || (p.TrangThai == TrangThaiPhieu.HoanTat && p.GioTra == null)))
                .Select(p => new { MaLong = p.MaLong!.Value, p.ThuCung!.Ten, p.MaPhieu, p.NgayGioHen })
                .ToListAsync();
            var theoLong = dangGiu.GroupBy(x => x.MaLong).ToDictionary(g => g.Key, g => g.First());

            var cacLong = await db.Long.AsNoTracking().OrderBy(l => l.TenLong).ToListAsync();
            cacLong = cacLong.Where(l => l.DangSuDung || theoLong.ContainsKey(l.MaLong)).ToList();
            var ds = cacLong
                .Select(l => theoLong.TryGetValue(l.MaLong, out var g)
                    ? new LongTinhTrangDto(l.MaLong, l.TenLong, l.LoaiLong, false, g.Ten, g.MaPhieu, g.NgayGioHen)
                    : new LongTinhTrangDto(l.MaLong, l.TenLong, l.LoaiLong, true, null))
                .OrderByDescending(x => x.Trong) // lồng trống đứng trước
                .ThenBy(x => x.TenLong)
                .ToList();
            return KetQua<List<LongTinhTrangDto>>.Ok(ds);
        }
        catch (Exception)
        {
            return KetQua<List<LongTinhTrangDto>>.Loi(LoiKetNoi);
        }
    }

    // ---------- Nhận thú cưng ----------

    public async Task<KetQua<NhanThongTinDto>> LayThongTinNhanAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap) return KetQua<NhanThongTinDto>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await TruyVanPhieu(db).Include(x => x.ChiTiet).ThenInclude(c => c.DichVu)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua<NhanThongTinDto>.Loi(LoiKhongThayPhieu);

            var loi = KiemTraDuocNhan(p);
            if (loi is not null) return KetQua<NhanThongTinDto>.Loi(loi);

            var (ca, loiCa) = await DocCaNhanAsync(db, p);
            if (ca is null) return KetQua<NhanThongTinDto>.Loi(loiCa!);

            var datLich = await PhieuService.DocLongTrongAsync(db, LoaiLong.DatLich);
            var walkIn = await PhieuService.DocLongTrongAsync(db, LoaiLong.WalkIn);
            var dong = p.ChiTiet.OrderBy(c => c.DichVu!.TenDv)
                .Select(c => new DongNhanDto(c.MaDv, c.DichVu!.TenDv, c.DonGia, c.ThoiLuong, c.GhiChu))
                .ToList();

            var dto = (await TaoDtoAsync(db, new List<PhieuDichVu> { p }))[0];
            return KetQua<NhanThongTinDto>.Ok(new NhanThongTinDto(dto, p.CanNangLucLap, dong, ca, datLich, walkIn));
        }
        catch (Exception)
        {
            return KetQua<NhanThongTinDto>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<List<DongGiaMoiDto>>> TraGiaLaiAsync(int maPhieu, decimal canNang)
    {
        if (!_phien.DaDangNhap) return KetQua<List<DongGiaMoiDto>>.Loi(LoiChuaDangNhap);

        var loiCan = QuyTacKhachHang.KiemTraCanNang(canNang);
        if (loiCan is not null) return KetQua<List<DongGiaMoiDto>>.Loi(loiCan);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await db.PhieuDichVu.AsNoTracking().Include(x => x.ThuCung).Include(x => x.ChiTiet)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua<List<DongGiaMoiDto>>.Loi(LoiKhongThayPhieu);

            var loai = p.ThuCung!.Loai;
            var cacMaDv = p.ChiTiet.Select(c => c.MaDv).ToList();
            var cacDv = await db.DichVu.AsNoTracking()
                .Where(x => cacMaDv.Contains(x.MaDv))
                .Include(x => x.BangGia.Where(g => g.Loai == loai))
                .ToDictionaryAsync(x => x.MaDv);

            var ds = new List<DongGiaMoiDto>();
            foreach (var c in p.ChiTiet)
            {
                var g = cacDv.TryGetValue(c.MaDv, out var dv) ? QuyTacDichVu.TimDongGia(dv.BangGia, loai, canNang) : null;
                ds.Add(g is null
                    ? new DongGiaMoiDto(c.MaDv, false, 0, 0)
                    : new DongGiaMoiDto(c.MaDv, true, g.Gia, g.ThoiLuong));
            }
            return KetQua<List<DongGiaMoiDto>>.Ok(ds);
        }
        catch (Exception)
        {
            return KetQua<List<DongGiaMoiDto>>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> NhanThuCungAsync(NhanThuCungMoi yeuCau)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);

        var loiCan = QuyTacKhachHang.KiemTraCanNang(yeuCau.CanNang);
        if (loiCan is not null) return KetQua.Loi(loiCan);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu
                .Include(x => x.ThuCung).Include(x => x.ChiTiet).ThenInclude(c => c.DichVu)
                .Include(x => x.Groomer)
                .FirstOrDefaultAsync(x => x.MaPhieu == yeuCau.MaPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            var loi = KiemTraDuocNhan(p);
            if (loi is not null) return KetQua.Loi(loi);

            var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);

            // BR10: Groomer có lịch đúng ngày, đúng ca.
            var (ca, loiCa) = await DocCaNhanAsync(db, p);
            if (ca is null) return KetQua.Loi(loiCa!);
            if (ca.Groomer.Count == 0) return KetQua.Loi($"{ca.Ca.TenCa} hôm nay chưa có Groomer trong lịch làm việc, chưa nhận được.");
            var groomer = ca.Groomer.FirstOrDefault(x => x.MaNv == yeuCau.MaGroomer);
            if (groomer is null) return KetQua.Loi($"Groomer đã chọn không có lịch {ca.Ca.TenCa} hôm nay, hãy chọn lại.");

            // BR14: tra lại giá theo cân nặng thực tế; dòng không có khoảng phù hợp phải nhập tay kèm ghi chú (BR08).
            var cacMaDv = p.ChiTiet.Select(c => c.MaDv).ToList();
            if (yeuCau.Dong.Count != cacMaDv.Count || yeuCau.Dong.Select(d => d.MaDv).Except(cacMaDv).Any()
                || yeuCau.Dong.Select(d => d.MaDv).Distinct().Count() != cacMaDv.Count)
                return KetQua.Loi("Danh sách dịch vụ không khớp với phiếu, hãy mở lại form nhận.");

            var loai = p.ThuCung!.Loai;
            var cacDv = await db.DichVu.AsNoTracking()
                .Where(x => cacMaDv.Contains(x.MaDv))
                .Include(x => x.BangGia.Where(g => g.Loai == loai))
                .ToDictionaryAsync(x => x.MaDv);

            var nhatKy = new List<NhatKyPhieu>();
            foreach (var d in yeuCau.Dong)
            {
                var c = p.ChiTiet.First(x => x.MaDv == d.MaDv);
                var ten = c.DichVu!.TenDv;
                decimal donGia;
                int thoiLuong;
                string? ghiChu;
                if (d.NhapTay)
                {
                    // BR08: chỉ nhập tay khi cân nặng không thuộc khoảng cân nào trong bảng giá.
                    if (QuyTacDichVu.TimDongGia(cacDv[d.MaDv].BangGia, loai, yeuCau.CanNang) is not null)
                        return KetQua.Loi($"{ten} đã có giá cho {loai} {QuyTacDichVu.KgHienThi(yeuCau.CanNang)} kg, không nhập tay được.");
                    var l = QuyTacPhieu.KiemTraNhapTay(d.DonGia, d.ThoiLuong, d.GhiChu);
                    if (l is not null) return KetQua.Loi($"{ten}: {l}");
                    donGia = d.DonGia!.Value;
                    thoiLuong = d.ThoiLuong!.Value;
                    ghiChu = d.GhiChu!.Trim();
                }
                else
                {
                    var g = QuyTacDichVu.TimDongGia(cacDv[d.MaDv].BangGia, loai, yeuCau.CanNang);
                    if (g is null)
                        return KetQua.Loi($"{ten} chưa có giá cho {loai} {QuyTacDichVu.KgHienThi(yeuCau.CanNang)} kg, hãy nhập tay kèm ghi chú.");
                    donGia = g.Gia;
                    thoiLuong = g.ThoiLuong;
                    ghiChu = null;
                }

                if (d.NhapTay && (c.DonGia != donGia || c.ThoiLuong != thoiLuong || c.GhiChu != ghiChu))
                    nhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.NhapTayGia,
                        $"{ten}: {QuyTacDichVu.TienHienThi(donGia)} đ, {thoiLuong} phút. Lý do: {ghiChu}"));
                c.DonGia = donGia;
                c.ThoiLuong = thoiLuong;
                c.GhiChu = ghiChu;
            }

            var tongCu = p.TongTien;
            var tongTien = p.ChiTiet.Sum(c => c.DonGia);
            var tongPhut = p.ChiTiet.Sum(c => c.ThoiLuong);
            if (tongTien > QuyTacDichVu.GiaToiDa) return KetQua.Loi("Tổng tiền vượt giới hạn cho phép.");
            if (tongTien != tongCu && !yeuCau.KhachDongY)
                return KetQua.Loi($"Tổng tiền đổi từ {QuyTacDichVu.TienHienThi(tongCu)} đ thành {QuyTacDichVu.TienHienThi(tongTien)} đ. "
                                  + "Hãy báo khách và tick \"khách đồng ý chi phí mới\".");

            // BR13: phiếu đặt lịch dùng lồng Đặt lịch trống; hết lồng Đặt lịch mới được mượn lồng Walk-in trống.
            var longDatLich = await PhieuService.DocLongTrongAsync(db, LoaiLong.DatLich);
            var longWalkIn = await PhieuService.DocLongTrongAsync(db, LoaiLong.WalkIn);
            var duocChon = longDatLich.Count > 0 ? longDatLich : longWalkIn;
            if (duocChon.Count == 0) return KetQua.Loi("Đã hết cả lồng Đặt lịch lẫn lồng Walk-in trống, chưa nhận được thú cưng.");
            var longMoi = duocChon.FirstOrDefault(x => x.MaLong == yeuCau.MaLong);
            if (longMoi is null)
                return KetQua.Loi(longDatLich.Count > 0
                    ? "Lồng đã chọn không còn trống (còn lồng Đặt lịch trống thì chưa dùng lồng Walk-in), hãy chọn lại."
                    : "Lồng đã chọn không còn trống, hãy chọn lại.");

            var canCu = p.CanNangLucLap;
            var groomerCu = p.Groomer?.HoTen;
            var daDoiGroomer = p.MaGroomer != groomer.MaNv;
            if (canCu != yeuCau.CanNang)
                nhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.SuaCanNang,
                    $"{QuyTacDichVu.KgHienThi(canCu)} → {QuyTacDichVu.KgHienThi(yeuCau.CanNang)} kg"));
            if (daDoiGroomer)
                nhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.DoiGroomer,
                    $"{groomerCu ?? "Chưa phân công"} → {groomer.HoTen}"));
            nhatKy.Insert(0, TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.NhanThuCung,
                $"Cân {QuyTacDichVu.KgHienThi(yeuCau.CanNang)} kg, lồng {longMoi.TenLong}, Groomer {groomer.HoTen}, "
                + $"tổng {QuyTacDichVu.TienHienThi(tongTien)} đ"
                + (tongTien != tongCu ? $" (trước {QuyTacDichVu.TienHienThi(tongCu)} đ, khách đồng ý)" : string.Empty) + "."));

            p.CanNangLucLap = yeuCau.CanNang;
            p.ThuCung!.CanNang = yeuCau.CanNang;
            p.MaGroomer = groomer.MaNv;
            p.MaLong = longMoi.MaLong;
            p.TongTien = tongTien;
            p.TongThoiGian = tongPhut;
            p.GioNhan = bayGio; // giờ hẹn gốc giữ nguyên
            p.TrangThai = TrangThaiPhieu.DaNhanThuCung;
            foreach (var k in nhatKy) p.NhatKy.Add(k);

            await db.SaveChangesAsync();
            await gd.CommitAsync();

            var tb = $"Đã nhận {p.ThuCung.Ten} ({QuyTacPhieu.MaHienThi(p.MaPhieu)}), lồng {longMoi.TenLong}, Groomer {groomer.HoTen}.";
            var canhBao = QuyTacPhieu.CanhBaoQuaTai(ca.Ca, bayGio, tongPhut, null);
            if (canhBao.Count > 0) tb += " Lưu ý: " + string.Join(" ", canhBao);
            return KetQua.Ok(tb);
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

    // ---------- Chuyển trạng thái ----------

    public async Task<KetQua> BatDauChamSocAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap) return KetQua.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu.Include(x => x.ThuCung).Include(x => x.Groomer)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            if (p.TrangThai != TrangThaiPhieu.DaNhanThuCung)
                return KetQua.Loi($"Phiếu đang ở trạng thái \"{p.TrangThai}\", chỉ bắt đầu chăm sóc phiếu Đã nhận thú cưng.");

            // BR18: đủ ảnh lúc nhận mới bắt đầu chăm sóc.
            var loiAnh = await KiemTraDuAnhAsync(db, p.MaPhieu, LoaiAnh.LucNhan, "bắt đầu chăm sóc");
            if (loiAnh is not null) return KetQua.Loi(loiAnh);

            // BR16: có Groomer và Groomer không có phiếu khác đang thực hiện.
            if (p.MaGroomer is null || p.Groomer is null)
                return KetQua.Loi("Phiếu chưa có Groomer. Bấm \"Phân công Groomer\" trước khi bắt đầu chăm sóc.");
            var dangLam = await db.PhieuDichVu.AsNoTracking()
                .Where(x => x.MaGroomer == p.MaGroomer && x.MaPhieu != p.MaPhieu && x.TrangThai == TrangThaiPhieu.DangThucHien)
                .Select(x => new { x.MaPhieu, x.ThuCung!.Ten })
                .FirstOrDefaultAsync();
            if (dangLam is not null)
                return KetQua.Loi($"{p.Groomer.HoTen} đang chăm sóc {dangLam.Ten} ({QuyTacPhieu.MaHienThi(dangLam.MaPhieu)}). "
                                  + "Hãy hoàn tất phiếu đó trước, hoặc đổi sang Groomer khác.");

            // BR14: Groomer phải đã vào ca (có lịch hôm nay đúng ca hiện tại).
            var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
            var (ca, loiCa) = await PhieuService.DocCaVaGroomerAsync(db, bayGio);
            if (ca is null) return KetQua.Loi($"Bây giờ ngoài giờ làm việc nên chưa bắt đầu chăm sóc được. {loiCa}");
            if (ca.Groomer.All(x => x.MaNv != p.MaGroomer))
                return KetQua.Loi($"{p.Groomer.HoTen} chưa vào ca ({ca.Ca.TenCa} hôm nay không có lịch của Groomer này). "
                                  + "Hãy chờ Groomer vào ca hoặc đổi sang Groomer khác.");

            // BR14: khách đến sớm chỉ được chăm sóc sớm khi không còn phiếu hẹn sớm hơn của Groomer đang chờ.
            if (bayGio < p.NgayGioHen)
            {
                var truoc = await db.PhieuDichVu.AsNoTracking()
                    .Where(x => x.MaGroomer == p.MaGroomer && x.MaPhieu != p.MaPhieu && x.NgayGioHen < p.NgayGioHen
                                && x.NgayGioHen >= bayGio.Date
                                && (x.TrangThai == TrangThaiPhieu.DaDatLich || x.TrangThai == TrangThaiPhieu.DaNhanThuCung))
                    .OrderBy(x => x.NgayGioHen)
                    .Select(x => new { x.MaPhieu, x.NgayGioHen })
                    .FirstOrDefaultAsync();
                if (truoc is not null)
                    return KetQua.Loi($"Khách đến sớm hơn giờ hẹn ({QuyTacPhieu.Gio(p.NgayGioHen)}) và {p.Groomer.HoTen} còn phiếu hẹn sớm hơn đang chờ "
                                      + $"({QuyTacPhieu.MaHienThi(truoc.MaPhieu)}, {QuyTacPhieu.Gio(truoc.NgayGioHen)}). "
                                      + "Thú cưng chờ trong lồng tới lượt, hoặc đổi sang Groomer khác.");
            }

            p.TrangThai = TrangThaiPhieu.DangThucHien;
            p.GioBatDau = bayGio;
            await db.SaveChangesAsync();
            await gd.CommitAsync();

            var xong = bayGio.AddMinutes(p.TongThoiGian);
            return KetQua.Ok($"{p.ThuCung!.Ten} bắt đầu chăm sóc lúc {QuyTacPhieu.Gio(bayGio)}, dự kiến xong {QuyTacPhieu.Gio(xong)}.");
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

    public async Task<KetQua> HoanTatChamSocAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap) return KetQua.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await db.PhieuDichVu.Include(x => x.ThuCung).FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            if (p.TrangThai != TrangThaiPhieu.DangThucHien)
                return KetQua.Loi($"Phiếu đang ở trạng thái \"{p.TrangThai}\", chỉ hoàn tất phiếu đang thực hiện chăm sóc.");

            var loiAnh = await KiemTraDuAnhAsync(db, p.MaPhieu, LoaiAnh.SauChamSoc, "hoàn tất chăm sóc");
            if (loiAnh is not null) return KetQua.Loi(loiAnh);

            p.TrangThai = TrangThaiPhieu.HoanTat;
            await db.SaveChangesAsync();
            return KetQua.Ok($"Đã hoàn tất chăm sóc {p.ThuCung!.Ten}. Thú cưng ở lại lồng chờ khách đón.");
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

    // ---------- Thanh toán, trả thú cưng ----------

    public async Task<KetQua<List<DongNhanDto>>> LayDichVuCuaPhieuAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap) return KetQua<List<DongNhanDto>>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var ds = await db.ChiTietPhieu.AsNoTracking()
                .Where(c => c.MaPhieu == maPhieu)
                .OrderBy(c => c.DichVu!.TenDv)
                .Select(c => new DongNhanDto(c.MaDv, c.DichVu!.TenDv, c.DonGia, c.ThoiLuong, c.GhiChu))
                .ToListAsync();
            return KetQua<List<DongNhanDto>>.Ok(ds);
        }
        catch (Exception)
        {
            return KetQua<List<DongNhanDto>>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> ThanhToanAsync(int maPhieu, string phuongThuc)
    {
        if (!_phien.DaDangNhap || _phien.NhanVienHienTai is null) return KetQua.Loi(LoiChuaDangNhap);
        if (phuongThuc is not (TrangThaiThanhToan.TienMat or TrangThaiThanhToan.ChuyenKhoan))
            return KetQua.Loi("Hãy chọn phương thức thanh toán: Tiền mặt hoặc Chuyển khoản.");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await db.PhieuDichVu.Include(x => x.ThuCung).FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            if (p.TtThanhToan == TrangThaiThanhToan.DaThanhToan) return KetQua.Loi("Phiếu này đã thanh toán rồi.");
            var dangOTiem = p.TrangThai is TrangThaiPhieu.DaNhanThuCung or TrangThaiPhieu.DangThucHien
                            || (p.TrangThai == TrangThaiPhieu.HoanTat && p.GioTra is null);
            if (!dangOTiem)
                return KetQua.Loi($"Phiếu đang ở trạng thái \"{p.TrangThai}\". Chỉ thanh toán phiếu đã nhận thú cưng và chưa trả.");

            p.TtThanhToan = TrangThaiThanhToan.DaThanhToan;
            p.PhuongThuc = phuongThuc;
            await db.SaveChangesAsync();
            return KetQua.Ok($"Đã thanh toán {QuyTacDichVu.TienHienThi(p.TongTien)} đ ({phuongThuc}) cho phiếu {QuyTacPhieu.MaHienThi(p.MaPhieu)} của {p.ThuCung!.Ten}.");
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

    public async Task<KetQua> TraThuCungAsync(int maPhieu)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await db.PhieuDichVu.Include(x => x.ThuCung).Include(x => x.Long)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            if (p.GioTra is not null) return KetQua.Loi("Thú cưng của phiếu này đã được trả rồi.");
            if (p.TrangThai != TrangThaiPhieu.HoanTat)
                return KetQua.Loi($"Phiếu đang ở trạng thái \"{p.TrangThai}\". Chỉ trả thú cưng khi đã Hoàn tất chăm sóc.");
            if (p.TtThanhToan != TrangThaiThanhToan.DaThanhToan)
                return KetQua.Loi("Phiếu chưa thanh toán. Khách thanh toán xong mới trả thú cưng được.");

            var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
            var tenLong = p.Long?.TenLong ?? "—";
            p.GioTra = bayGio;
            p.NhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.TraThuCung, $"Trả {p.ThuCung!.Ten}, trả lồng {tenLong}"));
            await db.SaveChangesAsync();
            return KetQua.Ok($"Đã trả {p.ThuCung.Ten} cho khách lúc {QuyTacPhieu.Gio(bayGio)}, lồng {tenLong} trống lại.");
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

    // ---------- Đổi lồng ----------

    public async Task<KetQua<List<LongTrongDto>>> LayLongDeDoiAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap) return KetQua<List<LongTrongDto>>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await db.PhieuDichVu.AsNoTracking().FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua<List<LongTrongDto>>.Loi(LoiKhongThayPhieu);
            return KetQua<List<LongTrongDto>>.Ok(await LongDoiDuocAsync(db, p.NguonTiepNhan));
        }
        catch (Exception)
        {
            return KetQua<List<LongTrongDto>>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> DoiLongAsync(int maPhieu, int maLongMoi)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu.Include(x => x.ThuCung).Include(x => x.Long)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            var dangGiu = p.TrangThai is TrangThaiPhieu.DaNhanThuCung or TrangThaiPhieu.DangThucHien
                          || (p.TrangThai == TrangThaiPhieu.HoanTat && p.GioTra is null);
            if (!dangGiu || p.MaLong is null) return KetQua.Loi("Phiếu này không đang giữ lồng nên không đổi lồng được.");

            var trong = await LongDoiDuocAsync(db, p.NguonTiepNhan);
            var moi = trong.FirstOrDefault(x => x.MaLong == maLongMoi);
            if (moi is null) return KetQua.Loi("Lồng đã chọn không còn trống hoặc không dùng được cho phiếu này, hãy chọn lại.");

            var cu = p.Long?.TenLong ?? "—";
            var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
            p.MaLong = moi.MaLong;
            p.NhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.DoiLong, $"{cu} → {moi.TenLong}"));
            await db.SaveChangesAsync();
            await gd.CommitAsync();
            return KetQua.Ok($"Đã chuyển {p.ThuCung!.Ten} từ lồng {cu} sang lồng {moi.TenLong}.");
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

    // ---------- Dời lịch, báo trễ ----------

    public async Task<KetQua<ThongTinDoiGioDto>> LayThongTinDoiGioAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap) return KetQua<ThongTinDoiGioDto>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await TruyVanPhieu(db).FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua<ThongTinDoiGioDto>.Loi(LoiKhongThayPhieu);
            if (p.TrangThai != TrangThaiPhieu.DaDatLich)
                return KetQua<ThongTinDoiGioDto>.Loi($"Phiếu đang ở trạng thái \"{p.TrangThai}\", chỉ dời lịch hoặc báo trễ cho phiếu Đã đặt lịch.");

            var dto = (await TaoDtoAsync(db, new List<PhieuDichVu> { p }))[0];
            return KetQua<ThongTinDoiGioDto>.Ok(new ThongTinDoiGioDto(dto, await DocCacCaAsync(db), await DocThongSoAsync(db, MaCauHinh.ThoiHanDoiLich)));
        }
        catch (Exception)
        {
            return KetQua<ThongTinDoiGioDto>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> DoiLichAsync(int maPhieu, DateTime gioHenMoi, bool doKhachBaoTre)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);

        var moi = QuyTacPhieu.CatGiay(gioHenMoi);
        var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
        if (moi <= bayGio) return KetQua.Loi("Giờ hẹn mới phải sau thời điểm hiện tại.");
        if (moi.Date > bayGio.Date.AddDays(QuyTacPhieu.SoNgayDatTruocToiDa))
            return KetQua.Loi($"Chỉ đặt lịch trước tối đa {QuyTacPhieu.SoNgayDatTruocToiDa} ngày.");
        if (moi.Minute % QuyTacPhieu.BuocGioHen != 0)
            return KetQua.Loi($"Giờ hẹn chọn theo mốc {QuyTacPhieu.BuocGioHen} phút.");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu.Include(x => x.ThuCung).Include(x => x.Groomer)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            if (p.TrangThai != TrangThaiPhieu.DaDatLich)
                return KetQua.Loi($"Phiếu đang ở trạng thái \"{p.TrangThai}\", chỉ dời lịch cho phiếu Đã đặt lịch.");
            if (moi == p.NgayGioHen) return KetQua.Loi("Giờ hẹn mới trùng giờ hẹn hiện tại.");

            // Thời hạn dời lịch (FR14). Dời sang ngày khác vì báo trễ làm giờ xong vượt giờ đóng cửa thì không áp dụng.
            if (!doKhachBaoTre)
            {
                var thoiHan = await DocThongSoAsync(db, MaCauHinh.ThoiHanDoiLich);
                if (p.NgayGioHen - bayGio < TimeSpan.FromHours(thoiHan))
                    return KetQua.Loi($"Phiếu hẹn {QuyTacPhieu.NgayGio(p.NgayGioHen)}, dời lịch phải trước giờ hẹn ít nhất {thoiHan} giờ. "
                                      + "Khách báo trễ thì dùng Báo trễ.");
            }

            var loiDong = await KiemTraGioXongAsync(db, moi, p.TongThoiGian);
            if (loiDong is not null) return KetQua.Loi(loiDong);

            // BR06: dời sang ngày thú cưng đã có phiếu khác thì không được.
            if (moi.Date != p.NgayGioHen.Date)
            {
                var trungNgay = await PhieuService.KiemTraTrungNgayAsync(db, p.MaThuCung, moi, p.MaPhieu);
                if (trungNgay is not null) return KetQua.Loi($"{p.ThuCung!.Ten} {trungNgay}");
            }

            var (ca, loiCa) = await PhieuService.DocCaVaGroomerAsync(db, moi);
            if (ca is null) return KetQua.Loi(loiCa!);

            var cu = p.NgayGioHen;
            var ghiChuGroomer = GanLaiGroomerTheoCa(p, nv.MaNv, bayGio, ca, cu);
            p.NgayGioHen = moi;
            p.NhatKy.Add(TaoNhatKy(nv.MaNv, bayGio,
                doKhachBaoTre ? HanhDongNhatKy.DoiDoKhachBaoTre : HanhDongNhatKy.DoiGioHen,
                $"{QuyTacPhieu.NgayGio(cu)} → {QuyTacPhieu.NgayGio(moi)}"));
            await db.SaveChangesAsync();
            await gd.CommitAsync();

            var tb = $"Đã dời lịch {p.ThuCung!.Ten} ({QuyTacPhieu.MaHienThi(p.MaPhieu)}) sang {QuyTacPhieu.NgayGio(moi)}.";
            return KetQua.Ok(tb + ghiChuGroomer);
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

    public async Task<KetQua> HuyPhieuAsync(int maPhieu, string lyDo)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);
        var loiLyDo = QuyTacPhieu.KiemTraLyDoHuy(lyDo);
        if (loiLyDo is not null) return KetQua.Loi(loiLyDo);
        lyDo = lyDo.Trim();

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu.Include(x => x.ThuCung).Include(x => x.Long)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            if (!QuyTacPhieu.CoTheHuy(p.TrangThai, p.TtThanhToan))
                return KetQua.Loi($"Phiếu đang ở trạng thái \"{p.TrangThai}\" ({p.TtThanhToan}). Chỉ huỷ phiếu Đã đặt lịch, "
                                  + "hoặc Đã nhận thú cưng mà chưa thanh toán.");

            var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
            var cu = p.TrangThai;
            var tenLong = p.Long?.TenLong;
            p.TrangThai = TrangThaiPhieu.DaHuy;
            p.LyDoHuy = lyDo;
            // Trạng thái Đã huỷ không còn giữ lồng nên lồng tự trống lại (BR13).
            p.NhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.HuyPhieu,
                $"{cu} → {TrangThaiPhieu.DaHuy}. Lý do: {lyDo}" + (tenLong is null ? string.Empty : $" (trả lồng {tenLong})")));
            await db.SaveChangesAsync();
            await gd.CommitAsync();

            return KetQua.Ok($"Đã huỷ phiếu {QuyTacPhieu.MaHienThi(p.MaPhieu)} của {p.ThuCung!.Ten}"
                             + (tenLong is null ? "." : $", lồng {tenLong} đã trống."));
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

    public async Task<KetQua> XoaPhieuAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap || _phien.NhanVienHienTai is null) return KetQua.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu
                .Include(x => x.ThuCung)
                .Include(x => x.ChiTiet)
                .Include(x => x.NhatKy)
                .Include(x => x.HinhAnh)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            if (!QuyTacPhieu.CoTheXoa(p.TrangThai, p.TtThanhToan))
                return KetQua.Loi($"Phiếu đang ở trạng thái \"{p.TrangThai}\" ({p.TtThanhToan}). Chỉ xoá phiếu chưa nhận thú cưng "
                                  + "(Đã đặt lịch, Đã huỷ, Không đến) và chưa thanh toán.");

            var ma = QuyTacPhieu.MaHienThi(p.MaPhieu);
            var ten = p.ThuCung?.Ten ?? "thú cưng";
            var hen = QuyTacPhieu.NgayGio(p.NgayGioHen);

            // Xoá bảng con trước (không phụ thuộc ON DELETE CASCADE của CSDL).
            var thuMucAnh = await AnhService.DocThuMucAnhAsync(db);
            var tepAnh = p.HinhAnh.Select(a => Path.Combine(thuMucAnh, a.DuongDan)).ToList();
            db.HinhAnhPhieu.RemoveRange(p.HinhAnh);
            db.NhatKyPhieu.RemoveRange(p.NhatKy);
            db.ChiTietPhieu.RemoveRange(p.ChiTiet);
            db.PhieuDichVu.Remove(p);
            await db.SaveChangesAsync();
            await gd.CommitAsync();
            foreach (var t in tepAnh) XuLyAnh.XoaTepAnToan(t);

            return KetQua.Ok($"Đã xoá phiếu {ma} của {ten} (hẹn {hen}).");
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

    public async Task<KetQua> BaoTreAsync(int maPhieu, int phutTre)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);
        if (phutTre <= 0 || phutTre % QuyTacPhieu.BuocGioHen != 0 || phutTre > QuyTacPhieu.PhutBaoTreToiDa)
            return KetQua.Loi($"Số phút báo trễ chọn theo bội số {QuyTacPhieu.BuocGioHen}, tối đa {QuyTacPhieu.PhutBaoTreToiDa} phút.");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu.Include(x => x.ThuCung).Include(x => x.Groomer).Include(x => x.NhatKy)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            if (p.TrangThai != TrangThaiPhieu.DaDatLich)
                return KetQua.Loi($"Phiếu đang ở trạng thái \"{p.TrangThai}\", chỉ báo trễ cho phiếu Đã đặt lịch.");
            if (p.NhatKy.Any(x => x.HanhDong == HanhDongNhatKy.DoiDoKhachBaoTre))
                return KetQua.Loi("Phiếu này đã báo trễ một lần, mỗi phiếu chỉ báo trễ một lần.");

            var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
            var cu = p.NgayGioHen;
            var moi = cu.AddMinutes(phutTre);
            if (moi <= bayGio) return KetQua.Loi($"Giờ hẹn mới {QuyTacPhieu.Gio(moi)} đã qua, hãy chọn số phút trễ lớn hơn.");

            var loiDong = await KiemTraGioXongAsync(db, moi, p.TongThoiGian);
            if (loiDong is not null)
                return KetQua.Loi(loiDong + " Hỏi khách dời sang ngày khác, nếu không dời thì huỷ phiếu (không tính Không đến).");

            var (ca, loiCa) = await PhieuService.DocCaVaGroomerAsync(db, moi);
            if (ca is null) return KetQua.Loi(loiCa!);

            var ghiChuGroomer = GanLaiGroomerTheoCa(p, nv.MaNv, bayGio, ca, cu);
            p.NgayGioHen = moi;
            p.NhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.DoiDoKhachBaoTre,
                $"{QuyTacPhieu.NgayGio(cu)} → {QuyTacPhieu.NgayGio(moi)} (trễ {phutTre} phút)"));
            await db.SaveChangesAsync();
            await gd.CommitAsync();

            return KetQua.Ok($"{p.ThuCung!.Ten} ({QuyTacPhieu.MaHienThi(p.MaPhieu)}) báo trễ {phutTre} phút, "
                             + $"giờ hẹn sửa thành {QuyTacPhieu.NgayGio(moi)}." + ghiChuGroomer);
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

    /// <summary>
    /// Sau khi giờ hẹn đổi: Groomer của phiếu không có lịch đúng ca mới thì bỏ phân công (ghi nhật ký, phân công lại sau);
    /// còn lịch thì thêm cảnh báo quá tải (BR11) vào thông báo. Phút Groomer đã nhận không tính lại chính phiếu này.
    /// </summary>
    private static string GanLaiGroomerTheoCa(
        PhieuDichVu p, int maNv, DateTime bayGio, CaCuaGioHenDto ca, DateTime gioCu)
    {
        if (p.MaGroomer is null) return string.Empty;

        var groomer = ca.Groomer.FirstOrDefault(x => x.MaNv == p.MaGroomer);
        if (groomer is null)
        {
            var ten = p.Groomer?.HoTen ?? "Groomer";
            p.NhatKy.Add(TaoNhatKy(maNv, bayGio, HanhDongNhatKy.DoiGroomer, $"{ten} → Chưa phân công"));
            p.MaGroomer = null;
            return $" {ten} không có lịch {ca.Ca.TenCa} ngày {ca.GioHen:dd/MM/yyyy} nên phiếu chuyển về Chưa phân công, hãy phân công lại.";
        }

        // Phiếu này đã được tính vào phút của Groomer nếu giờ cũ nằm trong cùng ca, cùng ngày.
        var dauCa = ca.GioHen.Date + ca.Ca.GioBatDau;
        var cuoiCa = ca.GioHen.Date + ca.Ca.GioKetThuc;
        var daTinh = gioCu >= dauCa && gioCu < cuoiCa;
        var phut = daTinh ? Math.Max(0, groomer.PhutDaNhan - p.TongThoiGian) : groomer.PhutDaNhan;
        var canhBao = QuyTacPhieu.CanhBaoQuaTai(ca.Ca, ca.GioHen, p.TongThoiGian, groomer with { PhutDaNhan = phut });
        return canhBao.Count > 0 ? " Lưu ý: " + string.Join(" ", canhBao) : string.Empty;
    }

    /// <summary>
    /// Lỗi nếu giờ xong dự kiến vượt giờ đóng cửa cộng mức cho phép lố của ca muộn nhất (cùng quy tắc với báo trễ, BR14).
    /// </summary>
    private static async Task<string?> KiemTraGioXongAsync(SpaDbContext db, DateTime gioHen, int tongThoiGian)
    {
        var cacCa = await DocCacCaAsync(db);
        var gioLo = QuyTacPhieu.GioXongToiDa(cacCa);
        if (gioLo is null) return "Chưa có ca làm việc nào đang sử dụng.";
        var xong = gioHen.AddMinutes(tongThoiGian);
        var gioiHan = gioHen.Date + gioLo.Value;
        return xong > gioiHan
            ? $"Giờ xong dự kiến {QuyTacPhieu.Gio(xong)} vượt giờ đóng cửa cộng mức cho phép ({QuyTacPhieu.Gio(gioiHan)})."
            : null;
    }

    private static async Task<List<CaLamViecDto>> DocCacCaAsync(SpaDbContext db) =>
        (await db.CaLamViec.AsNoTracking().Where(x => x.DangSuDung).ToListAsync())
            .Select(x => new CaLamViecDto(x.MaCa, x.TenCa, x.GioBatDau, x.GioKetThuc, x.PhutVuotChoPhep,
                x.SoLeTan, x.SoGroomer, x.DangSuDung))
            .ToList();

    /// <summary>Giá trị số của một thông số trong bảng CauHinh; chưa có dòng cấu hình thì dùng mặc định.</summary>
    private static async Task<int> DocThongSoAsync(SpaDbContext db, string ma)
    {
        var gt = await db.CauHinh.AsNoTracking().Where(x => x.MaCauHinh == ma).Select(x => x.GiaTri).FirstOrDefaultAsync();
        return int.TryParse(gt, out var so) && so >= 0 ? so : QuyTacCauHinh.TimThongSo(ma)!.MacDinh;
    }

    // ---------- Không đến ----------

    /// <summary>Phiếu Đã đặt lịch đã quá giờ hẹn từ "thời gian chờ" phút trở lên (BR12).</summary>
    private static async Task<IQueryable<PhieuDichVu>> TruyVanQuaHenAsync(SpaDbContext db)
    {
        var han = DateTime.Now.AddMinutes(-await DocThongSoAsync(db, MaCauHinh.ThoiGianChoKhongDen));
        return db.PhieuDichVu.Include(p => p.ThuCung).ThenInclude(t => t!.KhachHang)
            .Where(p => p.TrangThai == TrangThaiPhieu.DaDatLich && p.NgayGioHen <= han)
            .OrderBy(p => p.NgayGioHen);
    }

    private static string MoTaQuaHen(PhieuDichVu p) =>
        $"{QuyTacPhieu.MaHienThi(p.MaPhieu)} {p.ThuCung!.Ten} ({p.ThuCung.KhachHang!.HoTen}, hẹn {QuyTacPhieu.NgayGio(p.NgayGioHen)})";

    public async Task<KetQua<List<string>>> LayQuaHenAsync()
    {
        if (!_phien.DaDangNhap) return KetQua<List<string>>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var ds = await (await TruyVanQuaHenAsync(db)).AsNoTracking().ToListAsync();
            return KetQua<List<string>>.Ok(ds.Select(MoTaQuaHen).ToList());
        }
        catch (Exception)
        {
            return KetQua<List<string>>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<List<string>>> TuChuyenKhongDenAsync()
    {
        if (!_phien.DaDangNhap) return KetQua<List<string>>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var ds = await (await TruyVanQuaHenAsync(db)).ToListAsync();
            foreach (var p in ds)
            {
                p.TrangThai = TrangThaiPhieu.KhongDen;
                p.NhatKy.Add(TaoNhatKy(null, DateTime.Now, HanhDongNhatKy.KhongDen,
                    $"Hệ thống tự chuyển: quá giờ hẹn {QuyTacPhieu.NgayGio(p.NgayGioHen)} mà chưa nhận thú cưng."));
            }
            await db.SaveChangesAsync();
            await gd.CommitAsync();
            return KetQua<List<string>>.Ok(ds.Select(MoTaQuaHen).ToList());
        }
        catch (DbUpdateException)
        {
            return KetQua<List<string>>.Loi(LoiLuu);
        }
        catch (Exception)
        {
            return KetQua<List<string>>.Loi(LoiKetNoi);
        }
    }

    // ---------- Lịch sử ----------

    public async Task<KetQua<List<PhieuTheoDoiDto>>> LayLichSuAsync(DateTime tuNgay, DateTime denNgay, string? trangThai)
    {
        if (!_phien.DaDangNhap) return KetQua<List<PhieuTheoDoiDto>>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var tu = tuNgay.Date;
            var den = denNgay.Date.AddDays(1);
            var ds = await TruyVanPhieu(db)
                .Where(p => p.NgayGioHen >= tu && p.NgayGioHen < den && (trangThai == null || p.TrangThai == trangThai))
                .OrderByDescending(p => p.NgayGioHen).ThenByDescending(p => p.MaPhieu)
                .ToListAsync();
            return KetQua<List<PhieuTheoDoiDto>>.Ok(await TaoDtoAsync(db, ds));
        }
        catch (Exception)
        {
            return KetQua<List<PhieuTheoDoiDto>>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua<List<NhatKyDto>>> LayNhatKyAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap) return KetQua<List<NhatKyDto>>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            return KetQua<List<NhatKyDto>>.Ok(await db.NhatKyPhieu.AsNoTracking()
                .Where(n => n.MaPhieu == maPhieu)
                .OrderByDescending(n => n.ThoiDiem).ThenByDescending(n => n.MaLog)
                .Select(n => new NhatKyDto(n.ThoiDiem, n.HanhDong, n.NoiDung, n.NhanVien == null ? "Hệ thống" : n.NhanVien.HoTen))
                .ToListAsync());
        }
        catch (Exception)
        {
            return KetQua<List<NhatKyDto>>.Loi(LoiKetNoi);
        }
    }

    // ---------- Sửa phiếu ----------

    private static string? KiemTraDuocSua(PhieuDichVu p) => QuyTacPhieu.CoTheSua(p.TrangThai, p.TtThanhToan)
        ? null
        : $"Phiếu đang ở trạng thái \"{p.TrangThai}\" ({p.TtThanhToan}). Chỉ sửa phiếu Đã đặt lịch hoặc Đã nhận thú cưng, chưa thanh toán.";

    /// <summary>
    /// Giá của một dịch vụ khi sửa phiếu (BR08): dòng đã có trong phiếu mà cân nặng không đổi thì giữ giá lúc lập,
    /// còn lại tra bảng giá theo cân nặng. Gia = null là phải nhập tay.
    /// </summary>
    private static GiaTraCuu GiaKhiSua(PhieuDichVu p, DichVu dv, decimal canNang)
    {
        var g = QuyTacDichVu.TimDongGia(dv.BangGia, p.ThuCung!.Loai, canNang);
        var cu = canNang == p.CanNangLucLap ? p.ChiTiet.FirstOrDefault(c => c.MaDv == dv.MaDv && c.GhiChu == null) : null;
        return new GiaTraCuu(dv.MaDv, dv.TenDv, g?.CanNangTu, g?.CanNangDen, cu?.DonGia ?? g?.Gia, cu?.ThoiLuong ?? g?.ThoiLuong);
    }

    /// <summary>Dịch vụ chọn được khi sửa: đang cung cấp, cộng dịch vụ đã ngừng nhưng có sẵn trong phiếu.</summary>
    private static async Task<List<DichVu>> DocDichVuKhiSuaAsync(SpaDbContext db, PhieuDichVu p)
    {
        var loai = p.ThuCung!.Loai;
        var dangCo = p.ChiTiet.Select(c => c.MaDv).ToList();
        return await db.DichVu.AsNoTracking()
            .Where(x => x.TrangThai == TrangThaiDichVu.DangCungCap || dangCo.Contains(x.MaDv))
            .OrderBy(x => x.MaDv)
            .Include(x => x.BangGia.Where(g => g.Loai == loai))
            .ToListAsync();
    }

    public async Task<KetQua<ThongTinSuaDto>> LayThongTinSuaAsync(int maPhieu, decimal? canNang)
    {
        if (!_phien.DaDangNhap) return KetQua<ThongTinSuaDto>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await db.PhieuDichVu.AsNoTracking().Include(x => x.ThuCung).Include(x => x.ChiTiet).ThenInclude(c => c.DichVu)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua<ThongTinSuaDto>.Loi(LoiKhongThayPhieu);
            var loi = KiemTraDuocSua(p);
            if (loi is not null) return KetQua<ThongTinSuaDto>.Loi(loi);

            var kg = canNang ?? p.CanNangLucLap;
            var gia = (await DocDichVuKhiSuaAsync(db, p)).Select(dv => GiaKhiSua(p, dv, kg)).ToList();
            var dong = p.ChiTiet.Select(c => new DongNhanDto(c.MaDv, c.DichVu!.TenDv, c.DonGia, c.ThoiLuong, c.GhiChu)).ToList();
            return KetQua<ThongTinSuaDto>.Ok(new ThongTinSuaDto(kg, gia, dong));
        }
        catch (Exception)
        {
            return KetQua<ThongTinSuaDto>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> SuaPhieuAsync(int maPhieu, decimal canNang, IReadOnlyList<DongDichVuNhap> cacDong)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);

        var loiCan = QuyTacKhachHang.KiemTraCanNang(canNang);
        if (loiCan is not null) return KetQua.Loi(loiCan);
        if (cacDong.Count == 0) return KetQua.Loi("Chọn ít nhất một dịch vụ.");
        if (cacDong.Select(d => d.MaDv).Distinct().Count() != cacDong.Count)
            return KetQua.Loi("Một dịch vụ chỉ chọn một lần trong phiếu.");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu.Include(x => x.ThuCung).Include(x => x.ChiTiet).ThenInclude(c => c.DichVu)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);
            var loi = KiemTraDuocSua(p);
            if (loi is not null) return KetQua.Loi(loi);

            var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
            var cacDv = (await DocDichVuKhiSuaAsync(db, p)).ToDictionary(x => x.MaDv);
            var moi = new List<ChiTietPhieu>();
            foreach (var d in cacDong)
            {
                if (!cacDv.TryGetValue(d.MaDv, out var dv)) return KetQua.Loi("Có dịch vụ vừa ngừng cung cấp, hãy mở lại form sửa.");
                var g = GiaKhiSua(p, dv, canNang);
                if (d.NhapTay)
                {
                    if (g.CoGia) return KetQua.Loi($"{dv.TenDv} đã có giá cho cân nặng này, không nhập tay được.");
                    var l = QuyTacPhieu.KiemTraNhapTay(d.DonGia, d.ThoiLuong, d.GhiChu);
                    if (l is not null) return KetQua.Loi($"{dv.TenDv}: {l}");
                    moi.Add(new ChiTietPhieu
                    {
                        MaDv = d.MaDv, DonGia = d.DonGia!.Value, ThoiLuong = d.ThoiLuong!.Value, GhiChu = d.GhiChu!.Trim(),
                    });
                }
                else
                {
                    if (!g.CoGia) return KetQua.Loi($"{dv.TenDv} chưa có giá cho cân nặng này, hãy nhập tay kèm ghi chú.");
                    moi.Add(new ChiTietPhieu { MaDv = d.MaDv, DonGia = g.Gia!.Value, ThoiLuong = g.ThoiLuong!.Value });
                }
            }

            var tongTien = moi.Sum(c => c.DonGia);
            var tongPhut = moi.Sum(c => c.ThoiLuong);
            if (tongTien > QuyTacDichVu.GiaToiDa) return KetQua.Loi("Tổng tiền vượt giới hạn cho phép.");

            // Nhật ký giữ giá trị cũ và mới (BR15).
            string MoTa(IEnumerable<ChiTietPhieu> ds, decimal tien, int phut) =>
                string.Join(", ", ds.OrderBy(c => c.MaDv).Select(c => cacDv[c.MaDv].TenDv))
                + $" ({QuyTacDichVu.TienHienThi(tien)} đ, {phut} phút)";
            var khac = p.ChiTiet.Count != moi.Count
                       || moi.Any(m => !p.ChiTiet.Any(c => (c.MaDv, c.DonGia, c.ThoiLuong, c.GhiChu) == (m.MaDv, m.DonGia, m.ThoiLuong, m.GhiChu)));
            var canCu = p.CanNangLucLap;
            if (!khac && canCu == canNang) return KetQua.Loi("Chưa có gì thay đổi.");

            if (canCu != canNang)
                p.NhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.SuaCanNang,
                    $"{QuyTacDichVu.KgHienThi(canCu)} → {QuyTacDichVu.KgHienThi(canNang)} kg"));
            if (khac)
                p.NhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.DoiDichVu,
                    $"{MoTa(p.ChiTiet, p.TongTien, p.TongThoiGian)} → {MoTa(moi, tongTien, tongPhut)}"));
            foreach (var m in moi.Where(m => m.GhiChu is not null
                                             && !p.ChiTiet.Any(c => (c.MaDv, c.DonGia, c.ThoiLuong, c.GhiChu) == (m.MaDv, m.DonGia, m.ThoiLuong, m.GhiChu))))
                p.NhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.NhapTayGia,
                    $"{cacDv[m.MaDv].TenDv}: {QuyTacDichVu.TienHienThi(m.DonGia)} đ, {m.ThoiLuong} phút. Lý do: {m.GhiChu}"));

            // BR11: cảnh báo quá tải, tính phần phút của Groomer không gồm phiếu đang sửa.
            var moc = p.TrangThai == TrangThaiPhieu.DaDatLich ? p.NgayGioHen : p.GioNhan ?? p.NgayGioHen;
            var (ca, _) = await PhieuService.DocCaVaGroomerAsync(db, moc);
            var canhBao = new List<string>();
            if (ca is not null)
            {
                var groomer = ca.Groomer.FirstOrDefault(x => x.MaNv == p.MaGroomer);
                var trongCa = p.NgayGioHen >= moc.Date + ca.Ca.GioBatDau && p.NgayGioHen < moc.Date + ca.Ca.GioKetThuc;
                if (groomer is not null && trongCa) groomer = groomer with { PhutDaNhan = groomer.PhutDaNhan - p.TongThoiGian };
                canhBao = QuyTacPhieu.CanhBaoQuaTai(ca.Ca, moc, tongPhut, groomer);
            }

            foreach (var c in p.ChiTiet.Where(c => moi.All(m => m.MaDv != c.MaDv)).ToList()) db.ChiTietPhieu.Remove(c);
            foreach (var m in moi)
            {
                var c = p.ChiTiet.FirstOrDefault(x => x.MaDv == m.MaDv);
                if (c is null) p.ChiTiet.Add(m);
                else (c.DonGia, c.ThoiLuong, c.GhiChu) = (m.DonGia, m.ThoiLuong, m.GhiChu);
            }
            p.TongTien = tongTien;
            p.TongThoiGian = tongPhut;
            if (canCu != canNang) p.CanNangLucLap = p.ThuCung!.CanNang = canNang;

            await db.SaveChangesAsync();
            await gd.CommitAsync();

            var tb = $"Đã sửa phiếu {QuyTacPhieu.MaHienThi(p.MaPhieu)} của {p.ThuCung!.Ten}: "
                     + $"tổng {QuyTacDichVu.TienHienThi(tongTien)} đ, {tongPhut} phút.";
            if (canhBao.Count > 0) tb += " Lưu ý: " + string.Join(" ", canhBao);
            return KetQua.Ok(tb);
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

    // ---------- Phân công Groomer ----------

    public async Task<KetQua<CaCuaGioHenDto>> LayGroomerDePhanCongAsync(int maPhieu)
    {
        if (!_phien.DaDangNhap) return KetQua<CaCuaGioHenDto>.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var p = await db.PhieuDichVu.AsNoTracking().FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua<CaCuaGioHenDto>.Loi(LoiKhongThayPhieu);
            var (ca, loi) = await DocCaPhanCongAsync(db, p);
            return ca is null ? KetQua<CaCuaGioHenDto>.Loi(loi!) : KetQua<CaCuaGioHenDto>.Ok(ca);
        }
        catch (Exception)
        {
            return KetQua<CaCuaGioHenDto>.Loi(LoiKetNoi);
        }
    }

    public async Task<KetQua> PhanCongGroomerAsync(int maPhieu, int maGroomer)
    {
        var nv = _phien.NhanVienHienTai;
        if (!_phien.DaDangNhap || nv is null) return KetQua.Loi(LoiChuaDangNhap);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var gd = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var p = await db.PhieuDichVu.Include(x => x.ThuCung).Include(x => x.Groomer)
                .FirstOrDefaultAsync(x => x.MaPhieu == maPhieu);
            if (p is null) return KetQua.Loi(LoiKhongThayPhieu);

            // BR10: Groomer có lịch đúng ngày, đúng ca.
            var (ca, loiCa) = await DocCaPhanCongAsync(db, p);
            if (ca is null) return KetQua.Loi(loiCa!);
            var groomer = ca.Groomer.FirstOrDefault(x => x.MaNv == maGroomer);
            if (groomer is null) return KetQua.Loi($"Groomer đã chọn không có lịch {ca.Ca.TenCa}, hãy chọn lại.");
            if (p.MaGroomer == groomer.MaNv) return KetQua.Loi($"{groomer.HoTen} đã là Groomer của phiếu này.");

            var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
            var cu = p.Groomer?.HoTen ?? "Chưa phân công";
            p.MaGroomer = groomer.MaNv;
            p.NhatKy.Add(TaoNhatKy(nv.MaNv, bayGio, HanhDongNhatKy.DoiGroomer, $"{cu} → {groomer.HoTen}"));
            await db.SaveChangesAsync();
            await gd.CommitAsync();

            var tb = $"Đã phân công {groomer.HoTen} cho {p.ThuCung!.Ten} ({QuyTacPhieu.MaHienThi(p.MaPhieu)}).";
            var moc = p.TrangThai == TrangThaiPhieu.DaDatLich ? p.NgayGioHen : p.GioNhan ?? bayGio;
            var canhBao = QuyTacPhieu.CanhBaoQuaTai(ca.Ca, moc, p.TongThoiGian, groomer);
            if (canhBao.Count > 0) tb += " Lưu ý: " + string.Join(" ", canhBao);
            return KetQua.Ok(tb);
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

    /// <summary>Ca dùng để phân công: Đã đặt lịch theo ca của giờ hẹn; Đã nhận thú cưng theo ca đang diễn ra (như lúc nhận).</summary>
    private static async Task<(CaCuaGioHenDto? KetQua, string? Loi)> DocCaPhanCongAsync(SpaDbContext db, PhieuDichVu p)
    {
        (CaCuaGioHenDto? ca, string? loi) kq = p.TrangThai switch
        {
            TrangThaiPhieu.DaDatLich => await PhieuService.DocCaVaGroomerAsync(db, p.NgayGioHen),
            TrangThaiPhieu.DaNhanThuCung => await DocCaNhanAsync(db, p),
            _ => (null, $"Phiếu đang ở trạng thái \"{p.TrangThai}\", chỉ phân công Groomer cho phiếu Đã đặt lịch hoặc Đã nhận thú cưng."),
        };
        if (kq.ca is null) return kq;
        if (kq.ca.Groomer.Count == 0) return (null, $"{kq.ca.Ca.TenCa} chưa có Groomer trong lịch làm việc, chưa phân công được.");
        return kq;
    }

    // ---------- Hàm phụ ----------

    /// <summary>Phiếu phải có ít nhất "số ảnh tối thiểu" ảnh của loại này (BR18); trả lỗi bằng chữ nếu thiếu.</summary>
    private static async Task<string?> KiemTraDuAnhAsync(SpaDbContext db, int maPhieu, string loaiAnh, string viec)
    {
        var (toiThieu, _) = await AnhService.DocGioiHanAsync(db);
        if (toiThieu == 0) return null;
        var co = await db.HinhAnhPhieu.CountAsync(a => a.MaPhieu == maPhieu && a.LoaiAnh == loaiAnh);
        return co >= toiThieu
            ? null
            : $"Cần ít nhất {toiThieu} ảnh {loaiAnh.ToLowerInvariant()} mới {viec} được (phiếu đang có {co} ảnh).";
    }

    private static IQueryable<PhieuDichVu> TruyVanPhieu(SpaDbContext db) =>
        db.PhieuDichVu.AsNoTracking()
            .Include(p => p.ThuCung).ThenInclude(t => t!.KhachHang)
            .Include(p => p.Groomer)
            .Include(p => p.Long);

    private static NhatKyPhieu TaoNhatKy(int? maNv, DateTime luc, string hanhDong, string noiDung) => new()
    {
        MaNv = maNv,
        ThoiDiem = luc,
        HanhDong = hanhDong,
        NoiDung = noiDung.Length > 500 ? noiDung[..500] : noiDung,
    };

    /// <summary>Phiếu Đã đặt lịch, đến đúng ngày hẹn mới nhận được; trả lỗi bằng chữ nếu chưa được.</summary>
    private static string? KiemTraDuocNhan(PhieuDichVu p)
    {
        if (p.TrangThai != TrangThaiPhieu.DaDatLich)
            return $"Phiếu đang ở trạng thái \"{p.TrangThai}\", chỉ nhận thú cưng của phiếu Đã đặt lịch.";
        if (p.NgayGioHen.Date != DateTime.Today)
            return $"Phiếu hẹn ngày {p.NgayGioHen:dd/MM/yyyy}, chỉ nhận thú cưng đúng ngày hẹn. "
                   + "Cần đổi ngày thì bấm Dời lịch.";
        return null;
    }

    /// <summary>
    /// Ca và Groomer dùng khi nhận (BR10): ca đang diễn ra bây giờ; nếu bây giờ ngoài mọi ca (đến sớm trước giờ mở cửa)
    /// thì dùng ca của giờ hẹn trong hôm nay.
    /// </summary>
    private static async Task<(CaCuaGioHenDto? KetQua, string? Loi)> DocCaNhanAsync(SpaDbContext db, PhieuDichVu p)
    {
        var bayGio = QuyTacPhieu.CatGiay(DateTime.Now);
        var (ca, loi) = await PhieuService.DocCaVaGroomerAsync(db, bayGio);
        if (ca is not null) return (ca, null);

        var theoGioHen = bayGio.Date + p.NgayGioHen.TimeOfDay;
        var (ca2, loi2) = await PhieuService.DocCaVaGroomerAsync(db, theoGioHen);
        return ca2 is not null ? (ca2, null) : (null, loi ?? loi2);
    }

    /// <summary>Lồng trống đổi sang được: Walk-in chỉ lồng Walk-in; đặt lịch lồng Đặt lịch trước rồi Walk-in (BR13).</summary>
    private static async Task<List<LongTrongDto>> LongDoiDuocAsync(SpaDbContext db, string nguonTiepNhan)
    {
        var walkIn = await PhieuService.DocLongTrongAsync(db, LoaiLong.WalkIn);
        if (nguonTiepNhan == NguonTiepNhan.WalkIn) return walkIn;
        var datLich = await PhieuService.DocLongTrongAsync(db, LoaiLong.DatLich);
        return datLich.Concat(walkIn).ToList();
    }

    /// <summary>Dựng DTO cho các phiếu đã Include ThuCung (kèm KhachHang), Groomer, Long. AnhService cũng dùng.</summary>
    internal static async Task<List<PhieuTheoDoiDto>> TaoDtoAsync(SpaDbContext db, List<PhieuDichVu> ds)
    {
        // Các phiếu cùng Groomer để tính lúc Groomer rảnh (BR14).
        var cacGroomer = ds.Where(p => p.MaGroomer != null).Select(p => p.MaGroomer!.Value).Distinct().ToList();
        var chuaXong = new[] { TrangThaiPhieu.DaDatLich, TrangThaiPhieu.DaNhanThuCung, TrangThaiPhieu.DangThucHien };
        var lienQuan = cacGroomer.Count == 0
            ? new List<PhieuDichVu>()
            : await db.PhieuDichVu.AsNoTracking()
                .Where(p => p.MaGroomer != null && cacGroomer.Contains(p.MaGroomer.Value) && chuaXong.Contains(p.TrangThai))
                .ToListAsync();

        var maPhieu = ds.Select(p => p.MaPhieu).ToList();
        var daBaoTre = maPhieu.Count == 0
            ? new HashSet<int>()
            : (await db.NhatKyPhieu.AsNoTracking()
                .Where(n => maPhieu.Contains(n.MaPhieu) && n.HanhDong == HanhDongNhatKy.DoiDoKhachBaoTre)
                .Select(n => n.MaPhieu).Distinct().ToListAsync()).ToHashSet();

        // Số ảnh mỗi loại của từng phiếu, ảnh đại diện thú cưng (FR15, BR18).
        var soAnh = maPhieu.Count == 0
            ? new Dictionary<(int, string), int>()
            : (await db.HinhAnhPhieu.AsNoTracking()
                .Where(a => maPhieu.Contains(a.MaPhieu))
                .GroupBy(a => new { a.MaPhieu, a.LoaiAnh })
                .Select(g => new { g.Key.MaPhieu, g.Key.LoaiAnh, So = g.Count() })
                .ToListAsync()).ToDictionary(x => (x.MaPhieu, x.LoaiAnh), x => x.So);
        var thuMuc = await AnhService.DocThuMucAnhAsync(db);
        var (toiThieu, _) = await AnhService.DocGioiHanAsync(db);

        return ds.Select(p => new PhieuTheoDoiDto(
            p.MaPhieu, p.MaThuCung, p.ThuCung!.Ten, p.ThuCung.Loai,
            p.ThuCung.KhachHang?.HoTen ?? string.Empty, p.ThuCung.KhachHang?.Sdt ?? string.Empty,
            p.TrangThai, p.NguonTiepNhan, p.NgayGioHen, p.GioNhan, p.GioBatDau, p.GioTra,
            p.MaLong, p.Long?.TenLong, p.MaGroomer, p.Groomer?.HoTen,
            p.TongTien, p.TongThoiGian, p.TtThanhToan, GioXongDuKien(p, lienQuan), p.LyDoHuy,
            daBaoTre.Contains(p.MaPhieu), p.PhuongThuc,
            AnhService.DuongDanDayDu(thuMuc, p.ThuCung.AnhDaiDien),
            soAnh.GetValueOrDefault((p.MaPhieu, LoaiAnh.LucNhan)),
            soAnh.GetValueOrDefault((p.MaPhieu, LoaiAnh.SauChamSoc)),
            toiThieu)).ToList();
    }

    /// <summary>
    /// Giờ kết thúc dự kiến (BR14): chưa nhận = giờ hẹn + tổng thời lượng; đã nhận chưa bắt đầu = mốc muộn hơn giữa giờ nhận và
    /// lúc Groomer rảnh + tổng thời lượng; đang thực hiện = giờ bắt đầu + tổng thời lượng. Trạng thái khác thì không có.
    /// Lúc Groomer rảnh là mốc xong của phiếu đang thực hiện và các phiếu hẹn sớm hơn đã nhận đang chờ (ước tính).
    /// </summary>
    private static DateTime? GioXongDuKien(PhieuDichVu p, IReadOnlyList<PhieuDichVu> lienQuan)
    {
        var tong = TimeSpan.FromMinutes(p.TongThoiGian);
        switch (p.TrangThai)
        {
            case TrangThaiPhieu.DaDatLich:
                return p.NgayGioHen + tong;
            case TrangThaiPhieu.DangThucHien:
                return (p.GioBatDau ?? p.GioNhan ?? p.NgayGioHen) + tong;
            case TrangThaiPhieu.DaNhanThuCung:
                var rai = p.GioNhan ?? p.NgayGioHen;
                foreach (var q in lienQuan.Where(x => x.MaGroomer == p.MaGroomer && x.MaPhieu != p.MaPhieu))
                {
                    DateTime? xong = null;
                    if (q.TrangThai == TrangThaiPhieu.DangThucHien)
                        xong = (q.GioBatDau ?? q.GioNhan ?? q.NgayGioHen) + TimeSpan.FromMinutes(q.TongThoiGian);
                    else if (q.TrangThai == TrangThaiPhieu.DaNhanThuCung && q.NgayGioHen < p.NgayGioHen)
                        xong = (q.GioNhan ?? q.NgayGioHen) + TimeSpan.FromMinutes(q.TongThoiGian);
                    if (xong > rai) rai = xong.Value;
                }
                return rai + tong;
            default:
                return null;
        }
    }
}
