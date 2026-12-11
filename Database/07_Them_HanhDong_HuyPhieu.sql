-- =====================================================================
-- Spa thú cưng - Thêm hành động "Huỷ phiếu" vào CHECK của NhatKyPhieu.hanh_dong (BR12).
-- Chạy sau 06_TaoBang_NhatKy_HinhAnh_Long.sql. Có thể chạy nhiều lần (idempotent).
-- =====================================================================

USE SpaThuCung;
GO

IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'CK_NhatKyPhieu_hanh_dong'
             AND parent_object_id = OBJECT_ID(N'dbo.NhatKyPhieu')
             AND definition NOT LIKE N'%Huỷ phiếu%')
BEGIN
    ALTER TABLE dbo.NhatKyPhieu DROP CONSTRAINT CK_NhatKyPhieu_hanh_dong;
    ALTER TABLE dbo.NhatKyPhieu ADD CONSTRAINT CK_NhatKyPhieu_hanh_dong CHECK (hanh_dong IN (N'Đổi dịch vụ', N'Đổi giờ hẹn',
        N'Dời do khách báo trễ', N'Đổi Groomer', N'Sửa cân nặng', N'Nhập tay giá', N'Nhận thú cưng',
        N'Đổi lồng', N'Trả thú cưng', N'Không đến', N'Huỷ phiếu', N'Thêm ảnh', N'Xoá ảnh'));
END
GO
