-- =====================================================================
-- Spa thú cưng - Bảng PhieuNhap: phiếu nhập dở được lưu tạm (UC10).
-- Tách khỏi PhieuDichVu để phiếu nháp không lên lịch, không giữ lồng, không tính vào Groomer, thống kê hay các quy tắc BR.
-- noi_dung là JSON các ô đang nhập, vì phiếu nháp được phép thiếu khách, thú cưng, dịch vụ.
-- Chạy sau 09_Them_DangSuDung_Long.sql. Có thể chạy nhiều lần (idempotent).
-- =====================================================================

USE SpaThuCung;
GO

IF OBJECT_ID(N'dbo.PhieuNhap', N'U') IS NULL
    CREATE TABLE dbo.PhieuNhap
    (
        ma_nhap    INT IDENTITY(1,1) NOT NULL,
        ma_nv      INT               NOT NULL,
        mo_ta      NVARCHAR(255)     NOT NULL,
        noi_dung   NVARCHAR(MAX)     NOT NULL,
        thoi_diem  DATETIME          NOT NULL CONSTRAINT DF_PhieuNhap_thoi_diem DEFAULT GETDATE(),
        CONSTRAINT PK_PhieuNhap PRIMARY KEY (ma_nhap),
        CONSTRAINT FK_PhieuNhap_NhanVien FOREIGN KEY (ma_nv) REFERENCES dbo.NhanVien (ma_nv)
    );
GO
