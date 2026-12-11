-- =====================================================================
-- Spa thú cưng - Ảnh đại diện thú cưng và số ảnh tối thiểu mỗi loại (FR15, BR18).
-- ThuCung.anh_dai_dien: đường dẫn tương đối trong thư mục ảnh (tuỳ chọn), ví dụ ThuCung\12_20261211093000.jpg.
-- CauHinh SO_ANH_TOI_THIEU: thiếu ảnh Lúc nhận thì không bắt đầu chăm sóc, thiếu ảnh Sau chăm sóc thì không hoàn tất.
-- Chạy sau 07_Them_HanhDong_HuyPhieu.sql. Có thể chạy nhiều lần (idempotent).
-- =====================================================================

USE SpaThuCung;
GO

IF COL_LENGTH(N'dbo.ThuCung', N'anh_dai_dien') IS NULL
    ALTER TABLE dbo.ThuCung ADD anh_dai_dien NVARCHAR(260) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.CauHinh WHERE ma_cau_hinh = 'SO_ANH_TOI_THIEU')
    INSERT INTO dbo.CauHinh (ma_cau_hinh, gia_tri, mo_ta)
    VALUES ('SO_ANH_TOI_THIEU', N'3',
            N'Số ảnh tối thiểu mỗi loại: thiếu ảnh Lúc nhận thì không bắt đầu chăm sóc, thiếu ảnh Sau chăm sóc thì không hoàn tất');
GO
