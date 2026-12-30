-- Rollback: Gỡ bỏ bảng kế hoạch Cân thêm dùng chung (chỉ chạy khi muốn quay lui trước 27.5.0.15)
-- Lưu ý: Không đụng dữ liệu thực cân đã lưu trong dbo.Weigh_Chemical.

IF OBJECT_ID('dbo.Weigh_Chemical_ExtraPlan', 'U') IS NOT NULL
BEGIN
    DROP TABLE dbo.Weigh_Chemical_ExtraPlan;
END;
GO
