-- =====================================================================
-- Spa thú cưng - Cấu hình số lồng: thêm cột Long.dang_su_dung (BR13, FR14).
-- Giảm số lồng thì lồng chỉ bị ngừng sử dụng (giữ lại để phiếu cũ vẫn trỏ được), tăng số lồng thì dùng lại lồng đã ngừng
-- trước rồi mới tạo lồng mới.
-- Chạy sau 08_Them_AnhDaiDien_SoAnhToiThieu.sql. Có thể chạy nhiều lần (idempotent).
-- =====================================================================

USE SpaThuCung;
GO

IF COL_LENGTH(N'dbo.Long', N'dang_su_dung') IS NULL
    ALTER TABLE dbo.Long ADD dang_su_dung BIT NOT NULL CONSTRAINT DF_Long_dang_su_dung DEFAULT 1;
GO
